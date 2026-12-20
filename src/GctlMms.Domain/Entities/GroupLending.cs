using GctlMms.Domain.Common;
using GctlMms.Domain.Enums;

namespace GctlMms.Domain.Entities;

public class Samity : TenantBaseEntity
{
    public string SamityCode { get; set; } = string.Empty; // e.g., SMT-001
    public string Name { get; set; } = string.Empty;
    public string CenterName { get; set; } = string.Empty;
    public Guid BranchId { get; set; }
    public Guid? LeaderMemberId { get; set; }
    public Guid? AssistantLeaderMemberId { get; set; }
    public string FieldOfficerName { get; set; } = string.Empty;
    public string MeetingDay { get; set; } = "Sunday";
    public string MeetingTime { get; set; } = "10:00";
    public string MeetingLocation { get; set; } = string.Empty;
    public DateOnly FormationDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public int MinMembers { get; set; } = 2;
    public int MaxMembers { get; set; } = 30;
    public string Status { get; set; } = "Active"; // Active / Inactive / Suspended / Closed
    public GroupVerificationStatus VerificationStatus { get; set; } = GroupVerificationStatus.Pending;
    public string? VerificationRemarks { get; set; }
    public string? CreatedByUserId { get; set; }
    public string? VerifiedByUserId { get; set; }
    public string? VerifiedByName { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }

    public Branch? Branch { get; set; }
    public Member? LeaderMember { get; set; }
    public Member? AssistantLeaderMember { get; set; }
    public ICollection<SamityMember> Members { get; set; } = new List<SamityMember>();
    public ICollection<GroupLoanApplication> GroupLoanApplications { get; set; } = new List<GroupLoanApplication>();
}

public class SamityMember : TenantBaseEntity
{
    public Guid SamityId { get; set; }
    public Guid MemberId { get; set; }
    public DateTime JoinedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? WithdrawnAtUtc { get; set; }
    public string? WithdrawalReason { get; set; }
    public bool IsActive { get; set; } = true;

    public Samity? Samity { get; set; }
    public Member? Member { get; set; }
}

public class GroupLoanApplication : TenantBaseEntity
{
    public string ApplicationCode { get; set; } = string.Empty; // e.g., GL-2026-0001
    public Guid SamityId { get; set; }
    public Guid BranchId { get; set; }
    public Guid LoanProductId { get; set; }
    public string Purpose { get; set; } = string.Empty;

    public decimal RequestedAmount { get; set; }
    public decimal ApprovedAmount { get; set; }

    public decimal AnnualInterestRate { get; set; }
    public InterestMethod InterestMethod { get; set; } = InterestMethod.Declining;
    public RepaymentMethod RepaymentMethod { get; set; } = RepaymentMethod.Emi;
    public InstallmentFrequency Frequency { get; set; } = InstallmentFrequency.Weekly;
    public int InstallmentCount { get; set; } = 46;
    public int GracePeriodDays { get; set; }
    public HolidayAdjustmentRule HolidayRule { get; set; } = HolidayAdjustmentRule.NextBusinessDay;
    public string MonthEndRule { get; set; } = "clamp";
    public DateOnly FirstInstallmentDate { get; set; }

    public string? DisbursementMethod { get; set; }
    public DateOnly? DisbursedDate { get; set; }

    public GroupLoanStatus Status { get; set; } = GroupLoanStatus.Draft;
    public DateOnly ApplicationDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public string? CreatedByUserId { get; set; }
    public string? CreatedByName { get; set; }
    public string? VerifiedByUserId { get; set; }
    public DateOnly? VerifiedDate { get; set; }
    public string? RecommendedByUserId { get; set; }
    public DateOnly? RecommendedDate { get; set; }
    public string? ApprovedByUserId { get; set; }
    public DateOnly? ApprovedDate { get; set; }
    public string? Remarks { get; set; }

    public Samity? Samity { get; set; }
    public Branch? Branch { get; set; }
    public LoanProduct? LoanProduct { get; set; }
    public ICollection<GroupLoanMemberAllocation> Allocations { get; set; } = new List<GroupLoanMemberAllocation>();
    public ICollection<GroupLoanApprovalHistory> ApprovalHistory { get; set; } = new List<GroupLoanApprovalHistory>();
}

public class GroupLoanMemberAllocation : TenantBaseEntity
{
    public Guid GroupLoanApplicationId { get; set; }
    public Guid MemberId { get; set; }
    public Guid? LoanId { get; set; }
    public decimal RequestedAmount { get; set; }
    public decimal ApprovedAmount { get; set; }
    public decimal ProcessingFee { get; set; }
    public decimal EstimatedMonthlyCapacity { get; set; }
    public decimal ExistingOutstanding { get; set; }
    public decimal SavingsBalance { get; set; }
    public bool IsEligible { get; set; } = true;
    public string? EligibilityNotes { get; set; }
    public Guid? GuarantorMemberId { get; set; }
    public string? GuarantorNotes { get; set; }

    public GroupLoanApplication? GroupLoanApplication { get; set; }
    public Member? Member { get; set; }
    public Loan? Loan { get; set; }
    public Member? GuarantorMember { get; set; }
}

public class GroupLoanApprovalHistory : TenantBaseEntity
{
    public Guid GroupLoanApplicationId { get; set; }
    public string Stage { get; set; } = string.Empty;
    public string? ActorUserId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string ActorRole { get; set; } = string.Empty;
    public decimal? Amount { get; set; }
    public string? Remarks { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;

    public GroupLoanApplication? GroupLoanApplication { get; set; }
}

public class SmsReminderLog : TenantBaseEntity
{
    public string LogCode { get; set; } = string.Empty;
    public Guid? MemberId { get; set; }
    public string MemberName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string SamityName { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime SentAtUtc { get; set; } = DateTime.UtcNow;
}
