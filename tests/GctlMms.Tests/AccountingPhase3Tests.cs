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

public class AccountingPhase3Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "vch-maker";
        public string? UserName { get; set; } = "vchmaker";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private static async Task<(string ConnStr, Branch B1, Branch B2, ChartOfAccount Cash1010, ChartOfAccount Bank1020, ChartOfAccount Income4010, ChartOfAccount InactiveExp)> CreateIsolatedLocalDbAsync()
    {
        var dbName = $"GctlMmsDb_VchTest_{Guid.NewGuid():N}";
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

        var cash = new ChartOfAccount
        {
            TenantId = DbSeeder.DefaultTenantId,
            AccountCode = "1010",
            NameEn = "Cash in Hand",
            NameBn = "হাতে নগদ",
            Category = AccountCategory.Asset,
            IsSystemAccount = true,
            IsActive = true
        };
        var bank = new ChartOfAccount
        {
            TenantId = DbSeeder.DefaultTenantId,
            AccountCode = "1020",
            NameEn = "Cash at Bank",
            NameBn = "ব্যাংকে জমা",
            Category = AccountCategory.Asset,
            IsSystemAccount = true,
            IsActive = true
        };
        var inc = new ChartOfAccount
        {
            TenantId = DbSeeder.DefaultTenantId,
            AccountCode = "4010",
            NameEn = "Loan Interest Income",
            NameBn = "ঋণের সুদ আয়",
            Category = AccountCategory.Income,
            IsSystemAccount = true,
            IsActive = true
        };
        var inactive = new ChartOfAccount
        {
            TenantId = DbSeeder.DefaultTenantId,
            AccountCode = "5090",
            NameEn = "Inactive Account",
            NameBn = "নিষ্ক্রিয়",
            Category = AccountCategory.Expense,
            IsSystemAccount = false,
            IsActive = false
        };
        db.ChartOfAccounts.AddRange(cash, bank, inc, inactive);
        await db.SaveChangesAsync();

        return (isoConn, b1, b2, cash, bank, inc, inactive);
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
    public async Task Voucher_PostValidation_RejectsUnbalancedNegativeAndInactiveAccounts()
    {
        var (isoConn, b1, _, cash, bank, inc, inactive) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserRole = AppRoles.Accountant };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, ctx);
            var svc = new AccountingService(db, ctx);

            // Unbalanced
            var unbalanced = await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.RV, new DateOnly(2026, 12, 15), "Unbalanced", null,
                new() { new(cash.Id, 500m, 0m), new(inc.Id, 0m, 400m) }));
            Assert.False(unbalanced.Success);
            Assert.Equal(400, unbalanced.StatusCode);

            // Negative amount
            var negative = await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.RV, new DateOnly(2026, 12, 15), "Negative", null,
                new() { new(cash.Id, -100m, 0m), new(inc.Id, 0m, -100m) }));
            Assert.False(negative.Success);
            Assert.Equal(400, negative.StatusCode);

            // Both Dr and Cr on same line
            var bothDrCr = await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.JV, new DateOnly(2026, 12, 15), "Both Dr Cr", null,
                new() { new(cash.Id, 100m, 50m), new(inc.Id, 0m, 50m) }));
            Assert.False(bothDrCr.Success);
            Assert.Equal(400, bothDrCr.StatusCode);

            // Inactive GL account
            var inactiveRes = await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.PV, new DateOnly(2026, 12, 15), "Inactive Acc", null,
                new() { new(inactive.Id, 200m, 0m), new(cash.Id, 0m, 200m) }));
            Assert.False(inactiveRes.Success);
            Assert.Equal(400, inactiveRes.StatusCode);

            // Valid balanced Contra voucher with ReferenceNo
            var ok = await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.CV, new DateOnly(2026, 12, 15), "Cash to Bank Deposit", "REF-CV-01",
                new() { new(bank.Id, 1000m, 0m), new(cash.Id, 0m, 1000m) }));
            Assert.True(ok.Success);
            Assert.StartsWith("CV-", ok.VoucherNo);

            // Duplicate ReferenceNo rejected with 409
            var dupRef = await svc.PostVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.CV, new DateOnly(2026, 12, 15), "Dup Ref", "REF-CV-01",
                new() { new(bank.Id, 500m, 0m), new(cash.Id, 0m, 500m) }));
            Assert.False(dupRef.Success);
            Assert.Equal(409, dupRef.StatusCode);

            Assert.Equal(1, await db.Vouchers.CountAsync());
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task Voucher_Reversal_MakerChecker_Guards_And_CashBookGeneralLedgerConsistency()
    {
        var (isoConn, b1, _, cash, _, inc, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var makerCtx = new StubTenantContext { UserName = "maker1", UserRole = AppRoles.Cashier, BranchId = b1.Id };
            var checkerCtx = new StubTenantContext { UserName = "checker1", UserRole = AppRoles.Accountant };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;

            Guid postedId;
            await using (var db = new AppDbContext(opts, makerCtx))
            {
                var svc = new AccountingService(db, makerCtx);
                var postRes = await svc.PostVoucherAsync(new CreateVoucherRequest(
                    b1.Id, VoucherType.RV, new DateOnly(2026, 12, 15), "Cash Fee Receipt", "REF-FEE-1",
                    new() { new(cash.Id, 750m, 0m), new(inc.Id, 0m, 750m) }));
                Assert.True(postRes.Success);
                postedId = postRes.VoucherId!.Value;

                // Maker cannot reverse own voucher (403)
                var selfRev = await svc.ReverseVoucherAsync(postedId, new ReverseVoucherRequest("Self reversal"));
                Assert.False(selfRev.Success);
                Assert.Equal(403, selfRev.StatusCode);
            }

            await using (var db = new AppDbContext(opts, checkerCtx))
            {
                var svc = new AccountingService(db, checkerCtx);

                // Blank reason rejected (400)
                var blank = await svc.ReverseVoucherAsync(postedId, new ReverseVoucherRequest("   "));
                Assert.False(blank.Success);
                Assert.Equal(400, blank.StatusCode);

                // Valid reversal by checker succeeds
                var revRes = await svc.ReverseVoucherAsync(postedId, new ReverseVoucherRequest("Posted wrong amount"));
                Assert.True(revRes.Success);
                Assert.Equal("Reversed", revRes.Status);
                Assert.StartsWith("JV-", revRes.ReversingVoucherNo);

                // Double reversal rejected (400)
                var dupRev = await svc.ReverseVoucherAsync(postedId, new ReverseVoucherRequest("Again"));
                Assert.False(dupRev.Success);
                Assert.Equal(400, dupRev.StatusCode);

                // Reversing the reversing JV is also rejected (400)
                var revJv = await db.Vouchers.FirstAsync(v => v.VoucherNo == revRes.ReversingVoucherNo);
                var revOfRev = await svc.ReverseVoucherAsync(revJv.Id, new ReverseVoucherRequest("Reverse JV"));
                Assert.False(revOfRev.Success);
                Assert.Equal(400, revOfRev.StatusCode);

                // Cash Book and General Ledger both reconcile to 0.00 net balance!
                var cb = await svc.GetCashBookAsync(new CashBookFilterRequest(BranchId: b1.Id));
                Assert.True(cb.Success);
                Assert.Equal(750m, cb.TotalReceived);
                Assert.Equal(750m, cb.TotalPaid);
                Assert.Equal(0m, cb.ClosingBalance);

                var gl = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(AccountCode: "4010", BranchId: b1.Id));
                Assert.True(gl.Success);
                Assert.Equal(750m, gl.TotalDebit);
                Assert.Equal(750m, gl.TotalCredit);
                Assert.Equal(0m, gl.ClosingBalance);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task Voucher_BranchAndTenantIsolation_EnforcedOnRegisterPostAndReverse()
    {
        var (isoConn, b1, b2, cash, _, inc, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var adminCtx = new StubTenantContext { UserName = "ho-admin", UserRole = AppRoles.Admin };

            Guid b2VoucherId;
            await using (var db = new AppDbContext(opts, adminCtx))
            {
                var svc = new AccountingService(db, adminCtx);
                var r1 = await svc.PostVoucherAsync(new CreateVoucherRequest(
                    b1.Id, VoucherType.RV, new DateOnly(2026, 12, 15), "B1 Receipt", null,
                    new() { new(cash.Id, 300m, 0m), new(inc.Id, 0m, 300m) }));
                var r2 = await svc.PostVoucherAsync(new CreateVoucherRequest(
                    b2.Id, VoucherType.RV, new DateOnly(2026, 12, 15), "B2 Receipt", null,
                    new() { new(cash.Id, 600m, 0m), new(inc.Id, 0m, 600m) }));
                Assert.True(r1.Success && r2.Success);
                b2VoucherId = r2.VoucherId!.Value;
            }

            var b1MgrCtx = new StubTenantContext { UserName = "b1mgr", UserRole = AppRoles.Manager, BranchId = b1.Id };
            await using (var db = new AppDbContext(opts, b1MgrCtx))
            {
                var svc = new AccountingService(db, b1MgrCtx);

                // Register only shows b1
                var reg = await svc.GetVouchersAsync(new VoucherFilterRequest());
                Assert.True(reg.Success);
                Assert.Single(reg.Vouchers);
                Assert.Equal(b1.Id, reg.Vouchers[0].BranchId);

                // Requesting b2 register -> 403
                var regForbid = await svc.GetVouchersAsync(new VoucherFilterRequest(BranchId: b2.Id));
                Assert.False(regForbid.Success);
                Assert.Equal(403, regForbid.StatusCode);

                // Posting to b2 -> 403
                var postForbid = await svc.PostVoucherAsync(new CreateVoucherRequest(
                    b2.Id, VoucherType.RV, new DateOnly(2026, 12, 15), "Cross branch", null,
                    new() { new(cash.Id, 100m, 0m), new(inc.Id, 0m, 100m) }));
                Assert.False(postForbid.Success);
                Assert.Equal(403, postForbid.StatusCode);

                // Reversing b2 voucher -> 403
                var revForbid = await svc.ReverseVoucherAsync(b2VoucherId, new ReverseVoucherRequest("Cross branch"));
                Assert.False(revForbid.Success);
                Assert.Equal(403, revForbid.StatusCode);

                // MVC and API enforce 403
                var mvc = new AccountingMvcController(db, b1MgrCtx, svc);
                Assert.IsType<ForbidResult>(await mvc.Index(tab: "vouchers", branchId: b2.Id));

                var api = new AccountingController(db, b1MgrCtx, svc);
                var apiRes = Assert.IsType<ObjectResult>(await api.GetVouchers(b2.Id, null, null, null, null, null));
                Assert.Equal(403, apiRes.StatusCode);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task Voucher_ConcurrentPostingAndReversal_And_PaginationFilteringWork()
    {
        var (isoConn, b1, _, cash, _, inc, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;

            // 1. Concurrent posting produces unique VoucherNos
            async Task<VoucherOperationResultDto> PostOne(int idx)
            {
                var ctx = new StubTenantContext { UserName = $"poster-{idx}", UserRole = AppRoles.Accountant };
                await using var db = new AppDbContext(opts, ctx);
                var svc = new AccountingService(db, ctx);
                return await svc.PostVoucherAsync(new CreateVoucherRequest(
                    b1.Id, VoucherType.RV, new DateOnly(2026, 12, 15), $"Concurrent #{idx}", null,
                    new() { new(cash.Id, 100m + idx, 0m), new(inc.Id, 0m, 100m + idx) }));
            }

            var postResults = await Task.WhenAll(PostOne(1), PostOne(2), PostOne(3), PostOne(4));
            Assert.All(postResults, r => Assert.True(r.Success));
            Assert.Equal(4, postResults.Select(r => r.VoucherNo).Distinct().Count());

            // 2. Concurrent reversal of same voucher allows only 1 success
            var targetId = postResults[0].VoucherId!.Value;
            async Task<VoucherOperationResultDto> ReverseTarget(int idx)
            {
                var ctx = new StubTenantContext { UserName = $"checker-{idx}", UserRole = AppRoles.Admin };
                await using var db = new AppDbContext(opts, ctx);
                var svc = new AccountingService(db, ctx);
                return await svc.ReverseVoucherAsync(targetId, new ReverseVoucherRequest($"Concurrent rev {idx}"));
            }

            var revResults = await Task.WhenAll(ReverseTarget(1), ReverseTarget(2));
            Assert.Equal(1, revResults.Count(r => r.Success));
            Assert.Equal(1, revResults.Count(r => !r.Success));

            // 3. Filtering & Pagination
            var readCtx = new StubTenantContext { UserRole = AppRoles.Admin };
            await using var readDb = new AppDbContext(opts, readCtx);
            var readSvc = new AccountingService(readDb, readCtx);

            var page1 = await readSvc.GetVouchersAsync(new VoucherFilterRequest(Page: 1, PageSize: 2));
            Assert.True(page1.Success);
            Assert.Equal(5, page1.TotalCount); // 4 RV + 1 reversing JV
            Assert.Equal(3, page1.TotalPages);
            Assert.Equal(2, page1.Vouchers.Count);

            var reversedOnly = await readSvc.GetVouchersAsync(new VoucherFilterRequest(Status: VoucherStatus.Reversed));
            Assert.True(reversedOnly.Success);
            Assert.Single(reversedOnly.Vouchers);

            var jvOnly = await readSvc.GetVouchersAsync(new VoucherFilterRequest(VoucherType: VoucherType.JV));
            Assert.True(jvOnly.Success);
            Assert.Single(jvOnly.Vouchers);
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task Voucher_DraftWorkflow_CreateEditPost_And_ImmutabilityGuards()
    {
        var (isoConn, b1, b2, cash, _, inc, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var makerCtx = new StubTenantContext { UserName = "draft-maker", UserRole = AppRoles.Cashier, BranchId = b1.Id };
            var checkerCtx = new StubTenantContext { UserName = "draft-checker", UserRole = AppRoles.Accountant };

            Guid draftId;
            await using (var db = new AppDbContext(opts, makerCtx))
            {
                var svc = new AccountingService(db, makerCtx);

                // 1. Save Draft
                var draftRes = await svc.SaveDraftVoucherAsync(new CreateVoucherRequest(
                    b1.Id, VoucherType.RV, new DateOnly(2026, 12, 16), "Initial Draft", "DRF-REF-1",
                    new() { new(cash.Id, 400m, 0m), new(inc.Id, 0m, 400m) }));
                Assert.True(draftRes.Success);
                Assert.Equal("Draft", draftRes.Status);
                Assert.StartsWith("DRF-RV-", draftRes.VoucherNo);
                draftId = draftRes.VoucherId!.Value;

                // Draft must NOT affect Cash Book or General Ledger
                var cbBefore = await svc.GetCashBookAsync(new CashBookFilterRequest(BranchId: b1.Id));
                Assert.Equal(0m, cbBefore.ClosingBalance);
                var glBefore = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(AccountCode: "4010", BranchId: b1.Id));
                Assert.Equal(0m, glBefore.ClosingBalance);

                // 2. Edit Draft
                var editRes = await svc.UpdateDraftVoucherAsync(draftId, new CreateVoucherRequest(
                    b1.Id, VoucherType.RV, new DateOnly(2026, 12, 16), "Updated Draft", "DRF-REF-1",
                    new() { new(cash.Id, 650m, 0m), new(inc.Id, 0m, 650m) }));
                Assert.True(editRes.Success);
                Assert.Equal(650m, editRes.TotalDebit);

                // Cross-branch edit rejected (403)
                var crossEdit = await svc.UpdateDraftVoucherAsync(draftId, new CreateVoucherRequest(
                    b2.Id, VoucherType.RV, new DateOnly(2026, 12, 16), "Cross", null,
                    new() { new(cash.Id, 650m, 0m), new(inc.Id, 0m, 650m) }));
                Assert.False(crossEdit.Success);
                Assert.Equal(403, crossEdit.StatusCode);

                // Maker cannot post own draft (403)
                var selfPost = await svc.PostDraftVoucherAsync(draftId);
                Assert.False(selfPost.Success);
                Assert.Equal(403, selfPost.StatusCode);
            }

            await using (var db = new AppDbContext(opts, checkerCtx))
            {
                var svc = new AccountingService(db, checkerCtx);

                // 3. Checker posts Draft -> becomes Posted and appears in Cash Book & GL
                var postRes = await svc.PostDraftVoucherAsync(draftId);
                Assert.True(postRes.Success);
                Assert.Equal("Posted", postRes.Status);
                Assert.StartsWith("RV-", postRes.VoucherNo);

                var cbAfter = await svc.GetCashBookAsync(new CashBookFilterRequest(BranchId: b1.Id));
                Assert.Equal(650m, cbAfter.ClosingBalance);
                var glAfter = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(AccountCode: "4010", BranchId: b1.Id));
                Assert.Equal(650m, glAfter.ClosingBalance);

                // 4. Cannot edit Posted voucher (400)
                var editPosted = await svc.UpdateDraftVoucherAsync(draftId, new CreateVoucherRequest(
                    b1.Id, VoucherType.RV, new DateOnly(2026, 12, 16), "Tamper Posted", null,
                    new() { new(cash.Id, 999m, 0m), new(inc.Id, 0m, 999m) }));
                Assert.False(editPosted.Success);
                Assert.Equal(400, editPosted.StatusCode);

                // 5. Reverse by a third actor -> cannot edit or re-post Reversed voucher (400)
                var auditorCtx = new StubTenantContext { UserName = "auditor1", UserRole = AppRoles.Admin };
                await using var audDb = new AppDbContext(opts, auditorCtx);
                var audSvc = new AccountingService(audDb, auditorCtx);
                var rev = await audSvc.ReverseVoucherAsync(draftId, new ReverseVoucherRequest("Audit reversal"));
                Assert.True(rev.Success);

                var editRev = await audSvc.UpdateDraftVoucherAsync(draftId, new CreateVoucherRequest(
                    b1.Id, VoucherType.RV, new DateOnly(2026, 12, 16), "Tamper Reversed", null,
                    new() { new(cash.Id, 999m, 0m), new(inc.Id, 0m, 999m) }));
                Assert.False(editRev.Success);
                Assert.Equal(400, editRev.StatusCode);

                var repostRev = await audSvc.PostDraftVoucherAsync(draftId);
                Assert.False(repostRev.Success);
                Assert.Equal(400, repostRev.StatusCode);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }
}
