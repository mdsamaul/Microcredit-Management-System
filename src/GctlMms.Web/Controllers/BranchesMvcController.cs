using GctlMms.Application.Common.Interfaces;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class BranchesMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public BranchesMvcController(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IActionResult> Index()
    {
        ViewData["Title"] = "Branch Management";
        var branches = await _db.Branches.AsNoTracking().OrderBy(b => b.BranchCode).ToListAsync();
        var members = await _db.Members.AsNoTracking().ToListAsync();
        var loans = await _db.Loans.AsNoTracking().Include(l => l.ScheduleItems).ToListAsync();
        var savings = await _db.SavingsAccounts.AsNoTracking().ToListAsync();
        var cashAcc = await _db.ChartOfAccounts.AsNoTracking().FirstOrDefaultAsync(c => c.AccountCode == "1010");
        var cashByBranch = cashAcc is null
            ? new Dictionary<Guid, decimal>()
            : await _db.VoucherLines.AsNoTracking()
                .Where(l => l.AccountId == cashAcc.Id && l.Voucher != null && l.Voucher.Status == VoucherStatus.Posted)
                .GroupBy(l => l.Voucher!.BranchId)
                .Select(g => new { BranchId = g.Key, Bal = g.Sum(x => x.Debit - x.Credit) })
                .ToDictionaryAsync(x => x.BranchId, x => x.Bal);

        var rows = branches.Select(b =>
        {
            var bActiveLoans = loans.Where(l => l.BranchId == b.Id && l.Status == LoanStatus.Active).ToList();
            var outstanding = bActiveLoans.Sum(l => l.ScheduleItems.Sum(s => s.PrincipalDue - s.PrincipalPaid));
            var savTotal = savings.Where(s => s.BranchId == b.Id).Sum(s => s.Balance);
            var cashBal = cashByBranch.GetValueOrDefault(b.Id, 0m);
            return new BranchDirectoryRow(
                b,
                members.Count(m => m.BranchId == b.Id),
                bActiveLoans.Count,
                outstanding,
                savTotal,
                cashBal
            );
        }).ToList();

        ViewBag.TotalBranches = branches.Count;
        ViewBag.ActiveBranches = branches.Count(b => b.IsActive);
        ViewBag.TotalMembers = members.Count;
        ViewBag.GrossPortfolio = rows.Sum(r => r.Outstanding);

        return View("~/Views/Branches/Index.cshtml", rows);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> Create(string branchCode, string shortCode, string nameEn, string nameBn, string address, string phone, string managerName)
    {
        if (string.IsNullOrWhiteSpace(branchCode) || string.IsNullOrWhiteSpace(nameEn))
        {
            TempData["Error"] = "Branch Code and Name are required.";
            return RedirectToAction(nameof(Index));
        }

        var code = branchCode.Trim().ToUpperInvariant();
        if (await _db.Branches.AnyAsync(b => b.BranchCode == code))
        {
            TempData["Error"] = $"Branch code {code} already exists.";
            return RedirectToAction(nameof(Index));
        }

        _db.Branches.Add(new Branch
        {
            TenantId = _tenant.TenantId,
            BranchCode = code,
            ShortCode = (shortCode ?? code).Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameBn = string.IsNullOrWhiteSpace(nameBn) ? nameEn.Trim() : nameBn.Trim(),
            Address = (address ?? "").Trim(),
            Phone = (phone ?? "").Trim(),
            ManagerName = (managerName ?? "").Trim(),
            IsActive = true
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Branch {code} created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> Edit(Guid id, string nameEn, string nameBn, string address, string phone, string managerName, bool isActive)
    {
        var b = await _db.Branches.FirstOrDefaultAsync(x => x.Id == id);
        if (b is null) return NotFound();

        b.NameEn = nameEn.Trim();
        b.NameBn = string.IsNullOrWhiteSpace(nameBn) ? nameEn.Trim() : nameBn.Trim();
        b.Address = (address ?? "").Trim();
        b.Phone = (phone ?? "").Trim();
        b.ManagerName = (managerName ?? "").Trim();
        b.IsActive = isActive;
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Branch {b.BranchCode} updated.";
        return RedirectToAction(nameof(Index));
    }
}

public record BranchDirectoryRow(Branch Branch, int MemberCount, int ActiveLoanCount, decimal Outstanding, decimal Savings, decimal CashBalance);
