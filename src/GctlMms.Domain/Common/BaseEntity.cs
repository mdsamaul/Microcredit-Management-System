namespace GctlMms.Domain.Common;

public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public string? UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public interface ITenantEntity
{
    Guid TenantId { get; set; }
}

public abstract class TenantBaseEntity : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; }
}
