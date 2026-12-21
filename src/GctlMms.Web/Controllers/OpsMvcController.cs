using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize]
public class OpsMvcController : Controller
{
    private readonly IOperationsControlService _ops;
    private readonly IBranchService _branches;
    private readonly ITenantContext _tenant;
    private readonly ILoanLifecycleService _lifecycle;
    private readonly AppDbContext _db;

    public OpsMvcController(
        IOperationsControlService ops,
        IBranchService branches,
        ITenantContext tenant,
        ILoanLifecycleService lifecycle,
        AppDbContext db)
    {
        _ops = ops;
        _branches = branches;
        _tenant = tenant;
        _lifecycle = lifecycle;
        _db = db;
    }

    private bool IsBranchLocked =>
        _tenant.BranchId.HasValue &&
        _tenant.UserRole is not (AppRoles.Admin or AppRoles.Accountant);

    // ═══════════════════════════════════════════════════════════════
    // CASH HANDOVER (Officer -> Cashier -> Manager)
    // ═══════════════════════════════════════════════════════════════

    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.LoanOfficer},{AppRoles.Accountant}")]
    public async Task<IActionResult> CashHandover(
        Guid? branchId = null,
        DateOnly? date = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CashHandoverStage? stage = null,
        string? officer = null,
        int page = 1,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Cash Handover";
        var branches = await _branches.GetAllAccessibleAsync(ct);
        var activeBranches = branches.Where(b => b.IsActive).ToList();

        var effectiveBranchId = IsBranchLocked
            ? _tenant.BranchId!.Value
            : (branchId ?? activeBranches.FirstOrDefault()?.Id ?? Guid.Empty);

        var targetDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var breakdown = effectiveBranchId != Guid.Empty
            ? await _ops.GetExpectedHandoverBreakdownAsync(effectiveBranchId, targetDate, officer, ct)
            : null;

        var list = await _ops.GetHandoversAsync(
            IsBranchLocked ? effectiveBranchId : branchId,
            fromDate,
            toDate,
            stage,
            officer,
            page,
            25,
            ct);

        var vm = new CashHandoverPageViewModel
        {
            SelectedBranchId = effectiveBranchId == Guid.Empty ? null : effectiveBranchId,
            SelectedDate = targetDate,
            FromDate = fromDate,
            ToDate = toDate,
            StageFilter = stage,
            OfficerFilter = officer,
            Page = page,
            IsBranchLocked = IsBranchLocked,
            CurrentUserName = _tenant.UserName ?? string.Empty,
            CurrentUserRole = _tenant.UserRole ?? string.Empty,
            Branches = activeBranches,
            ExpectedBreakdown = breakdown,
            Handovers = list
        };

        return View(vm);
    }

    [HttpGet]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.LoanOfficer},{AppRoles.Accountant}")]
    public async Task<IActionResult> HandoverReceipt(Guid id, CancellationToken ct)
    {
        ViewData["Title"] = "Cash Handover Receipt";
        var dto = await _ops.GetHandoverByIdAsync(id, ct);
        if (dto is null)
            return NotFound();

        return View(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    public async Task<IActionResult> SubmitHandover(
        Guid branchId,
        DateOnly handoverDate,
        string? officerUserName,
        decimal physicalCashAmount,
        string? remarks,
        CancellationToken ct)
    {
        var res = await _ops.SubmitHandoverAsync(
            new SubmitCashHandoverRequest(branchId, handoverDate, officerUserName, physicalCashAmount, remarks),
            ct);

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(CashHandover), new { branchId, date = handoverDate.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    public async Task<IActionResult> CashierReceive(
        Guid id,
        decimal? verifiedPhysicalAmount,
        string? remarks,
        CancellationToken ct)
    {
        var res = await _ops.CashierReceiveHandoverAsync(
            id,
            new CashierReceiveHandoverRequest(verifiedPhysicalAmount, remarks),
            ct);

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(CashHandover));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> ManagerApprove(
        Guid id,
        bool approve,
        string? remarks,
        CancellationToken ct)
    {
        var res = await _ops.ManagerApproveHandoverAsync(
            id,
            new ManagerApproveHandoverRequest(approve, remarks),
            ct);

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(CashHandover));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    public async Task<IActionResult> ResolveDiscrepancy(
        Guid id,
        bool postAdjustmentVoucher,
        string? offsetAccountCode,
        string notes,
        CancellationToken ct)
    {
        var res = await _ops.ResolveDiscrepancyAsync(
            id,
            new ResolveHandoverDiscrepancyRequest(postAdjustmentVoucher, offsetAccountCode, notes),
            ct);

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(CashHandover));
    }

    // ═══════════════════════════════════════════════════════════════
    // DAY-END CLOSE & CONTROLLED REOPENING
    // ═══════════════════════════════════════════════════════════════

    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.Accountant}")]
    public async Task<IActionResult> DayEnd(
        Guid? branchId = null,
        DateOnly? businessDate = null,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Day-End Close";
        var branches = await _branches.GetAllAccessibleAsync(ct);
        var activeBranches = branches.Where(b => b.IsActive).ToList();

        var effectiveBranchId = IsBranchLocked
            ? _tenant.BranchId!.Value
            : (branchId ?? activeBranches.FirstOrDefault()?.Id ?? Guid.Empty);

        var targetDate = businessDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var preview = effectiveBranchId != Guid.Empty
            ? await _ops.GetDayEndPreviewAsync(effectiveBranchId, targetDate, ct)
            : null;

        var history = await _ops.GetDayEndHistoryListAsync(
            IsBranchLocked ? effectiveBranchId : branchId,
            null,
            null,
            ct);

        var vm = new DayEndPageViewModel
        {
            SelectedBranchId = effectiveBranchId,
            SelectedBusinessDate = targetDate,
            IsBranchLocked = IsBranchLocked,
            CurrentUserName = _tenant.UserName ?? string.Empty,
            CurrentUserRole = _tenant.UserRole ?? string.Empty,
            Branches = activeBranches,
            Preview = preview,
            HistoryList = history
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.Accountant}")]
    public async Task<IActionResult> RequestDayEndClose(
        Guid branchId,
        DateOnly businessDate,
        string? remarks,
        CancellationToken ct)
    {
        var res = await _ops.RequestDayEndCloseAsync(
            new RequestDayEndCloseRequest(branchId, businessDate, remarks),
            ct);

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(DayEnd), new { branchId, businessDate = businessDate.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> ApproveDayEndClose(
        Guid id,
        Guid branchId,
        DateOnly businessDate,
        bool approve,
        string? remarks,
        CancellationToken ct)
    {
        var res = await _ops.ApproveDayEndCloseAsync(
            id,
            new ApproveDayEndCloseRequest(approve, remarks),
            ct);

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(DayEnd), new { branchId, businessDate = businessDate.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> ReopenDayEndClose(
        Guid id,
        Guid branchId,
        DateOnly businessDate,
        string reason,
        CancellationToken ct)
    {
        var res = await _ops.ReopenDayEndCloseAsync(
            id,
            new ReopenDayEndCloseRequest(reason),
            ct);

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(DayEnd), new { branchId, businessDate = businessDate.ToString("yyyy-MM-dd") });
    }

    // ═══════════════════════════════════════════════════════════════
    // PROVISIONING & WRITE-OFF
    // ═══════════════════════════════════════════════════════════════

    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    public async Task<IActionResult> Provisioning(Guid? branchId = null, CancellationToken ct = default)
    {
        ViewData["Title"] = "Provisioning & Write-off";
        var branches = (await _branches.GetAllAccessibleAsync(ct)).Where(b => b.IsActive).ToList();
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var classes = new (string Key, int Min, int Max, decimal Rate)[]
        {
            ("Regular", 0, 0, 1m),
            ("Watchlist", 1, 30, 5m),
            ("Substandard", 31, 90, 25m),
            ("Doubtful", 91, 180, 50m),
            ("Bad / Loss", 181, 99999, 100m)
        };
        const int writeOffDpd = 180;

        var loansQuery = _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.Branch)
            .Include(l => l.ScheduleItems)
            .Where(l => l.TenantId == _tenant.TenantId && l.Status == LoanStatus.Active);

        if (effectiveBranchId.HasValue)
            loansQuery = loansQuery.Where(l => l.BranchId == effectiveBranchId.Value);

        var activeLoans = await loansQuery.ToListAsync(ct);

        var loanRows = activeLoans.Select(l =>
        {
            var unpaid = l.ScheduleItems.Where(s => s.PrincipalDue + s.InterestDue - s.PrincipalPaid - s.InterestPaid > 0.01m).ToList();
            var earliestDue = unpaid.Where(s => s.DueDate < today).Select(s => (DateOnly?)s.DueDate).Min();
            var dpd = earliestDue.HasValue ? Math.Max(0, today.DayNumber - earliestDue.Value.DayNumber) : 0;
            var outPrin = Math.Round(l.ScheduleItems.Sum(s => Math.Max(0m, s.PrincipalDue - s.PrincipalPaid)), 2);
            var cls = classes.FirstOrDefault(c => dpd >= c.Min && dpd <= c.Max);
            if (string.IsNullOrEmpty(cls.Key)) cls = classes[^1];
            var prov = Math.Round(outPrin * cls.Rate / 100m, 2);
            return new LoanProvisionRowDto(
                l.Id,
                l.LoanCode,
                l.Member?.FullName ?? l.MemberId.ToString(),
                l.Branch?.NameEn ?? "-",
                dpd,
                cls.Key,
                outPrin,
                cls.Rate,
                prov,
                dpd >= writeOffDpd);
        }).OrderByDescending(r => r.Dpd).ToList();

        var classSummary = classes.Select(c =>
        {
            var bucket = loanRows.Where(r => r.ClassKey == c.Key).ToList();
            return new ProvisionClassBucketDto(
                c.Key,
                c.Min,
                c.Max,
                c.Rate,
                bucket.Count,
                Math.Round(bucket.Sum(x => x.OutstandingPrincipal), 2),
                Math.Round(bucket.Sum(x => x.RequiredProvision), 2));
        }).ToList();

        var reserveQuery = _db.VoucherLines.AsNoTracking()
            .Where(vl => vl.Voucher != null
                && vl.Voucher.TenantId == _tenant.TenantId
                && vl.Voucher.Status == VoucherStatus.Posted
                && vl.Account != null
                && vl.Account.AccountCode == "1115");

        if (effectiveBranchId.HasValue)
            reserveQuery = reserveQuery.Where(vl => vl.Voucher!.BranchId == effectiveBranchId.Value);

        var reserve1115 = Math.Round((await reserveQuery.SumAsync(vl => (decimal?)(vl.Credit - vl.Debit), ct)) ?? 0m, 2);
        var eligibleWriteOff = await _lifecycle.SearchEligibleLoansAsync(null, null, ct);
        var writeOffReqs = await _lifecycle.GetWriteOffRequestsAsync(null, ct);

        var vm = new ProvisioningPageViewModel
        {
            SelectedBranchId = effectiveBranchId,
            IsBranchLocked = IsBranchLocked,
            CanApproveWriteOff = _tenant.UserRole is AppRoles.Admin or AppRoles.Manager,
            WriteOffDpdThreshold = writeOffDpd,
            TotalOutstandingPrincipal = Math.Round(loanRows.Sum(r => r.OutstandingPrincipal), 2),
            TotalRequiredProvision = Math.Round(loanRows.Sum(r => r.RequiredProvision), 2),
            ReserveBookedGl1115 = reserve1115,
            Branches = branches,
            ClassSummary = classSummary,
            LoanRows = loanRows,
            WriteOffEligibleLoans = eligibleWriteOff,
            WriteOffRequests = writeOffReqs
        };

        return View(vm);
    }

    // ═══════════════════════════════════════════════════════════════
    // OFFICER PERFORMANCE & TARGETS
    // ═══════════════════════════════════════════════════════════════

    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Accountant}")]
    public async Task<IActionResult> OfficerPerformance(string period = "month", Guid? branchId = null, CancellationToken ct = default)
    {
        ViewData["Title"] = "Officer Performance";
        var branches = (await _branches.GetAllAccessibleAsync(ct)).Where(b => b.IsActive).ToList();
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var (fromDate, periodLabel) = period switch
        {
            "last30" => (today.AddDays(-29), "Last 30 days"),
            "last7" => (today.AddDays(-6), "Last 7 days"),
            "all" => (DateOnly.MinValue, "All time"),
            _ => (new DateOnly(today.Year, today.Month, 1), "This month")
        };
        if (period is not ("month" or "last30" or "last7" or "all"))
            period = "month";

        var officersQuery = from u in _db.Users.AsNoTracking()
                            join ur in _db.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                            join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                            where u.TenantId == _tenant.TenantId
                               && u.IsActive
                               && r.Name == AppRoles.LoanOfficer
                               && (!effectiveBranchId.HasValue || u.BranchId == effectiveBranchId.Value)
                            select new { u.Id, u.UserName, u.FullName };

        var officers = await officersQuery
            .Distinct()
            .ToListAsync(ct);

        var colsQuery = _db.LoanCollections.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId
                && c.Status == CollectionStatus.Posted
                && c.CollectionDate >= fromDate
                && c.CollectionDate <= today);
        if (effectiveBranchId.HasValue)
            colsQuery = colsQuery.Where(c => c.BranchId == effectiveBranchId.Value);

        var cols = await colsQuery.ToListAsync(ct);

        var loansQuery = _db.Loans.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId
                && l.ApplicationDate >= fromDate
                && l.ApplicationDate <= today);
        if (effectiveBranchId.HasValue)
            loansQuery = loansQuery.Where(l => l.BranchId == effectiveBranchId.Value);

        var loans = await loansQuery.ToListAsync(ct);

        var duplicateFullNames = officers
            .GroupBy(o => o.FullName, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (_tenant.UserRole == AppRoles.LoanOfficer)
        {
            var myUserId = _tenant.UserId;
            var myUserName = _tenant.UserName;
            officers = officers.Where(o =>
                (!string.IsNullOrWhiteSpace(myUserId) && string.Equals(o.Id.ToString(), myUserId, StringComparison.OrdinalIgnoreCase)) ||
                (string.IsNullOrWhiteSpace(myUserId) && !string.IsNullOrWhiteSpace(myUserName) && string.Equals(o.UserName, myUserName, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        var matchedColIds = new HashSet<Guid>();
        var rows = new List<OfficerPerformanceRowDto>();

        foreach (var o in officers)
        {
            var userIdStr = o.Id.ToString();
            var isDupName = duplicateFullNames.Contains(o.FullName);

            var myCols = cols.Where(c =>
                (!string.IsNullOrWhiteSpace(o.UserName) && string.Equals(c.CollectorName, o.UserName, StringComparison.OrdinalIgnoreCase)) ||
                (!isDupName && string.Equals(c.CollectorName, o.FullName, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            foreach (var c in myCols) matchedColIds.Add(c.Id);

            var cashCols = myCols.Where(c => string.Equals(c.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase)).ToList();
            var verifiedPct = cashCols.Count == 0
                ? 100
                : (int)Math.Round(cashCols.Count(c => c.CashierVerified) * 100.0 / cashCols.Count);

            var myLoans = loans.Where(l =>
                !string.IsNullOrWhiteSpace(l.CreatedByUserId) &&
                string.Equals(l.CreatedByUserId, userIdStr, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var displayName = isDupName && !string.IsNullOrWhiteSpace(o.UserName)
                ? $"{o.FullName} ({o.UserName})"
                : o.FullName;

            rows.Add(new OfficerPerformanceRowDto(
                displayName,
                myCols.Count,
                myCols.Select(c => c.MemberId).Distinct().Count(),
                Math.Round(myCols.Sum(c => c.TotalPaid), 2),
                Math.Round(myCols.Sum(c => c.PrincipalPaid), 2),
                Math.Round(myCols.Sum(c => c.InterestPaid), 2),
                Math.Round(myCols.Sum(c => c.PenaltyPaid), 2),
                null,
                null,
                verifiedPct,
                myLoans.Count,
                Math.Round(myLoans.Sum(l => l.RequestedAmount), 2)));
        }

        if (_tenant.UserRole != AppRoles.LoanOfficer)
        {
            var extraCollectors = cols
                .Where(c => !matchedColIds.Contains(c.Id) && !string.IsNullOrWhiteSpace(c.CollectorName))
                .GroupBy(c => c.CollectorName, StringComparer.OrdinalIgnoreCase);

            foreach (var grp in extraCollectors)
            {
                var myCols = grp.ToList();
                var cashCols = myCols.Where(c => string.Equals(c.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase)).ToList();
                var verifiedPct = cashCols.Count == 0
                    ? 100
                    : (int)Math.Round(cashCols.Count(c => c.CashierVerified) * 100.0 / cashCols.Count);

                rows.Add(new OfficerPerformanceRowDto(
                    grp.Key,
                    myCols.Count,
                    myCols.Select(c => c.MemberId).Distinct().Count(),
                    Math.Round(myCols.Sum(c => c.TotalPaid), 2),
                    Math.Round(myCols.Sum(c => c.PrincipalPaid), 2),
                    Math.Round(myCols.Sum(c => c.InterestPaid), 2),
                    Math.Round(myCols.Sum(c => c.PenaltyPaid), 2),
                    null,
                    null,
                    verifiedPct,
                    0,
                    0m));
            }
        }

        rows = rows.OrderByDescending(r => r.TotalCollected).ThenByDescending(r => r.ApplicationsSubmitted).ToList();

        var vm = new OfficerPerformancePageViewModel
        {
            Period = period,
            PeriodLabel = periodLabel,
            SelectedBranchId = effectiveBranchId,
            IsBranchLocked = IsBranchLocked,
            TargetPersistenceAvailable = false,
            Branches = branches,
            Rows = rows
        };

        return View(vm);
    }

    // ═══════════════════════════════════════════════════════════════
    // BACKUP & RESTORE
    // ═══════════════════════════════════════════════════════════════

    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> BackupRestore(CancellationToken ct = default)
    {
        ViewData["Title"] = "Backup & Restore";
        var tid = _tenant.TenantId;
        var vm = new BackupRestorePageViewModel
        {
            MembersCount = await _db.Members.AsNoTracking().CountAsync(m => m.TenantId == tid, ct),
            LoansCount = await _db.Loans.AsNoTracking().CountAsync(l => l.TenantId == tid, ct),
            CollectionsCount = await _db.LoanCollections.AsNoTracking().CountAsync(c => c.TenantId == tid, ct),
            SavingsAccountsCount = await _db.SavingsAccounts.AsNoTracking().CountAsync(s => s.TenantId == tid, ct),
            VouchersCount = await _db.Vouchers.AsNoTracking().CountAsync(v => v.TenantId == tid, ct),
            AuditEventsCount = await _db.AuditLogs.AsNoTracking().CountAsync(a => a.TenantId == tid, ct),
            BackupPersistenceAvailable = false
        };

        return View(vm);
    }
}
