using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GctlMms.Tests;

public class MemberNidUpdateTests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync() => _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "nid-test-user";
        public string? UserName { get; set; } = "nid-test-user";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private (ServiceProvider Provider, AppDbContext Db, UserManager<ApplicationUser> UserManager) CreateContext(ITenantContext tenant)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(tenant);
        services.AddDbContext<AppDbContext>(opts => opts.UseSqlServer(_connStr, sql => sql.EnableRetryOnFailure(3)));
        services.AddIdentityCore<ApplicationUser>(opts =>
            {
                opts.Password.RequireDigit = true;
                opts.Password.RequiredLength = 6;
                opts.Password.RequireNonAlphanumeric = false;
                opts.Password.RequireUppercase = false;
                opts.User.RequireUniqueEmail = false;
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<AppDbContext>();

        var sp = services.BuildServiceProvider();
        return (sp, sp.GetRequiredService<AppDbContext>(), sp.GetRequiredService<UserManager<ApplicationUser>>());
    }

    private async Task<Guid> SeedMemberAsync(ITenantContext ctx, Guid branchId, string nid)
    {
        var (sp, db, um) = CreateContext(ctx);
        await using var _ = sp;
        var svc = new MemberService(db, ctx, um);
        var res = await svc.RegisterAsync(new RegisterMemberRequest(
            branchId, "NID Test Member", null, "Father",
            new DateOnly(1992, 3, 10), "Female", "Tailor", 18000m,
            "01711998877", null, "Dhaka", "Dhaka", nid, null, null, null,
            new NomineeDto("Nominee", "Spouse", "1234567890", "01711998878", 100m, null)));
        Assert.True(res.Succeeded, res.ErrorMessage);
        return res.Member!.Id;
    }

    [Fact]
    public async Task ExistingDuplicateNid_Returns409Conflict()
    {
        var ctx = new StubTenantContext();
        var (sp, db, um) = CreateContext(ctx);
        await using var _ = sp;
        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);

        var m1 = await SeedMemberAsync(ctx, branch.Id, "9100000001");
        var m2 = await SeedMemberAsync(ctx, branch.Id, "9100000002");

        var svc = new MemberService(db, ctx, um);
        var res = await svc.UpdateNidAsync(m2, new UpdateMemberNidRequest("9100000001", true, "nid.jpg"));
        Assert.False(res.Succeeded);
        Assert.Equal(409, res.StatusCode);
        Assert.DoesNotContain("IX_Members_TenantId_NidNumber", res.ErrorMessage ?? string.Empty);
    }

    [Fact]
    public async Task ConcurrentDuplicateNidUpdate_DoesNotThrow500_And_Returns409()
    {
        var ctx = new StubTenantContext();
        var (sp, db, um) = CreateContext(ctx);
        await using var _ = sp;
        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);

        var m1 = await SeedMemberAsync(ctx, branch.Id, "9200000001");
        var m2 = await SeedMemberAsync(ctx, branch.Id, "9200000002");
        const string targetNid = "9299999999";

        // Run two concurrent UpdateNidAsync calls targeting the exact same NID
        var barrier = new Barrier(2);
        var t1 = Task.Run(async () =>
        {
            var c1 = new StubTenantContext { UserName = "u1" };
            var (s1, d1, u1) = CreateContext(c1);
            await using var _1 = s1;
            barrier.SignalAndWait();
            return await new MemberService(d1, c1, u1).UpdateNidAsync(m1, new UpdateMemberNidRequest(targetNid, true, null));
        });
        var t2 = Task.Run(async () =>
        {
            var c2 = new StubTenantContext { UserName = "u2" };
            var (s2, d2, u2) = CreateContext(c2);
            await using var _2 = s2;
            barrier.SignalAndWait();
            return await new MemberService(d2, c2, u2).UpdateNidAsync(m2, new UpdateMemberNidRequest(targetNid, true, null));
        });

        var results = await Task.WhenAll(t1, t2);
        Assert.Single(results, r => r.Succeeded && r.StatusCode == 200);
        Assert.Single(results, r => !r.Succeeded && r.StatusCode == 409);
    }

    [Fact]
    public async Task SameNidInSeparateTenants_Succeeds()
    {
        var ctxA = new StubTenantContext { TenantId = DbSeeder.DefaultTenantId };
        var (spA, dbA, umA) = CreateContext(ctxA);
        await using var _a = spA;
        var branchA = await dbA.Branches.AsNoTracking().FirstAsync(b => b.IsActive);

        var tenantBId = Guid.NewGuid();
        dbA.Tenants.Add(new Tenant
        {
            Id = tenantBId,
            Code = "TEN-B",
            NameEn = "Tenant B",
            NameBn = "টেন্যান্ট বি",
            IsActive = true
        });
        var branchB = new Branch
        {
            TenantId = tenantBId,
            BranchCode = "BR-TENB",
            ShortCode = "TB",
            NameEn = "Tenant B Branch",
            NameBn = "টেন্যান্ট বি শাখা",
            IsActive = true
        };
        dbA.Branches.Add(branchB);
        await dbA.SaveChangesAsync();

        var mA = await SeedMemberAsync(ctxA, branchA.Id, "9300000001");
        var ctxB = new StubTenantContext { TenantId = tenantBId };
        var mB = await SeedMemberAsync(ctxB, branchB.Id, "9300000002");

        var (spB, dbB, umB) = CreateContext(ctxB);
        await using var _b = spB;
        var res = await new MemberService(dbB, ctxB, umB).UpdateNidAsync(mB, new UpdateMemberNidRequest("9300000001", true, null));
        Assert.True(res.Succeeded, res.ErrorMessage);
        Assert.Equal(200, res.StatusCode);
    }

    [Fact]
    public async Task UnrelatedDatabaseException_IsNotSwallowedAs409()
    {
        var ctx = new StubTenantContext();
        var (sp, db, um) = CreateContext(ctx);
        await using var _ = sp;
        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var m1 = await SeedMemberAsync(ctx, branch.Id, "9400000001");

        // Trigger an unrelated DbUpdateException (NidDocName > max column length) during UpdateNidAsync
        var svc = new MemberService(db, ctx, um);
        var oversizedDocName = new string('x', 5000);
        await Assert.ThrowsAnyAsync<DbUpdateException>(() =>
            svc.UpdateNidAsync(m1, new UpdateMemberNidRequest("9400000099", true, oversizedDocName)));
    }

    [Fact]
    public async Task ValidNidUpdate_Succeeds_And_WritesAuditLog()
    {
        var ctx = new StubTenantContext();
        var (sp, db, um) = CreateContext(ctx);
        await using var _ = sp;
        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var m1 = await SeedMemberAsync(ctx, branch.Id, "9500000001");

        var svc = new MemberService(db, ctx, um);
        var res = await svc.UpdateNidAsync(m1, new UpdateMemberNidRequest("9500000099", true, "verified_nid.pdf"));
        Assert.True(res.Succeeded, res.ErrorMessage);
        Assert.Equal(200, res.StatusCode);
        Assert.Equal("9500000099", res.Member!.NidNumber);
        Assert.True(res.Member.NidVerified);

        var audit = await db.AuditLogs.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Action == "Updated Member NID" && a.RefId == res.Member.MemberCode);
        Assert.NotNull(audit);
    }
}
