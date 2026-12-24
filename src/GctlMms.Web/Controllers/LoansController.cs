using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Domain.Services;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Web.Filters;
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
    private readonly ILoanLifecycleService _lifecycleService;

    public LoansController(
        AppDbContext db,
        ITenantContext tenant,
        ILoanProductService productService,
        ILoanApplicationService loanAppService,
        ILoanDisbursementService? disbursementService = null,
        ILoanLifecycleService? lifecycleService = null)
    {
        _db = db;
        _tenant = tenant;
        _productService = productService;
        _loanAppService = loanAppService;
        _disbursementService = disbursementService ?? new LoanDisbursementService(db, tenant);
        _lifecycleService = lifecycleService ?? new LoanLifecycleService(db, tenant);
    }

    [HttpGet("products")]
    [RequirePermission("loans.application", PermissionOperation.View)]
    public async Task<ActionResult<List<LoanProductDetailDto>>> GetProducts(CancellationToken ct = default)
    {
        var items = await _productService.GetActiveProductsAsync(ct);
        return Ok(items);
    }

    [HttpPost("products")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("groups.products", PermissionOperation.Add)]
    public async Task<IActionResult> SaveProduct([FromBody] SaveLoanProductRequest req, CancellationToken ct = default)
    {
        var result = await _productService.SaveAsync(req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return StatusCode(result.StatusCode, result.Product);
    }

    [HttpPost("simulate")]
    [RequirePermission("loans.schedule", PermissionOperation.View)]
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
    [RequirePermission("loans.application", PermissionOperation.View)]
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
    [RequirePermission("loans.application", PermissionOperation.View)]
    public async Task<IActionResult> GetDetails(Guid id, CancellationToken ct = default)
    {
        var details = await _loanAppService.GetDetailsAsync(id, ct);
        if (details is null) return NotFound();
        return Ok(details);
    }

    [HttpGet("{id:guid}/schedule")]
    [RequirePermission("loans.schedule", PermissionOperation.View)]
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
    [RequirePermission("loans.application", PermissionOperation.Add)]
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
    [RequirePermission("loans.verification", PermissionOperation.Edit)]
    public async Task<IActionResult> Verify(Guid id, [FromBody] VerifyLoanRequest req, CancellationToken ct = default)
    {
        var result = await _loanAppService.VerifyAsync(id, req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return Ok(new { id = result.LoanId, loanCode = result.LoanCode, status = result.Status, req.RecommendedAmount });
    }

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("loans.approval", PermissionOperation.Edit)]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ApproveLoanRequest req, CancellationToken ct = default)
    {
        var result = await _loanAppService.ReviewAsync(id, req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return Ok(new { id = result.LoanId, loanCode = result.LoanCode, status = result.Status });
    }

    [HttpPost("{id:guid}/disburse")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    [RequirePermission("loans.disbursement", PermissionOperation.Add)]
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

    [HttpPost("reschedule/preview")]
    [RequirePermission("ops.rescheduling", PermissionOperation.View)]
    public async Task<IActionResult> PreviewReschedule([FromBody] ReschedulePreviewRequest req, CancellationToken ct = default)
    {
        var result = await _lifecycleService.PreviewRescheduleAsync(req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        return Ok(result);
    }

    [HttpPost("reschedule")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("ops.rescheduling", PermissionOperation.Add)]
    public async Task<IActionResult> SubmitReschedule([FromBody] SubmitRescheduleRequest req, CancellationToken ct = default)
    {
        var result = await _lifecycleService.SubmitRescheduleAsync(req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        return Ok(result);
    }

    [HttpPost("reschedule/{id:guid}/review")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("ops.rescheduling", PermissionOperation.Edit)]
    public async Task<IActionResult> ReviewReschedule(Guid id, [FromBody] ReviewLifecycleRequest req, CancellationToken ct = default)
    {
        var result = await _lifecycleService.ReviewRescheduleAsync(id, req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        return Ok(result);
    }

    [HttpPost("writeoff")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("loans.closing", PermissionOperation.Add)]
    public async Task<IActionResult> SubmitWriteOff([FromBody] SubmitWriteOffRequest req, CancellationToken ct = default)
    {
        var result = await _lifecycleService.SubmitWriteOffAsync(req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        return Ok(result);
    }

    [HttpPost("writeoff/{id:guid}/review")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("loans.closing", PermissionOperation.Edit)]
    public async Task<IActionResult> ReviewWriteOff(Guid id, [FromBody] ReviewLifecycleRequest req, CancellationToken ct = default)
    {
        var result = await _lifecycleService.ReviewWriteOffAsync(id, req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        return Ok(result);
    }

    [HttpPost("settlement-quote")]
    [RequirePermission("loans.closing", PermissionOperation.View)]
    public async Task<IActionResult> SettlementQuote([FromBody] SettlementQuoteRequest req, CancellationToken ct = default)
    {
        var result = await _lifecycleService.CalculateSettlementQuoteAsync(req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        return Ok(result);
    }

    [HttpPost("{id:guid}/settle")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    [RequirePermission("loans.closing", PermissionOperation.Add)]
    public async Task<IActionResult> SettleLoan(Guid id, [FromBody] PostSettlementRequest req, CancellationToken ct = default)
    {
        var result = await _lifecycleService.SettleLoanAsync(req with { LoanId = id }, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        return Ok(result);
    }

    [HttpPost("{id:guid}/close")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    [RequirePermission("loans.closing", PermissionOperation.Add)]
    public async Task<IActionResult> CloseLoan(Guid id, [FromBody] CloseLoanRequest req, CancellationToken ct = default)
    {
        var result = await _lifecycleService.SettleLoanAsync(
            new PostSettlementRequest(
                id,
                IsPartial: false,
                PartialAmount: null,
                IsEarlyClosure: req.IsEarlyClosure,
                RebatePercent: req.EarlyClosureRebatePercent,
                Charges: req.OtherCharges,
                OverduePenalty: 0m,
                PaymentMethod: "Cash",
                SettlementDate: null,
                ReferenceNo: null,
                Reason: req.Remarks),
            ct);

        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return Ok(result);
    }
}
