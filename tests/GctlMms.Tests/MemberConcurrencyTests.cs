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

public class MemberConcurrencyTests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync() => _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "conc-user";
        public string? UserName { get; set; } = "conc-user";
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

    private async Task<(Guid BranchId, Guid MemberId, Guid ProductId, Guid GroupProductId)> SeedActiveMemberAsync()
    {
        var ctx = new StubTenantContext();
        var (sp, db, um) = CreateContext(ctx);
        await using var _ = sp;

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var product = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = $"LP-CONC-{Random.Shared.Next(1000, 9999)}",
            NameEn = "Concurrency Test Loan",
            NameBn = "কনকারেন্সি লোন",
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
        var groupProduct = product;

        var svc = new MemberService(db, ctx, um);
        var nid = $"9123{Random.Shared.Next(100000, 999999)}";
        var reg = await svc.RegisterAsync(new RegisterMemberRequest(
            branch.Id, "Concurrency Member", null, "Father",
            new DateOnly(1992, 1, 1), "Female", "Tailor", 20000m,
            "01711223344", null, "Dhaka", "Dhaka", nid, null, null, null,
            new NomineeDto("Nominee", "Spouse", "1234567891", "01711223345", 100m, null)));
        Assert.True(reg.Succeeded);

        var ver = await svc.VerifyKycAsync(reg.Member!.Id, new VerifyMemberKycRequest(KycVerificationStatus.Verified, "Verified"));
        Assert.True(ver.Succeeded);

        return (branch.Id, reg.Member.Id, product.Id, groupProduct.Id);
    }

    [Fact]
    public async Task Closure_Holding_Lock_Blocks_Concurrent_LoanApplication_Which_Fails_After_Commit()
    {
        var (_, memberId, productId, _) = await SeedActiveMemberAsync();
        var ctxA = new StubTenantContext { UserName = "closer" };
        var ctxB = new StubTenantContext { UserName = "officer" };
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
            var resA = await memberSvc.ChangeStatusAsync(memberId, new ChangeMemberStatusRequest(MemberStatus.Closed, "Closing member"));
            Assert.True(resA.Succeeded);
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.CommitAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var loanSvcB = new LoanApplicationService(dbB, ctxB);
        var taskB = Task.Run(() => loanSvcB.SubmitApplicationAsync(new ApplyLoanRequest(
            memberId, productId, "Working capital", 10000m, 12m, InterestMethod.Declining, RepaymentMethod.Emi,
            InstallmentFrequency.Monthly, 12, DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)),
            0, HolidayAdjustmentRule.NextBusinessDay, null)));

        // Give SQL Server lock wait a brief moment to prove Task B is blocked by Task A's UPDLOCK/HOLDLOCK
        var finishedEarly = await Task.WhenAny(taskB, Task.Delay(300));
        Assert.NotSame(taskB, finishedEarly);

        releaseLockSignal.SetResult();
        await taskA;
        var resB = await taskB;

        Assert.False(resB.Succeeded);
        Assert.Equal(400, resB.StatusCode);
    }

    [Fact]
    public async Task LoanApplication_Holding_Lock_Blocks_Concurrent_Closure_Which_Fails_After_Commit()
    {
        var (_, memberId, productId, _) = await SeedActiveMemberAsync();
        var ctxA = new StubTenantContext { UserName = "officer" };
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
            var loanSvcA = new LoanApplicationService(dbA, ctxA);
            var resA = await loanSvcA.SubmitApplicationAsync(new ApplyLoanRequest(
                memberId, productId, "Business expansion", 10000m, 12m, InterestMethod.Declining, RepaymentMethod.Emi,
                InstallmentFrequency.Monthly, 12, DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)),
                0, HolidayAdjustmentRule.NextBusinessDay, null));
            Assert.True(resA.Succeeded);
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.CommitAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var memberSvcB = new MemberService(dbB, ctxB, umB);
        var taskB = Task.Run(() => memberSvcB.ChangeStatusAsync(memberId, new ChangeMemberStatusRequest(MemberStatus.Closed, "Concurrent close")));

        var finishedEarly = await Task.WhenAny(taskB, Task.Delay(300));
        Assert.NotSame(taskB, finishedEarly);

        releaseLockSignal.SetResult();
        await taskA;
        var resB = await taskB;

        Assert.False(resB.Succeeded);
        Assert.Equal(400, resB.StatusCode);
    }

    [Fact]
    public async Task Closure_Holding_Lock_Blocks_Concurrent_SavingsOpen_And_WithdrawalRequest()
    {
        var (branchId, memberId, _, _) = await SeedActiveMemberAsync();

        // Pre-create a zero-balance active savings account so withdrawal request can target it
        var setupCtx = new StubTenantContext();
        var (spSetup, dbSetup, _) = CreateContext(setupCtx);
        Guid savId;
        await using (spSetup)
        {
            var acc = new SavingsAccount
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = branchId,
                MemberId = memberId,
                AccountNo = $"SAV-CONC-{Random.Shared.Next(1000, 9999)}",
                Balance = 0m,
                IsActive = true
            };
            dbSetup.SavingsAccounts.Add(acc);
            await dbSetup.SaveChangesAsync();
            savId = acc.Id;
        }

        var ctxA = new StubTenantContext { UserName = "closer" };
        var ctxB = new StubTenantContext { UserName = "officer" };
        var ctxC = new StubTenantContext { UserName = "officer2" };
        var (spA, dbA, umA) = CreateContext(ctxA);
        var (spB, dbB, _) = CreateContext(ctxB);
        var (spC, dbC, _) = CreateContext(ctxC);
        await using var _a = spA;
        await using var _b = spB;
        await using var _c = spC;

        var lockHeldSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseLockSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var taskA = Task.Run(() => dbA.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var txA = await dbA.Database.BeginTransactionAsync();
            var memberSvc = new MemberService(dbA, ctxA, umA);
            var resA = await memberSvc.ChangeStatusAsync(memberId, new ChangeMemberStatusRequest(MemberStatus.Closed, "Closing"));
            Assert.True(resA.Succeeded);
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.CommitAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var savSvcB = new SavingsService(dbB, ctxB);
        var savSvcC = new SavingsService(dbC, ctxC);

        var openTask = Task.Run(() => savSvcB.OpenAccountAsync(new OpenSavingsAccountRequest(memberId, SavingsAccountType.General, 0m, "Cash")));
        var withdrawTask = Task.Run(() => savSvcC.RequestWithdrawalAsync(new RequestWithdrawalDto(savId, 100m, "Withdraw")));

        var earlyOpen = await Task.WhenAny(openTask, Task.Delay(250));
        Assert.NotSame(openTask, earlyOpen);

        releaseLockSignal.SetResult();
        await taskA;

        var openRes = await openTask;
        var withdrawRes = await withdrawTask;
        Assert.False(openRes.Succeeded);
        Assert.Equal(400, openRes.StatusCode);
        Assert.False(withdrawRes.Succeeded);
        Assert.Equal(400, withdrawRes.StatusCode);
    }

    [Fact]
    public async Task Closure_Holding_Lock_Blocks_Concurrent_GroupLoanApplication()
    {
        var (branchId, memberId1, _, groupProductId) = await SeedActiveMemberAsync();
        var (_, memberId2, _, _) = await SeedActiveMemberAsync();

        var setupCtx = new StubTenantContext();
        var (spSetup, dbSetup, _) = CreateContext(setupCtx);
        Guid samityId;
        await using (spSetup)
        {
            var samity = new Samity
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = branchId,
                SamityCode = $"SAM-C-{Random.Shared.Next(100, 999)}",
                Name = "Concurrency Samity",
                CenterName = "Center 1",
                LeaderMemberId = memberId1,
                Status = "Active",
                VerificationStatus = GroupVerificationStatus.Verified,
                MinMembers = 2,
                MaxMembers = 20
            };
            dbSetup.Samities.Add(samity);
            dbSetup.SamityMembers.AddRange(
                new SamityMember { TenantId = DbSeeder.DefaultTenantId, Samity = samity, MemberId = memberId1, IsActive = true },
                new SamityMember { TenantId = DbSeeder.DefaultTenantId, Samity = samity, MemberId = memberId2, IsActive = true });
            await dbSetup.SaveChangesAsync();
            samityId = samity.Id;
        }

        var ctxA = new StubTenantContext { UserName = "closer" };
        var ctxB = new StubTenantContext { UserName = "officer" };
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
            var resA = await memberSvc.ChangeStatusAsync(memberId1, new ChangeMemberStatusRequest(MemberStatus.Closed, "Closing member 1"));
            Assert.True(resA.Succeeded);
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.CommitAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var glSvcB = new GroupLendingService(dbB, ctxB, new LoanDisbursementService(dbB, ctxB), new CollectionService(dbB, ctxB));
        var glTask = Task.Run(() => glSvcB.SaveGroupLoanApplicationAsync(new SaveGroupLoanApplicationRequest(
            null, samityId, groupProductId, "Group working capital", 20000m, 12m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly, 12,
            DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)), 0,
            HolidayAdjustmentRule.NextBusinessDay, "clamp", false,
            new List<GroupMemberLoanInput>
            {
                new(memberId1, 10000m, memberId2, null),
                new(memberId2, 10000m, memberId1, null)
            })));

        var finishedEarly = await Task.WhenAny(glTask, Task.Delay(300));
        Assert.NotSame(glTask, finishedEarly);

        releaseLockSignal.SetResult();
        await taskA;
        var glRes = await glTask;
        Assert.False(glRes.Succeeded);
        Assert.Equal(400, glRes.StatusCode);
    }

    [Fact]
    public async Task Rollback_Releases_Lock_And_TenantIsolation_Remains_Intact()
    {
        var (_, memberId, productId, _) = await SeedActiveMemberAsync();
        var ctxA = new StubTenantContext { UserName = "closer" };
        var ctxB = new StubTenantContext { UserName = "officer" };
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
            var resA = await memberSvc.ChangeStatusAsync(memberId, new ChangeMemberStatusRequest(MemberStatus.Closed, "Will rollback"));
            Assert.True(resA.Succeeded);
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.RollbackAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var loanSvcB = new LoanApplicationService(dbB, ctxB);
        var taskB = Task.Run(() => loanSvcB.SubmitApplicationAsync(new ApplyLoanRequest(
            memberId, productId, "After rollback", 10000m, 12m, InterestMethod.Declining, RepaymentMethod.Emi,
            InstallmentFrequency.Monthly, 12, DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)),
            0, HolidayAdjustmentRule.NextBusinessDay, null)));

        await Task.Delay(250);
        releaseLockSignal.SetResult();
        await taskA;

        // After Task A rolled back, Member is still Active so Task B succeeds!
        var resB = await taskB;
        Assert.True(resB.Succeeded);

        // Tenant isolation: foreign tenant cannot lock or close Tenant A's member
        var foreignCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserRole = AppRoles.Admin };
        var (spForeign, dbForeign, umForeign) = CreateContext(foreignCtx);
        await using var _f = spForeign;
        var foreignRes = await new MemberService(dbForeign, foreignCtx, umForeign)
            .ChangeStatusAsync(memberId, new ChangeMemberStatusRequest(MemberStatus.Closed, "Cross-tenant"));
        Assert.False(foreignRes.Succeeded);
        Assert.Equal(404, foreignRes.StatusCode);
    }
}
