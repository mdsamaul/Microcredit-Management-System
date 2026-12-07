using GctlMms.Application.Common.Interfaces;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.Cashier}")]
public class AccountingMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public AccountingMvcController(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IActionResult> Index(string? tab = "cashbook", string? code = "1010")
    {
        ViewData["Title"] = "Accounts & Finance";
        var activeTab = tab is "cashbook" or "ledger" or "vouchers" or "income-expense" or "bank" or "trial-balance" or "balance-sheet"
            ? tab
            : "cashbook";
        ViewBag.ActiveTab = activeTab;

        var coa = await _db.ChartOfAccounts.AsNoTracking().OrderBy(c => c.AccountCode).ToListAsync();
        var rawSums = await _db.VoucherLines.AsNoTracking()
            .Where(l => l.Voucher != null && l.Voucher.Status == VoucherStatus.Posted)
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId, x => new AccountSumDto(x.Dr, x.Cr));

        var balances = new Dictionary<Guid, AccountSumDto>();
        foreach (var a in coa)
        {
            rawSums.TryGetValue(a.Id, out var s);
            balances[a.Id] = s ?? new AccountSumDto(0m, 0m);
        }
        ViewBag.AccountBalances = balances;

        var targetCode = activeTab == "cashbook" ? "1010" : (activeTab == "bank" ? "1020" : (string.IsNullOrWhiteSpace(code) ? "1010" : code.Trim()));
        var selectedAcc = coa.FirstOrDefault(a => a.AccountCode == targetCode) ?? coa.FirstOrDefault();
        ViewBag.SelectedAccount = selectedAcc;

        var entries = selectedAcc is null
            ? new List<LedgerEntryRow>()
            : await _db.VoucherLines.AsNoTracking()
                .Include(l => l.Voucher!).ThenInclude(v => v.Branch)
                .Where(l => l.AccountId == selectedAcc.Id && l.Voucher != null && l.Voucher.Status == VoucherStatus.Posted)
                .OrderBy(l => l.Voucher!.PostingDate).ThenBy(l => l.CreatedAtUtc)
                .Select(l => new LedgerEntryRow(
                    l.Voucher!.PostingDate,
                    l.Voucher.VoucherNo,
                    l.Voucher.Branch != null ? l.Voucher.Branch.NameEn : "-",
                    string.IsNullOrWhiteSpace(l.Memo) ? l.Voucher.Narration : l.Memo,
                    l.Debit,
                    l.Credit))
                .ToListAsync();
        ViewBag.LedgerEntries = entries;

        ViewBag.Branches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync();
        ViewBag.Vouchers = await _db.Vouchers.AsNoTracking()
            .Include(v => v.Branch)
            .Include(v => v.Lines).ThenInclude(l => l.Account)
            .OrderByDescending(v => v.PostingDate).ThenByDescending(v => v.CreatedAtUtc)
            .Take(50)
            .ToListAsync();

        var tenant = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == _tenant.TenantId);
        ViewBag.OrgName = tenant?.NameEn ?? "Surma Microcredit Management System";

        return View("~/Views/Accounting/Index.cshtml", coa);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> PostVoucher(
        Guid branchId,
        VoucherType voucherType,
        DateOnly? postingDate,
        string narration,
        List<Guid> accountIds,
        List<decimal> debits,
        List<decimal> credits,
        List<string?>? memos)
    {
        if (string.IsNullOrWhiteSpace(narration) || accountIds is null || accountIds.Count < 2)
        {
            TempData["Error"] = "Narration and at least 2 voucher lines are required.";
            return RedirectToAction(nameof(Index), new { tab = "vouchers" });
        }

        var lines = new List<VoucherLine>();
        for (int i = 0; i < accountIds.Count; i++)
        {
            var dr = i < debits.Count ? Math.Round(Math.Max(0m, debits[i]), 2, MidpointRounding.AwayFromZero) : 0m;
            var cr = i < credits.Count ? Math.Round(Math.Max(0m, credits[i]), 2, MidpointRounding.AwayFromZero) : 0m;
            if (dr == 0m && cr == 0m) continue;
            if (dr > 0m && cr > 0m)
            {
                TempData["Error"] = "A voucher line cannot have both Debit and Credit amounts.";
                return RedirectToAction(nameof(Index), new { tab = "vouchers" });
            }
            var memo = memos != null && i < memos.Count && !string.IsNullOrWhiteSpace(memos[i])
                ? memos[i]!.Trim()
                : narration.Trim();
            lines.Add(new VoucherLine
            {
                TenantId = _tenant.TenantId,
                AccountId = accountIds[i],
                Debit = dr,
                Credit = cr,
                Memo = memo
            });
        }

        var totalDr = lines.Sum(l => l.Debit);
        var totalCr = lines.Sum(l => l.Credit);
        if (lines.Count < 2 || totalDr <= 0m || Math.Abs(totalDr - totalCr) >= 0.01m)
        {
            TempData["Error"] = $"Voucher must have at least 2 active lines and Total Debit (৳ {totalDr:N2}) must equal Total Credit (৳ {totalCr:N2}).";
            return RedirectToAction(nameof(Index), new { tab = "vouchers" });
        }

        var voucherNo = await NextVoucherNoAsync(voucherType);
        var postDate = postingDate ?? DateOnly.FromDateTime(DateTime.UtcNow);

        _db.Vouchers.Add(new Voucher
        {
            TenantId = _tenant.TenantId,
            BranchId = branchId,
            VoucherNo = voucherNo,
            VoucherType = voucherType,
            PostingDate = postDate,
            Narration = narration.Trim(),
            TotalDebit = totalDr,
            TotalCredit = totalCr,
            Status = VoucherStatus.Posted,
            PostedBy = _tenant.UserName ?? "system",
            Lines = lines
        });
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId, BranchId = branchId, Module = "Accounts & Finance",
            Action = $"Posted {voucherType} Voucher", RefId = voucherNo,
            ActorName = _tenant.UserName ?? "system", ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
            Details = $"{voucherNo}: {totalDr:N2} — {narration.Trim()}"
        });

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Voucher {voucherNo} posted successfully (৳ {totalDr:N2})!";
        return RedirectToAction(nameof(Index), new { tab = "vouchers" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> PostSimpleVoucher(Guid branchId, VoucherType voucherType, Guid debitAccountId, Guid creditAccountId, decimal amount, string narration)
    {
        if (amount <= 0 || debitAccountId == creditAccountId || string.IsNullOrWhiteSpace(narration))
        {
            TempData["Error"] = "Select distinct Debit & Credit accounts, positive amount, and narration.";
            return RedirectToAction(nameof(Index), new { tab = "vouchers" });
        }

        var amt = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        var voucherNo = await NextVoucherNoAsync(voucherType);

        _db.Vouchers.Add(new Voucher
        {
            TenantId = _tenant.TenantId,
            BranchId = branchId,
            VoucherNo = voucherNo,
            VoucherType = voucherType,
            PostingDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Narration = narration.Trim(),
            TotalDebit = amt,
            TotalCredit = amt,
            Status = VoucherStatus.Posted,
            PostedBy = _tenant.UserName ?? "system",
            Lines = new List<VoucherLine>
            {
                new() { TenantId = _tenant.TenantId, AccountId = debitAccountId, Debit = amt, Credit = 0m, Memo = narration.Trim() },
                new() { TenantId = _tenant.TenantId, AccountId = creditAccountId, Debit = 0m, Credit = amt, Memo = narration.Trim() }
            }
        });
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId, BranchId = branchId, Module = "Accounts & Finance",
            Action = $"Posted {voucherType} Voucher", RefId = voucherNo,
            ActorName = _tenant.UserName ?? "system", ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
            Details = $"{voucherNo}: {amt:N2} — {narration.Trim()}"
        });

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Voucher {voucherNo} posted (৳ {amt:N2}).";
        return RedirectToAction(nameof(Index), new { tab = "vouchers" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    public async Task<IActionResult> ReverseVoucher(Guid id, string reason)
    {
        var orig = await _db.Vouchers.Include(v => v.Lines).FirstOrDefaultAsync(v => v.Id == id);
        if (orig is null || orig.Status == VoucherStatus.Reversed) return RedirectToAction(nameof(Index), new { tab = "vouchers" });

        var revNo = await NextVoucherNoAsync(VoucherType.JV);

        _db.Vouchers.Add(new Voucher
        {
            TenantId = _tenant.TenantId,
            BranchId = orig.BranchId,
            VoucherNo = revNo,
            VoucherType = VoucherType.JV,
            PostingDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Narration = $"Reversal of {orig.VoucherNo}: {(string.IsNullOrWhiteSpace(reason) ? "Audit correction" : reason.Trim())}",
            ReferenceNo = orig.VoucherNo,
            TotalDebit = orig.TotalCredit,
            TotalCredit = orig.TotalDebit,
            Status = VoucherStatus.Posted,
            PostedBy = _tenant.UserName ?? "system",
            ReversedVoucherId = orig.Id,
            Lines = orig.Lines.Select(l => new VoucherLine
            {
                TenantId = _tenant.TenantId,
                AccountId = l.AccountId,
                Debit = l.Credit,
                Credit = l.Debit,
                Memo = $"Reversal: {l.Memo}"
            }).ToList()
        });

        orig.Status = VoucherStatus.Reversed;
        orig.ReversalReason = string.IsNullOrWhiteSpace(reason) ? "Audit correction" : reason.Trim();
        orig.ReversedAtUtc = DateTime.UtcNow;

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId, BranchId = orig.BranchId, Module = "Accounts & Finance",
            Action = "Reversed Voucher", RefId = orig.VoucherNo,
            ActorName = _tenant.UserName ?? "system", ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
            Details = $"Reversed {orig.VoucherNo} via {revNo}. Reason: {orig.ReversalReason}"
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Voucher {orig.VoucherNo} reversed via {revNo}.";
        return RedirectToAction(nameof(Index), new { tab = "vouchers" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    public async Task<IActionResult> CreateCoaAccount(string accountCode, string nameEn, AccountCategory category)
    {
        var code = (accountCode ?? "").Trim();
        var name = (nameEn ?? "").Trim();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            TempData["Error"] = "Account code and name are required.";
            return RedirectToAction(nameof(Index), new { tab = "ledger" });
        }

        if (await _db.ChartOfAccounts.AnyAsync(a => a.AccountCode == code))
        {
            TempData["Error"] = $"Account code {code} already exists.";
            return RedirectToAction(nameof(Index), new { tab = "ledger", code });
        }

        _db.ChartOfAccounts.Add(new ChartOfAccount
        {
            TenantId = _tenant.TenantId,
            AccountCode = code,
            NameEn = name,
            NameBn = name,
            Category = category,
            IsSystemAccount = false,
            IsActive = true
        });
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId, BranchId = _tenant.BranchId ?? Guid.Empty, Module = "Accounts & Finance",
            Action = "Added COA Account", RefId = code,
            ActorName = _tenant.UserName ?? "system", ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
            Details = $"Added {code} — {name} ({category})"
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Ledger account {code} ({name}) created.";
        return RedirectToAction(nameof(Index), new { tab = "ledger", code });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> PostIncomeOrExpense(string entryType, Guid branchId, Guid categoryAccountId, Guid cashBankAccountId, decimal amount, string description)
    {
        if (amount <= 0m || string.IsNullOrWhiteSpace(description))
        {
            TempData["Error"] = "Enter a positive amount and description.";
            return RedirectToAction(nameof(Index), new { tab = "income-expense" });
        }

        var amt = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        var isIncome = string.Equals(entryType, "Income", StringComparison.OrdinalIgnoreCase);
        var vType = isIncome ? VoucherType.RV : VoucherType.PV;
        var vNo = await NextVoucherNoAsync(vType);
        var drAcc = isIncome ? cashBankAccountId : categoryAccountId;
        var crAcc = isIncome ? categoryAccountId : cashBankAccountId;

        _db.Vouchers.Add(new Voucher
        {
            TenantId = _tenant.TenantId,
            BranchId = branchId,
            VoucherNo = vNo,
            VoucherType = vType,
            PostingDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Narration = description.Trim(),
            TotalDebit = amt,
            TotalCredit = amt,
            Status = VoucherStatus.Posted,
            PostedBy = _tenant.UserName ?? "system",
            Lines = new List<VoucherLine>
            {
                new() { TenantId = _tenant.TenantId, AccountId = drAcc, Debit = amt, Credit = 0m, Memo = description.Trim() },
                new() { TenantId = _tenant.TenantId, AccountId = crAcc, Debit = 0m, Credit = amt, Memo = description.Trim() }
            }
        });
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId, BranchId = branchId, Module = "Accounts & Finance",
            Action = isIncome ? "Posted Income Entry" : "Posted Expense Entry", RefId = vNo,
            ActorName = _tenant.UserName ?? "system", ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
            Details = $"{vNo}: {amt:N2} — {description.Trim()}"
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = $"{(isIncome ? "Income" : "Expense")} recorded ({vNo}: ৳ {amt:N2}).";
        return RedirectToAction(nameof(Index), new { tab = "income-expense" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> PostBankTransaction(string txType, Guid branchId, decimal amount, DateOnly? txDate, string remarks)
    {
        if (amount <= 0m || string.IsNullOrWhiteSpace(remarks))
        {
            TempData["Error"] = "Enter a positive amount and remarks.";
            return RedirectToAction(nameof(Index), new { tab = "bank" });
        }

        var cashAcc = await _db.ChartOfAccounts.AsNoTracking().FirstOrDefaultAsync(c => c.AccountCode == "1010");
        var bankAcc = await _db.ChartOfAccounts.AsNoTracking().FirstOrDefaultAsync(c => c.AccountCode == "1020");
        if (cashAcc is null || bankAcc is null)
        {
            TempData["Error"] = "Cash (1010) or Bank (1020) account not found.";
            return RedirectToAction(nameof(Index), new { tab = "bank" });
        }

        var amt = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        var isDeposit = string.Equals(txType, "Deposit", StringComparison.OrdinalIgnoreCase);
        var drId = isDeposit ? bankAcc.Id : cashAcc.Id;
        var crId = isDeposit ? cashAcc.Id : bankAcc.Id;
        var vNo = await NextVoucherNoAsync(VoucherType.CV);
        var dt = txDate.HasValue && txDate.Value != default ? txDate.Value : DateOnly.FromDateTime(DateTime.UtcNow);
        var desc = $"Bank {(isDeposit ? "Deposit" : "Withdrawal")}: {remarks.Trim()}";

        _db.Vouchers.Add(new Voucher
        {
            TenantId = _tenant.TenantId,
            BranchId = branchId,
            VoucherNo = vNo,
            VoucherType = VoucherType.CV,
            PostingDate = dt,
            Narration = desc,
            TotalDebit = amt,
            TotalCredit = amt,
            Status = VoucherStatus.Posted,
            PostedBy = _tenant.UserName ?? "system",
            Lines = new List<VoucherLine>
            {
                new() { TenantId = _tenant.TenantId, AccountId = drId, Debit = amt, Credit = 0m, Memo = desc },
                new() { TenantId = _tenant.TenantId, AccountId = crId, Debit = 0m, Credit = amt, Memo = desc }
            }
        });
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId, BranchId = branchId, Module = "Accounts & Finance",
            Action = isDeposit ? "Bank Deposit (Contra)" : "Bank Withdrawal (Contra)", RefId = vNo,
            ActorName = _tenant.UserName ?? "system", ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
            Details = $"{vNo}: {amt:N2} — {remarks.Trim()}"
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Bank {(isDeposit ? "Deposit" : "Withdrawal")} posted ({vNo}: ৳ {amt:N2}).";
        return RedirectToAction(nameof(Index), new { tab = "bank" });
    }

    public async Task<IActionResult> Statements()
    {
        ViewData["Title"] = "Financial Statements (Trial Balance, Balance Sheet & Cash Book)";
        var accounts = await _db.ChartOfAccounts.AsNoTracking().OrderBy(a => a.AccountCode).ToListAsync();
        var sums = await _db.VoucherLines.AsNoTracking()
            .Where(l => l.Voucher != null && l.Voucher.Status == VoucherStatus.Posted)
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId);

        ViewBag.AccountSums = sums;
        var cashAcc = accounts.FirstOrDefault(a => a.AccountCode == "1010");
        ViewBag.CashLines = cashAcc is null
            ? new List<VoucherLine>()
            : await _db.VoucherLines.AsNoTracking()
                .Include(l => l.Voucher)
                .Where(l => l.AccountId == cashAcc.Id && l.Voucher != null && l.Voucher.Status == VoucherStatus.Posted)
                .OrderBy(l => l.Voucher!.PostingDate).ThenBy(l => l.CreatedAtUtc)
                .ToListAsync();

        return View("~/Views/Accounting/Statements.cshtml", accounts);
    }

    private async Task<string> NextVoucherNoAsync(VoucherType type)
    {
        var prefix = $"{type}-{DateTime.UtcNow.Year}-";
        var seq = await _db.Vouchers.CountAsync(v => v.VoucherNo.StartsWith(prefix)) + 1;
        var vNo = $"{prefix}{seq:D4}";
        while (await _db.Vouchers.AnyAsync(v => v.VoucherNo == vNo))
        {
            seq++;
            vNo = $"{prefix}{seq:D4}";
        }
        return vNo;
    }
}

public record AccountSumDto(decimal Dr, decimal Cr);
public record LedgerEntryRow(DateOnly Date, string VoucherNo, string BranchName, string Narration, decimal Debit, decimal Credit);
