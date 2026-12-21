using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs;

public record LoanProductDto(
    Guid Id,
    string Code,
    string NameEn,
    string NameBn,
    decimal MinAmount,
    decimal MaxAmount,
    decimal DefaultInterestRate,
    string DefaultInterestMethod,
    string DefaultRepaymentMethod,
    string DefaultFrequency,
    int DefaultInstallments,
    decimal ProcessingFeePercent,
    bool IsActive
);

public record SimulateScheduleRequest(
    decimal Principal,
    decimal AnnualInterestRate,
    int Installments,
    InterestMethod InterestMethod,
    RepaymentMethod RepaymentMethod,
    InstallmentFrequency Frequency,
    DateOnly FirstInstallmentDate,
    HolidayAdjustmentRule HolidayRule = HolidayAdjustmentRule.NextBusinessDay,
    string MonthEndRule = "clamp"
);

public record ApplyLoanRequest(
    Guid MemberId,
    Guid LoanProductId,
    string Purpose,
    decimal RequestedAmount,
    decimal AnnualInterestRate,
    InterestMethod InterestMethod,
    RepaymentMethod RepaymentMethod,
    InstallmentFrequency Frequency,
    int InstallmentCount,
    DateOnly FirstInstallmentDate,
    int GracePeriodDays = 0,
    HolidayAdjustmentRule HolidayRule = HolidayAdjustmentRule.NextBusinessDay,
    string? GuarantorContact = null
);

public record VerifyLoanRequest(
    decimal RecommendedAmount,
    string Remarks
);

public record ApproveLoanRequest(
    string Decision, // Approved, Returned, Rejected
    decimal ApprovedAmount,
    string Remarks
);

public record DisburseLoanRequest(
    string DisbursementMethod, // Cash / Bank / Cheque
    decimal ProcessingFee,
    decimal OtherDeductions,
    DateOnly? DisbursedDate,
    string? ReferenceNo = null,
    string? Remarks = null
);

public record CloseLoanRequest(
    bool IsEarlyClosure,
    decimal EarlyClosureRebatePercent,
    decimal OtherCharges,
    string? Remarks
);

public record LoanListItemDto(
    Guid Id,
    string LoanCode,
    Guid BranchId,
    string BranchName,
    Guid MemberId,
    string MemberCode,
    string MemberName,
    string ProductName,
    decimal RequestedAmount,
    decimal? RecommendedAmount,
    decimal ApprovedAmount,
    decimal AnnualInterestRate,
    string InterestMethod,
    string RepaymentMethod,
    string Frequency,
    int InstallmentCount,
    string Status,
    DateOnly ApplicationDate,
    DateOnly? DisbursedDate
);

public record LoanScheduleRowDto(
    int InstallmentNo,
    DateOnly DueDate,
    decimal OpeningBalance,
    decimal PrincipalDue,
    decimal InterestDue,
    decimal TotalDue,
    decimal PrincipalPaid,
    decimal InterestPaid,
    decimal TotalPaid,
    decimal ClosingBalance,
    string Status,
    DateOnly? PaidDate
);

// ---- Loan Product Management DTOs ----

public record LoanProductFilterRequest(
    string? Search = null,
    bool? IsActive = null,
    int Page = 1,
    int PageSize = 10
);

public record LoanProductDetailDto(
    Guid Id,
    string Code,
    string NameEn,
    string NameBn,
    decimal MinAmount,
    decimal MaxAmount,
    decimal DefaultInterestRate,
    InterestMethod DefaultInterestMethod,
    RepaymentMethod DefaultRepaymentMethod,
    InstallmentFrequency DefaultFrequency,
    int DefaultInstallments,
    decimal ProcessingFeePercent,
    decimal InsurancePercent,
    bool IsActive,
    int ReferencedLoanCount,
    decimal SampleFirstInstallment,
    bool IsGroupLoanEligible = true,
    int MinGroupSize = 2,
    decimal? GroupMaxAmount = null,
    bool RequireGroupGuarantee = true,
    decimal MinSavingsPercent = 0m
);

public record LoanProductListResultDto(
    List<LoanProductDetailDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    int TotalProducts,
    int ActiveProducts,
    int WeeklyProducts,
    int MonthlyProducts
);

public record SaveLoanProductRequest(
    Guid? Id,
    string? Code,
    string NameEn,
    string? NameBn,
    decimal MinAmount,
    decimal MaxAmount,
    decimal DefaultInterestRate,
    InterestMethod DefaultInterestMethod,
    RepaymentMethod DefaultRepaymentMethod,
    InstallmentFrequency DefaultFrequency,
    int DefaultInstallments,
    decimal ProcessingFeePercent,
    decimal InsurancePercent,
    bool IsActive = true,
    bool IsGroupLoanEligible = true,
    int MinGroupSize = 2,
    decimal? GroupMaxAmount = null,
    bool RequireGroupGuarantee = true,
    decimal MinSavingsPercent = 0m
);

public record LoanProductOperationResult(
    bool Succeeded,
    string? ErrorMessage = null,
    int StatusCode = 200,
    LoanProductDetailDto? Product = null
);

// ---- Loan Application Management DTOs ----

public record LoanOptionDto(Guid Id, string Label);

