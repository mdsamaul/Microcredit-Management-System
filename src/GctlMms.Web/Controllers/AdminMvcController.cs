using GctlMms.Application.Common.Interfaces;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer}")]
public class AdminMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdminMvcController(AppDbContext db, ITenantContext tenant, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _tenant = tenant;
        _userManager = userManager;
    }

    public async Task<IActionResult> Reports()
    {
        ViewData["Title"] = "MIS Reports & PAR Analysis";
        var branches = await _db.Branches.AsNoTracking().OrderBy(b => b.BranchCode).ToListAsync();
        var members = await _db.Members.AsNoTracking().ToListAsync();
        var loans = await _db.Loans.AsNoTracking().Include(l => l.ScheduleItems).ToListAsync();
        var savings = await _db.SavingsAccounts.AsNoTracking().ToListAsync();
        var collections = await _db.LoanCollections.AsNoTracking().Where(c => c.Status == CollectionStatus.Posted).ToListAsync();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var branchRows = branches.Select(b =>
        {
            var bLoans = loans.Where(l => l.BranchId == b.Id && l.Status == LoanStatus.Active).ToList();
            var outPrin = bLoans.Sum(l => l.ScheduleItems.Sum(s => s.PrincipalDue - s.PrincipalPaid));
            var par1 = bLoans
                .Where(l => l.ScheduleItems.Any(s => s.Status != ScheduleItemStatus.Paid && s.Status != ScheduleItemStatus.Advance && s.DueDate < today))
                .Sum(l => l.ScheduleItems.Sum(s => s.PrincipalDue - s.PrincipalPaid));

            return new BranchMisRow(
                b.BranchCode, b.NameEn,
                members.Count(m => m.BranchId == b.Id),
                bLoans.Count,
                outPrin,
                savings.Where(s => s.BranchId == b.Id).Sum(s => s.Balance),
                collections.Where(c => c.BranchId == b.Id).Sum(c => c.TotalPaid),
                outPrin > 0 ? Math.Round(par1 * 100m / outPrin, 2) : 0m
            );
        }).ToList();

        ViewBag.AuditLogs = await _db.AuditLogs.AsNoTracking()
            .OrderByDescending(a => a.TimestampUtc)
            .Take(30)
            .ToListAsync();

        return View("~/Views/Admin/Reports.cshtml", branchRows);
    }

    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Users()
    {
        ViewData["Title"] = "User Management (RBAC)";
        ViewBag.Branches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync();

        var users = await _userManager.Users
            .Where(u => u.TenantId == _tenant.TenantId && u.MemberId == null)
            .OrderBy(u => u.UserName)
            .ToListAsync();

        var list = new List<StaffUserRow>();
        foreach (var u in users)
        {
            var roles = await _userManager.GetRolesAsync(u);
            list.Add(new StaffUserRow(u.Id, u.UserName ?? "", u.FullName, u.Email ?? "", roles.FirstOrDefault() ?? "", u.BranchId, u.IsActive, u.SignatureBase64));
        }

        return View("~/Views/Admin/Users.cshtml", list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> CreateUser(string fullName, string username, string password, string role, Guid? branchId, string? email, string? signatureBase64 = null)
    {
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            TempData["Error"] = "Full Name, Username and Password are required.";
            return RedirectToAction(nameof(Users));
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            TenantId = _tenant.TenantId,
            BranchId = branchId,
            UserName = username.Trim(),
            FullName = fullName.Trim(),
            Email = email?.Trim(),
            SignatureBase64 = string.IsNullOrWhiteSpace(signatureBase64) ? null : signatureBase64.Trim(),
            EmailConfirmed = true,
            IsActive = true
        };
        var res = await _userManager.CreateAsync(user, password);
        if (!res.Succeeded)
        {
            TempData["Error"] = string.Join("; ", res.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Users));
        }

        await _userManager.AddToRoleAsync(user, role);
        TempData["Success"] = $"Staff user '{username}' ({role}) created.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> UpdateUserSignature(Guid id, string? signatureBase64, bool remove = false)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null) return NotFound();

        user.SignatureBase64 = remove || string.IsNullOrWhiteSpace(signatureBase64) ? null : signatureBase64.Trim();
        await _userManager.UpdateAsync(user);

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = user.BranchId ?? _tenant.BranchId ?? Guid.Empty,
            Module = "User Management",
            Action = remove ? "Removed Signature" : "Uploaded Signature",
            RefId = user.UserName ?? user.Id.ToString(),
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Signature {(remove ? "removed" : "updated")} for {user.FullName}"
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = remove ? $"Signature removed for {user.FullName}." : $"Signature saved for {user.FullName}.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> ToggleUser(Guid id)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is not null && user.UserName != "admin")
        {
            user.IsActive = !user.IsActive;
            await _userManager.UpdateAsync(user);
            TempData["Success"] = $"User '{user.UserName}' status changed to {(user.IsActive ? "Active" : "Inactive")}.";
        }
        return RedirectToAction(nameof(Users));
    }

    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Settings()
    {
        ViewData["Title"] = "Organization Settings";
        var tenant = await _db.Tenants.FirstOrDefaultAsync(t => t.Id == _tenant.TenantId);
        return View("~/Views/Admin/Settings.cshtml", tenant);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> SaveSettings(string nameEn, string nameBn, string shortName, string? mraLicenseNumber, string? address, string? phone, string fiscalYear)
    {
        var tenant = await _db.Tenants.FirstOrDefaultAsync(t => t.Id == _tenant.TenantId);
        if (tenant is null) return NotFound();

        tenant.NameEn = nameEn.Trim();
        tenant.NameBn = nameBn.Trim();
        tenant.ShortName = shortName.Trim();
        tenant.MraLicenseNumber = mraLicenseNumber?.Trim();
        tenant.Address = address?.Trim();
        tenant.Phone = phone?.Trim();
        tenant.FiscalYear = fiscalYear.Trim();
        await _db.SaveChangesAsync();

        TempData["Success"] = "Organization settings updated.";
        return RedirectToAction(nameof(Settings));
    }
}

public record BranchMisRow(string BranchCode, string BranchName, int Members, int ActiveLoans, decimal OutstandingPrincipal, decimal SavingsLiability, decimal TotalCollected, decimal Par1Percent);
public record StaffUserRow(Guid Id, string Username, string FullName, string Email, string Role, Guid? BranchId, bool IsActive, string? SignatureBase64);
