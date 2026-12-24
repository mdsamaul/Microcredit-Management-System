using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Web.Filters;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/groups")]
[Authorize(AuthenticationSchemes = $"{JwtBearerDefaults.AuthenticationScheme},Identity.Application")]
public sealed class GroupsController : ControllerBase
{
    private readonly IGroupLendingService _groupService;
    private readonly ICollectionService _collectionService;

    public GroupsController(IGroupLendingService groupService, ICollectionService collectionService)
    {
        _groupService = groupService;
        _collectionService = collectionService;
    }

    [HttpGet("samities")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("groups.samity", PermissionOperation.View)]
    public async Task<IActionResult> GetSamities(Guid? branchId = null, string? status = null, string? search = null, CancellationToken ct = default)
        => Ok(await _groupService.GetSamitiesAsync(branchId, status, search, ct));

    [HttpGet("samities/{id:guid}")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("groups.samity", PermissionOperation.View)]
    public async Task<IActionResult> GetSamity(Guid id, CancellationToken ct = default)
    {
        var item = await _groupService.GetSamityByIdAsync(id, ct);
        return item is null ? NotFound(new { message = "Samity not found." }) : Ok(item);
    }

    [HttpPost("samities")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.samity", PermissionOperation.Add)]
    public async Task<IActionResult> SaveSamity([FromBody] SaveSamityRequest request, CancellationToken ct = default)
    {
        var res = await _groupService.SaveSamityAsync(request, ct);
        return res.Succeeded ? Ok(res.Samity) : StatusCode(res.StatusCode, new { message = res.ErrorMessage });
    }

    [HttpPost("samities/{id:guid}/verify")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("groups.samity", PermissionOperation.Edit)]
    public async Task<IActionResult> VerifySamity(Guid id, [FromBody] VerifySamityRequest request, CancellationToken ct = default)
    {
        var res = await _groupService.VerifySamityAsync(id, request, ct);
        return res.Succeeded ? Ok(res.Samity) : StatusCode(res.StatusCode, new { message = res.ErrorMessage });
    }

    [HttpPost("samities/{id:guid}/enroll")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.samity", PermissionOperation.Add)]
    public async Task<IActionResult> EnrollMember(Guid id, [FromBody] EnrollSamityMemberRequest request, CancellationToken ct = default)
    {
        var res = await _groupService.EnrollMemberAsync(id, request, ct);
        return res.Succeeded ? Ok(res.Samity) : StatusCode(res.StatusCode, new { message = res.ErrorMessage });
    }

    [HttpPost("samities/{id:guid}/withdraw")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.samity", PermissionOperation.Edit)]
    public async Task<IActionResult> WithdrawMember(Guid id, [FromBody] WithdrawSamityMemberRequest request, CancellationToken ct = default)
    {
        var res = await _groupService.WithdrawMemberAsync(id, request, ct);
        return res.Succeeded ? Ok(res.Samity) : StatusCode(res.StatusCode, new { message = res.ErrorMessage });
    }

    [HttpGet("loans")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("groups.loans", PermissionOperation.View)]
    public async Task<IActionResult> GetGroupLoans(Guid? branchId = null, Guid? samityId = null, string? status = null, CancellationToken ct = default)
        => Ok(await _groupService.GetGroupLoansAsync(branchId, samityId, status, ct));

    [HttpGet("loans/{id:guid}")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("groups.loans", PermissionOperation.View)]
    public async Task<IActionResult> GetGroupLoan(Guid id, CancellationToken ct = default)
    {
        var item = await _groupService.GetGroupLoanByIdAsync(id, ct);
        return item is null ? NotFound(new { message = "Group loan application not found." }) : Ok(item);
    }

    [HttpGet("loans/eligibility")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.loans", PermissionOperation.View)]
    public async Task<IActionResult> EvaluateEligibility(Guid samityId, Guid loanProductId, CancellationToken ct = default)
        => Ok(await _groupService.EvaluateGroupMembersEligibilityAsync(samityId, loanProductId, ct));

    [HttpPost("loans")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.loans", PermissionOperation.Add)]
    public async Task<IActionResult> SaveGroupLoan([FromBody] SaveGroupLoanApplicationRequest request, CancellationToken ct = default)
    {
        var res = await _groupService.SaveGroupLoanApplicationAsync(request, ct);
        return res.Succeeded ? Ok(res.Application) : StatusCode(res.StatusCode, new { message = res.ErrorMessage });
    }

    [HttpPost("loans/{id:guid}/review")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.loans", PermissionOperation.Edit)]
    public async Task<IActionResult> ReviewGroupLoan(Guid id, [FromBody] ReviewGroupLoanRequest request, CancellationToken ct = default)
    {
        var res = await _groupService.ReviewGroupLoanAsync(id, request, ct);
        return res.Succeeded ? Ok(res.Application) : StatusCode(res.StatusCode, new { message = res.ErrorMessage });
    }

    [HttpPost("loans/{id:guid}/disburse")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    [RequirePermission("groups.loans", PermissionOperation.Add)]
    public async Task<IActionResult> DisburseGroupLoan(Guid id, [FromBody] DisburseGroupLoanRequest request, CancellationToken ct = default)
    {
        var res = await _groupService.DisburseGroupLoanAsync(id, request, ct);
        return res.Succeeded ? Ok(res.Application) : StatusCode(res.StatusCode, new { message = res.ErrorMessage });
    }

    [HttpGet("collections/{samityId:guid}")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("groups.collection", PermissionOperation.View)]
    public async Task<IActionResult> GetCollectionSheet(Guid samityId, DateOnly? asOfDate = null, CancellationToken ct = default)
    {
        var sheet = await _groupService.GetGroupCollectionSheetAsync(samityId, asOfDate, ct);
        return sheet is null ? NotFound(new { message = "Samity not found." }) : Ok(sheet);
    }

    [HttpPost("collections")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("groups.collection", PermissionOperation.Add)]
    public async Task<IActionResult> CollectGroupMeeting([FromBody] CollectGroupMeetingRequest request, CancellationToken ct = default)
    {
        var res = await _groupService.CollectGroupMeetingAsync(request, ct);
        return res.Succeeded ? Ok(res) : StatusCode(res.StatusCode, new { message = res.ErrorMessage });
    }

    [HttpPost("collections/{collectionId:guid}/reverse")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    [RequirePermission("groups.collection", PermissionOperation.Edit)]
    public async Task<IActionResult> ReverseCollection(Guid collectionId, [FromBody] ReverseCollectionRequest request, CancellationToken ct = default)
    {
        var res = await _collectionService.ReverseAsync(collectionId, request, ct);
        return res.Succeeded ? Ok(res) : StatusCode(res.StatusCode, new { message = res.ErrorMessage });
    }

    [HttpGet("performance")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer}")]
    [RequirePermission("groups.performance", PermissionOperation.View)]
    public async Task<IActionResult> GetPerformance(Guid? branchId = null, Guid? samityId = null, DateOnly? fromDate = null, DateOnly? toDate = null, CancellationToken ct = default)
        => Ok(await _groupService.GetPerformanceSummaryAsync(branchId, samityId, fromDate, toDate, ct));
}
