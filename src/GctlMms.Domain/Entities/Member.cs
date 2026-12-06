using GctlMms.Domain.Common;
using GctlMms.Domain.Enums;

namespace GctlMms.Domain.Entities;

public class Member : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public string MemberCode { get; set; } = string.Empty; // e.g., MEM-DH-1001
    public string FullName { get; set; } = string.Empty;
    public string? FullNameBn { get; set; }
    public string FatherOrSpouseName { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public string Gender { get; set; } = "Female";
    public string Occupation { get; set; } = string.Empty;
    public decimal MonthlyIncome { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string PresentAddress { get; set; } = string.Empty;
    public string PermanentAddress { get; set; } = string.Empty;

    // KYC & NID
    public string NidNumber { get; set; } = string.Empty;
    public bool NidVerified { get; set; }
    public string? NidDocName { get; set; }
    public string? PhotoBase64 { get; set; }

    public DateOnly RegistrationDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public KycVerificationStatus VerificationStatus { get; set; } = KycVerificationStatus.Pending;
    public string? VerificationRemarks { get; set; }
    public MemberStatus Status { get; set; } = MemberStatus.Inactive;

    // Linked Self-Service Member Portal Identity User
    public Guid? PortalUserId { get; set; }
    public string? PortalUsername { get; set; }

    public Branch? Branch { get; set; }
    public MemberNominee? Nominee { get; set; }
}

public class MemberNominee : TenantBaseEntity
{
    public Guid MemberId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Relation { get; set; } = "Spouse";
    public string NidNumber { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public decimal SharePercent { get; set; } = 100m;
    public string? Address { get; set; }
    public string? SignatureBase64 { get; set; }

    public Member? Member { get; set; }
}
