using System.Reflection;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services.AccountsFinance;
using GctlMms.Web.Controllers.AccountsFinance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GctlMms.Tests;

public class VoucherPhase1Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "acc1";
        public string? UserName { get; set; } = "acc1";
        public string? UserRole { get; set; } = AppRoles.Accountant;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed record Fixture(
        string ConnStr,
        Branch B1,
        Branch B2,
        ChartOfAccount Acc1010,
        ChartOfAccount Acc4010,
        ChartOfAccount AccInactive);

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var dbName = $"GctlMmsDb_VchP1_{Guid.NewGuid():N}";
        var conn = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;";
        var ctx = new StubTenantContext { UserRole = AppRoles.Admin, UserName = "admin" };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(conn).Options;
        await using var db = new AppDbContext(opts, ctx);
        await db.Database.EnsureCreatedAsync();

        db.Tenants.Add(new Tenant
        {
            Id = DbSeeder.DefaultTenantId,
            Code = "GCTL",
            NameEn = "GCTL",
            NameBn = "GCTL",
            ShortName = "GCTL",
            CashGlAccountCode = "1010",
            IsActive = true
        });

        var b1 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-01", ShortCode = "DHK", NameEn = "Dhaka", NameBn = "ঢাকা", IsActive = true };
        var b2 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-02", ShortCode = "CTG", NameEn = "Chattogram", NameBn = "চট্টগ্রাম", IsActive = true };
        db.Branches.AddRange(b1, b2);

        var acc1010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", NameBn = "নগদ", Category = AccountCategory.Asset, IsActive = true };
        var acc4010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Interest Income", NameBn = "সুদ আয়", Category = AccountCategory.Income, IsActive = true };
        var accInactive = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5999", NameEn = "Inactive Exp", NameBn = "নিষ্ক্রিয়", Category = AccountCategory.Expense, IsActive = false };
        db.ChartOfAccounts.AddRange(acc1010, acc4010, accInactive);
        await db.SaveChangesAsync();

        return new Fixture(conn, b1, b2, acc1010, acc4010, accInactive);
    }

    private static VoucherService CreateService(AppDbContext db, ITenantContext ctx) =>
        new(db, ctx, new VoucherCoreService(db, ctx));

    [Fact]
    public async Task Voucher_CoreAndService_EnforcesFullLifecycle_Validation_Locks_MakerChecker_AndIsolation()
    {
        var fx = await CreateFixtureAsync();
        var makerCtx = new StubTenantContext { UserName = "maker1", UserRole = AppRoles.Accountant };
        var checkerCtx = new StubTenantContext { UserName = "checker1", UserRole = AppRoles.Accountant };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            await using var makerDb = new AppDbContext(opts, makerCtx);
            var makerSvc = CreateService(makerDb, makerCtx);

            // 1. Invalid COA rejected
            var badCoa = await makerSvc.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.JV, null, "Bad COA", null,
                new() { new(fx.Acc1010.Id, 100m, 0m, null), new(fx.AccInactive.Id, 0m, 100m, null) }));
            Assert.False(badCoa.Success);
            Assert.Equal(400, badCoa.StatusCode);

            // 2. Debit/Credit mismatch rejected (and rollback leaves 0 vouchers)
            var mismatch = await makerSvc.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.JV, null, "Mismatch", null,
                new() { new(fx.Acc1010.Id, 100m, 0m, null), new(fx.Acc4010.Id, 0m, 90m, null) }));
            Assert.False(mismatch.Success);
            Assert.Equal(0, await makerDb.Vouchers.CountAsync());

            // 3. Draft creation
            var draft = await makerSvc.SaveDraftVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, null, "Initial draft", "REF-V1",
                new() { new(fx.Acc1010.Id, 500m, 0m, null), new(fx.Acc4010.Id, 0m, 500m, null) }));
            Assert.True(draft.Success);
            Assert.Equal("Draft", draft.Status);

            // 4. Draft editing
            var updated = await makerSvc.UpdateDraftVoucherAsync(draft.VoucherId!.Value, new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, null, "Updated draft", "REF-V1",
                new() { new(fx.Acc1010.Id, 750m, 0m, null), new(fx.Acc4010.Id, 0m, 750m, null) }));
            Assert.True(updated.Success);
            Assert.Equal(750m, updated.TotalDebit);

            // 5. Maker-checker on posting draft
            var selfPost = await makerSvc.PostDraftVoucherAsync(draft.VoucherId!.Value);
            Assert.False(selfPost.Success);
            Assert.Equal(403, selfPost.StatusCode);

            // 6. Checker posts draft
            await using var checkerDb = new AppDbContext(opts, checkerCtx);
            var checkerSvc = CreateService(checkerDb, checkerCtx);
            var posted = await checkerSvc.PostDraftVoucherAsync(draft.VoucherId!.Value);
            Assert.True(posted.Success);
            Assert.Equal("Posted", posted.Status);

            // 7. Duplicate reference number rejected
            var dupRef = await makerSvc.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, null, "Dup ref", "REF-V1",
                new() { new(fx.Acc1010.Id, 100m, 0m, null), new(fx.Acc4010.Id, 0m, 100m, null) }));
            Assert.False(dupRef.Success);
            Assert.Equal(409, dupRef.StatusCode);

            // 8. Closed-date / Day-End close rejection
            var closedDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
            makerDb.BranchDayEndCloses.Add(new BranchDayEndClose
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = fx.B1.Id,
                BusinessDate = closedDate,
                Status = DayEndCloseStatus.Closed,
                CloseVersion = 1,
                RequestedBy = "cashier1",
                ApprovedBy = "manager1"
            });
            await makerDb.SaveChangesAsync();

            var closedPost = await makerSvc.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, closedDate, "Closed day", null,
                new() { new(fx.Acc1010.Id, 100m, 0m, null), new(fx.Acc4010.Id, 0m, 100m, null) }));
            Assert.False(closedPost.Success);
            Assert.Equal(400, closedPost.StatusCode);

            // 9. Maker-checker on reversal + successful reversal + duplicate reversal prevention
            var selfRev = await checkerSvc.ReverseVoucherAsync(posted.VoucherId!.Value, new ReverseVoucherRequest("Self reverse"));
            Assert.False(selfRev.Success);
            Assert.Equal(403, selfRev.StatusCode);

            await using var makerRevDb = new AppDbContext(opts, makerCtx);
            var makerRevSvc = CreateService(makerRevDb, makerCtx);
            var rev = await makerRevSvc.ReverseVoucherAsync(posted.VoucherId!.Value, new ReverseVoucherRequest("Correction"));
            Assert.True(rev.Success, rev.Error ?? "rev failed");
            Assert.Equal("Reversed", rev.Status);
            Assert.NotNull(rev.ReversingVoucherNo);

            var dupRev = await makerRevSvc.ReverseVoucherAsync(posted.VoucherId!.Value, new ReverseVoucherRequest("Again"));
            Assert.False(dupRev.Success);
            Assert.Equal(400, dupRev.StatusCode);

            // 10. Cross-branch isolation
            var b1MgrCtx = new StubTenantContext { UserName = "mgr1", UserRole = AppRoles.Manager, BranchId = fx.B1.Id };
            await using var b1Db = new AppDbContext(opts, b1MgrCtx);
            var b1Svc = CreateService(b1Db, b1MgrCtx);
            var crossBranch = await b1Svc.GetVouchersAsync(new VoucherFilterRequest(fx.B2.Id, null, null, null, null, null));
            Assert.False(crossBranch.Success);
            Assert.Equal(403, crossBranch.StatusCode);

            // 11. Cross-tenant isolation
            var otherTenantCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserName = "other", UserRole = AppRoles.Admin };
            await using var otherDb = new AppDbContext(opts, otherTenantCtx);
            var otherSvc = CreateService(otherDb, otherTenantCtx);
            var otherList = await otherSvc.GetVouchersAsync(new VoucherFilterRequest(null, null, null, null, null, null));
            Assert.True(otherList.Success);
            Assert.Empty(otherList.Vouchers);
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, makerCtx);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public void VoucherController_EnforcesLeastPrivilegeAuthorization_ExcludesCashierFromMutations()
    {
        var ctrlAttr = typeof(VoucherController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(ctrlAttr);
        Assert.DoesNotContain(AppRoles.Cashier, ctrlAttr!.Roles ?? string.Empty);

        foreach (var methodName in new[] { nameof(VoucherController.SaveDraft), nameof(VoucherController.Post), nameof(VoucherController.PostDraft), nameof(VoucherController.PostSimple), nameof(VoucherController.Reverse) })
        {
            var m = typeof(VoucherController).GetMethod(methodName);
            Assert.NotNull(m);
            var auth = m!.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(auth);
            Assert.Contains(AppRoles.Admin, auth!.Roles);
            Assert.Contains(AppRoles.Accountant, auth.Roles);
            Assert.DoesNotContain(AppRoles.Cashier, auth.Roles);
        }
    }
}
