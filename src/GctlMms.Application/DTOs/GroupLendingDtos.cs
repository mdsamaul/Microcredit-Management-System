using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs;

public record SamityMemberDto(
    Guid MemberId,
    string MemberCode,
    string FullName,
    string? FullNameBn,
    string Phone,
    bool IsLeader,
    bool IsAssistantLeader,
    bool IsActive,
    DateTime JoinedAtUtc,
    DateTime? WithdrawnAtUtc,
    string? WithdrawalReason,
    bool IsKycVerified,
    string MemberStatus,
    decimal CurrentDue,
    decimal SavingsBalance
);

public record GroupFormationChecklistDto(
    bool HasMinimumMembers,
    bool WithinMaximumMembers,
    bool AllMembersActive,
    bool AllMembersKycVerified,
    bool HasLeader,
    bool NoDuplicateActiveMembership,
    bool IsReadyForVerification
);

public record SamityListItemDto(
    Guid Id,
    string SamityCode,
    string Name,
    string CenterName,
    Guid BranchId,
    string BranchName,
    Guid? LeaderMemberId,
    string LeaderName,
    Guid? AssistantLeaderMemberId,
    string AssistantLeaderName,
    string FieldOfficerName,
    string MeetingDay,
    string MeetingTime,
    string MeetingLocation,
    DateOnly FormationDate,
    int MinMembers,
    int MaxMembers,
    int ActiveMemberCount,
    decimal CurrentDue,
    string Status,
    string VerificationStatus,
    string? VerificationRemarks,
    string? CreatedByUserId,
    string? VerifiedByName,
    DateTime? VerifiedAtUtc,
    GroupFormationChecklistDto Checklist,
    List<SamityMemberDto> Members
);

public record SaveSamityRequest(
    Guid? Id,
    string Name,
    string CenterName,
    Guid BranchId,
    Guid LeaderMemberId,
    Guid? AssistantLeaderMemberId,
    string? FieldOfficerName,
    string MeetingDay,
    string MeetingTime,
    string? MeetingLocation,
    DateOnly? FormationDate,
    int MinMembers,
    int MaxMembers,
    string Status,
    List<Guid> MemberIds
);

public record VerifySamityRequest(
    bool Approve,
    string? Remarks
);

public record EnrollSamityMemberRequest(
    Guid MemberId
);

public record WithdrawSamityMemberRequest(
    Guid MemberId,
    string Reason
);

public record SamityOperationResult(
    bool Succeeded,
    string? ErrorMessage = null,
    int StatusCode = 200,
    SamityListItemDto? Samity = null
);

public record GroupMemberLoanInput(
    Guid MemberId,
    decimal RequestedAmount,
    Guid? GuarantorMemberId = null,
    string? GuarantorNotes = null
);

public record SaveGroupLoanApplicationRequest(
    Guid? Id,
    Guid SamityId,
    Guid LoanProductId,
    string Purpose,
    decimal RequestedAmount,
    decimal AnnualInterestRate,
    InterestMethod InterestMethod,
    RepaymentMethod RepaymentMethod,
    InstallmentFrequency Frequency,
    int InstallmentCount,
    DateOnly FirstInstallmentDate,
    int GracePeriodDays,
    HolidayAdjustmentRule HolidayRule,
    string MonthEndRule,
    bool SubmitImmediately,
    List<GroupMemberLoanInput> MemberRequests
);

public record GroupMemberApprovalInput(
    Guid MemberId,
    decimal ApprovedAmount
);

public record ReviewGroupLoanRequest(
    string Action, // Verify, Recommend, Approve, Return, Reject
    string? Remarks,
    List<GroupMemberApprovalInput>? MemberApprovals = null
);

public record DisburseGroupLoanRequest(
    string DisbursementMethod,
    DateOnly? DisbursedDate,
    string? ReferenceNo,
    string? Remarks
);

public record GroupLoanAllocationDto(
    Guid Id,
    Guid MemberId,
    string MemberCode,
    string MemberName,
    Guid? LoanId,
    string? LoanCode,
    decimal RequestedAmount,
    decimal ApprovedAmount,
    decimal ProcessingFee,
    decimal EstimatedMonthlyCapacity,
    decimal ExistingOutstanding,
    decimal SavingsBalance,
    bool IsEligible,
    string? EligibilityNotes,
    Guid? GuarantorMemberId,
    string? GuarantorMemberName,
    string? GuarantorNotes
);

public record GroupLoanApprovalHistoryDto(
    string Stage,
    string ActorName,
    string ActorRole,
    decimal? Amount,
    string? Remarks,
    DateTime TimestampUtc
);

public record GroupLoanApplicationListItemDto(
    Guid Id,
    string ApplicationCode,
    Guid SamityId,
    string SamityCode,
    string SamityName,
    Guid BranchId,
    string BranchName,
    Guid LoanProductId,
    string ProductName,
    string Purpose,
    decimal RequestedAmount,
    decimal ApprovedAmount,
    int MemberCount,
    string Status,
    DateOnly ApplicationDate,
    DateOnly? DisbursedDate,
    string? CreatedByUserId,
    string? CreatedByName
);

