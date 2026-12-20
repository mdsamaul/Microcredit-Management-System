using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/audit")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
public class AuditController : ControllerBase
{
    private readonly IAuditControlService _audit;

    public AuditController(IAuditControlService audit)
    {
        _audit = audit;
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard(
        [FromQuery] Guid? branchId,
        [FromQuery] string? module,
        [FromQuery] string? actorName,
        [FromQuery] string? search,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] bool sensitiveOnly = false,
        [FromQuery] string? exceptionStatus = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        var result = await _audit.GetDashboardAsync(
            new AuditTrailFilterRequest(branchId, module, actorName, search, fromDate, toDate, sensitiveOnly, exceptionStatus, page, pageSize),
            ct);

        if (!result.Success)
        {
            return result.StatusCode == 403
                ? StatusCode(403, new { message = result.Error })
                : BadRequest(new { message = result.Error });
        }

        return Ok(result);
    }

    [HttpGet("export")]
    public async Task<IActionResult> ExportCsv(
        [FromQuery] Guid? branchId,
        [FromQuery] string? module,
        [FromQuery] string? actorName,
        [FromQuery] string? search,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] bool sensitiveOnly = false,
        CancellationToken ct = default)
    {
        try
        {
            var bytes = await _audit.ExportTrailCsvAsync(
                new AuditTrailFilterRequest(branchId, module, actorName, search, fromDate, toDate, sensitiveOnly),
                ct);
            return File(bytes, "text/csv", $"audit-trail-{DateTime.UtcNow:yyyyMMdd}.csv");
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, new { message = ex.Message });
        }
    }

    [HttpPost("exceptions/review")]
    public async Task<IActionResult> ReviewException([FromBody] ReviewAuditExceptionRequest req, CancellationToken ct = default)
    {
        var result = await _audit.ReviewExceptionAsync(req, ct);
        if (!result.Success)
        {
            return result.StatusCode switch
            {
                403 => StatusCode(403, new { message = result.Error }),
                404 => NotFound(new { message = result.Error }),
                409 => Conflict(new { message = result.Error }),
                _ => BadRequest(new { message = result.Error })
            };
        }

        return Ok(new { status = result.Status });
    }
}
