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

public class IncomeExpensePhase7Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "ie1";
        public string? UserName { get; set; } = "ie1";
        public string? UserRole { get; set; } = AppRoles.Accountant;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed record Fixture(
        string ConnStr,
        Branch B1,
        Branch B2,
        ChartOfAccount Cash1001,
        ChartOfAccount Bank1025,
        ChartOfAccount Loan1030,
        ChartOfAccount Sav2010,
        ChartOfAccount Ret3020,
        ChartOfAccount Inc4010,
        ChartOfAccount Inc4020,
        ChartOfAccount Exp5010,
        ChartOfAccount Exp5030,
        ChartOfAccount InactiveExp5999,
        BankAccount BankVerified1,
        BankAccount BankVerified2SharedCoa,
        BankAccount BankUnverified,
        BankAccount BankInactive);

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var dbName = $"GctlMmsDb_IeP7_{Guid.NewGuid():N}";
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
            CashGlAccountCode = "1001", // Deliberately non-1010!
            FiscalYear = "FY 2026-27",
            IsActive = true
        });

        var b1 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-01", ShortCode = "DHK", NameEn = "Dhaka", NameBn = "ঢাকা", IsActive = true };
        var b2 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-02", ShortCode = "CTG", NameEn = "Chattogram", NameBn = "চট্টগ্রাম", IsActive = true };
        db.Branches.AddRange(b1, b2);

        var c1001 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1001", NameEn = "Vault Cash", NameBn = "ভল্ট নগদ", Category = AccountCategory.Asset, IsActive = true };
        var c1025 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1025", NameEn = "Operating Bank", NameBn = "ব্যাংক", Category = AccountCategory.Asset, IsActive = true };
        var c1030 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1030", NameEn = "Loan Portfolio", NameBn = "ঋণ পোর্টফোলিও", Category = AccountCategory.Asset, IsActive = true };
        var c2010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "2010", NameEn = "Member Savings", NameBn = "সদস্য সঞ্চয়", Category = AccountCategory.Liability, IsActive = true };
        var c3020 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "3020", NameEn = "Retained Earnings", NameBn = "সংরক্ষিত আয়", Category = AccountCategory.Equity, IsActive = true };
        var c4010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Interest Income", NameBn = "সুদ আয়", Category = AccountCategory.Income, IsActive = true };
        var c4020 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4020", NameEn = " \t=Fee Income", NameBn = "ফি আয়", Category = AccountCategory.Income, IsActive = true };
        var c5010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5010", NameEn = "Staff Salary", NameBn = "বেতন", Category = AccountCategory.Expense, IsActive = true };
        var c5030 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5030", NameEn = "Savings Interest Expense", NameBn = "সঞ্চয় সুদ", Category = AccountCategory.Expense, IsActive = true };
        var c5999 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5999", NameEn = "Legacy Inactive Expense", NameBn = "পুরাতন ব্যয়", Category = AccountCategory.Expense, IsActive = false };
        db.ChartOfAccounts.AddRange(c1001, c1025, c1030, c2010, c3020, c4010, c4020, c5010, c5030, c5999);

        var bk1 = new BankAccount { TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, ChartOfAccountId = c1025.Id, Code = "BNK-01", BankName = "Sonali", AccountNo = "001", BranchSub = "Main", IsVerified = true, IsActive = true };
        var bk2 = new BankAccount { TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, ChartOfAccountId = c1025.Id, Code = "BNK-02", BankName = "DBBL", AccountNo = "002", BranchSub = "Main", IsVerified = true, IsActive = true };
        var bkUnv = new BankAccount { TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, ChartOfAccountId = c1025.Id, Code = "BNK-03", BankName = "Unverified", AccountNo = "003", BranchSub = "Main", IsVerified = false, IsActive = true };
        var bkInact = new BankAccount { TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, ChartOfAccountId = c1025.Id, Code = "BNK-04", BankName = "Inactive", AccountNo = "004", BranchSub = "Main", IsVerified = true, IsActive = false };
        db.BankAccounts.AddRange(bk1, bk2, bkUnv, bkInact);
        await db.SaveChangesAsync();

        return new Fixture(conn, b1, b2, c1001, c1025, c1030, c2010, c3020, c4010, c4020, c5010, c5030, c5999, bk1, bk2, bkUnv, bkInact);
    }

    private static (IncomeExpenseService Ie, VoucherCoreService VCore, VoucherService Vch, GeneralLedgerService Gl, TrialBalanceService Tb, AccountingService Acc) CreateServices(AppDbContext db, ITenantContext ctx)
    {
        var core = new VoucherCoreService(db, ctx);
        var vch = new VoucherService(db, ctx, core);
        var gl = new GeneralLedgerService(db, ctx, vch);
        var cb = new CashBookService(db, ctx, vch);
        var tb = new TrialBalanceService(db, ctx);
        var bs = new BalanceSheetService(db, ctx);
        var ie = new IncomeExpenseService(db, ctx, vch);
        var acc = new AccountingService(db, ctx, vch, gl, cb, tb, bs, ie);
        return (ie, core, vch, gl, tb, acc);
    }

    [Fact]
    public async Task IncomeExpense_Calculates_ExcludesClosingJVs_IncludesAdjustingJVs_And_ReconcilesWithGLAndTB()
    {
        var fx = await CreateFixtureAsync();
        var makerCtx = new StubTenantContext { UserName = "maker1", UserRole = AppRoles.Accountant };
        var checkerCtx = new StubTenantContext { UserName = "checker1", UserRole = AppRoles.Accountant };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            await using var makerDb = new AppDbContext(opts, makerCtx);
            var (ie, vcore, vch, gl, tb, acc) = CreateServices(makerDb, makerCtx);

            // Historical activity on InactiveExp5999 posted directly (simulate previously active COA)
            var inactiveVoucher = new Voucher
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = fx.B1.Id,
                VoucherNo = "PV-2026-9901",
                VoucherType = VoucherType.PV,
                PostingDate = new DateOnly(2026, 8, 2),
                Narration = "Legacy expense before deactivation",
                TotalDebit = 50m,
                TotalCredit = 50m,
                Status = VoucherStatus.Posted,
                PostedBy = "maker1",
                Lines = new List<VoucherLine>
                {
                    new() { TenantId = DbSeeder.DefaultTenantId, AccountId = fx.InactiveExp5999.Id, Debit = 50m, Credit = 0m },
                    new() { TenantId = DbSeeder.DefaultTenantId, AccountId = fx.Cash1001.Id, Debit = 0m, Credit = 50m }
                }
            };
            makerDb.Vouchers.Add(inactiveVoucher);
            await makerDb.SaveChangesAsync();

            // Loan principal & savings principal (must NOT enter Income or Expense!)
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.PV, new DateOnly(2026, 8, 3), "Loan disbursement", null,
                new() { new(fx.Loan1030.Id, 5000m, 0m), new(fx.Cash1001.Id, 0m, 5000m) }))).Success);
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 4), "Member savings deposit", null,
                new() { new(fx.Cash1001.Id, 1200m, 0m), new(fx.Sav2010.Id, 0m, 1200m) }))).Success);

            // Normal Income via Cash (1001) & Bank (BNK-01 -> 1025)
            Assert.True((await ie.RecordModuleEntryAsync(new RecordIncomeExpenseRequest(
                "Income", fx.B1.Id, fx.Inc4010.Id, "Cash", null, 300.50m, "Loan interest", new DateOnly(2026, 8, 5)))).Success);
            Assert.True((await ie.RecordModuleEntryAsync(new RecordIncomeExpenseRequest(
                "Income", fx.B1.Id, fx.Inc4020.Id, "Bank", fx.BankVerified1.Id, 100.25m, "Processing fee", new DateOnly(2026, 8, 6)))).Success);

            // Normal & Adjusting JVs (must be INCLUDED)
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.JV, new DateOnly(2026, 8, 10), "Adjusting accrued savings interest", null,
                new() { new(fx.Exp5030.Id, 40.75m, 0m), new(fx.Sav2010.Id, 0m, 40.75m) }))).Success);

            // Compound voucher with multiple Income/Expense lines
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.JV, new DateOnly(2026, 8, 12), "Compound voucher", null,
                new() { new(fx.Cash1001.Id, 200m, 0m), new(fx.Exp5010.Id, 60m, 0m), new(fx.Inc4010.Id, 0m, 260m) }))).Success);

            // Draft voucher (must be EXCLUDED from both summaries and transaction register)
            Assert.True((await vch.SaveDraftVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 14), "Draft income", null,
                new() { new(fx.Cash1001.Id, 9999m, 0m), new(fx.Inc4010.Id, 0m, 9999m) }))).Success);

            // Year-End Closing JV (IsYearEndClosing = true) -> must be EXCLUDED from Income & Expense!
            var closingRes = await vcore.PostYearEndClosingVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.JV, new DateOnly(2026, 8, 30), "Year-End Closing", null,
                new() { new(fx.Inc4010.Id, 560.50m, 0m), new(fx.Exp5010.Id, 0m, 60m), new(fx.Ret3020.Id, 0m, 500.50m) }));
            Assert.True(closingRes.Success);

            // Reverse a normal Income voucher by checker, AND reverse the Closing JV by checker
            var toRev = await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 15), "Reversible fee", null,
                new() { new(fx.Cash1001.Id, 75m, 0m), new(fx.Inc4020.Id, 0m, 75m) }));
            Assert.True(toRev.Success);

            await using var checkerDb = new AppDbContext(opts, checkerCtx);
            var (_, _, checkerVch, _, _, _) = CreateServices(checkerDb, checkerCtx);
            Assert.True((await checkerVch.ReverseVoucherAsync(toRev.VoucherId!.Value, new ReverseVoucherRequest("Duplicate"))).Success);
            Assert.True((await checkerVch.ReverseVoucherAsync(closingRes.VoucherId!.Value, new ReverseVoucherRequest("Reopen"))).Success);

            // Prior-year activity for comparative test
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2025, 8, 5), "Prior year interest", null,
                new() { new(fx.Cash1001.Id, 200m, 0m), new(fx.Inc4010.Id, 0m, 200m) }))).Success);

            // Totals for FY 2026-27:
            // Income: 4010 = 300.50 + 260 = 560.50; 4020 = 100.25 + 75 - 75 = 100.25 -> TotalIncome = 660.75
            // Expense: 5010 = 60; 5030 = 40.75; 5999 (inactive!) = 50 -> TotalExpense = 150.75
            // NetSurplus = 510.00
            var mod = await ie.GetModuleIncomeExpenseAsync(new IncomeExpenseQueryRequest(
                BranchId: fx.B1.Id, FiscalYear: "FY 2026-27",
                FromDate: new DateOnly(2026, 8, 1), ToDate: new DateOnly(2026, 12, 31),
                ComparePreviousYear: true));

            Assert.True(mod.Core.Success);
            Assert.Equal(660.75m, mod.Core.TotalIncome);
            Assert.Equal(150.75m, mod.Core.TotalExpense);
            Assert.Equal(510.00m, mod.Core.NetSurplus);
            Assert.Contains(mod.ExpenseBreakdown, x => x.AccountCode == "5999" && !x.IsActive && x.Amount == 50m);
            Assert.DoesNotContain(mod.Register, r => r.Status == "Draft");
            Assert.DoesNotContain(mod.Register, r => r.VoucherNo == closingRes.VoucherNo);
            Assert.Contains(mod.Register, r => r.EntryType == "Mixed" && r.Lines.Count == 3);
            Assert.NotNull(mod.ComparativeTotals);
            Assert.Equal(200.00m, mod.ComparativeTotals!.PrevTotalIncome);

            // Legacy AccountingService delegation matches
            var legacy = await acc.GetIncomeExpenseAsync(new IncomeExpenseFilterRequest(
                fx.B1.Id, null, null, new DateOnly(2026, 8, 1), new DateOnly(2026, 12, 31)));
            Assert.Equal(660.75m, legacy.TotalIncome);
            Assert.Equal(150.75m, legacy.TotalExpense);

            // Reconcile against GL/TB (in a date window without closing JV, e.g. Aug 1..25)
            var augIe = await ie.GetModuleIncomeExpenseAsync(new IncomeExpenseQueryRequest(
                BranchId: fx.B1.Id, FiscalYear: "FY 2026-27",
                FromDate: new DateOnly(2026, 8, 1), ToDate: new DateOnly(2026, 8, 25)));
            var augTb = await tb.GetModuleTrialBalanceAsync(new TrialBalanceQueryRequest(
                BranchId: fx.B1.Id, FiscalYear: "FY 2026-27",
                FromDate: new DateOnly(2026, 8, 1), ToDate: new DateOnly(2026, 8, 25)));
            foreach (var row in augIe.IncomeBreakdown)
            {
                var tbRow = augTb.Core.Rows.Single(r => r.AccountCode == row.AccountCode);
                Assert.Equal(tbRow.PeriodCredit - tbRow.PeriodDebit, row.Amount);
            }
            foreach (var row in augIe.ExpenseBreakdown)
            {
                var tbRow = augTb.Core.Rows.Single(r => r.AccountCode == row.AccountCode);
                Assert.Equal(tbRow.PeriodDebit - tbRow.PeriodCredit, row.Amount);
            }
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, makerCtx);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task IncomeExpense_QuickEntry_Validates_CashGl_And_BankAccountId_And_Rejects_Invalid_Or_Unauthorized()
    {
        var fx = await CreateFixtureAsync();
        var ctx = new StubTenantContext { UserName = "acc1", UserRole = AppRoles.Accountant };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            await using var db = new AppDbContext(opts, ctx);
            var (ie, vcore, _, _, _, _) = CreateServices(db, ctx);

            // Unverified bank rejected
            var unv = await ie.RecordModuleEntryAsync(new RecordIncomeExpenseRequest(
                "Expense", fx.B1.Id, fx.Exp5010.Id, "Bank", fx.BankUnverified.Id, 100m, "Test"));
            Assert.False(unv.Success);
            Assert.Equal(400, unv.StatusCode);

            // Inactive bank rejected
            var inact = await ie.RecordModuleEntryAsync(new RecordIncomeExpenseRequest(
                "Expense", fx.B1.Id, fx.Exp5010.Id, "Bank", fx.BankInactive.Id, 100m, "Test"));
            Assert.False(inact.Success);
            Assert.Equal(400, inact.StatusCode);

            // Multiple BankAccounts sharing one COA remain independently selectable
            Assert.True((await ie.RecordModuleEntryAsync(new RecordIncomeExpenseRequest(
                "Income", fx.B1.Id, fx.Inc4010.Id, "Bank", fx.BankVerified1.Id, 50m, "Bk1"))).Success);
            Assert.True((await ie.RecordModuleEntryAsync(new RecordIncomeExpenseRequest(
                "Income", fx.B1.Id, fx.Inc4010.Id, "Bank", fx.BankVerified2SharedCoa.Id, 60m, "Bk2"))).Success);

            // Branch-locked user cannot post to another branch or view another branch
            var b2Ctx = new StubTenantContext { UserName = "cashier2", UserRole = AppRoles.Cashier, BranchId = fx.B2.Id };
            await using var b2Db = new AppDbContext(opts, b2Ctx);
            var (b2Ie, b2Core, _, _, _, _) = CreateServices(b2Db, b2Ctx);
            Assert.Equal(403, (await b2Ie.RecordModuleEntryAsync(new RecordIncomeExpenseRequest(
                "Income", fx.B1.Id, fx.Inc4010.Id, "Cash", null, 10m, "Cross"))).StatusCode);
            Assert.Equal(403, (await b2Ie.GetModuleIncomeExpenseAsync(new IncomeExpenseQueryRequest(BranchId: fx.B1.Id))).Core.StatusCode);

            // Cashier cannot post Year-End Closing JV
            Assert.Equal(403, (await b2Core.PostYearEndClosingVoucherAsync(new CreateVoucherRequest(
                fx.B2.Id, VoucherType.JV, new DateOnly(2026, 8, 30), "Unauthorized closing", null,
                new() { new(fx.Inc4010.Id, 10m, 0m), new(fx.Ret3020.Id, 0m, 10m) }))).StatusCode);

            // Missing CashGlAccountCode fails closed
            var tenant = await db.Tenants.FirstAsync(t => t.Id == DbSeeder.DefaultTenantId);
            tenant.CashGlAccountCode = null;
            await db.SaveChangesAsync();
            var noCash = await ie.RecordModuleEntryAsync(new RecordIncomeExpenseRequest(
                "Income", fx.B1.Id, fx.Inc4010.Id, "Cash", null, 10m, "No cash config"));
            Assert.False(noCash.Success);
            Assert.Equal(400, noCash.StatusCode);
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, ctx);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task IncomeExpense_ExportCsv_ExportsAllFilteredRows_And_EscapesFormulaInjection()
    {
        var fx = await CreateFixtureAsync();
        var ctx = new StubTenantContext { UserName = "acc1", UserRole = AppRoles.Accountant };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            await using var db = new AppDbContext(opts, ctx);
            var (ie, _, _, _, _, _) = CreateServices(db, ctx);
            Assert.True((await ie.RecordModuleEntryAsync(new RecordIncomeExpenseRequest(
                "Income", fx.B1.Id, fx.Inc4020.Id, "Cash", null, 125m, " \t=MaliciousDesc", new DateOnly(2026, 8, 5)))).Success);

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

            var ctrl = new IncomeExpenseController(ie, new PermissionService(db, ctx))
            {
                ControllerContext = new ControllerContext { HttpContext = http }
            };

            var fileRes = Assert.IsType<FileContentResult>(await ctrl.ExportCsv(
                fiscalYear: "FY 2026-27", fromDate: new DateOnly(2026, 8, 1), toDate: new DateOnly(2026, 8, 31)));
            var csv = Encoding.UTF8.GetString(fileRes.FileContents);
            Assert.Contains("ClosingJVsExcluded,True", csv);
            Assert.Contains("' \t=Fee Income", csv);
            Assert.Contains("'=MaliciousDesc", csv);
            Assert.Contains("Total Income,,,,125.00", csv);
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, ctx);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public void IncomeExpenseController_And_LegacyEndpoints_Enforce_Permissions()
    {
        var idx = typeof(IncomeExpenseController).GetMethod(nameof(IncomeExpenseController.Index))!;
        Assert.Equal("accounting.income-expense", idx.GetCustomAttributes<RequirePermissionAttribute>().Single().Arguments![0]);
        Assert.Equal(PermissionOperation.View, idx.GetCustomAttributes<RequirePermissionAttribute>().Single().Arguments![1]);

        var exp = typeof(IncomeExpenseController).GetMethod(nameof(IncomeExpenseController.ExportCsv))!;
        Assert.Equal("accounting.income-expense", exp.GetCustomAttributes<RequirePermissionAttribute>().Single().Arguments![0]);
        Assert.Equal(PermissionOperation.View, exp.GetCustomAttributes<RequirePermissionAttribute>().Single().Arguments![1]);

        var rec = typeof(IncomeExpenseController).GetMethod(nameof(IncomeExpenseController.RecordEntry))!;
        Assert.Equal("accounting.income-expense", rec.GetCustomAttributes<RequirePermissionAttribute>().Single().Arguments![0]);
        Assert.Equal(PermissionOperation.Add, rec.GetCustomAttributes<RequirePermissionAttribute>().Single().Arguments![1]);

        var apiGet = typeof(AccountingController).GetMethod(nameof(AccountingController.GetIncomeExpense))!;
        Assert.Equal("accounting.income-expense", apiGet.GetCustomAttributes<RequirePermissionAttribute>().Single().Arguments![0]);
        Assert.Equal(PermissionOperation.View, apiGet.GetCustomAttributes<RequirePermissionAttribute>().Single().Arguments![1]);

        var apiPost = typeof(AccountingController).GetMethod(nameof(AccountingController.PostIncomeExpense))!;
        Assert.Equal("accounting.income-expense", apiPost.GetCustomAttributes<RequirePermissionAttribute>().Single().Arguments![0]);
        Assert.Equal(PermissionOperation.Add, apiPost.GetCustomAttributes<RequirePermissionAttribute>().Single().Arguments![1]);

        var mvcPost = typeof(AccountingMvcController).GetMethod(nameof(AccountingMvcController.PostIncomeOrExpense))!;
        Assert.Equal("accounting.income-expense", mvcPost.GetCustomAttributes<RequirePermissionAttribute>().Single().Arguments![0]);
        Assert.Equal(PermissionOperation.Add, mvcPost.GetCustomAttributes<RequirePermissionAttribute>().Single().Arguments![1]);
    }
}
