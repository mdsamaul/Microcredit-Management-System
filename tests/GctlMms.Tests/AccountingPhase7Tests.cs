using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Web.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GctlMms.Tests;

public class AccountingPhase7Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "bs-user";
        public string? UserName { get; set; } = "bsuser";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private static async Task<(string ConnStr, Branch B1, Branch B2, ChartOfAccount Cash1010, ChartOfAccount Bank1020, ChartOfAccount Sav2010, ChartOfAccount Cap3010, ChartOfAccount Ret3020, ChartOfAccount Inc4010, ChartOfAccount Exp5010)> CreateIsolatedLocalDbAsync()
    {
        var dbName = $"GctlMmsDb_BsTest_{Guid.NewGuid():N}";
        var isoConn = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;";
        var adminCtx = new StubTenantContext { UserRole = AppRoles.Admin };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
        await using var db = new AppDbContext(opts, adminCtx);
        await db.Database.EnsureCreatedAsync();

        db.Tenants.Add(new Tenant
        {
            Id = DbSeeder.DefaultTenantId,
            Code = "GCTL",
            NameEn = "GCTL Microcredit",
            NameBn = "জিসিটিএল",
            ShortName = "GCTL",
            FiscalYear = "FY 2026-27",
            IsActive = true
        });

        var b1 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-01", ShortCode = "DHK", NameEn = "Dhaka Branch", NameBn = "ঢাকা", IsActive = true };
        var b2 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-02", ShortCode = "CTG", NameEn = "Chattogram Branch", NameBn = "চট্টগ্রাম", IsActive = true };
        db.Branches.AddRange(b1, b2);

        var cash = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", NameBn = "নগদ", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true };
        var bank = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1020", NameEn = "Cash at Bank", NameBn = "ব্যাংক", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true };
        var sav = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "2010", NameEn = "Member Savings Liability", NameBn = "সঞ্চয় দায়", Category = AccountCategory.Liability, IsSystemAccount = true, IsActive = true };
        var cap = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "3010", NameEn = "Institutional Capital", NameBn = "মূলধন", Category = AccountCategory.Equity, IsSystemAccount = true, IsActive = true };
        var ret = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "3020", NameEn = "Retained Earnings", NameBn = "সংরক্ষিত আয়", Category = AccountCategory.Equity, IsSystemAccount = true, IsActive = true };
        var inc = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Loan Interest Income", NameBn = "সুদ আয়", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true };
        var exp = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5010", NameEn = "Staff Salary Expense", NameBn = "বেতন ব্যয়", Category = AccountCategory.Expense, IsSystemAccount = true, IsActive = true };
        db.ChartOfAccounts.AddRange(cash, bank, sav, cap, ret, inc, exp);
        await db.SaveChangesAsync();

        return (isoConn, b1, b2, cash, bank, sav, cap, ret, inc, exp);
    }

    private static async Task DropLocalDbAsync(string isoConn)
    {
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, new StubTenantContext());
            await db.Database.EnsureDeletedAsync();
        }
        catch { /* ignore cleanup failure */ }
    }

    [Fact]
    public async Task BalanceSheet_Classifications_Surplus_AsOfDate_Draft_Reversal_And_ContraWork()
    {
        var (isoConn, b1, _, cash1010, bank1020, sav2010, cap3010, ret3020, inc4010, exp5010) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserName = "bs-maker", UserRole = AppRoles.Admin };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, ctx);
            var svc = new AccountingService(db, ctx);

            // Empty Balance Sheet
            var emptyRes = await svc.GetBalanceSheetAsync(new BalanceSheetFilterRequest());
            Assert.True(emptyRes.Success);
            Assert.True(emptyRes.IsBalanced);
            Assert.Equal(0m, emptyRes.TotalAssets);
            Assert.Empty(emptyRes.Assets);

            // IncludeZeroBalances = true shows 2 Asset, 1 Liability, 2 Equity rows
            var zeroRes = await svc.GetBalanceSheetAsync(new BalanceSheetFilterRequest(IncludeZeroBalances: true));
            Assert.Equal(2, zeroRes.Assets.Count);
            Assert.Single(zeroRes.Liabilities);
            Assert.Equal(2, zeroRes.Equity.Count);

            // Historical JV-2026-0001 on 2026-07-01: 1010 Dr 500k, 1020 Dr 1M, 3010 Cr 1.5M
            db.Vouchers.Add(new Voucher
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = b1.Id,
                VoucherNo = "JV-2026-0001",
                VoucherType = VoucherType.JV,
                PostingDate = new DateOnly(2026, 7, 1),
                Narration = "Opening institutional capital & initial cash/bank balances",
                TotalDebit = 1_500_000m,
                TotalCredit = 1_500_000m,
                Status = VoucherStatus.Posted,
                PostedBy = "system",
                Lines = new List<VoucherLine>
                {
                    new() { TenantId = DbSeeder.DefaultTenantId, AccountId = cash1010.Id, Debit = 500_000m, Credit = 0m, Memo = "Opening Cash" },
                    new() { TenantId = DbSeeder.DefaultTenantId, AccountId = bank1020.Id, Debit = 1_000_000m, Credit = 0m, Memo = "Opening Bank" },
                    new() { TenantId = DbSeeder.DefaultTenantId, AccountId = cap3010.Id, Debit = 0m, Credit = 1_500_000m, Memo = "Capital" }
                }
            });
            await db.SaveChangesAsync();

            // Prior FY Retained Earnings entry on 2026-06-15: Cash Dr 25,000, Retained Earnings Cr 25,000
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.JV, new DateOnly(2026, 6, 15), "Prior closed retained earnings", null,
                new List<VoucherLineInput> { new(cash1010.Id, 25_000m, 0m, "Dr"), new(ret3020.Id, 0m, 25_000m, "Cr") }))).Success);

            // Savings deposit on 2026-08-10: Cash Dr 40,000, Member Savings Cr 40,000
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.RV, new DateOnly(2026, 8, 10), "Member savings", null,
                new List<VoucherLineInput> { new(cash1010.Id, 40_000m, 0m, "Dr"), new(sav2010.Id, 0m, 40_000m, "Cr") }))).Success);

            // Income on 2026-09-01: Cash Dr 12,000, Interest Income Cr 12,000
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.RV, new DateOnly(2026, 9, 1), "Interest earned", null,
                new List<VoucherLineInput> { new(cash1010.Id, 12_000m, 0m, "Dr"), new(inc4010.Id, 0m, 12_000m, "Cr") }))).Success);

            // Expense on 2026-09-15: Salary Dr 4,500, Cash Cr 4,500
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.PV, new DateOnly(2026, 9, 15), "Staff salary", null,
                new List<VoucherLineInput> { new(exp5010.Id, 4_500m, 0m, "Dr"), new(cash1010.Id, 0m, 4_500m, "Cr") }))).Success);

            // Draft voucher on 2026-09-20 -> MUST be excluded
            Assert.True((await svc.SaveDraftVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.PV, new DateOnly(2026, 9, 20), "Draft expense", null,
                new List<VoucherLineInput> { new(exp5010.Id, 50_000m, 0m, "Dr"), new(cash1010.Id, 0m, 50_000m, "Cr") }))).Success);

            // Reversed voucher on 2026-09-25 -> original + reversal net to 0
            var revTarget = await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.RV, new DateOnly(2026, 9, 25), "Error income", null,
                new List<VoucherLineInput> { new(cash1010.Id, 9_000m, 0m, "Dr"), new(inc4010.Id, 0m, 9_000m, "Cr") }));
            Assert.True(revTarget.Success);

            var checkerCtx = new StubTenantContext { UserName = "bs-checker", UserRole = AppRoles.Accountant };
            await using (var chkDb = new AppDbContext(opts, checkerCtx))
            {
                var chkSvc = new AccountingService(chkDb, checkerCtx);
                Assert.True((await chkSvc.ReverseVoucherAsync(revTarget.VoucherId!.Value, new ReverseVoucherRequest("Reversed mistake"))).Success);
            }

            // Full FY 2026-27 Balance Sheet:
            // Cash = 500k + 25k + 40k + 12k - 4.5k = 572,500; Bank = 1,000,000 -> TotalAssets = 1,572,500
            // Liabilities = 40,000
            // EquityBase = 1,500,000 (3010) + 25,000 (3020) = 1,525,000
            // NetSurplus = 12,000 - 4,500 = 7,500 -> TotalEquity = 1,532,500
            // TotalLiabilitiesAndEquity = 40,000 + 1,532,500 = 1,572,500 == TotalAssets!
            var fullBs = await svc.GetBalanceSheetAsync(new BalanceSheetFilterRequest(FiscalYear: "FY 2026-27"));
            Assert.True(fullBs.Success);
            Assert.True(fullBs.IsBalanced);
            Assert.Equal(0m, fullBs.ImbalanceAmount);
            Assert.Equal(1_572_500m, fullBs.TotalAssets);
            Assert.Equal(572_500m, fullBs.Assets.First(a => a.AccountCode == "1010").Balance);
            Assert.Equal(1_000_000m, fullBs.Assets.First(a => a.AccountCode == "1020").Balance);
            Assert.Equal(40_000m, fullBs.TotalLiabilities);
            Assert.Equal(1_525_000m, fullBs.TotalEquityBase);
            Assert.Equal(12_000m, fullBs.TotalIncome);
            Assert.Equal(4_500m, fullBs.TotalExpense);
            Assert.Equal(7_500m, fullBs.NetSurplus);
            Assert.Equal(1_532_500m, fullBs.TotalEquity);
            Assert.Equal(1_572_500m, fullBs.TotalLiabilitiesAndEquity);

            // As-of date 2026-09-05 (before 2026-09-15 expense): Surplus = 12,000, Assets = 1,577,000
            var asOfSep05 = await svc.GetBalanceSheetAsync(new BalanceSheetFilterRequest(AsOfDate: new DateOnly(2026, 9, 5)));
            Assert.True(asOfSep05.Success);
            Assert.True(asOfSep05.IsBalanced);
            Assert.Equal(1_577_000m, asOfSep05.TotalAssets);
            Assert.Equal(12_000m, asOfSep05.NetSurplus);
            Assert.Equal(1_577_000m, asOfSep05.TotalLiabilitiesAndEquity);

            // Prior FY 2025-26 boundary (<= 2026-06-30): only 2026-06-15 entry = 25,000
            var fy2526 = await svc.GetBalanceSheetAsync(new BalanceSheetFilterRequest(FiscalYear: "FY 2025-26"));
            Assert.True(fy2526.Success);
            Assert.True(fy2526.IsBalanced);
            Assert.Equal(25_000m, fy2526.TotalAssets);
            Assert.Equal(25_000m, fy2526.TotalEquity);

            // Invalid FiscalYear returns 400
            Assert.Equal(400, (await svc.GetBalanceSheetAsync(new BalanceSheetFilterRequest(FiscalYear: "INVALID"))).StatusCode);
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task BalanceSheet_BranchTenantIsolation_InvalidClassification_And_UnbalancedDetection()
    {
        var (isoConn, b1, b2, cash1010, _, _, cap3010, _, _, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var adminCtx = new StubTenantContext { UserName = "bs-admin", UserRole = AppRoles.Admin };

            await using (var db = new AppDbContext(opts, adminCtx))
            {
                var svc = new AccountingService(db, adminCtx);

                Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                    b1.Id, VoucherType.JV, new DateOnly(2026, 8, 1), "BR-01 Cap", null,
                    new List<VoucherLineInput> { new(cash1010.Id, 6000m, 0m, "Dr"), new(cap3010.Id, 0m, 6000m, "Cr") }))).Success);

                Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                    b2.Id, VoucherType.JV, new DateOnly(2026, 8, 2), "BR-02 Cap", null,
                    new List<VoucherLineInput> { new(cash1010.Id, 3500m, 0m, "Dr"), new(cap3010.Id, 0m, 3500m, "Cr") }))).Success);

                var br2 = await svc.GetBalanceSheetAsync(new BalanceSheetFilterRequest(BranchId: b2.Id));
                Assert.True(br2.Success);
                Assert.Equal(3500m, br2.TotalAssets);
            }

            // Branch-locked user (Cashier in BR-01) cannot view BR-02 (403 across Service, MVC, API)
            var lockedCtx = new StubTenantContext { UserName = "bs-br1", UserRole = AppRoles.Cashier, BranchId = b1.Id };
            await using (var db = new AppDbContext(opts, lockedCtx))
            {
                var svc = new AccountingService(db, lockedCtx);
                Assert.Equal(403, (await svc.GetBalanceSheetAsync(new BalanceSheetFilterRequest(BranchId: b2.Id))).StatusCode);

                var own = await svc.GetBalanceSheetAsync(new BalanceSheetFilterRequest());
                Assert.True(own.Success);
                Assert.Equal(6000m, own.TotalAssets);

                var mvc = new AccountingMvcController(db, lockedCtx, svc);
                Assert.IsType<ForbidResult>(await mvc.Index(tab: "balance-sheet", branchId: b2.Id));

                var api = new AccountingController(db, lockedCtx, svc);
                var apiRes = Assert.IsType<ObjectResult>(await api.GetBalanceSheet(b2.Id, null, null));
                Assert.Equal(403, apiRes.StatusCode);
            }

            // Tenant isolation -> missing COA fails closed (400)
            var otherTenantCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserName = "other", UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, otherTenantCtx))
            {
                var svc = new AccountingService(db, otherTenantCtx);
                var noCoa = await svc.GetBalanceSheetAsync(new BalanceSheetFilterRequest());
                Assert.False(noCoa.Success);
                Assert.Equal(400, noCoa.StatusCode);
            }

            // Unbalanced Balance Sheet detection
            await using (var db = new AppDbContext(opts, adminCtx))
            {
                db.Vouchers.Add(new Voucher
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    BranchId = b1.Id,
                    VoucherNo = "JV-2026-8888",
                    VoucherType = VoucherType.JV,
                    PostingDate = new DateOnly(2026, 8, 5),
                    Narration = "Corrupted single-sided entry",
                    TotalDebit = 750m,
                    TotalCredit = 0m,
                    Status = VoucherStatus.Posted,
                    PostedBy = "corrupt",
                    Lines = new List<VoucherLine>
                    {
                        new() { TenantId = DbSeeder.DefaultTenantId, AccountId = cash1010.Id, Debit = 750m, Credit = 0m, Memo = "Unbalanced" }
                    }
                });
                await db.SaveChangesAsync();

                var svc = new AccountingService(db, adminCtx);
                var unbal = await svc.GetBalanceSheetAsync(new BalanceSheetFilterRequest());
                Assert.True(unbal.Success);
                Assert.False(unbal.IsBalanced);
                Assert.Equal(750m, unbal.ImbalanceAmount);

                // Invalid/unknown AccountCategory fails closed (400)
                db.ChartOfAccounts.Add(new ChartOfAccount
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    AccountCode = "9999",
                    NameEn = "Unknown",
                    NameBn = "অজানা",
                    Category = (AccountCategory)99,
                    IsActive = true
                });
                await db.SaveChangesAsync();

                var invalidCat = await svc.GetBalanceSheetAsync(new BalanceSheetFilterRequest());
                Assert.False(invalidCat.Success);
                Assert.Equal(400, invalidCat.StatusCode);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }
}
