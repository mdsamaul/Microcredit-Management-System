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

public class GroupLendingConcurrencyTests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync() => _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "gl-conc-user";
        public string? UserName { get; set; } = "gl-conc-user";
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

    private async Task<(Guid BranchId, Guid SamityId, Guid GroupProductId, Guid Member1Id, Guid Member2Id, Guid Member3Id)> SeedVerifiedSamityWithThreeMembersAsync()
    {
        var ctx = new StubTenantContext();
        var (sp, db, um) = CreateContext(ctx);
        await using var _ = sp;

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var product = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = $"LP-GLC-{Random.Shared.Next(1000, 9999)}",
            NameEn = "Group Concurrency Loan",
            NameBn = "গ্রুপ কনকারেন্সি লোন",
            MinAmount = 1000m,
            MaxAmount = 100000m,
            DefaultInterestRate = 12m,
            IsGroupLoanEligible = true,
            MinGroupSize = 2,
            MinSavingsPercent = 0m,
            RequireGroupGuarantee = false,
            IsActive = true
        };
        db.LoanProducts.Add(product);
        await db.SaveChangesAsync();

        var memberSvc = new MemberService(db, ctx, um);
        var memberIds = new List<Guid>();
        for (var i = 1; i <= 3; i++)
        {
            var nid = $"9234{Random.Shared.Next(100000, 999999)}";
            var reg = await memberSvc.RegisterAsync(new RegisterMemberRequest(
                branch.Id, $"GL Member {i}", null, "Father",
                new DateOnly(1992, 1, i), "Female", "Tailor", 25000m,
                $"0171122334{i}", null, "Dhaka", "Dhaka", nid, null, null, null,
                new NomineeDto("Nominee", "Spouse", $"123456789{i}", $"0171122335{i}", 100m, null)));
            Assert.True(reg.Succeeded);

            var ver = await memberSvc.VerifyKycAsync(reg.Member!.Id, new VerifyMemberKycRequest(KycVerificationStatus.Verified, "Verified"));
            Assert.True(ver.Succeeded);
            memberIds.Add(reg.Member.Id);
        }

        var samity = new Samity
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch.Id,
            SamityCode = $"SM-C-{Random.Shared.Next(1000, 9999)}",
            Name = "Concurrency Samity",
            CenterName = "Concurrency Center",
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

        return (branch.Id, samity.Id, product.Id, memberIds[0], memberIds[1], memberIds[2]);
    }

    private async Task<Guid> CreateGroupLoanApplicationAsync(
        Guid samityId, Guid productId, Guid member1Id, Guid member2Id, bool submitAndVerify)
    {
        var makerCtx = new StubTenantContext { UserId = "gl-maker", UserName = "gl-maker", UserRole = AppRoles.LoanOfficer };
        var (sp, db, _) = CreateContext(makerCtx);
        await using var _ = sp;

        var glSvc = CreateGroupLendingService(db, makerCtx);
        var saveRes = await glSvc.SaveGroupLoanApplicationAsync(new SaveGroupLoanApplicationRequest(
            null, samityId, productId, "Group working capital", 20000m, 12m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly, 12,
            DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)), 0,
            HolidayAdjustmentRule.NextBusinessDay, "clamp", submitAndVerify,
            new List<GroupMemberLoanInput>
            {
                new(member1Id, 10000m, member2Id, null),
                new(member2Id, 10000m, member1Id, null)
            }));
        Assert.True(saveRes.Succeeded, saveRes.ErrorMessage);
        var appId = saveRes.Application!.Id;

        if (submitAndVerify)
        {
            var checkerCtx = new StubTenantContext { UserId = "gl-checker", UserName = "gl-checker", UserRole = AppRoles.Manager };
            var (spChecker, dbChecker, _) = CreateContext(checkerCtx);
            await using var _c = spChecker;
            var checkerSvc = CreateGroupLendingService(dbChecker, checkerCtx);
            var verifyRes = await checkerSvc.ReviewGroupLoanAsync(appId, new ReviewGroupLoanRequest("Verify", "Verified"));
            Assert.True(verifyRes.Succeeded, verifyRes.ErrorMessage);
        }

        return appId;
    }

    [Fact]
    public async Task Approval_Holding_MemberLock_Blocks_Concurrent_Closure_Which_Fails_After_Commit()
    {
        var (_, samityId, productId, member1Id, member2Id, _) = await SeedVerifiedSamityWithThreeMembersAsync();
        var appId = await CreateGroupLoanApplicationAsync(samityId, productId, member1Id, member2Id, submitAndVerify: true);

        var ctxA = new StubTenantContext { UserName = "approver" };
        var ctxB = new StubTenantContext { UserName = "closer" };
        var (spA, dbA, _) = CreateContext(ctxA);
        var (spB, dbB, umB) = CreateContext(ctxB);
        await using var _a = spA;
        await using var _b = spB;

        var lockHeldSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseLockSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var taskA = Task.Run(() => dbA.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var txA = await dbA.Database.BeginTransactionAsync();
            var glSvc = CreateGroupLendingService(dbA, ctxA);
            var resA = await glSvc.ReviewGroupLoanAsync(appId, new ReviewGroupLoanRequest("Approve", "Approved"));
            Assert.True(resA.Succeeded, resA.ErrorMessage);
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.CommitAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var memberSvcB = new MemberService(dbB, ctxB, umB);
        var closeTask = Task.Run(() => memberSvcB.ChangeStatusAsync(member1Id, new ChangeMemberStatusRequest(MemberStatus.Closed, "Concurrent close")));

        var finishedEarly = await Task.WhenAny(closeTask, Task.Delay(300));
        Assert.NotSame(closeTask, finishedEarly);

        releaseLockSignal.SetResult();
        await taskA;

        var closeRes = await closeTask;
        Assert.False(closeRes.Succeeded);
        Assert.Equal(400, closeRes.StatusCode);
    }

    [Fact]
    public async Task Closure_Holding_MemberLock_Blocks_Concurrent_GroupLoanApproval_Which_Fails_With_Zero_Loans()
    {
        var (_, samityId, productId, member1Id, member2Id, member3Id) = await SeedVerifiedSamityWithThreeMembersAsync();
        // App covers member1 & member2; hold lock on member3? No: to hold lock on member1 while app is Verified,
        // note ChangeStatusAsync checks GroupLoanMemberAllocations only AFTER acquiring the member lock, wait:
        // ChangeStatusAsync blocks closure if member1 is in a Verified GroupLoanApplication!
        // So let's test the race where member1 is in the app and ChangeStatusAsync acquires lock on member1 first:
        // ChangeStatusAsync itself fails with 400 (because of non-terminal allocation), OR if we test a member whose
        // lock is held while ChangeStatusAsync hasn't rolled back yet? Wait: ChangeStatusAsync acquires lock, checks Loans/Savings/GroupLoans,
        // and if blocked, rolls back immediately.
        // To hold a Member row lock via MemberRowLockHelper and simulate an uncommitted closure before approval:
        // We can test Closure vs Approval when member1 is in a Draft->Verified? No, if member1 is in app, ChangeStatusAsync returns 400.
        // What if we acquire the Member row lock in txA (simulating an in-flight Member update/closure) and update Status=Closed inside txA?
        var appId = await CreateGroupLoanApplicationAsync(samityId, productId, member1Id, member2Id, submitAndVerify: true);

        var ctxA = new StubTenantContext { UserName = "closer" };
        var ctxB = new StubTenantContext { UserName = "approver" };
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
                $"SELECT TOP 1 Id FROM Members WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE Id = {member1Id} AND TenantId = {ctxA.TenantId}");
            var m = await dbA.Members.FirstAsync(x => x.Id == member1Id);
            m.Status = MemberStatus.Closed;
            await dbA.SaveChangesAsync();
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.CommitAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var glSvcB = CreateGroupLendingService(dbB, ctxB);
        var approveTask = Task.Run(() => glSvcB.ReviewGroupLoanAsync(appId, new ReviewGroupLoanRequest("Approve", "Concurrent approve")));

        var finishedEarly = await Task.WhenAny(approveTask, Task.Delay(300));
        Assert.NotSame(approveTask, finishedEarly);

        releaseLockSignal.SetResult();
        await taskA;

        var approveRes = await approveTask;
        Assert.False(approveRes.Succeeded);
        Assert.Equal(400, approveRes.StatusCode);

        var (_, verifyDb, _) = CreateContext(new StubTenantContext());
        Assert.Equal(0, await verifyDb.Loans.CountAsync(l => l.GroupLoanApplicationId == appId));
        var app = await verifyDb.GroupLoanApplications.AsNoTracking().FirstAsync(a => a.Id == appId);
        Assert.Equal(GroupLoanStatus.Verified, app.Status);
    }

    [Fact]
    public async Task Closure_Blocked_By_NonTerminal_GroupLoanApplication_And_Allowed_After_Rejection()
    {
        var (_, samityId, productId, member1Id, member2Id, _) = await SeedVerifiedSamityWithThreeMembersAsync();
        var appId = await CreateGroupLoanApplicationAsync(samityId, productId, member1Id, member2Id, submitAndVerify: true);

        var ctx = new StubTenantContext();
        var (sp, db, um) = CreateContext(ctx);
        await using var _ = sp;

        var memberSvc = new MemberService(db, ctx, um);
        var blockedRes = await memberSvc.ChangeStatusAsync(member1Id, new ChangeMemberStatusRequest(MemberStatus.Closed, "Try close"));
        Assert.False(blockedRes.Succeeded);
        Assert.Equal(400, blockedRes.StatusCode);

        var glSvc = CreateGroupLendingService(db, ctx);
        var rejectRes = await glSvc.ReviewGroupLoanAsync(appId, new ReviewGroupLoanRequest("Reject", "Rejected for test"));
        Assert.True(rejectRes.Succeeded, rejectRes.ErrorMessage);

        var allowedRes = await memberSvc.ChangeStatusAsync(member1Id, new ChangeMemberStatusRequest(MemberStatus.Closed, "Now allowed"));
        Assert.True(allowedRes.Succeeded, allowedRes.ErrorMessage);
    }

    [Fact]
    public async Task GroupLoanEdit_Waits_On_ClosureLock_And_Rejects_After_Closure_Commits()
    {
        var (_, samityId, productId, member1Id, member2Id, member3Id) = await SeedVerifiedSamityWithThreeMembersAsync();
        var appId = await CreateGroupLoanApplicationAsync(samityId, productId, member1Id, member2Id, submitAndVerify: false);

        var ctxA = new StubTenantContext { UserName = "closer" };
        var ctxB = new StubTenantContext { UserName = "editor" };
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
            var resA = await memberSvc.ChangeStatusAsync(member3Id, new ChangeMemberStatusRequest(MemberStatus.Closed, "Closing member 3"));
            Assert.True(resA.Succeeded, resA.ErrorMessage);
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.CommitAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var glSvcB = CreateGroupLendingService(dbB, ctxB);
        var editTask = Task.Run(() => glSvcB.SaveGroupLoanApplicationAsync(new SaveGroupLoanApplicationRequest(
            appId, samityId, productId, "Updated draft with closed member", 20000m, 12m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly, 12,
            DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)), 0,
            HolidayAdjustmentRule.NextBusinessDay, "clamp", false,
            new List<GroupMemberLoanInput>
            {
                new(member1Id, 10000m, member3Id, null),
                new(member3Id, 10000m, member1Id, null)
            })));

        var finishedEarly = await Task.WhenAny(editTask, Task.Delay(300));
        Assert.NotSame(editTask, finishedEarly);

        releaseLockSignal.SetResult();
        await taskA;

        var editRes = await editTask;
        Assert.False(editRes.Succeeded);
        Assert.Equal(400, editRes.StatusCode);

        var (_, verifyDb, _) = CreateContext(new StubTenantContext());
        var allocMemberIds = await verifyDb.GroupLoanMemberAllocations
            .AsNoTracking()
            .Where(a => a.GroupLoanApplicationId == appId)
            .Select(a => a.MemberId)
            .ToListAsync();
        Assert.Contains(member1Id, allocMemberIds);
        Assert.Contains(member2Id, allocMemberIds);
        Assert.DoesNotContain(member3Id, allocMemberIds);
    }

    [Fact]
    public async Task Concurrent_GroupLoanEdit_MultiMember_Deterministic_Locking_No_Deadlock()
    {
        var (_, samityId, productId, member1Id, member2Id, _) = await SeedVerifiedSamityWithThreeMembersAsync();
        var app1Id = await CreateGroupLoanApplicationAsync(samityId, productId, member1Id, member2Id, submitAndVerify: false);
        var app2Id = await CreateGroupLoanApplicationAsync(samityId, productId, member2Id, member1Id, submitAndVerify: false);

        var ctxA = new StubTenantContext { UserName = "editor-a" };
        var ctxB = new StubTenantContext { UserName = "editor-b" };
        var (spA, dbA, _) = CreateContext(ctxA);
        var (spB, dbB, _) = CreateContext(ctxB);
        await using var _a = spA;
        await using var _b = spB;

        var glSvcA = CreateGroupLendingService(dbA, ctxA);
        var glSvcB = CreateGroupLendingService(dbB, ctxB);

        var taskA = Task.Run(() => glSvcA.SaveGroupLoanApplicationAsync(new SaveGroupLoanApplicationRequest(
            app1Id, samityId, productId, "Edit A", 22000m, 12m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly, 12,
            DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)), 0,
            HolidayAdjustmentRule.NextBusinessDay, "clamp", false,
            new List<GroupMemberLoanInput>
            {
                new(member1Id, 11000m, member2Id, null),
                new(member2Id, 11000m, member1Id, null)
            })));

        var taskB = Task.Run(() => glSvcB.SaveGroupLoanApplicationAsync(new SaveGroupLoanApplicationRequest(
            app2Id, samityId, productId, "Edit B", 24000m, 12m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly, 12,
            DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)), 0,
            HolidayAdjustmentRule.NextBusinessDay, "clamp", false,
            new List<GroupMemberLoanInput>
            {
                new(member2Id, 12000m, member1Id, null),
                new(member1Id, 12000m, member2Id, null)
            })));

        var results = await Task.WhenAll(taskA, taskB);
        Assert.True(results[0].Succeeded, results[0].ErrorMessage);
        Assert.True(results[1].Succeeded, results[1].ErrorMessage);
    }

    [Fact]
    public async Task Partial_Ineligibility_During_Approval_Creates_Zero_Loans_And_Leaves_Application_Verified()
    {
        var (_, samityId, productId, member1Id, member2Id, _) = await SeedVerifiedSamityWithThreeMembersAsync();
        var appId = await CreateGroupLoanApplicationAsync(samityId, productId, member1Id, member2Id, submitAndVerify: true);

        var ctx = new StubTenantContext();
        var (sp, db, um) = CreateContext(ctx);
        await using var _ = sp;

        // Make member2 ineligible by setting KYC to Rejected while member1 remains Active & Verified
        var memberSvc = new MemberService(db, ctx, um);
        var kycReject = await memberSvc.VerifyKycAsync(member2Id, new VerifyMemberKycRequest(KycVerificationStatus.Rejected, "KYC revoked"));
        Assert.True(kycReject.Succeeded);

        var glSvc = CreateGroupLendingService(db, ctx);
        var approveRes = await glSvc.ReviewGroupLoanAsync(appId, new ReviewGroupLoanRequest("Approve", "Should fail atomically"));
        Assert.False(approveRes.Succeeded);
        Assert.Equal(400, approveRes.StatusCode);

        Assert.Equal(0, await db.Loans.CountAsync(l => l.GroupLoanApplicationId == appId));
        var app = await db.GroupLoanApplications.AsNoTracking().FirstAsync(a => a.Id == appId);
        Assert.Equal(GroupLoanStatus.Verified, app.Status);
    }

    [Fact]
    public async Task Rollback_Releases_MemberLock_So_Waiting_GroupLoanApproval_Succeeds()
    {
        var (_, samityId, productId, member1Id, member2Id, _) = await SeedVerifiedSamityWithThreeMembersAsync();
        var appId = await CreateGroupLoanApplicationAsync(samityId, productId, member1Id, member2Id, submitAndVerify: true);

        var ctxA = new StubTenantContext { UserName = "closer-rollback" };
        var ctxB = new StubTenantContext { UserName = "approver" };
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
                $"SELECT TOP 1 Id FROM Members WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE Id = {member1Id} AND TenantId = {ctxA.TenantId}");
            var m = await dbA.Members.FirstAsync(x => x.Id == member1Id);
            m.Status = MemberStatus.Closed;
            await dbA.SaveChangesAsync();
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.RollbackAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var glSvcB = CreateGroupLendingService(dbB, ctxB);
        var approveTask = Task.Run(() => glSvcB.ReviewGroupLoanAsync(appId, new ReviewGroupLoanRequest("Approve", "Approve after rollback")));

        await Task.Delay(250);
        releaseLockSignal.SetResult();
        await taskA;

        var approveRes = await approveTask;
        Assert.True(approveRes.Succeeded, approveRes.ErrorMessage);

        var (_, verifyDb, _) = CreateContext(new StubTenantContext());
        Assert.Equal(2, await verifyDb.Loans.CountAsync(l => l.GroupLoanApplicationId == appId));
    }

    [Fact]
    public async Task TenantIsolation_Prevents_CrossTenant_Locking_And_Approval()
    {
        var (_, samityId, productId, member1Id, member2Id, _) = await SeedVerifiedSamityWithThreeMembersAsync();
        var appId = await CreateGroupLoanApplicationAsync(samityId, productId, member1Id, member2Id, submitAndVerify: true);

        var foreignCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserRole = AppRoles.Admin };
        var (spForeign, dbForeign, _) = CreateContext(foreignCtx);
        await using var _ = spForeign;

        var glSvcForeign = CreateGroupLendingService(dbForeign, foreignCtx);
        var res = await glSvcForeign.ReviewGroupLoanAsync(appId, new ReviewGroupLoanRequest("Approve", "Cross-tenant attempt"));
        Assert.False(res.Succeeded);
        Assert.Equal(404, res.StatusCode);
    }
}
