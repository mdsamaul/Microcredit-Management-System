using GctlMms.Domain.Common;
using GctlMms.Domain.Enums;

namespace GctlMms.Domain.Entities;

// ═══════════════════════════════════════════════════════════════
// PROVISIONING (Write-off reuses LoanWriteOffRequests)
// ═══════════════════════════════════════════════════════════════

public class LoanProvisionConfig : TenantBaseEntity
{
    public string ClassificationKey { get; set; } = string.Empty; // Regular, Watchlist, Substandard, Doubtful, BadLoss
    public int MinDpd { get; set; }
    public int MaxDpd { get; set; }
    public decimal ProvisionRatePercent { get; set; }
    public int WriteOffEligibilityDpd { get; set; } = 180;

    // Optional Admin-configured COA codes (Strict Fail-Closed; never hardcoded)
    public string? ProvisionExpenseGlAccountCode { get; set; }
    public string? ProvisionReserveGlAccountCode { get; set; }

    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public class LoanProvisionRun : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public string RunCode { get; set; } = string.Empty; // e.g., PRV-2026-0001
    public DateOnly RunDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public int TotalLoansEvaluated { get; set; }
    public decimal TotalOutstandingPrincipal { get; set; }
    public decimal TotalRequiredProvision { get; set; }
    public decimal TotalExistingReserve { get; set; }
    public decimal NetAdjustmentAmount { get; set; }

    public ProvisionRunStatus Status { get; set; } = ProvisionRunStatus.Draft;
    public Guid? VoucherId { get; set; }
    public string? VoucherNo { get; set; }
    public string? PostedBy { get; set; }
    public DateTime? PostedAtUtc { get; set; }
    public string? Remarks { get; set; }

    public Branch? Branch { get; set; }
    public ICollection<LoanProvisionDetail> Details { get; set; } = new List<LoanProvisionDetail>();
}

public class LoanProvisionDetail : TenantBaseEntity
{
    public Guid LoanProvisionRunId { get; set; }
    public Guid BranchId { get; set; }
    public Guid LoanId { get; set; }
    public Guid MemberId { get; set; }

    public int DaysPastDue { get; set; }
    public string ClassificationKey { get; set; } = string.Empty;
    public decimal ProvisionRatePercent { get; set; }
    public decimal OutstandingPrincipal { get; set; }
    public decimal RequiredProvisionAmount { get; set; }

    public LoanProvisionRun? LoanProvisionRun { get; set; }
    public Loan? Loan { get; set; }
    public Member? Member { get; set; }
}

// ═══════════════════════════════════════════════════════════════
// OFFICER PERFORMANCE TARGETS & SNAPSHOTS
// ═══════════════════════════════════════════════════════════════

public class OfficerPerformanceTarget : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public Guid? OfficerUserId { get; set; }
    public string OfficerUserName { get; set; } = string.Empty;
    public string PeriodMonth { get; set; } = string.Empty; // YYYY-MM

    public decimal CollectionTargetAmount { get; set; }
    public decimal DisbursementTargetAmount { get; set; }
    public int NewMemberTarget { get; set; }
    public bool IsActive { get; set; } = true;

    public Branch? Branch { get; set; }
    public ICollection<OfficerTargetHistory> History { get; set; } = new List<OfficerTargetHistory>();
}

public class OfficerTargetHistory : TenantBaseEntity
{
    public Guid OfficerPerformanceTargetId { get; set; }
    public Guid BranchId { get; set; }
    public string OfficerUserName { get; set; } = string.Empty;
    public string PeriodMonth { get; set; } = string.Empty;

    public decimal PreviousCollectionTarget { get; set; }
    public decimal NewCollectionTarget { get; set; }
    public decimal PreviousDisbursementTarget { get; set; }
    public decimal NewDisbursementTarget { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string ChangedBy { get; set; } = string.Empty;
    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;

    public OfficerPerformanceTarget? Target { get; set; }
}

public class OfficerPerformanceSnapshot : TenantBaseEntity
{
    public Guid BranchId { get; set; }
    public string OfficerUserName { get; set; } = string.Empty;
    public string PeriodKey { get; set; } = string.Empty; // e.g., 2026-12 or 2026-12-21_30D
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }

    public int ReceiptCount { get; set; }
    public int UniqueMemberCount { get; set; }
    public decimal TotalCollected { get; set; }
    public decimal PrincipalCollected { get; set; }
    public decimal InterestCollected { get; set; }
    public decimal PenaltyCollected { get; set; }
    public decimal TargetAmount { get; set; }
    public decimal? AchievementPercent { get; set; }
    public decimal CashVerifiedPercent { get; set; }
    public int ApplicationsSubmitted { get; set; }
    public decimal ApplicationsAmount { get; set; }
    public DateTime SnapshotAtUtc { get; set; } = DateTime.UtcNow;

    public Branch? Branch { get; set; }
}

// ═══════════════════════════════════════════════════════════════
// BACKUP, RESTORE & DATA INTEGRITY LOGS
// ═══════════════════════════════════════════════════════════════

public class SystemBackupLog : TenantBaseEntity
{
    public string BackupCode { get; set; } = string.Empty; // e.g., BKP-2026-0001
    public string DatabaseName { get; set; } = string.Empty;
    public string BackupType { get; set; } = "Full"; // Full / Snapshot
    public string FileName { get; set; } = string.Empty;
    public string StoragePath { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string Sha256Checksum { get; set; } = string.Empty;

    public BackupOperationStatus Status { get; set; } = BackupOperationStatus.Created;
    public bool IsVerified { get; set; }
    public DateTime? VerifiedAtUtc { get; set; }
    public string? VerifiedBy { get; set; }
    public string ExecutedBy { get; set; } = string.Empty;
    public DateTime ExecutedAtUtc { get; set; } = DateTime.UtcNow;
    public string? Remarks { get; set; }
}

public class SystemRestoreLog : TenantBaseEntity
{
    public string RestoreCode { get; set; } = string.Empty; // e.g., RST-2026-0001
    public Guid? SystemBackupLogId { get; set; }
    public string SourceBackupPath { get; set; } = string.Empty;
    public string TargetDatabaseName { get; set; } = string.Empty;
    public string ExpectedChecksum { get; set; } = string.Empty;

    public RestoreOperationStatus Status { get; set; } = RestoreOperationStatus.PendingConfirmation;
    public bool PreRestoreIntegrityPassed { get; set; }
    public bool PostRestoreIntegrityPassed { get; set; }
    public string ExecutedBy { get; set; } = string.Empty;
    public DateTime ExecutedAtUtc { get; set; } = DateTime.UtcNow;
    public string? Remarks { get; set; }

    public SystemBackupLog? SystemBackupLog { get; set; }
}

public class DataIntegrityCheckLog : TenantBaseEntity
{
    public Guid? BranchId { get; set; }
    public string CheckCode { get; set; } = string.Empty; // e.g., INT-2026-0001
    public int TotalChecks { get; set; }
    public int PassedChecks { get; set; }
    public int IssueCount { get; set; }
    public bool TrialBalanceBalanced { get; set; }
    public bool BalanceSheetBalanced { get; set; }
    public string? IssuesJson { get; set; }
    public string ExecutedBy { get; set; } = string.Empty;
    public DateTime ExecutedAtUtc { get; set; } = DateTime.UtcNow;
}
