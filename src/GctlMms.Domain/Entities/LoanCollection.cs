using GctlMms.Domain.Common;
using GctlMms.Domain.Enums;

namespace GctlMms.Domain.Entities;

public class LoanCollection : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public Guid LoanId { get; set; }
    public Guid MemberId { get; set; }
    public string ReceiptNo { get; set; } = string.Empty; // e.g., RC-2026-0001
    public DateOnly CollectionDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public decimal PrincipalPaid { get; set; }
    public decimal InterestPaid { get; set; }
    public decimal PenaltyPaid { get; set; }
    public decimal TotalPaid { get; set; }

    public string PaymentMethod { get; set; } = "Cash"; // Cash / Bank
    public CollectionPaymentType PaymentType { get; set; } = CollectionPaymentType.Regular;
    public CollectionStatus Status { get; set; } = CollectionStatus.Posted;

    public string CollectorName { get; set; } = string.Empty;
    public bool CashierVerified { get; set; }
    public string? VerifiedBy { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }

    public string? Remarks { get; set; }
    public string? ReferenceNo { get; set; }
    public string? ReversalReason { get; set; }
    public DateTime? ReversedAtUtc { get; set; }

    public Branch? Branch { get; set; }
    public Loan? Loan { get; set; }
    public Member? Member { get; set; }
}

public class RecoveryCase : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public Guid LoanId { get; set; }
    public Guid MemberId { get; set; }
    public string CaseCode { get; set; } = string.Empty; // e.g., REC-2026-0001
    public RecoveryStage Stage { get; set; } = RecoveryStage.SoftReminder;
    public DateOnly FollowUpDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly? PromiseToPayDate { get; set; }
    public decimal PromisedAmount { get; set; }
    public string OfficerName { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public bool IsRecovered { get; set; }

    public Branch? Branch { get; set; }
    public Loan? Loan { get; set; }
    public Member? Member { get; set; }
}
