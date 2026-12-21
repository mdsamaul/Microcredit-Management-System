using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/ops")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class OpsController : ControllerBase
{
    private readonly IOperationsControlService _ops;

    public OpsController(IOperationsControlService ops)
    {
        _ops = ops;
    }

    // ── Cash Handover ───────────────────────────────────────────

    [HttpGet("handovers/expected")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.LoanOfficer},{AppRoles.Accountant}")]
    public async Task<IActionResult> GetExpectedBreakdown(
        [FromQuery] Guid branchId,
        [FromQuery] DateOnly? date,
        [FromQuery] string? officerUserName,
        CancellationToken ct)
    {
        var targetDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var dto = await _ops.GetExpectedHandoverBreakdownAsync(branchId, targetDate, officerUserName, ct);
        return dto is null ? Forbid() : Ok(dto);
    }

    [HttpGet("handovers")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.LoanOfficer},{AppRoles.Accountant}")]
    public async Task<IActionResult> GetHandovers(
        [FromQuery] Guid? branchId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] CashHandoverStage? stage,
        [FromQuery] string? officerUserName,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        var result = await _ops.GetHandoversAsync(branchId, fromDate, toDate, stage, officerUserName, page, pageSize, ct);
        return Ok(result);
    }

    [HttpGet("handovers/{id:guid}")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.LoanOfficer},{AppRoles.Accountant}")]
    public async Task<IActionResult> GetHandoverById(Guid id, CancellationToken ct)
    {
        var dto = await _ops.GetHandoverByIdAsync(id, ct);
        return dto is null ? NotFound() : Ok(dto);
    }

    [HttpPost("handovers")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    public async Task<IActionResult> SubmitHandover([FromBody] SubmitCashHandoverRequest request, CancellationToken ct)
    {
        var res = await _ops.SubmitHandoverAsync(request, ct);
        return ToActionResult(res);
    }

    [HttpPost("handovers/{id:guid}/receive")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    public async Task<IActionResult> CashierReceive(Guid id, [FromBody] CashierReceiveHandoverRequest request, CancellationToken ct)
    {
        var res = await _ops.CashierReceiveHandoverAsync(id, request, ct);
        return ToActionResult(res);
    }

    [HttpPost("handovers/{id:guid}/approve")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> ManagerApprove(Guid id, [FromBody] ManagerApproveHandoverRequest request, CancellationToken ct)
    {
        var res = await _ops.ManagerApproveHandoverAsync(id, request, ct);
        return ToActionResult(res);
    }

    [HttpPost("handovers/{id:guid}/resolve-discrepancy")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    public async Task<IActionResult> ResolveDiscrepancy(Guid id, [FromBody] ResolveHandoverDiscrepancyRequest request, CancellationToken ct)
    {
        var res = await _ops.ResolveDiscrepancyAsync(id, request, ct);
        return ToActionResult(res);
    }

    // ── Day-End Close ───────────────────────────────────────────

    [HttpGet("dayend/preview")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.Accountant}")]
    public async Task<IActionResult> GetDayEndPreview(
        [FromQuery] Guid branchId,
        [FromQuery] DateOnly? date,
        CancellationToken ct)
    {
        var targetDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var dto = await _ops.GetDayEndPreviewAsync(branchId, targetDate, ct);
        return dto is null ? Forbid() : Ok(dto);
    }

    [HttpGet("dayend/history")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.Accountant}")]
    public async Task<IActionResult> GetDayEndHistory(
        [FromQuery] Guid? branchId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        CancellationToken ct)
    {
        var rows = await _ops.GetDayEndHistoryListAsync(branchId, fromDate, toDate, ct);
        return Ok(rows);
    }

    [HttpPost("dayend/request")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.Accountant}")]
    public async Task<IActionResult> RequestDayEndClose([FromBody] RequestDayEndCloseRequest request, CancellationToken ct)
    {
        var res = await _ops.RequestDayEndCloseAsync(request, ct);
        return ToDayEndActionResult(res);
    }

    [HttpPost("dayend/{id:guid}/approve")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> ApproveDayEndClose(Guid id, [FromBody] ApproveDayEndCloseRequest request, CancellationToken ct)
    {
        var res = await _ops.ApproveDayEndCloseAsync(id, request, ct);
        return ToDayEndActionResult(res);
    }

    [HttpPost("dayend/{id:guid}/reopen")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> ReopenDayEndClose(Guid id, [FromBody] ReopenDayEndCloseRequest request, CancellationToken ct)
    {
        var res = await _ops.ReopenDayEndCloseAsync(id, request, ct);
        return ToDayEndActionResult(res);
    }

    private IActionResult ToActionResult(CashHandoverOperationResult res)
    {
        if (res.Success)
            return res.StatusCode == 201 ? StatusCode(201, res) : Ok(res);
        return StatusCode(res.StatusCode, new { message = res.Message });
    }

    private IActionResult ToDayEndActionResult(DayEndOperationResult res)
    {
        if (res.Success)
            return Ok(res);
        return StatusCode(res.StatusCode, new { message = res.Message });
    }
}