public record GroupLoanApplicationDetailDto(
    Guid Id,
    string ApplicationCode,
    Guid SamityId,
    string SamityCode,
    string SamityName,
    Guid BranchId,
    string BranchName,
    Guid LoanProductId,
    string ProductName,
    string Purpose,
    decimal RequestedAmount,
    decimal ApprovedAmount,
    decimal AnnualInterestRate,
    string InterestMethod,
    string RepaymentMethod,
    string Frequency,
    int InstallmentCount,
    int GracePeriodDays,
    string HolidayRule,
    string MonthEndRule,
    DateOnly FirstInstallmentDate,
    string? DisbursementMethod,
    DateOnly? DisbursedDate,
    string Status,
    DateOnly ApplicationDate,
    string? CreatedByUserId,
    string? CreatedByName,
    string? Remarks,
    List<GroupLoanAllocationDto> Allocations,
    List<GroupLoanApprovalHistoryDto> History
);

public record GroupLoanOperationResult(
    bool Succeeded,
    string? ErrorMessage = null,
    int StatusCode = 200,
    GroupLoanApplicationDetailDto? Application = null
);

public record GroupMemberCollectionRowDto(
    Guid LoanId,
    string LoanCode,
    Guid MemberId,
    string MemberCode,
    string MemberName,
    string Phone,
    decimal ScheduledDue,
    decimal OverdueAmount,
    decimal OutstandingTotal,
    decimal LastPaidAmount,
    DateOnly? NextDueDate,
    bool IsOverdue
);

public record GroupCollectionSheetDto(
    Guid SamityId,
    string SamityCode,
    string SamityName,
    string CenterName,
    string BranchName,
    string MeetingDay,
    DateOnly AsOfDate,
    decimal TotalScheduledDue,
    decimal TotalOverdue,
    int UnpaidMemberCount,
    List<GroupMemberCollectionRowDto> Rows,
    List<GroupCollectionReceiptSummaryDto>? RecentReceipts = null
);

public record GroupMemberCollectionInput(
    Guid LoanId,
    decimal Amount,
    bool? IsAdvance = null
);

public record CollectGroupMeetingRequest(
    Guid SamityId,
    DateOnly CollectionDate,
    string PaymentMode,
    string? ReferenceNo,
    string? Remarks,
    List<GroupMemberCollectionInput> Items,
    bool IsAdvance = false
);

public record GroupCollectionReceiptSummaryDto(
    Guid CollectionId,
    string ReceiptNo,
    Guid LoanId,
    string LoanCode,
    string MemberName,
    decimal AmountCollected,
    decimal PrincipalAllocated,
    decimal InterestAllocated,
    decimal PenaltyAllocated
);

public record GroupCollectionOperationResult(
    bool Succeeded,
    string? ErrorMessage = null,
    int StatusCode = 200,
    decimal TotalCollected = 0m,
    List<GroupCollectionReceiptSummaryDto>? Receipts = null
);

public record GroupPerformanceRowDto(
    Guid SamityId,
    string SamityCode,
    string SamityName,
    string BranchName,
    string Status,
    string VerificationStatus,
    int ActiveMembers,
    int ActiveLoans,
    decimal TotalDisbursed,
    decimal OutstandingPrincipal,
    decimal TotalOverdue,
    decimal Par30Amount,
    decimal CollectionEfficiencyPercent
);

public record GroupAtRiskMemberDto(
    Guid SamityId,
    string SamityName,
    Guid MemberId,
    string MemberCode,
    string MemberName,
    string Phone,
    string LoanCode,
    decimal OverdueAmount,
    int MaxDaysPastDue
);

public record GroupGlReconciliationDto(
    bool IsAvailable,
    string Status,
    decimal BusinessTotalCollected,
    decimal BusinessPrincipalCollected,
    decimal BusinessInterestCollected,
    decimal BusinessOutstandingPrincipal,
    decimal GlLoanPortfolioBalance,
    decimal GlInterestIncomePeriod,
    decimal PortfolioDiscrepancy,
    decimal InterestDiscrepancy,
    string Notes
);

public record GroupPerformanceSummaryDto(
    int TotalGroups,
    int ActiveGroups,
    int InactiveGroups,
    int TotalMembers,
    decimal TotalDisbursed,
    decimal TotalCollected,
    decimal TotalOutstandingPrincipal,
    decimal TotalOverdue,
    decimal Par30Amount,
    decimal Par30Percent,
    decimal CollectionEfficiencyPercent,
    List<GroupPerformanceRowDto> Groups,
    List<GroupAtRiskMemberDto> AtRiskMembers,
    GroupGlReconciliationDto? GlReconciliation = null
);
