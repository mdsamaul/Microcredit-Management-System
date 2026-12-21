using System.Reflection;
using System.Security.Claims;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Application.DTOs.AccountsFinance;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Infrastructure.Services.AccountsFinance;
using GctlMms.Web.Controllers;
using GctlMms.Web.Controllers.AccountsFinance;
using GctlMms.Web.Filters;
using GctlMms.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GctlMms.Tests;

public class GeneralLedgerPhase2Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "gl1";
        public string? UserName { get; set; } = "gl1";
        public string? UserRole { get; set; } = AppRoles.Accountant;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed record Fixture(
        string ConnStr,
        Branch B1,
        Branch B2,
        ChartOfAccount Acc1010,
        ChartOfAccount Acc2010,
        ChartOfAccount Acc3010,
        ChartOfAccount Acc4010,
        ChartOfAccount Acc5010,
        ChartOfAccount AccInactive);

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var dbName = $"GctlMmsDb_GlP2_{Guid.NewGuid():N}";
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
            FiscalYear = "FY 2026-27",
            IsActive = true
        });

        var b1 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-01", ShortCode = "DHK", NameEn = "Dhaka", NameBn = "ঢাকা", IsActive = true };
        var b2 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-02", ShortCode = "CTG", NameEn = "Chattogram", NameBn = "চট্টগ্রাম", IsActive = true };
        db.Branches.AddRange(b1, b2);

        var a1010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", NameBn = "নগদ", Category = AccountCategory.Asset, IsActive = true };
        var a2010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "2010", NameEn = "Member Savings", NameBn = "সঞ্চয়", Category = AccountCategory.Liability, IsActive = true };
        var a3010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "3010", NameEn = "Capital Fund", NameBn = "মূলধন", Category = AccountCategory.Equity, IsActive = true };
        var a4010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Interest Income", NameBn = "সুদ আয়", Category = AccountCategory.Income, IsActive = true };
        var a5010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5010", NameEn = "Office Rent", NameBn = "অফিস ভাড়া", Category = AccountCategory.Expense, IsActive = true };
        var aInact = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5999", NameEn = "Inactive Exp", NameBn = "নিষ্ক্রিয়", Category = AccountCategory.Expense, IsActive = false };
        db.ChartOfAccounts.AddRange(a1010, a2010, a3010, a4010, a5010, aInact);
        await db.SaveChangesAsync();

        return new Fixture(conn, b1, b2, a1010, a2010, a3010, a4010, a5010, aInact);
    }

    private static (GeneralLedgerService Gl, VoucherService Vch, AccountingService Acc) CreateServices(AppDbContext db, ITenantContext ctx)
    {
        var core = new VoucherCoreService(db, ctx);
        var vch = new VoucherService(db, ctx, core);
        var gl = new GeneralLedgerService(db, ctx, vch);
        var acc = new AccountingService(db, ctx, vch, gl);
        return (gl, vch, acc);
    }

    [Fact]
    public async Task GeneralLedger_Calculates_NormalBalances_Opening_Hierarchy_Filters_Reversals_And_Drilldown()
    {
        var fx = await CreateFixtureAsync();
        var makerCtx = new StubTenantContext { UserName = "maker1", UserRole = AppRoles.Accountant };
        var checkerCtx = new StubTenantContext { UserName = "checker1", UserRole = AppRoles.Accountant };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            await using var makerDb = new AppDbContext(opts, makerCtx);
            var (gl, vch, acc) = CreateServices(makerDb, makerCtx);

            // Opening period posting (July 2026): Capital Dr 1010 (Asset) 1000, Cr 3010 (Equity) 1000
            var openPost = await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 7, 15), "Capital injection", "REF-CAP",
                new() { new(fx.Acc1010.Id, 1000m, 0m, null), new(fx.Acc3010.Id, 0m, 1000m, null) }));
            Assert.True(openPost.Success);

            // August 2026 postings: Savings deposit Dr 1010 500, Cr 2010 (Liability) 500
            var augSav = await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 5), "Savings deposit", "REF-SAV",
                new() { new(fx.Acc1010.Id, 500m, 0m, null), new(fx.Acc2010.Id, 0m, 500m, null) }));
            Assert.True(augSav.Success);

            // August 2026: Rent expense Dr 5010 (Expense) 200, Cr 1010 200
            var augExp = await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.PV, new DateOnly(2026, 8, 10), "August rent", "REF-EXP",
                new() { new(fx.Acc5010.Id, 200m, 0m, null), new(fx.Acc1010.Id, 0m, 200m, null) }));
            Assert.True(augExp.Success);

            // Draft voucher must be excluded from GL
            var draft = await vch.SaveDraftVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 12), "Draft income", "REF-DRF",
                new() { new(fx.Acc1010.Id, 999m, 0m, null), new(fx.Acc4010.Id, 0m, 999m, null) }));
            Assert.True(draft.Success);

            // Reversed voucher: Post Dr 1010 300, Cr 4010 300, then reverse by checker (net 0)
            var toRev = await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 15), "To be reversed", "REF-REV",
                new() { new(fx.Acc1010.Id, 300m, 0m, null), new(fx.Acc4010.Id, 0m, 300m, null) }));
            Assert.True(toRev.Success);

            await using var checkerDb = new AppDbContext(opts, checkerCtx);
            var (_, checkerVch, _) = CreateServices(checkerDb, checkerCtx);
            var revRes = await checkerVch.ReverseVoucherAsync(toRev.VoucherId!.Value, new ReverseVoucherRequest("Error entry"));
            Assert.True(revRes.Success);

            // 1. Asset (1010) in August 2026 (accountingMonth = 8, FY 2026-27)
            // Opening = 1000; Aug Dr = 500 + 300 = 800; Aug Cr = 200 (reversal JV is posted on todayDate Dec 2026); Closing = 1600
            var augAsset = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(
                AccountCode: "1010", BranchId: fx.B1.Id, FiscalYear: "FY 2026-27", AccountingMonth: 8));
            Assert.True(augAsset.Core.Success);
            Assert.Equal(1000m, augAsset.Core.OpeningBalance);
            Assert.Equal(800m, augAsset.Core.TotalDebit);
            Assert.Equal(200m, augAsset.Core.TotalCredit);
            Assert.Equal(1600m, augAsset.Core.ClosingBalance);
            Assert.DoesNotContain(augAsset.Core.Entries, e => e.Status == "Draft");
            Assert.Equal(1600m, augAsset.Core.Entries.Last().RunningBalance);

            // Full FY 2026-27 includes the December reversal counter-entry, bringing 1010 closing to 1300
            var fyAsset = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(
                AccountCode: "1010", BranchId: fx.B1.Id, FiscalYear: "FY 2026-27"));
            Assert.True(fyAsset.Core.Success);
            Assert.Equal(1300m, fyAsset.Core.ClosingBalance);

            // 2. Credit-normal Liability (2010) & Equity (3010) & Income (4010) & Debit-normal Expense (5010)
            var liab = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(AccountCode: "2010", FiscalYear: "FY 2026-27"));
            Assert.False(liab.Core.SelectedAccount!.IsDebitNormal);
            Assert.Equal(500m, liab.Core.ClosingBalance);

            var eq = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(AccountCode: "3010", FiscalYear: "FY 2026-27"));
            Assert.False(eq.Core.SelectedAccount!.IsDebitNormal);
            Assert.Equal(1000m, eq.Core.ClosingBalance);

            var inc = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(AccountCode: "4010", FiscalYear: "FY 2026-27"));
            Assert.False(inc.Core.SelectedAccount!.IsDebitNormal);
            Assert.Equal(0m, inc.Core.ClosingBalance); // original 300 Cr - reversal 300 Dr = 0

            var exp = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(AccountCode: "5010", FiscalYear: "FY 2026-27"));
            Assert.True(exp.Core.SelectedAccount!.IsDebitNormal);
            Assert.Equal(200m, exp.Core.ClosingBalance);

            // 3. Hierarchy groups cover all 5 categories
            Assert.Equal(5, augAsset.HierarchyGroups.Count);

            // 4. Inactive account rejected with 400
            var inact = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(AccountCode: "5999"));
            Assert.False(inact.Core.Success);
            Assert.Equal(400, inact.Core.StatusCode);

            // 5. VoucherType & ReferenceNo filters
            var pvOnly = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(
                AccountCode: "1010", FiscalYear: "FY 2026-27", VoucherType: VoucherType.PV, ReferenceNo: "REF-EXP"));
            Assert.True(pvOnly.Core.Success);
            Assert.Single(pvOnly.Core.Entries);
            Assert.Equal(200m, pvOnly.Core.TotalCredit);

            // 6. Invalid fiscal year / month rejected with 400
            var badFy = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(AccountCode: "1010", FiscalYear: "BAD-FY"));
            Assert.False(badFy.Core.Success);
            Assert.Equal(400, badFy.Core.StatusCode);

            var badMonth = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(AccountCode: "1010", AccountingMonth: 13));
            Assert.False(badMonth.Core.Success);
            Assert.Equal(400, badMonth.Core.StatusCode);

            // 7. Legacy AccountingService.GetGeneralLedgerAsync delegates cleanly and matches August 2026
            var legacyGl = await acc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest("1010", fx.B1.Id, new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 31)));
            Assert.True(legacyGl.Success);
            Assert.Equal(1000m, legacyGl.OpeningBalance);
            Assert.Equal(1600m, legacyGl.ClosingBalance);

            // 8. Voucher drill-down returns source voucher and enforces branch isolation
            var drillOk = await gl.GetVoucherDrilldownAsync(augSav.VoucherId!.Value);
            Assert.NotNull(drillOk);
            Assert.Equal(augSav.VoucherNo, drillOk!.VoucherNo);

            var b2MgrCtx = new StubTenantContext { UserName = "mgr2", UserRole = AppRoles.Manager, BranchId = fx.B2.Id };
            await using var b2Db = new AppDbContext(opts, b2MgrCtx);
            var (b2Gl, _, _) = CreateServices(b2Db, b2MgrCtx);
            Assert.Null(await b2Gl.GetVoucherDrilldownAsync(augSav.VoucherId!.Value));

            var crossBranch = await b2Gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(AccountCode: "1010", BranchId: fx.B1.Id));
            Assert.False(crossBranch.Core.Success);
            Assert.Equal(403, crossBranch.Core.StatusCode);

            // 9. Cross-tenant isolation
            var otherTenantCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserName = "other", UserRole = AppRoles.Admin };
            await using var otherDb = new AppDbContext(opts, otherTenantCtx);
            var (otherGl, _, _) = CreateServices(otherDb, otherTenantCtx);
            var otherRes = await otherGl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(AccountCode: "1010"));
            Assert.False(otherRes.Core.Success); // no COA in other tenant
            Assert.Empty(otherRes.Core.Entries);
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, makerCtx);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public void GeneralLedgerController_And_LegacyEndpoints_Enforce_Permissions_And_AntiForgery()
    {
        var idx = typeof(GeneralLedgerController).GetMethod(nameof(GeneralLedgerController.Index))!;
        var idxPerm = idx.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.ledger", idxPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.View, idxPerm.Arguments[1]);

        var exp = typeof(GeneralLedgerController).GetMethod(nameof(GeneralLedgerController.ExportCsv))!;
        var expPerm = exp.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.ledger", expPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.View, expPerm.Arguments[1]);

        var drill = typeof(GeneralLedgerController).GetMethod(nameof(GeneralLedgerController.VoucherDetails))!;
        var drillAuth = drill.GetCustomAttribute<AuthorizeAttribute>()!;
        Assert.DoesNotContain(AppRoles.Cashier, drillAuth.Roles ?? string.Empty);
        var drillPerm = drill.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.vouchers", drillPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.View, drillPerm.Arguments[1]);

        var create = typeof(GeneralLedgerController).GetMethod(nameof(GeneralLedgerController.CreateAccount))!;
        Assert.NotNull(create.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        var createPerm = create.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.ledger", createPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.Add, createPerm.Arguments[1]);

        var apiGl = typeof(AccountingController).GetMethod(nameof(AccountingController.GetGeneralLedger))!;
        var apiPerm = apiGl.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.ledger", apiPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.View, apiPerm.Arguments[1]);
    }
}
