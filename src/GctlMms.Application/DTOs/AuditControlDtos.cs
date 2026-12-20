namespace GctlMms.Application.DTOs;

public record AuditTrailFilterRequest(
    Guid? BranchId = null,
    string? Module = null,
    string? ActorName = null,
    string? Search = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    bool SensitiveOnly = false,
    string? ExceptionStatus = null,
    int Page = 1,
    int PageSize = 25
);

public record AuditTrailRowDto(
    Guid Id,
    DateTime TimestampUtc,
    string Module,
    string Action,
    string? RefId,
    string Details,
    Guid? BranchId,
    string BranchCode,
    string ActorName,
    string ActorRole,
    bool IsSensitive
);

public record AuditExceptionRowDto(
    string ExceptionKey,
    string ExceptionType,
    string Severity,
    Guid? BranchId,
    string BranchCode,
    string? RefId,
    string? FlaggedActor,
    string Summary,
    string Status,
    string? ReviewedBy,
    DateTime? ReviewedAtUtc,
    string? ReviewNotes,
    string? ResolutionHistory
);

public record UserActivityReportRowDto(
    string ActorName,
    string ActorRole,
    int TotalEvents,
    int SensitiveEvents,
    DateTime LastActivityUtc
);

public record ReversalAuditRowDto(
    Guid VoucherId,
    string VoucherNo,
    DateOnly PostingDate,
    string BranchCode,
    decimal Amount,
    string Status,
    string PostedBy,
    string? Reason,
    string Narration
);

public record IncompatiblePermissionRowDto(
    string RoleName,
    string RuleCode,
    string Description
);

public record AuditControlDashboardResultDto(
    bool Success,
    string? Error,
    int StatusCode,
    string OrgName,
    Guid? SelectedBranchId,
    string? SelectedModule,
    string? SelectedActor,
    string? Search,
    DateOnly? FromDate,
    DateOnly? ToDate,
    bool SensitiveOnly,
    string? SelectedExceptionStatus,
    bool IsBranchLocked,
    int TotalEvents,
    int TodayEvents,
    int DistinctActors,
    int SensitiveEvents,
    int OpenExceptionsCount,
    int Page,
    int PageSize,
    int TotalPages,
    List<AuditTrailRowDto> TrailRows,
    List<AuditExceptionRowDto> Exceptions,
    List<UserActivityReportRowDto> UserActivityReport,
    List<ReversalAuditRowDto> ReversalReport,
    List<IncompatiblePermissionRowDto> IncompatiblePermissions,
    List<string> ModuleOptions,
    List<string> ActorOptions,
    List<CashBookBranchOptionDto> Branches
);

public record ReviewAuditExceptionRequest(
    string ExceptionKey,
    string ExceptionType,
    string Severity,
    Guid? BranchId,
    string? RefId,
    string? FlaggedActor,
    string Summary,
    string NewStatus,
    string ReviewNotes
);

public record AuditReviewOperationResultDto(
    bool Success,
    string? Error,
    int StatusCode,
    string? Status = null
);
