using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class BranchesMvcController : Controller
{
    private readonly IBranchService _branchService;

    public BranchesMvcController(IBranchService branchService)
    {
        _branchService = branchService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search = null, string? status = null, int page = 1, int pageSize = 10, CancellationToken ct = default)
    {
        ViewData["Title"] = "Branch Management";
        var dto = await _branchService.GetBranchesAsync(new BranchFilterRequest(search, status, page, pageSize), ct);
        var vm = BranchViewModel.FromDto(dto, search, status);
        return View("~/Views/Branches/Index.cshtml", vm);
    }

    [HttpGet]
    public async Task<IActionResult> ListJson(string? search = null, string? status = null, int page = 1, int pageSize = 10, CancellationToken ct = default)
    {
        var dto = await _branchService.GetBranchesAsync(new BranchFilterRequest(search, status, page, pageSize), ct);
        return Json(dto);
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct = default)
    {
        var details = await _branchService.GetDetailsAsync(id, ct);
        if (details is null)
            return NotFound(new { message = "Branch not found or access denied." });

        return Json(details);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> Create(
        string? branchCode,
        string shortCode,
        string nameEn,
        string? nameBn,
        string address,
        string? phone,
        string managerName,
        DateOnly? openedDate = null,
        bool isActive = true,
        CancellationToken ct = default)
    {
        var req = new CreateBranchRequest(
            branchCode ?? string.Empty,
            shortCode ?? string.Empty,
            nameEn ?? string.Empty,
            nameBn ?? string.Empty,
            address ?? string.Empty,
            phone ?? string.Empty,
            managerName ?? string.Empty,
            openedDate);

        var result = await _branchService.CreateAsync(req, ct);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Failed to create branch.";
            return RedirectToAction(nameof(Index));
        }

        if (!isActive && result.Branch is not null)
        {
            await _branchService.ToggleStatusAsync(result.Branch.Id, false, ct);
        }

        TempData["Success"] = $"Branch {result.Branch!.BranchCode} ({result.Branch.ShortCode}) created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> Edit(
        Guid id,
        string nameEn,
        string? nameBn,
        string address,
        string? phone,
        string managerName,
        bool isActive = false,
        CancellationToken ct = default)
    {
        var req = new UpdateBranchRequest(
            nameEn ?? string.Empty,
            nameBn ?? string.Empty,
            address ?? string.Empty,
            phone ?? string.Empty,
            managerName ?? string.Empty,
            isActive);

        var result = await _branchService.UpdateAsync(id, req, ct);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Failed to update branch.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = $"Branch {result.Branch!.BranchCode} updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> ToggleStatus(Guid id, bool isActive, CancellationToken ct = default)
    {
        var result = await _branchService.ToggleStatusAsync(id, isActive, ct);
        if (!result.Succeeded)
        {
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage ?? "Unable to update branch status." });
        }

        return Json(new { succeeded = true, branch = result.Branch });
    }
}
