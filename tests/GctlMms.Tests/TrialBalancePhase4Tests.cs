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

public class TrialBalancePhase4Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "tb1";
        public string? UserName { get; set; } = "tb1";
        public string? UserRole { get; set; } = AppRoles.Accountant;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed record Fixture(
        string ConnStr,
        Branch B1,
        Branch B2,
        ChartOfAccount Cash1010,
        ChartOfAccount Bank1020,
        ChartOfAccount Loan1100,
        ChartOfAccount Savings2010,
        ChartOfAccount Equity3010,
        ChartOfAccount Income4010,
        ChartOfAccount Expense5010,
        ChartOfAccount ZeroExp5020,
        ChartOfAccount Inactive5999);

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var dbName = $"GctlMmsDb_TbP4_{Guid.NewGuid():N}";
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
        var a1100 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1100", NameEn = "Loan Portfolio", NameBn = "ঋণ", Category = AccountCategory.Asset, IsActive = true };
        var a2010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "2010", NameEn = "Member Savings", NameBn = "সঞ্চয়", Category = AccountCategory.Liability, IsActive = true };
        var a3010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "3010", NameEn = "Capital Fund", NameBn = "মূলধন", Category = AccountCategory.Equity, IsActive = true };
        var a4010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Interest Income", NameBn = "সুদ আয়", Category = AccountCategory.Income, IsActive = true };
        var a5010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5010", NameEn = "Office Rent", NameBn = "ভাড়া", Category = AccountCategory.Expense, IsActive = true };
        var a5020 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5020", NameEn = "=Training Exp", NameBn = "প্রশিক্ষণ", Category = AccountCategory.Expense, IsActive = true };
        var a5999 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5999", NameEn = "Historical Exp", NameBn = "পুরাতন", Category = AccountCategory.Expense, IsActive = false };
        db.ChartOfAccounts.AddRange(a1010, a1020, a1100, a2010, a3010, a4010, a5010, a5020, a5999);
        await db.SaveChangesAsync();

        return new Fixture(conn, b1, b2, a1010, a1020, a1100, a2010, a3010, a4010, a5010, a5020, a5999);
    }

    private static (TrialBalanceService Tb, GeneralLedgerService Gl, VoucherService Vch, AccountingService Acc) CreateServices(AppDbContext db, ITenantContext ctx)
    {
        var core = new VoucherCoreService(db, ctx);
        var vch = new VoucherService(db, ctx, core);
        var gl = new GeneralLedgerService(db, ctx, vch);
        var cb = new CashBookService(db, ctx, vch);
        var tb = new TrialBalanceService(db, ctx);
        var acc = new AccountingService(db, ctx, vch, gl, cb, tb);
        return (tb, gl, vch, acc);
    }

    [Fact]
    public async Task TrialBalance_Calculates_Opening_Period_Closing_Reversals_Filters_And_ReconcilesAllCategoriesWithGL()
    {
        var fx = await CreateFixtureAsync();
        var makerCtx = new StubTenantContext { UserName = "maker1", UserRole = AppRoles.Accountant };
        var checkerCtx = new StubTenantContext { UserName = "checker1", UserRole = AppRoles.Accountant };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            await using var makerDb = new AppDbContext(opts, makerCtx);
            var (tb, gl, vch, acc) = CreateServices(makerDb, makerCtx);

            // July 2026 opening balances (BR-01):
            // Capital: Dr 1010 Cash 1000.25, Cr 3010 Equity 1000.25
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 7, 10), "Capital injection", null,
                new() { new(fx.Cash1010.Id, 1000.25m, 0m), new(fx.Equity3010.Id, 0m, 1000.25m) }))).Success);

            // Bank funding: Dr 1020 Bank 2000.50, Cr 2010 Savings 2000.50
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 7, 15), "Savings to bank", null,
                new() { new(fx.Bank1020.Id, 2000.50m, 0m), new(fx.Savings2010.Id, 0m, 2000.50m) }))).Success);

            // August 2026 period (BR-01):
            // Loan disbursement: Dr 1100 Loan 600.00, Cr 1010 Cash 600.00
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.PV, new DateOnly(2026, 8, 5), "Loan disbursement", null,
                new() { new(fx.Loan1100.Id, 600m, 0m), new(fx.Cash1010.Id, 0m, 600m) }))).Success);

            // Rent expense: Dr 5010 Expense 150.00, Cr 1020 Bank 150.00
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.PV, new DateOnly(2026, 8, 12), "August rent", null,
                new() { new(fx.Expense5010.Id, 150m, 0m), new(fx.Bank1020.Id, 0m, 150m) }))).Success);

            // Interest income later reversed by checker: Dr 1010 Cash 300.00, Cr 4010 Income 300.00
            var toRev = await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 20), "Interest receipt", null,
                new() { new(fx.Cash1010.Id, 300m, 0m), new(fx.Income4010.Id, 0m, 300m) }));
            Assert.True(toRev.Success);

            // Draft voucher excluded
            Assert.True((await vch.SaveDraftVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 25), "Draft excluded", null,
                new() { new(fx.Cash1010.Id, 9999m, 0m), new(fx.Income4010.Id, 0m, 9999m) }))).Success);

            // BR-02 posting for consolidated & branch isolation verification
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B2.Id, VoucherType.RV, new DateOnly(2026, 8, 22), "BR-02 cash", null,
                new() { new(fx.Cash1010.Id, 400m, 0m), new(fx.Income4010.Id, 0m, 400m) }))).Success);

            await using var checkerDb = new AppDbContext(opts, checkerCtx);
            var (_, _, checkerVch, _) = CreateServices(checkerDb, checkerCtx);
            Assert.True((await checkerVch.ReverseVoucherAsync(toRev.VoucherId!.Value, new ReverseVoucherRequest("Error"))).Success);

            // 1. BR-01 August 2026 Trial Balance (AccountingMonth = 8)
            var augTb = await tb.GetModuleTrialBalanceAsync(new TrialBalanceQueryRequest(
                BranchId: fx.B1.Id, FiscalYear: "FY 2026-27", AccountingMonth: 8));
            Assert.True(augTb.Core.Success);
            Assert.True(augTb.Core.IsBalanced);
            Assert.Equal(3000.75m, augTb.Core.TotalOpeningDebit);
            Assert.Equal(3000.75m, augTb.Core.TotalOpeningCredit);
            Assert.Equal(1050.00m, augTb.Core.TotalPeriodDebit);
            Assert.Equal(1050.00m, augTb.Core.TotalPeriodCredit);
            Assert.Equal(3300.75m, augTb.Core.TotalClosingDebit);
            Assert.Equal(3300.75m, augTb.Core.TotalClosingCredit);

            // 2. Full FY 2026-27 BR-01 reconciles against General Ledger across ALL 7 active accounts
            var fyTb = await tb.GetModuleTrialBalanceAsync(new TrialBalanceQueryRequest(
                BranchId: fx.B1.Id, FiscalYear: "FY 2026-27", IncludeZeroBalances: true));
            Assert.True(fyTb.Core.Success);
            Assert.True(fyTb.Core.IsBalanced);

            foreach (var code in new[] { "1010", "1020", "1100", "2010", "3010", "4010", "5010", "5020" })
            {
                var glRes = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(
                    AccountCode: code, BranchId: fx.B1.Id, FiscalYear: "FY 2026-27"));
                var tbRow = fyTb.Core.Rows.Single(r => r.AccountCode == code);

                var tbClosingSigned = tbRow.ClosingDebit - tbRow.ClosingCredit;
                var glClosingSigned = glRes.Core.SelectedAccount!.IsDebitNormal
                    ? glRes.Core.ClosingBalance
                    : -glRes.Core.ClosingBalance;
                Assert.Equal(glClosingSigned, tbClosingSigned);
                Assert.Equal(glRes.Core.TotalDebit, tbRow.PeriodDebit);
                Assert.Equal(glRes.Core.TotalCredit, tbRow.PeriodCredit);
            }

            // Zero-balance account 5020 hidden when IncludeZeroBalances=false
            var noZero = await tb.GetModuleTrialBalanceAsync(new TrialBalanceQueryRequest(
                BranchId: fx.B1.Id, FiscalYear: "FY 2026-27", IncludeZeroBalances: false));
            Assert.DoesNotContain(noZero.Core.Rows, r => r.AccountCode == "5020");

            // 3. Pagination preserves full-period totals
            var p1 = await tb.GetModuleTrialBalanceAsync(new TrialBalanceQueryRequest(
                BranchId: fx.B1.Id, FiscalYear: "FY 2026-27", Page: 1, PageSize: 2));
            Assert.Equal(2, p1.Core.Rows.Count);
            Assert.Equal(fyTb.Core.TotalClosingDebit, p1.Core.TotalClosingDebit);
            Assert.Equal(fyTb.Core.TotalClosingCredit, p1.Core.TotalClosingCredit);

            // 4. Category & search filtering keep FullLedgerIsBalanced = true
            var assetsOnly = await tb.GetModuleTrialBalanceAsync(new TrialBalanceQueryRequest(
                BranchId: fx.B1.Id, FiscalYear: "FY 2026-27", Category: AccountCategory.Asset));
            Assert.All(assetsOnly.Core.Rows, r => Assert.Equal("Asset", r.Category));
            Assert.True(assetsOnly.FullLedgerIsBalanced);

            // 5. Consolidated all-branch Trial Balance includes BR-01 + BR-02 and balances
            var consolidated = await acc.GetTrialBalanceAsync(new TrialBalanceFilterRequest(null, "FY 2026-27"));
            Assert.True(consolidated.Success);
            Assert.True(consolidated.IsBalanced);
            var consCash = consolidated.Rows.Single(r => r.AccountCode == "1010");
            Assert.Equal(800.25m, consCash.ClosingDebit); // 1000.25 - 600 + 300 - 300 + 400 = 800.25

            // 6. Invalid date range rejected
            var badDates = await tb.GetModuleTrialBalanceAsync(new TrialBalanceQueryRequest(
                FromDate: new DateOnly(2026, 8, 20), ToDate: new DateOnly(2026, 8, 10)));
            Assert.False(badDates.Core.Success);
            Assert.Equal(400, badDates.Core.StatusCode);

            // 7. Branch & tenant isolation
            var b2MgrCtx = new StubTenantContext { UserName = "mgr2", UserRole = AppRoles.Manager, BranchId = fx.B2.Id };
            await using var b2Db = new AppDbContext(opts, b2MgrCtx);
            var (b2Tb, _, _, _) = CreateServices(b2Db, b2MgrCtx);
            var crossBranch = await b2Tb.GetModuleTrialBalanceAsync(new TrialBalanceQueryRequest(BranchId: fx.B1.Id));
            Assert.False(crossBranch.Core.Success);
            Assert.Equal(403, crossBranch.Core.StatusCode);

            var otherTenantCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserName = "other", UserRole = AppRoles.Admin };
            await using var otherDb = new AppDbContext(opts, otherTenantCtx);
            var (otherTb, _, _, _) = CreateServices(otherDb, otherTenantCtx);
            var otherRes = await otherTb.GetModuleTrialBalanceAsync(new TrialBalanceQueryRequest());
            Assert.False(otherRes.Core.Success);
            Assert.Empty(otherRes.Core.Rows);
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, makerCtx);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task TrialBalance_ExportCsv_IncludesAllAccounts_Totals_And_EscapesFormulaInjection()
    {
        var fx = await CreateFixtureAsync();
        var ctx = new StubTenantContext { UserName = "acc1", UserRole = AppRoles.Accountant };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            await using var db = new AppDbContext(opts, ctx);
            var (tb, _, vch, _) = CreateServices(db, ctx);
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.PV, new DateOnly(2026, 8, 5), "Formula name account", null,
                new() { new(fx.ZeroExp5020.Id, 125m, 0m), new(fx.Cash1010.Id, 0m, 125m) }))).Success);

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

            var ctrl = new TrialBalanceController(tb, new PermissionService(db, ctx))
            {
                ControllerContext = new ControllerContext { HttpContext = http }
            };

            var fileRes = Assert.IsType<FileContentResult>(await ctrl.ExportCsv(fiscalYear: "FY 2026-27", includeZero: true));
            var csv = Encoding.UTF8.GetString(fileRes.FileContents);
            Assert.Contains("'=Training Exp", csv);
            Assert.Contains("TOTAL,Balanced", csv);
            Assert.Contains("125.00", csv);
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, ctx);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public void TrialBalanceController_And_LegacyApi_Enforce_Permissions()
    {
        var idx = typeof(TrialBalanceController).GetMethod(nameof(TrialBalanceController.Index))!;
        var idxPerm = idx.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.trial-balance", idxPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.View, idxPerm.Arguments[1]);

        var exp = typeof(TrialBalanceController).GetMethod(nameof(TrialBalanceController.ExportCsv))!;
        var expPerm = exp.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.trial-balance", expPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.View, expPerm.Arguments[1]);

        var apiTb = typeof(AccountingController).GetMethod(nameof(AccountingController.GetTrialBalance))!;
        var apiPerm = apiTb.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.trial-balance", apiPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.View, apiPerm.Arguments[1]);
    }
}
