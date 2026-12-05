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
        return View("~/Views/Branches/Index.cshtml", branches);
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
}
