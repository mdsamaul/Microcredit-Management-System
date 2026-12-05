using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _db;
    private readonly IJwtTokenGenerator _jwt;
    private readonly ITenantContext _tenant;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        AppDbContext db,
        IJwtTokenGenerator jwt,
        ITenantContext tenant)
    {
        _userManager = userManager;
        _db = db;
        _jwt = jwt;
        _tenant = tenant;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(new { message = "Username and password are required." });

        Guid? tenantIdFilter = null;
        if (!string.IsNullOrWhiteSpace(request.TenantCode))
        {
            var t = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(x => x.Code == request.TenantCode && x.IsActive);
            if (t is null) return Unauthorized(new { message = "Invalid or inactive tenant code." });
            tenantIdFilter = t.Id;
        }

        var user = await _userManager.Users
            .FirstOrDefaultAsync(u =>
                u.UserName == request.Username &&
                u.IsActive &&
                (!tenantIdFilter.HasValue || u.TenantId == tenantIdFilter.Value));

        if (user is null || !await _userManager.CheckPasswordAsync(user, request.Password))
            return Unauthorized(new { message = "Invalid username or password." });

        var roles = await _userManager.GetRolesAsync(user);
        var role = roles.FirstOrDefault() ?? "Member";

        var token = _jwt.GenerateToken(
            user.Id,
            user.UserName!,
            user.FullName,
            role,
            user.TenantId,
            user.BranchId,
            user.MemberId
        );

        var profile = new UserProfileDto(
            user.Id,
            user.UserName!,
            user.FullName,
            user.FullNameBn,
            role,
            user.TenantId,
            user.BranchId,
            user.MemberId
        );

        return Ok(new LoginResponse(token, DateTime.UtcNow.AddHours(8), profile));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserProfileDto>> Me()
    {
        if (string.IsNullOrWhiteSpace(_tenant.UserId) || !Guid.TryParse(_tenant.UserId, out var uid))
            return Unauthorized();

        var user = await _userManager.FindByIdAsync(uid.ToString());
        if (user is null) return NotFound();

        var roles = await _userManager.GetRolesAsync(user);
        return Ok(new UserProfileDto(
            user.Id,
            user.UserName!,
            user.FullName,
            user.FullNameBn,
            roles.FirstOrDefault() ?? "Member",
            user.TenantId,
            user.BranchId,
            user.MemberId
        ));
    }
}
