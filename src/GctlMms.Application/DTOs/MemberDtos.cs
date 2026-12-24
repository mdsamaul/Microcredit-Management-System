using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs;

public record NomineeDto(
    string FullName,
    string Relation,
    string NidNumber,
    string Phone,
    decimal SharePercent,
    string? Address
);

public record MemberListItemDto(
    Guid Id,
    string MemberCode,
    string FullName,
    string? FullNameBn,
    Guid BranchId,
    string BranchName,
    string Phone,
    string NidNumber,
    bool NidVerified,
    string VerificationStatus,
    string Status,
    DateOnly RegistrationDate,
    string? PortalUsername
);

public record MemberDetailDto(
    Guid Id,
    string MemberCode,
    Guid BranchId,
    string BranchCode,
    string BranchName,
    string FullName,
    string? FullNameBn,
    string FatherOrSpouseName,
    DateOnly DateOfBirth,
    string Gender,
    string Occupation,
    decimal MonthlyIncome,
    string Phone,
    string? Email,
    string PresentAddress,
    string PermanentAddress,
    string NidNumber,
    bool NidVerified,
    string? NidDocName,
    string? PhotoBase64,
    DateOnly RegistrationDate,
    string VerificationStatus,
    string? VerificationRemarks,
    string Status,
    string? PortalUsername,
    NomineeDto? Nominee,
    string? RowVersionBase64 = null
);

public record RegisterMemberRequest(
    Guid BranchId,
    string FullName,
    string? FullNameBn,
    string FatherOrSpouseName,
    DateOnly DateOfBirth,
    string Gender,
    string Occupation,
    decimal MonthlyIncome,
    string Phone,
    string? Email,
    string PresentAddress,
    string PermanentAddress,
    string NidNumber,
    string? NidDocName,
    string? PhotoBase64,
    DateOnly? RegistrationDate,
    NomineeDto Nominee
);

public record UpdateMemberProfileRequest(
    Guid BranchId,
    string FullName,
    string? FullNameBn,
    string FatherOrSpouseName,
    DateOnly DateOfBirth,
    string Gender,
    string Occupation,
    decimal MonthlyIncome,
    string Phone,
    string? Email,
    string PresentAddress,
    string PermanentAddress,
    string? PhotoBase64,
    string? RowVersionBase64 = null
);

public record UpdateMemberNidRequest(
    string NidNumber,
    bool NidVerified,
    string? NidDocName
);

public record VerifyMemberKycRequest(
    KycVerificationStatus Decision, // Verified, Returned, Rejected
    string Remarks
);

public record ChangeMemberStatusRequest(
    MemberStatus NewStatus,
    string Reason
);

public record MemberFilterRequest(
    string? Search = null,
    MemberStatus? Status = null,
    KycVerificationStatus? VerificationStatus = null,
    Guid? BranchId = null,
    Guid? SamityId = null,
    int Page = 1,
    int PageSize = 15
);

public record MemberOptionDto(Guid Id, string Label);

public record MemberSamityDto(Guid SamityId, string SamityCode, string SamityName, string CenterName);

public record MemberDirectoryItemDto(
    Guid Id,
    string MemberCode,
    string FullName,
    string? FullNameBn,
    string FatherOrSpouseName,
    DateOnly DateOfBirth,
    string Gender,
    string Occupation,
    decimal MonthlyIncome,
    Guid BranchId,
    string BranchName,
    string Phone,
    string? Email,
    string PresentAddress,
    string PermanentAddress,
    string NidNumber,
    bool NidVerified,
    string VerificationStatus,
    string Status,
    DateOnly RegistrationDate,
    string? PhotoBase64,
    string? PortalUsername,
    int ActiveLoanCount,
    decimal SavingsBalance,
    string? SamityName,
    string? NomineeName,
    string? NomineeRelation,
    string? NomineePhone,
    string? RowVersionBase64 = null
);

public record MemberListResultDto(
    List<MemberDirectoryItemDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    bool IsBranchLocked,
    Guid? EffectiveBranchId,
    List<MemberOptionDto> Branches,
    List<MemberOptionDto> Samities
);

public record MemberOperationResult(
    bool Succeeded,
    string? ErrorMessage = null,
    int StatusCode = 200,
    MemberDetailDto? Member = null,
    string? PortalUsername = null,
    string? DefaultPassword = null
);

public record MemberDetailsSnapshot(
    GctlMms.Domain.Entities.Member Member,
    List<GctlMms.Domain.Entities.Member> AllMembers,
    List<GctlMms.Domain.Entities.Branch> Branches,
    List<GctlMms.Domain.Entities.Loan> Loans,
    List<GctlMms.Domain.Entities.SavingsAccount> Savings,
    List<GctlMms.Domain.Entities.SavingsTransaction> SavingsTransactions,
    List<GctlMms.Domain.Entities.AuditLog> Audits,
    List<MemberSamityDto> Samities
);

public record MemberSubPageSnapshot(
    List<GctlMms.Domain.Entities.Member> Members,
    Dictionary<Guid, int> LoanCounts,
    Dictionary<Guid, decimal> SavingsTotals
);
