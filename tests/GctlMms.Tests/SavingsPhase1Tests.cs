using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Web.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace GctlMms.Tests;

public class SavingsPhase1Tests
{
    private static readonly string ConnStr = BuildConnStr();

    private static string BuildConnStr()
    {
        var cfg = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .Build();
        return cfg.GetConnectionString("DefaultConnection")
            ?? "Server=192.168.0.221,1433;Database=GctlMmsDb;User Id=sa;Password=123;TrustServerCertificate=True;Encrypt=False;";
    }

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "sav-user";
        public string? UserName { get; set; } = "savuser";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private static AppDbContext CreateDbContext(ITenantContext tenant)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(ConnStr).Options;
        return new AppDbContext(opts, tenant);
    }

    private static async Task<(string ConnStr, Branch Branch, Member Member)> CreateIsolatedLocalDbAsync()
    {
        var dbName = $"GctlMmsDb_SavTest_{Guid.NewGuid():N}";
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
            CurrencyCode = "BDT",
            CurrencySymbol = "৳",
            FiscalYear = "FY 2026-27",
            IsActive = true
        });
        var branch = new Branch
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchCode = "BR-01",
            ShortCode = "DHK",
            NameEn = "Dhaka Branch",
            NameBn = "ঢাকা শাখা",
            Address = "Dhaka",
            Phone = "01700000000",
            ManagerName = "Manager",
            IsActive = true
        };
        var member = new Member
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch.Id,
            MemberCode = "MEM-0001",
            FullName = "Fatema Begum",
            FatherOrSpouseName = "Father",
            DateOfBirth = new DateOnly(1990, 1, 1),
            Occupation = "Trader",
            Phone = "01711000000",
            PresentAddress = "Dhaka",
            PermanentAddress = "Dhaka",
            NidNumber = "1234567890",
            Status = MemberStatus.Active,
            VerificationStatus = KycVerificationStatus.Verified
        };
        db.Branches.Add(branch);
        db.Members.Add(member);
        db.ChartOfAccounts.AddRange(
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", NameBn = "নগদ", Category = AccountCategory.Asset, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1020", NameEn = "Cash at Bank", NameBn = "ব্যাংক", Category = AccountCategory.Asset, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "2010", NameEn = "Member Savings Liability", NameBn = "সঞ্চয়", Category = AccountCategory.Liability, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5030", NameEn = "Savings Interest Expense", NameBn = "সুদ", Category = AccountCategory.Expense, IsActive = true }
        );
        await db.SaveChangesAsync();
        return (isoConn, branch, member);
    }

    private static AppDbContext CreateIsolatedDbContext(string isoConn, ITenantContext tenant)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
        return new AppDbContext(opts, tenant);
    }

    [Fact]
    public async Task Savings_Open_Deposit_Withdrawal_MakerChecker_Interest_And_Accounting_Work()
    {
        var (isoConn, branch, member) = await CreateIsolatedLocalDbAsync();
        var officerCtx = new StubTenantContext { BranchId = branch.Id, UserId = "off-1", UserName = "officer1", UserRole = AppRoles.LoanOfficer };
        var mgrCtx = new StubTenantContext { BranchId = branch.Id, UserId = "mgr-1", UserName = "manager1", UserRole = AppRoles.Manager };
        await using var db = CreateIsolatedDbContext(isoConn, officerCtx);
        try
        {
            var svcOfficer = new SavingsService(db, officerCtx);

            // 1. Open account with 1,000 initial Cash deposit -> Dr 1010, Cr 2010
            var openRes = await svcOfficer.OpenAccountAsync(
                new OpenSavingsAccountRequest(member.Id, SavingsAccountType.Weekly, 1000m, "Cash"),
                "Weekly");
            Assert.True(openRes.Succeeded);
            Assert.Equal(1000m, openRes.BalanceAfter);
            Assert.False(string.IsNullOrEmpty(openRes.VoucherNo));

            // 2. Bank deposit 500 -> Dr 1020, Cr 2010
            var depRes = await svcOfficer.DepositAsync(new SavingsDepositRequest(openRes.AccountId!.Value, 500m, "Bank"));
            Assert.True(depRes.Succeeded);
            Assert.Equal(1500m, depRes.BalanceAfter);

            // 3. Pending withdrawal reservation prevents overdraw
            var w1 = await svcOfficer.RequestWithdrawalAsync(new RequestWithdrawalDto(openRes.AccountId.Value, 1000m, "Family need"));
            Assert.True(w1.Succeeded);
            var wOver = await svcOfficer.RequestWithdrawalAsync(new RequestWithdrawalDto(openRes.AccountId.Value, 600m, "Exceeds available 500"));
            Assert.False(wOver.Succeeded);
            Assert.Equal(400, wOver.StatusCode);

            // 4. Maker-checker: self-approval rejected (403)
            var selfApprove = await svcOfficer.ReviewWithdrawalAsync(w1.RequestId!.Value, new ReviewWithdrawalDto(true, "Self"));
            Assert.False(selfApprove.Succeeded);
            Assert.Equal(403, selfApprove.StatusCode);

            // 5. Manager approves & disburses via Cash -> Dr 2010, Cr 1010
            await using var mgrDb = CreateIsolatedDbContext(isoConn, mgrCtx);
            var svcMgr = new SavingsService(mgrDb, mgrCtx);
            var appRes = await svcMgr.ReviewWithdrawalAsync(w1.RequestId.Value, new ReviewWithdrawalDto(true, "Approved"));
            Assert.True(appRes.Succeeded);

            var disbRes = await svcMgr.DisburseWithdrawalAsync(w1.RequestId.Value, "Cash");
            Assert.True(disbRes.Succeeded);
            Assert.Equal(500m, disbRes.BalanceAfter);

            // 6. Batch interest: 12% p.a. for 1 month on 500 = 5.00 -> Dr 5030, Cr 2010
            var intRes = await svcMgr.PostBatchInterestAsync(new PostSavingsInterestRequest(12m, 1, 500m));
            Assert.True(intRes.Succeeded);
            Assert.Equal(5m, intRes.Amount);

            var stmt = await svcMgr.GetStatementAsync(openRes.AccountId.Value);
            Assert.NotNull(stmt);
            Assert.Equal(505m, stmt!.Balance);
            Assert.Equal(4, stmt.Transactions.Count);

            // Verify all GL vouchers are balanced
            var vouchers = await mgrDb.Vouchers.AsNoTracking().Include(v => v.Lines).ToListAsync();
            Assert.Equal(4, vouchers.Count);
            Assert.All(vouchers, v => Assert.Equal(v.TotalDebit, v.TotalCredit));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task Savings_MissingCoa_FailsClosed_WithoutPartialMutation()
    {
        var (isoConn, branch, member) = await CreateIsolatedLocalDbAsync();
        var ctx = new StubTenantContext { BranchId = branch.Id, UserId = "u1", UserName = "u1", UserRole = AppRoles.Admin };
        await using var db = CreateIsolatedDbContext(isoConn, ctx);
        try
        {
            // Deactivate COA 2010
            var acc2010 = await db.ChartOfAccounts.SingleAsync(c => c.AccountCode == "2010");
            acc2010.IsActive = false;
            await db.SaveChangesAsync();

            var svc = new SavingsService(db, ctx);
            var openFail = await svc.OpenAccountAsync(new OpenSavingsAccountRequest(member.Id, SavingsAccountType.General, 500m, "Cash"));
            Assert.False(openFail.Succeeded);
            Assert.Equal(400, openFail.StatusCode);
            Assert.Empty(await db.SavingsAccounts.AsNoTracking().ToListAsync());
            Assert.Empty(await db.Vouchers.AsNoTracking().ToListAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task Savings_ConcurrentDeposits_AllocateUniqueRefsAndVouchers_WithExactBalance()
    {
        var (isoConn, branch, member) = await CreateIsolatedLocalDbAsync();
        var adminCtx = new StubTenantContext { BranchId = branch.Id, UserId = "adm", UserName = "adm", UserRole = AppRoles.Admin };
        await using var setupDb = CreateIsolatedDbContext(isoConn, adminCtx);
        try
        {
            var openRes = await new SavingsService(setupDb, adminCtx).OpenAccountAsync(
                new OpenSavingsAccountRequest(member.Id, SavingsAccountType.General, 1000m, "Cash"));
            Assert.True(openRes.Succeeded);
            var accId = openRes.AccountId!.Value;

            using var gate = new Barrier(2);
            var t1 = Task.Run(async () =>
            {
                var c = new StubTenantContext { BranchId = branch.Id, UserId = "c1", UserName = "c1", UserRole = AppRoles.Cashier };
                await using var d1 = CreateIsolatedDbContext(isoConn, c);
                gate.SignalAndWait();
                return await new SavingsService(d1, c).DepositAsync(new SavingsDepositRequest(accId, 200m, "Cash"));
            });
            var t2 = Task.Run(async () =>
            {
                var c = new StubTenantContext { BranchId = branch.Id, UserId = "c2", UserName = "c2", UserRole = AppRoles.Cashier };
                await using var d2 = CreateIsolatedDbContext(isoConn, c);
                gate.SignalAndWait();
                return await new SavingsService(d2, c).DepositAsync(new SavingsDepositRequest(accId, 300m, "Cash"));
            });

            var results = await Task.WhenAll(t1, t2);
            // At least one succeeds; if the second hits RowVersion concurrency, it returns controlled 409; no lost updates
            Assert.Contains(results, r => r.Succeeded);
            Assert.All(results.Where(r => !r.Succeeded), r => Assert.Equal(409, r.StatusCode));

            var expectedBal = 1000m + results.Where(r => r.Succeeded).Sum(r => r.Amount);
            var reloaded = await setupDb.SavingsAccounts.AsNoTracking().SingleAsync(a => a.Id == accId);
            Assert.Equal(expectedBal, reloaded.Balance);
        }
        finally
        {
            await setupDb.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task Savings_BranchIsolation_And_MvcAntiForgery_Verified()
    {
        await using var db = CreateDbContext(new StubTenantContext { UserRole = AppRoles.Admin });
        await using var tx = await db.Database.BeginTransactionAsync();

        var b1 = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var b2 = new Branch
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchCode = $"BR-SAV-{Random.Shared.Next(100, 999)}",
            ShortCode = "SAV",
            NameEn = "Other Branch",
            NameBn = "অন্য",
            Address = "Sylhet",
            Phone = "01788888888",
            ManagerName = "Mgr",
            IsActive = true
        };
        var m1 = new Member
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = b1.Id,
            MemberCode = $"MEM-S-{Random.Shared.Next(10000, 99999)}",
            FullName = "Branch1 Member",
            FatherOrSpouseName = "Father",
            DateOfBirth = new DateOnly(1990, 1, 1),
            Occupation = "Trader",
            Phone = "01711111111",
            PresentAddress = "Dhaka",
            PermanentAddress = "Dhaka",
            NidNumber = $"77{Random.Shared.Next(10000000, 99999999)}",
            Status = MemberStatus.Active,
            VerificationStatus = KycVerificationStatus.Verified
        };
        db.Branches.Add(b2);
        db.Members.Add(m1);
        await db.SaveChangesAsync();

        var adminSvc = new SavingsService(db, new StubTenantContext { BranchId = b1.Id, UserRole = AppRoles.Admin });
        var accRes = await adminSvc.OpenAccountAsync(new OpenSavingsAccountRequest(m1.Id, SavingsAccountType.General, 0m, "Cash"));
        Assert.True(accRes.Succeeded);

        var lockedSvc = new SavingsService(db, new StubTenantContext { BranchId = b2.Id, UserId = "b2", UserName = "b2", UserRole = AppRoles.Manager });
        Assert.Null(await lockedSvc.GetStatementAsync(accRes.AccountId!.Value));
        Assert.Equal(403, (await lockedSvc.DepositAsync(new SavingsDepositRequest(accRes.AccountId.Value, 100m, "Cash"))).StatusCode);
        Assert.Equal(403, (await lockedSvc.RequestWithdrawalAsync(new RequestWithdrawalDto(accRes.AccountId.Value, 50m, "Test"))).StatusCode);

        await tx.RollbackAsync();

        var postMethods = new[] { "OpenAccount", "Deposit", "PostBatchPeriodicDeposit", "RequestWithdrawal", "ApproveWithdrawal", "DisburseWithdrawal", "PostBatchInterest" };
        foreach (var name in postMethods)
        {
            var method = typeof(SavingsMvcController).GetMethod(name);
            Assert.NotNull(method);
            Assert.NotNull(method!.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), false).FirstOrDefault());
        }
    }

    [Fact]
    public async Task Savings_ConcurrentWithdrawalRequests_PreventOverReservation()
    {
        var (isoConn, branch, member) = await CreateIsolatedLocalDbAsync();
        var adminCtx = new StubTenantContext { BranchId = branch.Id, UserId = "adm", UserName = "adm", UserRole = AppRoles.Admin };
        await using var setupDb = CreateIsolatedDbContext(isoConn, adminCtx);
        try
        {
            var openRes = await new SavingsService(setupDb, adminCtx).OpenAccountAsync(
                new OpenSavingsAccountRequest(member.Id, SavingsAccountType.General, 1000m, "Cash"));
            Assert.True(openRes.Succeeded);
            var accId = openRes.AccountId!.Value;

            using var gate = new Barrier(2);
            var t1 = Task.Run(async () =>
            {
                var c = new StubTenantContext { BranchId = branch.Id, UserId = "o1", UserName = "o1", UserRole = AppRoles.LoanOfficer };
                await using var d1 = CreateIsolatedDbContext(isoConn, c);
                gate.SignalAndWait();
                return await new SavingsService(d1, c).RequestWithdrawalAsync(new RequestWithdrawalDto(accId, 800m, "Need 1"));
            });
            var t2 = Task.Run(async () =>
            {
                var c = new StubTenantContext { BranchId = branch.Id, UserId = "o2", UserName = "o2", UserRole = AppRoles.LoanOfficer };
                await using var d2 = CreateIsolatedDbContext(isoConn, c);
                gate.SignalAndWait();
                return await new SavingsService(d2, c).RequestWithdrawalAsync(new RequestWithdrawalDto(accId, 800m, "Need 2"));
            });

            var results = await Task.WhenAll(t1, t2);
            Assert.Single(results, r => r.Succeeded);
            Assert.Single(results, r => !r.Succeeded);
            Assert.Equal(400, results.Single(r => !r.Succeeded).StatusCode);

            var pendingTotal = await setupDb.SavingsWithdrawalRequests.AsNoTracking()
                .Where(w => w.SavingsAccountId == accId && w.Status == WithdrawalRequestStatus.Pending)
                .SumAsync(w => w.Amount);
            Assert.Equal(800m, pendingTotal);
        }
        finally
        {
            await setupDb.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task Savings_WithdrawalApproval_ReChecksBalanceAndActiveStatus_And_HandlesConcurrentApproval()
    {
        var (isoConn, branch, member) = await CreateIsolatedLocalDbAsync();
        var officerCtx = new StubTenantContext { BranchId = branch.Id, UserId = "off", UserName = "off", UserRole = AppRoles.LoanOfficer };
        var mgrCtx = new StubTenantContext { BranchId = branch.Id, UserId = "mgr", UserName = "mgr", UserRole = AppRoles.Manager };
        await using var setupDb = CreateIsolatedDbContext(isoConn, officerCtx);
        try
        {
            var openRes = await new SavingsService(setupDb, officerCtx).OpenAccountAsync(
                new OpenSavingsAccountRequest(member.Id, SavingsAccountType.General, 1000m, "Cash"));
            Assert.True(openRes.Succeeded);
            var accId = openRes.AccountId!.Value;

            var reqRes = await new SavingsService(setupDb, officerCtx).RequestWithdrawalAsync(new RequestWithdrawalDto(accId, 600m, "Medical"));
            Assert.True(reqRes.Succeeded);
            var reqId = reqRes.RequestId!.Value;

            // Inactive account blocks approval (400)
            var acc = await setupDb.SavingsAccounts.SingleAsync(a => a.Id == accId);
            acc.IsActive = false;
            await setupDb.SaveChangesAsync();

            await using (var mgrDb = CreateIsolatedDbContext(isoConn, mgrCtx))
            {
                var inactiveApprove = await new SavingsService(mgrDb, mgrCtx).ReviewWithdrawalAsync(reqId, new ReviewWithdrawalDto(true, "Try inactive"));
                Assert.False(inactiveApprove.Succeeded);
                Assert.Equal(400, inactiveApprove.StatusCode);
            }

            // Re-activate but lower balance below 600 -> blocks approval (400)
            acc.IsActive = true;
            acc.Balance = 400m;
            await setupDb.SaveChangesAsync();

            await using (var mgrDb = CreateIsolatedDbContext(isoConn, mgrCtx))
            {
                var lowBalApprove = await new SavingsService(mgrDb, mgrCtx).ReviewWithdrawalAsync(reqId, new ReviewWithdrawalDto(true, "Try low balance"));
                Assert.False(lowBalApprove.Succeeded);
                Assert.Equal(400, lowBalApprove.StatusCode);
            }

            // Restore balance to 1000 -> concurrent approvals allow only one
            acc.Balance = 1000m;
            await setupDb.SaveChangesAsync();

            using var gate = new Barrier(2);
            var a1 = Task.Run(async () =>
            {
                var c = new StubTenantContext { BranchId = branch.Id, UserId = "m1", UserName = "m1", UserRole = AppRoles.Manager };
                await using var d1 = CreateIsolatedDbContext(isoConn, c);
                gate.SignalAndWait();
                return await new SavingsService(d1, c).ReviewWithdrawalAsync(reqId, new ReviewWithdrawalDto(true, "Approve 1"));
            });
            var a2 = Task.Run(async () =>
            {
                var c = new StubTenantContext { BranchId = branch.Id, UserId = "m2", UserName = "m2", UserRole = AppRoles.Manager };
                await using var d2 = CreateIsolatedDbContext(isoConn, c);
                gate.SignalAndWait();
                return await new SavingsService(d2, c).ReviewWithdrawalAsync(reqId, new ReviewWithdrawalDto(true, "Approve 2"));
            });

            var appResults = await Task.WhenAll(a1, a2);
            Assert.Single(appResults, r => r.Succeeded);
            Assert.Single(appResults, r => !r.Succeeded);
            Assert.Equal(409, appResults.Single(r => !r.Succeeded).StatusCode);
        }
        finally
        {
            await setupDb.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task Savings_BatchPeriodicDeposit_And_Interest_ConcurrentSavepointSafe()
    {
        var (isoConn, branch, member) = await CreateIsolatedLocalDbAsync();
        var adminCtx = new StubTenantContext { BranchId = branch.Id, UserId = "adm", UserName = "adm", UserRole = AppRoles.Admin };
        await using var setupDb = CreateIsolatedDbContext(isoConn, adminCtx);
        try
        {
            var openRes = await new SavingsService(setupDb, adminCtx).OpenAccountAsync(
                new OpenSavingsAccountRequest(member.Id, SavingsAccountType.Weekly, 1000m, "Cash"));
            Assert.True(openRes.Succeeded);
            var accId = openRes.AccountId!.Value;

            using var gate1 = new Barrier(2);
            var b1 = Task.Run(async () =>
            {
                var c = new StubTenantContext { BranchId = branch.Id, UserId = "c1", UserName = "c1", UserRole = AppRoles.Cashier };
                await using var d1 = CreateIsolatedDbContext(isoConn, c);
                gate1.SignalAndWait();
                return await new SavingsService(d1, c).PostBatchPeriodicDepositAsync(
                    new BatchPeriodicDepositRequest(new DateOnly(2026, 12, 19), new List<BatchPeriodicDepositItem> { new(accId, 100m) }));
            });
            var b2 = Task.Run(async () =>
            {
                var c = new StubTenantContext { BranchId = branch.Id, UserId = "c2", UserName = "c2", UserRole = AppRoles.Cashier };
                await using var d2 = CreateIsolatedDbContext(isoConn, c);
                gate1.SignalAndWait();
                return await new SavingsService(d2, c).PostBatchPeriodicDepositAsync(
                    new BatchPeriodicDepositRequest(new DateOnly(2026, 12, 19), new List<BatchPeriodicDepositItem> { new(accId, 200m) }));
            });

            var batchResults = await Task.WhenAll(b1, b2);
            Assert.Contains(batchResults, r => r.Succeeded);
            Assert.All(batchResults.Where(r => !r.Succeeded), r => Assert.Equal(409, r.StatusCode));

            // Concurrent batch interest runs
            using var gate2 = new Barrier(2);
            var i1 = Task.Run(async () =>
            {
                var c = new StubTenantContext { BranchId = branch.Id, UserId = "a1", UserName = "a1", UserRole = AppRoles.Accountant };
                await using var d1 = CreateIsolatedDbContext(isoConn, c);
                gate2.SignalAndWait();
                return await new SavingsService(d1, c).PostBatchInterestAsync(new PostSavingsInterestRequest(12m, 1, 500m));
            });
            var i2 = Task.Run(async () =>
            {
                var c = new StubTenantContext { BranchId = branch.Id, UserId = "a2", UserName = "a2", UserRole = AppRoles.Accountant };
                await using var d2 = CreateIsolatedDbContext(isoConn, c);
                gate2.SignalAndWait();
                return await new SavingsService(d2, c).PostBatchInterestAsync(new PostSavingsInterestRequest(12m, 1, 500m));
            });

            var intResults = await Task.WhenAll(i1, i2);
            Assert.Contains(intResults, r => r.Succeeded);
            Assert.All(intResults.Where(r => !r.Succeeded), r => Assert.Equal(409, r.StatusCode));

            // Every posted voucher must be balanced
            var vouchers = await setupDb.Vouchers.AsNoTracking().ToListAsync();
            Assert.All(vouchers, v => Assert.Equal(v.TotalDebit, v.TotalCredit));
        }
        finally
        {
            await setupDb.Database.EnsureDeletedAsync();
        }
    }
}
