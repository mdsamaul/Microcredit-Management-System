using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class MembersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly UserManager<ApplicationUser> _userManager;

    public MembersController(AppDbContext db, ITenantContext tenant, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _tenant = tenant;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? branchId,
        [FromQuery] string? search,
        [FromQuery] MemberStatus? status,
        [FromQuery] KycVerificationStatus? verificationStatus,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.Members.AsNoTracking().Include(m => m.Branch).AsQueryable();

        if (branchId.HasValue) q = q.Where(m => m.BranchId == branchId.Value);
        if (status.HasValue) q = q.Where(m => m.Status == status.Value);
        if (verificationStatus.HasValue) q = q.Where(m => m.VerificationStatus == verificationStatus.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(m =>
                m.MemberCode.Contains(s) ||
                m.FullName.Contains(s) ||
                (m.FullNameBn != null && m.FullNameBn.Contains(s)) ||
                m.Phone.Contains(s) ||
                m.NidNumber.Contains(s));
        }

        var totalCount = await q.CountAsync();
        var items = await q
            .OrderByDescending(m => m.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new MemberListItemDto(
                m.Id,
                m.MemberCode,
                m.FullName,
                m.FullNameBn,
                m.BranchId,
                m.Branch != null ? m.Branch.NameEn : "",
                m.Phone,
                m.NidNumber,
                m.NidVerified,
                m.VerificationStatus.ToString(),
                m.Status.ToString(),
                m.RegistrationDate,
                m.PortalUsername))
            .ToListAsync();

        return Ok(new { totalCount, page, pageSize, items });
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<MemberDetailDto>> GetById(Guid id)
    {
        var m = await _db.Members.AsNoTracking()
            .Include(x => x.Branch)
            .Include(x => x.Nominee)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (m is null) return NotFound();
        return Ok(MapDetail(m));
    }

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> Register([FromBody] RegisterMemberRequest req)
    {
        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == req.BranchId && b.IsActive);
        if (branch is null) return BadRequest(new { message = "Invalid or inactive branch." });

        // Generate sequential MemberCode e.g. MEM-DH-1003
        var existingCount = await _db.Members.CountAsync(m => m.BranchId == branch.Id);
        var memberCode = $"MEM-{branch.ShortCode}-{1001 + existingCount}";
        while (await _db.Members.AnyAsync(m => m.MemberCode == memberCode))
        {
            existingCount++;
            memberCode = $"MEM-{branch.ShortCode}-{1001 + existingCount}";
        }

        var portalUsername = memberCode.ToLowerInvariant();
        const string defaultPortalPassword = "Member@123";

        var member = new Member
        {
            TenantId = _tenant.TenantId,
            BranchId = branch.Id,
            MemberCode = memberCode,
            FullName = req.FullName.Trim(),
            FullNameBn = req.FullNameBn?.Trim(),
            FatherOrSpouseName = req.FatherOrSpouseName.Trim(),
            DateOfBirth = req.DateOfBirth,
            Gender = string.IsNullOrWhiteSpace(req.Gender) ? "Female" : req.Gender.Trim(),
            Occupation = req.Occupation.Trim(),
            MonthlyIncome = req.MonthlyIncome,
            Phone = req.Phone.Trim(),
            Email = req.Email?.Trim(),
            PresentAddress = req.PresentAddress.Trim(),
            PermanentAddress = req.PermanentAddress.Trim(),
            NidNumber = req.NidNumber.Trim(),
            NidVerified = false,
            NidDocName = req.NidDocName ?? $"nid_{portalUsername}.jpg",
            PhotoBase64 = req.PhotoBase64,
            RegistrationDate = req.RegistrationDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
            VerificationStatus = KycVerificationStatus.Pending,
            VerificationRemarks = "Newly registered; pending KYC verification.",
            Status = MemberStatus.Inactive,
            PortalUsername = portalUsername,
            Nominee = new MemberNominee
            {
                TenantId = _tenant.TenantId,
                FullName = req.Nominee.FullName.Trim(),
                Relation = req.Nominee.Relation.Trim(),
                NidNumber = req.Nominee.NidNumber.Trim(),
                Phone = req.Nominee.Phone.Trim(),
                SharePercent = req.Nominee.SharePercent <= 0 ? 100m : req.Nominee.SharePercent,
                Address = req.Nominee.Address?.Trim()
            }
        };

        var strategy = _db.Database.CreateExecutionStrategy();
        IdentityResult? userRes = null;
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync();
            _db.Members.Add(member);
            await _db.SaveChangesAsync();

            // Automatically create Member Self-Service Portal Account
            var portalUser = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                TenantId = _tenant.TenantId,
                BranchId = branch.Id,
                MemberId = member.Id,
                UserName = portalUsername,
                FullName = member.FullName,
                FullNameBn = member.FullNameBn,
                PhoneNumber = member.Phone,
                Email = member.Email,
                EmailConfirmed = true,
                IsActive = true
            };
            userRes = await _userManager.CreateAsync(portalUser, defaultPortalPassword);
            if (!userRes.Succeeded)
            {
                await tx.RollbackAsync();
                return;
            }
            await _userManager.AddToRoleAsync(portalUser, AppRoles.Member);
            member.PortalUserId = portalUser.Id;

            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = branch.Id,
                Module = "Member Management",
                Action = "Registered New Member",
                RefId = member.MemberCode,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.Admin,
                Details = $"Registered {member.FullName} ({member.MemberCode}) with portal account '{portalUsername}'"
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        });

        if (userRes is null || !userRes.Succeeded)
            return BadRequest(new { message = "Failed to create member portal account.", errors = userRes?.Errors });

        member.Branch = branch;
        return CreatedAtAction(nameof(GetById), new { id = member.Id }, new
        {
            member = MapDetail(member),
            portalAccount = new { username = portalUsername, defaultPassword = defaultPortalPassword }
        });
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<ActionResult<MemberDetailDto>> UpdateProfile(Guid id, [FromBody] UpdateMemberProfileRequest req)
    {
        var member = await _db.Members.Include(m => m.Branch).Include(m => m.Nominee).FirstOrDefaultAsync(m => m.Id == id);
        if (member is null) return NotFound();

        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == req.BranchId && b.IsActive);
        if (branch is null) return BadRequest(new { message = "Invalid or inactive branch." });

        member.BranchId = branch.Id;
        member.FullName = req.FullName.Trim();
        member.FullNameBn = req.FullNameBn?.Trim();
        member.FatherOrSpouseName = req.FatherOrSpouseName.Trim();
        member.DateOfBirth = req.DateOfBirth;
        member.Gender = req.Gender.Trim();
        member.Occupation = req.Occupation.Trim();
        member.MonthlyIncome = req.MonthlyIncome;
        member.Phone = req.Phone.Trim();
        member.Email = req.Email?.Trim();
        member.PresentAddress = req.PresentAddress.Trim();
        member.PermanentAddress = req.PermanentAddress.Trim();
        if (req.PhotoBase64 is not null) member.PhotoBase64 = req.PhotoBase64;

        // Sync linked Member Portal Identity account
        if (member.PortalUserId.HasValue)
        {
            var portalUser = await _userManager.FindByIdAsync(member.PortalUserId.Value.ToString());
            if (portalUser is not null)
            {
                portalUser.FullName = member.FullName;
                portalUser.FullNameBn = member.FullNameBn;
                portalUser.PhoneNumber = member.Phone;
                portalUser.Email = member.Email;
                portalUser.BranchId = member.BranchId;
                await _userManager.UpdateAsync(portalUser);
            }
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = member.BranchId,
            Module = "Member Management",
            Action = "Updated Member Profile",
            RefId = member.MemberCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Updated profile details for {member.FullName} ({member.MemberCode})"
        });

        await _db.SaveChangesAsync();
        member.Branch = branch;
        return Ok(MapDetail(member));
    }

    [HttpPut("{id:guid}/nid")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<ActionResult<MemberDetailDto>> UpdateNid(Guid id, [FromBody] UpdateMemberNidRequest req)
    {
        var member = await _db.Members.Include(m => m.Branch).Include(m => m.Nominee).FirstOrDefaultAsync(m => m.Id == id);
        if (member is null) return NotFound();

        member.NidNumber = req.NidNumber.Trim();
        member.NidVerified = req.NidVerified;
        if (!string.IsNullOrWhiteSpace(req.NidDocName)) member.NidDocName = req.NidDocName.Trim();

        await _db.SaveChangesAsync();
        return Ok(MapDetail(member));
    }

    [HttpPut("{id:guid}/nominee")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<ActionResult<MemberDetailDto>> UpdateNominee(Guid id, [FromBody] NomineeDto req)
    {
        var member = await _db.Members.Include(m => m.Branch).Include(m => m.Nominee).FirstOrDefaultAsync(m => m.Id == id);
        if (member is null) return NotFound();

        if (member.Nominee is null)
        {
            member.Nominee = new MemberNominee { TenantId = _tenant.TenantId, MemberId = member.Id };
            _db.MemberNominees.Add(member.Nominee);
        }

        member.Nominee.FullName = req.FullName.Trim();
        member.Nominee.Relation = req.Relation.Trim();
        member.Nominee.NidNumber = req.NidNumber.Trim();
        member.Nominee.Phone = req.Phone.Trim();
        member.Nominee.SharePercent = req.SharePercent <= 0 ? 100m : req.SharePercent;
        member.Nominee.Address = req.Address?.Trim();

        await _db.SaveChangesAsync();
        return Ok(MapDetail(member));
    }

    [HttpPost("{id:guid}/verify-kyc")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<ActionResult<MemberDetailDto>> VerifyKyc(Guid id, [FromBody] VerifyMemberKycRequest req)
    {
        var member = await _db.Members.Include(m => m.Branch).Include(m => m.Nominee).FirstOrDefaultAsync(m => m.Id == id);
        if (member is null) return NotFound();

        member.VerificationStatus = req.Decision;
        member.VerificationRemarks = req.Remarks.Trim();

        if (req.Decision == KycVerificationStatus.Verified)
        {
            member.Status = MemberStatus.Active;
            member.NidVerified = true;
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = member.BranchId,
            Module = "Member Management",
            Action = $"KYC {req.Decision}",
            RefId = member.MemberCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = req.Remarks.Trim()
        });

        await _db.SaveChangesAsync();
        return Ok(MapDetail(member));
    }

    [HttpPost("{id:guid}/status")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<ActionResult<MemberDetailDto>> ChangeStatus(Guid id, [FromBody] ChangeMemberStatusRequest req)
    {
        var member = await _db.Members.Include(m => m.Branch).Include(m => m.Nominee).FirstOrDefaultAsync(m => m.Id == id);
        if (member is null) return NotFound();

        var oldStatus = member.Status;
        member.Status = req.NewStatus;

        // Disable portal login if Suspended or Closed
        if (member.PortalUserId.HasValue)
        {
            var portalUser = await _userManager.FindByIdAsync(member.PortalUserId.Value.ToString());
            if (portalUser is not null)
            {
                portalUser.IsActive = req.NewStatus != MemberStatus.Suspended && req.NewStatus != MemberStatus.Closed;
                await _userManager.UpdateAsync(portalUser);
            }
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = member.BranchId,
            Module = "Member Management",
            Action = "Changed Member Status",
            RefId = member.MemberCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = $"{oldStatus} -> {req.NewStatus}. Reason: {req.Reason}"
        });

        await _db.SaveChangesAsync();
        return Ok(MapDetail(member));
    }

    private static MemberDetailDto MapDetail(Member m) => new(
        m.Id,
        m.MemberCode,
        m.BranchId,
        m.Branch?.BranchCode ?? "",
        m.Branch?.NameEn ?? "",
        m.FullName,
        m.FullNameBn,
        m.FatherOrSpouseName,
        m.DateOfBirth,
        m.Gender,
        m.Occupation,
        m.MonthlyIncome,
        m.Phone,
        m.Email,
        m.PresentAddress,
        m.PermanentAddress,
        m.NidNumber,
        m.NidVerified,
        m.NidDocName,
        m.PhotoBase64,
        m.RegistrationDate,
        m.VerificationStatus.ToString(),
        m.VerificationRemarks,
        m.Status.ToString(),
        m.PortalUsername,
        m.Nominee is null
            ? null
            : new NomineeDto(
                m.Nominee.FullName,
                m.Nominee.Relation,
                m.Nominee.NidNumber,
                m.Nominee.Phone,
                m.Nominee.SharePercent,
                m.Nominee.Address)
    );
}
