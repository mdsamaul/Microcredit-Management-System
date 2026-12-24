using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Web.Filters;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class GroupsMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILoanProductService _loanProductService;
    private readonly IGroupLendingService _groupLendingService;
    private readonly ICollectionService _collectionService;
    private const string DefaultSmsTemplate = "Dear {name}, your installment of {amount} for {samity} is due on {date}. Please pay at the meeting. - GCTL MMS";

    public GroupsMvcController(
        AppDbContext db,
        ITenantContext tenant,
        ILoanProductService loanProductService,
        IGroupLendingService groupLendingService,
        ICollectionService collectionService)
    {
        _db = db;
        _tenant = tenant;
        _loanProductService = loanProductService;
        _groupLendingService = groupLendingService;
        _collectionService = collectionService;
    }

    private async Task EnsureInitialSamitiesAsync()
    {
        if (await _db.Samities.AnyAsync()) return;

        var branches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync();
        var members = await _db.Members.AsNoTracking().Where(m => m.Status == MemberStatus.Active).OrderBy(m => m.MemberCode).ToListAsync();
        if (branches.Count == 0 || members.Count == 0) return;

        var days = new[] { "Sunday", "Tuesday", "Thursday" };
        int n = 1;
        foreach (var b in branches)
        {
            var bMembers = members.Where(m => m.BranchId == b.Id).ToList();
            var shortName = b.NameEn.Replace(" Branch", "", StringComparison.OrdinalIgnoreCase).Trim();
            for (int i = 0; i < bMembers.Count; i += 5)
            {
                var grp = bMembers.Skip(i).Take(5).ToList();
                if (grp.Count == 0) continue;
                var smt = new Samity
                {
                    TenantId = _tenant.TenantId,
                    SamityCode = $"SMT-{n:D3}",
                    Name = $"{shortName} Samity {(i / 5) + 1}",
                    CenterName = $"{shortName} Center",
                    BranchId = b.Id,
                    LeaderMemberId = grp[0].Id,
                    MeetingDay = days[n % 3],
                    MeetingTime = "10:00",
                    Status = "Active",
                    Members = grp.Select(m => new SamityMember { TenantId = _tenant.TenantId, MemberId = m.Id }).ToList()
                };
                _db.Samities.Add(smt);
                n++;
            }
        }
        await _db.SaveChangesAsync();
    }

    private async Task<Dictionary<Guid, decimal>> GetMemberDuesAsOfAsync(DateOnly upTo)
    {
        var dueRows = await _db.LoanScheduleItems.AsNoTracking()
            .Include(s => s.Loan)
            .Where(s => s.Loan != null && s.Loan.Status == LoanStatus.Active && s.DueDate <= upTo && s.TotalDue > s.TotalPaid)
            .Select(s => new { s.Loan!.MemberId, Outstanding = s.TotalDue - s.TotalPaid })
            .ToListAsync();

        return dueRows
            .GroupBy(x => x.MemberId)
            .ToDictionary(g => g.Key, g => Math.Round(g.Sum(x => x.Outstanding), 2, MidpointRounding.AwayFromZero));
    }

    // 1. Samity / Group Management
    [RequirePermission("groups.samity", PermissionOperation.View)]
    public async Task<IActionResult> Samity(Guid? branchId = null, string? status = null, string? search = null, CancellationToken ct = default)
    {
        ViewData["Title"] = "Samity / Group";
        await EnsureInitialSamitiesAsync();

        var samities = await _groupLendingService.GetSamitiesAsync(branchId, status, search, ct);
        ViewBag.Branches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync(ct);
        ViewBag.Members = await _db.Members.AsNoTracking().Where(m => m.Status == MemberStatus.Active).OrderBy(m => m.MemberCode).ToListAsync(ct);
        ViewBag.BranchId = branchId;
        ViewBag.StatusFilter = status;
        ViewBag.Search = search;

        return View("~/Views/Groups/Samity.cshtml", samities);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.samity", PermissionOperation.Add)]
    public async Task<IActionResult> SaveSamity(
        Guid? id,
        string name,
        string centerName,
        Guid branchId,
        Guid leaderMemberId,
        Guid? assistantLeaderMemberId,
        string? fieldOfficerName,
        string meetingDay,
        string meetingTime,
        string? meetingLocation,
        DateOnly? formationDate,
        int minMembers,
        int maxMembers,
        string status,
        List<Guid>? memberIds,
        CancellationToken ct = default)
    {
        var req = new SaveSamityRequest(
            id,
            name ?? string.Empty,
            centerName ?? string.Empty,
            branchId,
            leaderMemberId,
            assistantLeaderMemberId,
            fieldOfficerName,
            meetingDay,
            meetingTime,
            meetingLocation,
            formationDate,
            minMembers,
            maxMembers,
            status,
            memberIds ?? new List<Guid>());

        var res = await _groupLendingService.SaveSamityAsync(req, ct);
        if (!res.Succeeded)
            TempData["Error"] = res.ErrorMessage ?? "Failed to save samity.";
        else
            TempData["Success"] = $"Samity '{res.Samity!.Name}' saved.";

        return RedirectToAction(nameof(Samity));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("groups.samity", PermissionOperation.Edit)]
    public async Task<IActionResult> VerifySamity(Guid id, bool approve, string? remarks, CancellationToken ct = default)
    {
        var res = await _groupLendingService.VerifySamityAsync(id, new VerifySamityRequest(approve, remarks), ct);
        if (!res.Succeeded)
            TempData["Error"] = res.ErrorMessage ?? "Failed to verify samity.";
        else
            TempData["Success"] = approve
                ? $"Samity '{res.Samity!.Name}' formation verified."
                : $"Samity '{res.Samity!.Name}' formation rejected.";

        return RedirectToAction(nameof(Samity));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.samity", PermissionOperation.Add)]
    public async Task<IActionResult> EnrollMember(Guid samityId, Guid memberId, CancellationToken ct = default)
    {
        var res = await _groupLendingService.EnrollMemberAsync(samityId, new EnrollSamityMemberRequest(memberId), ct);
        if (!res.Succeeded)
            TempData["Error"] = res.ErrorMessage ?? "Failed to enroll member.";
        else
            TempData["Success"] = "Member enrolled in samity.";

        return RedirectToAction(nameof(Samity));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.samity", PermissionOperation.Edit)]
    public async Task<IActionResult> WithdrawMember(Guid samityId, Guid memberId, string reason, CancellationToken ct = default)
    {
        var res = await _groupLendingService.WithdrawMemberAsync(samityId, new WithdrawSamityMemberRequest(memberId, reason), ct);
        if (!res.Succeeded)
            TempData["Error"] = res.ErrorMessage ?? "Failed to withdraw member.";
        else
            TempData["Success"] = "Member withdrawn from samity.";

        return RedirectToAction(nameof(Samity));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.samity", PermissionOperation.Delete)]
    public async Task<IActionResult> DeleteSamity(Guid id, CancellationToken ct = default)
    {
        var res = await _groupLendingService.DeleteSamityAsync(id, ct);
        if (!res.Succeeded)
            TempData["Error"] = res.ErrorMessage ?? "Cannot delete samity.";
        else
            TempData["Success"] = "Samity deleted.";

        return RedirectToAction(nameof(Samity));
    }

    // 1B. Group Loan Applications, Approval & Disbursement
    [HttpGet]
    [RequirePermission("groups.loans", PermissionOperation.View)]
    public async Task<IActionResult> GroupLoans(Guid? branchId = null, Guid? samityId = null, string? status = null, CancellationToken ct = default)
    {
        ViewData["Title"] = "Group Loans";
        await EnsureInitialSamitiesAsync();

        var apps = await _groupLendingService.GetGroupLoansAsync(branchId, samityId, status, ct);
        var samities = await _groupLendingService.GetSamitiesAsync(branchId, "Active", null, ct);
        var products = await _loanProductService.GetProductsAsync(new LoanProductFilterRequest(null, true, 1, 50), ct);

        ViewBag.Samities = samities;
        ViewBag.Products = products.Items;
        ViewBag.Branches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync(ct);
        ViewBag.BranchId = branchId;
        ViewBag.SamityId = samityId;
        ViewBag.StatusFilter = status;

        return View("~/Views/Groups/GroupLoans.cshtml", apps);
    }

    [HttpGet]
    [RequirePermission("groups.loans", PermissionOperation.View)]
    public async Task<IActionResult> GroupLoanDetailsJson(Guid id, CancellationToken ct = default)
    {
        var detail = await _groupLendingService.GetGroupLoanByIdAsync(id, ct);
        return detail is null ? NotFound(new { message = "Group loan application not found." }) : Json(detail);
    }

    [HttpGet]
    [RequirePermission("groups.loans", PermissionOperation.View)]
    public async Task<IActionResult> GroupEligibilityJson(Guid samityId, Guid loanProductId, CancellationToken ct = default)
        => Json(await _groupLendingService.EvaluateGroupMembersEligibilityAsync(samityId, loanProductId, ct));

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.loans", PermissionOperation.Add)]
    public async Task<IActionResult> SaveGroupLoan([FromBody] SaveGroupLoanApplicationRequest request, CancellationToken ct = default)
    {
        var res = await _groupLendingService.SaveGroupLoanApplicationAsync(request, ct);
        return res.Succeeded
            ? Json(new { succeeded = true, application = res.Application })
            : StatusCode(res.StatusCode, new { succeeded = false, message = res.ErrorMessage });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.loans", PermissionOperation.Edit)]
    public async Task<IActionResult> ReviewGroupLoan(Guid id, [FromBody] ReviewGroupLoanRequest request, CancellationToken ct = default)
    {
        var res = await _groupLendingService.ReviewGroupLoanAsync(id, request, ct);
        return res.Succeeded
            ? Json(new { succeeded = true, application = res.Application })
            : StatusCode(res.StatusCode, new { succeeded = false, message = res.ErrorMessage });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    [RequirePermission("groups.loans", PermissionOperation.Add)]
    public async Task<IActionResult> DisburseGroupLoan(Guid id, [FromBody] DisburseGroupLoanRequest request, CancellationToken ct = default)
    {
        var res = await _groupLendingService.DisburseGroupLoanAsync(id, request, ct);
        return res.Succeeded
            ? Json(new { succeeded = true, application = res.Application })
            : StatusCode(res.StatusCode, new { succeeded = false, message = res.ErrorMessage });
    }

    [HttpGet]
    [RequirePermission("groups.loans", PermissionOperation.View)]
    public IActionResult SimulateGroupScheduleJson(
        decimal principal,
        decimal annualInterestRate,
        int installmentCount,
        InterestMethod interestMethod,
        RepaymentMethod repaymentMethod,
        InstallmentFrequency frequency,
        DateOnly firstInstallmentDate)
    {
        if (principal <= 0m || installmentCount < 1 || annualInterestRate < 0m ||
            frequency is not (InstallmentFrequency.Weekly or InstallmentFrequency.Monthly))
        {
            return BadRequest(new { message = "Invalid schedule parameters." });
        }

        var sched = GctlMms.Domain.Services.LoanScheduleCalculator.Generate(
            principal,
            annualInterestRate,
            installmentCount,
            interestMethod,
            repaymentMethod,
            frequency,
            firstInstallmentDate);

        return Json(new
        {
            firstInstallment = sched.FirstInstallment,
            totalPrincipal = sched.Principal,
            totalInterest = sched.TotalInterest,
            totalPayable = sched.TotalPayable,
            maturityDate = sched.Rows.LastOrDefault()?.DueDate
        });
    }

    // 1C. Group Meeting Collection
    [HttpGet]
    [RequirePermission("groups.collection", PermissionOperation.View)]
    public async Task<IActionResult> GroupCollection(Guid? samityId = null, DateOnly? asOfDate = null, CancellationToken ct = default)
    {
        ViewData["Title"] = "Group Collection";
        await EnsureInitialSamitiesAsync();

        var samities = await _groupLendingService.GetSamitiesAsync(null, "Active", null, ct);
        var selectedSamityId = samityId ?? samities.FirstOrDefault()?.Id;
        var sheet = selectedSamityId.HasValue
            ? await _groupLendingService.GetGroupCollectionSheetAsync(selectedSamityId.Value, asOfDate, ct)
            : null;

        ViewBag.Samities = samities;
        ViewBag.SelectedSamityId = selectedSamityId;
        ViewBag.AsOfDate = asOfDate ?? DateOnly.FromDateTime(DateTime.UtcNow);

        return View("~/Views/Groups/GroupCollection.cshtml", sheet);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("groups.collection", PermissionOperation.Add)]
    public async Task<IActionResult> CollectGroupMeeting([FromBody] CollectGroupMeetingRequest request, CancellationToken ct = default)
    {
        var res = await _groupLendingService.CollectGroupMeetingAsync(request, ct);
        return res.Succeeded
            ? Json(new { succeeded = true, totalCollected = res.TotalCollected, receipts = res.Receipts })
            : StatusCode(res.StatusCode, new { succeeded = false, message = res.ErrorMessage });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    [RequirePermission("groups.collection", PermissionOperation.Edit)]
    public async Task<IActionResult> ReverseGroupCollection(Guid collectionId, [FromBody] ReverseCollectionRequest request, CancellationToken ct = default)
    {
        var res = await _collectionService.ReverseAsync(collectionId, request, ct);
        return res.Succeeded
            ? Json(new { succeeded = true, reversalReceiptNo = res.ReversingVoucherNo ?? res.ReceiptNo })
            : StatusCode(res.StatusCode, new { succeeded = false, message = res.ErrorMessage });
    }

    // 1D. Group Performance & Monitoring
    [HttpGet]
    [RequirePermission("groups.performance", PermissionOperation.View)]
    public async Task<IActionResult> Performance(Guid? branchId = null, Guid? samityId = null, DateOnly? fromDate = null, DateOnly? toDate = null, CancellationToken ct = default)
    {
        ViewData["Title"] = "Group Performance";
        var summary = await _groupLendingService.GetPerformanceSummaryAsync(branchId, samityId, fromDate, toDate, ct);
        ViewBag.Branches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync(ct);
        ViewBag.Samities = await _groupLendingService.GetSamitiesAsync(branchId, null, null, ct);
        ViewBag.BranchId = branchId;
        ViewBag.SamityId = samityId;
        ViewBag.FromDate = fromDate;
        ViewBag.ToDate = toDate;
        return View("~/Views/Groups/Performance.cshtml", summary);
    }

    // 2. Loan Products
    [HttpGet]
    [RequirePermission("groups.products", PermissionOperation.View)]
    public async Task<IActionResult> LoanProducts(string? search = null, bool? isActive = null, int page = 1, int pageSize = 10, CancellationToken ct = default)
    {
        ViewData["Title"] = "Loan Products";
        var dto = await _loanProductService.GetProductsAsync(new LoanProductFilterRequest(search, isActive, page, pageSize), ct);
        return View("~/Views/Groups/LoanProducts.cshtml", LoanProductViewModel.FromDto(dto, search, isActive));
    }

    [HttpGet]
    [RequirePermission("groups.products", PermissionOperation.View)]
    public async Task<IActionResult> LoanProductsJson(string? search = null, bool? isActive = null, int page = 1, int pageSize = 10, CancellationToken ct = default)
    {
        var dto = await _loanProductService.GetProductsAsync(new LoanProductFilterRequest(search, isActive, page, pageSize), ct);
        return Json(dto);
    }

    [HttpGet]
    [RequirePermission("groups.products", PermissionOperation.View)]
    public async Task<IActionResult> LoanProductDetails(Guid id, CancellationToken ct = default)
    {
        var item = await _loanProductService.GetByIdAsync(id, ct);
        if (item is null) return NotFound(new { message = "Loan product not found." });
        return Json(item);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("groups.products", PermissionOperation.Add)]
    public async Task<IActionResult> SaveLoanProduct(
        Guid? id,
        string? code,
        string nameEn,
        string? nameBn,
        decimal minAmount,
        decimal maxAmount,
        decimal defaultInterestRate,
        InterestMethod defaultInterestMethod,
        RepaymentMethod defaultRepaymentMethod,
        InstallmentFrequency defaultFrequency,
        int defaultInstallments,
        decimal processingFeePercent,
        decimal insurancePercent,
        bool isActive = true,
        bool isGroupLoanEligible = true,
        int minGroupSize = 2,
        decimal? groupMaxAmount = null,
        bool requireGroupGuarantee = true,
        decimal minSavingsPercent = 0m,
        CancellationToken ct = default)
    {
        var req = new SaveLoanProductRequest(
            id, code, nameEn ?? string.Empty, nameBn,
            minAmount, maxAmount, defaultInterestRate,
            defaultInterestMethod, defaultRepaymentMethod, defaultFrequency,
            defaultInstallments, processingFeePercent, insurancePercent, isActive,
            isGroupLoanEligible, minGroupSize, groupMaxAmount, requireGroupGuarantee, minSavingsPercent);

        var result = await _loanProductService.SaveAsync(req, ct);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Failed to save loan product.";
            return RedirectToAction(nameof(LoanProducts));
        }

        TempData["Success"] = $"Loan product '{result.Product!.NameEn}' ({result.Product.Code}) saved.";
        return RedirectToAction(nameof(LoanProducts));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("groups.products", PermissionOperation.Edit)]
    public async Task<IActionResult> ToggleLoanProductStatus(Guid id, bool isActive, CancellationToken ct = default)
    {
        var result = await _loanProductService.ToggleStatusAsync(id, isActive, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return Json(new { succeeded = true, product = result.Product });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("groups.products", PermissionOperation.Delete)]
    public async Task<IActionResult> DeleteLoanProduct(Guid id, CancellationToken ct = default)
    {
        var result = await _loanProductService.DeleteAsync(id, ct);
        if (!result.Succeeded)
            TempData["Error"] = result.ErrorMessage ?? "Cannot delete loan product.";
        else
            TempData["Success"] = "Loan product deleted.";

        return RedirectToAction(nameof(LoanProducts));
    }

    // 3. SMS Reminders (Simulated)
    [RequirePermission("groups.sms", PermissionOperation.View)]
    public async Task<IActionResult> SmsReminders(DateOnly? dueUpTo = null)
    {
        ViewData["Title"] = "SMS Reminders";
        await EnsureInitialSamitiesAsync();

        var targetDate = dueUpTo ?? DateOnly.FromDateTime(DateTime.Now.AddDays(1));
        var dues = await GetMemberDuesAsOfAsync(targetDate);
        var samities = await _db.Samities.AsNoTracking()
            .Where(s => s.Status == "Active")
            .Include(s => s.Members).ThenInclude(sm => sm.Member)
            .OrderBy(s => s.SamityCode)
            .ToListAsync();

        var tpl = Request.Cookies["gctl_sms_tpl"];
        if (string.IsNullOrWhiteSpace(tpl)) tpl = DefaultSmsTemplate;
        var rows = new List<SmsDueRow>();
        foreach (var s in samities)
        {
            foreach (var sm in s.Members)
            {
                if (sm.Member is null) continue;
                if (dues.TryGetValue(sm.MemberId, out var dueAmt) && dueAmt > 0m)
                {
                    var msg = FormatSms(tpl, sm.Member.FullName, dueAmt, s.Name, targetDate);
                    rows.Add(new SmsDueRow(sm.MemberId, sm.Member.FullName, sm.Member.Phone ?? "-", s.Name, dueAmt, msg));
                }
            }
        }

        ViewBag.DueUpTo = targetDate;
        ViewBag.SmsTemplate = tpl;
        ViewBag.SmsLogs = await _db.SmsReminderLogs.AsNoTracking().OrderByDescending(l => l.SentAtUtc).Take(20).ToListAsync();
        return View("~/Views/Groups/SmsReminders.cshtml", rows);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.sms", PermissionOperation.Add)]
    public IActionResult SaveSmsTemplate(string template, DateOnly? dueUpTo)
    {
        var val = string.IsNullOrWhiteSpace(template) ? DefaultSmsTemplate : template.Trim();
        Response.Cookies.Append("gctl_sms_tpl", val, new CookieOptions { HttpOnly = true, IsEssential = true, Expires = DateTimeOffset.UtcNow.AddDays(90) });
        TempData["Success"] = "SMS template updated.";
        return RedirectToAction(nameof(SmsReminders), new { dueUpTo = dueUpTo?.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.sms", PermissionOperation.Add)]
    public async Task<IActionResult> SendSmsReminder(Guid memberId, string memberName, string phone, string samityName, string message, DateOnly? dueUpTo)
    {
        _db.SmsReminderLogs.Add(new SmsReminderLog
        {
            TenantId = _tenant.TenantId,
            LogCode = $"SMS-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()[^6..]}",
            MemberId = memberId,
            MemberName = memberName,
            Phone = phone,
            SamityName = samityName,
            Message = message,
            SentAtUtc = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Reminder logged for {memberName}.";
        return RedirectToAction(nameof(SmsReminders), new { dueUpTo = dueUpTo?.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.sms", PermissionOperation.Add)]
    public async Task<IActionResult> SendAllSmsReminders(DateOnly dueUpTo, string? template)
    {
        var tpl = string.IsNullOrWhiteSpace(template)
            ? (Request.Cookies["gctl_sms_tpl"] ?? DefaultSmsTemplate)
            : template.Trim();
        Response.Cookies.Append("gctl_sms_tpl", tpl, new CookieOptions { HttpOnly = true, IsEssential = true, Expires = DateTimeOffset.UtcNow.AddDays(90) });

        var dues = await GetMemberDuesAsOfAsync(dueUpTo);
        var samities = await _db.Samities.AsNoTracking()
            .Where(s => s.Status == "Active")
            .Include(s => s.Members).ThenInclude(sm => sm.Member)
            .ToListAsync();

        int count = 0;
        foreach (var s in samities)
        {
            foreach (var sm in s.Members)
            {
                if (sm.Member is null) continue;
                if (dues.TryGetValue(sm.MemberId, out var dueAmt) && dueAmt > 0m)
                {
                    count++;
                    _db.SmsReminderLogs.Add(new SmsReminderLog
                    {
                        TenantId = _tenant.TenantId,
                        LogCode = $"SMS-{DateTime.UtcNow:HHmmss}-{count:D2}",
                        MemberId = sm.MemberId,
                        MemberName = sm.Member.FullName,
                        Phone = sm.Member.Phone ?? "-",
                        SamityName = s.Name,
                        Message = FormatSms(tpl, sm.Member.FullName, dueAmt, s.Name, dueUpTo),
                        SentAtUtc = DateTime.UtcNow
                    });
                }
            }
        }
        await _db.SaveChangesAsync();
        TempData["Success"] = $"{count} reminders logged.";
        return RedirectToAction(nameof(SmsReminders), new { dueUpTo = dueUpTo.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.sms", PermissionOperation.Delete)]
    public async Task<IActionResult> ClearSmsLog()
    {
        var logs = await _db.SmsReminderLogs.ToListAsync();
        if (logs.Count > 0)
        {
            _db.SmsReminderLogs.RemoveRange(logs);
            await _db.SaveChangesAsync();
        }
        TempData["Success"] = "SMS log cleared.";
        return RedirectToAction(nameof(SmsReminders));
    }

    private static string FormatSms(string tpl, string name, decimal amount, string samity, DateOnly date) =>
        tpl.Replace("{name}", name)
           .Replace("{amount}", $"৳ {amount:N2}")
           .Replace("{samity}", samity)
           .Replace("{date}", date.ToString("dd-MM-yyyy"));
}

public record SmsDueRow(Guid MemberId, string MemberName, string Phone, string SamityName, decimal DueAmount, string Message);
