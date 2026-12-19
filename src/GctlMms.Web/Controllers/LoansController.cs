using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Domain.Services;
using GctlMms.Infrastructure.Persistence;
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

    public LoansController(
        AppDbContext db,
        ITenantContext tenant,
        ILoanProductService productService,
        ILoanApplicationService loanAppService)
    {
        _db = db;
        _tenant = tenant;
        _productService = productService;
        _loanAppService = loanAppService;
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
    public async Task<IActionResult> GetSchedule(Guid id)
    {
        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == id);

        if (loan is null) return NotFound();

        var rows = loan.ScheduleItems
            .OrderBy(s => s.InstallmentNo)
            .Select(s => new LoanScheduleRowDto(
                s.InstallmentNo, s.DueDate, s.OpeningBalance, s.PrincipalDue,
                s.InterestDue, s.TotalDue, s.PrincipalPaid, s.InterestPaid,
                s.TotalPaid, s.ClosingBalance, s.Status.ToString(), s.PaidDate))
            .ToList();

        return Ok(new
        {
            loan.Id,
            loan.LoanCode,
            memberCode = loan.Member?.MemberCode,
            memberName = loan.Member?.FullName,
            product = loan.LoanProduct?.NameEn,
            loan.ApprovedAmount,
            loan.AnnualInterestRate,
            interestMethod = loan.InterestMethod.ToString(),
            repaymentMethod = loan.RepaymentMethod.ToString(),
            frequency = loan.Frequency.ToString(),
            status = loan.Status.ToString(),
            schedule = rows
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
    public async Task<IActionResult> Disburse(Guid id, [FromBody] DisburseLoanRequest req)
    {
        var loan = await _db.Loans.Include(l => l.ScheduleItems).FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();
        if (loan.Status != LoanStatus.Approved)
            return BadRequest(new { message = "Only Approved loans can be disbursed." });

        var netDisbursed = loan.ApprovedAmount - req.ProcessingFee - req.OtherDeductions;
        if (netDisbursed <= 0)
            return BadRequest(new { message = "Net disbursement amount must be positive." });

        var schedule = LoanScheduleCalculator.Generate(
            loan.ApprovedAmount,
            loan.AnnualInterestRate,
            loan.InstallmentCount,
            loan.InterestMethod,
            loan.RepaymentMethod,
            loan.Frequency,
            loan.FirstInstallmentDate,
            loan.HolidayRule);

        loan.ProcessingFee = req.ProcessingFee;
        loan.OtherDeductions = req.OtherDeductions;
        loan.NetDisbursedAmount = netDisbursed;
        loan.DisbursementMethod = string.IsNullOrWhiteSpace(req.DisbursementMethod) ? "Cash" : req.DisbursementMethod.Trim();
        loan.DisbursedDate = req.DisbursedDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        loan.Status = LoanStatus.Active;

        foreach (var row in schedule.Rows)
        {
            _db.LoanScheduleItems.Add(new LoanScheduleItem
            {
                TenantId = _tenant.TenantId,
                LoanId = loan.Id,
                InstallmentNo = row.InstallmentNo,
                DueDate = row.DueDate,
                OpeningBalance = row.OpeningBalance,
                PrincipalDue = row.PrincipalDue,
                InterestDue = row.InterestDue,
                TotalDue = row.TotalDue,
                ClosingBalance = row.ClosingBalance,
                Status = ScheduleItemStatus.Due
            });
        }

        _db.LoanApprovalHistories.Add(new LoanApprovalHistory
        {
            TenantId = _tenant.TenantId,
            LoanId = loan.Id,
            Stage = "Disbursed",
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
            Amount = netDisbursed,
            Remarks = $"Disbursed via {loan.DisbursementMethod}; Fee={loan.ProcessingFee:N2}; {schedule.Rows.Count} installments generated."
        });

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = loan.BranchId,
            Module = "Loan Management",
            Action = "Disbursed Loan",
            RefId = loan.LoanCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
            Details = $"Disbursed {loan.ApprovedAmount:N2} (Net: {netDisbursed:N2}) with {schedule.Rows.Count} installments."
        });

        await _db.SaveChangesAsync();

        return Ok(new
        {
            loan.Id,
            loan.LoanCode,
            status = loan.Status.ToString(),
            loan.ApprovedAmount,
            loan.NetDisbursedAmount,
            totalInterest = schedule.TotalInterest,
            totalPayable = schedule.TotalPayable,
            installmentsGenerated = schedule.Rows.Count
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
