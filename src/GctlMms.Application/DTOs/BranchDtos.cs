namespace GctlMms.Application.DTOs;

public record BranchFilterRequest(
    string? Search = null,
    string? Status = null,
    int Page = 1,
    int PageSize = 10
);

public record BranchListItemDto(
    Guid Id,
    string BranchCode,
    string ShortCode,
    string NameEn,
    string NameBn,
    string Address,
    string Phone,
    string ManagerName,
    DateOnly OpenedDate,
    bool IsActive,
    int MemberCount,
    int ActiveLoanCount,
    decimal OutstandingPortfolio,
    int SavingsAccountCount,
    decimal SavingsBalance,
    decimal CashBalance
);

public record BranchListResultDto(
    List<BranchListItemDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    int TotalBranches,
    int ActiveBranches,
    int TotalMembers,
    decimal GrossPortfolio,
    bool IsBranchLocked
);

public record BranchAssignedUserDto(
    Guid Id,
    string UserName,
    string FullName,
    string? Email,
    bool IsActive
);

public record BranchDetailsDto(
    Guid Id,
    string BranchCode,
    string ShortCode,
    string NameEn,
    string NameBn,
    string Address,
    string Phone,
    string ManagerName,
    DateOnly OpenedDate,
    bool IsActive,
    int MemberCount,
    int ActiveMemberCount,
    int ActiveLoanCount,
    decimal OutstandingPortfolio,
    int SavingsAccountCount,
    decimal SavingsBalance,
    decimal CashBalance,
    List<BranchAssignedUserDto> AssignedUsers
);

public record BranchOperationResult(
    bool Succeeded,
    string? ErrorMessage = null,
    int StatusCode = 200,
    BranchDto? Branch = null
);
