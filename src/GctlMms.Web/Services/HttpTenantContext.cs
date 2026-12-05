using System.Security.Claims;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Infrastructure.Persistence;

namespace GctlMms.Web.Services;

public class HttpTenantContext : ITenantContext
{
    private readonly IHttpContextAccessor _http;

    public HttpTenantContext(IHttpContextAccessor http)
    {
        _http = http;
    }

    public Guid TenantId
    {
        get
        {
            var ctx = _http.HttpContext;
            if (ctx is null) return DbSeeder.DefaultTenantId;

            var claim = ctx.User?.FindFirstValue("tenant_id");
            if (Guid.TryParse(claim, out var fromClaim)) return fromClaim;

            if (ctx.Request.Headers.TryGetValue("X-Tenant-Id", out var hdr) && Guid.TryParse(hdr.FirstOrDefault(), out var fromHeader))
                return fromHeader;

            return DbSeeder.DefaultTenantId;
        }
    }

    public bool HasTenant => TenantId != Guid.Empty;

    public Guid? BranchId
    {
        get
        {
            var claim = _http.HttpContext?.User?.FindFirstValue("branch_id");
            return Guid.TryParse(claim, out var id) ? id : null;
        }
    }

    public string? UserId => _http.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? _http.HttpContext?.User?.FindFirstValue("sub");

    public string? UserName => _http.HttpContext?.User?.Identity?.Name;

    public string? UserRole => _http.HttpContext?.User?.FindFirstValue(ClaimTypes.Role);
}
