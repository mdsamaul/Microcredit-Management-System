using GctlMms.Domain.Common;

namespace GctlMms.Domain.Entities;

public class AuditLog : TenantBaseEntity
{
    public Guid? BranchId { get; set; }
    public string Module { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? RefId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string ActorRole { get; set; } = string.Empty;
    public string? Details { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}

public enum AuditReviewStatus
{
    Open = 0,
    UnderReview = 1,
    Resolved = 2
}

public class AuditExceptionReview : TenantBaseEntity
{
    public string ExceptionKey { get; set; } = string.Empty;
    public string ExceptionType { get; set; } = string.Empty;
    public string Severity { get; set; } = "Medium"; // High, Medium, Low
    public Guid? BranchId { get; set; }
    public string? RefId { get; set; }
    public string? FlaggedActor { get; set; }
    public string Summary { get; set; } = string.Empty;
    public AuditReviewStatus Status { get; set; } = AuditReviewStatus.Open;
    public string? ReviewedBy { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? ReviewNotes { get; set; }
    public string? ResolutionHistory { get; set; }
}
