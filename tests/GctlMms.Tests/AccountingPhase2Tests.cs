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

public class AccountingPhase2Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "gl-user";
        public string? UserName { get; set; } = "gluser";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private static async Task<(string ConnStr, Branch B1, Branch B2, ChartOfAccount Cash1010, ChartOfAccount Savings2010, ChartOfAccount Income4010, ChartOfAccount Expense5010)> CreateIsolatedLocalDbAsync()
    {
        var dbName = $"GctlMmsDb_GlTest_{Guid.NewGuid():N}";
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
        var sav = new ChartOfAccount
        {
            TenantId = DbSeeder.DefaultTenantId,
            AccountCode = "2010",
            NameEn = "Member Savings Liability",
            NameBn = "সদস্য সঞ্চয়",
            Category = AccountCategory.Liability,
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
        var exp = new ChartOfAccount
        {
            TenantId = DbSeeder.DefaultTenantId,
            AccountCode = "5010",
            NameEn = "Office Expense",
            NameBn = "অফিস খরচ",
            Category = AccountCategory.Expense,
            IsSystemAccount = false,
            IsActive = true
        };
        db.ChartOfAccounts.AddRange(cash, sav, inc, exp);
        await db.SaveChangesAsync();

        return (isoConn, b1, b2, cash, sav, inc, exp);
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
        string? referenceNo = null,
        params (Guid AccountId, decimal Dr, decimal Cr, string? Memo)[] lines)
    {
        return new Voucher
        {
            TenantId = tenantId,
            BranchId = branchId,
            VoucherNo = voucherNo,
            VoucherType = type,
            PostingDate = date,
            Narration = narration,
            ReferenceNo = referenceNo,
            TotalDebit = lines.Sum(l => l.Dr),
            TotalCredit = lines.Sum(l => l.Cr),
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
    public async Task GeneralLedger_DebitAndCreditNormalAccounts_ReconcileWithOpeningAndDateBoundaries()
    {
        var (isoConn, b1, _, cash, sav, inc, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserRole = AppRoles.Admin };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, ctx);

            db.Vouchers.AddRange(
                MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "RV-2026-0001", VoucherType.RV, new DateOnly(2026, 12, 1),
                    "Pre-period Savings Deposit", VoucherStatus.Posted, "REF-1",
                    (cash.Id, 3000m, 0m, null), (sav.Id, 0m, 3000m, null)),
                MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "RV-2026-0002", VoucherType.RV, new DateOnly(2026, 12, 5),
                    "Start Boundary Deposit", VoucherStatus.Posted, "REF-2",
                    (cash.Id, 1500m, 0m, null), (sav.Id, 0m, 1500m, null)),
                MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "PV-2026-0003", VoucherType.PV, new DateOnly(2026, 12, 10),
                    "End Boundary Withdrawal", VoucherStatus.Posted, "REF-3",
                    (sav.Id, 800m, 0m, "Approved withdrawal"), (cash.Id, 0m, 800m, null)),
                MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "RV-2026-0004", VoucherType.RV, new DateOnly(2026, 12, 12),
                    "Post-period Interest", VoucherStatus.Posted, "REF-4",
                    (cash.Id, 500m, 0m, null), (inc.Id, 0m, 500m, null))
            );
            await db.SaveChangesAsync();

            var svc = new AccountingService(db, ctx);

            // Credit-normal account: 2010 (Liability)
            var savRes = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(
                AccountCode: "2010",
                BranchId: b1.Id,
                FromDate: new DateOnly(2026, 12, 5),
                ToDate: new DateOnly(2026, 12, 10)));

            Assert.True(savRes.Success);
            Assert.NotNull(savRes.SelectedAccount);
            Assert.False(savRes.SelectedAccount!.IsDebitNormal);
            Assert.Equal(3000m, savRes.OpeningBalance); // Credit normal: Cr - Dr before 12/05
            Assert.Equal(800m, savRes.TotalDebit);
            Assert.Equal(1500m, savRes.TotalCredit);
            Assert.Equal(3700m, savRes.ClosingBalance); // 3000 + (1500 - 800)
            Assert.Equal(2, savRes.Entries.Count);
            Assert.Equal(4500m, savRes.Entries[0].RunningBalance);
            Assert.Equal(3700m, savRes.Entries[1].RunningBalance);

            // Debit-normal account: 1010 (Asset)
            var cashRes = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(
                AccountCode: "1010",
                BranchId: b1.Id,
                FromDate: new DateOnly(2026, 12, 5),
                ToDate: new DateOnly(2026, 12, 10)));

            Assert.True(cashRes.Success);
            Assert.True(cashRes.SelectedAccount!.IsDebitNormal);
            Assert.Equal(3000m, cashRes.OpeningBalance);
            Assert.Equal(1500m, cashRes.TotalDebit);
            Assert.Equal(800m, cashRes.TotalCredit);
            Assert.Equal(3700m, cashRes.ClosingBalance);
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task GeneralLedger_ReversalsAndInvalidStatus_NetCorrectlyWithoutDoubleCounting()
    {
        var (isoConn, b1, _, cash, _, inc, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserRole = AppRoles.Accountant };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, ctx);

            var orig = MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "RV-2026-0010", VoucherType.RV, new DateOnly(2026, 12, 10),
                "Interest Receipt", VoucherStatus.Reversed, null,
                (cash.Id, 900m, 0m, null), (inc.Id, 0m, 900m, null));
            var rev = MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "JV-2026-0011", VoucherType.JV, new DateOnly(2026, 12, 10),
                "Reversal of RV-2026-0010", VoucherStatus.Posted, "RV-2026-0010",
                (inc.Id, 900m, 0m, null), (cash.Id, 0m, 900m, null));
            rev.ReversedVoucherId = orig.Id;

            var invalid = MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "RV-2026-0012", VoucherType.RV, new DateOnly(2026, 12, 10),
                "Draft Excluded", (VoucherStatus)99, null,
                (cash.Id, 4000m, 0m, null), (inc.Id, 0m, 4000m, null));

            db.Vouchers.AddRange(orig, rev, invalid);
            await db.SaveChangesAsync();

            var svc = new AccountingService(db, ctx);
            var res = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(AccountCode: "4010"));

            Assert.True(res.Success);
            Assert.Equal(2, res.TotalCount);
            Assert.DoesNotContain(res.Entries, e => e.VoucherNo == "RV-2026-0012");
            Assert.Equal(900m, res.TotalDebit);
            Assert.Equal(900m, res.TotalCredit);
            Assert.Equal(0m, res.ClosingBalance);
            Assert.Equal(0m, res.SelectedAccount!.Balance);
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task GeneralLedger_BranchAndTenantIsolation_EnforcedAcrossServiceMvcAndApi()
    {
        var (isoConn, b1, b2, cash, _, inc, _) = await CreateIsolatedLocalDbAsync();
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
                    NameEn = "Other Branch",
                    NameBn = "অন্য",
                    IsActive = true
                };
                var otherInc = new ChartOfAccount
                {
                    TenantId = otherTenantId,
                    AccountCode = "4010",
                    NameEn = "Other Income",
                    NameBn = "আয়",
                    Category = AccountCategory.Income,
                    IsSystemAccount = true,
                    IsActive = true
                };
                var otherCash = new ChartOfAccount
                {
                    TenantId = otherTenantId,
                    AccountCode = "1010",
                    NameEn = "Other Cash",
                    NameBn = "নগদ",
                    Category = AccountCategory.Asset,
                    IsSystemAccount = true,
                    IsActive = true
                };
                db.Branches.Add(otherBranch);
                db.ChartOfAccounts.AddRange(otherCash, otherInc);
                db.Vouchers.AddRange(
                    MakeVoucher(DbSeeder.DefaultTenantId, b1.Id, "RV-B1-01", VoucherType.RV, new DateOnly(2026, 12, 10),
                        "B1 Income", VoucherStatus.Posted, null, (cash.Id, 1100m, 0m, null), (inc.Id, 0m, 1100m, null)),
                    MakeVoucher(DbSeeder.DefaultTenantId, b2.Id, "RV-B2-01", VoucherType.RV, new DateOnly(2026, 12, 10),
                        "B2 Income", VoucherStatus.Posted, null, (cash.Id, 2200m, 0m, null), (inc.Id, 0m, 2200m, null)),
                    MakeVoucher(otherTenantId, otherBranch.Id, "RV-OT-01", VoucherType.RV, new DateOnly(2026, 12, 10),
                        "Other Tenant Income", VoucherStatus.Posted, null, (otherCash.Id, 9999m, 0m, null), (otherInc.Id, 0m, 9999m, null))
                );
                await db.SaveChangesAsync();
            }

            var branchMgrCtx = new StubTenantContext { UserRole = AppRoles.Manager, BranchId = b1.Id };
            await using (var db = new AppDbContext(opts, branchMgrCtx))
            {
                var svc = new AccountingService(db, branchMgrCtx);

                var own = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(AccountCode: "4010"));
                Assert.True(own.Success);
                Assert.True(own.IsBranchLocked);
                Assert.Single(own.Branches);
                Assert.Equal(1100m, own.ClosingBalance);
                Assert.Equal(1100m, own.Accounts.First(a => a.AccountCode == "4010").Balance);

                var forbidden = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(AccountCode: "4010", BranchId: b2.Id));
                Assert.False(forbidden.Success);
                Assert.Equal(403, forbidden.StatusCode);

                var mvc = new AccountingMvcController(db, branchMgrCtx, svc);
                Assert.IsType<ForbidResult>(await mvc.Index(tab: "ledger", code: "4010", branchId: b2.Id));

                var api = new AccountingController(db, branchMgrCtx, svc);
                var obj = Assert.IsType<ObjectResult>(await api.GetGeneralLedger("4010", b2.Id, null, null, null));
                Assert.Equal(403, obj.StatusCode);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task GeneralLedger_LargePagination_Search_And_InvalidInputs_BehaveCorrectly()
    {
        var (isoConn, b1, _, cash, _, _, exp) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserRole = AppRoles.Admin };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, ctx);

            // 125 Expense vouchers (Debit Normal) -> tests > 100 entries & continuous running balance across pages
            var list = new List<Voucher>(125);
            for (int i = 1; i <= 125; i++)
            {
                list.Add(MakeVoucher(
                    DbSeeder.DefaultTenantId,
                    b1.Id,
                    $"PV-2026-{i:D4}",
                    VoucherType.PV,
                    new DateOnly(2026, 12, (i % 28) + 1),
                    $"Expense #{i}",
                    VoucherStatus.Posted,
                    i == 120 ? "TARGET-REF-120" : null,
                    (exp.Id, 10m, 0m, i == 120 ? "SpecialExpenseMemo" : null),
                    (cash.Id, 0m, 10m, null)));
            }
            db.Vouchers.AddRange(list);
            await db.SaveChangesAsync();

            var svc = new AccountingService(db, ctx);

            // Page 2 with PageSize 50 => entries 51..100, full totals remain 1250
            var page2 = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(
                AccountCode: "5010",
                Page: 2,
                PageSize: 50));

            Assert.True(page2.Success);
            Assert.Equal(125, page2.TotalCount);
            Assert.Equal(3, page2.TotalPages);
            Assert.Equal(50, page2.Entries.Count);
            Assert.Equal(1250m, page2.TotalDebit);
            Assert.Equal(0m, page2.TotalCredit);
            Assert.Equal(1250m, page2.ClosingBalance);
            Assert.Equal(510m, page2.Entries[0].RunningBalance);
            Assert.Equal(1000m, page2.Entries[^1].RunningBalance);

            // Search by ReferenceNo
            var searchRes = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(
                AccountCode: "5010",
                Search: "TARGET-REF-120"));
            Assert.True(searchRes.Success);
            Assert.Single(searchRes.Entries);
            Assert.Equal("PV-2026-0120", searchRes.Entries[0].VoucherNo);

            // Invalid date range
            var badDate = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(
                AccountCode: "5010",
                FromDate: new DateOnly(2026, 12, 20),
                ToDate: new DateOnly(2026, 12, 10)));
            Assert.False(badDate.Success);
            Assert.Equal(400, badDate.StatusCode);

            // Missing & inactive account fail closed
            var missing = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(AccountCode: "9999"));
            Assert.False(missing.Success);
            Assert.Equal(400, missing.StatusCode);

            var expEntity = await db.ChartOfAccounts.FirstAsync(c => c.Id == exp.Id);
            expEntity.IsActive = false;
            await db.SaveChangesAsync();

            var inactive = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(AccountCode: "5010"));
            Assert.False(inactive.Success);
            Assert.Equal(400, inactive.StatusCode);

            // CreateCoaAccountAsync validation & duplicate conflict
            var created = await svc.CreateCoaAccountAsync(new CreateCoaRequest("5099", "Conveyance", null, AccountCategory.Expense));
            Assert.True(created.Success);
            var dup = await svc.CreateCoaAccountAsync(new CreateCoaRequest("5099", "Duplicate", null, AccountCategory.Expense));
            Assert.False(dup.Success);
            Assert.Equal(409, dup.StatusCode);
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }
}
