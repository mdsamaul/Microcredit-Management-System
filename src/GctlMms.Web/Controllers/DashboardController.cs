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
