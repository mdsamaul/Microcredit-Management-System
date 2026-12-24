using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs;

public sealed record LoanLifecycleScheduleRowDto(
    int InstallmentNo,
    DateOnly DueDate,
    decimal OpeningBalance,
    decimal PrincipalDue,
    decimal InterestDue,
    decimal TotalDue,
    decimal ClosingBalance,
    decimal PrincipalPaid,
    decimal InterestPaid,
    decimal TotalPaid,
    string Status);

public sealed record LoanLifecycleLoanSummaryDto(
    Guid LoanId,
    string LoanCode,
    Guid BranchId,
    string BranchName,
    Guid MemberId,
    string MemberCode,
    string MemberName,
    string? MemberNameBn,
    string ProductName,
    string Status,
    string Frequency,
    decimal AnnualInterestRate,
    string InterestMethod,
    string RepaymentMethod,
    int InstallmentCount,
    int RemainingInstallments,
    decimal ApprovedAmount,
    decimal OutstandingPrincipal,
    decimal OutstandingInterest,
    decimal OverdueAmount,
    decimal OverduePenalty,
    decimal TotalOutstanding,
    List<LoanLifecycleScheduleRowDto> ExistingSchedule);

public sealed record ReschedulePreviewRequest(
    Guid LoanId,
    InstallmentFrequency ProposedFrequency,
    int ProposedInstallmentCount,
    DateOnly ProposedFirstInstallmentDate);

public sealed record ReschedulePreviewResult(
    bool Succeeded,
    string? ErrorMessage,
    int StatusCode,
    LoanLifecycleLoanSummaryDto? LoanSummary = null,
    List<LoanLifecycleScheduleRowDto>? ProposedSchedule = null,
    decimal ProposedPrincipalTotal = 0m,
    decimal ProposedInterestTotal = 0m,
    decimal ProposedTotalPayable = 0m);

public sealed record SubmitRescheduleRequest(
    Guid LoanId,
    InstallmentFrequency ProposedFrequency,
    int ProposedInstallmentCount,
    DateOnly ProposedFirstInstallmentDate,
    string Reason);

public sealed record ReviewLifecycleRequest(
    bool Approve,
    string? Remarks = null);

public sealed record RescheduleRequestDto(
    Guid Id,
    string RequestCode,
    Guid LoanId,
    string LoanCode,
    string MemberCode,
    string MemberName,
    string BranchName,
    string PreviousFrequency,
    int PreviousInstallmentCount,
    decimal PreviousOutstandingPrincipal,
    decimal PreviousOutstandingInterest,
    string ProposedFrequency,
    int ProposedInstallmentCount,
    DateOnly ProposedFirstInstallmentDate,
    decimal ProposedPrincipalTotal,
    decimal ProposedInterestTotal,
    string Reason,
    string Status,
    string RequestedByName,
    DateTime RequestedAtUtc,
    string? ReviewedByName,
    DateTime? ReviewedAtUtc,
    string? ReviewRemarks,
    List<LoanLifecycleScheduleRowDto> ProposedSchedule);

public sealed record RescheduleOperationResult(
    bool Succeeded,
    string? ErrorMessage,
    int StatusCode,
    Guid? RequestId = null,
    string? RequestCode = null,
    string? Status = null);

public sealed record SubmitWriteOffRequest(
    Guid LoanId,
    string Reason,
    string? Remarks = null,
    DateOnly? WriteOffDate = null,
    decimal OverduePenalty = 0m);

public sealed record WriteOffRequestDto(
    Guid Id,
    string RequestCode,
    Guid LoanId,
    string LoanCode,
    string MemberCode,
    string MemberName,
    string BranchName,
    decimal OutstandingPrincipal,
    decimal OutstandingInterest,
    decimal OverduePenalty,
    decimal TotalOutstanding,
    string Reason,
    string? Remarks,
    DateOnly WriteOffDate,
    string Status,
    string RequestedByName,
    DateTime RequestedAtUtc,
    string? ApprovedByName,
    DateTime? ApprovedAtUtc,
    string? ApprovalRemarks,
    string? VoucherNo);

