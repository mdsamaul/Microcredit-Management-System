using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs;

// ═══════════════════════════════════════════════════════════════
// CASH HANDOVER (Officer -> Cashier -> Manager)
// ═══════════════════════════════════════════════════════════════

public record CashHandoverExpectedBreakdownDto(
    Guid BranchId,
    string BranchName,
    DateOnly HandoverDate,
    string OfficerUserName,
    string OfficerDisplayName,
    decimal CashCollectionsTotal,
    decimal CashSavingsDepositsTotal,
    decimal CashSavingsWithdrawalsTotal,
    decimal ExpectedCashAmount,
    int CashCollectionCount,
    int CashSavingsDepositCount,
    int CashSavingsWithdrawalCount,
    bool HasExistingActiveHandover,
    string? ExistingHandoverNo,
    string ScopeNote);

public record SubmitCashHandoverRequest(
    Guid BranchId,
    DateOnly HandoverDate,
    string? OfficerUserName,
    decimal PhysicalCashAmount,
    string? Remarks);

public record CashierReceiveHandoverRequest(
    decimal? VerifiedPhysicalAmount,
    string? Remarks);

public record ManagerApproveHandoverRequest(
    bool Approve,
    string? Remarks);

public record ResolveHandoverDiscrepancyRequest(
    bool PostAdjustmentVoucher,
    string? OffsetAccountCode,
    string Notes);

public record CashHandoverHistoryDto(
    Guid Id,
    CashHandoverStage Stage,
    string Action,
    string ActorUserName,
    string ActorRole,
    string? Remarks,
    DateTime ActionAtUtc);

public record CashHandoverDto(
    Guid Id,
    Guid BranchId,
    string BranchName,
    string HandoverNo,
    DateOnly HandoverDate,
    string OfficerUserName,
    string OfficerDisplayName,
    decimal CashCollectionsTotal,
    decimal CashSavingsDepositsTotal,
    decimal ExpectedCashAmount,
    decimal PhysicalCashAmount,
    decimal VarianceAmount,
    CashHandoverStage Stage,
    DiscrepancyResolutionStatus DiscrepancyStatus,
    string SubmittedBy,
    DateTime SubmittedAtUtc,
    string? SubmissionRemarks,
    string? CashierUserName,
    DateTime? CashierReceivedAtUtc,
    string? CashierRemarks,
    string? ManagerUserName,
    DateTime? ManagerApprovedAtUtc,
    string? ManagerRemarks,
    string? RejectedBy,
    DateTime? RejectedAtUtc,
    string? RejectionReason,
    string? DiscrepancyResolutionNotes,
    Guid? AdjustmentVoucherId,
    List<CashHandoverHistoryDto> History);

public record CashHandoverSummaryDto(
    int TotalCount,
    int SubmittedCount,
    int CashierReceivedCount,
    int ManagerApprovedCount,
    int RejectedCount,
    int VarianceCount,
    decimal TotalExpectedCash,
    decimal TotalPhysicalCash,
    decimal NetVariance);

public record CashHandoverListResultDto(
    List<CashHandoverDto> Items,
    CashHandoverSummaryDto Summary,
    int TotalCount,
    int Page,
    int PageSize);

public record CashHandoverOperationResult(
    bool Success,
    string Message,
    int StatusCode = 200,
    CashHandoverDto? Data = null);

// ═══════════════════════════════════════════════════════════════
// DAY-END CLOSE & CONTROLLED REOPENING
// ═══════════════════════════════════════════════════════════════

public record DayEndChecklistItemDto(
    int ItemNo,
    string Code,
    string Title,
    bool Passed,
    bool IsBlocking,
    string Details);

public record DayEndPreviewDto(
    Guid BranchId,
    string BranchName,
    DateOnly BusinessDate,
    DayEndCloseStatus Status,
    int CloseVersion,
    decimal CashOpeningBalance,
    decimal CashCollectionsTotal,
    decimal CashSavingsDepositsTotal,
    decimal CashDisbursementsTotal,
    decimal CashWithdrawalsTotal,
    decimal CashClosingBalance,
    int TotalPostedVouchers,
    int TotalDraftVouchers,
    int TotalPendingHandovers,
    int TotalUnverifiedCollections,
    bool AllBlockingPassed,
    List<DayEndChecklistItemDto> Checklist,
    BranchDayEndCloseDto? ExistingClose);

public record RequestDayEndCloseRequest(
    Guid BranchId,
    DateOnly BusinessDate,
    string? Remarks);

public record ApproveDayEndCloseRequest(
    bool Approve,
    string? Remarks);

public record ReopenDayEndCloseRequest(
    string Reason);

public record BranchDayEndHistoryDto(
    Guid Id,
    int CloseVersion,
    DayEndCloseStatus ResultingStatus,
    string Action,
    string ActorUserName,
    string ActorRole,
    string? ReasonOrRemarks,
    DateTime ActionAtUtc);

public record BranchDayEndCloseDto(
    Guid Id,
    Guid BranchId,
    string BranchName,
    DateOnly BusinessDate,
    DayEndCloseStatus Status,
    int CloseVersion,
    decimal CashOpeningBalance,
    decimal CashCollectionsTotal,
    decimal CashSavingsDepositsTotal,
    decimal CashDisbursementsTotal,
    decimal CashWithdrawalsTotal,
    decimal CashClosingBalance,
    int TotalPostedVouchers,
    int TotalDraftVouchers,
    int TotalPendingHandovers,
    int TotalUnverifiedCollections,
    string? RequestedBy,
    DateTime? RequestedAtUtc,
    string? RequestRemarks,
    string? ApprovedBy,
    DateTime? ApprovedAtUtc,
    string? ApprovalRemarks,
    string? ReopenedBy,
    DateTime? ReopenedAtUtc,
    string? ReopenReason,
    List<DayEndChecklistItemDto> Checklist,
    List<BranchDayEndHistoryDto> History);

public record DayEndOperationResult(
    bool Success,
    string Message,
    int StatusCode = 200,
    BranchDayEndCloseDto? Data = null);

public record ClosedDateGuardResult(
    bool IsOpen,
    string? Message);
