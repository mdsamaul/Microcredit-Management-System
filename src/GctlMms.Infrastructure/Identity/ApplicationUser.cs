using Microsoft.AspNetCore.Identity;

namespace GctlMms.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? MemberId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? FullNameBn { get; set; }
    public string? SignatureBase64 { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class ApplicationRole : IdentityRole<Guid>
{
    public string? Description { get; set; }
}
