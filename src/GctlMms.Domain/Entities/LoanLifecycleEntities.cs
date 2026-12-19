using GctlMms.Domain.Common;
using GctlMms.Domain.Enums;

namespace GctlMms.Domain.Entities;

public class LoanRescheduleRequest : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public Guid LoanId { get; set; }
    public Guid MemberId { get; set; }
    public string RequestCode { get; set; } = string.Empty; // e.g., RS-2026-0001
    public string Reason { get; set; } = string.Empty;

    public InstallmentFrequency PreviousFrequency { get; set; }
    public int PreviousInstallmentCount { get; set; }
    public decimal PreviousOutstandingPrincipal { get; set; }
    public decimal PreviousOutstandingInterest { get; set; }

    public InstallmentFrequency ProposedFrequency { get; set; }
    public int ProposedInstallmentCount { get; set; }
    public DateOnly ProposedFirstInstallmentDate { get; set; }
    public decimal ProposedPrincipalTotal { get; set; }
    public decimal ProposedInterestTotal { get; set; }
    public string? ProposedScheduleJson { get; set; }

    public LoanLifecycleRequestStatus Status { get; set; } = LoanLifecycleRequestStatus.Pending;
    public string? RequestedByUserId { get; set; }
    public string RequestedByName { get; set; } = string.Empty;
    public DateTime RequestedAtUtc { get; set; } = DateTime.UtcNow;

    public string? ReviewedByUserId { get; set; }
    public string? ReviewedByName { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? ReviewRemarks { get; set; }

    public Branch? Branch { get; set; }
    public Loan? Loan { get; set; }
    public Member? Member { get; set; }
}

public class LoanWriteOffRequest : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public Guid LoanId { get; set; }
    public Guid MemberId { get; set; }
    public string RequestCode { get; set; } = string.Empty; // e.g., WO-2026-0001

    public decimal OutstandingPrincipal { get; set; }
    public decimal OutstandingInterest { get; set; }
    public decimal OverduePenalty { get; set; }
    public decimal TotalOutstanding { get; set; }

    public string Reason { get; set; } = string.Empty;
    public string? Remarks { get; set; }
    public DateOnly WriteOffDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public LoanLifecycleRequestStatus Status { get; set; } = LoanLifecycleRequestStatus.Pending;
    public string? RequestedByUserId { get; set; }
    public string RequestedByName { get; set; } = string.Empty;
    public DateTime RequestedAtUtc { get; set; } = DateTime.UtcNow;

    public string? ApprovedByUserId { get; set; }
    public string? ApprovedByName { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? ApprovalRemarks { get; set; }
    public string? VoucherNo { get; set; }

    public Branch? Branch { get; set; }
    public Loan? Loan { get; set; }
    public Member? Member { get; set; }
}

public class LoanSettlement : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public Guid LoanId { get; set; }
    public Guid MemberId { get; set; }
    public string SettlementCode { get; set; } = string.Empty; // e.g., ST-2026-0001
    public string SettlementType { get; set; } = "Full"; // Full / Partial
    public DateOnly SettlementDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public decimal OutstandingPrincipal { get; set; }
    public decimal OutstandingInterest { get; set; }
    public decimal OverduePenalty { get; set; }
    public decimal Charges { get; set; }
    public decimal RebateAmount { get; set; }

    public decimal PrincipalPaid { get; set; }
    public decimal InterestPaid { get; set; }
    public decimal PenaltyPaid { get; set; }
    public decimal ChargesPaid { get; set; }
    public decimal TotalPaid { get; set; }

    public string PaymentMethod { get; set; } = "Cash"; // Cash / Bank / Cheque
    public string? ReferenceNo { get; set; }
    public string? Reason { get; set; }
    public string? VoucherNo { get; set; }
    public string? ReceiptNo { get; set; }
    public string CreatedByName { get; set; } = string.Empty;

    public Branch? Branch { get; set; }
    public Loan? Loan { get; set; }
    public Member? Member { get; set; }
}
