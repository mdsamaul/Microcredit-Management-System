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
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GctlMms.Tests;

public class CashBookPhase3Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "cb1";
        public string? UserName { get; set; } = "cb1";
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
        ChartOfAccount Income4010,
        ChartOfAccount Expense5010);

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var dbName = $"GctlMmsDb_CbP3_{Guid.NewGuid():N}";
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
        var a1020 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1020", NameEn = "Cash at Bank", NameBn = "ব্যাংকে নগদ", Category = AccountCategory.Asset, IsActive = true };
        var a1100 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1100", NameEn = "Loan Portfolio", NameBn = "ঋণ", Category = AccountCategory.Asset, IsActive = true };
        var a4010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Interest Income", NameBn = "সুদ আয়", Category = AccountCategory.Income, IsActive = true };
        var a5010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5010", NameEn = "Office Rent", NameBn = "ভাড়া", Category = AccountCategory.Expense, IsActive = true };
        db.ChartOfAccounts.AddRange(a1010, a1020, a1100, a4010, a5010);
        await db.SaveChangesAsync();

        return new Fixture(conn, b1, b2, a1010, a1020, a1100, a4010, a5010);
    }

    private static (CashBookService Cb, GeneralLedgerService Gl, VoucherService Vch, AccountingService Acc) CreateServices(AppDbContext db, ITenantContext ctx)
    {
        var core = new VoucherCoreService(db, ctx);
        var vch = new VoucherService(db, ctx, core);
        var gl = new GeneralLedgerService(db, ctx, vch);
        var cb = new CashBookService(db, ctx, vch);
        var acc = new AccountingService(db, ctx, vch, gl, cb);
        return (cb, gl, vch, acc);
    }

    [Fact]
    public async Task CashBook_Calculates_CashAndBank_Separation_Reversals_Filters_Pagination_And_ReconcilesWithGL()
    {
        var fx = await CreateFixtureAsync();
        var makerCtx = new StubTenantContext { UserName = "maker1", UserRole = AppRoles.Accountant };
        var checkerCtx = new StubTenantContext { UserName = "checker1", UserRole = AppRoles.Accountant };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            await using var makerDb = new AppDbContext(opts, makerCtx);
            var (cb, gl, vch, acc) = CreateServices(makerDb, makerCtx);

            // July 2026 opening: Cash Dr 1000, Bank Dr 2000
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 7, 10), "July cash", "REF-JC",
                new() { new(fx.Cash1010.Id, 1000m, 0m, null), new(fx.Income4010.Id, 0m, 1000m, null) }))).Success);
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 7, 12), "July bank", "REF-JB",
                new() { new(fx.Bank1020.Id, 2000m, 0m, null), new(fx.Income4010.Id, 0m, 2000m, null) }))).Success);

            // August 2026: 2 cash entries on same date + 1 bank payment + 1 non-cash/non-bank accrual + 1 draft
            var augCashRcpt = await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 5), "Aug cash receipt", "REF-CR",
                new() { new(fx.Cash1010.Id, 500m, 0m, null), new(fx.Income4010.Id, 0m, 500m, null) }));
            Assert.True(augCashRcpt.Success);

            var augCashPay = await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.PV, new DateOnly(2026, 8, 5), "Aug cash rent", "REF-CP",
                new() { new(fx.Expense5010.Id, 150m, 0m, null), new(fx.Cash1010.Id, 0m, 150m, null) }));
            Assert.True(augCashPay.Success);

            var augBankPay = await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.PV, new DateOnly(2026, 8, 8), "Aug bank rent", "REF-BP",
                new() { new(fx.Expense5010.Id, 400m, 0m, null), new(fx.Bank1020.Id, 0m, 400m, null) }));
            Assert.True(augBankPay.Success);

            // Non-cash/non-bank JV must be excluded from Cash Book
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.JV, new DateOnly(2026, 8, 9), "Non-cash accrual", "REF-NC",
                new() { new(fx.Loan1100.Id, 700m, 0m, null), new(fx.Income4010.Id, 0m, 700m, null) }))).Success);

            // Draft must be excluded
            Assert.True((await vch.SaveDraftVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 10), "Draft cash", "REF-DRF",
                new() { new(fx.Cash1010.Id, 999m, 0m, null), new(fx.Income4010.Id, 0m, 999m, null) }))).Success);

            // Posted cash receipt later reversed by checker
            var toRev = await vch.PostVoucherAsync(new CreateVoucherRequest(
                fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 15), "=SUM(1+1) Reversed cash", "REF-REV",
                new() { new(fx.Cash1010.Id, 300m, 0m, null), new(fx.Income4010.Id, 0m, 300m, null) }));
            Assert.True(toRev.Success);

            await using var checkerDb = new AppDbContext(opts, checkerCtx);
            var (_, _, checkerVch, _) = CreateServices(checkerDb, checkerCtx);
            Assert.True((await checkerVch.ReverseVoucherAsync(toRev.VoucherId!.Value, new ReverseVoucherRequest("Correction"))).Success);

            // 1. Non-cash/non-bank account 1100 cannot be selected in Cash Book
            var nonCashSel = await cb.GetModuleCashBookAsync(new CashBookQueryRequest(AccountCode: "1100"));
            Assert.False(nonCashSel.Success);
            Assert.Equal(400, nonCashSel.StatusCode);

            // 2. August 2026 Cash Book (1010): Opening=1000, Receipts=500+300=800, Payments=150, Closing=1650
            var augCash = await cb.GetModuleCashBookAsync(new CashBookQueryRequest(
                AccountCode: "1010", BranchId: fx.B1.Id, FiscalYear: "FY 2026-27", AccountingMonth: 8, Page: 1, PageSize: 2));
            Assert.True(augCash.Success);
            Assert.Equal(1000m, augCash.SelectedSummary.OpeningBalance);
            Assert.Equal(800m, augCash.SelectedSummary.TotalReceipts);
            Assert.Equal(150m, augCash.SelectedSummary.TotalPayments);
            Assert.Equal(1650m, augCash.SelectedSummary.ClosingBalance);
            Assert.Equal(3, augCash.TotalCount);
            Assert.Equal(2, augCash.TotalPages);
            Assert.Equal(2, augCash.Entries.Count);
            Assert.Equal(1350m, augCash.Entries.Last().RunningBalance); // 1000 + 500 - 150

            // Page 2 continuity + full-period totals remain unchanged
            var augCashP2 = await cb.GetModuleCashBookAsync(new CashBookQueryRequest(
                AccountCode: "1010", BranchId: fx.B1.Id, FiscalYear: "FY 2026-27", AccountingMonth: 8, Page: 2, PageSize: 2));
            Assert.Equal(800m, augCashP2.SelectedSummary.TotalReceipts);
            Assert.Equal(1650m, augCashP2.SelectedSummary.ClosingBalance);
            Assert.Single(augCashP2.Entries);
            Assert.Equal(1650m, augCashP2.Entries.Single().RunningBalance);

            // 3. Bank summary separation: Opening=2000, Payments=400, Closing=1600
            Assert.Equal(2000m, augCash.BankSummary.OpeningBalance);
            Assert.Equal(400m, augCash.BankSummary.TotalPayments);
            Assert.Equal(1600m, augCash.BankSummary.ClosingBalance);

            // 4. Reconciliation with General Ledger for Cash 1010 & Bank 1020 across full FY 2026-27
            var fyCash = await cb.GetModuleCashBookAsync(new CashBookQueryRequest(AccountCode: "1010", BranchId: fx.B1.Id, FiscalYear: "FY 2026-27"));
            var glCash = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(AccountCode: "1010", BranchId: fx.B1.Id, FiscalYear: "FY 2026-27"));
            Assert.Equal(glCash.Core.ClosingBalance, fyCash.SelectedSummary.ClosingBalance);
            Assert.Equal(1350m, fyCash.SelectedSummary.ClosingBalance); // 1650 - 300 reversal JV

            var fyBank = await cb.GetModuleCashBookAsync(new CashBookQueryRequest(AccountCode: "1020", BranchId: fx.B1.Id, FiscalYear: "FY 2026-27"));
            var glBank = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(AccountCode: "1020", BranchId: fx.B1.Id, FiscalYear: "FY 2026-27"));
            Assert.Equal(glBank.Core.ClosingBalance, fyBank.SelectedSummary.ClosingBalance);
            Assert.Equal(1600m, fyBank.SelectedSummary.ClosingBalance);

            // 5. Direction, VoucherType, ReferenceNo filters & legacy GetCashBookAsync
            var rcptOnly = await cb.GetModuleCashBookAsync(new CashBookQueryRequest(
                AccountCode: "1010", FiscalYear: "FY 2026-27", Direction: CashBookDirectionFilter.Receipt, VoucherType: VoucherType.RV, ReferenceNo: "REF-CR"));
            Assert.Single(rcptOnly.Entries);
            Assert.Equal(500m, rcptOnly.SelectedSummary.TotalReceipts);

            var legacyCb = await acc.GetCashBookAsync(new CashBookFilterRequest(fx.B1.Id, new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 31)));
            Assert.True(legacyCb.Success);
            Assert.Equal(1000m, legacyCb.OpeningBalance);
            Assert.Equal(1650m, legacyCb.ClosingBalance);

            // 6. Cross-branch & cross-tenant isolation
            var b2MgrCtx = new StubTenantContext { UserName = "mgr2", UserRole = AppRoles.Manager, BranchId = fx.B2.Id };
            await using var b2Db = new AppDbContext(opts, b2MgrCtx);
            var (b2Cb, _, _, _) = CreateServices(b2Db, b2MgrCtx);
            var crossBranch = await b2Cb.GetModuleCashBookAsync(new CashBookQueryRequest(BranchId: fx.B1.Id));
            Assert.False(crossBranch.Success);
            Assert.Equal(403, crossBranch.StatusCode);
            Assert.Null(await b2Cb.GetVoucherDrilldownAsync(augCashRcpt.VoucherId!.Value));

            var otherTenantCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserName = "other", UserRole = AppRoles.Admin };
            await using var otherDb = new AppDbContext(opts, otherTenantCtx);
            var (otherCb, _, _, _) = CreateServices(otherDb, otherTenantCtx);
            var otherRes = await otherCb.GetModuleCashBookAsync(new CashBookQueryRequest());
            Assert.False(otherRes.Success);
            Assert.Empty(otherRes.Entries);
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, makerCtx);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task CashBook_ExportCsv_ExportsAllRowsBeyond200_And_EscapesFormulaInjection()
    {
        var fx = await CreateFixtureAsync();
        var ctx = new StubTenantContext { UserName = "acc1", UserRole = AppRoles.Accountant };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            await using var db = new AppDbContext(opts, ctx);
            var v = new Voucher
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = fx.B1.Id,
                VoucherNo = "RV-2026-BULK",
                VoucherType = VoucherType.RV,
                PostingDate = new DateOnly(2026, 8, 1),
                Narration = "=CMD('calc')",
                TotalDebit = 205m,
                TotalCredit = 205m,
                Status = VoucherStatus.Posted,
                PostedBy = "acc1",
                Lines = Enumerable.Range(1, 205).Select(_ => new VoucherLine
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    AccountId = fx.Cash1010.Id,
                    Debit = 1m,
                    Credit = 0m,
                    Memo = "=1+1"
                }).Concat(new[]
                {
                    new VoucherLine
                    {
                        TenantId = DbSeeder.DefaultTenantId,
                        AccountId = fx.Income4010.Id,
                        Debit = 0m,
                        Credit = 205m,
                        Memo = "Income"
                    }
                }).ToList()
            };
            db.Vouchers.Add(v);
            await db.SaveChangesAsync();

            var (cb, _, _, _) = CreateServices(db, ctx);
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

            var ctrl = new CashBookController(cb, new PermissionService(db, ctx))
            {
                ControllerContext = new ControllerContext { HttpContext = http }
            };

            var fileRes = Assert.IsType<FileContentResult>(await ctrl.ExportCsv(code: "1010", fiscalYear: "FY 2026-27"));
            var csv = Encoding.UTF8.GetString(fileRes.FileContents);
            var lines = csv.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(208, lines.Length); // header + opening + 205 entries + closing
            Assert.Contains("'=1+1", csv);
            Assert.Contains("205.00", lines.Last());
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, ctx);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public void CashBookController_And_LegacyApi_Enforce_Permissions_And_Roles()
    {
        var idx = typeof(CashBookController).GetMethod(nameof(CashBookController.Index))!;
        var idxPerm = idx.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.cashbook", idxPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.View, idxPerm.Arguments[1]);

        var exp = typeof(CashBookController).GetMethod(nameof(CashBookController.ExportCsv))!;
        var expPerm = exp.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.cashbook", expPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.View, expPerm.Arguments[1]);

        var drill = typeof(CashBookController).GetMethod(nameof(CashBookController.VoucherDetails))!;
        var drillAuth = drill.GetCustomAttribute<AuthorizeAttribute>()!;
        Assert.DoesNotContain(AppRoles.Cashier, drillAuth.Roles ?? string.Empty);
        var drillPerm = drill.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.vouchers", drillPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.View, drillPerm.Arguments[1]);

        var apiCb = typeof(AccountingController).GetMethod(nameof(AccountingController.GetCashBook))!;
        var apiPerm = apiCb.GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("accounting.cashbook", apiPerm.Arguments![0]);
        Assert.Equal(PermissionOperation.View, apiPerm.Arguments[1]);
    }

    [Fact]
    public async Task CashBook_CoaClassification_RejectsUnmappedRangeAccounts_And_SupportsExplicitBankAndCashMappings()
    {
        var fx = await CreateFixtureAsync();
        var ctx = new StubTenantContext { UserName = "acc1", UserRole = AppRoles.Accountant };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            await using var db = new AppDbContext(opts, ctx);

            // Add accounts inside 1010..1019 and 1020..1029 that are NOT Cash/Bank, plus custom mapped/inactive accounts
            var staffAdv1015 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1015", NameEn = "Staff Advances", NameBn = "অগ্রিম", Category = AccountCategory.Asset, IsActive = true };
            var fdr1025 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1025", NameEn = "Fixed Deposit / FDR", NameBn = "এফডিআর", Category = AccountCategory.Asset, IsActive = true };
            var customBank1080 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1080", NameEn = "BRAC Bank Escrow", NameBn = "ব্র্যাক ব্যাংক", Category = AccountCategory.Asset, IsActive = true };
            var inactiveBankCoa1085 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1085", NameEn = "Closed Bank COA", NameBn = "বন্ধ", Category = AccountCategory.Asset, IsActive = false };
            var inactiveMapTarget1090 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1090", NameEn = "Unlinked Bank COA", NameBn = "আনলিংকড", Category = AccountCategory.Asset, IsActive = true };
            db.ChartOfAccounts.AddRange(staffAdv1015, fdr1025, customBank1080, inactiveBankCoa1085, inactiveMapTarget1090);

            // Multiple active BankAccounts pointing to 1020, 1 active pointing to 1080, 1 inactive pointing to 1090
            db.BankAccounts.AddRange(
                new BankAccount { TenantId = DbSeeder.DefaultTenantId, BranchId = fx.B1.Id, ChartOfAccountId = fx.Bank1020.Id, Code = "BNK-01", BankName = "Sonali Bank", AccountNo = "001", IsVerified = true, IsActive = true },
                new BankAccount { TenantId = DbSeeder.DefaultTenantId, BranchId = fx.B1.Id, ChartOfAccountId = fx.Bank1020.Id, Code = "BNK-02", BankName = "DBBL", AccountNo = "002", IsVerified = true, IsActive = true },
                new BankAccount { TenantId = DbSeeder.DefaultTenantId, BranchId = fx.B1.Id, ChartOfAccountId = customBank1080.Id, Code = "BNK-03", BankName = "BRAC Bank", AccountNo = "003", IsVerified = true, IsActive = true },
                new BankAccount { TenantId = DbSeeder.DefaultTenantId, BranchId = fx.B1.Id, ChartOfAccountId = inactiveMapTarget1090.Id, Code = "BNK-04", BankName = "Inactive Bank", AccountNo = "004", IsVerified = true, IsActive = false });
            await db.SaveChangesAsync();

            var (cb, gl, vch, _) = CreateServices(db, ctx);

            // Post movements to 1010, 1015, 1020, 1025, 1080, 1090, 1100
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 1), "Cash 1010", null,
                new() { new(fx.Cash1010.Id, 100m, 0m, null), new(fx.Income4010.Id, 0m, 100m, null) }))).Success);
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(fx.B1.Id, VoucherType.JV, new DateOnly(2026, 8, 2), "Staff adv 1015", null,
                new() { new(staffAdv1015.Id, 500m, 0m, null), new(fx.Income4010.Id, 0m, 500m, null) }))).Success);
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 3), "Bank 1020", null,
                new() { new(fx.Bank1020.Id, 250m, 0m, null), new(fx.Income4010.Id, 0m, 250m, null) }))).Success);
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(fx.B1.Id, VoucherType.JV, new DateOnly(2026, 8, 4), "FDR 1025", null,
                new() { new(fdr1025.Id, 800m, 0m, null), new(fx.Income4010.Id, 0m, 800m, null) }))).Success);
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(fx.B1.Id, VoucherType.RV, new DateOnly(2026, 8, 5), "Custom bank 1080", null,
                new() { new(customBank1080.Id, 350m, 0m, null), new(fx.Income4010.Id, 0m, 350m, null) }))).Success);
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(fx.B1.Id, VoucherType.JV, new DateOnly(2026, 8, 6), "Inactive bank map 1090", null,
                new() { new(inactiveMapTarget1090.Id, 600m, 0m, null), new(fx.Income4010.Id, 0m, 600m, null) }))).Success);
            Assert.True((await vch.PostVoucherAsync(new CreateVoucherRequest(fx.B1.Id, VoucherType.JV, new DateOnly(2026, 8, 7), "Loan 1100", null,
                new() { new(fx.Loan1100.Id, 900m, 0m, null), new(fx.Income4010.Id, 0m, 900m, null) }))).Success);

            var allRes = await cb.GetModuleCashBookAsync(new CashBookQueryRequest(Scope: "ALL", FiscalYear: "FY 2026-27"));
            Assert.True(allRes.Success);

            // Included: 1010 (Cash), 1020 (Bank, deduplicated across 2 BankAccounts), 1080 (custom mapped active Bank)
            var codes = allRes.Accounts.Select(a => a.AccountCode).OrderBy(c => c).ToList();
            Assert.Equal(new[] { "1010", "1020", "1080" }, codes);
            Assert.Equal(100m, allRes.CashSummary.ClosingBalance);
            Assert.Equal(600m, allRes.BankSummary.ClosingBalance); // 250 (1020, not 500) + 350 (1080)
            Assert.Equal(700m, allRes.SelectedSummary.ClosingBalance); // 100 + 600, no 1015/1025/1090/1100

            // 1015, 1025, 1085 (inactive COA), 1090 (inactive BankAccount), 1100 all rejected when explicitly queried
            foreach (var badCode in new[] { "1015", "1025", "1085", "1090", "1100" })
            {
                var bad = await cb.GetModuleCashBookAsync(new CashBookQueryRequest(AccountCode: badCode, FiscalYear: "FY 2026-27"));
                Assert.False(bad.Success);
                Assert.Equal(400, bad.StatusCode);
            }

            // Reconcile 1080 custom bank with GL
            var cb1080 = await cb.GetModuleCashBookAsync(new CashBookQueryRequest(AccountCode: "1080", FiscalYear: "FY 2026-27"));
            var gl1080 = await gl.GetModuleLedgerAsync(new GeneralLedgerQueryRequest(AccountCode: "1080", FiscalYear: "FY 2026-27"));
            Assert.Equal(gl1080.Core.ClosingBalance, cb1080.SelectedSummary.ClosingBalance);
            Assert.Equal(350m, cb1080.SelectedSummary.ClosingBalance);
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, ctx);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }
}
