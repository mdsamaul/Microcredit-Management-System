using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs;

// ── Provisioning Persistence DTOs ───────────────────────────────

public record LoanProvisionConfigDto(
    Guid Id,
    string ClassificationKey,
    int MinDpd,
    int MaxDpd,
    decimal ProvisionRatePercent,
    int WriteOffEligibilityDpd,
    string? ProvisionExpenseGlAccountCode,
    string? ProvisionReserveGlAccountCode,
    int DisplayOrder,
    bool IsActive);

public record SaveProvisionConfigItemRequest(
    string ClassificationKey,
    int MinDpd,
    int MaxDpd,
    decimal ProvisionRatePercent,
    int WriteOffEligibilityDpd,
    string? ProvisionExpenseGlAccountCode,
    string? ProvisionReserveGlAccountCode,
    int DisplayOrder);

public record LoanProvisionDetailDto(
    Guid LoanId,
    string LoanCode,
    Guid MemberId,
    string MemberName,
    int DaysPastDue,
    string ClassificationKey,
    decimal ProvisionRatePercent,
    decimal OutstandingPrincipal,
    decimal RequiredProvisionAmount);

public record LoanProvisionRunDto(
    Guid Id,
    Guid BranchId,
    string BranchName,
    string RunCode,
    DateOnly RunDate,
    int TotalLoansEvaluated,
    decimal TotalOutstandingPrincipal,
    decimal TotalRequiredProvision,
    decimal TotalExistingReserve,
    decimal NetAdjustmentAmount,
    ProvisionRunStatus Status,
    Guid? VoucherId,
    string? VoucherNo,
    string? PostedBy,
    DateTime? PostedAtUtc,
    string? Remarks,
    List<LoanProvisionDetailDto> Details);

public record CreateProvisionRunRequest(
    Guid BranchId,
    DateOnly RunDate,
    string? Remarks);

public record ProvisionOperationResult(
    bool Success,
    string Message,
    int StatusCode = 200,
    LoanProvisionRunDto? Data = null);

// ── Officer Performance Persistence DTOs ────────────────────────

public record OfficerTargetHistoryDto(
    Guid Id,
    decimal PreviousCollectionTarget,
    decimal NewCollectionTarget,
    decimal PreviousDisbursementTarget,
    decimal NewDisbursementTarget,
    string Reason,
    string ChangedBy,
    DateTime ChangedAtUtc);

public record OfficerPerformanceTargetDto(
    Guid Id,
    Guid BranchId,
    string BranchName,
    string OfficerUserName,
    string PeriodMonth,
    decimal CollectionTargetAmount,
    decimal DisbursementTargetAmount,
    int NewMemberTarget,
    List<OfficerTargetHistoryDto> History);

public record UpsertOfficerTargetRequest(
    Guid BranchId,
    string OfficerUserName,
    string PeriodMonth,
    decimal CollectionTargetAmount,
    decimal DisbursementTargetAmount,
    int NewMemberTarget,
    string Reason);

public record OfficerScorecardRowDto(
    Guid BranchId,
    string BranchName,
    string OfficerUserName,
    string OfficerDisplayName,
    int ReceiptCount,
    int UniqueMemberCount,
    decimal TotalCollected,
    decimal PrincipalCollected,
    decimal InterestCollected,
    decimal PenaltyCollected,
    decimal TargetAmount,
    decimal? AchievementPercent,
    decimal CashVerifiedPercent,
    int ApplicationsSubmitted,
    decimal ApplicationsAmount);

public record OfficerPerformanceOperationResult(
    bool Success,
    string Message,
    int StatusCode = 200,
    OfficerPerformanceTargetDto? Data = null);

// ── Backup, Restore & Integrity Check Persistence DTOs ──────────

public record SystemBackupLogDto(
    Guid Id,
    string BackupCode,
    string DatabaseName,
    string BackupType,
    string FileName,
    string StoragePath,
    long FileSizeBytes,
    string Sha256Checksum,
    BackupOperationStatus Status,
    bool IsVerified,
    DateTime? VerifiedAtUtc,
    string? VerifiedBy,
    string ExecutedBy,
    DateTime ExecutedAtUtc,
    string? Remarks);

public record RecordBackupMetadataRequest(
    string DatabaseName,
    string BackupType,
    string FileName,
    string StoragePath,
    long FileSizeBytes,
    string Sha256Checksum,
    string? Remarks);

public record SystemRestoreLogDto(
    Guid Id,
    string RestoreCode,
    Guid? SystemBackupLogId,
    string SourceBackupPath,
    string TargetDatabaseName,
    string ExpectedChecksum,
    RestoreOperationStatus Status,
    bool PreRestoreIntegrityPassed,
    bool PostRestoreIntegrityPassed,
    string ExecutedBy,
    DateTime ExecutedAtUtc,
    string? Remarks);

public record DataIntegrityCheckLogDto(
    Guid Id,
    Guid? BranchId,
    string CheckCode,
    int TotalChecks,
    int PassedChecks,
    int IssueCount,
    bool TrialBalanceBalanced,
    bool BalanceSheetBalanced,
    List<string> Issues,
    string ExecutedBy,
    DateTime ExecutedAtUtc);
