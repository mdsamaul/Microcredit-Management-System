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

public class AccountingPhase1Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "acc-user";
        public string? UserName { get; set; } = "accuser";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private static async Task<(string ConnStr, Branch Branch1, Branch Branch2, ChartOfAccount Cash1010, ChartOfAccount Bank1020, ChartOfAccount Income4010)> CreateIsolatedLocalDbAsync()
    {
        var dbName = $"GctlMmsDb_AccTest_{Guid.NewGuid():N}";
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
        db.ChartOfAccounts.AddRange(cash, bank, inc);

        await db.SaveChangesAsync();
        return (isoConn, b1, b2, cash, bank, inc);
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

    private static Voucher MakeVoucher(
        Guid tenantId,
        Guid branchId,
        string voucherNo,
        VoucherType type,
        DateOnly date,
        string narration,
        VoucherStatus status,
        params (Guid AccountId, decimal Dr, decimal Cr, string? Memo)[] lines)
    {
        var totalDr = lines.Sum(l => l.Dr);
        var totalCr = lines.Sum(l => l.Cr);
        return new Voucher
        {
            TenantId = tenantId,
            BranchId = branchId,
            VoucherNo = voucherNo,
            VoucherType = type,
            PostingDate = date,
            Narration = narration,
            TotalDebit = totalDr,
            TotalCredit = totalCr,
            Status = status,
            PostedBy = "tester",
            Lines = lines.Select(l => new VoucherLine
            {
                TenantId = tenantId,
                AccountId = l.AccountId,
                Debit = l.Dr,
                Credit = l.Cr,
                Memo = l.Memo
            }).ToList()
        };
    }

    [Fact]
    public async Task CashBook_Opening_Period_Running_And_Closing_Balances_Reconcile()
    {
        var (isoConn, b1, _, cash, bank, inc) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserRole = AppRoles.Admin };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using (var db = new AppDbContext(opts, ctx))
            {
                db.Vouchers.AddRange(
                    MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "RV-2026-0001", VoucherType.RV, new DateOnly(2026, 12, 1),
                        "Opening Cash Receipt", VoucherStatus.Posted,
                        (cash.Id, 5000m, 0m, null), (inc.Id, 0m, 5000m, null)),
                    MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "PV-2026-0001", VoucherType.PV, new DateOnly(2026, 12, 4),
                        "Pre-period Expense", VoucherStatus.Posted,
                        (inc.Id, 1200m, 0m, null), (cash.Id, 0m, 1200m, null)),
                    MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "RV-2026-0002", VoucherType.RV, new DateOnly(2026, 12, 5),
                        "Collection Cash", VoucherStatus.Posted,
                        (cash.Id, 2000m, 0m, "Member Receipt"), (inc.Id, 0m, 2000m, null)),
                    MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "PV-2026-0002", VoucherType.PV, new DateOnly(2026, 12, 6),
                        "Office Cash Payment", VoucherStatus.Posted,
                        (inc.Id, 750m, 0m, null), (cash.Id, 0m, 750m, "Stationery")),
                    // Non-cash bank voucher must NOT appear in Cash Book
                    MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "RV-2026-0003", VoucherType.RV, new DateOnly(2026, 12, 6),
                        "Bank Only Receipt", VoucherStatus.Posted,
                        (bank.Id, 9999m, 0m, null), (inc.Id, 0m, 9999m, null))
                );
                await db.SaveChangesAsync();

                var svc = new AccountingService(db, ctx);
                var res = await svc.GetCashBookAsync(new CashBookFilterRequest(
                    BranchId: b1.Id,
                    FromDate: new DateOnly(2026, 12, 5),
                    ToDate: new DateOnly(2026, 12, 6)));

                Assert.True(res.Success);
                Assert.Equal(200, res.StatusCode);
                Assert.Equal(3800m, res.OpeningBalance); // 5000 - 1200
                Assert.Equal(2000m, res.TotalReceived);
                Assert.Equal(750m, res.TotalPaid);
                Assert.Equal(5050m, res.ClosingBalance); // 3800 + 2000 - 750
                Assert.Equal(2, res.TotalCount);
                Assert.Equal(2, res.Entries.Count);
                Assert.Equal("RV-2026-0002", res.Entries[0].VoucherNo);
                Assert.Equal(5800m, res.Entries[0].RunningBalance);
                Assert.Equal("PV-2026-0002", res.Entries[1].VoucherNo);
                Assert.Equal(5050m, res.Entries[1].RunningBalance);
                Assert.Equal(res.ClosingBalance, res.OpeningBalance + res.TotalReceived - res.TotalPaid);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task CashBook_ReversalAndInvalidStatus_HandledCorrectly()
    {
        var (isoConn, b1, _, cash, _, inc) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserRole = AppRoles.Admin };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using (var db = new AppDbContext(opts, ctx))
            {
                var orig = MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "RV-2026-0010", VoucherType.RV, new DateOnly(2026, 12, 10),
                    "Original Cash Receipt", VoucherStatus.Reversed,
                    (cash.Id, 1500m, 0m, null), (inc.Id, 0m, 1500m, null));
                var rev = MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "JV-2026-0011", VoucherType.JV, new DateOnly(2026, 12, 10),
                    "Reversal of RV-2026-0010", VoucherStatus.Posted,
                    (inc.Id, 1500m, 0m, null), (cash.Id, 0m, 1500m, null));
                rev.ReversedVoucherId = orig.Id;

                var invalidStatus = MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "RV-2026-0012", VoucherType.RV, new DateOnly(2026, 12, 10),
                    "Invalid Draft Status", (VoucherStatus)99,
                    (cash.Id, 8888m, 0m, null), (inc.Id, 0m, 8888m, null));

                db.Vouchers.AddRange(orig, rev, invalidStatus);
                await db.SaveChangesAsync();

                var svc = new AccountingService(db, ctx);
                var res = await svc.GetCashBookAsync(new CashBookFilterRequest());

                Assert.True(res.Success);
                Assert.Equal(2, res.TotalCount);
                Assert.DoesNotContain(res.Entries, e => e.VoucherNo == "RV-2026-0012");
                Assert.Equal(1500m, res.TotalReceived);
                Assert.Equal(1500m, res.TotalPaid);
                Assert.Equal(0m, res.ClosingBalance);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task CashBook_BranchAndTenantIsolation_RejectsUnauthorizedBranch()
    {
        var (isoConn, b1, b2, cash, _, inc) = await CreateIsolatedLocalDbAsync();
        try
        {
            var otherTenantId = Guid.NewGuid();
            var adminCtx = new StubTenantContext { UserRole = AppRoles.Admin };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using (var db = new AppDbContext(opts, adminCtx))
            {
                db.Tenants.Add(new Tenant
                {
                    Id = otherTenantId,
                    Code = "OTHR",
                    NameEn = "Other Tenant",
                    NameBn = "অন্য",
                    ShortName = "OTHR",
                    IsActive = true
                });
                var otherBranch = new Branch
                {
                    TenantId = otherTenantId,
                    BranchCode = "OT-01",
                    ShortCode = "OT",
                    NameEn = "Other Tenant Branch",
                    NameBn = "অন্য",
                    IsActive = true
                };
                var otherCash = new ChartOfAccount
                {
                    TenantId = otherTenantId,
                    AccountCode = "1010",
                    NameEn = "Cash in Hand",
                    NameBn = "নগদ",
                    Category = AccountCategory.Asset,
                    IsSystemAccount = true,
                    IsActive = true
                };
                var otherInc = new ChartOfAccount
                {
                    TenantId = otherTenantId,
                    AccountCode = "4010",
                    NameEn = "Income",
                    NameBn = "আয়",
                    Category = AccountCategory.Income,
                    IsSystemAccount = true,
                    IsActive = true
                };
                db.Branches.Add(otherBranch);
                db.ChartOfAccounts.AddRange(otherCash, otherInc);
                db.Vouchers.AddRange(
                    MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "RV-B1-0001", VoucherType.RV, new DateOnly(2026, 12, 10),
                        "Branch 1 Cash", VoucherStatus.Posted, (cash.Id, 1000m, 0m, null), (inc.Id, 0m, 1000m, null)),
                    MakeVoucher(DbSeeder.DefaultTenantId, b2.Id, "RV-B2-0001", VoucherType.RV, new DateOnly(2026, 12, 10),
                        "Branch 2 Cash", VoucherStatus.Posted, (cash.Id, 2500m, 0m, null), (inc.Id, 0m, 2500m, null)),
                    MakeVoucher(otherTenantId, otherBranch.Id, "RV-OT-0001", VoucherType.RV, new DateOnly(2026, 12, 10),
                        "Other Tenant Cash", VoucherStatus.Posted, (otherCash.Id, 9000m, 0m, null), (otherInc.Id, 0m, 9000m, null))
                );
                await db.SaveChangesAsync();
            }

            var branchMgrCtx = new StubTenantContext { UserRole = AppRoles.Manager, BranchId = b1.Id };
            await using (var db = new AppDbContext(opts, branchMgrCtx))
            {
                var svc = new AccountingService(db, branchMgrCtx);

                // Default view for branch-locked user sees ONLY b1 (1000) and NOT b2 or otherTenant
                var ownRes = await svc.GetCashBookAsync(new CashBookFilterRequest());
                Assert.True(ownRes.Success);
                Assert.True(ownRes.IsBranchLocked);
                Assert.Single(ownRes.Branches);
                Assert.Equal(b1.Id, ownRes.SelectedBranchId);
                Assert.Equal(1000m, ownRes.ClosingBalance);
                Assert.Single(ownRes.Entries);
                Assert.Equal("RV-B1-0001", ownRes.Entries[0].VoucherNo);

                // Requesting b2 must be rejected with 403
                var forbiddenRes = await svc.GetCashBookAsync(new CashBookFilterRequest(BranchId: b2.Id));
                Assert.False(forbiddenRes.Success);
                Assert.Equal(403, forbiddenRes.StatusCode);

                // MVC and API controllers both enforce 403
                var mvc = new AccountingMvcController(db, branchMgrCtx, svc);
                var mvcAction = await mvc.Index(tab: "cashbook", branchId: b2.Id);
                Assert.IsType<ForbidResult>(mvcAction);

                var api = new AccountingController(db, branchMgrCtx, svc);
                var apiAction = await api.GetCashBook(branchId: b2.Id, fromDate: null, toDate: null, search: null);
                var obj = Assert.IsType<ObjectResult>(apiAction);
                Assert.Equal(403, obj.StatusCode);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task CashBook_Search_DateValidation_And_Pagination_Reconcile()
    {
        var (isoConn, b1, _, cash, _, inc) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserRole = AppRoles.Accountant };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using (var db = new AppDbContext(opts, ctx))
            {
                db.Vouchers.AddRange(
                    MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "RV-2026-0101", VoucherType.RV, new DateOnly(2026, 12, 1),
                        "Receipt Alpha", VoucherStatus.Posted, (cash.Id, 100m, 0m, null), (inc.Id, 0m, 100m, null)),
                    MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "RV-2026-0102", VoucherType.RV, new DateOnly(2026, 12, 2),
                        "Receipt Beta", VoucherStatus.Posted, (cash.Id, 200m, 0m, null), (inc.Id, 0m, 200m, null)),
                    MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "PV-2026-0103", VoucherType.PV, new DateOnly(2026, 12, 3),
                        "Payment Gamma", VoucherStatus.Posted, (inc.Id, 50m, 0m, null), (cash.Id, 0m, 50m, "SpecialMemo"))
                );
                await db.SaveChangesAsync();

                var svc = new AccountingService(db, ctx);

                // Invalid date range rejected
                var badDate = await svc.GetCashBookAsync(new CashBookFilterRequest(
                    FromDate: new DateOnly(2026, 12, 10),
                    ToDate: new DateOnly(2026, 12, 5)));
                Assert.False(badDate.Success);
                Assert.Equal(400, badDate.StatusCode);

                // Search by memo
                var searchRes = await svc.GetCashBookAsync(new CashBookFilterRequest(Search: "SpecialMemo"));
                Assert.True(searchRes.Success);
                Assert.Single(searchRes.Entries);
                Assert.Equal("PV-2026-0103", searchRes.Entries[0].VoucherNo);
                Assert.Equal(50m, searchRes.TotalPaid);

                // Pagination preserves full-period totals & continuous running balance
                var page2 = await svc.GetCashBookAsync(new CashBookFilterRequest(Page: 2, PageSize: 2));
                Assert.True(page2.Success);
                Assert.Equal(3, page2.TotalCount);
                Assert.Equal(2, page2.TotalPages);
                Assert.Single(page2.Entries);
                Assert.Equal(300m, page2.TotalReceived);
                Assert.Equal(50m, page2.TotalPaid);
                Assert.Equal(250m, page2.ClosingBalance);
                Assert.Equal(250m, page2.Entries[0].RunningBalance);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task CashBook_MissingOrInactiveCashAccount_FailsClosed()
    {
        var (isoConn, _, _, cash, _, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserRole = AppRoles.Admin };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using (var db = new AppDbContext(opts, ctx))
            {
                var cashEntity = await db.ChartOfAccounts.FirstAsync(c => c.Id == cash.Id);
                cashEntity.IsActive = false;
                await db.SaveChangesAsync();

                var svc = new AccountingService(db, ctx);
                var inactiveRes = await svc.GetCashBookAsync(new CashBookFilterRequest());
                Assert.False(inactiveRes.Success);
                Assert.Equal(400, inactiveRes.StatusCode);

                db.ChartOfAccounts.Remove(cashEntity);
                await db.SaveChangesAsync();

                var missingRes = await svc.GetCashBookAsync(new CashBookFilterRequest());
                Assert.False(missingRes.Success);
                Assert.Equal(400, missingRes.StatusCode);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }
}
