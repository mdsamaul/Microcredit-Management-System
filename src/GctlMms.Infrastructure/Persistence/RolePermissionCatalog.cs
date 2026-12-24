using System.Data;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Persistence;

/// <summary>
/// Authoritative catalog of permissionable modules, managed roles, default role permissions,
/// and idempotent concurrency-safe permission initialization.
/// </summary>
public static class RolePermissionCatalog
{
    public static readonly (string Key, string Title, string Kind)[] ModuleCatalog =
    {
        ("dashboard", "Dashboard", "Page"),
        ("branches", "Branch Management", "Page"),

        ("members", "Member Management", "Page"),
        ("members.register", "Member Registration", "Tab"),
        ("members.list", "Member List", "Tab"),
        ("members.profile", "Member Profile", "Tab"),
        ("members.nid", "NID Information", "Tab"),
        ("members.nominee", "Nominee Information", "Tab"),
        ("members.verification", "Member Verification", "Tab"),
        ("members.status", "Member Status", "Tab"),

        ("loans", "Loan Management", "Page"),
        ("loans.application", "Loan Application", "Tab"),
        ("loans.verification", "Loan Verification", "Tab"),
        ("loans.approval", "Loan Approval", "Tab"),
        ("loans.disbursement", "Loan Disbursement", "Tab"),
        ("loans.schedule", "Loan Schedule", "Tab"),
        ("loans.renewal", "Loan Renewal", "Tab"),
        ("loans.closing", "Loan Settlement & Closure", "Tab"),

        ("collections", "Collection Management", "Page"),
        ("collections.daily", "Daily Installment Collection", "Tab"),
        ("collections.weekly", "Weekly Collection", "Tab"),
        ("collections.monthly", "Monthly Collection", "Tab"),
        ("collections.due", "Due Collection", "Tab"),
        ("collections.advance", "Advance Collection", "Tab"),
        ("collections.overdue", "Overdue, DPD & PAR", "Tab"),
        ("collections.recovery", "Recovery Management", "Tab"),
        ("collections.receipts", "Collection Receipt", "Tab"),

        ("savings", "Savings Management", "Page"),
        ("savings.accounts", "Savings Account", "Tab"),
        ("savings.periodic", "Daily/Weekly Savings", "Tab"),
        ("savings.deposit", "Savings Deposit", "Tab"),
        ("savings.withdraw", "Savings Withdrawal", "Tab"),
        ("savings.interest", "Savings Interest Calculation", "Tab"),
        ("savings.balance", "Savings Balance", "Tab"),
        ("savings.statement", "Savings Statement", "Tab"),

        ("accounting", "Accounts & Finance", "Page"),
        ("accounting.cashbook", "Cash Book", "Tab"),
        ("accounting.ledger", "General Ledger", "Tab"),
        ("accounting.vouchers", "Voucher Management", "Tab"),
        ("accounting.income-expense", "Income & Expense", "Tab"),
        ("accounting.bank", "Bank Transactions", "Tab"),
        ("accounting.trial-balance", "Trial Balance", "Tab"),
        ("accounting.balance-sheet", "Balance Sheet", "Tab"),

        ("groups", "Group Lending", "Page"),
        ("groups.samity", "Samity / Group", "Tab"),
        ("groups.loans", "Group Loans", "Tab"),
        ("groups.collection", "Group Collection", "Tab"),
        ("groups.performance", "Group Performance", "Tab"),
        ("groups.products", "Loan Products", "Tab"),
        ("groups.sms", "SMS Reminders", "Tab"),

        ("ops", "Operations & Control", "Page"),
        ("ops.handover", "Cash Handover", "Tab"),
        ("ops.dayend", "Day-End Close", "Tab"),
        ("ops.rescheduling", "Loan Rescheduling", "Tab"),
        ("ops.audit", "Audit Trail", "Tab"),

        ("reports", "Reports", "Page"),
        ("users", "User Management", "Page"),
        ("access-control", "Access Control", "Page"),
        ("settings", "System Settings", "Page")
    };

    public static readonly string[] ManagedRoles =
    {
        AppRoles.Admin,
        AppRoles.Manager,
        AppRoles.Accountant,
        AppRoles.LoanOfficer,
        AppRoles.Cashier,
        AppRoles.Member
    };

