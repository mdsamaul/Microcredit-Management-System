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

public class AccountingPhase8Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "cf-user";
        public string? UserName { get; set; } = "cfuser";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private static async Task<(string ConnStr, Branch B1, Branch B2, ChartOfAccount Cash1010, ChartOfAccount Bank1020, ChartOfAccount Loan1030, ChartOfAccount Fix1510, ChartOfAccount Sav2010, ChartOfAccount Debt2510, ChartOfAccount Cap3010, ChartOfAccount Inc4010, ChartOfAccount Exp5010)> CreateIsolatedLocalDbAsync()
    {
        var dbName = $"GctlMmsDb_CfTest_{Guid.NewGuid():N}";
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
        var loan = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1030", NameEn = "Loan Portfolio Receivable", NameBn = "ঋণ", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true };
        var fix = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1510", NameEn = "Office Equipment", NameBn = "অফিস সরঞ্জাম", Category = AccountCategory.Asset, IsSystemAccount = false, IsActive = true };
        var sav = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "2010", NameEn = "Member Savings Liability", NameBn = "সঞ্চয় দায়", Category = AccountCategory.Liability, IsSystemAccount = true, IsActive = true };
        var debt = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "2510", NameEn = "Long-Term Bank Loan", NameBn = "দীর্ঘমেয়াদী ঋণ", Category = AccountCategory.Liability, IsSystemAccount = false, IsActive = true };
        var cap = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "3010", NameEn = "Institutional Capital", NameBn = "মূলধন", Category = AccountCategory.Equity, IsSystemAccount = true, IsActive = true };
        var inc = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Loan Interest Income", NameBn = "সুদ আয়", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true };
        var exp = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5010", NameEn = "Staff Salary Expense", NameBn = "বেতন ব্যয়", Category = AccountCategory.Expense, IsSystemAccount = true, IsActive = true };
        db.ChartOfAccounts.AddRange(cash, bank, loan, fix, sav, debt, cap, inc, exp);
        await db.SaveChangesAsync();

        return (isoConn, b1, b2, cash, bank, loan, fix, sav, debt, cap, inc, exp);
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
    public async Task CashFlow_OperatingInvestingFinancing_InternalTransferExclusion_DraftAndReversal_Work()
    {
        var (isoConn, b1, _, cash1010, bank1020, loan1030, fix1510, sav2010, debt2510, cap3010, inc4010, exp5010) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserName = "cf-maker", UserRole = AppRoles.Admin };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, ctx);
            var svc = new AccountingService(db, ctx);

            // Empty DB
            var emptyRes = await svc.GetCashFlowAsync(new CashFlowFilterRequest());
            Assert.True(emptyRes.Success);
            Assert.True(emptyRes.IsReconciled);
            Assert.Equal(0m, emptyRes.ClosingCashAndEquivalents);
            Assert.Empty(emptyRes.OperatingActivities);

            // IncludeZeroBalances = true lists all non-cash active accounts
            var zeroRes = await svc.GetCashFlowAsync(new CashFlowFilterRequest(IncludeZeroBalances: true));
            Assert.Equal(7, zeroRes.OperatingActivities.Count + zeroRes.InvestingActivities.Count + zeroRes.FinancingActivities.Count);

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

            // Internal transfer Cash -> Bank (200,000) on 2026-07-10 -> MUST NOT inflate Operating/Investing/Financing!
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.CV, new DateOnly(2026, 7, 10), "Cash deposit to bank", null,
                new List<VoucherLineInput> { new(bank1020.Id, 200_000m, 0m, "Dr Bank"), new(cash1010.Id, 0m, 200_000m, "Cr Cash") }))).Success);

            // Operating: Loan disbursement (-50,000), Interest income (+6,000), Member savings (+10,000), Salary (-4,000) -> Net Operating = -38,000
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.PV, new DateOnly(2026, 8, 1), "Loan disbursement", null,
                new List<VoucherLineInput> { new(loan1030.Id, 50_000m, 0m, "Dr Loan"), new(cash1010.Id, 0m, 50_000m, "Cr Cash") }))).Success);
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.RV, new DateOnly(2026, 8, 5), "Interest + Savings", null,
                new List<VoucherLineInput>
                {
                    new(cash1010.Id, 16_000m, 0m, "Dr Cash"),
                    new(inc4010.Id, 0m, 6_000m, "Cr Interest"),
                    new(sav2010.Id, 0m, 10_000m, "Cr Savings")
                }))).Success);
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.PV, new DateOnly(2026, 8, 10), "Salary", null,
                new List<VoucherLineInput> { new(exp5010.Id, 4_000m, 0m, "Dr Salary"), new(cash1010.Id, 0m, 4_000m, "Cr Cash") }))).Success);

            // Investing: Fixed asset purchase (-15,000)
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.PV, new DateOnly(2026, 8, 12), "Buy computer", null,
                new List<VoucherLineInput> { new(fix1510.Id, 15_000m, 0m, "Dr Equipment"), new(bank1020.Id, 0m, 15_000m, "Cr Bank") }))).Success);

            // Financing: Long-term borrowing (+100,000)
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.RV, new DateOnly(2026, 8, 15), "Term loan", null,
                new List<VoucherLineInput> { new(bank1020.Id, 100_000m, 0m, "Dr Bank"), new(debt2510.Id, 0m, 100_000m, "Cr Debt") }))).Success);

            // Draft voucher -> MUST be excluded
            Assert.True((await svc.SaveDraftVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.PV, new DateOnly(2026, 8, 18), "Draft", null,
                new List<VoucherLineInput> { new(exp5010.Id, 99_000m, 0m, "Dr"), new(cash1010.Id, 0m, 99_000m, "Cr") }))).Success);

            // Reversed voucher -> nets to 0
            var revTarget = await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.RV, new DateOnly(2026, 8, 20), "Mistake receipt", null,
                new List<VoucherLineInput> { new(cash1010.Id, 8_000m, 0m, "Dr"), new(inc4010.Id, 0m, 8_000m, "Cr") }));
            Assert.True(revTarget.Success);

            var checkerCtx = new StubTenantContext { UserName = "cf-checker", UserRole = AppRoles.Accountant };
            await using (var chkDb = new AppDbContext(opts, checkerCtx))
            {
                var chkSvc = new AccountingService(chkDb, checkerCtx);
                Assert.True((await chkSvc.ReverseVoucherAsync(revTarget.VoucherId!.Value, new ReverseVoucherRequest("Reversed"))).Success);
            }

            // Period 2026-08-01 .. 2026-12-31 (includes 2026-08-20 receipt AND its UtcNow reversal -> nets to 0!):
            // Opening (<= 2026-07-31, includes JV-2026-0001 + 200k internal transfer): Cash 300k, Bank 1,200k -> Opening Total = 1,500,000
            // Operating = -38,000; Investing = -15,000; Financing = +100,000 -> NetChange = +47,000
            // Closing = 1,500,000 + 47,000 = 1,547,000 (Cash 262,000 + Bank 1,285,000)
            var endOfYear = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
            var fullRes = await svc.GetCashFlowAsync(new CashFlowFilterRequest(
                FiscalYear: "ALL", FromDate: new DateOnly(2026, 8, 1), ToDate: endOfYear));
            Assert.True(fullRes.Success);
            Assert.True(fullRes.IsReconciled);
            Assert.Equal(0m, fullRes.ReconciliationDifference);
            Assert.Equal(300_000m, fullRes.OpeningCashInHand);
            Assert.Equal(1_200_000m, fullRes.OpeningCashAtBank);
            Assert.Equal(1_500_000m, fullRes.OpeningCashAndEquivalents);
            Assert.Equal(-38_000m, fullRes.NetCashFromOperating);
            Assert.Equal(-15_000m, fullRes.NetCashFromInvesting);
            Assert.Equal(100_000m, fullRes.NetCashFromFinancing);
            Assert.Equal(47_000m, fullRes.NetChangeInCash);
            Assert.Equal(262_000m, fullRes.ClosingCashInHand);
            Assert.Equal(1_285_000m, fullRes.ClosingCashAtBank);
            Assert.Equal(1_547_000m, fullRes.ClosingCashAndEquivalents);

            // Point-in-time August (before UtcNow reversal): includes 2026-08-20 +8,000 -> Operating = -30,000
            var augOnly = await svc.GetCashFlowAsync(new CashFlowFilterRequest(
                FiscalYear: "ALL", FromDate: new DateOnly(2026, 8, 1), ToDate: new DateOnly(2026, 8, 31)));
            Assert.True(augOnly.Success);
            Assert.True(augOnly.IsReconciled);
            Assert.Equal(-30_000m, augOnly.NetCashFromOperating);

            // Invalid FY and date range return 400
            Assert.Equal(400, (await svc.GetCashFlowAsync(new CashFlowFilterRequest(FiscalYear: "BAD"))).StatusCode);
            Assert.Equal(400, (await svc.GetCashFlowAsync(new CashFlowFilterRequest(
                FromDate: new DateOnly(2026, 9, 10), ToDate: new DateOnly(2026, 9, 1)))).StatusCode);
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task CashFlow_BranchTenantIsolation_And_UnclassifiableAccountFailClosed()
    {
        var (isoConn, b1, b2, cash1010, _, _, _, _, _, cap3010, _, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var adminCtx = new StubTenantContext { UserName = "cf-admin", UserRole = AppRoles.Admin };

            await using (var db = new AppDbContext(opts, adminCtx))
            {
                var svc = new AccountingService(db, adminCtx);

                Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                    b1.Id, VoucherType.JV, new DateOnly(2026, 8, 1), "BR-01 Cap", null,
                    new List<VoucherLineInput> { new(cash1010.Id, 5000m, 0m, "Dr"), new(cap3010.Id, 0m, 5000m, "Cr") }))).Success);
                Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                    b2.Id, VoucherType.JV, new DateOnly(2026, 8, 2), "BR-02 Cap", null,
                    new List<VoucherLineInput> { new(cash1010.Id, 3000m, 0m, "Dr"), new(cap3010.Id, 0m, 3000m, "Cr") }))).Success);

                var br2 = await svc.GetCashFlowAsync(new CashFlowFilterRequest(BranchId: b2.Id));
                Assert.True(br2.Success);
                Assert.Equal(3000m, br2.NetCashFromFinancing);
                Assert.Equal(3000m, br2.ClosingCashAndEquivalents);
            }

            // Branch-locked user (Cashier in BR-01) -> 403 on BR-02 across Service, MVC, API
            var lockedCtx = new StubTenantContext { UserName = "cf-br1", UserRole = AppRoles.Cashier, BranchId = b1.Id };
            await using (var db = new AppDbContext(opts, lockedCtx))
            {
                var svc = new AccountingService(db, lockedCtx);
                Assert.Equal(403, (await svc.GetCashFlowAsync(new CashFlowFilterRequest(BranchId: b2.Id))).StatusCode);

                var own = await svc.GetCashFlowAsync(new CashFlowFilterRequest());
                Assert.True(own.Success);
                Assert.Equal(5000m, own.ClosingCashAndEquivalents);

                var mvc = new AccountingMvcController(db, lockedCtx, svc);
                Assert.IsType<ForbidResult>(await mvc.Index(tab: "cash-flow", branchId: b2.Id));

                var api = new AccountingController(db, lockedCtx, svc);
                var apiRes = Assert.IsType<ObjectResult>(await api.GetCashFlow(b2.Id, null, null, null));
                Assert.Equal(403, apiRes.StatusCode);
            }

            // Tenant isolation -> missing 1010/1020 fails closed (400)
            var otherTenantCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserName = "other", UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, otherTenantCtx))
            {
                var svc = new AccountingService(db, otherTenantCtx);
                var noCoa = await svc.GetCashFlowAsync(new CashFlowFilterRequest());
                Assert.False(noCoa.Success);
                Assert.Equal(400, noCoa.StatusCode);
            }

            // Unclassifiable custom COA account (non-numeric code) with zero balance:
            // - Allowed when IncludeZeroBalances = false (existing valid accounts unaffected)
            // - Fails closed (400) when IncludeZeroBalances = true (no silent fallback category)
            // - Fails closed (400) when it has non-zero financial movement
            await using (var db = new AppDbContext(opts, adminCtx))
            {
                var customAcc = new ChartOfAccount
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    AccountCode = "CUSTOM-01",
                    NameEn = "Suspense Unclassified",
                    NameBn = "অবিন্যস্ত",
                    Category = AccountCategory.Asset,
                    IsActive = true
                };
                db.ChartOfAccounts.Add(customAcc);
                await db.SaveChangesAsync();

                var svc = new AccountingService(db, adminCtx);

                var withoutZero = await svc.GetCashFlowAsync(new CashFlowFilterRequest(IncludeZeroBalances: false));
                Assert.True(withoutZero.Success);
                Assert.Equal(8000m, withoutZero.NetCashFromFinancing);

                var withZero = await svc.GetCashFlowAsync(new CashFlowFilterRequest(IncludeZeroBalances: true));
                Assert.False(withZero.Success);
                Assert.Equal(400, withZero.StatusCode);

                Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                    b1.Id, VoucherType.PV, new DateOnly(2026, 8, 10), "Custom flow", null,
                    new List<VoucherLineInput> { new(customAcc.Id, 100m, 0m, "Dr"), new(cash1010.Id, 0m, 100m, "Cr") }))).Success);

                var withMovement = await svc.GetCashFlowAsync(new CashFlowFilterRequest(IncludeZeroBalances: false));
                Assert.False(withMovement.Success);
                Assert.Equal(400, withMovement.StatusCode);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task CashFlow_MultiCash_BankToBankTransfer_NonCashJv_DateBoundaries_And_NegativeCash()
    {
        var (isoConn, b1, _, cash1010, bank1020, _, _, sav2010, _, _, inc4010, exp5010) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserName = "cf-edge", UserRole = AppRoles.Admin };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, ctx);
            var svc = new AccountingService(db, ctx);

            // Opening on 2026-07-31: Cash 500, Bank 500
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.RV, new DateOnly(2026, 7, 31), "Pre-period receipt", null,
                new List<VoucherLineInput>
                {
                    new(cash1010.Id, 500m, 0m, "Dr Cash"),
                    new(bank1020.Id, 500m, 0m, "Dr Bank"),
                    new(inc4010.Id, 0m, 1000m, "Cr Income")
                }))).Success);

            // Exactly on FromDate (2026-08-01): split receipt into 1010 (+300) and 1020 (+700)
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.RV, new DateOnly(2026, 8, 1), "FromDate split receipt", null,
                new List<VoucherLineInput>
                {
                    new(cash1010.Id, 300m, 0m, "Dr Cash"),
                    new(bank1020.Id, 700m, 0m, "Dr Bank"),
                    new(inc4010.Id, 0m, 1000m, "Cr Income")
                }))).Success);

            // Bank-to-Bank internal transfer (1020 <-> 1020) -> excluded from cash flow
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.CV, new DateOnly(2026, 8, 10), "Bank-to-bank transfer", null,
                new List<VoucherLineInput>
                {
                    new(bank1020.Id, 400m, 0m, "Dr Dst Bank"),
                    new(bank1020.Id, 0m, 400m, "Cr Src Bank")
                }))).Success);

            // Pure non-cash JV (Dr 5010 / Cr 2010) -> excluded from cash flow
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.JV, new DateOnly(2026, 8, 12), "Accrual JV", null,
                new List<VoucherLineInput>
                {
                    new(exp5010.Id, 600m, 0m, "Dr Exp"),
                    new(sav2010.Id, 0m, 600m, "Cr Liability")
                }))).Success);

            // Exactly on ToDate (2026-08-31): large salary payment (-2500 from 1010) causing negative closing cash
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.PV, new DateOnly(2026, 8, 31), "ToDate salary payment", null,
                new List<VoucherLineInput>
                {
                    new(exp5010.Id, 2500m, 0m, "Dr Salary"),
                    new(cash1010.Id, 0m, 2500m, "Cr Cash")
                }))).Success);

            // Post-ToDate entry (2026-09-01) -> excluded from Aug window
            Assert.True((await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.RV, new DateOnly(2026, 9, 1), "After ToDate", null,
                new List<VoucherLineInput>
                {
                    new(cash1010.Id, 9000m, 0m, "Dr Cash"),
                    new(inc4010.Id, 0m, 9000m, "Cr Income")
                }))).Success);

            var res = await svc.GetCashFlowAsync(new CashFlowFilterRequest(
                FiscalYear: "ALL", FromDate: new DateOnly(2026, 8, 1), ToDate: new DateOnly(2026, 8, 31)));

            Assert.True(res.Success);
            Assert.True(res.IsReconciled);
            Assert.Equal(0m, res.ReconciliationDifference);
            Assert.Equal(500m, res.OpeningCashInHand);
            Assert.Equal(500m, res.OpeningCashAtBank);
            Assert.Equal(1000m, res.OpeningCashAndEquivalents);
            Assert.Equal(-1500m, res.NetCashFromOperating); // +1000 - 2500
            Assert.Equal(-1500m, res.NetChangeInCash);
            Assert.Equal(-1700m, res.ClosingCashInHand); // 500 + 300 - 2500
            Assert.Equal(1200m, res.ClosingCashAtBank); // 500 + 700
            Assert.Equal(-500m, res.ClosingCashAndEquivalents);
            Assert.DoesNotContain(res.OperatingActivities, x => x.AccountCode == "2010");
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }
}
