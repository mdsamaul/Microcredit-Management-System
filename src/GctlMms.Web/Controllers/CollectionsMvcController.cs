using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Web.Filters;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class CollectionsMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICollectionService _collectionService;

    public CollectionsMvcController(AppDbContext db, ITenantContext tenant, ICollectionService? collectionService = null)
    {
        _db = db;
        _tenant = tenant;
        _collectionService = collectionService ?? new CollectionService(db, tenant);
    }

    private bool IsHeadOfficeRole =>
        _tenant.UserRole is AppRoles.Admin or AppRoles.Accountant;

    private bool IsBranchLocked =>
        !IsHeadOfficeRole && _tenant.BranchId.HasValue && _tenant.BranchId.Value != Guid.Empty;

    private bool CanAccessBranch(Guid branchId) =>
        !IsBranchLocked || _tenant.BranchId == branchId;

    [RequirePermission("collections.daily", PermissionOperation.View)]
    public async Task<IActionResult> Index(string? search = null, CancellationToken ct = default)
    {
        ViewData["Title"] = "Daily Installment Collection";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var activeLoans = await _collectionService.SearchActiveLoansAsync(search, null, ct);
        var todayResult = await _collectionService.GetCollectionsAsync(
            new CollectionFilterRequest(null, today, today, null, null, null, CollectionStatus.Posted, null, 1, 100),
            ct);

        var collectorSummary = await _collectionService.GetCollectorSummaryAsync(null, null, null, ct);

        ViewBag.ActiveLoans = activeLoans;
        ViewBag.Search = search;
        ViewBag.TodayTotal = todayResult.TotalAmountCollected;
        ViewBag.TodayPrincipal = todayResult.TotalPrincipalCollected;
        ViewBag.TodayInterest = todayResult.TotalInterestCollected;
        ViewBag.TodayCount = todayResult.TotalCount;
        ViewBag.TodayStr = today.ToString("yyyy-MM-dd");

        ViewBag.CollectorReport = collectorSummary
            .Select(g => new CollectorSummaryRow(
                g.CollectorName, g.ReceiptCount, g.PrincipalCollected, g.InterestCollected, g.TotalCollected))
            .ToList();

        return View("~/Views/Collections/Index.cshtml", todayResult.Items);
    }

    [HttpGet]
    [RequirePermission("collections.daily", PermissionOperation.View)]
    public async Task<IActionResult> ActiveLoansJson(string? search = null, Guid? branchId = null, CancellationToken ct = default)
    {
        var items = await _collectionService.SearchActiveLoansAsync(search, branchId, ct);
        return Json(items);
    }

    [RequirePermission("collections.weekly", PermissionOperation.View)]
    public async Task<IActionResult> Weekly()
    {
        ViewData["Title"] = "Weekly Collection";
        var q = _db.Loans.AsNoTracking()
            .Include(l => l.Member).Include(l => l.Branch).Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active && l.Frequency == InstallmentFrequency.Weekly);

        if (IsBranchLocked)
            q = q.Where(l => l.BranchId == _tenant.BranchId!.Value);

        var loans = await q.OrderBy(l => l.LoanCode).ToListAsync();
        var loanIds = loans.Select(l => l.Id).ToList();
        var cols = await _db.LoanCollections.AsNoTracking()
            .Where(c => c.Status == CollectionStatus.Posted && loanIds.Contains(c.LoanId))
            .ToListAsync();

        ViewBag.ModeLabel = "Weekly Field Collection Sheet";
        ViewBag.Subtitle = "Weekly installment recovery schedule, branch-wise progress & printable field collection sheet";
        ViewBag.PrintBtnText = "Print Weekly Sheet";
        ViewBag.Kpi1Label = "ACTIVE WEEKLY LOANS";
        ViewBag.Kpi2Label = "TOTAL WEEKLY COLLECTIONS";
        ViewBag.Kpi3Label = "WEEKLY RECEIPTS ISSUED";
        ViewBag.TotalCollected = cols.Sum(c => c.TotalPaid);
        ViewBag.ReceiptCount = cols.Count;
        return View("~/Views/Collections/PeriodicSheet.cshtml", loans);
    }

    [RequirePermission("collections.monthly", PermissionOperation.View)]
    public async Task<IActionResult> Monthly()
    {
        ViewData["Title"] = "Monthly Collection";
        var q = _db.Loans.AsNoTracking()
            .Include(l => l.Member).Include(l => l.Branch).Include(l => l.LoanProduct).Include(l => l.ScheduleItems)
            .Where(l => l.Frequency == InstallmentFrequency.Monthly);

        if (IsBranchLocked)
            q = q.Where(l => l.BranchId == _tenant.BranchId!.Value);

        var loans = await q.OrderBy(l => l.LoanCode).ToListAsync();
        var loanIds = loans.Select(l => l.Id).ToList();
        var cols = await _db.LoanCollections.AsNoTracking()
            .Where(c => c.Status == CollectionStatus.Posted && loanIds.Contains(c.LoanId))
            .ToListAsync();

        ViewBag.PrincipalCollected = cols.Sum(c => c.PrincipalPaid);
        ViewBag.InterestCollected = cols.Sum(c => c.InterestPaid);
        ViewBag.PenaltyCollected = cols.Sum(c => c.PenaltyPaid);
        ViewBag.PaidByLoan = cols.GroupBy(c => c.LoanId).ToDictionary(g => g.Key, g => g.Sum(x => x.TotalPaid));
        return View("~/Views/Collections/Monthly.cshtml", loans);
    }

    [RequirePermission("collections.due", PermissionOperation.View)]
    public async Task<IActionResult> Due()
    {
        ViewData["Title"] = "Due Collection";
        var q = _db.Loans.AsNoTracking()
            .Include(l => l.Member).Include(l => l.Branch).Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active);

        if (IsBranchLocked)
            q = q.Where(l => l.BranchId == _tenant.BranchId!.Value);

        var loans = await q.OrderBy(l => l.LoanCode).ToListAsync();
        return View("~/Views/Collections/Due.cshtml", loans);
    }

    [RequirePermission("collections.advance", PermissionOperation.View)]
    public async Task<IActionResult> Advance()
    {
        ViewData["Title"] = "Advance Collection";
        var loanQ = _db.Loans.AsNoTracking()
            .Include(l => l.Member).Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active);
        if (IsBranchLocked)
            loanQ = loanQ.Where(l => l.BranchId == _tenant.BranchId!.Value);
        ViewBag.ActiveLoans = await loanQ.OrderBy(l => l.LoanCode).ToListAsync();

        var colQ = _db.LoanCollections.AsNoTracking()
            .Include(c => c.Loan).ThenInclude(l => l!.ScheduleItems)
            .Include(c => c.Member)
            .Where(c => c.PaymentType == CollectionPaymentType.Advance && c.Status == CollectionStatus.Posted);
        if (IsBranchLocked)
            colQ = colQ.Where(c => c.BranchId == _tenant.BranchId!.Value);

        var cols = await colQ.OrderByDescending(c => c.CreatedAtUtc).ToListAsync();
        return View("~/Views/Collections/Advance.cshtml", cols);
    }

    [RequirePermission("collections.overdue", PermissionOperation.View)]
    public async Task<IActionResult> OverduePar()
    {
        ViewData["Title"] = "Overdue, DPD & PAR";
        var q = _db.Loans.AsNoTracking()
            .Include(l => l.Member).Include(l => l.Branch).Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active);

        if (IsBranchLocked)
            q = q.Where(l => l.BranchId == _tenant.BranchId!.Value);

        var loans = await q.OrderBy(l => l.LoanCode).ToListAsync();
        return View("~/Views/Collections/OverduePar.cshtml", loans);
    }

    [RequirePermission("collections.recovery", PermissionOperation.View)]
    public async Task<IActionResult> Recovery(Guid? loanId = null)
    {
        ViewData["Title"] = "Recovery Management";
        ViewBag.SelectedLoanId = loanId;
        var loanQ = _db.Loans.AsNoTracking()
            .Include(l => l.Member).Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active);
        if (IsBranchLocked)
            loanQ = loanQ.Where(l => l.BranchId == _tenant.BranchId!.Value);
        ViewBag.ActiveLoans = await loanQ.OrderBy(l => l.LoanCode).ToListAsync();

        var caseQ = _db.RecoveryCases.AsNoTracking()
            .Include(r => r.Loan).ThenInclude(l => l!.ScheduleItems)
            .Include(r => r.Member)
            .AsQueryable();
        if (IsBranchLocked)
            caseQ = caseQ.Where(r => r.BranchId == _tenant.BranchId!.Value);

        var cases = await caseQ.OrderByDescending(r => r.CreatedAtUtc).ToListAsync();
        return View("~/Views/Collections/Recovery.cshtml", cases);
    }

    [HttpGet]
    [RequirePermission("collections.receipts", PermissionOperation.View)]
    public async Task<IActionResult> Receipts(
        string? search = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        Guid? branchId = null,
        string? officer = null,
        string? paymentMethod = null,
        CollectionStatus? status = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Collection Receipt";
        var filter = new CollectionFilterRequest(search, fromDate, toDate, branchId, officer, paymentMethod, status, null, page, pageSize);
        try
        {
            var dto = await _collectionService.GetCollectionsAsync(filter, ct);
            return View("~/Views/Collections/Receipts.cshtml", CollectionReceiptsViewModel.FromDto(dto, filter));
        }
        catch (ArgumentException ex)
        {
            TempData["Error"] = ex.Message;
            var fallback = new CollectionFilterRequest(search, null, null, branchId, officer, paymentMethod, status, null, page, pageSize);
            var dto = await _collectionService.GetCollectionsAsync(fallback, ct);
            return View("~/Views/Collections/Receipts.cshtml", CollectionReceiptsViewModel.FromDto(dto, filter));
        }
    }

    [HttpGet]
    [RequirePermission("collections.receipts", PermissionOperation.View)]
    public async Task<IActionResult> ReceiptsJson(
        string? search = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        Guid? branchId = null,
        string? officer = null,
        string? paymentMethod = null,
        CollectionStatus? status = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        try
        {
            var dto = await _collectionService.GetCollectionsAsync(
                new CollectionFilterRequest(search, fromDate, toDate, branchId, officer, paymentMethod, status, null, page, pageSize),
                ct);
            return Json(dto);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet]
    [RequirePermission("collections.receipts", PermissionOperation.View)]
    public async Task<IActionResult> ReceiptDetails(Guid id, CancellationToken ct = default)
    {
        var dto = await _collectionService.GetReceiptAsync(id, ct);
        if (dto is null) return NotFound();
        return Json(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("collections.daily", PermissionOperation.Add)]
    public async Task<IActionResult> Collect(
        Guid loanId,
        decimal amount,
        decimal penalty,
        string paymentMethod,
        bool isAdvance,
        DateOnly? collectionDate,
        string? remarks,
        bool onlyFuture = false,
        string? referenceNo = null,
        List<int>? selectedInstallmentNos = null,
        CancellationToken ct = default)
    {
        var result = await _collectionService.CollectAsync(
            new RecordCollectionRequest(
                loanId, amount, penalty, paymentMethod, collectionDate,
                isAdvance, remarks, referenceNo, onlyFuture, selectedInstallmentNos),
            ct);

        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.ErrorMessage ?? "Unable to record collection.";
            return RedirectToAction(onlyFuture ? nameof(Advance) : nameof(Index));
        }

        TempData["Success"] = $"Receipt {result.ReceiptNo} posted (৳ {result.TotalPaid:N2}, Voucher: {result.VoucherNo}).";
        return RedirectToAction(onlyFuture ? nameof(Advance) : nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.Accountant}")]
    [RequirePermission("collections.receipts", PermissionOperation.Add)]
    public async Task<IActionResult> VerifyCash(Guid id, CancellationToken ct = default)
    {
        var result = await _collectionService.VerifyCashAsync(id, ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.ErrorMessage ?? "Unable to verify receipt.";
        }
        else
        {
            TempData["Success"] = $"Receipt {result.ReceiptNo} verified by cashier.";
        }
        return RedirectToAction(nameof(Receipts));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    [RequirePermission("collections.receipts", PermissionOperation.Edit)]
    public async Task<IActionResult> Reverse(Guid id, string reason, CancellationToken ct = default)
    {
        var result = await _collectionService.ReverseAsync(id, new ReverseCollectionRequest(reason), ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.ErrorMessage ?? "Unable to reverse receipt.";
        }
        else
        {
            var vNote = string.IsNullOrEmpty(result.ReversingVoucherNo) ? "" : $" & Voucher {result.ReversingVoucherNo}";
            TempData["Success"] = $"Receipt {result.ReceiptNo} reversed (audit-safe{vNote}).";
        }
        return RedirectToAction(nameof(Receipts));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("collections.recovery", PermissionOperation.Add)]
    public async Task<IActionResult> LogRecovery(Guid loanId, RecoveryStage stage, DateOnly? promiseDate, decimal promisedAmount, string notes, string? officerName = null)
    {
        var loan = await _db.Loans.FirstOrDefaultAsync(l => l.Id == loanId);
        if (loan is null || string.IsNullOrWhiteSpace(notes))
        {
            TempData["Error"] = "Select loan and enter follow-up notes.";
            return RedirectToAction(nameof(Recovery));
        }
        if (!CanAccessBranch(loan.BranchId)) return Forbid();

        var seq = await _db.RecoveryCases.CountAsync() + 1;
        _db.RecoveryCases.Add(new RecoveryCase
        {
            TenantId = _tenant.TenantId,
            BranchId = loan.BranchId,
            LoanId = loan.Id,
            MemberId = loan.MemberId,
            CaseCode = $"REC-{DateTime.UtcNow.Year}-{seq:D4}",
            Stage = stage,
            PromiseToPayDate = promiseDate,
            PromisedAmount = promisedAmount,
            OfficerName = string.IsNullOrWhiteSpace(officerName) ? (_tenant.UserName ?? "system") : officerName.Trim(),
            Notes = notes.Trim(),
            IsRecovered = stage == RecoveryStage.Recovered
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = "Recovery follow-up logged.";
        return RedirectToAction(nameof(Recovery));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("collections.recovery", PermissionOperation.Edit)]
    public async Task<IActionResult> MarkRecovered(Guid id)
    {
        var c = await _db.RecoveryCases.FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();
        if (!CanAccessBranch(c.BranchId)) return Forbid();

        if (!c.IsRecovered)
        {
            c.IsRecovered = true;
            c.Stage = RecoveryStage.Recovered;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Recovery case {c.CaseCode} marked Recovered.";
        }
        return RedirectToAction(nameof(Recovery));
    }
}
