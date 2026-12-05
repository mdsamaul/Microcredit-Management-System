using GctlMms.Application.Common.Interfaces;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class SavingsMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public SavingsMvcController(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IActionResult> Index()
    {
        ViewData["Title"] = "Savings Management";
        ViewBag.Members = await _db.Members.AsNoTracking().Where(m => m.Status == MemberStatus.Active).OrderBy(m => m.MemberCode).ToListAsync();

        var accounts = await _db.SavingsAccounts.AsNoTracking()
            .Include(a => a.Member)
            .Include(a => a.Branch)
            .OrderByDescending(a => a.CreatedAtUtc)
            .ToListAsync();

        ViewBag.Withdrawals = await _db.SavingsWithdrawalRequests.AsNoTracking()
            .Include(w => w.Member)
            .Include(w => w.SavingsAccount)
            .OrderByDescending(w => w.CreatedAtUtc)
            .Take(20)
            .ToListAsync();

        return View("~/Views/Savings/Index.cshtml", accounts);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> OpenAccount(Guid memberId, SavingsAccountType accountType, decimal initialDeposit)
    {
        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == memberId && m.Status == MemberStatus.Active);
        if (member is null) { TempData["Error"] = "Active member not found."; return RedirectToAction(nameof(Index)); }

        var seq = await _db.SavingsAccounts.CountAsync() + 1;
        var accNo = $"SAV-{DateTime.UtcNow.Year}-{seq:D4}";
        while (await _db.SavingsAccounts.AnyAsync(a => a.AccountNo == accNo)) { seq++; accNo = $"SAV-{DateTime.UtcNow.Year}-{seq:D4}"; }

        var init = Math.Round(Math.Max(0m, initialDeposit), 2, MidpointRounding.AwayFromZero);
        var acc = new SavingsAccount
        {
            TenantId = _tenant.TenantId,
            BranchId = member.BranchId,
            MemberId = member.Id,
            AccountNo = accNo,
            AccountType = accountType,
            Balance = init,
            IsActive = true
        };
        _db.SavingsAccounts.Add(acc);
        if (init > 0m)
        {
            var txSeq = await _db.SavingsTransactions.CountAsync() + 1;
            _db.SavingsTransactions.Add(new SavingsTransaction
            {
                TenantId = _tenant.TenantId, BranchId = member.BranchId, SavingsAccount = acc, MemberId = member.Id,
                RefNo = $"STX-{DateTime.UtcNow.Year}-{txSeq:D4}", Type = SavingsTransactionType.Deposit,
                Amount = init, BalanceAfter = init, PaymentMethod = "Cash", PerformedBy = _tenant.UserName ?? "system",
                Remarks = "Initial opening deposit"
            });
        }
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Savings account {accNo} opened.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    public async Task<IActionResult> Deposit(Guid savingsAccountId, decimal amount, string? remarks)
    {
        var acc = await _db.SavingsAccounts.FirstOrDefaultAsync(a => a.Id == savingsAccountId && a.IsActive);
        if (acc is null || amount <= 0) { TempData["Error"] = "Invalid account or amount."; return RedirectToAction(nameof(Index)); }

        var amt = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        acc.Balance += amt;
        var seq = await _db.SavingsTransactions.CountAsync() + 1;
        var refNo = $"STX-{DateTime.UtcNow.Year}-{seq:D4}";
        while (await _db.SavingsTransactions.AnyAsync(t => t.RefNo == refNo)) { seq++; refNo = $"STX-{DateTime.UtcNow.Year}-{seq:D4}"; }

        _db.SavingsTransactions.Add(new SavingsTransaction
        {
            TenantId = _tenant.TenantId, BranchId = acc.BranchId, SavingsAccountId = acc.Id, MemberId = acc.MemberId,
            RefNo = refNo, Type = SavingsTransactionType.Deposit, Amount = amt, BalanceAfter = acc.Balance,
            PaymentMethod = "Cash", PerformedBy = _tenant.UserName ?? "system", Remarks = remarks?.Trim() ?? "Savings deposit"
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Deposited ৳ {amt:N2} into {acc.AccountNo}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    public async Task<IActionResult> RequestWithdrawal(Guid savingsAccountId, decimal amount, string reason)
    {
        var acc = await _db.SavingsAccounts.FirstOrDefaultAsync(a => a.Id == savingsAccountId && a.IsActive);
        if (acc is null || amount <= 0 || amount > acc.Balance || string.IsNullOrWhiteSpace(reason))
        {
            TempData["Error"] = "Check withdrawal amount (cannot exceed balance) and reason.";
            return RedirectToAction(nameof(Index));
        }

        var seq = await _db.SavingsWithdrawalRequests.CountAsync() + 1;
        _db.SavingsWithdrawalRequests.Add(new SavingsWithdrawalRequest
        {
            TenantId = _tenant.TenantId,
            BranchId = acc.BranchId,
            SavingsAccountId = acc.Id,
            MemberId = acc.MemberId,
            RequestCode = $"WDR-{DateTime.UtcNow.Year}-{seq:D4}",
            Amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero),
            Reason = reason.Trim(),
            Status = WithdrawalRequestStatus.Pending,
            RequestedBy = _tenant.UserName ?? "system"
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Withdrawal request submitted for Manager approval.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> ApproveWithdrawal(Guid id, bool approve)
    {
        var wr = await _db.SavingsWithdrawalRequests.FirstOrDefaultAsync(w => w.Id == id && w.Status == WithdrawalRequestStatus.Pending);
        if (wr is null) return RedirectToAction(nameof(Index));

        wr.Status = approve ? WithdrawalRequestStatus.Approved : WithdrawalRequestStatus.Rejected;
        wr.ApprovedBy = _tenant.UserName ?? "system";
        wr.ApprovedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Withdrawal {wr.RequestCode} {(approve ? "Approved" : "Rejected")}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    public async Task<IActionResult> DisburseWithdrawal(Guid id)
    {
        var wr = await _db.SavingsWithdrawalRequests.Include(w => w.SavingsAccount).FirstOrDefaultAsync(w => w.Id == id && w.Status == WithdrawalRequestStatus.Approved);
        if (wr is null || wr.SavingsAccount is null || wr.Amount > wr.SavingsAccount.Balance)
        {
            TempData["Error"] = "Cannot disburse withdrawal.";
            return RedirectToAction(nameof(Index));
        }

        wr.SavingsAccount.Balance -= wr.Amount;
        wr.Status = WithdrawalRequestStatus.Disbursed;
        wr.DisbursedBy = _tenant.UserName ?? "system";
        wr.DisbursedAtUtc = DateTime.UtcNow;

        var seq = await _db.SavingsTransactions.CountAsync() + 1;
        var refNo = $"STX-{DateTime.UtcNow.Year}-{seq:D4}";
        while (await _db.SavingsTransactions.AnyAsync(t => t.RefNo == refNo)) { seq++; refNo = $"STX-{DateTime.UtcNow.Year}-{seq:D4}"; }

        _db.SavingsTransactions.Add(new SavingsTransaction
        {
            TenantId = _tenant.TenantId, BranchId = wr.BranchId, SavingsAccountId = wr.SavingsAccountId, MemberId = wr.MemberId,
            RefNo = refNo, Type = SavingsTransactionType.Withdrawal, Amount = wr.Amount, BalanceAfter = wr.SavingsAccount.Balance,
            PaymentMethod = "Cash", PerformedBy = _tenant.UserName ?? "system", Remarks = $"Disbursed withdrawal {wr.RequestCode}"
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Withdrawal {wr.RequestCode} disbursed (৳ {wr.Amount:N2}).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    public async Task<IActionResult> PostBatchInterest(decimal ratePercent, int periodMonths, decimal minBalance)
    {
        var eligible = await _db.SavingsAccounts.Where(a => a.IsActive && a.Balance >= minBalance).ToListAsync();
        if (!eligible.Any() || ratePercent <= 0 || periodMonths <= 0)
        {
            TempData["Error"] = "No eligible accounts or invalid rate/period.";
            return RedirectToAction(nameof(Index));
        }

        var runSeq = await _db.SavingsInterestRuns.CountAsync() + 1;
        var runCode = $"INT-{DateTime.UtcNow.Year}-{runSeq:D4}";
        var txSeq = await _db.SavingsTransactions.CountAsync() + 1;
        decimal totInt = 0m;

        foreach (var acc in eligible)
        {
            var interest = Math.Round(acc.Balance * (ratePercent / 100m) * (periodMonths / 12m), 2, MidpointRounding.AwayFromZero);
            if (interest <= 0m) continue;
            acc.Balance += interest;
            totInt += interest;
            _db.SavingsTransactions.Add(new SavingsTransaction
            {
                TenantId = _tenant.TenantId, BranchId = acc.BranchId, SavingsAccountId = acc.Id, MemberId = acc.MemberId,
                RefNo = $"STX-{DateTime.UtcNow.Year}-{txSeq++:D4}", Type = SavingsTransactionType.InterestCredit,
                Amount = interest, BalanceAfter = acc.Balance, PaymentMethod = "Journal",
                PerformedBy = _tenant.UserName ?? "system", Remarks = $"Batch interest {runCode}"
            });
        }

        _db.SavingsInterestRuns.Add(new SavingsInterestRun
        {
            TenantId = _tenant.TenantId, RunCode = runCode, AnnualRatePercent = ratePercent,
            PeriodMonths = periodMonths, AccountsCredited = eligible.Count, TotalInterestPosted = totInt,
            PostedBy = _tenant.UserName ?? "system"
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Posted batch interest {runCode}: ৳ {totInt:N2} across {eligible.Count} accounts.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Statement(Guid id)
    {
        var acc = await _db.SavingsAccounts.AsNoTracking()
            .Include(a => a.Member)
            .Include(a => a.Branch)
            .Include(a => a.Transactions)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (acc is null) return NotFound();

        ViewData["Title"] = $"Passbook Statement — {acc.AccountNo}";
        return View("~/Views/Savings/Statement.cshtml", acc);
    }
}
