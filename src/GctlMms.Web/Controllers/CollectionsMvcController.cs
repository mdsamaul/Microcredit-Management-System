using GctlMms.Application.Common.Interfaces;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class CollectionsMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public CollectionsMvcController(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IActionResult> Index()
    {
        ViewData["Title"] = "Daily Installment Collection";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        ViewBag.ActiveLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active)
            .OrderBy(l => l.LoanCode)
            .ToListAsync();

        var allPosted = await _db.LoanCollections.AsNoTracking()
            .Include(c => c.Loan)
            .Include(c => c.Member)
            .Where(c => c.Status == CollectionStatus.Posted)
            .OrderByDescending(c => c.CreatedAtUtc)
            .ToListAsync();

        var todayCols = allPosted.Where(c => c.CollectionDate == today).ToList();
        ViewBag.TodayTotal = todayCols.Sum(c => c.TotalPaid);
        ViewBag.TodayPrincipal = todayCols.Sum(c => c.PrincipalPaid);
        ViewBag.TodayInterest = todayCols.Sum(c => c.InterestPaid);
        ViewBag.TodayCount = todayCols.Count;
        ViewBag.TodayStr = today.ToString("yyyy-MM-dd");

        ViewBag.CollectorReport = allPosted
            .GroupBy(c => c.CollectorName)
            .Select(g => new CollectorSummaryRow(
                g.Key, g.Count(), g.Sum(x => x.PrincipalPaid), g.Sum(x => x.InterestPaid), g.Sum(x => x.TotalPaid)))
            .OrderByDescending(x => x.TotalCollected)
            .ToList();

        return View("~/Views/Collections/Index.cshtml", todayCols);
    }

    public async Task<IActionResult> Weekly()
    {
        ViewData["Title"] = "Weekly Collection";
        var loans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member).Include(l => l.Branch).Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active && l.Frequency == InstallmentFrequency.Weekly)
            .OrderBy(l => l.LoanCode).ToListAsync();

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

    public async Task<IActionResult> Monthly()
    {
        ViewData["Title"] = "Monthly Collection";
        var loans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member).Include(l => l.Branch).Include(l => l.LoanProduct).Include(l => l.ScheduleItems)
            .Where(l => l.Frequency == InstallmentFrequency.Monthly)
            .OrderBy(l => l.LoanCode).ToListAsync();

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

    public async Task<IActionResult> Due()
    {
        ViewData["Title"] = "Due Collection";
        var loans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member).Include(l => l.Branch).Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active)
            .OrderBy(l => l.LoanCode).ToListAsync();

        return View("~/Views/Collections/Due.cshtml", loans);
    }

    public async Task<IActionResult> Advance()
    {
        ViewData["Title"] = "Advance Collection";
        ViewBag.ActiveLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member).Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active)
            .OrderBy(l => l.LoanCode).ToListAsync();

        var cols = await _db.LoanCollections.AsNoTracking()
            .Include(c => c.Loan).ThenInclude(l => l!.ScheduleItems)
            .Include(c => c.Member)
            .Where(c => c.PaymentType == CollectionPaymentType.Advance && c.Status == CollectionStatus.Posted)
            .OrderByDescending(c => c.CreatedAtUtc).ToListAsync();
        return View("~/Views/Collections/Advance.cshtml", cols);
    }

    public async Task<IActionResult> OverduePar()
    {
        ViewData["Title"] = "Overdue, DPD & PAR";
        var loans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member).Include(l => l.Branch).Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active)
            .OrderBy(l => l.LoanCode).ToListAsync();
        return View("~/Views/Collections/OverduePar.cshtml", loans);
    }

    public async Task<IActionResult> Recovery(Guid? loanId = null)
    {
        ViewData["Title"] = "Recovery Management";
        ViewBag.SelectedLoanId = loanId;
        ViewBag.ActiveLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member).Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active)
            .OrderBy(l => l.LoanCode).ToListAsync();
        var cases = await _db.RecoveryCases.AsNoTracking()
            .Include(r => r.Loan).ThenInclude(l => l!.ScheduleItems)
            .Include(r => r.Member)
            .OrderByDescending(r => r.CreatedAtUtc).ToListAsync();
        return View("~/Views/Collections/Recovery.cshtml", cases);
    }

    public async Task<IActionResult> Receipts()
    {
        ViewData["Title"] = "Collection Receipt";
        var receipts = await _db.LoanCollections.AsNoTracking()
            .Include(c => c.Loan).Include(c => c.Member).Include(c => c.Branch)
            .OrderByDescending(c => c.CreatedAtUtc).Take(200).ToListAsync();
        return View("~/Views/Collections/Receipts.cshtml", receipts);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    public async Task<IActionResult> Collect(Guid loanId, decimal amount, decimal penalty, string paymentMethod, bool isAdvance, DateOnly? collectionDate, string? remarks, bool onlyFuture = false)
    {
        var loan = await _db.Loans.Include(l => l.ScheduleItems).FirstOrDefaultAsync(l => l.Id == loanId && l.Status == LoanStatus.Active);
        if (loan is null || amount <= 0)
        {
            TempData["Error"] = "Select an active loan and enter a valid amount.";
            return RedirectToAction(onlyFuture ? nameof(Advance) : nameof(Index));
        }

        var payDate = collectionDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        decimal rem = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        decimal pen = Math.Round(Math.Max(0m, penalty), 2, MidpointRounding.AwayFromZero);
        decimal pAlloc = 0m, iAlloc = 0m;

        var eligibleRows = loan.ScheduleItems
            .Where(s => s.Status != ScheduleItemStatus.Paid && s.Status != ScheduleItemStatus.Advance)
            .Where(s => !onlyFuture || s.DueDate > payDate)
            .OrderBy(s => s.InstallmentNo);

        foreach (var row in eligibleRows)
        {
            if (rem <= 0m) break;
            var iPay = Math.Min(rem, Math.Max(0m, row.InterestDue - row.InterestPaid));
            row.InterestPaid += iPay; rem -= iPay; iAlloc += iPay;

            var pPay = Math.Min(rem, Math.Max(0m, row.PrincipalDue - row.PrincipalPaid));
            row.PrincipalPaid += pPay; rem -= pPay; pAlloc += pPay;

            row.TotalPaid = row.PrincipalPaid + row.InterestPaid;
            row.PaidDate = payDate;
            row.Status = (row.PrincipalPaid >= row.PrincipalDue && row.InterestPaid >= row.InterestDue)
                ? (isAdvance && row.DueDate > payDate ? ScheduleItemStatus.Advance : ScheduleItemStatus.Paid)
                : ScheduleItemStatus.Partial;
        }

        var seq = await _db.LoanCollections.CountAsync() + 1;
        var receiptNo = $"RC-{DateTime.UtcNow.Year}-{seq:D4}";
        while (await _db.LoanCollections.AnyAsync(c => c.ReceiptNo == receiptNo))
        {
            seq++;
            receiptNo = $"RC-{DateTime.UtcNow.Year}-{seq:D4}";
        }

        var allPaid = loan.ScheduleItems.All(s => s.Status == ScheduleItemStatus.Paid || s.Status == ScheduleItemStatus.Advance);
        if (allPaid) { loan.Status = LoanStatus.Closed; loan.ClosedDate = payDate; }

        _db.LoanCollections.Add(new LoanCollection
        {
            TenantId = _tenant.TenantId,
            BranchId = loan.BranchId,
            LoanId = loan.Id,
            MemberId = loan.MemberId,
            ReceiptNo = receiptNo,
            CollectionDate = payDate,
            PrincipalPaid = pAlloc,
            InterestPaid = iAlloc,
            PenaltyPaid = pen,
            TotalPaid = pAlloc + iAlloc + pen,
            PaymentMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "Cash" : paymentMethod,
            PaymentType = allPaid ? CollectionPaymentType.Settlement : (isAdvance ? CollectionPaymentType.Advance : CollectionPaymentType.Regular),
            Status = CollectionStatus.Posted,
            CollectorName = _tenant.UserName ?? "system",
            CashierVerified = _tenant.UserRole is AppRoles.Cashier or AppRoles.Admin or AppRoles.Manager,
            VerifiedBy = _tenant.UserRole is AppRoles.Cashier or AppRoles.Admin or AppRoles.Manager ? _tenant.UserName : null,
            Remarks = remarks?.Trim()
        });

        if (pAlloc + iAlloc <= 0m)
        {
            TempData["Error"] = onlyFuture
                ? "Could not allocate advance payment to future installments."
                : "No unpaid installments found to allocate payment.";
            return RedirectToAction(onlyFuture ? nameof(Advance) : nameof(Index));
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Receipt {receiptNo} posted (৳ {(pAlloc + iAlloc + pen):N2}).";
        return RedirectToAction(onlyFuture ? nameof(Advance) : nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.Accountant}")]
    public async Task<IActionResult> VerifyCash(Guid id)
    {
        var c = await _db.LoanCollections.FirstOrDefaultAsync(x => x.Id == id);
        if (c is not null && c.Status == CollectionStatus.Posted)
        {
            c.CashierVerified = true;
            c.VerifiedBy = _tenant.UserName ?? "system";
            c.VerifiedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Receipt {c.ReceiptNo} verified by cashier.";
        }
        return RedirectToAction(nameof(Receipts));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    public async Task<IActionResult> Reverse(Guid id, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["Error"] = "Reversal reason is required.";
            return RedirectToAction(nameof(Receipts));
        }

        var c = await _db.LoanCollections.FirstOrDefaultAsync(x => x.Id == id);
        if (c is null || c.Status == CollectionStatus.Reversed) return RedirectToAction(nameof(Receipts));

        var loan = await _db.Loans.Include(l => l.ScheduleItems).FirstOrDefaultAsync(l => l.Id == c.LoanId);
        if (loan is not null)
        {
            decimal pBack = c.PrincipalPaid, iBack = c.InterestPaid;
            foreach (var row in loan.ScheduleItems.OrderByDescending(s => s.InstallmentNo))
            {
                if (pBack <= 0m && iBack <= 0m) break;
                var dp = Math.Min(pBack, row.PrincipalPaid); row.PrincipalPaid -= dp; pBack -= dp;
                var di = Math.Min(iBack, row.InterestPaid); row.InterestPaid -= di; iBack -= di;
                row.TotalPaid = row.PrincipalPaid + row.InterestPaid;
                if (row.TotalPaid <= 0m) { row.Status = ScheduleItemStatus.Due; row.PaidDate = null; }
                else if (row.TotalPaid < row.TotalDue) row.Status = ScheduleItemStatus.Partial;
            }
            if (loan.Status == LoanStatus.Closed) { loan.Status = LoanStatus.Active; loan.ClosedDate = null; }
        }

        c.Status = CollectionStatus.Reversed;
        c.ReversalReason = reason.Trim();
        c.ReversedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Receipt {c.ReceiptNo} reversed (audit-safe).";
        return RedirectToAction(nameof(Receipts));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> LogRecovery(Guid loanId, RecoveryStage stage, DateOnly? promiseDate, decimal promisedAmount, string notes, string? officerName = null)
    {
        var loan = await _db.Loans.FirstOrDefaultAsync(l => l.Id == loanId);
        if (loan is null || string.IsNullOrWhiteSpace(notes))
        {
            TempData["Error"] = "Select loan and enter follow-up notes.";
            return RedirectToAction(nameof(Recovery));
        }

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
    public async Task<IActionResult> MarkRecovered(Guid id)
    {
        var c = await _db.RecoveryCases.FirstOrDefaultAsync(x => x.Id == id);
        if (c is not null && !c.IsRecovered)
        {
            c.IsRecovered = true;
            c.Stage = RecoveryStage.Recovered;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Recovery case {c.CaseCode} marked Recovered.";
        }
        return RedirectToAction(nameof(Recovery));
    }
}

public record CollectorSummaryRow(string CollectorName, int Receipts, decimal Principal, decimal Interest, decimal TotalCollected);
