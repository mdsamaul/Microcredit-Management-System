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
        ViewBag.TotalBranches = await _db.Branches.CountAsync(b => b.IsActive);
        ViewBag.TotalMembers = await _db.Members.CountAsync();
        ViewBag.ActiveMembers = await _db.Members.CountAsync(m => m.Status == MemberStatus.Active);
        ViewBag.ActiveLoans = await _db.Loans.CountAsync(l => l.Status == LoanStatus.Active);
        ViewBag.PendingLoans = await _db.Loans.CountAsync(l => l.Status == LoanStatus.Pending || l.Status == LoanStatus.Verified);
        ViewBag.TotalDisbursed = await _db.Loans
            .Where(l => l.Status == LoanStatus.Active || l.Status == LoanStatus.Closed)
            .SumAsync(l => (decimal?)l.ApprovedAmount) ?? 0m;
        ViewBag.TotalSavings = await _db.SavingsAccounts.SumAsync(s => (decimal?)s.Balance) ?? 0m;
        ViewBag.TotalCollected = await _db.LoanCollections
            .Where(c => c.Status == CollectionStatus.Posted)
            .SumAsync(c => (decimal?)c.TotalPaid) ?? 0m;

        // Branch Performance Chart Data
        var branches = await _db.Branches.AsNoTracking().OrderBy(b => b.BranchCode).ToListAsync();
        var loansByBranch = await _db.Loans.AsNoTracking()
            .Where(l => l.Status == LoanStatus.Active || l.Status == LoanStatus.Closed)
            .GroupBy(l => l.BranchId)
            .Select(g => new { BranchId = g.Key, Total = g.Sum(x => x.ApprovedAmount) })
            .ToDictionaryAsync(x => x.BranchId, x => x.Total);
        var savByBranch = await _db.SavingsAccounts.AsNoTracking()
            .GroupBy(s => s.BranchId)
            .Select(g => new { BranchId = g.Key, Total = g.Sum(x => x.Balance) })
            .ToDictionaryAsync(x => x.BranchId, x => x.Total);

        ViewBag.BranchLabelsJson = JsonSerializer.Serialize(branches.Select(b => b.NameEn));
        ViewBag.BranchDisbJson = JsonSerializer.Serialize(branches.Select(b => loansByBranch.GetValueOrDefault(b.Id, 0m)));
        ViewBag.BranchSavJson = JsonSerializer.Serialize(branches.Select(b => savByBranch.GetValueOrDefault(b.Id, 0m)));

        // Monthly Trend (Last 6 months)
        var now = DateOnly.FromDateTime(DateTime.UtcNow);
        var monthLabels = new List<string>();
        var colSeries = new List<decimal>();
        var disbSeries = new List<decimal>();
        var savDepSeries = new List<decimal>();

        for (int i = 5; i >= 0; i--)
        {
            var mStart = new DateOnly(now.Year, now.Month, 1).AddMonths(-i);
            var mEnd = mStart.AddMonths(1).AddDays(-1);
            monthLabels.Add(mStart.ToString("MMM yyyy"));

            colSeries.Add(await _db.LoanCollections
                .Where(c => c.Status == CollectionStatus.Posted && c.CollectionDate >= mStart && c.CollectionDate <= mEnd)
                .SumAsync(c => (decimal?)c.TotalPaid) ?? 0m);

            disbSeries.Add(await _db.Loans
                .Where(l => l.DisbursedDate != null && l.DisbursedDate >= mStart && l.DisbursedDate <= mEnd)
                .SumAsync(l => (decimal?)l.ApprovedAmount) ?? 0m);

            savDepSeries.Add(await _db.SavingsTransactions
                .Where(t => t.Type == SavingsTransactionType.Deposit && t.TransactionDate >= mStart && t.TransactionDate <= mEnd)
                .SumAsync(t => (decimal?)t.Amount) ?? 0m);
        }

        ViewBag.MonthLabelsJson = JsonSerializer.Serialize(monthLabels);
        ViewBag.MonthColJson = JsonSerializer.Serialize(colSeries);
        ViewBag.MonthDisbJson = JsonSerializer.Serialize(disbSeries);
        ViewBag.MonthSavJson = JsonSerializer.Serialize(savDepSeries);

        var recentLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .OrderByDescending(l => l.CreatedAtUtc)
            .Take(8)
            .ToListAsync();

        ViewBag.RecentAudits = await _db.AuditLogs.AsNoTracking()
            .OrderByDescending(a => a.TimestampUtc)
            .Take(8)
            .ToListAsync();

        return View(recentLoans);
    }
}
