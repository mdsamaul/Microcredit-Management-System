using GctlMms.Domain.Common;

namespace GctlMms.Domain.Entities;

public class RolePermission : TenantBaseEntity
{
    public string RoleName { get; set; } = string.Empty;
    public string ModuleKey { get; set; } = string.Empty;
    public string ModuleTitle { get; set; } = string.Empty;
    public bool CanView { get; set; }
    public bool CanAdd { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanPrint { get; set; }
}
