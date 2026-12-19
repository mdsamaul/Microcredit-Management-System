using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BranchesController : ControllerBase
{
    private readonly IBranchService _branchService;

    public BranchesController(IBranchService branchService)
    {
        _branchService = branchService;
    }

    [HttpGet]
    public async Task<ActionResult<List<BranchDto>>> GetAll(CancellationToken ct = default)
    {
        var items = await _branchService.GetAllAccessibleAsync(ct);
        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<BranchDetailsDto>> GetDetails(Guid id, CancellationToken ct = default)
    {
        var details = await _branchService.GetDetailsAsync(id, ct);
        if (details is null) return NotFound();
        return Ok(details);
    }

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<ActionResult<BranchDto>> Create([FromBody] CreateBranchRequest req, CancellationToken ct = default)
    {
        var result = await _branchService.CreateAsync(req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return CreatedAtAction(nameof(GetAll), new { id = result.Branch!.Id }, result.Branch);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<ActionResult<BranchDto>> Update(Guid id, [FromBody] UpdateBranchRequest req, CancellationToken ct = default)
    {
        var result = await _branchService.UpdateAsync(id, req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return Ok(result.Branch);
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<ActionResult<BranchDto>> ToggleStatus(Guid id, [FromQuery] bool isActive, CancellationToken ct = default)
    {
        var result = await _branchService.ToggleStatusAsync(id, isActive, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });

        return Ok(result.Branch);
    }
}