    public static (bool View, bool Add, bool Edit, bool Delete, bool Print) GetDefaultPermission(string role, string mod)
    {
        var baseMod = mod.Split('.')[0];
        return role switch
        {
            AppRoles.Admin => (true, true, true, true, true),

            AppRoles.Manager => baseMod switch
            {
                "users" or "access-control" or "settings" => (false, false, false, false, false),
                "accounting" or "reports" => (true, false, false, false, true),
                _ => (true, true, true, false, true)
            },

            AppRoles.Accountant => mod switch
            {
                "collections.receipts" => (true, true, true, false, true),
                "groups" => (true, false, false, false, true),
                "groups.collection" => (true, true, true, false, true),
                "groups.performance" => (true, false, false, false, true),
                _ => baseMod switch
                {
                    "accounting" => (true, true, true, true, true),
                    "savings" or "collections" or "reports" or "ops" => (true, true, false, false, true),
                    "dashboard" or "branches" or "members" or "loans" => (true, false, false, false, true),
                    _ => (false, false, false, false, false)
                }
            },

            AppRoles.LoanOfficer => mod switch
            {
                "groups" or "groups.samity" or "groups.loans" or "groups.collection" or "groups.sms"
                    => (true, true, false, false, true),
                "groups.performance" or "groups.products"
                    => (true, false, false, false, true),
                _ => baseMod switch
                {
                    "dashboard" or "members" or "loans" or "collections" or "savings" or "ops"
                        => (true, true, true, false, true),
                    "reports" => (true, false, false, false, true),
                    _ => (false, false, false, false, false)
                }
            },

            AppRoles.Cashier => mod switch
            {
                "groups" => (true, false, false, false, true),
                "groups.samity" => (true, false, false, false, false),
                "groups.loans" or "groups.collection" => (true, true, false, false, true),
                _ => baseMod switch
                {
                    "dashboard" or "members" => (true, false, false, false, false),
                    "loans" or "collections" or "savings" or "accounting" or "ops"
                        => (true, true, false, false, true),
                    _ => (false, false, false, false, false)
                }
            },

            _ => baseMod == "dashboard"
                ? (true, false, false, false, false)
                : (false, false, false, false, false)
        };
    }

    /// <summary>
    /// Idempotently seeds missing default <see cref="RolePermission"/> rows for <see cref="ManagedRoles"/>
    /// in the given tenant without overwriting existing role rows or touching <c>User:*</c> overrides.
    /// Safe under concurrent startup on SQL Server via <c>sp_getapplock</c>.
    /// </summary>
    public static async Task EnsureDefaultRolePermissionsAsync(
        AppDbContext db,
        Guid tenantId,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
            return;

        if (db.Database.IsSqlServer() && db.Database.CurrentTransaction is null)
        {
            var strategy = db.Database.CreateExecutionStrategy();
            var addedInAttempt = new List<RolePermission>();
            await strategy.ExecuteAsync(async () =>
            {
                foreach (var stale in addedInAttempt)
                {
                    db.Entry(stale).State = EntityState.Detached;
                }
                addedInAttempt.Clear();

                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                await AcquireTenantSeedAppLockAsync(db, tenantId, ct);
                await InsertMissingDefaultsAsync(db, tenantId, addedInAttempt, ct);
                await tx.CommitAsync(ct);
            });
            return;
        }

        if (db.Database.IsSqlServer() && db.Database.CurrentTransaction is not null)
        {
            await AcquireTenantSeedAppLockAsync(db, tenantId, ct);
        }

        await InsertMissingDefaultsAsync(db, tenantId, new List<RolePermission>(), ct);
    }

    private static async Task AcquireTenantSeedAppLockAsync(
        AppDbContext db,
        Guid tenantId,
        CancellationToken ct)
    {
        var resource = $"GctlMms_RolePermSeed_{tenantId:N}";
        var resultParam = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var resourceParam = new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = resource };
        await db.Database.ExecuteSqlRawAsync(
            "EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 30000;",
            new object[] { resultParam, resourceParam },
            ct);

        var lockResult = resultParam.Value is int code ? code : -999;
        if (lockResult < 0)
        {
            throw new InvalidOperationException(
                $"Failed to acquire role permission seed application lock for tenant '{tenantId}' (sp_getapplock result: {lockResult}).");
        }
    }

    private static async Task InsertMissingDefaultsAsync(
        AppDbContext db,
        Guid tenantId,
        List<RolePermission> toAdd,
        CancellationToken ct)
    {
        var existingPairs = await db.RolePermissions
            .IgnoreQueryFilters()
            .Where(x => x.TenantId == tenantId && ManagedRoles.Contains(x.RoleName))
            .Select(x => new { x.RoleName, x.ModuleKey })
            .ToListAsync(ct);

        var existingSet = new HashSet<(string RoleName, string ModuleKey)>(
            existingPairs.Select(x => (x.RoleName, x.ModuleKey)));

        foreach (var role in ManagedRoles)
        {
            foreach (var mod in ModuleCatalog)
            {
                if (existingSet.Contains((role, mod.Key)))
                    continue;

                var d = GetDefaultPermission(role, mod.Key);
                toAdd.Add(new RolePermission
                {
                    TenantId = tenantId,
                    RoleName = role,
                    ModuleKey = mod.Key,
                    ModuleTitle = mod.Title,
                    CanView = d.View,
                    CanAdd = d.Add,
                    CanEdit = d.Edit,
                    CanDelete = d.Delete,
                    CanPrint = d.Print
                });
            }
        }

        if (toAdd.Count == 0)
            return;

        db.RolePermissions.AddRange(toAdd);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            foreach (var entry in toAdd)
            {
                db.Entry(entry).State = EntityState.Detached;
            }
            toAdd.Clear();
        }
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        if (ex.InnerException is SqlException sqlEx)
            return sqlEx.Number is 2601 or 2627;
        return false;
    }
}
