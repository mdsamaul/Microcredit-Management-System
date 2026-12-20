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

public class AccountingPhase6Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "tb-user";
        public string? UserName { get; set; } = "tbuser";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private static async Task<(string ConnStr, Branch B1, Branch B2, ChartOfAccount Cash1010, ChartOfAccount Bank1020, ChartOfAccount Cap3010, ChartOfAccount Inc4010, ChartOfAccount Exp5010)> CreateIsolatedLocalDbAsync()
    {
        var dbName = $"GctlMmsDb_TbTest_{Guid.NewGuid():N}";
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
        var cap = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "3010", NameEn = "Institutional Capital", NameBn = "মূলধন", Category = AccountCategory.Equity, IsSystemAccount = true, IsActive = true };
        var inc = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Loan Interest Income", NameBn = "সুদ আয়", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true };
        var exp = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5010", NameEn = "Staff Salary Expense", NameBn = "বেতন ব্যয়", Category = AccountCategory.Expense, IsSystemAccount = true, IsActive = true };
        db.ChartOfAccounts.AddRange(cash, bank, cap, inc, exp);
        await db.SaveChangesAsync();

        return (isoConn, b1, b2, cash, bank, cap, inc, exp);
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
    public async Task TrialBalance_OpeningPeriodClosing_FiscalYear_DraftAndReversal_WorkAccurately()
    {
        var (isoConn, b1, _, cash1010, bank1020, cap3010, inc4010, exp5010) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserName = "tb-maker", UserRole = AppRoles.Admin };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, ctx);
            var svc = new AccountingService(db, ctx);

            // Empty ledger initially
            var emptyRes = await svc.GetTrialBalanceAsync(new TrialBalanceFilterRequest());
            Assert.True(emptyRes.Success);
            Assert.True(emptyRes.IsBalanced);
            Assert.Empty(emptyRes.Rows);
            Assert.Equal(0m, emptyRes.TotalClosingDebit);

            // IncludeZeroBalances = true shows all active accounts
            var zeroRes = await svc.GetTrialBalanceAsync(new TrialBalanceFilterRequest(IncludeZeroBalances: true));
            Assert.Equal(5, zeroRes.Rows.Count);

            // Historical opening entry JV-2026-0001 on 2026-07-01 (FY 2026-27 start): ৳1,000,000 on 1020
            db.Vouchers.Add(new Voucher
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = b1.Id,
                VoucherNo = "JV-2026-0001",
                VoucherType = VoucherType.JV,
                PostingDate = new DateOnly(2026, 7, 1),
                Narration = "Opening institutional capital & bank balance",
                TotalDebit = 1_000_000m,
                TotalCredit = 1_000_000m,
                Status = VoucherStatus.Posted,
                PostedBy = "system",
                Lines = new List<VoucherLine>
                {
                    new() { TenantId = DbSeeder.DefaultTenantId, AccountId = bank1020.Id, Debit = 1_000_000m, Credit = 0m, Memo = "Opening Cash at Bank" },
                    new() { TenantId = DbSeeder.DefaultTenantId, AccountId = cap3010.Id, Debit = 0m, Credit = 1_000_000m, Memo = "Institutional Capital" }
                }
            });
            await db.SaveChangesAsync();

            // Prior FY (FY 2025-26) voucher on 2026-05-15: Cash Dr 5000, Income Cr 5000
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.RV, new DateOnly(2026, 5, 15), "Prior FY Interest", null,
                new List<VoucherLineInput> { new(cash1010.Id, 5000m, 0m, "Dr"), new(inc4010.Id, 0m, 5000m, "Cr") }))).Success);

            // Current FY (FY 2026-27) voucher on 2026-10-10: Expense Dr 2000, Cash Cr 2000
            var expPost = await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.PV, new DateOnly(2026, 10, 10), "Salary Oct", null,
                new List<VoucherLineInput> { new(exp5010.Id, 2000m, 0m, "Dr"), new(cash1010.Id, 0m, 2000m, "Cr") }));
            Assert.True(expPost.Success);

            // Draft voucher on 2026-10-15 -> MUST be excluded
            Assert.True((await svc.SaveDraftVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.PV, new DateOnly(2026, 10, 15), "Draft Expense", null,
                new List<VoucherLineInput> { new(exp5010.Id, 9999m, 0m, "Dr"), new(cash1010.Id, 0m, 9999m, "Cr") }))).Success);

            // Reversed voucher on 2026-10-20 -> original + reversal net to 0
            var revTarget = await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.RV, new DateOnly(2026, 10, 20), "Mistake income", null,
                new List<VoucherLineInput> { new(cash1010.Id, 3000m, 0m, "Dr"), new(inc4010.Id, 0m, 3000m, "Cr") }));
            Assert.True(revTarget.Success);

            var checkerCtx = new StubTenantContext { UserName = "tb-checker", UserRole = AppRoles.Accountant };
            await using (var chkDb = new AppDbContext(opts, checkerCtx))
            {
                var chkSvc = new AccountingService(chkDb, checkerCtx);
                Assert.True((await chkSvc.ReverseVoucherAsync(revTarget.VoucherId!.Value, new ReverseVoucherRequest("Entered in error"))).Success);
            }

            // Default FY 2026-27 view (2026-07-01 .. 2027-06-30):
            // Opening (< 2026-07-01): Cash 5000 Dr, Income 5000 Cr
            // Period (2026-07-01..2027-06-30): Bank 1,000,000 Dr, Cap 1,000,000 Cr, Exp 2000 Dr, Cash +3000 Dr / -5000 Cr (net -2000 -> Closing Cash 3000 Dr)
            var fy2627 = await svc.GetTrialBalanceAsync(new TrialBalanceFilterRequest(FiscalYear: "FY 2026-27"));
            Assert.True(fy2627.Success);
            Assert.True(fy2627.IsBalanced);
            Assert.Equal(5000m, fy2627.TotalOpeningDebit);
            Assert.Equal(5000m, fy2627.TotalOpeningCredit);
            Assert.Equal(1_005_000m, fy2627.TotalClosingDebit);
            Assert.Equal(1_005_000m, fy2627.TotalClosingCredit);

            var bankRow = fy2627.Rows.First(r => r.AccountCode == "1020");
            Assert.Equal(0m, bankRow.OpeningDebit);
            Assert.Equal(1_000_000m, bankRow.PeriodDebit);
            Assert.Equal(1_000_000m, bankRow.ClosingDebit);

            var cashRow = fy2627.Rows.First(r => r.AccountCode == "1010");
            Assert.Equal(5000m, cashRow.OpeningDebit);
            Assert.Equal(3000m, cashRow.ClosingDebit);

            // Period filter starting 2026-08-01 moves JV-2026-0001 into Opening without double counting!
            var augPeriod = await svc.GetTrialBalanceAsync(new TrialBalanceFilterRequest(
                FiscalYear: "ALL", FromDate: new DateOnly(2026, 8, 1), ToDate: new DateOnly(2026, 12, 31)));
            Assert.True(augPeriod.Success);
            Assert.True(augPeriod.IsBalanced);
            Assert.Equal(1_005_000m, augPeriod.TotalOpeningDebit);
            Assert.Equal(1_005_000m, augPeriod.TotalOpeningCredit);
            Assert.Equal(1_005_000m, augPeriod.TotalClosingDebit);
            Assert.Equal(1_005_000m, augPeriod.TotalClosingCredit);

            var bankAug = augPeriod.Rows.First(r => r.AccountCode == "1020");
            Assert.Equal(1_000_000m, bankAug.OpeningDebit);
            Assert.Equal(0m, bankAug.PeriodDebit);
            Assert.Equal(1_000_000m, bankAug.ClosingDebit);

            // Prior FY 2025-26 excludes 2026-07-01+ entries
            var fy2526 = await svc.GetTrialBalanceAsync(new TrialBalanceFilterRequest(FiscalYear: "FY 2025-26"));
            Assert.True(fy2526.Success);
            Assert.True(fy2526.IsBalanced);
            Assert.Equal(5000m, fy2526.TotalClosingDebit);
            Assert.DoesNotContain(fy2526.Rows, r => r.AccountCode == "1020");

            // Validation errors: invalid FY, FromDate > ToDate
            Assert.Equal(400, (await svc.GetTrialBalanceAsync(new TrialBalanceFilterRequest(FiscalYear: "BAD-FY"))).StatusCode);
            Assert.Equal(400, (await svc.GetTrialBalanceAsync(new TrialBalanceFilterRequest(
                FromDate: new DateOnly(2026, 12, 10), ToDate: new DateOnly(2026, 12, 1)))).StatusCode);
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task TrialBalance_BranchIsolation_TenantIsolation_UnbalancedDetection_And_MissingCoa()
    {
        var (isoConn, b1, b2, cash1010, _, cap3010, _, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var adminCtx = new StubTenantContext { UserName = "tb-admin", UserRole = AppRoles.Admin };

            await using (var db = new AppDbContext(opts, adminCtx))
            {
                var svc = new AccountingService(db, adminCtx);

                // Post 4000 in BR-01 and 2500 in BR-02
                Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                    b1.Id, VoucherType.JV, new DateOnly(2026, 9, 1), "BR-01 Cap", null,
                    new List<VoucherLineInput> { new(cash1010.Id, 4000m, 0m, "Dr"), new(cap3010.Id, 0m, 4000m, "Cr") }))).Success);

                Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                    b2.Id, VoucherType.JV, new DateOnly(2026, 9, 2), "BR-02 Cap", null,
                    new List<VoucherLineInput> { new(cash1010.Id, 2500m, 0m, "Dr"), new(cap3010.Id, 0m, 2500m, "Cr") }))).Success);

                // Branch-filtered Admin view
                var br2Res = await svc.GetTrialBalanceAsync(new TrialBalanceFilterRequest(BranchId: b2.Id));
                Assert.True(br2Res.Success);
                Assert.Equal(2500m, br2Res.TotalClosingDebit);
            }

            // Branch-locked user for BR-01 cannot query BR-02 (403 across Service, MVC, API)
            var lockedCtx = new StubTenantContext { UserName = "tb-br1", UserRole = AppRoles.Cashier, BranchId = b1.Id };
            await using (var db = new AppDbContext(opts, lockedCtx))
            {
                var svc = new AccountingService(db, lockedCtx);
                var denied = await svc.GetTrialBalanceAsync(new TrialBalanceFilterRequest(BranchId: b2.Id));
                Assert.False(denied.Success);
                Assert.Equal(403, denied.StatusCode);

                var own = await svc.GetTrialBalanceAsync(new TrialBalanceFilterRequest());
                Assert.True(own.Success);
                Assert.Equal(4000m, own.TotalClosingDebit);

                var mvc = new AccountingMvcController(db, lockedCtx, svc);
                Assert.IsType<ForbidResult>(await mvc.Index(tab: "trial-balance", branchId: b2.Id));

                var api = new AccountingController(db, lockedCtx, svc);
                var apiRes = Assert.IsType<ObjectResult>(await api.GetTrialBalance(b2.Id, null, null, null));
                Assert.Equal(403, apiRes.StatusCode);
            }

            // Tenant isolation: second tenant sees none of DefaultTenant's data and fails closed if no active COA
            var otherTenantCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserName = "other", UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, otherTenantCtx))
            {
                var svc = new AccountingService(db, otherTenantCtx);
                var noCoa = await svc.GetTrialBalanceAsync(new TrialBalanceFilterRequest());
                Assert.False(noCoa.Success);
                Assert.Equal(400, noCoa.StatusCode);
            }

            // Unbalanced Trial Balance detection (simulated corrupted single-sided posting)
            await using (var db = new AppDbContext(opts, adminCtx))
            {
                db.Vouchers.Add(new Voucher
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    BranchId = b1.Id,
                    VoucherNo = "JV-2026-9999",
                    VoucherType = VoucherType.JV,
                    PostingDate = new DateOnly(2026, 9, 5),
                    Narration = "Corrupted unbalanced entry",
                    TotalDebit = 500m,
                    TotalCredit = 0m,
                    Status = VoucherStatus.Posted,
                    PostedBy = "corrupt",
                    Lines = new List<VoucherLine>
                    {
                        new() { TenantId = DbSeeder.DefaultTenantId, AccountId = cash1010.Id, Debit = 500m, Credit = 0m, Memo = "Unbalanced" }
                    }
                });
                await db.SaveChangesAsync();

                var svc = new AccountingService(db, adminCtx);
                var unbal = await svc.GetTrialBalanceAsync(new TrialBalanceFilterRequest());
                Assert.True(unbal.Success);
                Assert.False(unbal.IsBalanced);
                Assert.Equal(500m, unbal.ImbalanceAmount);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }
}
