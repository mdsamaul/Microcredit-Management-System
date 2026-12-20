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

    private static async Task<(string ConnStr, Branch B1, Branch B2, Branch B3, ChartOfAccount Cash1010, ChartOfAccount Bank1020, ChartOfAccount Capital3010)> CreateIsolatedLocalDbAsync()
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
        var cap = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "3010", NameEn = "Institutional Capital", NameBn = "মূলধন", Category = AccountCategory.Equity, IsSystemAccount = true, IsActive = true };
        db.ChartOfAccounts.AddRange(cash, bank, cap);
        await db.SaveChangesAsync();

        return (isoConn, b1, b2, b3, cash, bank, cap);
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
    public async Task BankTransactions_DepositWithdrawalSameBranchTransfer_And_ValidationWork()
    {
        var (isoConn, b1, b2, _, _, bank, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserName = "bk-admin", UserRole = AppRoles.Admin };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, ctx);
            var svc = new AccountingService(db, ctx);

            // Register BNK-01 unverified first -> posting must fail until verified
            var unv = await svc.CreateBankAccountAsync(new CreateBankAccountRequest(b1.Id, "Sonali Bank PLC", "0104-0001", "Motijheel Br.", IsVerified: false));
            Assert.True(unv.Success);
            Assert.Equal("BNK-01", unv.Code);
            Assert.Equal(400, (await svc.PostBankTransactionAsync(new PostBankTransactionRequest("Deposit", "BNK-01", null, 500m, null, "Unverified"))).StatusCode);

            Assert.True((await svc.VerifyBankAccountAsync(unv.BankAccountId!.Value)).Success);
            var bnk2 = await svc.CreateBankAccountAsync(new CreateBankAccountRequest(b1.Id, "Dutch-Bangla Bank PLC", "1151-0002", "Gulshan Br.", IsVerified: true));
            Assert.True(bnk2.Success);
            Assert.Equal("BNK-02", bnk2.Code);

            var bnk3 = await svc.CreateBankAccountAsync(new CreateBankAccountRequest(b2.Id, "Islami Bank PLC", "2050-0003", "Agrabad Br.", IsVerified: true));
            Assert.True(bnk3.Success);
            Assert.Equal("BNK-03", bnk3.Code);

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

            // Cross-branch transfer BNK-01 (BR-01) -> BNK-03 (BR-02) fails closed (no inter-branch GL config)
            var crossTrf = await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                "Transfer", "BNK-01", "BNK-03", 500m, new DateOnly(2026, 12, 18), "Cross-branch attempt"));
            Assert.False(crossTrf.Success);
            Assert.Equal(400, crossTrf.StatusCode);

            // Duplicate ReferenceNo rejected (409)
            Assert.Equal(409, (await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                "Deposit", "BNK-01", null, 100m, new DateOnly(2026, 12, 18), "Dup", "BK-REF-1"))).StatusCode);

            // Withdrawal 1200 from BNK-01 (Dr 1010, Cr 1020)
            var wdr = await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                "Withdrawal", "BNK-01", null, 1200m, new DateOnly(2026, 12, 19), "Cheque #881"));
            Assert.True(wdr.Success);

            // Same-branch Transfer 800 from BNK-01 to BNK-02 (Dr 1020, Cr 1020)
            var trf = await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                "Transfer", "BNK-01", "BNK-02", 800m, new DateOnly(2026, 12, 19), "Same-branch transfer"));
            Assert.True(trf.Success);

            // Verify balances: BNK-01 = 5000 - 1200 - 800 = 3000; BNK-02 = 800; BNK-03 = 0
            var res = await svc.GetBankTransactionsAsync(new BankTransactionFilterRequest());
            Assert.True(res.Success);
            Assert.Equal(3000m, res.BankAccounts.First(b => b.Code == "BNK-01").Balance);
            Assert.Equal(800m, res.BankAccounts.First(b => b.Code == "BNK-02").Balance);
            Assert.Equal(0m, res.BankAccounts.First(b => b.Code == "BNK-03").Balance);
            Assert.Equal(3800m, res.GlBankBalance);
            Assert.Equal(3800m, res.AllocatedSubledgerBalance);
            Assert.Equal(0m, res.UnallocatedReconciliationBalance);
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
        var (isoConn, b1, b2, _, _, _, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var adminInitCtx = new StubTenantContext { UserName = "bk-init", UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, adminInitCtx))
            {
                var svc = new AccountingService(db, adminInitCtx);
                Assert.True((await svc.CreateBankAccountAsync(new CreateBankAccountRequest(b1.Id, "Sonali Bank PLC", "0104-1001", "Motijheel", IsVerified: true))).Success);
                Assert.True((await svc.CreateBankAccountAsync(new CreateBankAccountRequest(b2.Id, "Dutch-Bangla Bank PLC", "1151-2002", "Agrabad", IsVerified: true))).Success);
            }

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
            var winningWdrId = wdrResults.First(r => r.Success).VoucherId!.Value;

            await using (var db = new AppDbContext(opts, checkerCtx))
            {
                var svc = new AccountingService(db, checkerCtx);
                var stateFinal = await svc.GetBankTransactionsAsync(new BankTransactionFilterRequest(TxType: "Withdrawal"));
                Assert.Equal(300m, stateFinal.BankAccounts.First(b => b.Code == "BNK-01").Balance);
                Assert.Single(stateFinal.Transactions);

                // Reversing the 1000 Deposit while only 300 remains must fail closed (400) to prevent negative bank balance
                var adminCtx = new StubTenantContext { UserName = "bk-auditor", UserRole = AppRoles.Admin };
                await using var audDb = new AppDbContext(opts, adminCtx);
                var audSvc = new AccountingService(audDb, adminCtx);
                var blockedRev = await audSvc.ReverseVoucherAsync(draftId, new ReverseVoucherRequest("Premature reversal"));
                Assert.False(blockedRev.Success);
                Assert.Equal(400, blockedRev.StatusCode);

                // Reverse the 700 Withdrawal -> BNK-01 restored to 1000; then reverse the 1000 Deposit -> BNK-01 = 0
                Assert.True((await audSvc.ReverseVoucherAsync(winningWdrId, new ReverseVoucherRequest("Reverse withdrawal"))).Success);
                var afterWdrRev = await audSvc.GetBankTransactionsAsync(new BankTransactionFilterRequest());
                Assert.Equal(1000m, afterWdrRev.BankAccounts.First(b => b.Code == "BNK-01").Balance);

                Assert.True((await audSvc.ReverseVoucherAsync(draftId, new ReverseVoucherRequest("Reverse deposit"))).Success);
                var afterDepRev = await audSvc.GetBankTransactionsAsync(new BankTransactionFilterRequest());
                Assert.Equal(0m, afterDepRev.BankAccounts.First(b => b.Code == "BNK-01").Balance);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task BankTransactions_UnallocatedOpeningBalance_Unrelated1020Isolation_And_RemarksSpoofing()
    {
        var (isoConn, b1, _, _, _, bank1020, cap3010) = await CreateIsolatedLocalDbAsync();
        try
        {
            var ctx = new StubTenantContext { UserName = "bk-admin", UserRole = AppRoles.Admin };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, ctx);
            var svc = new AccountingService(db, ctx);

            // Seed historical opening balance JV-2026-0001 (৳1,000,000 on 1020) and an unrelated module 1020 posting (৳50,000)
            db.Vouchers.Add(new Voucher
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = b1.Id,
                VoucherNo = "JV-2026-0001",
                VoucherType = VoucherType.JV,
                PostingDate = new DateOnly(2026, 7, 1),
                Narration = "Opening institutional capital & initial cash/bank balances",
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
            db.Vouchers.Add(new Voucher
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = b1.Id,
                VoucherNo = "RV-2026-0099",
                VoucherType = VoucherType.RV,
                PostingDate = new DateOnly(2026, 12, 10),
                Narration = "Unrelated Loan/Savings 1020 posting",
                TotalDebit = 50_000m,
                TotalCredit = 50_000m,
                Status = VoucherStatus.Posted,
                PostedBy = "loan-user",
                Lines = new List<VoucherLine>
                {
                    new() { TenantId = DbSeeder.DefaultTenantId, AccountId = bank1020.Id, Debit = 50_000m, Credit = 0m, Memo = "Bank receipt" },
                    new() { TenantId = DbSeeder.DefaultTenantId, AccountId = cap3010.Id, Debit = 0m, Credit = 50_000m, Memo = "Offset" }
                }
            });
            await db.SaveChangesAsync();

            Assert.True((await svc.CreateBankAccountAsync(new CreateBankAccountRequest(b1.Id, "Sonali Bank PLC", "0104-9001", "Motijheel", IsVerified: true))).Success);
            Assert.True((await svc.CreateBankAccountAsync(new CreateBankAccountRequest(b1.Id, "Dutch-Bangla Bank PLC", "1151-9002", "Gulshan", IsVerified: true))).Success);

            var before = await svc.GetBankTransactionsAsync(new BankTransactionFilterRequest());
            Assert.Equal(0m, before.BankAccounts.First(b => b.Code == "BNK-01").Balance);
            Assert.Equal(0m, before.BankAccounts.First(b => b.Code == "BNK-02").Balance);
            Assert.Equal(1_050_000m, before.GlBankBalance);
            Assert.Equal(0m, before.AllocatedSubledgerBalance);
            Assert.Equal(1_050_000m, before.UnallocatedReconciliationBalance);
            Assert.Empty(before.Transactions);

            // Deposit 20,000 into BNK-01 with remarks containing BNK-02's bank name -> must NOT affect BNK-02!
            var dep = await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                "Deposit", "BNK-01", null, 20_000m, new DateOnly(2026, 12, 20), "Note mentioning Dutch-Bangla Bank PLC"));
            Assert.True(dep.Success);

            var after = await svc.GetBankTransactionsAsync(new BankTransactionFilterRequest());
            Assert.Equal(20_000m, after.BankAccounts.First(b => b.Code == "BNK-01").Balance);
            Assert.Equal(0m, after.BankAccounts.First(b => b.Code == "BNK-02").Balance);
            Assert.Equal(1_070_000m, after.GlBankBalance);
            Assert.Equal(20_000m, after.AllocatedSubledgerBalance);
            Assert.Equal(1_050_000m, after.UnallocatedReconciliationBalance);
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task BankTransactions_InterBankTransferReversal_RestoresBothBankBalances_And_ReconcilesGl()
    {
        var (isoConn, b1, _, _, _, _, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var makerCtx = new StubTenantContext { UserName = "bk-maker", UserRole = AppRoles.Accountant };
            Guid trfVoucherId;

            await using (var db = new AppDbContext(opts, makerCtx))
            {
                var svc = new AccountingService(db, makerCtx);
                Assert.True((await svc.CreateBankAccountAsync(new CreateBankAccountRequest(b1.Id, "Sonali Bank PLC", "0104-7001", "Motijheel", IsVerified: true))).Success);
                Assert.True((await svc.CreateBankAccountAsync(new CreateBankAccountRequest(b1.Id, "Dutch-Bangla Bank PLC", "1151-7002", "Gulshan", IsVerified: true))).Success);

                Assert.True((await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                    "Deposit", "BNK-01", null, 10_000m, new DateOnly(2026, 12, 18), "Initial verified deposit"))).Success);

                var trf = await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                    "Transfer", "BNK-01", "BNK-02", 4_000m, new DateOnly(2026, 12, 19), "Fund shift"));
                Assert.True(trf.Success);
                trfVoucherId = trf.VoucherId!.Value;

                var mid = await svc.GetBankTransactionsAsync(new BankTransactionFilterRequest());
                Assert.Equal(6_000m, mid.BankAccounts.First(b => b.Code == "BNK-01").Balance);
                Assert.Equal(4_000m, mid.BankAccounts.First(b => b.Code == "BNK-02").Balance);
                Assert.Equal(10_000m, mid.GlBankBalance);
                Assert.Equal(10_000m, mid.AllocatedSubledgerBalance);
                Assert.Equal(0m, mid.UnallocatedReconciliationBalance);
            }

            // Checker reverses the Inter-Bank Transfer -> BNK-01 must restore to 10,000 and BNK-02 to 0
            var checkerCtx = new StubTenantContext { UserName = "bk-checker", UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, checkerCtx))
            {
                var svc = new AccountingService(db, checkerCtx);
                var rev = await svc.ReverseVoucherAsync(trfVoucherId, new ReverseVoucherRequest("Transfer entered in error"));
                Assert.True(rev.Success);

                var afterRev = await svc.GetBankTransactionsAsync(new BankTransactionFilterRequest());
                Assert.Equal(10_000m, afterRev.BankAccounts.First(b => b.Code == "BNK-01").Balance);
                Assert.Equal(0m, afterRev.BankAccounts.First(b => b.Code == "BNK-02").Balance);
                Assert.Equal(10_000m, afterRev.GlBankBalance);
                Assert.Equal(10_000m, afterRev.AllocatedSubledgerBalance);
                Assert.Equal(0m, afterRev.UnallocatedReconciliationBalance);

                // Repeated reversal of the original voucher and reversal of the reversing voucher are both rejected
                var repOrig = await svc.ReverseVoucherAsync(trfVoucherId, new ReverseVoucherRequest("Duplicate reversal"));
                Assert.False(repOrig.Success);
                Assert.Equal(400, repOrig.StatusCode);

                var repRev = await svc.ReverseVoucherAsync(rev.VoucherId!.Value, new ReverseVoucherRequest("Reverse the reversal"));
                Assert.False(repRev.Success);
                Assert.Equal(400, repRev.StatusCode);

                var afterRep = await svc.GetBankTransactionsAsync(new BankTransactionFilterRequest());
                Assert.Equal(10_000m, afterRep.BankAccounts.First(b => b.Code == "BNK-01").Balance);
                Assert.Equal(0m, afterRep.BankAccounts.First(b => b.Code == "BNK-02").Balance);
                Assert.Equal(3, await db.Vouchers.CountAsync());
                Assert.Equal(5, await db.BankTransactions.CountAsync());
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task BankTransactions_DraftEditProtection_OrdinaryDraftEditable_And_BankAccountAuthorization()
    {
        var (isoConn, b1, _, _, cash1010, bank1020, cap3010) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var ctx = new StubTenantContext { UserName = "bk-admin", UserRole = AppRoles.Admin };
            await using var db = new AppDbContext(opts, ctx);
            var svc = new AccountingService(db, ctx);

            var acc1 = await svc.CreateBankAccountAsync(new CreateBankAccountRequest(b1.Id, "Sonali Bank PLC", "0104-8888", "Motijheel", IsVerified: true));
            Assert.True(acc1.Success);

            // Duplicate AccountNo rejected (400)
            var dupAcc = await svc.CreateBankAccountAsync(new CreateBankAccountRequest(b1.Id, "Sonali Bank PLC", "0104-8888", "Another Br", IsVerified: true));
            Assert.False(dupAcc.Success);
            Assert.Equal(400, dupAcc.StatusCode);

            // 1. Draft Voucher linked to BankTransaction cannot be edited via UpdateDraftVoucherAsync (400)
            var bkDraft = await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                "Deposit", "BNK-01", null, 5000m, new DateOnly(2026, 12, 18), "Bank draft", null, SaveAsDraft: true));
            Assert.True(bkDraft.Success);
            var bkDraftId = bkDraft.VoucherId!.Value;

            var editAttempt = await svc.UpdateDraftVoucherAsync(bkDraftId, new CreateVoucherRequest(
                b1.Id,
                VoucherType.CV,
                new DateOnly(2026, 12, 19),
                "Tampered amount",
                null,
                new List<VoucherLineInput>
                {
                    new(bank1020.Id, 9000m, 0m, "Tampered Dr"),
                    new(cash1010.Id, 0m, 9000m, "Tampered Cr")
                }));
            Assert.False(editAttempt.Success);
            Assert.Equal(400, editAttempt.StatusCode);

            // Verify API endpoint also returns 400 and all entities remain unchanged
            var api = new AccountingController(db, ctx, svc);
            var apiEditRes = await api.UpdateDraftVoucher(bkDraftId, new CreateVoucherRequest(
                b1.Id, VoucherType.CV, new DateOnly(2026, 12, 19), "Tampered API", null,
                new List<VoucherLineInput> { new(bank1020.Id, 9000m, 0m, "Dr"), new(cash1010.Id, 0m, 9000m, "Cr") }));
            Assert.IsType<BadRequestObjectResult>(apiEditRes);

            var unchangedVoucher = await db.Vouchers.AsNoTracking().Include(v => v.Lines).FirstAsync(v => v.Id == bkDraftId);
            Assert.Equal(5000m, unchangedVoucher.TotalDebit);
            Assert.Equal(5000m, unchangedVoucher.TotalCredit);
            Assert.All(unchangedVoucher.Lines, l => Assert.Equal(5000m, l.Debit > 0 ? l.Debit : l.Credit));
            var unchangedBt = await db.BankTransactions.AsNoTracking().SingleAsync(bt => bt.VoucherId == bkDraftId);
            Assert.Equal(5000m, unchangedBt.Debit);

            // 2. Ordinary Draft Voucher without BankTransactions remains editable
            var ordDraft = await svc.SaveDraftVoucherAsync(new CreateVoucherRequest(
                b1.Id, VoucherType.JV, new DateOnly(2026, 12, 18), "Ordinary draft", null,
                new List<VoucherLineInput>
                {
                    new(cash1010.Id, 1000m, 0m, "Dr"),
                    new(cap3010.Id, 0m, 1000m, "Cr")
                }));
            Assert.True(ordDraft.Success);

            var ordEdit = await svc.UpdateDraftVoucherAsync(ordDraft.VoucherId!.Value, new CreateVoucherRequest(
                b1.Id, VoucherType.JV, new DateOnly(2026, 12, 19), "Updated ordinary draft", null,
                new List<VoucherLineInput>
                {
                    new(cash1010.Id, 2500m, 0m, "Dr updated"),
                    new(cap3010.Id, 0m, 2500m, "Cr updated")
                }));
            Assert.True(ordEdit.Success);
            Assert.Equal(2500m, ordEdit.TotalDebit);

            // 3. Cashier is excluded from CreateBankAccount & VerifyBankAccount [Authorize(Roles)] on API and MVC
            var apiCreateAttr = typeof(AccountingController).GetMethod(nameof(AccountingController.CreateBankAccount))!
                .GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true)
                .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().Single();
            var apiVerifyAttr = typeof(AccountingController).GetMethod(nameof(AccountingController.VerifyBankAccount))!
                .GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true)
                .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().Single();
            var mvcCreateAttr = typeof(AccountingMvcController).GetMethod(nameof(AccountingMvcController.CreateBankAccount))!
                .GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true)
                .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().Single();
            var mvcVerifyAttr = typeof(AccountingMvcController).GetMethod(nameof(AccountingMvcController.VerifyBankAccount))!
                .GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true)
                .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().Single();

            foreach (var attr in new[] { apiCreateAttr, apiVerifyAttr, mvcCreateAttr, mvcVerifyAttr })
            {
                Assert.DoesNotContain(AppRoles.Cashier, attr.Roles!, StringComparison.OrdinalIgnoreCase);
                Assert.Contains(AppRoles.Admin, attr.Roles!, StringComparison.OrdinalIgnoreCase);
                Assert.Contains(AppRoles.Accountant, attr.Roles!, StringComparison.OrdinalIgnoreCase);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task BankTransactions_ConcurrentSameBankTransfer_PreventsOverdraft()
    {
        var (isoConn, b1, _, _, _, _, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var initCtx = new StubTenantContext { UserName = "bk-init", UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, initCtx))
            {
                var svc = new AccountingService(db, initCtx);
                Assert.True((await svc.CreateBankAccountAsync(new CreateBankAccountRequest(b1.Id, "Sonali Bank PLC", "0104-5551", "Motijheel", IsVerified: true))).Success);
                Assert.True((await svc.CreateBankAccountAsync(new CreateBankAccountRequest(b1.Id, "Dutch-Bangla Bank PLC", "1151-5552", "Gulshan", IsVerified: true))).Success);
                Assert.True((await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                    "Deposit", "BNK-01", null, 1000m, new DateOnly(2026, 12, 18), "Seed balance"))).Success);
            }

            async Task<VoucherOperationResultDto> ConcurrentTransfer(int i)
            {
                var ctx = new StubTenantContext { UserName = $"bk-trf-{i}", UserRole = AppRoles.Accountant };
                await using var db = new AppDbContext(opts, ctx);
                var svc = new AccountingService(db, ctx);
                return await svc.PostBankTransactionAsync(new PostBankTransactionRequest(
                    "Transfer", "BNK-01", "BNK-02", 700m, new DateOnly(2026, 12, 19), $"Concurrent transfer {i}"));
            }

            var results = await Task.WhenAll(ConcurrentTransfer(1), ConcurrentTransfer(2));
            Assert.Equal(1, results.Count(r => r.Success));
            Assert.Equal(1, results.Count(r => !r.Success));

            await using (var db = new AppDbContext(opts, initCtx))
            {
                var svc = new AccountingService(db, initCtx);
                var state = await svc.GetBankTransactionsAsync(new BankTransactionFilterRequest());
                Assert.Equal(300m, state.BankAccounts.First(b => b.Code == "BNK-01").Balance);
                Assert.Equal(700m, state.BankAccounts.First(b => b.Code == "BNK-02").Balance);
                Assert.Equal(1000m, state.GlBankBalance);
                Assert.Equal(1000m, state.AllocatedSubledgerBalance);
                Assert.Equal(0m, state.UnallocatedReconciliationBalance);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }
}
