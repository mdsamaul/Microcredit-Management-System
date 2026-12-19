using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Domain.Services;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class LoansController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILoanProductService _productService;
    private readonly ILoanApplicationService _loanAppService;
    private readonly ILoanDisbursementService _disbursementService;

    public LoansController(
        AppDbContext db,
        ITenantContext tenant,
        ILoanProductService productService,
        ILoanApplicationService loanAppService,
        ILoanDisbursementService? disbursementService = null)
    {
        _db = db;
        _tenant = tenant;
        _productService = productService;
        _loanAppService = loanAppService;
        _disbursementService = disbursementService ?? new LoanDisbursementService(db, tenant);
    }

    [HttpGet("products")]
    public async Task<ActionResult<List<LoanProductDetailDto>>> GetProducts(CancellationToken ct = default)
    {
        var items = await _productService.GetActiveProductsAsync(ct);
        return Ok(items);
    }

    [HttpPost("products")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> SaveProduct([FromBody] SaveLoanProductRequest req, CancellationToken ct = default)
    {
        var result = await _productService.SaveAsync(req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return StatusCode(result.StatusCode, result.Product);
    }

    [HttpPost("simulate")]
    public ActionResult<ScheduleSummaryResult> Simulate([FromBody] SimulateScheduleRequest req)
    {
        if (req.Frequency is not (InstallmentFrequency.Weekly or InstallmentFrequency.Monthly))
            return BadRequest(new { message = "Only Weekly and Monthly frequencies are supported." });

        try
        {
            var result = LoanScheduleCalculator.Generate(
                req.Principal, req.AnnualInterestRate, req.Installments,
                req.InterestMethod, req.RepaymentMethod, req.Frequency,
                req.FirstInstallmentDate, req.HolidayRule, req.MonthEndRule);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? loanProductId,
        [FromQuery] LoanStatus? status,
        [FromQuery] string? search = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        try
        {
            var result = await _loanAppService.GetApplicationsAsync(
                new LoanApplicationFilterRequest(search, fromDate, toDate, branchId, loanProductId, status, page, pageSize), ct);

            return Ok(new
            {
                totalCount = result.TotalCount,
                page = result.Page,
                pageSize = result.PageSize,
                totalPages = result.TotalPages,
                items = result.Items
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetDetails(Guid id, CancellationToken ct = default)
    {
        var details = await _loanAppService.GetDetailsAsync(id, ct);
        if (details is null) return NotFound();
        return Ok(details);
    }

    [HttpGet("{id:guid}/schedule")]
    public async Task<IActionResult> GetSchedule(Guid id, CancellationToken ct = default)
    {
        var dto = await _disbursementService.GetScheduleAsync(id, ct);
        if (!dto.Found) return NotFound();
        if (dto.AccessDenied) return Forbid();

        return Ok(new
        {
            id = dto.LoanId,
            dto.LoanCode,
            memberCode = dto.MemberCode,
            memberName = dto.MemberName,
            product = dto.ProductName,
            dto.ApprovedAmount,
            dto.AnnualInterestRate,
            interestMethod = dto.InterestMethod,
            repaymentMethod = dto.RepaymentMethod,
            frequency = dto.Frequency,
            status = dto.Status,
            schedule = dto.Rows
        });
    }

    [HttpPost("apply")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> Apply([FromBody] ApplyLoanRequest req, CancellationToken ct = default)
    {
        var result = await _loanAppService.SubmitApplicationAsync(req, "clamp", ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return CreatedAtAction(nameof(GetSchedule), new { id = result.LoanId }, new
        {
            id = result.LoanId,
            loanCode = result.LoanCode,
            status = result.Status,
            req.RequestedAmount
        });
    }

    [HttpPost("{id:guid}/verify")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> Verify(Guid id, [FromBody] VerifyLoanRequest req, CancellationToken ct = default)
    {
        var result = await _loanAppService.VerifyAsync(id, req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return Ok(new { id = result.LoanId, loanCode = result.LoanCode, status = result.Status, req.RecommendedAmount });
    }

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ApproveLoanRequest req, CancellationToken ct = default)
    {
        var result = await _loanAppService.ReviewAsync(id, req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return Ok(new { id = result.LoanId, loanCode = result.LoanCode, status = result.Status });
    }

    [HttpPost("{id:guid}/disburse")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    public async Task<IActionResult> Disburse(Guid id, [FromBody] DisburseLoanRequest req, CancellationToken ct = default)
    {
        var result = await _disbursementService.DisburseAsync(id, req, ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        }

        return Ok(new
        {
            id = result.LoanId,
            loanCode = result.LoanCode,
            status = result.Status,
            approvedAmount = result.ApprovedAmount,
            netDisbursedAmount = result.NetDisbursedAmount,
            totalInterest = result.TotalInterest,
            totalPayable = result.TotalPayable,
            installmentsGenerated = result.InstallmentsGenerated,
            voucherNo = result.VoucherNo
        });
    }

    [HttpPost("{id:guid}/close")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    public async Task<IActionResult> CloseLoan(Guid id, [FromBody] CloseLoanRequest req)
    {
        var loan = await _db.Loans.Include(l => l.ScheduleItems).FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();
        if (loan.Status != LoanStatus.Active)
            return BadRequest(new { message = "Only Active loans can be closed." });

        var unpaidRows = loan.ScheduleItems.Where(s => s.Status != ScheduleItemStatus.Paid).ToList();
        var remPrincipal = unpaidRows.Sum(s => s.PrincipalDue - s.PrincipalPaid);
        var remInterest = unpaidRows.Sum(s => s.InterestDue - s.InterestPaid);
        var rebate = req.IsEarlyClosure
            ? Math.Round(remInterest * Math.Clamp(req.EarlyClosureRebatePercent, 0m, 100m) / 100m, 2, MidpointRounding.AwayFromZero)
            : 0m;
        var netSettlement = Math.Max(0m, remPrincipal + remInterest - rebate + req.OtherCharges);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        foreach (var row in unpaidRows)
        {
            row.PrincipalPaid = row.PrincipalDue;
            row.InterestPaid = row.InterestDue;
            row.TotalPaid = row.TotalDue;
            row.PaidDate = today;
            row.Status = ScheduleItemStatus.Paid;
        }

        loan.EarlyClosureRebate = rebate;
        loan.ClosedDate = today;
        loan.Status = LoanStatus.Closed;

        _db.LoanApprovalHistories.Add(new LoanApprovalHistory
        {
            TenantId = _tenant.TenantId,
            LoanId = loan.Id,
            Stage = "Closed",
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Amount = netSettlement,
            Remarks = req.Remarks ?? "Final loan settlement and closure."
        });

        await _db.SaveChangesAsync();
        return Ok(new
        {
            loan.Id,
            loan.LoanCode,
            status = loan.Status.ToString(),
            remPrincipal,
            remInterest,
            rebate,
            netSettlement,
            loan.ClosedDate
        });
    }
}
