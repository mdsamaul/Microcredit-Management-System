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
        ViewData["Title"] = "Collection Management";
        ViewBag.ActiveLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active)
            .OrderBy(l => l.LoanCode)
            .ToListAsync();

        var receipts = await _db.LoanCollections.AsNoTracking()
            .Include(c => c.Loan)
            .Include(c => c.Member)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Take(50)
            .ToListAsync();

        ViewBag.RecoveryCases = await _db.RecoveryCases.AsNoTracking()
            .Include(r => r.Loan)
            .Include(r => r.Member)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(20)
            .ToListAsync();

        return View("~/Views/Collections/Index.cshtml", receipts);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    public async Task<IActionResult> Collect(Guid loanId, decimal amount, decimal penalty, string paymentMethod, bool isAdvance, string? remarks)
    {
        var loan = await _db.Loans.Include(l => l.ScheduleItems).FirstOrDefaultAsync(l => l.Id == loanId && l.Status == LoanStatus.Active);
        if (loan is null || amount <= 0)
        {
            TempData["Error"] = "Select an active loan and enter a valid amount.";
            return RedirectToAction(nameof(Index));
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        decimal rem = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        decimal pen = Math.Round(Math.Max(0m, penalty), 2, MidpointRounding.AwayFromZero);
        decimal pAlloc = 0m, iAlloc = 0m;

        foreach (var row in loan.ScheduleItems.Where(s => s.Status != ScheduleItemStatus.Paid).OrderBy(s => s.InstallmentNo))
        {
            if (rem <= 0m) break;
            var iPay = Math.Min(rem, Math.Max(0m, row.InterestDue - row.InterestPaid));
            row.InterestPaid += iPay; rem -= iPay; iAlloc += iPay;

            var pPay = Math.Min(rem, Math.Max(0m, row.PrincipalDue - row.PrincipalPaid));
            row.PrincipalPaid += pPay; rem -= pPay; pAlloc += pPay;

            row.TotalPaid = row.PrincipalPaid + row.InterestPaid;
            row.PaidDate = today;
            row.Status = (row.PrincipalPaid >= row.PrincipalDue && row.InterestPaid >= row.InterestDue)
                ? (isAdvance && row.DueDate > today ? ScheduleItemStatus.Advance : ScheduleItemStatus.Paid)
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
        if (allPaid) { loan.Status = LoanStatus.Closed; loan.ClosedDate = today; }

        _db.LoanCollections.Add(new LoanCollection
        {
            TenantId = _tenant.TenantId,
            BranchId = loan.BranchId,
            LoanId = loan.Id,
            MemberId = loan.MemberId,
            ReceiptNo = receiptNo,
            CollectionDate = today,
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

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Receipt {receiptNo} posted (৳ {(pAlloc + iAlloc + pen):N2}).";
        return RedirectToAction(nameof(Index));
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
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    public async Task<IActionResult> Reverse(Guid id, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["Error"] = "Reversal reason is required.";
            return RedirectToAction(nameof(Index));
        }

        var c = await _db.LoanCollections.FirstOrDefaultAsync(x => x.Id == id);
        if (c is null || c.Status == CollectionStatus.Reversed) return RedirectToAction(nameof(Index));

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
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> LogRecovery(Guid loanId, RecoveryStage stage, DateOnly? promiseDate, decimal promisedAmount, string notes)
    {
        var loan = await _db.Loans.FirstOrDefaultAsync(l => l.Id == loanId);
        if (loan is null || string.IsNullOrWhiteSpace(notes))
        {
            TempData["Error"] = "Select loan and enter follow-up notes.";
            return RedirectToAction(nameof(Index));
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
            OfficerName = _tenant.UserName ?? "system",
            Notes = notes.Trim(),
            IsRecovered = stage == RecoveryStage.Recovered
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = "Recovery follow-up logged.";
        return RedirectToAction(nameof(Index));
    }
}
