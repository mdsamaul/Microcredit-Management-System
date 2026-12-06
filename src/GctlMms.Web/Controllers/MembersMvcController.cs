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

    public async Task<IActionResult> Index(string? search, MemberStatus? status, KycVerificationStatus? verificationStatus, Guid? branchId)
    {
        ViewData["Title"] = "Member List";
        ViewBag.Search = search;
        ViewBag.StatusFilter = status;
        ViewBag.VerifyFilter = verificationStatus;
        ViewBag.BranchFilter = branchId;

        var q = _db.Members.AsNoTracking().Include(m => m.Branch).Include(m => m.Nominee).AsQueryable();
        if (branchId.HasValue) q = q.Where(m => m.BranchId == branchId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(m => m.MemberCode.Contains(s) || m.FullName.Contains(s) || m.Phone.Contains(s) || m.NidNumber.Contains(s));
        }
        if (status.HasValue) q = q.Where(m => m.Status == status.Value);
        if (verificationStatus.HasValue) q = q.Where(m => m.VerificationStatus == verificationStatus.Value);

        var members = await q.OrderByDescending(m => m.CreatedAtUtc).ToListAsync();
        ViewBag.LoanCounts = await _db.Loans.AsNoTracking()
            .Where(l => l.Status == LoanStatus.Active)
            .GroupBy(l => l.MemberId)
            .Select(g => new { MemberId = g.Key, Cnt = g.Count() })
            .ToDictionaryAsync(x => x.MemberId, x => x.Cnt);
        ViewBag.SavingsTotals = await _db.SavingsAccounts.AsNoTracking()
            .GroupBy(s => s.MemberId)
            .Select(g => new { MemberId = g.Key, Bal = g.Sum(x => x.Balance) })
            .ToDictionaryAsync(x => x.MemberId, x => x.Bal);
        ViewBag.Branches = await _db.Branches.AsNoTracking()
            .Where(b => b.IsActive)
            .OrderBy(b => b.BranchCode)
            .ToListAsync();

        return View("~/Views/Members/Index.cshtml", members);
    }

    [HttpGet]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> Register()
    {
        ViewData["Title"] = "Member Registration";
        ViewBag.Branches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync();
        return View("~/Views/Members/Register.cshtml");
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv()
    {
        var members = await _db.Members.AsNoTracking().Include(m => m.Branch).OrderBy(m => m.MemberCode).ToListAsync();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("MemberID,Name,Branch,Phone,NID,Verification,Status");
        foreach (var m in members)
        {
            sb.AppendLine($"\"{m.MemberCode}\",\"{m.FullName}\",\"{m.Branch?.BranchCode}\",\"{m.Phone}\",\"{m.NidNumber}\",\"{m.VerificationStatus}\",\"{m.Status}\"");
        }
        return File(System.Text.Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", "members_list.csv");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> Register(
        Guid branchId, string fullName, string? fullNameBn, string fatherOrSpouseName,
        DateOnly dateOfBirth, string gender, string occupation, decimal monthlyIncome,
        string phone, string? email, string nidNumber, string presentAddress, string permanentAddress,
        string? photoBase64, string? nidDocName, DateOnly? registrationDate,
        string nomineeName, string nomineeRelation, string nomineeNid, string nomineePhone, decimal nomineeSharePercent, string? nomineeAddress,
        string? nomineeSignatureBase64 = null)
    {
        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == branchId && b.IsActive);
        if (branch is null)
        {
            TempData["Error"] = "Please select a valid branch.";
            return RedirectToAction(nameof(Register));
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
            Email = email?.Trim(),
            NidNumber = nidNumber.Trim(),
            NidDocName = string.IsNullOrWhiteSpace(nidDocName) ? $"nid_{portalUserName}.jpg" : nidDocName.Trim(),
            PhotoBase64 = photoBase64,
            RegistrationDate = registrationDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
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
                SharePercent = nomineeSharePercent <= 0 ? 100m : nomineeSharePercent,
                Address = nomineeAddress?.Trim(),
                SignatureBase64 = string.IsNullOrWhiteSpace(nomineeSignatureBase64) ? null : nomineeSignatureBase64.Trim()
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
    public async Task<IActionResult> VerifyKyc(Guid id, KycVerificationStatus decision = KycVerificationStatus.Verified, string? remarks = null)
    {
        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == id);
        if (member is null) return NotFound();

        member.VerificationStatus = decision;
        if (decision == KycVerificationStatus.Verified)
        {
            member.Status = MemberStatus.Active;
            member.NidVerified = true;
        }
        member.VerificationRemarks = string.IsNullOrWhiteSpace(remarks)
            ? $"{decision} by {_tenant.UserName}"
            : remarks.Trim();

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = member.BranchId,
            Module = "Member Management",
            Action = $"KYC {decision}",
            RefId = member.MemberCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = member.VerificationRemarks
        });

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Member {member.MemberCode} KYC {decision}.";
        return RedirectToAction(nameof(Verification));
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var member = await _db.Members.AsNoTracking()
            .Include(m => m.Branch)
            .Include(m => m.Nominee)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (member is null) return NotFound();

        ViewData["Title"] = $"Member Profile — {member.MemberCode}";
        ViewBag.AllMembers = await _db.Members.AsNoTracking().OrderBy(m => m.MemberCode).ToListAsync();
        ViewBag.Branches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync();
        ViewBag.Loans = await _db.Loans.AsNoTracking().Include(l => l.LoanProduct).Include(l => l.ScheduleItems).Where(l => l.MemberId == id).OrderByDescending(l => l.CreatedAtUtc).ToListAsync();
        ViewBag.Savings = await _db.SavingsAccounts.AsNoTracking().Where(s => s.MemberId == id).ToListAsync();
        ViewBag.SavingsTransactions = await _db.SavingsTransactions.AsNoTracking().Include(t => t.SavingsAccount).Where(t => t.MemberId == id).OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.CreatedAtUtc).Take(15).ToListAsync();
        ViewBag.Audits = await _db.AuditLogs.AsNoTracking().Where(a => a.RefId == member.MemberCode).OrderByDescending(a => a.TimestampUtc).Take(10).ToListAsync();

        return View("~/Views/Members/Details.cshtml", member);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> UpdateProfile(
        Guid id, Guid branchId, string fullName, string? fullNameBn, string fatherOrSpouseName,
        DateOnly dateOfBirth, string gender, string occupation, decimal monthlyIncome,
        string phone, string? email, string presentAddress, string permanentAddress,
        string? nidNumber, bool nidVerified, string? nomineeName, string? nomineeRelation, string? nomineePhone,
        bool returnToIndex = false)
    {
        var member = await _db.Members.Include(m => m.Nominee).FirstOrDefaultAsync(m => m.Id == id);
        if (member is null) return NotFound();

        member.BranchId = branchId;
        member.FullName = fullName.Trim();
        member.FullNameBn = fullNameBn?.Trim();
        member.FatherOrSpouseName = fatherOrSpouseName.Trim();
        member.DateOfBirth = dateOfBirth;
        member.Gender = gender;
        member.Occupation = occupation.Trim();
        member.MonthlyIncome = monthlyIncome;
        member.Phone = phone.Trim();
        member.Email = email?.Trim();
        member.PresentAddress = presentAddress.Trim();
        member.PermanentAddress = permanentAddress.Trim();
        if (!string.IsNullOrWhiteSpace(nidNumber)) member.NidNumber = nidNumber.Trim();
        member.NidVerified = nidVerified;

        if (member.Nominee is not null && !string.IsNullOrWhiteSpace(nomineeName))
        {
            member.Nominee.FullName = nomineeName.Trim();
            if (!string.IsNullOrWhiteSpace(nomineeRelation)) member.Nominee.Relation = nomineeRelation.Trim();
            if (!string.IsNullOrWhiteSpace(nomineePhone)) member.Nominee.Phone = nomineePhone.Trim();
        }

        if (member.PortalUserId.HasValue)
        {
            var portalUser = await _userManager.FindByIdAsync(member.PortalUserId.Value.ToString());
            if (portalUser is not null)
            {
                portalUser.FullName = member.FullName;
                portalUser.FullNameBn = member.FullNameBn;
                portalUser.PhoneNumber = member.Phone;
                portalUser.BranchId = member.BranchId;
                await _userManager.UpdateAsync(portalUser);
            }
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId, BranchId = member.BranchId, Module = "Member Management",
            Action = "Updated Member Profile", RefId = member.MemberCode,
            ActorName = _tenant.UserName ?? "system", ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Updated profile for {member.FullName} ({member.MemberCode})"
        });

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Member profile {member.MemberCode} updated successfully!";
        if (returnToIndex)
            return RedirectToAction(nameof(Index));
        return RedirectToAction(nameof(Details), new { id = member.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> ChangeStatus(Guid id, MemberStatus newStatus, string reason, string? returnTo = null)
    {
        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == id);
        if (member is null) return NotFound();

        if (newStatus == MemberStatus.Closed && await _db.Loans.AnyAsync(l => l.MemberId == id && l.Status == LoanStatus.Active))
        {
            TempData["Error"] = "Cannot close member while active loans remain unpaid.";
            return returnTo == "status" ? RedirectToAction(nameof(Status)) : RedirectToAction(nameof(Details), new { id });
        }

        member.Status = newStatus;
        if (member.PortalUserId.HasValue)
        {
            var pu = await _userManager.FindByIdAsync(member.PortalUserId.Value.ToString());
            if (pu is not null)
            {
                pu.IsActive = newStatus != MemberStatus.Suspended && newStatus != MemberStatus.Closed;
                await _userManager.UpdateAsync(pu);
            }
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId, BranchId = member.BranchId, Module = "Member Management",
            Action = "Changed Member Status", RefId = member.MemberCode,
            ActorName = _tenant.UserName ?? "system", ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = $"Status -> {newStatus}. Reason: {reason}"
        });

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Member {member.MemberCode} status updated to {newStatus}.";
        return returnTo == "status" ? RedirectToAction(nameof(Status)) : RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Profile()
    {
        var first = await _db.Members.AsNoTracking().OrderByDescending(m => m.CreatedAtUtc).FirstOrDefaultAsync();
        if (first is null) return RedirectToAction(nameof(Index));
        return RedirectToAction(nameof(Details), new { id = first.Id });
    }

    public async Task<IActionResult> Nid()
    {
        ViewData["Title"] = "NID Information";
        var members = await _db.Members.AsNoTracking().Include(m => m.Branch).OrderBy(m => m.MemberCode).ToListAsync();
        return View("~/Views/Members/Nid.cshtml", members);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> UpdateNid(Guid id, string nidNumber, string? nidDocName, bool nidVerified)
    {
        var m = await _db.Members.FirstOrDefaultAsync(x => x.Id == id);
        if (m is not null && !string.IsNullOrWhiteSpace(nidNumber))
        {
            m.NidNumber = nidNumber.Trim();
            if (!string.IsNullOrWhiteSpace(nidDocName)) m.NidDocName = nidDocName.Trim();
            m.NidVerified = nidVerified;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"NID information updated for {m.MemberCode}.";
        }
        return RedirectToAction(nameof(Nid));
    }

    public async Task<IActionResult> Nominee()
    {
        ViewData["Title"] = "Nominee Information";
        var members = await _db.Members.AsNoTracking().Include(m => m.Branch).Include(m => m.Nominee).OrderBy(m => m.MemberCode).ToListAsync();
        return View("~/Views/Members/Nominee.cshtml", members);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> UpdateNominee(Guid id, string fullName, string relation, string nidNumber, string phone, decimal sharePercent, string? address, string? signatureBase64 = null, bool removeSignature = false)
    {
        var m = await _db.Members.Include(x => x.Nominee).FirstOrDefaultAsync(x => x.Id == id);
        if (m is not null)
        {
            if (m.Nominee is null)
            {
                m.Nominee = new MemberNominee { TenantId = _tenant.TenantId, MemberId = m.Id };
                _db.MemberNominees.Add(m.Nominee);
            }
            m.Nominee.FullName = fullName.Trim();
            m.Nominee.Relation = relation.Trim();
            m.Nominee.NidNumber = nidNumber.Trim();
            m.Nominee.Phone = phone.Trim();
            m.Nominee.SharePercent = sharePercent <= 0 ? 100m : sharePercent;
            m.Nominee.Address = address?.Trim();
            if (removeSignature)
                m.Nominee.SignatureBase64 = null;
            else if (!string.IsNullOrWhiteSpace(signatureBase64))
                m.Nominee.SignatureBase64 = signatureBase64.Trim();
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Nominee updated for {m.MemberCode}.";
        }
        return RedirectToAction(nameof(Nominee));
    }

    public async Task<IActionResult> Verification()
    {
        ViewData["Title"] = "Member Verification";
        var members = await _db.Members.AsNoTracking()
            .Include(m => m.Branch)
            .Include(m => m.Nominee)
            .OrderBy(m => m.VerificationStatus)
            .ThenByDescending(m => m.CreatedAtUtc)
            .ToListAsync();
        return View("~/Views/Members/Verification.cshtml", members);
    }

    public async Task<IActionResult> Status()
    {
        ViewData["Title"] = "Member Status";
        var members = await _db.Members.AsNoTracking().Include(m => m.Branch).OrderBy(m => m.MemberCode).ToListAsync();
        ViewBag.LoanCounts = await _db.Loans.AsNoTracking()
            .Where(l => l.Status == LoanStatus.Active)
            .GroupBy(l => l.MemberId)
            .Select(g => new { MemberId = g.Key, Cnt = g.Count() })
            .ToDictionaryAsync(x => x.MemberId, x => x.Cnt);
        ViewBag.SavingsTotals = await _db.SavingsAccounts.AsNoTracking()
            .GroupBy(s => s.MemberId)
            .Select(g => new { MemberId = g.Key, Bal = g.Sum(x => x.Balance) })
            .ToDictionaryAsync(x => x.MemberId, x => x.Bal);
        return View("~/Views/Members/Status.cshtml", members);
    }
}
