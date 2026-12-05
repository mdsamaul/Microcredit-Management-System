using GctlMms.Domain.Common;

namespace GctlMms.Domain.Entities;

public class Branch : TenantBaseEntity
{
    public string BranchCode { get; set; } = string.Empty; // e.g., BR-01
    public string ShortCode { get; set; } = string.Empty;  // e.g., DH
    public string NameEn { get; set; } = string.Empty;
    public string NameBn { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string ManagerName { get; set; } = string.Empty;
    public DateOnly OpenedDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public bool IsActive { get; set; } = true;

    public Tenant? Tenant { get; set; }
}
