using GctlMms.Application.Common.Interfaces;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GctlMms.Tests;

public class CashBankAccountResolverTests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "user1";
        public string? UserName { get; set; } = "user1";
        public string? UserRole { get; set; } = AppRoles.Accountant;
        public bool HasTenant { get; set; } = true;
    }

    private sealed record Fixture(
        string ConnStr,
        Guid TenantA,
        Guid TenantB,
        Branch BranchA1,
        Branch BranchA2,
        Branch BranchB1,
        ChartOfAccount CashA1005,
        ChartOfAccount InactiveCashA1006,
        ChartOfAccount ExpenseA5010,
        ChartOfAccount CashB1010,
        ChartOfAccount BankA1025,
        ChartOfAccount InactiveBankA1026,
        ChartOfAccount IncomeBankA4010,
        ChartOfAccount BankB1020,
        BankAccount ValidBankA1,
        BankAccount InactiveBankA1,
        BankAccount UnverifiedBankA1,
        BankAccount BankA1MappedInactiveCoa,
        BankAccount BankA1MappedNonAssetCoa,
        BankAccount BankB1);

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var dbName = $"GctlMmsDb_Resolver_{Guid.NewGuid():N}";
        var conn = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;";
        var tenantA = DbSeeder.DefaultTenantId;
        var tenantB = Guid.NewGuid();
        var ctx = new StubTenantContext { TenantId = tenantA, UserRole = AppRoles.Admin, UserName = "admin" };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(conn).Options;

        await using var db = new AppDbContext(opts, ctx);
        await db.Database.EnsureCreatedAsync();

        db.Tenants.AddRange(
            new Tenant { Id = tenantA, Code = "TA", NameEn = "Tenant A", NameBn = "টেন্যান্ট এ", ShortName = "TA", CashGlAccountCode = "1005", IsActive = true },
            new Tenant { Id = tenantB, Code = "TB", NameEn = "Tenant B", NameBn = "টেন্যান্ট বি", ShortName = "TB", CashGlAccountCode = "1010", IsActive = true });

        var branchA1 = new Branch { TenantId = tenantA, BranchCode = "BR-A1", ShortCode = "A1", NameEn = "Branch A1", NameBn = "A1", IsActive = true };
        var branchA2 = new Branch { TenantId = tenantA, BranchCode = "BR-A2", ShortCode = "A2", NameEn = "Branch A2", NameBn = "A2", IsActive = true };
        var branchB1 = new Branch { TenantId = tenantB, BranchCode = "BR-B1", ShortCode = "B1", NameEn = "Branch B1", NameBn = "B1", IsActive = true };
        db.Branches.AddRange(branchA1, branchA2, branchB1);

        var cashA1005 = new ChartOfAccount { TenantId = tenantA, AccountCode = "1005", NameEn = "Branch Vault Cash", NameBn = "ভল্ট নগদ", Category = AccountCategory.Asset, IsActive = true };
        var inactiveCashA1006 = new ChartOfAccount { TenantId = tenantA, AccountCode = "1006", NameEn = "Old Cash", NameBn = "পুরাতন নগদ", Category = AccountCategory.Asset, IsActive = false };
        var expenseA5010 = new ChartOfAccount { TenantId = tenantA, AccountCode = "5010", NameEn = "Office Expense", NameBn = "অফিস খরচ", Category = AccountCategory.Expense, IsActive = true };
        var cashB1010 = new ChartOfAccount { TenantId = tenantB, AccountCode = "1010", NameEn = "Tenant B Cash", NameBn = "টেন্যান্ট বি নগদ", Category = AccountCategory.Asset, IsActive = true };

        var bankA1025 = new ChartOfAccount { TenantId = tenantA, AccountCode = "1025", NameEn = "Sonali Operational Bank", NameBn = "সোনালী ব্যাংক", Category = AccountCategory.Asset, IsActive = true };
        var inactiveBankA1026 = new ChartOfAccount { TenantId = tenantA, AccountCode = "1026", NameEn = "Closed Bank GL", NameBn = "বন্ধ ব্যাংক", Category = AccountCategory.Asset, IsActive = false };
        var incomeBankA4010 = new ChartOfAccount { TenantId = tenantA, AccountCode = "4010", NameEn = "Interest Income", NameBn = "সুদ আয়", Category = AccountCategory.Income, IsActive = true };
        var bankB1020 = new ChartOfAccount { TenantId = tenantB, AccountCode = "1020", NameEn = "Tenant B Bank", NameBn = "টেন্যান্ট বি ব্যাংক", Category = AccountCategory.Asset, IsActive = true };

        db.ChartOfAccounts.AddRange(cashA1005, inactiveCashA1006, expenseA5010, cashB1010, bankA1025, inactiveBankA1026, incomeBankA4010, bankB1020);
        await db.SaveChangesAsync();

        var validBankA1 = new BankAccount { TenantId = tenantA, BranchId = branchA1.Id, ChartOfAccountId = bankA1025.Id, Code = "BNK-01", BankName = "Sonali Bank", AccountNo = "001", BranchSub = "Main", IsVerified = true, IsActive = true };
        var inactiveBankA1 = new BankAccount { TenantId = tenantA, BranchId = branchA1.Id, ChartOfAccountId = bankA1025.Id, Code = "BNK-02", BankName = "Inactive Bank", AccountNo = "002", BranchSub = "Main", IsVerified = true, IsActive = false };
        var unverifiedBankA1 = new BankAccount { TenantId = tenantA, BranchId = branchA1.Id, ChartOfAccountId = bankA1025.Id, Code = "BNK-03", BankName = "Unverified Bank", AccountNo = "003", BranchSub = "Main", IsVerified = false, IsActive = true };
        var bankA1MappedInactiveCoa = new BankAccount { TenantId = tenantA, BranchId = branchA1.Id, ChartOfAccountId = inactiveBankA1026.Id, Code = "BNK-04", BankName = "Bank Inactive COA", AccountNo = "004", BranchSub = "Main", IsVerified = true, IsActive = true };
        var bankA1MappedNonAssetCoa = new BankAccount { TenantId = tenantA, BranchId = branchA1.Id, ChartOfAccountId = incomeBankA4010.Id, Code = "BNK-05", BankName = "Bank Income COA", AccountNo = "005", BranchSub = "Main", IsVerified = true, IsActive = true };
        var bankB1 = new BankAccount { TenantId = tenantB, BranchId = branchB1.Id, ChartOfAccountId = bankB1020.Id, Code = "BNK-B1", BankName = "Tenant B Bank", AccountNo = "B-001", BranchSub = "Main", IsVerified = true, IsActive = true };

        db.BankAccounts.AddRange(validBankA1, inactiveBankA1, unverifiedBankA1, bankA1MappedInactiveCoa, bankA1MappedNonAssetCoa, bankB1);
        await db.SaveChangesAsync();

        return new Fixture(
            conn, tenantA, tenantB, branchA1, branchA2, branchB1,
            cashA1005, inactiveCashA1006, expenseA5010, cashB1010,
            bankA1025, inactiveBankA1026, incomeBankA4010, bankB1020,
            validBankA1, inactiveBankA1, unverifiedBankA1, bankA1MappedInactiveCoa, bankA1MappedNonAssetCoa, bankB1);
    }

    private static async Task DropDbAsync(string connStr)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connStr).Options;
        await using var db = new AppDbContext(opts, new StubTenantContext { HasTenant = false, TenantId = Guid.Empty });
        await db.Database.EnsureDeletedAsync();
    }

    [Fact]
    public void DependencyInjection_Registers_ICashBankAccountResolver_As_Scoped()
    {
        var services = new ServiceCollection();
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=(localdb)\\MSSQLLocalDB;Database=Dummy;Trusted_Connection=True;"
            })
            .Build();

        services.AddSingleton<IConfiguration>(cfg);
        services.AddScoped<ITenantContext>(_ => new StubTenantContext());
        services.AddInfrastructure(cfg);

        var desc = services.SingleOrDefault(d => d.ServiceType == typeof(ICashBankAccountResolver));
        Assert.NotNull(desc);
        Assert.Equal(ServiceLifetime.Scoped, desc!.Lifetime);
        Assert.Equal(typeof(CashBankAccountResolver), desc.ImplementationType);

        using var sp = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using var scope = sp.CreateScope();
        var resolved = scope.ServiceProvider.GetRequiredService<ICashBankAccountResolver>();
        Assert.IsType<CashBankAccountResolver>(resolved);
    }

    [Fact]
    public async Task ResolveCashAccountAsync_Covers_All_Valid_Invalid_And_Isolation_Cases()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

            // 1 & 2. Valid custom Cash COA (1005, non-1010) works even for branch-locked user (tenant-level Cash COA)
            var branchCtx = new StubTenantContext { TenantId = fx.TenantA, BranchId = fx.BranchA1.Id, UserRole = AppRoles.Cashier };
            await using (var db = new AppDbContext(opts, branchCtx))
            {
                var resolver = new CashBankAccountResolver(db, branchCtx);
                var res = await resolver.ResolveCashAccountAsync();
                Assert.True(res.Success);
                Assert.Equal(200, res.StatusCode);
                Assert.NotNull(res.Account);
                Assert.Equal(fx.CashA1005.Id, res.Account!.ChartOfAccountId);
                Assert.Equal("1005", res.Account.AccountCode);
                Assert.Equal(AccountCategory.Asset, res.Account.AccountCategory);
                Assert.Equal(fx.TenantA, res.Account.TenantId);
            }

            // 9. Missing TenantId fails closed (403)
            var noTenantCtx = new StubTenantContext { TenantId = Guid.Empty, HasTenant = false };
            await using (var db = new AppDbContext(opts, noTenantCtx))
            {
                var resolver = new CashBankAccountResolver(db, noTenantCtx);
                var res = await resolver.ResolveCashAccountAsync();
                Assert.False(res.Success);
                Assert.Equal(403, res.StatusCode);
            }

            // 8. Cross-tenant COA: TenantA configured with "1010" which only exists on TenantB -> must fail closed (never resolve TenantB's 1010)
            var adminCtx = new StubTenantContext { TenantId = fx.TenantA, UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, adminCtx))
            {
                var tA = await db.Tenants.FirstAsync(t => t.Id == fx.TenantA);
                var resolver = new CashBankAccountResolver(db, adminCtx);

                tA.CashGlAccountCode = "1010"; // exists only in TenantB
                await db.SaveChangesAsync();
                var crossTenantRes = await resolver.ResolveCashAccountAsync();
                Assert.False(crossTenantRes.Success);
                Assert.Equal(400, crossTenantRes.StatusCode);

                // 3. Missing CashGlAccountCode (null) -> fail closed (no fallback to 1010)
                tA.CashGlAccountCode = null;
                await db.SaveChangesAsync();
                var nullRes = await resolver.ResolveCashAccountAsync();
                Assert.False(nullRes.Success);
                Assert.Equal(400, nullRes.StatusCode);

                // 4. Empty/whitespace CashGlAccountCode -> fail closed
                tA.CashGlAccountCode = "   ";
                await db.SaveChangesAsync();
                var emptyRes = await resolver.ResolveCashAccountAsync();
                Assert.False(emptyRes.Success);
                Assert.Equal(400, emptyRes.StatusCode);

                // 5. Nonexistent configured COA -> fail closed
                tA.CashGlAccountCode = "9999";
                await db.SaveChangesAsync();
                var missingRes = await resolver.ResolveCashAccountAsync();
                Assert.False(missingRes.Success);
                Assert.Equal(400, missingRes.StatusCode);

                // 6. Inactive COA -> fail closed
                tA.CashGlAccountCode = "1006";
                await db.SaveChangesAsync();
                var inactiveRes = await resolver.ResolveCashAccountAsync();
                Assert.False(inactiveRes.Success);
                Assert.Equal(400, inactiveRes.StatusCode);

                // 7. Non-Asset COA (Expense 5010) -> fail closed
                tA.CashGlAccountCode = "5010";
                await db.SaveChangesAsync();
                var nonAssetRes = await resolver.ResolveCashAccountAsync();
                Assert.False(nonAssetRes.Success);
                Assert.Equal(400, nonAssetRes.StatusCode);
            }
        }
        finally
        {
            await DropDbAsync(fx.ConnStr);
        }
    }

    [Fact]
    public async Task ResolveBankAccountAsync_Covers_All_Valid_Invalid_Branch_And_CrossTenant_Cases()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

            // 1 & 2. Valid verified BankAccount mapped to custom Bank COA (1025, non-1020)
            var branchA1Ctx = new StubTenantContext { TenantId = fx.TenantA, BranchId = fx.BranchA1.Id, UserRole = AppRoles.LoanOfficer };
            await using (var db = new AppDbContext(opts, branchA1Ctx))
            {
                var resolver = new CashBankAccountResolver(db, branchA1Ctx);
                var validRes = await resolver.ResolveBankAccountAsync(fx.ValidBankA1.Id);
                Assert.True(validRes.Success);
                Assert.Equal(200, validRes.StatusCode);
                Assert.NotNull(validRes.Account);
                Assert.Equal(fx.ValidBankA1.Id, validRes.Account!.BankAccountId);
                Assert.Equal(fx.BankA1025.Id, validRes.Account.ChartOfAccountId);
                Assert.Equal("1025", validRes.Account.AccountCode);
                Assert.Equal(fx.TenantA, validRes.Account.TenantId);

                // 3. Missing BankAccountId (null and Guid.Empty)
                Assert.False((await resolver.ResolveBankAccountAsync(null)).Success);
                Assert.False((await resolver.ResolveBankAccountAsync(Guid.Empty)).Success);

                // 4. Nonexistent BankAccountId
                Assert.False((await resolver.ResolveBankAccountAsync(Guid.NewGuid())).Success);

                // 5. Inactive BankAccount
                Assert.False((await resolver.ResolveBankAccountAsync(fx.InactiveBankA1.Id)).Success);

                // 6. Unverified BankAccount
                Assert.False((await resolver.ResolveBankAccountAsync(fx.UnverifiedBankA1.Id)).Success);

                // 7. Cross-tenant BankAccountId
                Assert.False((await resolver.ResolveBankAccountAsync(fx.BankB1.Id)).Success);

                // 10. Inactive Bank COA
                Assert.False((await resolver.ResolveBankAccountAsync(fx.BankA1MappedInactiveCoa.Id)).Success);

                // 11. Non-Asset Bank COA
                Assert.False((await resolver.ResolveBankAccountAsync(fx.BankA1MappedNonAssetCoa.Id)).Success);
            }

            // 12. Unauthorized Branch (Branch A2 officer trying to use Branch A1 bank account) -> 403
            var branchA2Ctx = new StubTenantContext { TenantId = fx.TenantA, BranchId = fx.BranchA2.Id, UserRole = AppRoles.LoanOfficer };
            await using (var db = new AppDbContext(opts, branchA2Ctx))
            {
                var resolver = new CashBankAccountResolver(db, branchA2Ctx);
                var unauthBranchRes = await resolver.ResolveBankAccountAsync(fx.ValidBankA1.Id);
                Assert.False(unauthBranchRes.Success);
                Assert.Equal(403, unauthBranchRes.StatusCode);
            }

            // 12b. Branch-scoped role with missing BranchId -> fail closed (403)
            var missingBranchCtx = new StubTenantContext { TenantId = fx.TenantA, BranchId = null, UserRole = AppRoles.Cashier };
            await using (var db = new AppDbContext(opts, missingBranchCtx))
            {
                var resolver = new CashBankAccountResolver(db, missingBranchCtx);
                var missingBranchRes = await resolver.ResolveBankAccountAsync(fx.ValidBankA1.Id);
                Assert.False(missingBranchRes.Success);
                Assert.Equal(403, missingBranchRes.StatusCode);
            }

            // 13. Missing current TenantId -> 403
            var noTenantCtx = new StubTenantContext { TenantId = Guid.Empty, HasTenant = false };
            await using (var db = new AppDbContext(opts, noTenantCtx))
            {
                var resolver = new CashBankAccountResolver(db, noTenantCtx);
                var noTenantRes = await resolver.ResolveBankAccountAsync(fx.ValidBankA1.Id);
                Assert.False(noTenantRes.Success);
                Assert.Equal(403, noTenantRes.StatusCode);
            }

            // 9. Cross-tenant ChartOfAccountId (FK permits referencing another tenant's ChartOfAccount.Id if inserted via raw SQL / admin bypass)
            var adminCtx = new StubTenantContext { TenantId = fx.TenantA, UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, adminCtx))
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE BankAccounts SET ChartOfAccountId = {fx.BankB1020.Id} WHERE Id = {fx.ValidBankA1.Id}");
                var resolver = new CashBankAccountResolver(db, adminCtx);
                var crossCoaRes = await resolver.ResolveBankAccountAsync(fx.ValidBankA1.Id);
                Assert.False(crossCoaRes.Success);
                Assert.Equal(400, crossCoaRes.StatusCode);
            }
        }
        finally
        {
            await DropDbAsync(fx.ConnStr);
        }
    }
}
