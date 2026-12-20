using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.Cashier}")]
public class AccountingMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IAccountingService _accounting;

    public AccountingMvcController(AppDbContext db, ITenantContext tenant, IAccountingService accounting)
    {
        _db = db;
        _tenant = tenant;
        _accounting = accounting;
    }

    public async Task<IActionResult> Index(
        string? tab = "cashbook",
        string? code = "1010",
        Guid? branchId = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        string? search = null,
        int page = 1,
        int pageSize = 100,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Accounts & Finance";
        var activeTab = tab is "cashbook" or "ledger" or "vouchers" or "income-expense" or "bank" or "trial-balance" or "balance-sheet"
            ? tab
            : "cashbook";
        ViewBag.ActiveTab = activeTab;

        if (activeTab == "cashbook")
        {
            var cbResult = await _accounting.GetCashBookAsync(
                new CashBookFilterRequest(branchId, fromDate, toDate, search, page, pageSize), ct);
            if (!cbResult.Success && cbResult.StatusCode == 403)
                return Forbid();

            ViewBag.CashBookVm = new CashBookPageViewModel { CashBook = cbResult };
            ViewBag.AccountBalances = new Dictionary<Guid, AccountSumDto>();
            ViewBag.SelectedAccount = null;
            ViewBag.LedgerEntries = new List<LedgerEntryRow>();
            ViewBag.Branches = new List<Branch>();
            ViewBag.BankAccounts = new List<BankAccountDto>();
            ViewBag.BankTransactions = new List<BankTxRow>();
            ViewBag.Vouchers = new List<Voucher>();
            ViewBag.OrgName = cbResult.OrgName;
            return View("~/Views/Accounting/Index.cshtml", new List<ChartOfAccount>());
        }

        if (activeTab == "ledger")
        {
            var glResult = await _accounting.GetGeneralLedgerAsync(
                new GeneralLedgerFilterRequest(code, branchId, fromDate, toDate, search, page, pageSize), ct);
            if (!glResult.Success && glResult.StatusCode == 403)
                return Forbid();

            var canManageCoa = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Accountant);
            ViewBag.GeneralLedgerVm = new GeneralLedgerPageViewModel
            {
                GeneralLedger = glResult,
                CanManageCoa = canManageCoa
            };
            ViewBag.AccountBalances = new Dictionary<Guid, AccountSumDto>();
            ViewBag.SelectedAccount = null;
            ViewBag.LedgerEntries = new List<LedgerEntryRow>();
            ViewBag.Branches = new List<Branch>();
            ViewBag.BankAccounts = new List<BankAccountDto>();
            ViewBag.BankTransactions = new List<BankTxRow>();
            ViewBag.Vouchers = new List<Voucher>();
            ViewBag.OrgName = glResult.OrgName;
            return View("~/Views/Accounting/Index.cshtml", new List<ChartOfAccount>());
        }

        var coa = await _db.ChartOfAccounts.AsNoTracking().OrderBy(c => c.AccountCode).ToListAsync();
        var rawSums = await _db.VoucherLines.AsNoTracking()
            .Where(l => l.Voucher != null && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed))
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
                .Where(l => l.AccountId == selectedAcc.Id && l.Voucher != null && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed))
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

        var activeBranches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync();
        ViewBag.Branches = activeBranches;

        if (activeTab == "bank")
        {
            var bankAcc = coa.FirstOrDefault(a => a.AccountCode == "1020");
            var (bankAccounts, bankTxs) = await ComputeBankStateAsync(activeBranches, bankAcc?.Id);
            ViewBag.BankAccounts = bankAccounts;
            ViewBag.BankTransactions = bankTxs;
        }
        else
        {
            ViewBag.BankAccounts = new List<BankAccountDto>();
            ViewBag.BankTransactions = new List<BankTxRow>();
        }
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
    public async Task<IActionResult> CreateCoaAccount(string accountCode, string nameEn, AccountCategory category, CancellationToken ct = default)
    {
        var result = await _accounting.CreateCoaAccountAsync(new CreateCoaRequest(accountCode, nameEn, nameEn, category), ct);
        if (!result.Success)
        {
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index), new { tab = "ledger", code = result.AccountCode });
        }

        TempData["Success"] = $"Ledger account {result.AccountCode} ({result.NameEn}) created.";
        return RedirectToAction(nameof(Index), new { tab = "ledger", code = result.AccountCode });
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
    public async Task<IActionResult> PostBankTransaction(string txType, string primaryBankCode, string? destBankCode, decimal amount, DateOnly? txDate, string remarks)
    {
        if (amount <= 0m || string.IsNullOrWhiteSpace(remarks))
        {
            TempData["Error"] = "Enter a positive amount and remarks.";
            return RedirectToAction(nameof(Index), new { tab = "bank" });
        }

        var activeBranches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync();
        var cashAcc = await _db.ChartOfAccounts.AsNoTracking().FirstOrDefaultAsync(c => c.AccountCode == "1010");
        var bankAcc = await _db.ChartOfAccounts.AsNoTracking().FirstOrDefaultAsync(c => c.AccountCode == "1020");
        if (cashAcc is null || bankAcc is null)
        {
            TempData["Error"] = "Cash (1010) or Bank (1020) account not found.";
            return RedirectToAction(nameof(Index), new { tab = "bank" });
        }

        var (bankDefs, _) = await ComputeBankStateAsync(activeBranches, bankAcc.Id);
        var srcBank = bankDefs.FirstOrDefault(b => b.Code == primaryBankCode) ?? bankDefs.FirstOrDefault();
        if (srcBank is null)
        {
            TempData["Error"] = "Bank account not found.";
            return RedirectToAction(nameof(Index), new { tab = "bank" });
        }

        var amt = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        var vNo = await NextVoucherNoAsync(VoucherType.CV);
        var dt = txDate.HasValue && txDate.Value != default ? txDate.Value : DateOnly.FromDateTime(DateTime.UtcNow);
        var cleanRemarks = remarks.Trim();

        Guid drId, crId;
        string desc, actionLabel;

        if (string.Equals(txType, "Transfer", StringComparison.OrdinalIgnoreCase))
        {
            var dstBank = bankDefs.FirstOrDefault(b => b.Code == destBankCode);
            if (dstBank is null || dstBank.Code == srcBank.Code)
            {
                TempData["Error"] = "Select a different destination bank account for Inter-Bank Transfer.";
                return RedirectToAction(nameof(Index), new { tab = "bank" });
            }
            if (amt > srcBank.Balance)
            {
                TempData["Error"] = $"Insufficient source bank balance ({srcBank.BankName}: ৳ {srcBank.Balance:N2}).";
                return RedirectToAction(nameof(Index), new { tab = "bank" });
            }
            drId = bankAcc.Id;
            crId = bankAcc.Id;
            desc = $"Inter-Bank Transfer {srcBank.BankName} -> {dstBank.BankName}: {cleanRemarks}";
            actionLabel = "Inter-Bank Transfer (Contra)";
        }
        else
        {
            var isDeposit = string.Equals(txType, "Deposit", StringComparison.OrdinalIgnoreCase);
            if (!isDeposit && amt > srcBank.Balance)
            {
                TempData["Error"] = $"Insufficient bank account balance ({srcBank.BankName}: ৳ {srcBank.Balance:N2}).";
                return RedirectToAction(nameof(Index), new { tab = "bank" });
            }
            drId = isDeposit ? bankAcc.Id : cashAcc.Id;
            crId = isDeposit ? cashAcc.Id : bankAcc.Id;
            desc = isDeposit ? $"Bank Deposit to {srcBank.BankName}: {cleanRemarks}" : $"Bank Withdrawal from {srcBank.BankName}: {cleanRemarks}";
            actionLabel = isDeposit ? "Bank Deposit (Contra)" : "Bank Withdrawal (Contra)";
        }

        _db.Vouchers.Add(new Voucher
        {
            TenantId = _tenant.TenantId,
            BranchId = srcBank.BranchId,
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
            TenantId = _tenant.TenantId, BranchId = srcBank.BranchId, Module = "Accounts & Finance",
            Action = actionLabel, RefId = vNo,
            ActorName = _tenant.UserName ?? "system", ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
            Details = $"{vNo}: {amt:N2} — {desc}"
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = $"{actionLabel} posted ({vNo}: ৳ {amt:N2}).";
        return RedirectToAction(nameof(Index), new { tab = "bank" });
    }

    public async Task<IActionResult> Statements()
    {
        ViewData["Title"] = "Financial Statements (Trial Balance, Balance Sheet & Cash Book)";
        var accounts = await _db.ChartOfAccounts.AsNoTracking().OrderBy(a => a.AccountCode).ToListAsync();
        var sums = await _db.VoucherLines.AsNoTracking()
            .Where(l => l.Voucher != null && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed))
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId);

        ViewBag.AccountSums = sums;
        var cashAcc = accounts.FirstOrDefault(a => a.AccountCode == "1010");
        ViewBag.CashLines = cashAcc is null
            ? new List<VoucherLine>()
            : await _db.VoucherLines.AsNoTracking()
                .Include(l => l.Voucher)
                .Where(l => l.AccountId == cashAcc.Id && l.Voucher != null && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed))
                .OrderBy(l => l.Voucher!.PostingDate).ThenBy(l => l.CreatedAtUtc)
                .ToListAsync();

        return View("~/Views/Accounting/Statements.cshtml", accounts);
    }

    private async Task<(List<BankAccountDto> Accounts, List<BankTxRow> Transactions)> ComputeBankStateAsync(List<Branch> activeBranches, Guid? bankAccountId)
    {
        var bankDefs = BuildBankDefs(activeBranches);
        var bankBalances = bankDefs.ToDictionary(b => b.Code, _ => 0m);
        var bankTxs = new List<BankTxRow>();

        if (bankAccountId.HasValue)
        {
            var bLines = await _db.VoucherLines.AsNoTracking()
                .Include(l => l.Voucher!).ThenInclude(v => v.Branch)
                .Where(l => l.AccountId == bankAccountId.Value && l.Voucher != null && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed))
                .OrderBy(l => l.Voucher!.PostingDate).ThenBy(l => l.CreatedAtUtc)
                .ToListAsync();

            var seenTransfers = new HashSet<Guid>();
            foreach (var l in bLines)
            {
                var v = l.Voucher!;
                var narr = string.IsNullOrWhiteSpace(l.Memo) ? v.Narration : l.Memo;
                var brCode = v.Branch?.BranchCode ?? "";

                if (narr.StartsWith("Inter-Bank Transfer ", StringComparison.OrdinalIgnoreCase))
                {
                    var arrowIdx = narr.IndexOf("->", StringComparison.Ordinal);
                    var colonIdx = narr.IndexOf(':', Math.Max(0, arrowIdx));
                    var srcName = arrowIdx > 20 ? narr[20..arrowIdx].Trim() : "";
                    var dstName = (arrowIdx > 0 && colonIdx > arrowIdx) ? narr[(arrowIdx + 2)..colonIdx].Trim() : "";
                    var srcBank = bankDefs.FirstOrDefault(b => string.Equals(b.BankName, srcName, StringComparison.OrdinalIgnoreCase));
                    var dstBank = bankDefs.FirstOrDefault(b => string.Equals(b.BankName, dstName, StringComparison.OrdinalIgnoreCase));
                    if (l.Credit > 0 && srcBank != null) bankBalances[srcBank.Code] -= l.Credit;
                    if (l.Debit > 0 && dstBank != null) bankBalances[dstBank.Code] += l.Debit;

                    if (seenTransfers.Add(v.Id))
                    {
                        var rem = colonIdx > 0 ? narr[(colonIdx + 1)..].Trim() : narr;
                        bankTxs.Add(new BankTxRow(v.PostingDate, v.VoucherNo, $"{srcBank?.BankName ?? srcName} → {dstBank?.BankName ?? dstName}", "Transfer", l.Debit > 0 ? l.Debit : l.Credit, rem));
                    }
                }
                else
                {
                    var matched = bankDefs.FirstOrDefault(b => narr.Contains(b.BankName, StringComparison.OrdinalIgnoreCase))
                                  ?? bankDefs.FirstOrDefault(b => string.Equals(b.BranchCode, brCode, StringComparison.OrdinalIgnoreCase))
                                  ?? bankDefs.FirstOrDefault();
                    if (matched != null)
                    {
                        bankBalances[matched.Code] += (l.Debit - l.Credit);
                    }

                    var isDep = l.Debit > 0;
                    var amt = isDep ? l.Debit : l.Credit;
                    var cleanRem = narr;
                    var cIdx = narr.IndexOf(':');
                    if (cIdx > 0 && (narr.StartsWith("Bank Deposit", StringComparison.OrdinalIgnoreCase) || narr.StartsWith("Bank Withdrawal", StringComparison.OrdinalIgnoreCase)))
                        cleanRem = narr[(cIdx + 1)..].Trim();

                    bankTxs.Add(new BankTxRow(v.PostingDate, v.VoucherNo, matched?.BankName ?? "Cash at Bank", isDep ? "Deposit" : "Withdrawal", amt, cleanRem));
                }
            }
        }

        return (bankDefs.Select(b => b with { Balance = bankBalances[b.Code] }).ToList(), bankTxs.OrderByDescending(t => t.Date).ToList());
    }

    private static List<BankAccountDto> BuildBankDefs(List<Branch> branches)
    {
        var presets = new (string Code, string BankName, string AccountNo, string BranchSub, string BranchCode)[]
        {
            ("BNK-01", "Sonali Bank PLC", "0104200018492", "Mirpur Corporate", "BR-01"),
            ("BNK-02", "Dutch-Bangla Bank PLC", "1151100049381", "Agrabad Branch", "BR-02"),
            ("BNK-03", "Islami Bank Bangladesh PLC", "2050142010039", "Zindabazar Branch", "BR-03")
        };
        var fallbackId = branches.FirstOrDefault()?.Id ?? Guid.Empty;
        return presets.Select(p =>
        {
            var br = branches.FirstOrDefault(b => string.Equals(b.BranchCode, p.BranchCode, StringComparison.OrdinalIgnoreCase));
            return new BankAccountDto(p.Code, p.BankName, p.AccountNo, p.BranchSub, p.BranchCode, br?.Id ?? fallbackId, 0m);
        }).ToList();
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
public record BankAccountDto(string Code, string BankName, string AccountNo, string BranchSub, string BranchCode, Guid BranchId, decimal Balance);
public record BankTxRow(DateOnly Date, string RefNo, string BankName, string TxType, decimal Amount, string Remarks);
