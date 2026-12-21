using System.Reflection;
using System.Security.Claims;
using System.Text;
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
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GctlMms.Tests;

public class BalanceSheetPhase5Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "bs1";
        public string? UserName { get; set; } = "bs1";
        public string? UserRole { get; set; } = AppRoles.Accountant;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed record Fixture(
        string ConnStr,
        Branch B1,
        Branch B2,
        ChartOfAccount Cash1010,
        ChartOfAccount Bank1020,
        ChartOfAccount Savings2010,
        ChartOfAccount Capital3010,
        ChartOfAccount Retained3020,
        ChartOfAccount Income4010,
        ChartOfAccount Expense5010,
        ChartOfAccount ZeroExp5020,
        ChartOfAccount Inactive5999);

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var dbName = $"GctlMmsDb_BsP5_{Guid.NewGuid():N}";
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
        var a1020 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1020", NameEn = "Cash at Bank", NameBn = "ব্যাংক", Category = AccountCategory.Asset, IsActive = true };
        var a2010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "2010", NameEn = "Member Savings", NameBn = "সঞ্চয়", Category = AccountCategory.Liability, IsActive = true };
        var a3010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "3010", NameEn = "Capital Fund", NameBn = "মূলধন", Category = AccountCategory.Equity, IsActive = true };
        var a3020 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "3020", NameEn = "Retained Earnings", NameBn = "সংরক্ষিত আয়", Category = AccountCategory.Equity, IsActive = true };
        var a4010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Interest Income", NameBn = "সুদ আয়", Category = AccountCategory.Income, IsActive = true };
        var a5010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5010", NameEn = "Office Rent", NameBn = "ভাড়া", Category = AccountCategory.Expense, IsActive = true };
        var a5020 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5020", NameEn = " \t=Formula Exp", NameBn = "ফর্মুলা", Category = AccountCategory.Expense, IsActive = true };
        var a5999 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5999", NameEn = "Old Inactive", NameBn = "পুরাতন", Category = AccountCategory.Expense, IsActive = false };
        db.ChartOfAccounts.AddRange(a1010, a1020, a2010, a3010, a3020, a4010, a5010, a5020, a5999);
        await db.SaveChangesAsync();

        return new Fixture(conn, b1, b2, a1010, a1020, a2010, a3010, a3020, a4010, a5010, a5020, a5999);
    }

    private static (BalanceSheetService Bs, TrialBalanceService Tb, GeneralLedgerService Gl, VoucherService Vch, AccountingService Acc) CreateServices(AppDbContext db, ITenantContext ctx)
    {
        var core = new VoucherCoreService(db, ctx);
        var vch = new VoucherService(db, ctx, core);
        var gl = new GeneralLedgerService(db, ctx, vch);
        var cb = new CashBookService(db, ctx, vch);
        var tb = new TrialBalanceService(db, ctx);
        var bs = new BalanceSheetService(db, ctx);
        var acc = new AccountingService(db, ctx, vch, gl, cb, tb, bs);
        return (bs, tb, gl, vch, acc);
    }

    [Fact]
    public async Task BalanceSheet_Calculates_Equation_ProfitLoss_Closing_Comparative_Reversals_And_ReconcilesWithGLAndTB()
    {
        var fx = await CreateFixtureAsync();
        var makerCtx = new StubTenantContext { UserName = "maker1", UserRole = AppRoles.Accountant };
        var checkerCtx = new StubTenantContext { UserName = "checker1", UserRole = AppRoles.Accountant };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            await using var makerDb = new AppDbContext(opts, makerCtx);
            var (bs, tb, gl, vch, acc) = CreateServices(makerDb, makerCtx);

            // Prior FY (2025-26): 2026-06-15 Capital Dr 1010 1000, Cr 3010 1000; Income Dr 1010 400, Cr 4010 400; Closing entry 2026-06-30 Dr 4010 400, Cr 3020 Retained Earnings 400
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 6, 15), "Capital", null,
                new() { new(fx.Cash1010.Id, 1000m, 0m), new(fx.Capital3010.Id, 0m, 1000m) }))).Success);
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 6, 20), "Prior income", null,
                new() { new(fx.Cash1010.Id, 400m, 0m), new(fx.Income4010.Id, 0m, 400m) }))).Success);
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.JV, new DateOnly(2026, 6, 30), "Year-end closing", null,
                new() { new(fx.Income4010.Id, 400m, 0m), new(fx.Retained3020.Id, 0m, 400m) }))).Success);

            // Current FY (2026-27): 2026-08-10 Savings Dr 1020 500.25, Cr 2010 500.25; Expense Dr 5010 150.25, Cr 1010 150.25; Income Dr 1010 250, Cr 4010 250
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 10), "Savings deposit", null,
                new() { new(fx.Bank1020.Id, 500.25m, 0m), new(fx.Savings2010.Id, 0m, 500.25m) }))).Success);
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.PV, new DateOnly(2026, 8, 15), "Rent expense", null,
                new() { new(fx.Expense5010.Id, 150.25m, 0m), new(fx.Cash1010.Id, 0m, 150.25m) }))).Success);

            var toRev = await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 20), "Reversible income", null,
                new() { new(fx.Cash1010.Id, 250m, 0m), new(fx.Income4010.Id, 0m, 250m) }));
            Assert.True(toRev.Success);

            // Draft excluded
            Assert.True((await vch.SaveDraftVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 22), "Draft", null,
                new() { new(fx.Cash1010.Id, 9999m, 0m), new(fx.Income4010.Id, 0m, 9999m) }))).Success);

            // Reverse by checker (posted today Dec 2026)
            await using var checkerDb = new AppDbContext(opts, checkerCtx);
            var (_, _, _, checkerVch, _) = CreateServices(checkerDb, checkerCtx);
            Assert.True((await checkerVch.ReverseVoucherAsync(toRev.VoucherId!.Value, new ReverseVoucherRequest("Error"))).Success);

            // 1. Historical As-of 2026-08-31 (before Dec reversal):
            // Cash = 1000 + 400 - 150.25 + 250 = 1499.75; Bank = 500.25 -> TotalAssets = 2000.00
            // Liabilities = 500.25; Capital = 1000; Retained = 400; NetSurplus = 250 - 150.25 = 99.75 -> TotalEq = 1499.75 -> Liab+Eq = 2000.00
            var augBs = await bs.GetModuleBalanceSheetAsync(new BalanceSheetQueryRequest(
                BranchId: fx.B1.Id, FiscalYear: "FY 2026-27", AsOfDate: new DateOnly(2026, 8, 31),
                ComparePreviousYear: true, CompareAsOfDate: new DateOnly(2026, 6, 30)));
            Assert.True(augBs.Core.Success);
            Assert.True(augBs.Core.IsBalanced);
            Assert.Equal(2000.00m, augBs.Core.TotalAssets);
            Assert.Equal(500.25m, augBs.Core.TotalLiabilities);
            Assert.Equal(1400.00m, augBs.Core.TotalEquityBase); // 1000 Capital + 400 Retained
            Assert.Equal(99.75m, augBs.Core.NetSurplus);       // 250 - 150.25 (prior 400 closed to Retained, not double-counted!)
            Assert.Equal(1499.75m, augBs.Core.TotalEquity);
            Assert.Equal(2000.00m, augBs.Core.TotalLiabilitiesAndEquity);
            Assert.NotNull(augBs.ComparativeTotals);
            Assert.Equal(1400.00m, augBs.ComparativeTotals!.PrevTotalAssets);

            // 2. Full FY 2026-27 (includes Dec reversal -> Cash = 1249.75, Bank = 500.25, TotalAssets = 1750.00, NetSurplus = -150.25 loss)
            var fyBs = await acc.GetBalanceSheetAsync(new BalanceSheetFilterRequest(fx.B1.Id, "FY 2026-27"));
            Assert.True(fyBs.Success);
            Assert.True(fyBs.IsBalanced);
            Assert.Equal(1750.00m, fyBs.TotalAssets);
            Assert.Equal(-150.25m, fyBs.NetSurplus); // Loss
            Assert.Equal(1249.75m, fyBs.TotalEquity);

            // 3. Reconcile every Asset/Liability/Equity account against Trial Balance and General Ledger
            var fyTb = await tb.GetModuleTrialBalanceAsync(new TrialBalanceQueryRequest(
                BranchId: fx.B1.Id, FiscalYear: "FY 2026-27"));
            foreach (var row in fyBs.Assets.Concat(fyBs.Liabilities).Concat(fyBs.Equity))
            {
                var glRes = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(
                    AccountCode: row.AccountCode, BranchId: fx.B1.Id, FiscalYear: "FY 2026-27"));
                var tbRow = fyTb.Core.Rows.Single(r => r.AccountCode == row.AccountCode);
                Assert.Equal(glRes.Core.ClosingBalance, row.Balance);
                var tbBal = row.Category == "Asset"
                    ? (tbRow.ClosingDebit - tbRow.ClosingCredit)
                    : (tbRow.ClosingCredit - tbRow.ClosingDebit);
                Assert.Equal(tbBal, row.Balance);
            }

            // 4. Invalid date outside FY rejected
            var outOfFy = await bs.GetModuleBalanceSheetAsync(new BalanceSheetQueryRequest(
                FiscalYear: "FY 2026-27", AsOfDate: new DateOnly(2025, 12, 31)));
            Assert.False(outOfFy.Core.Success);
            Assert.Equal(400, outOfFy.Core.StatusCode);

            // 5. Branch & tenant isolation
            var b2MgrCtx = new StubTenantContext { UserName = "mgr2", UserRole = AppRoles.Manager, BranchId = fx.B2.Id };
            await using var b2Db = new AppDbContext(opts, b2MgrCtx);
            var (b2Bs, _, _, _, _) = CreateServices(b2Db, b2MgrCtx);
            var crossBranch = await b2Bs.GetModuleBalanceSheetAsync(new BalanceSheetQueryRequest(BranchId: fx.B1.Id));
            Assert.False(crossBranch.Core.Success);
            Assert.Equal(403, crossBranch.Core.StatusCode);

            var otherTenantCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserName = "other", UserRole = AppRoles.Admin };
            await using var otherDb = new AppDbContext(opts, otherTenantCtx);
            var (otherBs, _, _, _, _) = CreateServices(otherDb, otherTenantCtx);
            var otherRes = await otherBs.GetModuleBalanceSheetAsync(new BalanceSheetQueryRequest());
            Assert.False(otherRes.Core.Success);
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, makerCtx);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task BalanceSheet_ExportCsv_IncludesMetadata_Comparative_And_EscapesWhitespacePrefixedFormula()
    {
        var fx = await CreateFixtureAsync();
        var ctx = new StubTenantContext { UserName = "acc1", UserRole = AppRoles.Accountant };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            await using var db = new AppDbContext(opts, ctx);
            var a1090 = new ChartOfAccount
            {
                TenantId = DbSeeder.DefaultTenantId,
                AccountCode = "1090",
                NameEn = " \t=Formula Asset",
                NameBn = "অ্যাসেট",
                Category = AccountCategory.Asset,
                IsActive = true
            };
            db.ChartOfAccounts.Add(a1090);
            await db.SaveChangesAsync();

            var (bs, _, _, vch, _) = CreateServices(db, ctx);
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 5), "Asset injection", null,
                new() { new(a1090.Id, 250m, 0m), new(fx.Capital3010.Id, 0m, 250m) }))).Success);

            var services = new ServiceCollection();
            services.AddControllersWithViews();
            var accessor = new HttpContextAccessor();
            services.AddSingleton<IHttpContextAccessor>(accessor);
            services.AddScoped<ITenantContext, HttpTenantContext>();
            services.AddSingleton(db);
            services.AddScoped<IPermissionService, PermissionService>();
            var sp = services.BuildServiceProvider();
            var http = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.Name, "acc1"),
                    new Claim(ClaimTypes.Role, AppRoles.Accountant),
                    new Claim("tenant_id", DbSeeder.DefaultTenantId.ToString())
                }, "Test")),
                RequestServices = sp
            };
            accessor.HttpContext = http;

            var ctrl = new BalanceSheetController(bs, new PermissionService(db, ctx))
            {
                ControllerContext = new ControllerContext { HttpContext = http }
            };

            var fileRes = Assert.IsType<FileContentResult>(await ctrl.ExportCsv(
                fiscalYear: "FY 2026-27", asOfDate: new DateOnly(2026, 8, 31), comparePrev: true));
            var csv = Encoding.UTF8.GetString(fileRes.FileContents);
            Assert.Contains("' \t=Formula Asset", csv);
            Assert.Contains("Scope,Full Ledger", csv);
            Assert.Contains("Balance Status,Balanced,Difference,,0.00", csv);
            Assert.Contains("250.00", csv);

            // Category-filtered CSV retains filtered rows/subtotals AND reports authoritative FullLedgerIsBalanced status
            var catFileRes = Assert.IsType<FileContentResult>(await ctrl.ExportCsv(
                fiscalYear: "FY 2026-27", asOfDate: new DateOnly(2026, 8, 31), category: AccountCategory.Asset));
            var catCsv = Encoding.UTF8.GetString(catFileRes.FileContents);
            Assert.Contains("Scope,Filtered (Category=Asset)", catCsv);
            Assert.Contains("Assets Subtotal,,,Assets,250.00", catCsv);
            Assert.Contains("Liabilities Subtotal,,,Liabilities,0.00", catCsv);
            Assert.Contains("Balance Status,Full Ledger Balanced (Filtered Export),Difference,,0.00", catCsv);
            Assert.DoesNotContain("Out of Balance", catCsv);

            // AccountCode + Search filtered CSV reports filtered scope, formula escaping, and full-ledger balanced status
            var searchFileRes = Assert.IsType<FileContentResult>(await ctrl.ExportCsv(
                fiscalYear: "FY 2026-27", asOfDate: new DateOnly(2026, 8, 31), accountCode: "1090", search: "Formula"));
            var searchCsv = Encoding.UTF8.GetString(searchFileRes.FileContents);
            Assert.Contains("' \t=Formula Asset", searchCsv);
            Assert.Contains("Scope,Filtered (AccountCode=1090; Search=Formula)", searchCsv);
            Assert.Contains("Balance Status,Full Ledger Balanced (Filtered Export),Difference,,0.00", searchCsv);
            Assert.DoesNotContain("Out of Balance", searchCsv);
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, ctx);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public void BalanceSheetController_And_LegacyApi_Enforce_Permissions()
    {
        var idx = typeof(BalanceSheetController).GetMethod(nameof(BalanceSheetController.Index))!;
        var idxPerm = idx.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.balance-sheet", idxPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.View, idxPerm.Arguments[1]);

        var exp = typeof(BalanceSheetController).GetMethod(nameof(BalanceSheetController.ExportCsv))!;
        var expPerm = exp.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.balance-sheet", expPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.View, expPerm.Arguments[1]);

        var apiBs = typeof(AccountingController).GetMethod(nameof(AccountingController.GetBalanceSheet))!;
        var apiPerm = apiBs.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.balance-sheet", apiPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.View, apiPerm.Arguments[1]);
    }
}
