using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services.AccountsFinance;

public class PermissionService : IPermissionService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public PermissionService(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<bool> HasPermissionAsync(string moduleKey, PermissionOperation operation, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(moduleKey)
            || _tenant.TenantId == Guid.Empty
            || string.IsNullOrWhiteSpace(_tenant.UserName)
            || string.IsNullOrWhiteSpace(_tenant.UserRole))
        {
            return false;
        }

        var userOverrideKey = $"User:{_tenant.UserName.Trim()}";
        var userOverrideRows = await _db.RolePermissions.AsNoTracking()
            .Where(r => r.TenantId == _tenant.TenantId && r.RoleName == userOverrideKey)
            .ToListAsync(ct);

        if (userOverrideRows.Count > 0)
        {
            var overrideMatch = userOverrideRows.FirstOrDefault(r => r.ModuleKey == moduleKey);
            return overrideMatch is not null && EvaluateFlag(overrideMatch, operation);
        }

        var roleRow = await _db.RolePermissions.AsNoTracking()
            .FirstOrDefaultAsync(
                r => r.TenantId == _tenant.TenantId
                     && r.RoleName == _tenant.UserRole
                     && r.ModuleKey == moduleKey,
                ct);

        if (roleRow is not null)
            return EvaluateFlag(roleRow, operation);

        if (string.Equals(_tenant.UserRole, AppRoles.Admin, StringComparison.OrdinalIgnoreCase))
        {
            var anyAdminRows = await _db.RolePermissions.AsNoTracking()
                .AnyAsync(r => r.TenantId == _tenant.TenantId && r.RoleName == AppRoles.Admin, ct);
            return !anyAdminRows;
        }

        return false;
    }

    private static bool EvaluateFlag(RolePermission row, PermissionOperation operation) => operation switch
    {
        PermissionOperation.View => row.CanView,
        PermissionOperation.Add => row.CanAdd,
        PermissionOperation.Edit => row.CanEdit,
        PermissionOperation.Delete => row.CanDelete,
        PermissionOperation.Print => row.CanPrint,
        _ => false
    };
}
