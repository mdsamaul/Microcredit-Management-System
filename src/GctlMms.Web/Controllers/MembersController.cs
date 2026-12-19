using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class MembersController : ControllerBase
{
    private readonly IMemberService _memberService;

    public MembersController(IMemberService memberService)
    {
        _memberService = memberService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? branchId,
        [FromQuery] string? search,
        [FromQuery] MemberStatus? status,
        [FromQuery] KycVerificationStatus? verificationStatus,
        [FromQuery] Guid? samityId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _memberService.GetMembersAsync(
            new MemberFilterRequest(search, status, verificationStatus, branchId, samityId, page, pageSize), ct);

        return Ok(new
        {
            totalCount = result.TotalCount,
            page = result.Page,
            pageSize = result.PageSize,
            totalPages = result.TotalPages,
            items = result.Items
        });
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<MemberDetailDto>> GetById(Guid id, CancellationToken ct = default)
    {
        var m = await _memberService.GetByIdAsync(id, ct);
        if (m is null) return NotFound();
        return Ok(m);
    }

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> Register([FromBody] RegisterMemberRequest req, CancellationToken ct = default)
    {
        var result = await _memberService.RegisterAsync(req, null, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return CreatedAtAction(nameof(GetById), new { id = result.Member!.Id }, new
        {
            member = result.Member,
            portalAccount = new { username = result.PortalUsername, defaultPassword = result.DefaultPassword }
        });
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<ActionResult<MemberDetailDto>> UpdateProfile(Guid id, [FromBody] UpdateMemberProfileRequest req, CancellationToken ct = default)
    {
        var result = await _memberService.UpdateProfileAsync(id, req, ct: ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return Ok(result.Member);
    }

    [HttpPut("{id:guid}/nid")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<ActionResult<MemberDetailDto>> UpdateNid(Guid id, [FromBody] UpdateMemberNidRequest req, CancellationToken ct = default)
    {
        var result = await _memberService.UpdateNidAsync(id, req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return Ok(result.Member);
    }

    [HttpPut("{id:guid}/nominee")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<ActionResult<MemberDetailDto>> UpdateNominee(Guid id, [FromBody] NomineeDto req, CancellationToken ct = default)
    {
        var result = await _memberService.UpdateNomineeAsync(id, req, ct: ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return Ok(result.Member);
    }

    [HttpPost("{id:guid}/verify-kyc")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<ActionResult<MemberDetailDto>> VerifyKyc(Guid id, [FromBody] VerifyMemberKycRequest req, CancellationToken ct = default)
    {
        var result = await _memberService.VerifyKycAsync(id, req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return Ok(result.Member);
    }

    [HttpPost("{id:guid}/change-status")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<ActionResult<MemberDetailDto>> ChangeStatus(Guid id, [FromBody] ChangeMemberStatusRequest req, CancellationToken ct = default)
    {
        var result = await _memberService.ChangeStatusAsync(id, req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return Ok(result.Member);
    }
}
