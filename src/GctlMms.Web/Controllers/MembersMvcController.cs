using System.Text;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Web.Filters;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class MembersMvcController : Controller
{
    private readonly IMemberService _memberService;

    public MembersMvcController(IMemberService memberService)
    {
        _memberService = memberService;
    }

    [HttpGet]
    [RequirePermission("members.list", PermissionOperation.View)]
    public async Task<IActionResult> Index(
        string? search = null,
        MemberStatus? status = null,
        KycVerificationStatus? verificationStatus = null,
        Guid? branchId = null,
        Guid? samityId = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Member List";
        var filter = new MemberFilterRequest(search, status, verificationStatus, branchId, samityId, page, pageSize);
        var dto = await _memberService.GetMembersAsync(filter, ct);
        return View("~/Views/Members/Index.cshtml", MemberViewModel.FromDto(dto, filter));
    }

    [HttpGet]
    [RequirePermission("members.list", PermissionOperation.View)]
    public async Task<IActionResult> ListJson(
        string? search = null,
        MemberStatus? status = null,
        KycVerificationStatus? verificationStatus = null,
        Guid? branchId = null,
        Guid? samityId = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        var dto = await _memberService.GetMembersAsync(
            new MemberFilterRequest(search, status, verificationStatus, branchId, samityId, page, pageSize), ct);
        return Json(dto);
    }

    [HttpGet]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("members.register", PermissionOperation.Add)]
    public async Task<IActionResult> Register(CancellationToken ct = default)
    {
        ViewData["Title"] = "Member Registration";
        ViewBag.BranchOptions = await _memberService.GetAccessibleBranchesAsync(ct);
        var (isLocked, assignedBranchId) = await _memberService.GetBranchScopeAsync();
        ViewBag.IsBranchLocked = isLocked;
        ViewBag.AssignedBranchId = assignedBranchId;
        return View("~/Views/Members/Register.cshtml");
    }

    [HttpGet]
    [RequirePermission("members.list", PermissionOperation.Print)]
    public async Task<IActionResult> ExportCsv(
        string? search = null,
        MemberStatus? status = null,
        KycVerificationStatus? verificationStatus = null,
        Guid? branchId = null,
        Guid? samityId = null,
        CancellationToken ct = default)
    {
        var csv = await _memberService.ExportCsvAsync(
            new MemberFilterRequest(search, status, verificationStatus, branchId, samityId, 1, 100), ct);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", "members_list.csv");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("members.register", PermissionOperation.Add)]
    public async Task<IActionResult> Register(
        Guid branchId, string fullName, string? fullNameBn, string fatherOrSpouseName,
        DateOnly dateOfBirth, string gender, string occupation, decimal monthlyIncome,
        string phone, string? email, string nidNumber, string presentAddress, string permanentAddress,
        string? photoBase64, string? nidDocName, DateOnly? registrationDate,
        string nomineeName, string nomineeRelation, string nomineeNid, string nomineePhone, decimal nomineeSharePercent, string? nomineeAddress,
        string? nomineeSignatureBase64 = null,
        CancellationToken ct = default)
    {
        var req = new RegisterMemberRequest(
            branchId,
            fullName ?? string.Empty,
            fullNameBn,
            fatherOrSpouseName ?? string.Empty,
            dateOfBirth,
            gender ?? "Female",
            occupation ?? string.Empty,
            monthlyIncome,
            phone ?? string.Empty,
            email,
            presentAddress ?? string.Empty,
            permanentAddress ?? string.Empty,
            nidNumber ?? string.Empty,
            nidDocName,
            photoBase64,
            registrationDate,
            new NomineeDto(
                nomineeName ?? string.Empty,
                nomineeRelation ?? "Spouse",
                nomineeNid ?? string.Empty,
                nomineePhone ?? string.Empty,
                nomineeSharePercent,
                nomineeAddress));

        var result = await _memberService.RegisterAsync(req, nomineeSignatureBase64, ct);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Failed to register member.";
            return RedirectToAction(nameof(Register));
        }

        TempData["Success"] = $"Member {result.Member!.MemberCode} registered! Member Portal Login: {result.PortalUsername} / {result.DefaultPassword}";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("members.verification", PermissionOperation.Edit)]
    public async Task<IActionResult> VerifyKyc(Guid id, KycVerificationStatus decision = KycVerificationStatus.Verified, string? remarks = null, CancellationToken ct = default)
    {
        var result = await _memberService.VerifyKycAsync(id, new VerifyMemberKycRequest(decision, remarks ?? string.Empty), ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 404) return NotFound();
            TempData["Error"] = result.ErrorMessage ?? "Failed to update KYC verification.";
            return RedirectToAction(nameof(Verification));
        }

        TempData["Success"] = $"Member {result.Member!.MemberCode} KYC {decision}.";
        return RedirectToAction(nameof(Verification));
    }

    [HttpGet]
    [RequirePermission("members.profile", PermissionOperation.View)]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct = default)
    {
        var snap = await _memberService.GetDetailsSnapshotAsync(id, ct);
        if (snap is null) return NotFound();

        ViewData["Title"] = $"Member Profile — {snap.Member.MemberCode}";
        ViewBag.AllMembers = snap.AllMembers;
        ViewBag.Branches = snap.Branches;
        ViewBag.Loans = snap.Loans;
        ViewBag.Savings = snap.Savings;
        ViewBag.SavingsTransactions = snap.SavingsTransactions;
        ViewBag.Audits = snap.Audits;
        ViewBag.Samities = snap.Samities;

        return View("~/Views/Members/Details.cshtml", snap.Member);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("members.profile", PermissionOperation.Edit)]
    public async Task<IActionResult> UpdateProfile(
        Guid id, Guid branchId, string fullName, string? fullNameBn, string fatherOrSpouseName,
        DateOnly dateOfBirth, string gender, string occupation, decimal monthlyIncome,
        string phone, string? email, string presentAddress, string permanentAddress,
        string? nidNumber, bool nidVerified, string? nomineeName, string? nomineeRelation, string? nomineePhone,
        bool returnToIndex = false,
        string? photoBase64 = null,
        string? rowVersionBase64 = null,
        CancellationToken ct = default)
    {
        var req = new UpdateMemberProfileRequest(
            branchId, fullName ?? string.Empty, fullNameBn, fatherOrSpouseName ?? string.Empty,
            dateOfBirth, gender ?? "Female", occupation ?? string.Empty, monthlyIncome,
            phone ?? string.Empty, email, presentAddress ?? string.Empty, permanentAddress ?? string.Empty,
            string.IsNullOrWhiteSpace(photoBase64) ? null : photoBase64,
            string.IsNullOrWhiteSpace(rowVersionBase64) ? null : rowVersionBase64);

        var result = await _memberService.UpdateProfileAsync(id, req, nidNumber, nidVerified, nomineeName, nomineeRelation, nomineePhone, ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 404) return NotFound();
            TempData["Error"] = result.ErrorMessage ?? "Failed to update member profile.";
            return returnToIndex ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
        }

        TempData["Success"] = $"Member profile {result.Member!.MemberCode} updated successfully!";
        return returnToIndex ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("members.status", PermissionOperation.Edit)]
    public async Task<IActionResult> ChangeStatus(Guid id, MemberStatus newStatus, string reason, string? returnTo = null, CancellationToken ct = default)
    {
        var result = await _memberService.ChangeStatusAsync(id, new ChangeMemberStatusRequest(newStatus, reason ?? string.Empty), ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 404) return NotFound();
            TempData["Error"] = result.ErrorMessage ?? "Failed to update member status.";
            return returnTo == "status" ? RedirectToAction(nameof(Status)) : RedirectToAction(nameof(Details), new { id });
        }

        TempData["Success"] = $"Member {result.Member!.MemberCode} status updated to {newStatus}.";
        return returnTo == "status" ? RedirectToAction(nameof(Status)) : RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    [RequirePermission("members.profile", PermissionOperation.View)]
    public async Task<IActionResult> Profile(CancellationToken ct = default)
    {
        var firstId = await _memberService.GetLatestMemberIdAsync(ct);
        if (!firstId.HasValue) return RedirectToAction(nameof(Index));
        return RedirectToAction(nameof(Details), new { id = firstId.Value });
    }

    [HttpGet]
    [RequirePermission("members.nid", PermissionOperation.View)]
    public async Task<IActionResult> Nid(CancellationToken ct = default)
    {
        ViewData["Title"] = "NID Information";
        var snap = await _memberService.GetSubPageSnapshotAsync(false, ct);
        return View("~/Views/Members/Nid.cshtml", snap.Members);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("members.nid", PermissionOperation.Edit)]
    public async Task<IActionResult> UpdateNid(Guid id, string nidNumber, string? nidDocName, bool nidVerified, CancellationToken ct = default)
    {
        var result = await _memberService.UpdateNidAsync(id, new UpdateMemberNidRequest(nidNumber ?? string.Empty, nidVerified, nidDocName), ct);
        if (!result.Succeeded)
            TempData["Error"] = result.ErrorMessage ?? "Failed to update NID information.";
        else
            TempData["Success"] = $"NID information updated for {result.Member!.MemberCode}.";

        return RedirectToAction(nameof(Nid));
    }

    [HttpGet]
    [RequirePermission("members.nominee", PermissionOperation.View)]
    public async Task<IActionResult> Nominee(CancellationToken ct = default)
    {
        ViewData["Title"] = "Nominee Information";
        var snap = await _memberService.GetSubPageSnapshotAsync(false, ct);
        return View("~/Views/Members/Nominee.cshtml", snap.Members);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("members.nominee", PermissionOperation.Edit)]
    public async Task<IActionResult> UpdateNominee(Guid id, string fullName, string relation, string nidNumber, string phone, decimal sharePercent, string? address, string? signatureBase64 = null, bool removeSignature = false, CancellationToken ct = default)
    {
        var req = new NomineeDto(fullName ?? string.Empty, relation ?? "Spouse", nidNumber ?? string.Empty, phone ?? string.Empty, sharePercent, address);
        var result = await _memberService.UpdateNomineeAsync(id, req, signatureBase64, removeSignature, ct);
        if (!result.Succeeded)
            TempData["Error"] = result.ErrorMessage ?? "Failed to update nominee.";
        else
            TempData["Success"] = $"Nominee updated for {result.Member!.MemberCode}.";

        return RedirectToAction(nameof(Nominee));
    }

    [HttpGet]
    [RequirePermission("members.verification", PermissionOperation.View)]
    public async Task<IActionResult> Verification(CancellationToken ct = default)
    {
        ViewData["Title"] = "Member Verification";
        var snap = await _memberService.GetSubPageSnapshotAsync(true, ct);
        return View("~/Views/Members/Verification.cshtml", snap.Members);
    }

    [HttpGet]
    [RequirePermission("members.status", PermissionOperation.View)]
    public async Task<IActionResult> Status(CancellationToken ct = default)
    {
        ViewData["Title"] = "Member Status";
        var snap = await _memberService.GetSubPageSnapshotAsync(false, ct);
        ViewBag.LoanCounts = snap.LoanCounts;
        ViewBag.SavingsTotals = snap.SavingsTotals;
        return View("~/Views/Members/Status.cshtml", snap.Members);
    }
}
