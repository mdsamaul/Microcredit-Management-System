using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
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
    private const string DefaultSmsTemplate = "Dear {name}, your installment of {amount} for {samity} is due on {date}. Please pay at the meeting. - GCTL MMS";

    public GroupsMvcController(AppDbContext db, ITenantContext tenant, ILoanProductService loanProductService)
    {
        _db = db;
        _tenant = tenant;
        _loanProductService = loanProductService;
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
    public async Task<IActionResult> Samity()
    {
        ViewData["Title"] = "Samity / Group";
        await EnsureInitialSamitiesAsync();

        var samities = await _db.Samities.AsNoTracking()
            .Include(s => s.Branch)
            .Include(s => s.LeaderMember)
            .Include(s => s.Members).ThenInclude(sm => sm.Member)
            .OrderBy(s => s.SamityCode)
            .ToListAsync();

        var today = DateOnly.FromDateTime(DateTime.Now);
        ViewBag.MemberDues = await GetMemberDuesAsOfAsync(today);
        ViewBag.Branches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync();
        ViewBag.Members = await _db.Members.AsNoTracking().Where(m => m.Status == MemberStatus.Active).OrderBy(m => m.MemberCode).ToListAsync();

        return View("~/Views/Groups/Samity.cshtml", samities);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> SaveSamity(
        Guid? id,
        string name,
        string centerName,
        Guid branchId,
        Guid leaderMemberId,
        string meetingDay,
        string meetingTime,
        string status,
        List<Guid>? memberIds)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(centerName))
        {
            TempData["Error"] = "Samity name and center are required.";
            return RedirectToAction(nameof(Samity));
        }

        var ids = (memberIds ?? new List<Guid>()).Distinct().ToList();
        if (leaderMemberId != Guid.Empty && !ids.Contains(leaderMemberId)) ids.Add(leaderMemberId);

        if (leaderMemberId == Guid.Empty)
        {
            TempData["Error"] = "Select a group leader.";
            return RedirectToAction(nameof(Samity));
        }
        if (ids.Count < 2)
        {
            TempData["Error"] = "A samity needs at least 2 members.";
            return RedirectToAction(nameof(Samity));
        }

        Samity samity;
        if (id.HasValue && id.Value != Guid.Empty)
        {
            samity = await _db.Samities.Include(s => s.Members).FirstOrDefaultAsync(s => s.Id == id.Value) ?? new Samity();
            if (samity.Id == Guid.Empty) return NotFound();

            _db.SamityMembers.RemoveRange(samity.Members);
            samity.Name = name.Trim();
            samity.CenterName = centerName.Trim();
            samity.BranchId = branchId;
            samity.LeaderMemberId = leaderMemberId;
            samity.MeetingDay = string.IsNullOrWhiteSpace(meetingDay) ? "Sunday" : meetingDay;
            samity.MeetingTime = string.IsNullOrWhiteSpace(meetingTime) ? "10:00" : meetingTime;
            samity.Status = status == "Inactive" ? "Inactive" : "Active";
            samity.Members = ids.Select(mid => new SamityMember { TenantId = _tenant.TenantId, SamityId = samity.Id, MemberId = mid }).ToList();
        }
        else
        {
            var seq = await _db.Samities.CountAsync() + 1;
            var code = $"SMT-{seq:D3}";
            while (await _db.Samities.AnyAsync(s => s.SamityCode == code))
            {
                seq++;
                code = $"SMT-{seq:D3}";
            }
            samity = new Samity
            {
                TenantId = _tenant.TenantId,
                SamityCode = code,
                Name = name.Trim(),
                CenterName = centerName.Trim(),
                BranchId = branchId,
                LeaderMemberId = leaderMemberId,
                MeetingDay = string.IsNullOrWhiteSpace(meetingDay) ? "Sunday" : meetingDay,
                MeetingTime = string.IsNullOrWhiteSpace(meetingTime) ? "10:00" : meetingTime,
                Status = status == "Inactive" ? "Inactive" : "Active",
                Members = ids.Select(mid => new SamityMember { TenantId = _tenant.TenantId, MemberId = mid }).ToList()
            };
            _db.Samities.Add(samity);
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = branchId,
            Module = "Samity",
            Action = id.HasValue ? "Updated Samity" : "Created Samity",
            RefId = samity.SamityCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = $"{samity.Name} ({ids.Count} members)"
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Samity '{samity.Name}' saved.";
        return RedirectToAction(nameof(Samity));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> DeleteSamity(Guid id)
    {
        var samity = await _db.Samities.FirstOrDefaultAsync(s => s.Id == id);
        if (samity is null) return RedirectToAction(nameof(Samity));

        _db.Samities.Remove(samity);
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = samity.BranchId,
            Module = "Samity",
            Action = "Deleted Samity",
            RefId = samity.SamityCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = samity.Name
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Samity '{samity.Name}' deleted.";
        return RedirectToAction(nameof(Samity));
    }

    // 2. Loan Products
    [HttpGet]
    public async Task<IActionResult> LoanProducts(string? search = null, bool? isActive = null, int page = 1, int pageSize = 10, CancellationToken ct = default)
    {
        ViewData["Title"] = "Loan Products";
        var dto = await _loanProductService.GetProductsAsync(new LoanProductFilterRequest(search, isActive, page, pageSize), ct);
        return View("~/Views/Groups/LoanProducts.cshtml", LoanProductViewModel.FromDto(dto, search, isActive));
    }

    [HttpGet]
    public async Task<IActionResult> LoanProductsJson(string? search = null, bool? isActive = null, int page = 1, int pageSize = 10, CancellationToken ct = default)
    {
        var dto = await _loanProductService.GetProductsAsync(new LoanProductFilterRequest(search, isActive, page, pageSize), ct);
        return Json(dto);
    }

    [HttpGet]
    public async Task<IActionResult> LoanProductDetails(Guid id, CancellationToken ct = default)
    {
        var item = await _loanProductService.GetByIdAsync(id, ct);
        if (item is null) return NotFound(new { message = "Loan product not found." });
        return Json(item);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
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
        CancellationToken ct = default)
    {
        var req = new SaveLoanProductRequest(
            id, code, nameEn ?? string.Empty, nameBn,
            minAmount, maxAmount, defaultInterestRate,
            defaultInterestMethod, defaultRepaymentMethod, defaultFrequency,
            defaultInstallments, processingFeePercent, insurancePercent, isActive);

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
