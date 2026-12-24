using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GctlMms.Tests;

public class GroupLendingCreateConcurrencyTests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync() => _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "gl-v6-user";
        public string? UserName { get; set; } = "gl-v6-user";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private (ServiceProvider Provider, AppDbContext Db, UserManager<ApplicationUser> UserManager) CreateContext(ITenantContext tenant)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(tenant);
        services.AddDbContext<AppDbContext>(opts => opts.UseSqlServer(_connStr, sql => sql.EnableRetryOnFailure(3)));
        services.AddIdentityCore<ApplicationUser>(opts =>
            {
                opts.Password.RequireDigit = true;
                opts.Password.RequiredLength = 6;
                opts.Password.RequireNonAlphanumeric = false;
                opts.Password.RequireUppercase = false;
                opts.User.RequireUniqueEmail = false;
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<AppDbContext>();

        var sp = services.BuildServiceProvider();
        return (sp, sp.GetRequiredService<AppDbContext>(), sp.GetRequiredService<UserManager<ApplicationUser>>());
    }

    private GroupLendingService CreateGroupLendingService(AppDbContext db, ITenantContext ctx) =>
        new(db, ctx, new LoanDisbursementService(db, ctx), new CollectionService(db, ctx));

    private async Task<(Guid BranchId, Guid SamityId, Guid ProductId, Guid Member1Id, Guid Member2Id)> SeedSamityAsync(decimal minSavingsPercent = 0m, decimal initialSavings = 0m)
    {
        var ctx = new StubTenantContext();
        var (sp, db, um) = CreateContext(ctx);
        await using var _ = sp;

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var product = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = $"LP-V6-{Random.Shared.Next(1000, 9999)}",
            NameEn = "V6 Group Loan",
            NameBn = "ভি৬ গ্রুপ লোন",
            MinAmount = 1000m,
            MaxAmount = 100000m,
            DefaultInterestRate = 12m,
            IsGroupLoanEligible = true,
            MinGroupSize = 2,
            MinSavingsPercent = minSavingsPercent,
            RequireGroupGuarantee = false,
            IsActive = true
        };
        db.LoanProducts.Add(product);

        var memberSvc = new MemberService(db, ctx, um);
        var memberIds = new List<Guid>();
        for (var i = 1; i <= 2; i++)
        {
            var nid = $"9345{Random.Shared.Next(100000, 999999)}";
            var reg = await memberSvc.RegisterAsync(new RegisterMemberRequest(
                branch.Id, $"V6 Member {i}", null, "Father",
                new DateOnly(1992, 2, i), "Female", "Tailor", 25000m,
                $"0171133445{i}", null, "Dhaka", "Dhaka", nid, null, null, null,
                new NomineeDto("Nominee", "Spouse", $"223456789{i}", $"0171133446{i}", 100m, null)));
            Assert.True(reg.Succeeded, reg.ErrorMessage);

            var ver = await memberSvc.VerifyKycAsync(reg.Member!.Id, new VerifyMemberKycRequest(KycVerificationStatus.Verified, "Verified"));
            Assert.True(ver.Succeeded, ver.ErrorMessage);
            memberIds.Add(reg.Member.Id);

            if (initialSavings > 0m)
            {
                db.SavingsAccounts.Add(new SavingsAccount
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    BranchId = branch.Id,
                    MemberId = reg.Member.Id,
                    AccountNo = $"SAV-V6-{Random.Shared.Next(10000, 99999)}",
                    AccountType = SavingsAccountType.General,
                    Balance = initialSavings,
                    IsActive = true
                });
            }
        }

        var samity = new Samity
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch.Id,
            SamityCode = $"SM-V6-{Random.Shared.Next(1000, 9999)}",
            Name = "V6 Concurrency Samity",
            CenterName = "V6 Center",
            MeetingDay = "Sunday",
            Status = "Active",
            VerificationStatus = GroupVerificationStatus.Verified,
            LeaderMemberId = memberIds[0]
        };
        db.Samities.Add(samity);
        foreach (var mid in memberIds)
        {
            db.SamityMembers.Add(new SamityMember
            {
                TenantId = DbSeeder.DefaultTenantId,
                SamityId = samity.Id,
                MemberId = mid,
                IsActive = true
            });
        }
        await db.SaveChangesAsync();

        return (branch.Id, samity.Id, product.Id, memberIds[0], memberIds[1]);
    }

    private SaveGroupLoanApplicationRequest BuildCreateRequest(Guid samityId, Guid productId, Guid m1, Guid m2) =>
        new(
            null, samityId, productId, "V6 Group Loan", 20000m, 12m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly, 12,
            DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)), 0,
            HolidayAdjustmentRule.NextBusinessDay, "clamp", false,
            new List<GroupMemberLoanInput>
            {
                new(m1, 10000m, m2, null),
                new(m2, 10000m, m1, null)
            });

    [Fact]
    public async Task SavingsBalanceChange_Versus_GroupLoanCreate_RecalculatesUnderLock_And_Rejects()
    {
        // Requires 10% savings (1000 on 10000). Both start with 1500.
        var (_, samityId, productId, m1, m2) = await SeedSamityAsync(minSavingsPercent: 10m, initialSavings: 1500m);

        var ctxA = new StubTenantContext { UserName = "savings-tx" };
        var ctxB = new StubTenantContext { UserName = "gl-creator" };
        var (spA, dbA, _) = CreateContext(ctxA);
        var (spB, dbB, _) = CreateContext(ctxB);
        await using var _a = spA;
        await using var _b = spB;

        var lockHeldSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseLockSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var taskA = Task.Run(() => dbA.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var txA = await dbA.Database.BeginTransactionAsync();
            await dbA.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT TOP 1 Id FROM Members WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE Id = {m1} AND TenantId = {ctxA.TenantId}");
            var sav = await dbA.SavingsAccounts.FirstAsync(s => s.MemberId == m1);
            sav.Balance = 200m; // Below 10% of 10000
            await dbA.SaveChangesAsync();
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.CommitAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var glSvcB = CreateGroupLendingService(dbB, ctxB);
        var createTask = Task.Run(() => glSvcB.SaveGroupLoanApplicationAsync(BuildCreateRequest(samityId, productId, m1, m2)));

        var finishedEarly = await Task.WhenAny(createTask, Task.Delay(300));
        Assert.NotSame(createTask, finishedEarly);

        releaseLockSignal.SetResult();
        await taskA;

        var createRes = await createTask;
        Assert.False(createRes.Succeeded);
        Assert.Equal(400, createRes.StatusCode);

        var (_, verifyDb, _) = CreateContext(new StubTenantContext());
        Assert.Equal(0, await verifyDb.GroupLoanApplications.CountAsync(a => a.SamityId == samityId));
    }

    [Fact]
    public async Task MemberClosure_Versus_GroupLoanCreate_BlocksAndRejectsWithZeroAllocations()
    {
        var (_, samityId, productId, m1, m2) = await SeedSamityAsync();
        var ctxA = new StubTenantContext { UserName = "closer" };
        var ctxB = new StubTenantContext { UserName = "gl-creator" };
        var (spA, dbA, umA) = CreateContext(ctxA);
        var (spB, dbB, _) = CreateContext(ctxB);
        await using var _a = spA;
        await using var _b = spB;

        var lockHeldSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseLockSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var taskA = Task.Run(() => dbA.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var txA = await dbA.Database.BeginTransactionAsync();
            var memberSvc = new MemberService(dbA, ctxA, umA);
            var closeRes = await memberSvc.ChangeStatusAsync(m1, new ChangeMemberStatusRequest(MemberStatus.Closed, "Closing"));
            Assert.True(closeRes.Succeeded, closeRes.ErrorMessage);
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.CommitAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var glSvcB = CreateGroupLendingService(dbB, ctxB);
        var createTask = Task.Run(() => glSvcB.SaveGroupLoanApplicationAsync(BuildCreateRequest(samityId, productId, m1, m2)));

        var finishedEarly = await Task.WhenAny(createTask, Task.Delay(300));
        Assert.NotSame(createTask, finishedEarly);

        releaseLockSignal.SetResult();
        await taskA;

        var createRes = await createTask;
        Assert.False(createRes.Succeeded);
        Assert.Equal(400, createRes.StatusCode);

        var (_, verifyDb, _) = CreateContext(new StubTenantContext());
        Assert.Equal(0, await verifyDb.GroupLoanApplications.CountAsync(a => a.SamityId == samityId));
    }

    [Fact]
    public async Task KycStatusChange_Versus_GroupLoanCreate_BlocksAndRejectsWithZeroAllocations()
    {
        var (_, samityId, productId, m1, m2) = await SeedSamityAsync();
        var ctxA = new StubTenantContext { UserName = "kyc-officer" };
        var ctxB = new StubTenantContext { UserName = "gl-creator" };
        var (spA, dbA, _) = CreateContext(ctxA);
        var (spB, dbB, _) = CreateContext(ctxB);
        await using var _a = spA;
        await using var _b = spB;

        var lockHeldSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseLockSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var taskA = Task.Run(() => dbA.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var txA = await dbA.Database.BeginTransactionAsync();
            await dbA.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT TOP 1 Id FROM Members WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE Id = {m1} AND TenantId = {ctxA.TenantId}");
            var m = await dbA.Members.FirstAsync(x => x.Id == m1);
            m.VerificationStatus = KycVerificationStatus.Rejected;
            await dbA.SaveChangesAsync();
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.CommitAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var glSvcB = CreateGroupLendingService(dbB, ctxB);
        var createTask = Task.Run(() => glSvcB.SaveGroupLoanApplicationAsync(BuildCreateRequest(samityId, productId, m1, m2)));

        var finishedEarly = await Task.WhenAny(createTask, Task.Delay(300));
        Assert.NotSame(createTask, finishedEarly);

        releaseLockSignal.SetResult();
        await taskA;

        var createRes = await createTask;
        Assert.False(createRes.Succeeded);
        Assert.Equal(400, createRes.StatusCode);

        var (_, verifyDb, _) = CreateContext(new StubTenantContext());
        Assert.Equal(0, await verifyDb.GroupLoanApplications.CountAsync(a => a.SamityId == samityId));
    }

    [Fact]
    public async Task LoanEligibilityChange_Versus_GroupLoanCreate_RecalculatesUnderLock_And_Rejects()
    {
        var (branchId, samityId, productId, m1, m2) = await SeedSamityAsync();
        var ctxA = new StubTenantContext { UserName = "loan-officer" };
        var ctxB = new StubTenantContext { UserName = "gl-creator" };
        var (spA, dbA, _) = CreateContext(ctxA);
        var (spB, dbB, _) = CreateContext(ctxB);
        await using var _a = spA;
        await using var _b = spB;

        var lockHeldSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseLockSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var taskA = Task.Run(() => dbA.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var txA = await dbA.Database.BeginTransactionAsync();
            await dbA.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT TOP 1 Id FROM Members WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE Id = {m1} AND TenantId = {ctxA.TenantId}");
            dbA.Loans.Add(new Loan
            {
                TenantId = ctxA.TenantId,
                BranchId = branchId,
                MemberId = m1,
                LoanProductId = productId,
                LoanCode = $"LN-V6-{Random.Shared.Next(1000, 9999)}",
                Purpose = "Concurrent individual loan",
                RequestedAmount = 5000m,
                AnnualInterestRate = 12m,
                InstallmentCount = 12,
                FirstInstallmentDate = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)),
                Status = LoanStatus.Pending
            });
            await dbA.SaveChangesAsync();
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.CommitAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var glSvcB = CreateGroupLendingService(dbB, ctxB);
        var createTask = Task.Run(() => glSvcB.SaveGroupLoanApplicationAsync(BuildCreateRequest(samityId, productId, m1, m2)));

        var finishedEarly = await Task.WhenAny(createTask, Task.Delay(300));
        Assert.NotSame(createTask, finishedEarly);

        releaseLockSignal.SetResult();
        await taskA;

        var createRes = await createTask;
        Assert.False(createRes.Succeeded);
        Assert.Equal(400, createRes.StatusCode);

        var (_, verifyDb, _) = CreateContext(new StubTenantContext());
        Assert.Equal(0, await verifyDb.GroupLoanApplications.CountAsync(a => a.SamityId == samityId));
    }

    [Fact]
    public async Task OneIneligibleMember_PreventsAllAllocations_OnCreate()
    {
        var (_, samityId, productId, m1, m2) = await SeedSamityAsync();
        var ctx = new StubTenantContext();
        var (sp, db, um) = CreateContext(ctx);
        await using var _ = sp;

        var kycRes = await new MemberService(db, ctx, um).VerifyKycAsync(m2, new VerifyMemberKycRequest(KycVerificationStatus.Rejected, "Rejected"));
        Assert.True(kycRes.Succeeded);

        var glSvc = CreateGroupLendingService(db, ctx);
        var res = await glSvc.SaveGroupLoanApplicationAsync(BuildCreateRequest(samityId, productId, m1, m2));
        Assert.False(res.Succeeded);
        Assert.Equal(400, res.StatusCode);

        Assert.Equal(0, await db.GroupLoanApplications.CountAsync(a => a.SamityId == samityId));
        Assert.Equal(0, await db.GroupLoanMemberAllocations.CountAsync(a => a.MemberId == m1 || a.MemberId == m2));
    }

    [Fact]
    public async Task Concurrent_GroupLoanCreate_OppositeMemberOrder_NoDeadlock()
    {
        var (_, samityId, productId, m1, m2) = await SeedSamityAsync();
        var ctxA = new StubTenantContext { UserName = "creator-a" };
        var ctxB = new StubTenantContext { UserName = "creator-b" };
        var (spA, dbA, _) = CreateContext(ctxA);
        var (spB, dbB, _) = CreateContext(ctxB);
        await using var _a = spA;
        await using var _b = spB;

        var glSvcA = CreateGroupLendingService(dbA, ctxA);
        var glSvcB = CreateGroupLendingService(dbB, ctxB);

        var taskA = Task.Run(() => glSvcA.SaveGroupLoanApplicationAsync(BuildCreateRequest(samityId, productId, m1, m2)));
        var taskB = Task.Run(() => glSvcB.SaveGroupLoanApplicationAsync(BuildCreateRequest(samityId, productId, m2, m1)));

        var results = await Task.WhenAll(taskA, taskB);
        Assert.True(results[0].Succeeded, results[0].ErrorMessage);
        Assert.True(results[1].Succeeded, results[1].ErrorMessage);
    }

    [Fact]
    public async Task Rollback_ReleasesLock_And_GroupLoanCreate_Succeeds()
    {
        var (_, samityId, productId, m1, m2) = await SeedSamityAsync();
        var ctxA = new StubTenantContext { UserName = "closer-rb" };
        var ctxB = new StubTenantContext { UserName = "gl-creator" };
        var (spA, dbA, umA) = CreateContext(ctxA);
        var (spB, dbB, _) = CreateContext(ctxB);
        await using var _a = spA;
        await using var _b = spB;

        var lockHeldSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseLockSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var taskA = Task.Run(() => dbA.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var txA = await dbA.Database.BeginTransactionAsync();
            var closeRes = await new MemberService(dbA, ctxA, umA).ChangeStatusAsync(m1, new ChangeMemberStatusRequest(MemberStatus.Closed, "Will rollback"));
            Assert.True(closeRes.Succeeded);
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.RollbackAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var glSvcB = CreateGroupLendingService(dbB, ctxB);
        var createTask = Task.Run(() => glSvcB.SaveGroupLoanApplicationAsync(BuildCreateRequest(samityId, productId, m1, m2)));

        await Task.Delay(250);
        releaseLockSignal.SetResult();
        await taskA;

        var createRes = await createTask;
        Assert.True(createRes.Succeeded, createRes.ErrorMessage);
    }

    [Fact]
    public async Task TenantIsolation_Prevents_CrossTenant_GroupLoanCreate()
    {
        var (_, samityId, productId, m1, m2) = await SeedSamityAsync();
        var foreignCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserRole = AppRoles.Admin };
        var (spForeign, dbForeign, _) = CreateContext(foreignCtx);
        await using var _ = spForeign;

        var glSvcForeign = CreateGroupLendingService(dbForeign, foreignCtx);
        var res = await glSvcForeign.SaveGroupLoanApplicationAsync(BuildCreateRequest(samityId, productId, m1, m2));
        Assert.False(res.Succeeded);
        Assert.Equal(404, res.StatusCode);
    }
}
