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

    [HttpGet]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.LoanOfficer},{AppRoles.Accountant}")]
    public async Task<IActionResult> ExportHandoversCsv(
        Guid? branchId = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CashHandoverStage? stage = null,
        string? officer = null,
        CancellationToken ct = default)
    {
        var list = await _ops.GetHandoversAsync(
            IsBranchLocked ? _tenant.BranchId : branchId,
            fromDate, toDate, stage, officer, 1, 100, ct);

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("HandoverNo,Date,Branch,Officer,ExpectedCash,PhysicalCash,Variance,Stage,DiscrepancyStatus");
        foreach (var h in list.Items)
        {
            sb.AppendLine($"\"{h.HandoverNo}\",{h.HandoverDate:yyyy-MM-dd},\"{h.BranchName.Replace("\"", "\"\"")}\",\"{h.OfficerDisplayName.Replace("\"", "\"\"")}\",{h.ExpectedCashAmount:F2},{h.PhysicalCashAmount:F2},{h.VarianceAmount:F2},{h.Stage},{h.DiscrepancyStatus}");
        }

        return File(System.Text.Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"cash-handovers-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.Accountant}")]
    public async Task<IActionResult> ExportDayEndCsv(Guid? branchId = null, CancellationToken ct = default)
    {
        var rows = await _ops.GetDayEndHistoryListAsync(
            IsBranchLocked ? _tenant.BranchId : branchId,
            null, null, ct);

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("BusinessDate,Branch,Version,Status,OpeningCash,Collections,SavingsDeposits,Disbursements,Withdrawals,ClosingCash,RequestedBy,ApprovedBy,ReopenReason");
        foreach (var r in rows)
        {
            sb.AppendLine($"{r.BusinessDate:yyyy-MM-dd},\"{r.BranchName.Replace("\"", "\"\"")}\",v{r.CloseVersion},{r.Status},{r.CashOpeningBalance:F2},{r.CashCollectionsTotal:F2},{r.CashSavingsDepositsTotal:F2},{r.CashDisbursementsTotal:F2},{r.CashWithdrawalsTotal:F2},{r.CashClosingBalance:F2},\"{r.RequestedBy}\",\"{r.ApprovedBy}\",\"{(r.ReopenReason ?? string.Empty).Replace("\"", "\"\"")}\"");
        }

        return File(System.Text.Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"day-end-closings-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Accountant}")]
    public IActionResult OfficerPerformance()
    {
        ViewData["Title"] = "Officer Performance";
        ViewBag.ModuleTitle = "Officer Performance & Targets";
        ViewBag.ModuleIcon = "fa-solid fa-ranking-star";
        ViewBag.ModuleSubtitle = "Collection, portfolio activity and target achievement per officer — scheduled for Operations & Control Phase 2.";
        return View("Phase2ComingSoon");
    }

    [HttpGet]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public IActionResult BackupRestore()
    {
        ViewData["Title"] = "Backup & Restore";
        ViewBag.ModuleTitle = "Backup, Restore & Integrity Check";
        ViewBag.ModuleIcon = "fa-solid fa-database";
        ViewBag.ModuleSubtitle = "Authorized database snapshot, verification & data integrity checks — scheduled for Operations & Control Phase 2.";
        return View("Phase2ComingSoon");
    }
}
