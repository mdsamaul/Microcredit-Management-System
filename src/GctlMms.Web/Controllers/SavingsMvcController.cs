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

    public async Task<IActionResult> Index(string? tab = "accounts", Guid? accountId = null)
    {
        ViewData["Title"] = "Savings Management";
        var activeTab = tab is "periodic" or "deposit" or "withdraw" or "interest" or "balance" or "statement" ? tab : "accounts";
        ViewBag.ActiveTab = activeTab;
        ViewBag.Members = await _db.Members.AsNoTracking()
            .Include(m => m.Branch)
            .Where(m => m.Status == MemberStatus.Active)
            .OrderBy(m => m.MemberCode)
            .ToListAsync();

        var accounts = await _db.SavingsAccounts.AsNoTracking()
            .Include(a => a.Member)
            .Include(a => a.Branch)
            .OrderByDescending(a => a.CreatedAtUtc)
            .ToListAsync();

        ViewBag.Withdrawals = await _db.SavingsWithdrawalRequests.AsNoTracking()
            .Include(w => w.Member)
            .Include(w => w.SavingsAccount)
            .OrderByDescending(w => w.CreatedAtUtc)
            .Take(30)
            .ToListAsync();

        ViewBag.PendingWithdrawalsCount = await _db.SavingsWithdrawalRequests.AsNoTracking()
            .CountAsync(w => w.Status == WithdrawalRequestStatus.Pending);

        var savAcc2010 = await _db.ChartOfAccounts.AsNoTracking().FirstOrDefaultAsync(c => c.AccountCode == "2010");
        ViewBag.GlSavingsLiability = savAcc2010 is null
            ? 0m
            : await _db.VoucherLines
                .Where(v => v.AccountId == savAcc2010.Id && v.Voucher != null && v.Voucher.Status == VoucherStatus.Posted)
                .SumAsync(v => (decimal?)(v.Credit - v.Debit)) ?? 0m;

        var selectedAccId = accountId ?? accounts.FirstOrDefault()?.Id;
        ViewBag.SelectedAccountId = selectedAccId;
        var passbookList = selectedAccId.HasValue
            ? await _db.SavingsTransactions.AsNoTracking()
                .Where(t => t.SavingsAccountId == selectedAccId.Value)
                .OrderBy(t => t.TransactionDate)
                .ThenBy(t => t.CreatedAtUtc)
                .ToListAsync()
            : new List<SavingsTransaction>();
        ViewBag.PassbookTransactions = passbookList;

        var vchByRef = new Dictionary<string, string>();
        if (passbookList.Count > 0)
        {
            var accNo = accounts.FirstOrDefault(a => a.Id == selectedAccId)?.AccountNo ?? "";
            var vchs = await _db.Vouchers.AsNoTracking()
                .Where(v => v.Narration.Contains(accNo))
                .Select(v => new { v.VoucherNo, v.Narration })
                .ToListAsync();
            foreach (var tx in passbookList)
            {
                var match = vchs.FirstOrDefault(v => v.Narration.Contains(tx.RefNo));
                if (match is not null) vchByRef[tx.RefNo] = match.VoucherNo;
            }
        }
        ViewBag.VoucherNoByRef = vchByRef;

        var tenant = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == _tenant.TenantId);
        ViewBag.OrgName = tenant?.NameEn ?? "Surma Microcredit Management System";

        var txAgg = await _db.SavingsTransactions.AsNoTracking()
            .GroupBy(t => new { t.SavingsAccountId, t.Type })
            .Select(g => new { g.Key.SavingsAccountId, g.Key.Type, Total = g.Sum(x => x.Amount) })
            .ToListAsync();
        var depTotals = new Dictionary<Guid, decimal>();
        var wdrTotals = new Dictionary<Guid, decimal>();
        foreach (var row in txAgg)
        {
            if (row.Type == SavingsTransactionType.Withdrawal)
                wdrTotals[row.SavingsAccountId] = wdrTotals.GetValueOrDefault(row.SavingsAccountId, 0m) + row.Total;
            else
                depTotals[row.SavingsAccountId] = depTotals.GetValueOrDefault(row.SavingsAccountId, 0m) + row.Total;
        }
        ViewBag.AccountDepositTotals = depTotals;
        ViewBag.AccountWithdrawalTotals = wdrTotals;

        ViewBag.RecentDeposits = await _db.SavingsTransactions.AsNoTracking()
            .Include(t => t.Member)
            .Include(t => t.SavingsAccount)
            .Where(t => t.Type == SavingsTransactionType.Deposit)
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.CreatedAtUtc)
            .Take(25)
            .ToListAsync();

        ViewBag.InterestRuns = await _db.SavingsInterestRuns.AsNoTracking()
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(20)
            .ToListAsync();

        return View("~/Views/Savings/Index.cshtml", accounts);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> OpenAccount(Guid memberId, SavingsAccountType accountType, string collectionFrequency = "Weekly", decimal initialDeposit = 0m, DateOnly? openedDate = null)
    {
        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == memberId && m.Status == MemberStatus.Active);
        if (member is null) { TempData["Error"] = "Active member not found."; return RedirectToAction(nameof(Index)); }

        var seq = await _db.SavingsAccounts.CountAsync() + 1;
        var accNo = $"SAV-{DateTime.UtcNow.Year}-{seq:D4}";
        while (await _db.SavingsAccounts.AnyAsync(a => a.AccountNo == accNo)) { seq++; accNo = $"SAV-{DateTime.UtcNow.Year}-{seq:D4}"; }

        var freq = collectionFrequency is "Daily" or "Weekly" or "Monthly" ? collectionFrequency : "Weekly";
        var openDt = openedDate.HasValue && openedDate.Value != default ? openedDate.Value : DateOnly.FromDateTime(DateTime.UtcNow);
        var init = Math.Round(Math.Max(0m, initialDeposit), 2, MidpointRounding.AwayFromZero);
        var acc = new SavingsAccount
        {
            TenantId = _tenant.TenantId,
            BranchId = member.BranchId,
            MemberId = member.Id,
            AccountNo = accNo,
            AccountType = accountType,
            CollectionFrequency = freq,
            OpenedDate = openDt,
            Balance = init,
            IsActive = true
        };
        _db.SavingsAccounts.Add(acc);
        if (init > 0m)
        {
            var txSeq = await _db.SavingsTransactions.CountAsync() + 1;
            var refNo = $"STX-{DateTime.UtcNow.Year}-{txSeq:D4}";
            while (await _db.SavingsTransactions.AnyAsync(t => t.RefNo == refNo)) { txSeq++; refNo = $"STX-{DateTime.UtcNow.Year}-{txSeq:D4}"; }

            _db.SavingsTransactions.Add(new SavingsTransaction
            {
                TenantId = _tenant.TenantId, BranchId = member.BranchId, SavingsAccount = acc, MemberId = member.Id,
                RefNo = refNo, Type = SavingsTransactionType.Deposit,
                Amount = init, BalanceAfter = init, PaymentMethod = "Cash", PerformedBy = _tenant.UserName ?? "system",
                Remarks = "Initial opening deposit"
            });
            await PostGlVoucherAsync(member.BranchId, VoucherType.RV, "1010", "2010", init, $"Savings Opening Deposit ({refNo}) - {accNo}");
        }
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId, BranchId = member.BranchId, Module = "Savings",
            Action = "Opened Savings Account", RefId = accNo,
            ActorName = _tenant.UserName ?? "system", ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
            Details = $"Opened {accNo} ({accountType}) for {member.FullName}, Initial={init:N2}"
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Savings account {accNo} opened.";
        return RedirectToAction(nameof(Index), new { tab = "accounts" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    public async Task<IActionResult> Deposit(Guid savingsAccountId, decimal amount, string paymentMethod = "Cash", DateOnly? depositDate = null, string? collector = null, string? remarks = null)
    {
        var acc = await _db.SavingsAccounts.FirstOrDefaultAsync(a => a.Id == savingsAccountId && a.IsActive);
        if (acc is null || amount <= 0) { TempData["Error"] = "Invalid account or amount."; return RedirectToAction(nameof(Index), new { tab = "deposit" }); }

        var amt = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        var method = string.Equals(paymentMethod, "Bank", StringComparison.OrdinalIgnoreCase) ? "Bank" : "Cash";
        var txDate = depositDate.HasValue && depositDate.Value != default ? depositDate.Value : DateOnly.FromDateTime(DateTime.UtcNow);
        var performer = string.IsNullOrWhiteSpace(collector) ? (_tenant.UserName ?? "system") : collector.Trim();
        acc.Balance += amt;
        var seq = await _db.SavingsTransactions.CountAsync() + 1;
        var refNo = $"SRP-{DateTime.UtcNow.Year}-{seq:D4}";
        while (await _db.SavingsTransactions.AnyAsync(t => t.RefNo == refNo)) { seq++; refNo = $"SRP-{DateTime.UtcNow.Year}-{seq:D4}"; }

        _db.SavingsTransactions.Add(new SavingsTransaction
        {
            TenantId = _tenant.TenantId, BranchId = acc.BranchId, SavingsAccountId = acc.Id, MemberId = acc.MemberId,
            TransactionDate = txDate,
            RefNo = refNo, Type = SavingsTransactionType.Deposit, Amount = amt, BalanceAfter = acc.Balance,
            PaymentMethod = method, PerformedBy = performer,
            Remarks = string.IsNullOrWhiteSpace(remarks) ? "Regular savings deposit" : remarks.Trim()
        });
        await PostGlVoucherAsync(acc.BranchId, VoucherType.RV, method == "Bank" ? "1020" : "1010", "2010", amt, $"Savings Deposit ({refNo}) - {acc.AccountNo}");
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId, BranchId = acc.BranchId, Module = "Savings",
            Action = "Posted Savings Deposit", RefId = refNo,
            ActorName = _tenant.UserName ?? "system", ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
            Details = $"Deposited {amt:N2} via {method} into {acc.AccountNo}"
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Savings deposit {refNo} (৳ {amt:N2}) posted to Liability 2010!";
        return RedirectToAction(nameof(Index), new { tab = "deposit", accountId = acc.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    public async Task<IActionResult> PostBatchPeriodicDeposit(DateOnly depositDate, Guid[] selectedAccountIds, Guid[] accountIds, decimal[] amounts)
    {
        if (selectedAccountIds is null || selectedAccountIds.Length == 0)
        {
            TempData["Error"] = "Select at least one savings account.";
            return RedirectToAction(nameof(Index), new { tab = "periodic" });
        }

        var selectedSet = selectedAccountIds.ToHashSet();
        var amountById = new Dictionary<Guid, decimal>();
        for (int i = 0; i < accountIds.Length && i < amounts.Length; i++)
        {
            if (selectedSet.Contains(accountIds[i]) && amounts[i] > 0m)
                amountById[accountIds[i]] = Math.Round(amounts[i], 2, MidpointRounding.AwayFromZero);
        }

        if (amountById.Count == 0)
        {
            TempData["Error"] = "Enter a positive deposit amount for selected accounts.";
            return RedirectToAction(nameof(Index), new { tab = "periodic" });
        }

        var accounts = await _db.SavingsAccounts
            .Where(a => amountById.Keys.Contains(a.Id) && a.IsActive)
            .ToListAsync();

        var txDate = depositDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : depositDate;
        var seq = await _db.SavingsTransactions.CountAsync() + 1;
        decimal grandTotal = 0m;
        var byBranch = new Dictionary<Guid, decimal>();

        foreach (var acc in accounts)
        {
            var amt = amountById[acc.Id];
            acc.Balance += amt;
            grandTotal += amt;
            byBranch[acc.BranchId] = byBranch.GetValueOrDefault(acc.BranchId, 0m) + amt;

            var refNo = $"STX-{DateTime.UtcNow.Year}-{seq++:D4}";
            while (await _db.SavingsTransactions.AnyAsync(t => t.RefNo == refNo)) { refNo = $"STX-{DateTime.UtcNow.Year}-{seq++:D4}"; }

            _db.SavingsTransactions.Add(new SavingsTransaction
            {
                TenantId = _tenant.TenantId,
                BranchId = acc.BranchId,
                SavingsAccountId = acc.Id,
                MemberId = acc.MemberId,
                TransactionDate = txDate,
                RefNo = refNo,
                Type = SavingsTransactionType.Deposit,
                Amount = amt,
                BalanceAfter = acc.Balance,
                PaymentMethod = "Cash",
                PerformedBy = _tenant.UserName ?? "system",
                Remarks = $"Batch {acc.AccountType} savings deposit"
            });
        }

        foreach (var kv in byBranch)
        {
            await PostGlVoucherAsync(kv.Key, VoucherType.RV, "1010", "2010", kv.Value, $"Batch Daily/Weekly Savings Deposit ({txDate:yyyy-MM-dd})");
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = _tenant.BranchId ?? Guid.Empty,
            Module = "Savings",
            Action = "Posted Batch Periodic Savings",
            RefId = txDate.ToString("yyyy-MM-dd"),
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
            Details = $"Posted {accounts.Count} deposits totaling {grandTotal:N2}"
        });

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Posted {accounts.Count} periodic savings deposits totaling ৳ {grandTotal:N2}!";
        return RedirectToAction(nameof(Index), new { tab = "periodic" });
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
        var reqCode = $"WDR-{DateTime.UtcNow.Year}-{seq:D4}";
        _db.SavingsWithdrawalRequests.Add(new SavingsWithdrawalRequest
        {
            TenantId = _tenant.TenantId,
            BranchId = acc.BranchId,
            SavingsAccountId = acc.Id,
            MemberId = acc.MemberId,
            RequestCode = reqCode,
            Amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero),
            Reason = reason.Trim(),
            Status = WithdrawalRequestStatus.Pending,
            RequestedBy = _tenant.UserName ?? "system"
        });
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId, BranchId = acc.BranchId, Module = "Savings",
            Action = "Submitted Withdrawal Request", RefId = reqCode,
            ActorName = _tenant.UserName ?? "system", ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
            Details = $"Requested {amount:N2} from {acc.AccountNo}"
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Withdrawal {reqCode} submitted for Manager approval.";
        return RedirectToAction(nameof(Index), new { tab = "withdraw" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> ApproveWithdrawal(Guid id, bool approve)
    {
        var wr = await _db.SavingsWithdrawalRequests.FirstOrDefaultAsync(w => w.Id == id && w.Status == WithdrawalRequestStatus.Pending);
        if (wr is null) return RedirectToAction(nameof(Index), new { tab = "withdraw" });

        var currentActor = _tenant.UserName ?? "system";
        if (approve && string.Equals(wr.RequestedBy, currentActor, StringComparison.OrdinalIgnoreCase))
        {
            TempData["Error"] = "Maker-Checker violation: You cannot approve your own withdrawal request.";
            return RedirectToAction(nameof(Index), new { tab = "withdraw" });
        }

        wr.Status = approve ? WithdrawalRequestStatus.Approved : WithdrawalRequestStatus.Rejected;
        wr.ApprovedBy = currentActor;
        wr.ApprovedAtUtc = DateTime.UtcNow;
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId, BranchId = wr.BranchId, Module = "Savings",
            Action = approve ? "Approved Withdrawal" : "Rejected Withdrawal", RefId = wr.RequestCode,
            ActorName = currentActor, ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = $"Withdrawal {wr.RequestCode} ({wr.Amount:N2}) {(approve ? "Approved" : "Rejected")}"
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Withdrawal {wr.RequestCode} {(approve ? "Approved" : "Rejected")}.";
        return RedirectToAction(nameof(Index), new { tab = "withdraw" });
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
            return RedirectToAction(nameof(Index), new { tab = "withdraw" });
        }

        wr.SavingsAccount.Balance -= wr.Amount;
        wr.Status = WithdrawalRequestStatus.Disbursed;
        wr.DisbursedBy = _tenant.UserName ?? "system";
        wr.DisbursedAtUtc = DateTime.UtcNow;

        var seq = await _db.SavingsTransactions.CountAsync() + 1;
        var refNo = $"SWP-{DateTime.UtcNow.Year}-{seq:D4}";
        while (await _db.SavingsTransactions.AnyAsync(t => t.RefNo == refNo)) { seq++; refNo = $"SWP-{DateTime.UtcNow.Year}-{seq:D4}"; }

        _db.SavingsTransactions.Add(new SavingsTransaction
        {
            TenantId = _tenant.TenantId, BranchId = wr.BranchId, SavingsAccountId = wr.SavingsAccountId, MemberId = wr.MemberId,
            RefNo = refNo, Type = SavingsTransactionType.Withdrawal, Amount = wr.Amount, BalanceAfter = wr.SavingsAccount.Balance,
            PaymentMethod = "Cash", PerformedBy = _tenant.UserName ?? "system", Remarks = $"Disbursed withdrawal {wr.RequestCode}"
        });
        await PostGlVoucherAsync(wr.BranchId, VoucherType.PV, "2010", "1010", wr.Amount, $"Savings Withdrawal ({refNo}) - {wr.SavingsAccount.AccountNo}");
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId, BranchId = wr.BranchId, Module = "Savings",
            Action = "Disbursed Withdrawal", RefId = refNo,
            ActorName = _tenant.UserName ?? "system", ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
            Details = $"Paid {wr.Amount:N2} for {wr.RequestCode}"
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Withdrawal paid! Receipt {refNo} (৳ {wr.Amount:N2}).";
        return RedirectToAction(nameof(Index), new { tab = "withdraw" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    public async Task<IActionResult> PostBatchInterest(decimal ratePercent, int periodMonths, decimal minBalance, DateOnly? postingDate = null)
    {
        var eligible = await _db.SavingsAccounts.Where(a => a.IsActive && a.Balance >= minBalance).ToListAsync();
        if (!eligible.Any() || ratePercent <= 0 || periodMonths <= 0)
        {
            TempData["Error"] = "No eligible accounts or invalid rate/period.";
            return RedirectToAction(nameof(Index), new { tab = "interest" });
        }

        var postDate = postingDate.HasValue && postingDate.Value != default ? postingDate.Value : DateOnly.FromDateTime(DateTime.UtcNow);
        var runSeq = await _db.SavingsInterestRuns.CountAsync() + 1;
        var runCode = $"SINT-{DateTime.UtcNow.Year}-{runSeq:D4}";
        var txSeq = await _db.SavingsTransactions.CountAsync() + 1;
        decimal totInt = 0m;
        var byBranch = new Dictionary<Guid, decimal>();
        int creditedCount = 0;

        foreach (var acc in eligible)
        {
            var interest = Math.Round(acc.Balance * (ratePercent / 100m) * (periodMonths / 12m), 2, MidpointRounding.AwayFromZero);
            if (interest <= 0m) continue;
            acc.Balance += interest;
            totInt += interest;
            creditedCount++;
            byBranch[acc.BranchId] = byBranch.GetValueOrDefault(acc.BranchId, 0m) + interest;

            _db.SavingsTransactions.Add(new SavingsTransaction
            {
                TenantId = _tenant.TenantId, BranchId = acc.BranchId, SavingsAccountId = acc.Id, MemberId = acc.MemberId,
                TransactionDate = postDate,
                RefNo = $"SINT-RCP-{txSeq++:D4}", Type = SavingsTransactionType.InterestCredit,
                Amount = interest, BalanceAfter = acc.Balance, PaymentMethod = "Interest Credit",
                PerformedBy = _tenant.UserName ?? "system", Remarks = $"Savings interest ({runCode})"
            });
        }

        foreach (var kv in byBranch)
        {
            await PostGlVoucherAsync(kv.Key, VoucherType.JV, "5030", "2010", kv.Value, $"Savings Interest Credit ({runCode})", postDate);
        }

        _db.SavingsInterestRuns.Add(new SavingsInterestRun
        {
            TenantId = _tenant.TenantId, RunCode = runCode, AnnualRatePercent = ratePercent,
            PeriodMonths = periodMonths, AccountsCredited = creditedCount, TotalInterestPosted = totInt,
            PostedBy = _tenant.UserName ?? "system"
        });
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId, BranchId = _tenant.BranchId ?? Guid.Empty, Module = "Savings",
            Action = "Posted Batch Interest", RefId = runCode,
            ActorName = _tenant.UserName ?? "system", ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
            Details = $"Credited {totInt:N2} across {creditedCount} accounts ({ratePercent}% / {periodMonths}m)"
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Credited ৳ {totInt:N2} across {creditedCount} accounts ({runCode})!";
        return RedirectToAction(nameof(Index), new { tab = "interest" });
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

    public async Task<IActionResult> DepositReceipt(Guid id)
    {
        var tx = await _db.SavingsTransactions.AsNoTracking()
            .Include(t => t.Member)
            .Include(t => t.SavingsAccount!).ThenInclude(a => a.Branch)
            .FirstOrDefaultAsync(t => t.Id == id);
        if (tx is null) return NotFound();

        ViewData["Title"] = $"Savings Deposit Receipt — {tx.RefNo}";
        ViewBag.Tenant = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == _tenant.TenantId);
        return View("~/Views/Savings/DepositReceipt.cshtml", tx);
    }

    private async Task PostGlVoucherAsync(Guid branchId, VoucherType type, string debitCode, string creditCode, decimal amount, string narration, DateOnly? postingDate = null)
    {
        if (amount <= 0m) return;
        var coa = await _db.ChartOfAccounts.AsNoTracking()
            .Where(a => a.AccountCode == debitCode || a.AccountCode == creditCode)
            .ToDictionaryAsync(a => a.AccountCode, a => a.Id);

        if (!coa.TryGetValue(debitCode, out var drId) || !coa.TryGetValue(creditCode, out var crId)) return;

        var prefix = $"{type}-{DateTime.UtcNow:yyyyMMdd}-";
        var seq = await _db.Vouchers.CountAsync(v => v.VoucherNo.StartsWith(prefix)) + 1;
        var vNo = $"{prefix}{seq:D3}";
        while (await _db.Vouchers.AnyAsync(v => v.VoucherNo == vNo))
        {
            seq++;
            vNo = $"{prefix}{seq:D3}";
        }

        _db.Vouchers.Add(new Voucher
        {
            TenantId = _tenant.TenantId,
            BranchId = branchId,
            VoucherNo = vNo,
            VoucherType = type,
            PostingDate = postingDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
            Narration = narration,
            TotalDebit = amount,
            TotalCredit = amount,
            Status = VoucherStatus.Posted,
            PostedBy = _tenant.UserName ?? "system",
            Lines = new List<VoucherLine>
            {
                new() { TenantId = _tenant.TenantId, AccountId = drId, Debit = amount, Credit = 0m, Memo = narration },
                new() { TenantId = _tenant.TenantId, AccountId = crId, Debit = 0m, Credit = amount, Memo = narration }
            }
        });
    }
}
