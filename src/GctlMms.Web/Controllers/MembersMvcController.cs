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

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class MembersMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly UserManager<ApplicationUser> _userManager;

    public MembersMvcController(AppDbContext db, ITenantContext tenant, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _tenant = tenant;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(string? search)
    {
        ViewData["Title"] = "Member Management";
        ViewBag.Search = search;
        ViewBag.Branches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync();

        var q = _db.Members.AsNoTracking().Include(m => m.Branch).Include(m => m.Nominee).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(m => m.MemberCode.Contains(s) || m.FullName.Contains(s) || m.Phone.Contains(s) || m.NidNumber.Contains(s));
        }

        var members = await q.OrderByDescending(m => m.CreatedAtUtc).ToListAsync();
        return View("~/Views/Members/Index.cshtml", members);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> Register(
        Guid branchId, string fullName, string? fullNameBn, string fatherOrSpouseName,
        DateOnly dateOfBirth, string gender, string occupation, decimal monthlyIncome,
        string phone, string nidNumber, string presentAddress, string permanentAddress,
        string nomineeName, string nomineeRelation, string nomineeNid, string nomineePhone)
    {
        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == branchId && b.IsActive);
        if (branch is null)
        {
            TempData["Error"] = "Please select a valid branch.";
            return RedirectToAction(nameof(Index));
        }

        var seq = await _db.Members.CountAsync(m => m.BranchId == branch.Id) + 1001;
        var memberCode = $"MEM-{branch.ShortCode}-{seq}";
        while (await _db.Members.AnyAsync(m => m.MemberCode == memberCode))
        {
            seq++;
            memberCode = $"MEM-{branch.ShortCode}-{seq}";
        }
        var portalUserName = memberCode.ToLowerInvariant();

        var member = new Member
        {
            TenantId = _tenant.TenantId,
            BranchId = branch.Id,
            MemberCode = memberCode,
            FullName = fullName.Trim(),
            FullNameBn = fullNameBn?.Trim(),
            FatherOrSpouseName = fatherOrSpouseName.Trim(),
            DateOfBirth = dateOfBirth == default ? new DateOnly(1990, 1, 1) : dateOfBirth,
            Gender = string.IsNullOrWhiteSpace(gender) ? "Female" : gender,
            Occupation = occupation.Trim(),
            MonthlyIncome = monthlyIncome,
            Phone = phone.Trim(),
            NidNumber = nidNumber.Trim(),
            PresentAddress = presentAddress.Trim(),
            PermanentAddress = string.IsNullOrWhiteSpace(permanentAddress) ? presentAddress.Trim() : permanentAddress.Trim(),
            VerificationStatus = KycVerificationStatus.Pending,
            Status = MemberStatus.Inactive,
            PortalUsername = portalUserName,
            Nominee = new MemberNominee
            {
                TenantId = _tenant.TenantId,
                FullName = nomineeName.Trim(),
                Relation = string.IsNullOrWhiteSpace(nomineeRelation) ? "Spouse" : nomineeRelation,
                NidNumber = nomineeNid.Trim(),
                Phone = nomineePhone.Trim(),
                SharePercent = 100m
            }
        };

        _db.Members.Add(member);
        await _db.SaveChangesAsync();

        var portalUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            TenantId = _tenant.TenantId,
            BranchId = branch.Id,
            MemberId = member.Id,
            UserName = portalUserName,
            FullName = member.FullName,
            FullNameBn = member.FullNameBn,
            PhoneNumber = member.Phone,
            EmailConfirmed = true,
            IsActive = true
        };
        var res = await _userManager.CreateAsync(portalUser, "Member@123");
        if (res.Succeeded)
        {
            await _userManager.AddToRoleAsync(portalUser, AppRoles.Member);
            member.PortalUserId = portalUser.Id;
            await _db.SaveChangesAsync();
        }

        TempData["Success"] = $"Member {memberCode} registered! Member Portal Login: {portalUserName} / Member@123";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> VerifyKyc(Guid id)
    {
        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == id);
        if (member is null) return NotFound();

        member.VerificationStatus = KycVerificationStatus.Verified;
        member.Status = MemberStatus.Active;
        member.NidVerified = true;
        member.VerificationRemarks = $"Verified by {_tenant.UserName}";
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Member {member.MemberCode} KYC Verified & Activated.";
        return RedirectToAction(nameof(Index));
    }
}
