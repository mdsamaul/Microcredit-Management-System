using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GctlMms.Tests;

public class OperationsPhase2DbTests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "admin1";
        public string? UserName { get; set; } = "admin1";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private static async Task<(string ConnStr, Branch B1, Branch B2, Loan L1)> CreateMigratedFixtureAsync()
    {
        var dbName = $"GctlMmsDb_OpsP2_{Guid.NewGuid():N}";
        var conn = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;";
        var ctx = new StubTenantContext();
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(conn).Options;

        await using var db = new AppDbContext(opts, ctx);
        await db.Database.MigrateAsync();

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

        var b1 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-01", ShortCode = "DHK", NameEn = "Dhaka", NameBn = "ঢাকা", IsActive = true };
        var b2 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-02", ShortCode = "CTG", NameEn = "Chattogram", NameBn = "চট্টগ্রাম", IsActive = true };
        db.Branches.AddRange(b1, b2);

        var acc1010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", NameBn = "নগদ", Category = AccountCategory.Asset, IsActive = true };
        var acc1115 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1115", NameEn = "Loan Loss Reserve", NameBn = "সঞ্চিতি", Category = AccountCategory.Liability, IsActive = true };
        var acc5050 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5050", NameEn = "Loan Loss Provision Expense", NameBn = "প্রভিশন ব্যয়", Category = AccountCategory.Expense, IsActive = true };
        db.ChartOfAccounts.AddRange(acc1010, acc1115, acc5050);

        var m1 = new Member
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = b1.Id,
            MemberCode = "MEM-001",
            FullName = "Karim Mia",
            FatherOrSpouseName = "Rahim",
            Phone = "01711000002",
            NidNumber = "9876543210",
            PresentAddress = "Dhaka",
            PermanentAddress = "Dhaka",
            Status = MemberStatus.Active,
            VerificationStatus = KycVerificationStatus.Verified
        };
        db.Members.Add(m1);

        var prod = new LoanProduct { TenantId = DbSeeder.DefaultTenantId, Code = "LP-01", NameEn = "General", NameBn = "সাধারণ", MinAmount = 1000m, MaxAmount = 100000m, DefaultInterestRate = 12m, IsActive = true };
        db.LoanProducts.Add(prod);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var loan = new Loan
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = b1.Id,
            MemberId = m1.Id,
            LoanProductId = prod.Id,
            LoanCode = "LN-2026-0101",
            Purpose = "Trade",
            RequestedAmount = 10000m,
            ApprovedAmount = 10000m,
            NetDisbursedAmount = 10000m,
            AnnualInterestRate = 12m,
            InstallmentCount = 1,
            FirstInstallmentDate = today.AddDays(-45),
            Status = LoanStatus.Active,
            DisbursedDate = today.AddDays(-75),
            DisbursementMethod = "Cash"
        };
        loan.ScheduleItems.Add(new LoanScheduleItem
        {
            TenantId = DbSeeder.DefaultTenantId,
            InstallmentNo = 1,
            DueDate = today.AddDays(-45), // 45 DPD -> Substandard (25%)
            OpeningBalance = 10000m,
            PrincipalDue = 10000m,
            InterestDue = 100m,
            TotalDue = 10100m,
            ClosingBalance = 0m,
            Status = ScheduleItemStatus.Due
        });
        db.Loans.Add(loan);

        await db.SaveChangesAsync();
        return (conn, b1, b2, loan);
    }

    private static async Task CleanupAsync(string conn)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(conn).Options;
        await using var db = new AppDbContext(opts, new StubTenantContext());
        await db.Database.EnsureDeletedAsync();
    }

    [Fact]
    public async Task Migration_CreatesAll9Phase2Tables_And_SupportsProvisioning_Targets_Backup_Integrity()
    {
        var fx = await CreateMigratedFixtureAsync();
        try
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var ctx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "manager1", UserRole = AppRoles.Manager };
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

            await using var db = new AppDbContext(opts, ctx);
            var svc = new OperationsPhase2Service(db, ctx);

            // 1. Provisioning Config (Fail-closed without GL -> then configure GL 5050 & 1115 -> Create & Post Run)
            var saveNoGl = await svc.SaveProvisionConfigsAsync(new List<SaveProvisionConfigItemRequest>
            {
                new("Regular", 0, 0, 1m, 180, null, null, 1),
                new("Substandard", 31, 90, 25m, 180, null, null, 2)
            });
            Assert.True(saveNoGl.Success, saveNoGl.Message);

            var run1 = await svc.CreateProvisionRunAsync(new CreateProvisionRunRequest(fx.B1.Id, today, "Q4 Provision"));
            Assert.True(run1.Success, run1.Message);
            Assert.Equal(2500m, run1.Data!.TotalRequiredProvision); // 25% of 10,000 (45 DPD)

            // Posting without configured GL codes MUST fail closed (400)
            var failPost = await svc.PostProvisionRunAsync(run1.Data.Id);
            Assert.False(failPost.Success);
            Assert.Equal(400, failPost.StatusCode);

            // Configure valid Expense 5050 & Reserve 1115 and post balanced JV
            var saveGl = await svc.SaveProvisionConfigsAsync(new List<SaveProvisionConfigItemRequest>
            {
                new("Regular", 0, 0, 1m, 180, "5050", "1115", 1),
                new("Substandard", 31, 90, 25m, 180, "5050", "1115", 2)
            });
            Assert.True(saveGl.Success, saveGl.Message);

            var okPost = await svc.PostProvisionRunAsync(run1.Data.Id);
            Assert.True(okPost.Success, okPost.Message);
            Assert.Equal(ProvisionRunStatus.Posted, okPost.Data!.Status);
            Assert.NotNull(okPost.Data.VoucherId);

            // Duplicate posting prevented (409)
            var dupPost = await svc.PostProvisionRunAsync(run1.Data.Id);
            Assert.False(dupPost.Success);
            Assert.Equal(409, dupPost.StatusCode);

            // 2. Officer Performance Targets, History & Authoritative Scorecard Snapshot
            var period = today.ToString("yyyy-MM");
            var t1 = await svc.UpsertOfficerTargetAsync(new UpsertOfficerTargetRequest(fx.B1.Id, "officer1", period, 50000m, 100000m, 5, "Initial target"));
            Assert.True(t1.Success, t1.Message);
            var t2 = await svc.UpsertOfficerTargetAsync(new UpsertOfficerTargetRequest(fx.B1.Id, "officer1", period, 60000m, 120000m, 6, "Mid-month revision"));
            Assert.True(t2.Success, t2.Message);
            Assert.Equal(2, t2.Data!.History.Count);

            // Record an authoritative collection for officer1 and compute + persist scorecard snapshot
            db.LoanCollections.Add(new LoanCollection
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = fx.B1.Id,
                LoanId = fx.L1.Id,
                MemberId = fx.L1.MemberId,
                ReceiptNo = "CR-2026-0999",
                CollectionDate = today,
                PrincipalPaid = 1000m,
                TotalPaid = 1000m,
                PaymentMethod = "Cash",
                Status = CollectionStatus.Posted,
                CollectorName = "officer1",
                CashierVerified = true
            });
            await db.SaveChangesAsync();

            var scorecard = await svc.GetOfficerScorecardAsync(fx.B1.Id, today.AddDays(-7), today, period, persistSnapshot: true);
            Assert.Single(scorecard);
            Assert.Equal(1000m, scorecard[0].TotalCollected);
            Assert.Equal(60000m, scorecard[0].TargetAmount);
            Assert.Equal(1, await db.OfficerPerformanceSnapshots.CountAsync());

            // 3. Backup Metadata, Verification & Integrity Check Logs
            var bkp = await svc.RecordBackupMetadataAsync(new RecordBackupMetadataRequest("GctlMmsDb", "Full", "bkp.bak", "D:\\Backups\\bkp.bak", 102400, "ABC123SHA256", "Nightly"));
            Assert.Equal(BackupOperationStatus.Created, bkp.Status);

            var ver = await svc.VerifyBackupLogAsync(bkp.Id, "RESTORE VERIFYONLY OK");
            Assert.True(ver.Success, ver.Message);
            Assert.True(ver.Data!.IsVerified);
            Assert.Equal(BackupOperationStatus.Verified, ver.Data.Status);

            var chk = await svc.RunAndPersistIntegrityCheckAsync(fx.B1.Id);
            Assert.True(chk.TrialBalanceBalanced);
            Assert.Equal(0, chk.IssueCount);
            Assert.Equal(1, await db.DataIntegrityCheckLogs.CountAsync());
        }
        finally
        {
            await CleanupAsync(fx.ConnStr);
        }
    }
}
