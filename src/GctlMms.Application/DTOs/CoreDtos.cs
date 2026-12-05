namespace GctlMms.Application.DTOs;

public record LoginRequest(string Username, string Password, string? TenantCode = null);

public record LoginResponse(
    string Token,
    DateTime ExpiresAtUtc,
    UserProfileDto User
);

public record UserProfileDto(
    Guid Id,
    string Username,
    string FullName,
    string? FullNameBn,
    string Role,
    Guid TenantId,
    Guid? BranchId,
    Guid? MemberId
);

public record BranchDto(
    Guid Id,
    string BranchCode,
    string ShortCode,
    string NameEn,
    string NameBn,
    string Address,
    string Phone,
    string ManagerName,
    DateOnly OpenedDate,
    bool IsActive
);

public record CreateBranchRequest(
    string BranchCode,
    string ShortCode,
    string NameEn,
    string NameBn,
    string Address,
    string Phone,
    string ManagerName,
    DateOnly? OpenedDate
);

public record UpdateBranchRequest(
    string NameEn,
    string NameBn,
    string Address,
    string Phone,
    string ManagerName,
    bool IsActive
);
