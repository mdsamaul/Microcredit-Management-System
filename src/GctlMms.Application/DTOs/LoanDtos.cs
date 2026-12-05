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
    HolidayAdjustmentRule HolidayRule = HolidayAdjustmentRule.NextBusinessDay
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
    string DisbursementMethod, // Cash / Bank
    decimal ProcessingFee,
    decimal OtherDeductions,
    DateOnly? DisbursedDate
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
