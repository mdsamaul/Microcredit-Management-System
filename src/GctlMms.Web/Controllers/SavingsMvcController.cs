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
}
