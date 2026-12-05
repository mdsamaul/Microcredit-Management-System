namespace GctlMms.Application.Common.Interfaces;

public interface ITenantContext
{
    Guid TenantId { get; }
    Guid? BranchId { get; }
    string? UserId { get; }
    string? UserName { get; }
    string? UserRole { get; }
    bool HasTenant { get; }
}

public interface IJwtTokenGenerator
{
    string GenerateToken(Guid userId, string userName, string fullName, string role, Guid tenantId, Guid? branchId, Guid? memberId);
}
