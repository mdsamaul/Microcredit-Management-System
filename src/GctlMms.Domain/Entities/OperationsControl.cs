using GctlMms.Domain.Common;
using GctlMms.Domain.Enums;

namespace GctlMms.Domain.Entities;

public class CashHandover : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public string HandoverNo { get; set; } = string.Empty; // e.g., HND-2026-0001
    public DateOnly HandoverDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    // Custodian (Field Officer / Collector)
    public Guid? OfficerUserId { get; set; }
    public string OfficerUserName { get; set; } = string.Empty;
    public string OfficerDisplayName { get; set; } = string.Empty;

    // Authoritative Expected Cash Breakdown (from LoanCollections & SavingsTransactions)
    public decimal CashCollectionsTotal { get; set; }
    public decimal CashSavingsDepositsTotal { get; set; }
    public decimal ExpectedCashAmount { get; set; }

    // Physical Cash Count & Variance
    public decimal PhysicalCashAmount { get; set; }
    public decimal VarianceAmount { get; set; } // Physical - Expected (negative = shortage, positive = excess)

    // Stage & Maker-Checker Actors
    public CashHandoverStage Stage { get; set; } = CashHandoverStage.Submitted;
    public DiscrepancyResolutionStatus DiscrepancyStatus { get; set; } = DiscrepancyResolutionStatus.None;

    public string SubmittedBy { get; set; } = string.Empty;
    public DateTime SubmittedAtUtc { get; set; } = DateTime.UtcNow;
    public string? SubmissionRemarks { get; set; }

    public string? CashierUserName { get; set; }
    public DateTime? CashierReceivedAtUtc { get; set; }
    public string? CashierRemarks { get; set; }

    public string? ManagerUserName { get; set; }
    public DateTime? ManagerApprovedAtUtc { get; set; }
    public string? ManagerRemarks { get; set; }

    public string? RejectedBy { get; set; }
    public DateTime? RejectedAtUtc { get; set; }
    public string? RejectionReason { get; set; }

    // Optional Discrepancy Resolution (only when explicitly resolved/adjusted via fail-closed GL)
    public string? DiscrepancyResolutionNotes { get; set; }
    public Guid? AdjustmentVoucherId { get; set; }

    public Branch? Branch { get; set; }
    public ICollection<CashHandoverHistory> History { get; set; } = new List<CashHandoverHistory>();
}

public class CashHandoverHistory : TenantBaseEntity
{
    public Guid CashHandoverId { get; set; }
    public Guid BranchId { get; set; }
    public CashHandoverStage Stage { get; set; }
    public string Action { get; set; } = string.Empty;
    public string ActorUserName { get; set; } = string.Empty;
    public string ActorRole { get; set; } = string.Empty;
    public string? Remarks { get; set; }
    public DateTime ActionAtUtc { get; set; } = DateTime.UtcNow;

    public CashHandover? CashHandover { get; set; }
}

public class BranchDayEndClose : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public DayEndCloseStatus Status { get; set; } = DayEndCloseStatus.Open;
    public int CloseVersion { get; set; } = 1;

    // Daily Snapshot Totals (computed server-side from authoritative records)
    public decimal CashOpeningBalance { get; set; }
    public decimal CashCollectionsTotal { get; set; }
    public decimal CashSavingsDepositsTotal { get; set; }
    public decimal CashDisbursementsTotal { get; set; }
    public decimal CashWithdrawalsTotal { get; set; }
    public decimal CashClosingBalance { get; set; }
    public int TotalPostedVouchers { get; set; }
    public int TotalDraftVouchers { get; set; }
    public int TotalPendingHandovers { get; set; }
    public int TotalUnverifiedCollections { get; set; }

    // Checklist summary JSON (14-point validation snapshot)
    public string? ChecklistJson { get; set; }

    // Maker-Checker Actors
    public string? RequestedBy { get; set; }
    public DateTime? RequestedAtUtc { get; set; }
    public string? RequestRemarks { get; set; }

    public string? ApprovedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? ApprovalRemarks { get; set; }

    public string? ReopenedBy { get; set; }
    public DateTime? ReopenedAtUtc { get; set; }
    public string? ReopenReason { get; set; }

    public Branch? Branch { get; set; }
    public ICollection<BranchDayEndHistory> History { get; set; } = new List<BranchDayEndHistory>();
}

public class BranchDayEndHistory : TenantBaseEntity
{
    public Guid BranchDayEndCloseId { get; set; }
    public Guid BranchId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public int CloseVersion { get; set; }
    public DayEndCloseStatus ResultingStatus { get; set; }
    public string Action { get; set; } = string.Empty;
    public string ActorUserName { get; set; } = string.Empty;
    public string ActorRole { get; set; } = string.Empty;
    public string? ReasonOrRemarks { get; set; }
    public DateTime ActionAtUtc { get; set; } = DateTime.UtcNow;

    public BranchDayEndClose? BranchDayEndClose { get; set; }
}