public sealed record WriteOffOperationResult(
    bool Succeeded,
    string? ErrorMessage,
    int StatusCode,
    Guid? RequestId = null,
    string? RequestCode = null,
    string? Status = null,
    string? VoucherNo = null);

public sealed record SettlementQuoteRequest(
    Guid LoanId,
    bool IsEarlyClosure = false,
    decimal RebatePercent = 0m,
    decimal Charges = 0m,
    decimal OverduePenalty = 0m);

public sealed record SettlementQuoteResult(
    bool Succeeded,
    string? ErrorMessage,
    int StatusCode,
    Guid LoanId = default,
    string LoanCode = "",
    string MemberName = "",
    string MemberCode = "",
    string BranchName = "",
    decimal OutstandingPrincipal = 0m,
    decimal OutstandingInterest = 0m,
    decimal OverduePenalty = 0m,
    decimal Charges = 0m,
    decimal RebateAmount = 0m,
    decimal NetPayable = 0m);

public sealed record PostSettlementRequest(
    Guid LoanId,
    bool IsPartial = false,
    decimal? PartialAmount = null,
    bool IsEarlyClosure = false,
    decimal RebatePercent = 0m,
    decimal Charges = 0m,
    decimal OverduePenalty = 0m,
    string PaymentMethod = "Cash",
    DateOnly? SettlementDate = null,
    string? ReferenceNo = null,
    string? Reason = null);

public sealed record LoanSettlementDto(
    Guid Id,
    string SettlementCode,
    Guid LoanId,
    string LoanCode,
    string MemberCode,
    string MemberName,
    string BranchName,
    string SettlementType,
    DateOnly SettlementDate,
    decimal OutstandingPrincipal,
    decimal OutstandingInterest,
    decimal OverduePenalty,
    decimal Charges,
    decimal RebateAmount,
    decimal PrincipalPaid,
    decimal InterestPaid,
    decimal PenaltyPaid,
    decimal ChargesPaid,
    decimal TotalPaid,
    string PaymentMethod,
    string? ReferenceNo,
    string? Reason,
    string? VoucherNo,
    string? ReceiptNo,
    string CreatedByName);

public sealed record SettlementOperationResult(
    bool Succeeded,
    string? ErrorMessage,
    int StatusCode,
    Guid? SettlementId = null,
    string? SettlementCode = null,
    string? LoanCode = null,
    string? LoanStatus = null,
    decimal PrincipalPaid = 0m,
    decimal InterestPaid = 0m,
    decimal PenaltyPaid = 0m,
    decimal ChargesPaid = 0m,
    decimal RebateAmount = 0m,
    decimal TotalPaid = 0m,
    string? VoucherNo = null,
    string? ReceiptNo = null);

public sealed record ClosedLoanItemDto(
    Guid Id,
    string LoanCode,
    string MemberName,
    decimal ApprovedAmount,
    DateOnly? ClosedDate);

public sealed record LoanSettlementReceiptDetailDto(
    LoanSettlementDto Settlement,
    string TenantName,
    string? MraLicense);

public sealed record SubmitRenewalRequest(
    Guid PreviousLoanId,
    decimal NewAmount,
    decimal AnnualInterestRate,
    InterestMethod InterestMethod,
    RepaymentMethod RepaymentMethod,
    int InstallmentCount,
    InstallmentFrequency Frequency,
    DateOnly? SettlementDate = null);

public sealed record RenewalOperationResult(
    bool Succeeded,
    string? ErrorMessage,
    int StatusCode,
    Guid? NewLoanId = null,
    string? NewLoanCode = null,
    string? NewLoanStatus = null,
    Guid? PreviousLoanId = null,
    string? PreviousLoanCode = null,
    Guid? SettlementId = null,
    string? SettlementCode = null,
    string? VoucherNo = null,
    decimal PayoffAmount = 0m);
