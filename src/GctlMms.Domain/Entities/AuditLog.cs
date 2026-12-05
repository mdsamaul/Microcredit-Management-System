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
