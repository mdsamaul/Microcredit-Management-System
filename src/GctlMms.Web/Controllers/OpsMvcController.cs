using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers;

[Authorize]
public class OpsMvcController : Controller
{
    private readonly IOperationsControlService _ops;
    private readonly IBranchService _branches;
    private readonly ITenantContext _tenant;

    public OpsMvcController(
        IOperationsControlService ops,
        IBranchService branches,
        ITenantContext tenant)
    {
        _ops = ops;
        _branches = branches;
        _tenant = tenant;
    }

    private bool IsBranchLocked =>
        _tenant.BranchId.HasValue &&
        _tenant.UserRole is not (AppRoles.Admin or AppRoles.Accountant);

    // ═══════════════════════════════════════════════════════════════
    // CASH HANDOVER (Officer -> Cashier -> Manager)
    // ═══════════════════════════════════════════════════════════════

    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.LoanOfficer},{AppRoles.Accountant}")]
    public async Task<IActionResult> CashHandover(
        Guid? branchId = null,
        DateOnly? date = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CashHandoverStage? stage = null,
        string? officer = null,
        int page = 1,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Cash Handover";
        var branches = await _branches.GetAllAccessibleAsync(ct);
        var activeBranches = branches.Where(b => b.IsActive).ToList();

        var effectiveBranchId = IsBranchLocked
            ? _tenant.BranchId!.Value
            : (branchId ?? activeBranches.FirstOrDefault()?.Id ?? Guid.Empty);

        var targetDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var breakdown = effectiveBranchId != Guid.Empty
            ? await _ops.GetExpectedHandoverBreakdownAsync(effectiveBranchId, targetDate, officer, ct)
            : null;

        var list = await _ops.GetHandoversAsync(
            IsBranchLocked ? effectiveBranchId : branchId,
            fromDate,
            toDate,
            stage,
            officer,
            page,
            25,
            ct);

        var vm = new CashHandoverPageViewModel
        {
            SelectedBranchId = effectiveBranchId == Guid.Empty ? null : effectiveBranchId,
            SelectedDate = targetDate,
            FromDate = fromDate,
            ToDate = toDate,
            StageFilter = stage,
            OfficerFilter = officer,
            Page = page,
            IsBranchLocked = IsBranchLocked,
            CurrentUserName = _tenant.UserName ?? string.Empty,
            CurrentUserRole = _tenant.UserRole ?? string.Empty,
            Branches = activeBranches,
            ExpectedBreakdown = breakdown,
            Handovers = list
        };

        return View(vm);
    }

    [HttpGet]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.LoanOfficer},{AppRoles.Accountant}")]
    public async Task<IActionResult> HandoverReceipt(Guid id, CancellationToken ct)
    {
        ViewData["Title"] = "Cash Handover Receipt";
        var dto = await _ops.GetHandoverByIdAsync(id, ct);
        if (dto is null)
            return NotFound();

        return View(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    public async Task<IActionResult> SubmitHandover(
        Guid branchId,
        DateOnly handoverDate,
        string? officerUserName,
        decimal physicalCashAmount,
        string? remarks,
        CancellationToken ct)
    {
        var res = await _ops.SubmitHandoverAsync(
            new SubmitCashHandoverRequest(branchId, handoverDate, officerUserName, physicalCashAmount, remarks),
            ct);

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(CashHandover), new { branchId, date = handoverDate.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    public async Task<IActionResult> CashierReceive(
        Guid id,
        decimal? verifiedPhysicalAmount,
        string? remarks,
        CancellationToken ct)
    {
        var res = await _ops.CashierReceiveHandoverAsync(
            id,
            new CashierReceiveHandoverRequest(verifiedPhysicalAmount, remarks),
            ct);

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(CashHandover));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> ManagerApprove(
        Guid id,
        bool approve,
        string? remarks,
        CancellationToken ct)
    {
        var res = await _ops.ManagerApproveHandoverAsync(
            id,
            new ManagerApproveHandoverRequest(approve, remarks),
            ct);

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(CashHandover));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    public async Task<IActionResult> ResolveDiscrepancy(
        Guid id,
        bool postAdjustmentVoucher,
        string? offsetAccountCode,
        string notes,
        CancellationToken ct)
    {
        var res = await _ops.ResolveDiscrepancyAsync(
            id,
            new ResolveHandoverDiscrepancyRequest(postAdjustmentVoucher, offsetAccountCode, notes),
            ct);

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(CashHandover));
    }

    // ═══════════════════════════════════════════════════════════════
    // DAY-END CLOSE & CONTROLLED REOPENING
    // ═══════════════════════════════════════════════════════════════

    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.Accountant}")]
    public async Task<IActionResult> DayEnd(
        Guid? branchId = null,
        DateOnly? businessDate = null,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Day-End Close";
        var branches = await _branches.GetAllAccessibleAsync(ct);
        var activeBranches = branches.Where(b => b.IsActive).ToList();

        var effectiveBranchId = IsBranchLocked
            ? _tenant.BranchId!.Value
            : (branchId ?? activeBranches.FirstOrDefault()?.Id ?? Guid.Empty);

        var targetDate = businessDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var preview = effectiveBranchId != Guid.Empty
            ? await _ops.GetDayEndPreviewAsync(effectiveBranchId, targetDate, ct)
            : null;

        var history = await _ops.GetDayEndHistoryListAsync(
            IsBranchLocked ? effectiveBranchId : branchId,
            null,
            null,
            ct);

        var vm = new DayEndPageViewModel
        {
            SelectedBranchId = effectiveBranchId,
            SelectedBusinessDate = targetDate,
            IsBranchLocked = IsBranchLocked,
            CurrentUserName = _tenant.UserName ?? string.Empty,
            CurrentUserRole = _tenant.UserRole ?? string.Empty,
            Branches = activeBranches,
            Preview = preview,
            HistoryList = history
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.Accountant}")]
    public async Task<IActionResult> RequestDayEndClose(
        Guid branchId,
        DateOnly businessDate,
        string? remarks,
        CancellationToken ct)
    {
        var res = await _ops.RequestDayEndCloseAsync(
            new RequestDayEndCloseRequest(branchId, businessDate, remarks),
            ct);

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(DayEnd), new { branchId, businessDate = businessDate.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> ApproveDayEndClose(
        Guid id,
        Guid branchId,
        DateOnly businessDate,
        bool approve,
        string? remarks,
        CancellationToken ct)
    {
        var res = await _ops.ApproveDayEndCloseAsync(
            id,
            new ApproveDayEndCloseRequest(approve, remarks),
            ct);

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(DayEnd), new { branchId, businessDate = businessDate.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> ReopenDayEndClose(
        Guid id,
        Guid branchId,
        DateOnly businessDate,
        string reason,
        CancellationToken ct)
    {
        var res = await _ops.ReopenDayEndCloseAsync(
            id,
            new ReopenDayEndCloseRequest(reason),
            ct);

        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(DayEnd), new { branchId, businessDate = businessDate.ToString("yyyy-MM-dd") });
    }
}
