using System.Data;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

internal static class BusinessDateLockHelper
{
    public static async Task<(bool IsOpen, int StatusCode, string? ErrorMessage)> AcquireAndEnsureOpenAsync(
        AppDbContext db,
        Guid tenantId,
        Guid branchId,
        IEnumerable<DateOnly> businessDates,
        CancellationToken ct = default)
    {
        var distinctDates = businessDates.Distinct().OrderBy(d => d).ToList();
        if (distinctDates.Count == 0)
            return (true, 200, null);

        if (db.Database.IsSqlServer() && db.Database.CurrentTransaction is not null)
        {
            foreach (var date in distinctDates)
            {
                var resource = $"MMS_BDATE_{tenantId:N}_{branchId:N}_{date:yyyyMMdd}";
                var rcParam = new SqlParameter("@rc", SqlDbType.Int) { Direction = ParameterDirection.Output };
                var resParam = new SqlParameter("@res", SqlDbType.NVarChar, 255) { Value = resource };

                await db.Database.ExecuteSqlRawAsync(
                    "EXEC @rc = sp_getapplock @Resource = @res, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 30000;",
                    new object[] { rcParam, resParam },
                    ct);

                var rc = rcParam.Value is int v ? v : -999;
                if (rc < 0)
                {
                    return (false, 409, $"Could not acquire business-date lock for {date:yyyy-MM-dd}. Please retry.");
                }
            }
        }

        var closedDates = await db.BranchDayEndCloses.AsNoTracking()
            .Where(d => d.TenantId == tenantId &&
                        d.BranchId == branchId &&
                        distinctDates.Contains(d.BusinessDate) &&
                        d.Status == DayEndCloseStatus.Closed)
            .Select(d => d.BusinessDate)
            .ToListAsync(ct);

        if (closedDates.Count > 0)
        {
            var firstClosed = closedDates.OrderBy(d => d).First();
            return (false, 400,
                $"Business date {firstClosed:yyyy-MM-dd} is closed for this branch. Reopen the Day-End Close with an authorized reason before posting or reversing transactions.");
        }

        return (true, 200, null);
    }

    public static Task<(bool IsOpen, int StatusCode, string? ErrorMessage)> AcquireAndEnsureOpenAsync(
        AppDbContext db,
        Guid tenantId,
        Guid branchId,
        DateOnly businessDate,
        CancellationToken ct = default)
        => AcquireAndEnsureOpenAsync(db, tenantId, branchId, new[] { businessDate }, ct);

    public static async Task<bool> AcquireLockOnlyAsync(
        AppDbContext db,
        Guid tenantId,
        Guid branchId,
        DateOnly businessDate,
        CancellationToken ct = default)
    {
        if (!db.Database.IsSqlServer() || db.Database.CurrentTransaction is null)
            return true;

        var resource = $"MMS_BDATE_{tenantId:N}_{branchId:N}_{businessDate:yyyyMMdd}";
        var rcParam = new SqlParameter("@rc", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var resParam = new SqlParameter("@res", SqlDbType.NVarChar, 255) { Value = resource };

        await db.Database.ExecuteSqlRawAsync(
            "EXEC @rc = sp_getapplock @Resource = @res, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 30000;",
            new object[] { rcParam, resParam },
            ct);

        var rc = rcParam.Value is int v ? v : -999;
        return rc >= 0;
    }
}
