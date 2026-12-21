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

public class AccountingPhase4Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "ie-user";
        public string? UserName { get; set; } = "ieuser";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private static async Task<(string ConnStr, Branch B1, Branch B2, ChartOfAccount Cash1010, ChartOfAccount Bank1020, ChartOfAccount Inc4010, ChartOfAccount Inc4020, ChartOfAccount Exp5010, ChartOfAccount ExpInactive)> CreateIsolatedLocalDbAsync()
    {
        var dbName = $"GctlMmsDb_IeTest_{Guid.NewGuid():N}";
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
            CashGlAccountCode = "1010",
            IsActive = true
        });

        var b1 = new Branch
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchCode = "BR-01",
            ShortCode = "DHK",
            NameEn = "Dhaka Branch",
            NameBn = "ঢাকা শাখা",
            IsActive = true
        };
        var b2 = new Branch
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchCode = "BR-02",
            ShortCode = "CTG",
            NameEn = "Chattogram Branch",
            NameBn = "চট্টগ্রাম শাখা",
            IsActive = true
        };
        db.Branches.AddRange(b1, b2);

        var cash = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", NameBn = "নগদ", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true };
        var bank = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1020", NameEn = "Cash at Bank", NameBn = "ব্যাংক", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true };
        var inc1 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Service Charge Income", NameBn = "সার্ভিস চার্জ", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true };
        var inc2 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4020", NameEn = "Processing Fee Income", NameBn = "ফি আয়", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true };
        var exp1 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5010", NameEn = "Office Rent", NameBn = "অফিস ভাড়া", Category = AccountCategory.Expense, IsSystemAccount = false, IsActive = true };
        var expInact = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5099", NameEn = "Inactive Expense", NameBn = "নিষ্ক্রিয়", Category = AccountCategory.Expense, IsSystemAccount = false, IsActive = false };

        db.ChartOfAccounts.AddRange(cash, bank, inc1, inc2, exp1, expInact);
        db.BankAccounts.AddRange(
            new BankAccount { TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, ChartOfAccountId = bank.Id, Code = "BNK-01", BankName = "Main Bank", AccountNo = "0001", BranchSub = "Dhaka", IsVerified = true, IsActive = true },
            new BankAccount { TenantId = DbSeeder.DefaultTenantId, BranchId = b2.Id, ChartOfAccountId = bank.Id, Code = "BNK-02", BankName = "CTG Bank", AccountNo = "0002", BranchSub = "Chattogram", IsVerified = true, IsActive = true });
        await db.SaveChangesAsync();

        return (isoConn, b1, b2, cash, bank, inc1, inc2, exp1, expInact);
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
    public async Task IncomeExpense_PostValidation_BalancedDoubleEntry_And_CashBookGlConsistency()
    {
        var (isoConn, b1, _, cash, bank, inc1, _, exp1, expInactive) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserName = "ie-poster", UserRole = AppRoles.Accountant };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, ctx);
            var svc = new AccountingService(db, ctx);

            // Invalid entry type, zero/negative amount, wrong category, inactive account
            Assert.Equal(400, (await svc.PostIncomeExpenseAsync(new PostIncomeExpenseRequest("Other", b1.Id, inc1.Id, cash.Id, 100m, "Bad type"))).StatusCode);
            Assert.Equal(400, (await svc.PostIncomeExpenseAsync(new PostIncomeExpenseRequest("Income", b1.Id, inc1.Id, cash.Id, 0m, "Zero"))).StatusCode);
            Assert.Equal(400, (await svc.PostIncomeExpenseAsync(new PostIncomeExpenseRequest("Income", b1.Id, inc1.Id, cash.Id, -50m, "Negative"))).StatusCode);
            Assert.Equal(400, (await svc.PostIncomeExpenseAsync(new PostIncomeExpenseRequest("Income", b1.Id, exp1.Id, cash.Id, 100m, "Wrong category"))).StatusCode);
            Assert.Equal(400, (await svc.PostIncomeExpenseAsync(new PostIncomeExpenseRequest("Expense", b1.Id, expInactive.Id, cash.Id, 100m, "Inactive"))).StatusCode);

            // Valid Income (Dr 1010 Cash, Cr 4010 Income)
            var incRes = await svc.PostIncomeExpenseAsync(new PostIncomeExpenseRequest(
                "Income", b1.Id, inc1.Id, cash.Id, 2500m, "Admission fee", new DateOnly(2026, 12, 18), "IE-REF-1"));
            Assert.True(incRes.Success);
            Assert.StartsWith("RV-", incRes.VoucherNo);

            // Duplicate ReferenceNo rejected (409)
            var dupRes = await svc.PostIncomeExpenseAsync(new PostIncomeExpenseRequest(
                "Income", b1.Id, inc1.Id, cash.Id, 100m, "Dup ref", new DateOnly(2026, 12, 18), "IE-REF-1"));
            Assert.False(dupRes.Success);
            Assert.Equal(409, dupRes.StatusCode);

            // Valid Expense (Dr 5010 Expense, Cr 1020 Bank)
            var expRes = await svc.PostIncomeExpenseAsync(new PostIncomeExpenseRequest(
                "Expense", b1.Id, exp1.Id, bank.Id, 900m, "December rent", new DateOnly(2026, 12, 19), "IE-REF-2"));
            Assert.True(expRes.Success);
            Assert.StartsWith("PV-", expRes.VoucherNo);

            // Verify Income & Expense summary
            var ie = await svc.GetIncomeExpenseAsync(new IncomeExpenseFilterRequest(BranchId: b1.Id));
            Assert.True(ie.Success);
            Assert.Equal(2500m, ie.TotalIncome);
            Assert.Equal(900m, ie.TotalExpense);
            Assert.Equal(1600m, ie.NetSurplus);
            Assert.Equal(2, ie.TotalCount);

            // Cash Book reflects +2500 cash receipt (1020 bank expense does not reduce 1010 cash)
            var cb = await svc.GetCashBookAsync(new CashBookFilterRequest(BranchId: b1.Id));
            Assert.Equal(2500m, cb.ClosingBalance);

            // General Ledger reflects 4010 (+2500) and 5010 (+900)
            var glInc = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(AccountCode: "4010", BranchId: b1.Id));
            Assert.Equal(2500m, glInc.ClosingBalance);
            var glExp = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(AccountCode: "5010", BranchId: b1.Id));
            Assert.Equal(900m, glExp.ClosingBalance);
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task IncomeExpense_DraftImmutability_MakerChecker_And_ReversalConsistency()
    {
        var (isoConn, b1, _, cash, _, inc1, _, _, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var makerCtx = new StubTenantContext { UserName = "ie-maker", UserRole = AppRoles.Cashier, BranchId = b1.Id };
            var checkerCtx = new StubTenantContext { UserName = "ie-checker", UserRole = AppRoles.Accountant };
            var auditorCtx = new StubTenantContext { UserName = "ie-auditor", UserRole = AppRoles.Admin };

            Guid draftId;
            await using (var db = new AppDbContext(opts, makerCtx))
            {
                var svc = new AccountingService(db, makerCtx);
                var draftRes = await svc.PostIncomeExpenseAsync(new PostIncomeExpenseRequest(
                    "Income", b1.Id, inc1.Id, cash.Id, 1200m, "Draft Income", new DateOnly(2026, 12, 18), null, SaveAsDraft: true));
                Assert.True(draftRes.Success);
                Assert.Equal("Draft", draftRes.Status);
                draftId = draftRes.VoucherId!.Value;

                // Draft must NOT affect Income & Expense summary totals
                var ieDraft = await svc.GetIncomeExpenseAsync(new IncomeExpenseFilterRequest(BranchId: b1.Id));
                Assert.Equal(0m, ieDraft.TotalIncome);
                Assert.Equal(0m, ieDraft.NetSurplus);

                // Maker cannot post own draft (403)
                Assert.Equal(403, (await svc.PostDraftVoucherAsync(draftId)).StatusCode);
            }

            await using (var db = new AppDbContext(opts, checkerCtx))
            {
                var svc = new AccountingService(db, checkerCtx);
                var postRes = await svc.PostDraftVoucherAsync(draftId);
                Assert.True(postRes.Success);
                Assert.Equal("Posted", postRes.Status);

                var iePosted = await svc.GetIncomeExpenseAsync(new IncomeExpenseFilterRequest(BranchId: b1.Id));
                Assert.Equal(1200m, iePosted.TotalIncome);

                // Posted voucher cannot be edited (400)
                Assert.Equal(400, (await svc.UpdateDraftVoucherAsync(draftId, new CreateVoucherRequest(
                    b1.Id, VoucherType.RV, new DateOnly(2026, 12, 18), "Tamper", null,
                    new() { new(cash.Id, 5000m, 0m), new(inc1.Id, 0m, 5000m) }))).StatusCode);

                // Checker cannot reverse own posted voucher (403)
                Assert.Equal(403, (await svc.ReverseVoucherAsync(draftId, new ReverseVoucherRequest("Self rev"))).StatusCode);
            }

            await using (var db = new AppDbContext(opts, auditorCtx))
            {
                var svc = new AccountingService(db, auditorCtx);
                var rev = await svc.ReverseVoucherAsync(draftId, new ReverseVoucherRequest("Audit reversal"));
                Assert.True(rev.Success);

                var ieAfterRev = await svc.GetIncomeExpenseAsync(new IncomeExpenseFilterRequest(BranchId: b1.Id));
                Assert.Equal(0m, ieAfterRev.TotalIncome);
                Assert.Equal(0m, ieAfterRev.NetSurplus);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task IncomeExpense_BranchTenantIsolation_DateFilter_Pagination_And_Concurrency()
    {
        var (isoConn, b1, b2, cash, _, inc1, inc2, exp1, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;

            // Concurrent posting of multiple entries on b1
            async Task<VoucherOperationResultDto> PostConcurrent(int i)
            {
                var ctx = new StubTenantContext { UserName = $"ie-c-{i}", UserRole = AppRoles.Accountant };
                await using var db = new AppDbContext(opts, ctx);
                var svc = new AccountingService(db, ctx);
                return await svc.PostIncomeExpenseAsync(new PostIncomeExpenseRequest(
                    i % 2 == 0 ? "Income" : "Expense",
                    b1.Id,
                    i % 2 == 0 ? (i == 2 ? inc2.Id : inc1.Id) : exp1.Id,
                    cash.Id,
                    100m,
                    $"Concurrent IE #{i}",
                    new DateOnly(2026, 12, (i % 5) + 10)));
            }

            var concurrent = await Task.WhenAll(Enumerable.Range(1, 6).Select(PostConcurrent));
            Assert.All(concurrent, r => Assert.True(r.Success));
            Assert.Equal(6, concurrent.Select(r => r.VoucherNo).Distinct().Count());

            // Post one entry in b2
            var adminCtx = new StubTenantContext { UserName = "ho", UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, adminCtx))
            {
                var svc = new AccountingService(db, adminCtx);
                await svc.PostIncomeExpenseAsync(new PostIncomeExpenseRequest(
                    "Income", b2.Id, inc1.Id, cash.Id, 9000m, "B2 Income", new DateOnly(2026, 12, 12)));
            }

            // Branch-locked user sees ONLY b1 and gets 403 on b2 across Service/MVC/API
            var b1MgrCtx = new StubTenantContext { UserName = "b1mgr", UserRole = AppRoles.Manager, BranchId = b1.Id };
            await using (var db = new AppDbContext(opts, b1MgrCtx))
            {
                var svc = new AccountingService(db, b1MgrCtx);
                var b1Res = await svc.GetIncomeExpenseAsync(new IncomeExpenseFilterRequest(Page: 2, PageSize: 4));
                Assert.True(b1Res.Success);
                Assert.Equal(300m, b1Res.TotalIncome);
                Assert.Equal(300m, b1Res.TotalExpense);
                Assert.Equal(0m, b1Res.NetSurplus);
                Assert.Equal(6, b1Res.TotalCount);
                Assert.Equal(2, b1Res.TotalPages);
                Assert.Equal(2, b1Res.Transactions.Count);

                Assert.Equal(403, (await svc.GetIncomeExpenseAsync(new IncomeExpenseFilterRequest(BranchId: b2.Id))).StatusCode);
                Assert.Equal(403, (await svc.PostIncomeExpenseAsync(new PostIncomeExpenseRequest("Income", b2.Id, inc1.Id, cash.Id, 50m, "X"))).StatusCode);

                var mvc = new AccountingMvcController(db, b1MgrCtx, svc);
                Assert.IsType<ForbidResult>(await mvc.Index(tab: "income-expense", branchId: b2.Id));

                var api = new AccountingController(db, b1MgrCtx, svc);
                var apiRes = Assert.IsType<ObjectResult>(await api.GetIncomeExpense(b2.Id, null, null, null, null, null));
                Assert.Equal(403, apiRes.StatusCode);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }
}
