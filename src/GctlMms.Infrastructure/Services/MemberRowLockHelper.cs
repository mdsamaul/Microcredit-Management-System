using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

internal static class MemberRowLockHelper
{
    public static async Task AcquireMemberLockAsync(
        AppDbContext db,
        Guid tenantId,
        Guid memberId,
        CancellationToken ct)
    {
        if (!db.Database.IsSqlServer() || tenantId == Guid.Empty || memberId == Guid.Empty)
            return;

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT TOP 1 Id FROM Members WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE Id = {memberId} AND TenantId = {tenantId}",
            ct);
    }

    public static async Task AcquireMemberLocksOrderedAsync(
        AppDbContext db,
        Guid tenantId,
        IEnumerable<Guid> memberIds,
        CancellationToken ct)
    {
        if (!db.Database.IsSqlServer() || tenantId == Guid.Empty)
            return;

        foreach (var memberId in memberIds.Where(id => id != Guid.Empty).Distinct().OrderBy(id => id))
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT TOP 1 Id FROM Members WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE Id = {memberId} AND TenantId = {tenantId}",
                ct);
        }
    }
}
