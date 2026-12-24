using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Domain.Services;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Web.Filters;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class LoansMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILoanApplicationService _loanAppService;
    private readonly ILoanDisbursementService _disbursementService;
    private readonly ILoanLifecycleService _lifecycleService;

    public LoansMvcController(
        AppDbContext db,
        ITenantContext tenant,
        ILoanApplicationService loanAppService,
        ILoanDisbursementService? disbursementService = null,
        ILoanLifecycleService? lifecycleService = null)
    {
        _db = db;
        _tenant = tenant;
        _loanAppService = loanAppService;
        _disbursementService = disbursementService ?? new LoanDisbursementService(db, tenant);
        _lifecycleService = lifecycleService ?? new LoanLifecycleService(db, tenant);
    }

    private bool IsHeadOfficeRole =>
        _tenant.UserRole is AppRoles.Admin or AppRoles.Accountant;

    private bool IsBranchLocked =>
        !IsHeadOfficeRole && _tenant.BranchId.HasValue && _tenant.BranchId.Value != Guid.Empty;

    private bool CanAccessBranch(Guid branchId) =>
        !IsBranchLocked || _tenant.BranchId == branchId;

    [HttpGet]
    [RequirePermission("loans.application", PermissionOperation.View)]
    public async Task<IActionResult> Index(
        string? search = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        Guid? branchId = null,
        Guid? loanProductId = null,
        LoanStatus? status = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        var title = status switch
        {
            LoanStatus.Pending => "Loan Verification",
            LoanStatus.Verified => "Loan Approval",
            LoanStatus.Approved => "Loan Disbursement",
            LoanStatus.Active => "Loan Settlement & Closure",
            _ => "Loan Applications"
        };
        ViewData["Title"] = title;

        var filter = new LoanApplicationFilterRequest(search, fromDate, toDate, branchId, loanProductId, status, page, pageSize);
        try
        {
            var dto = await _loanAppService.GetApplicationsAsync(filter, ct);
            return View("~/Views/Loans/Index.cshtml", LoanApplicationViewModel.FromDto(dto, filter, title));
        }
        catch (ArgumentException ex)
        {
            TempData["Error"] = ex.Message;
            var fallbackFilter = new LoanApplicationFilterRequest(search, null, null, branchId, loanProductId, status, page, pageSize);
            var dto = await _loanAppService.GetApplicationsAsync(fallbackFilter, ct);
            return View("~/Views/Loans/Index.cshtml", LoanApplicationViewModel.FromDto(dto, filter, title));
        }
    }

    [HttpGet]
    [RequirePermission("loans.application", PermissionOperation.View)]
    public async Task<IActionResult> ListJson(
        string? search = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        Guid? branchId = null,
        Guid? loanProductId = null,
        LoanStatus? status = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        try
        {
            var dto = await _loanAppService.GetApplicationsAsync(
                new LoanApplicationFilterRequest(search, fromDate, toDate, branchId, loanProductId, status, page, pageSize), ct);
            return Json(dto);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet]
    [RequirePermission("loans.application", PermissionOperation.View)]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct = default)
    {
        var details = await _loanAppService.GetDetailsAsync(id, ct);
        if (details is null)
            return NotFound(new { message = "Loan application not found or access denied." });

        return Json(details);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission("loans.schedule", PermissionOperation.View)]
    public IActionResult SimulateSchedule([FromBody] SimulateScheduleRequest req)
    {
        if (req.Frequency is not (InstallmentFrequency.Weekly or InstallmentFrequency.Monthly))
            return BadRequest(new { message = "Only Weekly and Monthly frequencies are supported." });

        try
        {
            var result = LoanScheduleCalculator.Generate(
                req.Principal, req.AnnualInterestRate, req.Installments,
                req.InterestMethod, req.RepaymentMethod, req.Frequency,
                req.FirstInstallmentDate, req.HolidayRule, req.MonthEndRule);
            return Json(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("loans.application", PermissionOperation.Add)]
    public async Task<IActionResult> Application(CancellationToken ct = default)
    {
        ViewData["Title"] = "Loan Application";
        var ctx = await _loanAppService.GetApplicationFormContextAsync(ct);
        ViewBag.MemberOptions = ctx.Members;
        ViewBag.ProductOptions = ctx.Products;
        ViewBag.NextLoanCode = ctx.NextLoanCode;
        return View("~/Views/Loans/Application.cshtml");
    }

    [RequirePermission("loans.schedule", PermissionOperation.View)]
    public async Task<IActionResult> Schedule(Guid? id = null, CancellationToken ct = default)
    {
        var dto = await _disbursementService.GetScheduleAsync(id, ct);
        if (!dto.Found)
            return RedirectToAction(nameof(Simulator));
        if (dto.AccessDenied)
            return Forbid();

        ViewData["Title"] = $"Loan Schedule & Interest Engine — {dto.LoanCode}";
        await LoadLoanSignaturesAsync(dto.BranchId);
        return View("~/Views/Loans/Schedule.cshtml", LoanScheduleViewModel.FromDto(dto));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("loans.application", PermissionOperation.Add)]
    public async Task<IActionResult> Apply(
        Guid memberId,
        Guid loanProductId,
        string purpose,
        decimal requestedAmount,
        decimal annualInterestRate,
        InterestMethod interestMethod,
        RepaymentMethod repaymentMethod,
        InstallmentFrequency frequency,
        int installmentCount,
        DateOnly firstInstallmentDate,
        int gracePeriodDays = 0,
        HolidayAdjustmentRule holidayRule = HolidayAdjustmentRule.NextBusinessDay,
        string monthEndRule = "clamp",
        string? guarantorContact = null,
        CancellationToken ct = default)
    {
        var req = new ApplyLoanRequest(
            memberId, loanProductId, purpose ?? string.Empty,
            requestedAmount, annualInterestRate,
            interestMethod, repaymentMethod, frequency,
            installmentCount, firstInstallmentDate,
            gracePeriodDays, holidayRule, guarantorContact);

        var result = await _loanAppService.SubmitApplicationAsync(req, monthEndRule, ct);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Unable to submit loan application.";
            return RedirectToAction(nameof(Application));
        }

        TempData["Success"] = $"Loan {result.LoanCode} submitted successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [RequirePermission("loans.approval", PermissionOperation.View)]
    public async Task<IActionResult> Approval()
    {
        ViewData["Title"] = "Loan Approval";
        var query = _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.Branch)
            .Include(l => l.LoanProduct)
            .Include(l => l.ApprovalHistory)
            .AsQueryable();

        if (IsBranchLocked)
            query = query.Where(l => l.BranchId == _tenant.BranchId!.Value);

        var loans = await query
            .OrderBy(l => l.Status)
            .ThenByDescending(l => l.CreatedAtUtc)
            .ToListAsync();
        return View("~/Views/Loans/Approval.cshtml", loans);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("loans.approval", PermissionOperation.Edit)]
    public async Task<IActionResult> Approve(Guid id, string decision = "Approved", decimal approvedAmount = 0m, string? remarks = null, CancellationToken ct = default)
    {
        var result = await _loanAppService.ReviewAsync(id, new ApproveLoanRequest(decision, approvedAmount, remarks ?? string.Empty), ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 404) return NotFound();
            TempData["Error"] = result.ErrorMessage ?? "Failed to review loan application.";
            return RedirectToAction(nameof(Approval));
        }

        TempData["Success"] = $"Loan {result.LoanCode} marked as {result.Status}.";
        return RedirectToAction(nameof(Approval));
    }

    [HttpGet]
    [RequirePermission("loans.disbursement", PermissionOperation.View)]
    public async Task<IActionResult> Disbursement(
        string? search = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        Guid? branchId = null,
        string? method = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Loan Disbursement";
        var filter = new LoanDisbursementFilterRequest(search, fromDate, toDate, branchId, method, page, pageSize);
        try
        {
            var dto = await _disbursementService.GetDisbursementPageAsync(filter, ct);
            return View("~/Views/Loans/Disbursement.cshtml", LoanDisbursementViewModel.FromDto(dto, filter));
        }
        catch (ArgumentException ex)
        {
            TempData["Error"] = ex.Message;
            var fallback = new LoanDisbursementFilterRequest(search, null, null, branchId, method, page, pageSize);
            var dto = await _disbursementService.GetDisbursementPageAsync(fallback, ct);
            return View("~/Views/Loans/Disbursement.cshtml", LoanDisbursementViewModel.FromDto(dto, filter));
        }
    }

    [HttpGet]
    [RequirePermission("loans.disbursement", PermissionOperation.View)]
    public async Task<IActionResult> DisbursementJson(
        string? search = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        Guid? branchId = null,
        string? method = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        try
        {
            var dto = await _disbursementService.GetDisbursementPageAsync(
                new LoanDisbursementFilterRequest(search, fromDate, toDate, branchId, method, page, pageSize), ct);
            return Json(dto);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    [RequirePermission("loans.disbursement", PermissionOperation.Add)]
    public async Task<IActionResult> Disburse(
        Guid id,
        string disbursementMethod = "Cash",
        decimal processingFee = 0m,
        decimal otherDeductions = 0m,
        DateOnly? disbursedDate = null,
        string? referenceNo = null,
        string? remarks = null,
        CancellationToken ct = default)
    {
        var result = await _disbursementService.DisburseAsync(
            id,
            new DisburseLoanRequest(disbursementMethod, processingFee, otherDeductions, disbursedDate, referenceNo, remarks),
            ct);

        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            if (result.StatusCode == 404) return NotFound();
            TempData["Error"] = result.ErrorMessage ?? "Failed to disburse loan.";
            return RedirectToAction(nameof(Disbursement));
        }

        TempData["Success"] = $"Loan {result.LoanCode} Disbursed (Net: ৳ {result.NetDisbursedAmount:N2}, Voucher: {result.VoucherNo}) with {result.InstallmentsGenerated} installments.";
        return RedirectToAction(nameof(Disbursement));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("loans.verification", PermissionOperation.Edit)]
    public async Task<IActionResult> Verify(Guid id, decimal recommendedAmount, string? remarks, CancellationToken ct = default)
    {
        var result = await _loanAppService.VerifyAsync(id, new VerifyLoanRequest(recommendedAmount, remarks ?? string.Empty), ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 404) return NotFound();
            TempData["Error"] = result.ErrorMessage ?? "Failed to verify loan application.";
            return RedirectToAction(nameof(Verification));
        }

        TempData["Success"] = $"Loan {result.LoanCode} verified & forwarded for Manager approval.";
        return RedirectToAction(nameof(Verification));
    }

    [HttpGet]
    [RequirePermission("loans.verification", PermissionOperation.View)]
    public async Task<IActionResult> Verification()
    {
        ViewData["Title"] = "Loan Verification";
        var query = _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.Branch)
            .Include(l => l.LoanProduct)
            .AsQueryable();

        if (IsBranchLocked)
            query = query.Where(l => l.BranchId == _tenant.BranchId!.Value);

        var loans = await query
            .OrderBy(l => l.Status)
            .ThenByDescending(l => l.CreatedAtUtc)
            .ToListAsync();
        return View("~/Views/Loans/Verification.cshtml", loans);
    }

    [HttpGet]
    [RequirePermission("loans.schedule", PermissionOperation.View)]
    public async Task<IActionResult> Simulator(
        decimal principal = 100000m,
        decimal rate = 20m,
        int installments = 12,
        InterestMethod interestMethod = InterestMethod.Declining,
        RepaymentMethod repaymentMethod = RepaymentMethod.Emi,
        InstallmentFrequency frequency = InstallmentFrequency.Monthly,
        DateOnly? firstInstallmentDate = null,
        HolidayAdjustmentRule holidayRule = HolidayAdjustmentRule.NextBusinessDay)
    {
        ViewData["Title"] = "Loan Schedule & Interest Engine";
        var firstDate = firstInstallmentDate ?? DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1));
        var result = LoanScheduleCalculator.Generate(
            Math.Max(100m, principal), Math.Max(0m, rate), Math.Max(1, installments),
            interestMethod, repaymentMethod, frequency, firstDate, holidayRule);

        ViewBag.AllLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Where(l => l.Status == LoanStatus.Active || l.Status == LoanStatus.Closed)
            .OrderByDescending(l => l.DisbursedDate)
            .ToListAsync();
        ViewBag.Principal = principal;
        ViewBag.Rate = rate;
        ViewBag.Installments = installments;
        ViewBag.InterestMethod = interestMethod;
        ViewBag.RepaymentMethod = repaymentMethod;
        ViewBag.Frequency = frequency;
        ViewBag.FirstInstallmentDate = firstDate.ToString("yyyy-MM-dd");
        ViewBag.HolidayRule = holidayRule;
        return View("~/Views/Loans/Simulator.cshtml", result);
    }

    [HttpGet]
    [RequirePermission("loans.renewal", PermissionOperation.View)]
    public async Task<IActionResult> Renewal()
    {
        ViewData["Title"] = "Loan Renewal";
        var activeLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active)
            .OrderBy(l => l.LoanCode)
            .ToListAsync();

        var renewals = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Where(l => l.Purpose.StartsWith("Renewal of "))
            .OrderByDescending(l => l.CreatedAtUtc)
            .ToListAsync();

        ViewBag.Renewals = renewals;
        return View("~/Views/Loans/Renewal.cshtml", activeLoans);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("loans.renewal", PermissionOperation.Add)]
    public async Task<IActionResult> SubmitRenewal(
        Guid previousLoanId, decimal newAmount, decimal annualInterestRate,
        InterestMethod interestMethod, RepaymentMethod repaymentMethod,
        int installmentCount, InstallmentFrequency frequency)
    {
        var prev = await _db.Loans.Include(l => l.ScheduleItems).FirstOrDefaultAsync(l => l.Id == previousLoanId && l.Status == LoanStatus.Active);
        if (prev is null)
        {
            TempData["Error"] = "Select a valid active loan to renew.";
            return RedirectToAction(nameof(Renewal));
        }

        var remPrin = prev.ScheduleItems.Where(s => s.Status != ScheduleItemStatus.Paid).Sum(s => s.PrincipalDue - s.PrincipalPaid);
        var remInt = prev.ScheduleItems.Where(s => s.Status != ScheduleItemStatus.Paid).Sum(s => s.InterestDue - s.InterestPaid);
        var payoff = remPrin + remInt;

        if (newAmount <= payoff)
        {
            TempData["Error"] = $"New renewal amount must exceed existing payoff amount (৳ {payoff:N2}).";
            return RedirectToAction(nameof(Renewal));
        }

        var count = await _db.Loans.CountAsync() + 1;
        var loanCode = $"RN-{DateTime.UtcNow.Year}-{count:D4}";
        while (await _db.Loans.AnyAsync(l => l.LoanCode == loanCode)) { count++; loanCode = $"RN-{DateTime.UtcNow.Year}-{count:D4}"; }

        var renewalLoan = new Loan
        {
            TenantId = _tenant.TenantId,
            BranchId = prev.BranchId,
            MemberId = prev.MemberId,
            LoanProductId = prev.LoanProductId,
            LoanCode = loanCode,
            Purpose = $"Renewal of {prev.LoanCode} (Payoff: ৳ {payoff:N2})",
            RequestedAmount = newAmount,
            RecommendedAmount = newAmount,
            AnnualInterestRate = annualInterestRate,
            InterestMethod = interestMethod,
            RepaymentMethod = repaymentMethod,
            Frequency = frequency,
            InstallmentCount = Math.Max(1, installmentCount),
            FirstInstallmentDate = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)),
            Status = LoanStatus.Verified
        };

        // Close previous loan as settled by renewal
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        foreach (var row in prev.ScheduleItems.Where(s => s.Status != ScheduleItemStatus.Paid))
        {
            row.PrincipalPaid = row.PrincipalDue;
            row.InterestPaid = row.InterestDue;
            row.TotalPaid = row.TotalDue;
            row.PaidDate = today;
            row.Status = ScheduleItemStatus.Paid;
        }
        prev.Status = LoanStatus.Closed;
        prev.ClosedDate = today;

        _db.Loans.Add(renewalLoan);
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Renewal application {loanCode} submitted & previous loan {prev.LoanCode} settled!";
        return RedirectToAction(nameof(Renewal));
    }

    [HttpGet]
    [RequirePermission("loans.closing", PermissionOperation.View)]
    public async Task<IActionResult> SearchEligibleLoansJson(string? search = null, CancellationToken ct = default)
    {
        var items = await _lifecycleService.SearchEligibleLoansAsync(search, null, ct);
        return Json(items);
    }

    [HttpGet]
    [RequirePermission("loans.closing", PermissionOperation.View)]
    public async Task<IActionResult> LoanLifecycleSummaryJson(Guid id, CancellationToken ct = default)
    {
        var summary = await _lifecycleService.GetLoanSummaryAsync(id, ct);
        if (summary is null) return NotFound();
        return Json(summary);
    }

    [HttpGet]
    [RequirePermission("ops.rescheduling", PermissionOperation.View)]
    public async Task<IActionResult> Rescheduling(Guid? loanId = null, CancellationToken ct = default)
    {
        ViewData["Title"] = "Loan Rescheduling";
        var eligible = await _lifecycleService.SearchEligibleLoansAsync(null, null, ct);
        var requests = await _lifecycleService.GetRescheduleRequestsAsync(null, ct);
        var selected = loanId.HasValue ? await _lifecycleService.GetLoanSummaryAsync(loanId.Value, ct) : eligible.FirstOrDefault();
        var vm = new LoanReschedulingViewModel
        {
            EligibleLoans = eligible,
            Requests = requests,
            SelectedLoanId = selected?.LoanId,
            SelectedLoan = selected,
            CanApprove = _tenant.UserRole is AppRoles.Admin or AppRoles.Manager
        };
        return View("~/Views/Loans/Rescheduling.cshtml", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission("ops.rescheduling", PermissionOperation.View)]
    public async Task<IActionResult> PreviewReschedule([FromBody] ReschedulePreviewRequest req, CancellationToken ct = default)
    {
        var result = await _lifecycleService.PreviewRescheduleAsync(req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        return Json(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("ops.rescheduling", PermissionOperation.Add)]
    public async Task<IActionResult> SubmitReschedule(
        Guid loanId,
        InstallmentFrequency proposedFrequency,
        int proposedInstallmentCount,
        DateOnly proposedFirstInstallmentDate,
        string reason,
        CancellationToken ct = default)
    {
        var result = await _lifecycleService.SubmitRescheduleAsync(
            new SubmitRescheduleRequest(loanId, proposedFrequency, proposedInstallmentCount, proposedFirstInstallmentDate, reason),
            ct);

        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.ErrorMessage ?? "Unable to submit rescheduling request.";
        }
        else
        {
            TempData["Success"] = $"Rescheduling request {result.RequestCode} submitted for approval.";
        }
        return RedirectToAction(nameof(Rescheduling), new { loanId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("ops.rescheduling", PermissionOperation.Edit)]
    public async Task<IActionResult> ReviewReschedule(Guid id, bool approve, string? remarks = null, CancellationToken ct = default)
    {
        var result = await _lifecycleService.ReviewRescheduleAsync(id, new ReviewLifecycleRequest(approve, remarks), ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 403 && result.ErrorMessage?.Contains("another branch", StringComparison.OrdinalIgnoreCase) == true)
                return Forbid();
            TempData["Error"] = result.ErrorMessage ?? "Unable to review rescheduling request.";
        }
        else
        {
            TempData["Success"] = $"Rescheduling request {result.RequestCode} {result.Status}.";
        }
        return RedirectToAction(nameof(Rescheduling));
    }

    [HttpGet]
    [RequirePermission("loans.closing", PermissionOperation.View)]
    public async Task<IActionResult> WriteOff(Guid? loanId = null, CancellationToken ct = default)
    {
        ViewData["Title"] = "Loan Write-off";
        var eligible = await _lifecycleService.SearchEligibleLoansAsync(null, null, ct);
        var requests = await _lifecycleService.GetWriteOffRequestsAsync(null, ct);
        var selected = loanId.HasValue ? await _lifecycleService.GetLoanSummaryAsync(loanId.Value, ct) : eligible.FirstOrDefault();
        var vm = new LoanWriteOffViewModel
        {
            EligibleLoans = eligible,
            Requests = requests,
            SelectedLoanId = selected?.LoanId,
            SelectedLoan = selected,
            CanApprove = _tenant.UserRole is AppRoles.Admin or AppRoles.Manager
        };
        return View("~/Views/Loans/WriteOff.cshtml", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("loans.closing", PermissionOperation.Add)]
    public async Task<IActionResult> SubmitWriteOff(
        Guid loanId,
        string reason,
        string? remarks = null,
        DateOnly? writeOffDate = null,
        decimal overduePenalty = 0m,
        CancellationToken ct = default)
    {
        var result = await _lifecycleService.SubmitWriteOffAsync(
            new SubmitWriteOffRequest(loanId, reason, remarks, writeOffDate, overduePenalty),
            ct);

        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.ErrorMessage ?? "Unable to submit write-off request.";
        }
        else
        {
            TempData["Success"] = $"Write-off request {result.RequestCode} submitted for maker-checker approval.";
        }
        return RedirectToAction(nameof(WriteOff), new { loanId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("loans.closing", PermissionOperation.Edit)]
    public async Task<IActionResult> ReviewWriteOff(Guid id, bool approve, string? remarks = null, CancellationToken ct = default)
    {
        var result = await _lifecycleService.ReviewWriteOffAsync(id, new ReviewLifecycleRequest(approve, remarks), ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 403 && result.ErrorMessage?.Contains("another branch", StringComparison.OrdinalIgnoreCase) == true)
                return Forbid();
            TempData["Error"] = result.ErrorMessage ?? "Unable to process write-off request.";
        }
        else
        {
            var vMsg = string.IsNullOrEmpty(result.VoucherNo) ? "" : $" (Voucher: {result.VoucherNo})";
            TempData["Success"] = $"Write-off request {result.RequestCode} {result.Status}{vMsg}.";
        }
        return RedirectToAction(nameof(WriteOff));
    }

    [HttpGet]
    [RequirePermission("loans.closing", PermissionOperation.View)]
    public async Task<IActionResult> Closing(Guid? id = null, CancellationToken ct = default)
    {
        ViewData["Title"] = "Loan Settlement & Closure";
        var activeLoans = await _lifecycleService.SearchEligibleLoansAsync(null, null, ct);
        var settlements = await _lifecycleService.GetSettlementsAsync(null, ct);
        var closedItems = await _lifecycleService.GetClosedLoansAsync(null, ct);

        var vm = new LoanSettlementViewModel
        {
            EligibleLoans = activeLoans,
            Settlements = settlements,
            ClosedLoans = closedItems.Select(c => new ClosedLoanSummaryRow(
                c.Id, c.LoanCode, c.MemberName, c.ApprovedAmount, c.ClosedDate)).ToList(),
            SelectedLoanId = id
        };
        return View("~/Views/Loans/Closing.cshtml", vm);
    }

    [HttpGet]
    [RequirePermission("loans.closing", PermissionOperation.View)]
    public async Task<IActionResult> SettlementQuoteJson(
        Guid loanId,
        bool isEarlyClosure = false,
        decimal rebatePercent = 0m,
        decimal charges = 0m,
        decimal overduePenalty = 0m,
        CancellationToken ct = default)
    {
        var quote = await _lifecycleService.CalculateSettlementQuoteAsync(
            new SettlementQuoteRequest(loanId, isEarlyClosure, rebatePercent, charges, overduePenalty),
            ct);
        if (!quote.Succeeded)
            return StatusCode(quote.StatusCode, new { message = quote.ErrorMessage });
        return Json(quote);
    }

    [HttpGet]
    [RequirePermission("loans.closing", PermissionOperation.View)]
    public async Task<IActionResult> SettlementReceipt(Guid id, CancellationToken ct = default)
    {
        var detail = await _lifecycleService.GetSettlementReceiptDetailAsync(id, ct);
        if (detail is null) return NotFound();
        ViewData["Title"] = $"Loan Settlement Receipt — {detail.Settlement.SettlementCode}";
        return View("~/Views/Loans/SettlementReceipt.cshtml", new LoanSettlementReceiptViewModel
        {
            Settlement = detail.Settlement,
            TenantName = detail.TenantName,
            MraLicense = detail.MraLicense
        });
    }

    [HttpGet]
    [RequirePermission("loans.closing", PermissionOperation.View)]
    public async Task<IActionResult> Certificate(Guid id)
    {
        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Member!).ThenInclude(m => m.Nominee)
            .Include(l => l.LoanProduct)
            .FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();
        ViewData["Title"] = $"Loan Clearance Certificate — {loan.LoanCode}";
        await LoadLoanSignaturesAsync(loan.BranchId);
        return View("~/Views/Loans/Certificate.cshtml", loan);
    }

    [HttpGet]
    [RequirePermission("loans.disbursement", PermissionOperation.View)]
    public async Task<IActionResult> Agreement(Guid id)
    {
        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Member!).ThenInclude(m => m.Nominee)
            .Include(l => l.Branch)
            .Include(l => l.LoanProduct)
            .FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();
        if (!CanAccessBranch(loan.BranchId)) return Forbid();

        ViewData["Title"] = $"Loan Agreement & Application Form — {loan.LoanCode}";
        ViewBag.Tenant = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == _tenant.TenantId);
        await LoadLoanSignaturesAsync(loan.BranchId);
        return View("~/Views/Loans/Agreement.cshtml", loan);
    }

    [HttpGet]
    [RequirePermission("loans.disbursement", PermissionOperation.View)]
    public async Task<IActionResult> DisbursementReceipt(Guid id)
    {
        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Member!).ThenInclude(m => m.Nominee)
            .Include(l => l.Branch)
            .Include(l => l.LoanProduct)
            .FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();
        if (!CanAccessBranch(loan.BranchId)) return Forbid();

        ViewData["Title"] = $"Loan Disbursement Receipt — {loan.LoanCode}";
        ViewBag.Tenant = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == _tenant.TenantId);
        await LoadLoanSignaturesAsync(loan.BranchId);
        return View("~/Views/Loans/DisbursementReceipt.cshtml", loan);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    [RequirePermission("loans.closing", PermissionOperation.Add)]
    public async Task<IActionResult> CloseLoan(
        Guid id,
        bool isEarlyClosure = false,
        decimal rebatePercent = 0m,
        decimal otherCharges = 0m,
        decimal overduePenalty = 0m,
        bool isPartial = false,
        decimal? partialAmount = null,
        string paymentMethod = "Cash",
        DateOnly? settlementDate = null,
        string? referenceNo = null,
        string? reason = null,
        CancellationToken ct = default)
    {
        var result = await _lifecycleService.SettleLoanAsync(
            new PostSettlementRequest(
                id,
                isPartial,
                partialAmount,
                isEarlyClosure,
                rebatePercent,
                otherCharges,
                overduePenalty,
                paymentMethod,
                settlementDate,
                referenceNo,
                reason),
            ct);

        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.ErrorMessage ?? "Unable to post loan settlement.";
            return RedirectToAction(nameof(Closing), new { id });
        }

        TempData["Success"] = $"Settlement {result.SettlementCode} posted (৳ {result.TotalPaid:N2}, Voucher: {result.VoucherNo}).";
        return RedirectToAction(nameof(Closing));
    }

    private async Task<string> NextVoucherNoAsync(VoucherType type)
    {
        var prefix = $"{type}-{DateTime.UtcNow:yyyyMMdd}-";
        var seq = await _db.Vouchers.CountAsync(v => v.VoucherNo.StartsWith(prefix)) + 1;
        var vNo = $"{prefix}{seq:D3}";
        while (await _db.Vouchers.AnyAsync(v => v.VoucherNo == vNo))
        {
            seq++;
            vNo = $"{prefix}{seq:D3}";
        }
        return vNo;
    }

    private async Task LoadLoanSignaturesAsync(Guid branchId)
    {
        var staffWithRoles = await (
            from u in _db.Users.AsNoTracking()
            join ur in _db.UserRoles.AsNoTracking() on u.Id equals ur.UserId
            join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where u.TenantId == _tenant.TenantId && u.IsActive && u.MemberId == null
            select new { u.FullName, u.BranchId, u.SignatureBase64, Role = r.Name }
        ).ToListAsync();

        var officer = staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.LoanOfficer && x.BranchId == branchId && !string.IsNullOrEmpty(x.SignatureBase64))
                   ?? staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.LoanOfficer && !string.IsNullOrEmpty(x.SignatureBase64))
                   ?? staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.LoanOfficer);

        var manager = staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.Manager && x.BranchId == branchId && !string.IsNullOrEmpty(x.SignatureBase64))
                   ?? staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.Manager && !string.IsNullOrEmpty(x.SignatureBase64))
                   ?? staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.Manager);

        var cashier = staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.Cashier && x.BranchId == branchId && !string.IsNullOrEmpty(x.SignatureBase64))
                   ?? staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.Cashier && !string.IsNullOrEmpty(x.SignatureBase64))
                   ?? staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.Cashier);

        ViewBag.OfficerName = officer?.FullName ?? "";
        ViewBag.OfficerSig = officer?.SignatureBase64;
        ViewBag.ManagerName = manager?.FullName ?? "";
        ViewBag.ManagerSig = manager?.SignatureBase64;
        ViewBag.CashierName = cashier?.FullName ?? "";
        ViewBag.CashierSig = cashier?.SignatureBase64;
    }
}
