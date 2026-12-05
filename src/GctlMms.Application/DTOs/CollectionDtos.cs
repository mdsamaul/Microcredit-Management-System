using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs;

public record RecordCollectionRequest(
    Guid LoanId,
    decimal Amount,
    decimal Penalty = 0m,
    string PaymentMethod = "Cash",
    DateOnly? CollectionDate = null,
    bool IsAdvance = false,
    string? Remarks = null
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
    string? Remarks
);
