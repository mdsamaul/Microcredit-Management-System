using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs;

public record RecordCollectionRequest(
    Guid LoanId,
    decimal Amount,
    decimal Penalty = 0m,
    string PaymentMethod = "Cash",
    DateOnly? CollectionDate = null,
    bool IsAdvance = false,
    string? Remarks = null,
    string? ReferenceNo = null,
    bool OnlyFuture = false,
    List<int>? SelectedInstallmentNos = null
);

public record ReverseCollectionRequest(string Reason);

public record LogRecoveryCaseRequest(
    Guid LoanId,
    RecoveryStage Stage,
    DateOnly? PromiseToPayDate,
    decimal PromisedAmount,
    string Notes
);

public record CollectionReceiptDto(
    Guid Id,
    string ReceiptNo,
    DateOnly CollectionDate,
    string LoanCode,
    string MemberCode,
    string MemberName,
    decimal PrincipalPaid,
    decimal InterestPaid,
    decimal PenaltyPaid,
    decimal TotalPaid,
    string PaymentMethod,
    string PaymentType,
    string Status,
    string CollectorName,
    bool CashierVerified,
    string? VerifiedBy,
    string? Remarks,
    string? ReferenceNo = null,
    string BranchName = "",
    decimal RemainingLoanBalance = 0m,
    string? ReversalReason = null
);

public record CollectionFilterRequest(
    string? Search = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? BranchId = null,
    string? Officer = null,
    string? PaymentMethod = null,
    CollectionStatus? Status = null,
    Guid? LoanId = null,
    int Page = 1,
    int PageSize = 15
);

public record CollectionHistoryResultDto(
    List<CollectionReceiptDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    decimal TotalPrincipalCollected,
    decimal TotalInterestCollected,
    decimal TotalPenaltyCollected,
    decimal TotalAmountCollected,
    bool IsBranchLocked,
    Guid? EffectiveBranchId,
    List<LoanOptionDto> Branches,
    List<string> Officers
);

public record CollectionScheduleItemDto(
    int InstallmentNo,
    DateOnly DueDate,
    decimal PrincipalDue,
    decimal InterestDue,
    decimal TotalDue,
    decimal PrincipalPaid,
    decimal InterestPaid,
    decimal TotalPaid,
    decimal RemainingPrincipal,
    decimal RemainingInterest,
    decimal RemainingTotal,
    string Status,
    bool IsOverdue
);

public record CollectionLoanOptionDto(
    Guid LoanId,
    string LoanCode,
    Guid BranchId,
    string BranchName,
    string MemberCode,
    string MemberName,
    string MemberNid,
    string Frequency,
    decimal OutstandingTotal,
    decimal OverdueTotal,
    int? NextInstallmentNo,
    DateOnly? NextDueDate,
    decimal NextInstallmentAmount,
    List<CollectionScheduleItemDto> UnpaidInstallments
);

public record CollectionOperationResult(
    bool Succeeded,
    string? ErrorMessage = null,
    int StatusCode = 200,
    Guid? CollectionId = null,
    string? ReceiptNo = null,
    string? LoanCode = null,
    string? LoanStatus = null,
    decimal PrincipalPaid = 0m,
    decimal InterestPaid = 0m,
    decimal PenaltyPaid = 0m,
    decimal TotalPaid = 0m,
    decimal RemainingLoanBalance = 0m,
    string? PaymentType = null,
    bool CashierVerified = false,
    string? VoucherNo = null
);

public record CollectionReversalResult(
    bool Succeeded,
    string? ErrorMessage = null,
    int StatusCode = 200,
    Guid? CollectionId = null,
    string? ReceiptNo = null,
    string? Status = null,
    string? ReversalReason = null,
    string? ReversingVoucherNo = null
);

public record CollectionVerifyResult(
    bool Succeeded,
    string? ErrorMessage = null,
    int StatusCode = 200,
    Guid? CollectionId = null,
    string? ReceiptNo = null,
    bool CashierVerified = false,
    string? VerifiedBy = null
);

public record ParLoanItemDto(
    Guid LoanId,
    string LoanCode,
    string MemberName,
    int DaysPastDue,
    decimal OutstandingPrincipal,
    DateOnly OldestOverdueDate
);

public record ParReportResultDto(
    DateOnly AsOfDate,
    decimal GrossPortfolio,
    decimal Par1,
    decimal Par30,
    decimal Par60,
    decimal Par90,
    decimal Par30Percent,
    List<ParLoanItemDto> OverdueLoans
);

public record CollectorSummaryItemDto(
    string CollectorName,
    int ReceiptCount,
    decimal PrincipalCollected,
    decimal InterestCollected,
    decimal TotalCollected
);
