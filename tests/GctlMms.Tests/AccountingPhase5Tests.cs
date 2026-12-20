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

public class AccountingPhase5Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "bk-user";
        public string? UserName { get; set; } = "bkuser";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private static async Task<(string ConnStr, Branch B1, Branch B2, Branch B3, ChartOfAccount Cash1010, ChartOfAccount Bank1020)> CreateIsolatedLocalDbAsync()
    {
        var dbName = $"GctlMmsDb_BkTest_{Guid.NewGuid():N}";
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

        var b1 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-01", ShortCode = "DHK", NameEn = "Dhaka Branch", NameBn = "ঢাকা", IsActive = true };
        var b2 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-02", ShortCode = "CTG", NameEn = "Chattogram Branch", NameBn = "চট্টগ্রাম", IsActive = true };
        var b3 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-03", ShortCode = "SYL", NameEn = "Sylhet Branch", NameBn = "সিলেট", IsActive = true };
        db.Branches.AddRange(b1, b2, b3);

        var cash = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", NameBn = "নগদ", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true };
        var bank = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1020", NameEn = "Cash at Bank", NameBn = "ব্যাংক", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true };
        db.ChartOfAccounts.AddRange(cash, bank);
        await db.SaveChangesAsync();

        return (isoConn, b1, b2, b3, cash, bank);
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
    public async Task BankTransactions_DepositWithdrawalTransfer_And_ValidationWork()
    {
        var (isoConn, b1, _, _, _, bank) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserName = "bk-admin", UserRole = AppRoles.Admin };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, ctx);
            var svc = new AccountingService(db, ctx);

            // Validation failures
            Assert.Equal(400, (await svc.PostBankTransactionAsync(new PostBankTransactionRequest("Invalid", "BNK-01", null, 100m, null, "Bad"))).StatusCode);
            Assert.Equal(400, (await svc.PostBankTransactionAsync(new PostBankTransactionRequest("Deposit", "BNK-01", null, 0m, null, "Zero"))).StatusCode);
            Assert.Equal(400, (await svc.PostBankTransactionAsync(new PostBankTransactionRequest("Deposit", "BNK-01", null, 100m, null, "   "))).StatusCode);
            Assert.Equal(400, (await svc.PostBankTransactionAsync(new PostBankTransactionRequest("Withdrawal", "BNK-01", null, 100m, null, "Overdraw"))).StatusCode);
            Assert.Equal(400, (await svc.PostBankTransactionAsync(new PostBankTransactionRequest("Transfer", "BNK-01", "BNK-01", 100m, null, "Same bank"))).StatusCode);

            // Deposit 5000 into BNK-01 (Dr 1020, Cr 1010)
            var dep = await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                "Deposit", "BNK-01", null, 5000m, new DateOnly(2026, 12, 18), "Cash deposit slip #1", "BK-REF-1"));
            Assert.True(dep.Success);
            Assert.StartsWith("CV-", dep.VoucherNo);

            // Duplicate ReferenceNo rejected (409)
            Assert.Equal(409, (await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                "Deposit", "BNK-01", null, 100m, new DateOnly(2026, 12, 18), "Dup", "BK-REF-1"))).StatusCode);

            // Withdrawal 1200 from BNK-01 (Dr 1010, Cr 1020)
            var wdr = await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                "Withdrawal", "BNK-01", null, 1200m, new DateOnly(2026, 12, 19), "Cheque #881"));
            Assert.True(wdr.Success);

            // Transfer 800 from BNK-01 to BNK-02 (Dr 1020, Cr 1020)
            var trf = await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                "Transfer", "BNK-01", "BNK-02", 800m, new DateOnly(2026, 12, 19), "Inter-branch transfer"));
            Assert.True(trf.Success);

            // Verify balances: BNK-01 = 5000 - 1200 - 800 = 3000; BNK-02 = 800
            var res = await svc.GetBankTransactionsAsync(new BankTransactionFilterRequest());
            Assert.True(res.Success);
            Assert.Equal(3000m, res.BankAccounts.First(b => b.Code == "BNK-01").Balance);
            Assert.Equal(800m, res.BankAccounts.First(b => b.Code == "BNK-02").Balance);
            Assert.Equal(3, res.TotalCount);

            // Cash Book (1010) reflects -5000 + 1200 = -3800; General Ledger (1020) reflects +3800
            var cb = await svc.GetCashBookAsync(new CashBookFilterRequest());
            Assert.Equal(-3800m, cb.ClosingBalance);
            var glBank = await svc.GetGeneralLedgerAsync(new GeneralLedgerFilterRequest(AccountCode: "1020"));
            Assert.Equal(3800m, glBank.ClosingBalance);

            // Missing/inactive 1020 fails closed
            var bankEntity = await db.ChartOfAccounts.FirstAsync(c => c.Id == bank.Id);
            bankEntity.IsActive = false;
            await db.SaveChangesAsync();
            Assert.Equal(400, (await svc.GetBankTransactionsAsync(new BankTransactionFilterRequest())).StatusCode);
            Assert.Equal(400, (await svc.PostBankTransactionAsync(new PostBankTransactionRequest("Deposit", "BNK-01", null, 100m, null, "Fail"))).StatusCode);
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task BankTransactions_DraftExclusion_Reversal_BranchIsolation_And_ConcurrentWithdrawalSafety()
    {
        var (isoConn, b1, b2, _, _, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var makerCtx = new StubTenantContext { UserName = "bk-maker", UserRole = AppRoles.Cashier, BranchId = b1.Id };
            var checkerCtx = new StubTenantContext { UserName = "bk-checker", UserRole = AppRoles.Accountant };

            Guid draftId;
            await using (var db = new AppDbContext(opts, makerCtx))
            {
                var svc = new AccountingService(db, makerCtx);

                // Save Draft Deposit -> excluded from Bank balance
                var draft = await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                    "Deposit", "BNK-01", null, 1000m, new DateOnly(2026, 12, 18), "Draft deposit", null, SaveAsDraft: true));
                Assert.True(draft.Success);
                Assert.Equal("Draft", draft.Status);
                draftId = draft.VoucherId!.Value;

                var stateBefore = await svc.GetBankTransactionsAsync(new BankTransactionFilterRequest());
                Assert.Equal(0m, stateBefore.BankAccounts.First(b => b.Code == "BNK-01").Balance);

                // Branch-locked user cannot access or post for BNK-02 (BR-02)
                Assert.Equal(403, (await svc.GetBankTransactionsAsync(new BankTransactionFilterRequest(BranchId: b2.Id))).StatusCode);
                Assert.Equal(403, (await svc.PostBankTransactionAsync(new PostBankTransactionRequest("Deposit", "BNK-02", null, 100m, null, "Cross"))).StatusCode);

                var mvc = new AccountingMvcController(db, makerCtx, svc);
                Assert.IsType<ForbidResult>(await mvc.Index(tab: "bank", branchId: b2.Id));

                var api = new AccountingController(db, makerCtx, svc);
                var apiRes = Assert.IsType<ObjectResult>(await api.GetBankTransactions(b2.Id, null, null, null, null));
                Assert.Equal(403, apiRes.StatusCode);
            }

            // Checker posts Draft -> BNK-01 balance becomes 1000
            await using (var db = new AppDbContext(opts, checkerCtx))
            {
                var svc = new AccountingService(db, checkerCtx);
                Assert.True((await svc.PostDraftVoucherAsync(draftId)).Success);
                var stateAfter = await svc.GetBankTransactionsAsync(new BankTransactionFilterRequest());
                Assert.Equal(1000m, stateAfter.BankAccounts.First(b => b.Code == "BNK-01").Balance);
            }

            // Concurrent withdrawals of 700 each against balance 1000 -> only 1 succeeds!
            async Task<VoucherOperationResultDto> ConcurrentWithdraw(int i)
            {
                var ctx = new StubTenantContext { UserName = $"bk-w-{i}", UserRole = AppRoles.Accountant };
                await using var db = new AppDbContext(opts, ctx);
                var svc = new AccountingService(db, ctx);
                return await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                    "Withdrawal", "BNK-01", null, 700m, new DateOnly(2026, 12, 19), $"Concurrent Wdr {i}"));
            }

            var wdrResults = await Task.WhenAll(ConcurrentWithdraw(1), ConcurrentWithdraw(2));
            Assert.Equal(1, wdrResults.Count(r => r.Success));
            Assert.Equal(1, wdrResults.Count(r => !r.Success));

            await using (var db = new AppDbContext(opts, checkerCtx))
            {
                var svc = new AccountingService(db, checkerCtx);
                var stateFinal = await svc.GetBankTransactionsAsync(new BankTransactionFilterRequest(TxType: "Withdrawal"));
                Assert.Equal(300m, stateFinal.BankAccounts.First(b => b.Code == "BNK-01").Balance);
                Assert.Single(stateFinal.Transactions);

                // Reversal of Deposit by a third actor reduces balance cleanly
                var adminCtx = new StubTenantContext { UserName = "bk-auditor", UserRole = AppRoles.Admin };
                await using var audDb = new AppDbContext(opts, adminCtx);
                var audSvc = new AccountingService(audDb, adminCtx);
                var rev = await audSvc.ReverseVoucherAsync(draftId, new ReverseVoucherRequest("Audit reversal"));
                Assert.True(rev.Success);

                var stateRev = await audSvc.GetBankTransactionsAsync(new BankTransactionFilterRequest());
                Assert.Equal(-700m, stateRev.BankAccounts.First(b => b.Code == "BNK-01").Balance);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }
}
