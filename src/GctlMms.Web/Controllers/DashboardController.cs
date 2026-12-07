using System.Text.Json;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class DashboardController : Controller
{
    private readonly AppDbContext _db;

    public DashboardController(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        ViewData["Title"] = "Dashboard";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var members = await _db.Members.AsNoTracking().ToListAsync();
        var loans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member).Include(l => l.Branch).Include(l => l.ScheduleItems)
            .ToListAsync();
        var collections = await _db.LoanCollections.AsNoTracking()
            .Include(c => c.Member).Include(c => c.Branch)
            .Where(c => c.Status == CollectionStatus.Posted)
            .ToListAsync();
        var savingsAccts = await _db.SavingsAccounts.AsNoTracking().ToListAsync();
        var branches = await _db.Branches.AsNoTracking().OrderBy(b => b.BranchCode).ToListAsync();
        var branchCodeById = branches.ToDictionary(b => b.Id, b => b.BranchCode);
        var savingsTx = await _db.SavingsTransactions.AsNoTracking()
            .Include(t => t.Member)
            .ToListAsync();
        var withdrawals = await _db.SavingsWithdrawalRequests.AsNoTracking()
            .Include(w => w.Member)
            .Where(w => w.Status == WithdrawalRequestStatus.Pending || w.Status == WithdrawalRequestStatus.Approved)
            .ToListAsync();

        var totalMembers = members.Count;
        var activeMembers = members.Count(m => m.Status == MemberStatus.Active);
        var activeLoans = loans.Where(l => l.Status == LoanStatus.Active).ToList();
        var awaitingDisb = loans.Count(l => l.Status == LoanStatus.Approved);
        var totalDisbursed = loans.Where(l => l.Status == LoanStatus.Active || l.Status == LoanStatus.Closed).Sum(l => l.ApprovedAmount);

        decimal totalOutstanding = 0m, totalOverdue = 0m, par1Amt = 0m, par30Amt = 0m;
        foreach (var l in activeLoans)
        {
            var loanPrincipalOut = Math.Round(l.ScheduleItems.Sum(s => Math.Max(0m, s.PrincipalDue - s.PrincipalPaid)), 2);
            totalOutstanding += loanPrincipalOut;

            var unpaidDueItems = l.ScheduleItems
                .Where(s => s.Status != ScheduleItemStatus.Paid && s.Status != ScheduleItemStatus.Advance && s.DueDate < today)
                .ToList();

            totalOverdue += Math.Round(unpaidDueItems.Sum(s => Math.Max(0m, s.TotalDue - s.TotalPaid)), 2);

            if (unpaidDueItems.Count > 0)
            {
                var maxDpd = unpaidDueItems.Max(s => today.DayNumber - s.DueDate.DayNumber);
                if (maxDpd >= 1) par1Amt += loanPrincipalOut;
                if (maxDpd > 30) par30Amt += loanPrincipalOut;
            }
        }
        var par1Pct = totalOutstanding > 0m ? Math.Round(par1Amt * 100m / totalOutstanding, 1) : 0m;
        var par30Pct = totalOutstanding > 0m ? Math.Round(par30Amt * 100m / totalOutstanding, 1) : 0m;

        var todayCols = collections.Where(c => c.CollectionDate == today).ToList();
        var todayCollection = todayCols.Sum(c => c.TotalPaid);
        var todaySavings = savingsTx.Where(t => t.TransactionDate == today && t.Type == SavingsTransactionType.Deposit).Sum(t => t.Amount);
        var totalSavingsBal = savingsAccts.Sum(s => s.Balance);
        var pendingApps = loans.Count(l => l.Status == LoanStatus.Pending || l.Status == LoanStatus.Verified || l.Status == LoanStatus.Returned);
        var pendingWithdrawals = withdrawals.Count(w => w.Status == WithdrawalRequestStatus.Pending);
        var pendingKyc = members.Count(m => m.VerificationStatus == KycVerificationStatus.Pending);
        var pendingApprovals = pendingApps + pendingWithdrawals + pendingKyc;

        // Cash (1010) & Bank (1020) Balances from Posted Vouchers
        var cashAcc = await _db.ChartOfAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.AccountCode == "1010");
        var bankAcc = await _db.ChartOfAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.AccountCode == "1020");

        decimal cashBal = 0m;
        if (cashAcc is not null)
        {
            cashBal += await _db.VoucherLines
                .Where(v => v.AccountId == cashAcc.Id && v.Voucher != null && v.Voucher.Status == VoucherStatus.Posted)
                .SumAsync(v => (decimal?)(v.Debit - v.Credit)) ?? 0m;
        }
        decimal bankBal = 0m;
        if (bankAcc is not null)
        {
            bankBal += await _db.VoucherLines
                .Where(v => v.AccountId == bankAcc.Id && v.Voucher != null && v.Voucher.Status == VoucherStatus.Posted)
                .SumAsync(v => (decimal?)(v.Debit - v.Credit)) ?? 0m;
        }

        // Net Surplus / (Deficit) & Trial Balance Check from Posted Vouchers
        var postedLines = await _db.VoucherLines.AsNoTracking()
            .Include(v => v.Account)
            .Where(v => v.Voucher != null && v.Voucher.Status == VoucherStatus.Posted)
            .Select(v => new { Category = v.Account != null ? v.Account.Category : AccountCategory.Asset, v.Debit, v.Credit })
            .ToListAsync();
        var totalIncome = postedLines.Where(v => v.Category == AccountCategory.Income).Sum(v => v.Credit - v.Debit);
        var totalExpense = postedLines.Where(v => v.Category == AccountCategory.Expense).Sum(v => v.Debit - v.Credit);
        var netSurplus = Math.Round(totalIncome - totalExpense, 2);
        var isTrialBalanced = Math.Abs(postedLines.Sum(v => v.Debit - v.Credit)) < 0.01m;

        ViewBag.TotalMembers = totalMembers;
        ViewBag.ActiveMembers = activeMembers;
        ViewBag.ActiveRatio = totalMembers > 0 ? (int)Math.Round(activeMembers * 100.0 / totalMembers) : 0;
        ViewBag.ActiveLoansCount = activeLoans.Count;
        ViewBag.AwaitingDisbCount = awaitingDisb;
        ViewBag.TotalDisbursed = totalDisbursed;
        ViewBag.TotalOutstanding = totalOutstanding;
        ViewBag.TodayCollection = todayCollection;
        ViewBag.TodayColCount = todayCols.Count;
        ViewBag.TodaySavings = todaySavings;
        ViewBag.TotalSavings = totalSavingsBal;
        ViewBag.TotalOverdue = totalOverdue;
        ViewBag.Par1Pct = par1Pct;
        ViewBag.Par30Amt = par30Amt;
        ViewBag.Par30Pct = par30Pct;
        ViewBag.PendingApps = pendingApps;
        ViewBag.PendingApprovals = pendingApprovals;
        ViewBag.CashBalance = cashBal;
        ViewBag.BankBalance = bankBal;
        ViewBag.NetSurplus = netSurplus;
        ViewBag.IsTrialBalanced = isTrialBalanced;

        // 4 Charts Data
        ViewBag.BranchLabelsJson = JsonSerializer.Serialize(branches.Select(b => b.NameEn));
        ViewBag.BranchDisbJson = JsonSerializer.Serialize(branches.Select(b => loans.Where(l => l.BranchId == b.Id && (l.Status == LoanStatus.Active || l.Status == LoanStatus.Closed)).Sum(l => l.ApprovedAmount)));
        ViewBag.BranchColJson = JsonSerializer.Serialize(branches.Select(b => collections.Where(c => c.BranchId == b.Id).Sum(c => c.TotalPaid)));
        ViewBag.BranchSavJson = JsonSerializer.Serialize(branches.Select(b => savingsAccts.Where(s => s.BranchId == b.Id).Sum(s => s.Balance)));

        var monthLabels = new List<string>();
        var colSeries = new List<decimal>();
        var disbSeries = new List<decimal>();
        var savDepSeries = new List<decimal>();
        var savWithSeries = new List<decimal>();

        for (int i = 5; i >= 0; i--)
        {
            var mStart = new DateOnly(today.Year, today.Month, 1).AddMonths(-i);
            var mEnd = mStart.AddMonths(1).AddDays(-1);
            monthLabels.Add(mStart.ToString("MMM"));

            colSeries.Add(collections.Where(c => c.CollectionDate >= mStart && c.CollectionDate <= mEnd).Sum(c => c.TotalPaid));
            disbSeries.Add(loans.Where(l => l.DisbursedDate != null && l.DisbursedDate >= mStart && l.DisbursedDate <= mEnd).Sum(l => l.ApprovedAmount));
            savDepSeries.Add(savingsTx.Where(t => t.Type == SavingsTransactionType.Deposit && t.TransactionDate >= mStart && t.TransactionDate <= mEnd).Sum(t => t.Amount));
            savWithSeries.Add(savingsTx.Where(t => t.Type == SavingsTransactionType.Withdrawal && t.TransactionDate >= mStart && t.TransactionDate <= mEnd).Sum(t => t.Amount));
        }

        ViewBag.MonthLabelsJson = JsonSerializer.Serialize(monthLabels);
        ViewBag.MonthColJson = JsonSerializer.Serialize(colSeries);
        ViewBag.MonthDisbJson = JsonSerializer.Serialize(disbSeries);
        ViewBag.MonthSavDepJson = JsonSerializer.Serialize(savDepSeries);
        ViewBag.MonthSavWithJson = JsonSerializer.Serialize(savWithSeries);

        // Recent Transactions (merged)
        var recentTx = new List<DashboardTxRow>();
        recentTx.AddRange(collections.Select(c => new DashboardTxRow(c.CollectionDate, c.ReceiptNo, "Loan Collection", c.Member?.FullName ?? "-", c.Branch?.BranchCode ?? "-", c.TotalPaid, true)));
        recentTx.AddRange(savingsTx.Select(t => new DashboardTxRow(t.TransactionDate, t.RefNo, $"Savings {t.Type}", t.Member?.FullName ?? "-", branchCodeById.GetValueOrDefault(t.BranchId, "-"), t.Amount, t.Type == SavingsTransactionType.Deposit)));
        recentTx.AddRange(loans.Where(l => l.DisbursedDate != null).Select(l => new DashboardTxRow(l.DisbursedDate!.Value, l.LoanCode, "Loan Disbursement", l.Member?.FullName ?? "-", l.Branch?.BranchCode ?? "-", l.NetDisbursedAmount, false)));
        ViewBag.RecentTransactions = recentTx.OrderByDescending(x => x.Date).ThenByDescending(x => x.Ref).Take(8).ToList();

        // Pending Tasks & Approvals
        var tasks = new List<DashboardTaskRow>();
        foreach (var l in loans.Where(l => l.Status == LoanStatus.Pending || l.Status == LoanStatus.Verified))
            tasks.Add(new DashboardTaskRow("fa-file-signature text-primary", $"Approve Loan {l.LoanCode}", $"{l.Member?.FullName} • ৳ {l.RequestedAmount:N2}", "LoansMvc", "Approval", "Review"));
        foreach (var l in loans.Where(l => l.Status == LoanStatus.Approved))
            tasks.Add(new DashboardTaskRow("fa-money-bill-transfer text-success", $"Disburse Loan {l.LoanCode}", $"{l.Member?.FullName} • ৳ {l.ApprovedAmount:N2}", "LoansMvc", "Disbursement", "Disburse"));
        foreach (var w in withdrawals)
            tasks.Add(new DashboardTaskRow("fa-piggy-bank text-warning", $"Savings Withdrawal {w.RequestCode} ({w.Status})", $"{w.Member?.FullName} • ৳ {w.Amount:N2}", "SavingsMvc", "Withdrawals", "Process"));
        foreach (var m in members.Where(m => m.VerificationStatus == KycVerificationStatus.Pending))
            tasks.Add(new DashboardTaskRow("fa-user-check text-info", $"Verify Member {m.MemberCode}", $"{m.FullName} • NID {m.NidNumber}", "MembersMvc", "Verification", "Verify"));
        if (totalOverdue > 0m)
            tasks.Add(new DashboardTaskRow("fa-triangle-exclamation text-danger", "Recover Overdue Installments", $"Total Overdue: ৳ {totalOverdue:N2}", "CollectionsMvc", "Due", "View Due"));
        ViewBag.PendingTasks = tasks;

        return View();
    }
}

public record DashboardTxRow(DateOnly Date, string Ref, string Type, string MemberName, string BranchCode, decimal Amount, bool IsInflow);
public record DashboardTaskRow(string IconClass, string Title, string Meta, string Controller, string Action, string ButtonText);
