using GctlMms.Domain.Common;
using GctlMms.Domain.Enums;

namespace GctlMms.Domain.Entities;

public class LoanProduct : TenantBaseEntity
{
    public string Code { get; set; } = string.Empty; // e.g., LP-GEN
    public string NameEn { get; set; } = string.Empty;
    public string NameBn { get; set; } = string.Empty;
    public decimal MinAmount { get; set; }
    public decimal MaxAmount { get; set; }
    public decimal DefaultInterestRate { get; set; } // % p.a.
    public InterestMethod DefaultInterestMethod { get; set; } = InterestMethod.Declining;
    public RepaymentMethod DefaultRepaymentMethod { get; set; } = RepaymentMethod.Emi;
    public InstallmentFrequency DefaultFrequency { get; set; } = InstallmentFrequency.Monthly;
    public int DefaultInstallments { get; set; } = 12;
    public decimal ProcessingFeePercent { get; set; } = 1.0m;
    public decimal InsurancePercent { get; set; } = 0.5m;
    public bool IsActive { get; set; } = true;

    // Group Lending configuration
    public bool IsGroupLoanEligible { get; set; } = true;
    public int MinGroupSize { get; set; } = 2;
    public decimal? GroupMaxAmount { get; set; }
    public bool RequireGroupGuarantee { get; set; } = true;
    public decimal MinSavingsPercent { get; set; } = 0m;
}

public class Loan : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public Guid MemberId { get; set; }
    public Guid LoanProductId { get; set; }
    public string LoanCode { get; set; } = string.Empty; // e.g., LN-2026-0001
    public string Purpose { get; set; } = string.Empty;

    public decimal RequestedAmount { get; set; }
    public decimal? RecommendedAmount { get; set; }
    public decimal ApprovedAmount { get; set; }
    public decimal ProcessingFee { get; set; }
    public decimal OtherDeductions { get; set; }
    public decimal NetDisbursedAmount { get; set; }

    public decimal AnnualInterestRate { get; set; }
    public InterestMethod InterestMethod { get; set; } = InterestMethod.Declining;
    public RepaymentMethod RepaymentMethod { get; set; } = RepaymentMethod.Emi;
    public InstallmentFrequency Frequency { get; set; } = InstallmentFrequency.Monthly;
    public int InstallmentCount { get; set; }
    public int GracePeriodDays { get; set; }
    public HolidayAdjustmentRule HolidayRule { get; set; } = HolidayAdjustmentRule.NextBusinessDay;
    public string MonthEndRule { get; set; } = "clamp"; // clamp / actual
    public DateOnly FirstInstallmentDate { get; set; }

    public string? GuarantorContact { get; set; }
    public string? FieldRemarks { get; set; }
    public string? ApprovalRemarks { get; set; }
    public string? DisbursementMethod { get; set; } // Cash / Bank

    public LoanStatus Status { get; set; } = LoanStatus.Pending;
    public DateOnly ApplicationDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly? VerifiedDate { get; set; }
    public DateOnly? ApprovedDate { get; set; }
    public DateOnly? DisbursedDate { get; set; }
    public DateOnly? ClosedDate { get; set; }
    public decimal EarlyClosureRebate { get; set; }
    public string? CreatedByUserId { get; set; }
    public Guid? SamityId { get; set; }
    public Guid? GroupLoanApplicationId { get; set; }

    public Branch? Branch { get; set; }
    public Member? Member { get; set; }
    public LoanProduct? LoanProduct { get; set; }
    public Samity? Samity { get; set; }
    public GroupLoanApplication? GroupLoanApplication { get; set; }
    public ICollection<LoanScheduleItem> ScheduleItems { get; set; } = new List<LoanScheduleItem>();
    public ICollection<LoanApprovalHistory> ApprovalHistory { get; set; } = new List<LoanApprovalHistory>();
}

public class LoanScheduleItem : TenantBaseEntity
{
    public Guid LoanId { get; set; }
    public int InstallmentNo { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal PrincipalDue { get; set; }
    public decimal InterestDue { get; set; }
    public decimal TotalDue { get; set; }
    public decimal ClosingBalance { get; set; }

    public decimal PrincipalPaid { get; set; }
    public decimal InterestPaid { get; set; }
    public decimal PenaltyPaid { get; set; }
    public decimal TotalPaid { get; set; }
    public DateOnly? PaidDate { get; set; }
    public ScheduleItemStatus Status { get; set; } = ScheduleItemStatus.Due;

    public Loan? Loan { get; set; }
}

public class LoanApprovalHistory : TenantBaseEntity
{
    public Guid LoanId { get; set; }
    public string Stage { get; set; } = string.Empty; // Applied, Verified, Approved, Returned, Rejected, Disbursed, Closed
    public string ActorName { get; set; } = string.Empty;
    public string ActorRole { get; set; } = string.Empty;
    public decimal? Amount { get; set; }
    public string? Remarks { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;

    public Loan? Loan { get; set; }
}