public record LoanApplicationFilterRequest(
    string? Search = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? BranchId = null,
    Guid? LoanProductId = null,
    LoanStatus? Status = null,
    int Page = 1,
    int PageSize = 15
);

public record LoanApplicationListItemDto(
    Guid Id,
    string LoanCode,
    Guid BranchId,
    string BranchName,
    Guid MemberId,
    string MemberCode,
    string MemberName,
    Guid LoanProductId,
    string ProductName,
    decimal RequestedAmount,
    decimal? RecommendedAmount,
    decimal ApprovedAmount,
    decimal AnnualInterestRate,
    string InterestMethod,
    string RepaymentMethod,
    string Frequency,
    int InstallmentCount,
    string Status,
    DateOnly ApplicationDate,
    DateOnly? VerifiedDate,
    DateOnly? ApprovedDate,
    string? CreatedBy
);

public record LoanApplicationListResultDto(
    List<LoanApplicationListItemDto> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    bool IsBranchLocked,
    Guid? EffectiveBranchId,
    List<LoanOptionDto> Branches,
    List<LoanOptionDto> Products
);

public record LoanApprovalHistoryDto(
    string Stage,
    string ActorName,
    string ActorRole,
    decimal? Amount,
    string? Remarks,
    DateTime TimestampUtc
);

public record LoanApplicationDetailDto(
    Guid Id,
    string LoanCode,
    Guid BranchId,
    string BranchName,
    Guid MemberId,
    string MemberCode,
    string MemberName,
    string MemberPhone,
    Guid LoanProductId,
    string ProductCode,
    string ProductName,
    string Purpose,
    decimal RequestedAmount,
    decimal? RecommendedAmount,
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
    DateOnly ApplicationDate,
    DateOnly? VerifiedDate,
    DateOnly? ApprovedDate,
    string? GuarantorContact,
    string? FieldRemarks,
    string? ApprovalRemarks,
    string Status,
    string? CreatedBy,
    decimal PreviewTotalInterest,
    decimal PreviewTotalPayable,
    decimal PreviewFirstInstallment,
    decimal PreviewFinalInstallment,
    List<LoanApprovalHistoryDto> History
);

public record LoanApplicationFormContextDto(
    string NextLoanCode,
    bool IsBranchLocked,
    List<LoanMemberOptionDto> Members,
    List<LoanProductDetailDto> Products
);

public record LoanMemberOptionDto(
    Guid Id,
    string MemberCode,
    string FullName,
    string BranchCode
);

public record LoanOperationResult(
    bool Succeeded,
    string? ErrorMessage = null,
    int StatusCode = 200,
    Guid? LoanId = null,
    string? LoanCode = null,
    string? Status = null
);

// ---- Loan Disbursement & Schedule Management DTOs ----

public record LoanDisbursementFilterRequest(
    string? Search = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? BranchId = null,
    string? Method = null,
    int Page = 1,
    int PageSize = 15
);

public record LoanDisbursementReadyItemDto(
    Guid Id,
    string LoanCode,
    Guid BranchId,
    string BranchName,
    string MemberCode,
    string MemberName,
    string ProductName,
    decimal ApprovedAmount,
    decimal EstimatedProcessingFee,
    DateOnly? ApprovedDate
);

public record LoanDisbursementHistoryItemDto(
    Guid Id,
    string LoanCode,
    Guid BranchId,
    string BranchName,
    string MemberCode,
    string MemberName,
    string ProductName,
    string DisbursementMethod,
    decimal ApprovedAmount,
    decimal TotalDeductions,
    decimal NetDisbursedAmount,
    DateOnly? DisbursedDate,
    string Status
);

public record LoanDisbursementPageResultDto(
    List<LoanDisbursementReadyItemDto> ReadyLoans,
    List<LoanDisbursementHistoryItemDto> HistoryLoans,
    int BlockedUnapprovedCount,
    int TotalHistoryCount,
    int Page,
    int PageSize,
    int TotalPages,
    bool IsBranchLocked,
    Guid? EffectiveBranchId,
    List<LoanOptionDto> Branches
);

public record LoanDisbursementResult(
    bool Succeeded,
    string? ErrorMessage = null,
    int StatusCode = 200,
    Guid? LoanId = null,
    string? LoanCode = null,
    string? Status = null,
    decimal ApprovedAmount = 0m,
    decimal NetDisbursedAmount = 0m,
    decimal TotalInterest = 0m,
    decimal TotalPayable = 0m,
    int InstallmentsGenerated = 0,
    string? VoucherNo = null
);

public record LoanScheduleOptionDto(
    Guid Id,
    string LoanCode,
    string MemberName,
    decimal ApprovedAmount,
    string Status
);

public record LoanSchedulePageResultDto(
    bool Found,
    bool AccessDenied,
    Guid? LoanId,
    string LoanCode,
    Guid BranchId,
    string MemberCode,
    string MemberName,
    string? NomineeName,
    string ProductName,
    decimal ApprovedAmount,
    decimal AnnualInterestRate,
    string InterestMethod,
    string RepaymentMethod,
    string Frequency,
    string Status,
    decimal TotalPrincipal,
    decimal TotalInterest,
    decimal TotalPayable,
    decimal FirstInstallment,
    decimal TotalPaid,
    decimal TotalOutstanding,
    List<LoanScheduleRowDto> Rows,
    List<LoanScheduleOptionDto> AllLoans
);
