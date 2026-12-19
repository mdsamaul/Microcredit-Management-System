using System.Security.Claims;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class DashboardController : Controller
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string dateRange = "all",
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        Guid? branchId = null,
        Guid? loanProductId = null,
        int? loanStatus = null,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Dashboard";
        if (string.Equals(dateRange, "custom", StringComparison.OrdinalIgnoreCase)
            && fromDate.HasValue && toDate.HasValue && fromDate.Value > toDate.Value)
        {
            TempData["Error"] = "From Date cannot be later than To Date.";
            dateRange = "all";
            fromDate = null;
            toDate = null;
        }
        var filter = new DashboardFilterRequest(dateRange, fromDate, toDate, branchId, loanProductId, loanStatus);
        var dto = await _dashboardService.GetDashboardAsync(filter, ct);
        var userRole = User?.FindFirstValue(ClaimTypes.Role) ?? "Staff";
        return View(DashboardViewModel.FromDto(dto, filter, userRole));
    }

    [HttpGet]
    public async Task<IActionResult> GetData(
        string dateRange = "all",
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        Guid? branchId = null,
        Guid? loanProductId = null,
        int? loanStatus = null,
        CancellationToken ct = default)
    {
        if (string.Equals(dateRange, "custom", StringComparison.OrdinalIgnoreCase)
            && fromDate.HasValue && toDate.HasValue && fromDate.Value > toDate.Value)
        {
            return BadRequest(new { error = "From Date cannot be later than To Date." });
        }
        var filter = new DashboardFilterRequest(dateRange, fromDate, toDate, branchId, loanProductId, loanStatus);
        var dto = await _dashboardService.GetDashboardAsync(filter, ct);
        return Json(dto);
    }
}
