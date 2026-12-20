using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
public class AuditMvcController : Controller
{
    private readonly IAuditControlService _audit;

    public AuditMvcController(IAuditControlService audit)
    {
        _audit = audit;
    }

    public async Task<IActionResult> Index(
        string? section = "trail",
        Guid? branchId = null,
        string? module = null,
        string? actorName = null,
        string? search = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        bool sensitiveOnly = false,
        string? exceptionStatus = null,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Internal Control & Audit";
        var activeSection = section is "trail" or "exceptions" or "users" or "reversals" or "sod"
            ? section
            : "trail";

        var data = await _audit.GetDashboardAsync(
            new AuditTrailFilterRequest(branchId, module, actorName, search, fromDate, toDate, sensitiveOnly, exceptionStatus, page, pageSize),
            ct);

        if (!data.Success && data.StatusCode == 403)
            return Forbid();

        return View("~/Views/Audit/Index.cshtml", new AuditDashboardPageViewModel
        {
            ActiveSection = activeSection,
            Data = data
        });
    }

    public async Task<IActionResult> ExportCsv(
        Guid? branchId = null,
        string? module = null,
        string? actorName = null,
        string? search = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        bool sensitiveOnly = false,
        CancellationToken ct = default)
    {
        try
        {
            var bytes = await _audit.ExportTrailCsvAsync(
                new AuditTrailFilterRequest(branchId, module, actorName, search, fromDate, toDate, sensitiveOnly),
                ct);
            return File(bytes, "text/csv", $"audit-trail-{DateTime.UtcNow:yyyyMMdd}.csv");
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewException(
        string exceptionKey,
        string exceptionType,
        string severity,
        Guid? branchId,
        string? refId,
        string? flaggedActor,
        string summary,
        string newStatus,
        string reviewNotes,
        CancellationToken ct = default)
    {
        var result = await _audit.ReviewExceptionAsync(
            new ReviewAuditExceptionRequest(exceptionKey, exceptionType, severity, branchId, refId, flaggedActor, summary, newStatus, reviewNotes),
            ct);

        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
        }
        else
        {
            TempData["Success"] = $"Audit exception updated to {result.Status}.";
        }

        return RedirectToAction(nameof(Index), new { section = "exceptions" });
    }
}
