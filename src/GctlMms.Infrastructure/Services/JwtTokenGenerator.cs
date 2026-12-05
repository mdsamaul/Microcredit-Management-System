using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using GctlMms.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace GctlMms.Infrastructure.Services;

public class JwtTokenGenerator : IJwtTokenGenerator
{
    private readonly IConfiguration _config;

    public JwtTokenGenerator(IConfiguration config)
    {
        _config = config;
    }

    public string GenerateToken(Guid userId, string userName, string fullName, string role, Guid tenantId, Guid? branchId, Guid? memberId)
    {
        var key = _config["Jwt:SecretKey"] ?? "GCTL_MMS_SUPER_SECRET_KEY_2026_CHANGE_IN_PROD_64CHARS_MINIMUM!!";
        var issuer = _config["Jwt:Issuer"] ?? "GctlMms.Api";
        var audience = _config["Jwt:Audience"] ?? "GctlMms.Clients";
        var expiryMinutes = int.TryParse(_config["Jwt:ExpiryMinutes"], out var m) ? m : 480;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, userName),
            new(ClaimTypes.Name, userName),
            new("full_name", fullName),
            new(ClaimTypes.Role, role),
            new("tenant_id", tenantId.ToString())
        };

        if (branchId.HasValue)
            claims.Add(new Claim("branch_id", branchId.Value.ToString()));
        if (memberId.HasValue)
            claims.Add(new Claim("member_id", memberId.Value.ToString()));

        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256
        );

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(expiryMinutes),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
