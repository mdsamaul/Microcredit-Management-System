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
    NomineeDto? Nominee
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
    string? PhotoBase64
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
