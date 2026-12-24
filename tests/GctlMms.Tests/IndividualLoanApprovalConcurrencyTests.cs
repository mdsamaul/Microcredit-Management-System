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

public class IndividualLoanApprovalConcurrencyTests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync() => _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "loan-checker";
        public string? UserName { get; set; } = "loan-checker";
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

    private async Task<(Guid BranchId, Guid MemberId, Guid ProductId, Guid LoanId)> SeedVerifiedLoanAsync()
    {
        var makerCtx = new StubTenantContext { UserId = "loan-maker", UserName = "loan-maker", UserRole = AppRoles.LoanOfficer };
        var (sp, db, um) = CreateContext(makerCtx);
        await using var _ = sp;

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var product = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = $"LP-IND-{Random.Shared.Next(1000, 9999)}",
            NameEn = "Individual V7 Loan",
            NameBn = "ব্যক্তিগত লোন",
            MinAmount = 1000m,
            MaxAmount = 100000m,
            DefaultInterestRate = 12m,
            IsActive = true
        };
        db.LoanProducts.Add(product);
        await db.SaveChangesAsync();

        var memberSvc = new MemberService(db, makerCtx, um);
        var nid = $"9600{Random.Shared.Next(100000, 999999)}";
        var reg = await memberSvc.RegisterAsync(new RegisterMemberRequest(
            branch.Id, "V7 Individual Member", null, "Father",
            new DateOnly(1992, 4, 15), "Female", "Tailor", 25000m,
            "01711445566", null, "Dhaka", "Dhaka", nid, null, null, null,
            new NomineeDto("Nominee", "Spouse", "1234567890", "01711445567", 100m, null)));
        Assert.True(reg.Succeeded, reg.ErrorMessage);

        var ver = await memberSvc.VerifyKycAsync(reg.Member!.Id, new VerifyMemberKycRequest(KycVerificationStatus.Verified, "Verified"));
        Assert.True(ver.Succeeded, ver.ErrorMessage);

        var loanSvc = new LoanApplicationService(db, makerCtx);
        var apply = await loanSvc.SubmitApplicationAsync(new ApplyLoanRequest(
            reg.Member.Id, product.Id, "Working capital", 10000m, 12m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly, 12,
            DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)),
            0, HolidayAdjustmentRule.NextBusinessDay, null));
        Assert.True(apply.Succeeded, apply.ErrorMessage);

        var checkerCtx = new StubTenantContext { UserId = "loan-verifier", UserName = "loan-verifier", UserRole = AppRoles.Manager };
        var (spV, dbV, _) = CreateContext(checkerCtx);
        await using var _v = spV;
        var verifyLoan = await new LoanApplicationService(dbV, checkerCtx)
            .VerifyAsync(apply.LoanId!.Value, new VerifyLoanRequest(10000m, "Field verified"));
        Assert.True(verifyLoan.Succeeded, verifyLoan.ErrorMessage);

        return (branch.Id, reg.Member.Id, product.Id, apply.LoanId.Value);
    }

    [Fact]
    public async Task Test1_ActiveAndVerifiedMember_ApprovalSucceeds()
    {
        var (_, _, _, loanId) = await SeedVerifiedLoanAsync();
        var checkerCtx = new StubTenantContext();
        var (sp, db, _) = CreateContext(checkerCtx);
        await using var _ = sp;

        var res = await new LoanApplicationService(db, checkerCtx)
            .ReviewAsync(loanId, new ApproveLoanRequest("Approved", 10000m, "Approved by checker"));
        Assert.True(res.Succeeded, res.ErrorMessage);
        Assert.Equal(200, res.StatusCode);

        var loan = await db.Loans.AsNoTracking().FirstAsync(l => l.Id == loanId);
        Assert.Equal(LoanStatus.Approved, loan.Status);
        Assert.Equal(10000m, loan.ApprovedAmount);
        Assert.True(await db.AuditLogs.AnyAsync(a => a.RefId == loan.LoanCode && a.Action == "Approved Loan Application"));
    }

    [Fact]
    public async Task Test2_KycRejectedMember_ApprovalBlocked()
    {
        var (_, memberId, _, loanId) = await SeedVerifiedLoanAsync();
        var ctx = new StubTenantContext();
        var (sp, db, um) = CreateContext(ctx);
        await using var _ = sp;

        var kycRes = await new MemberService(db, ctx, um)
            .VerifyKycAsync(memberId, new VerifyMemberKycRequest(KycVerificationStatus.Rejected, "KYC rejected"));
        Assert.True(kycRes.Succeeded, kycRes.ErrorMessage);

        var approveRes = await new LoanApplicationService(db, ctx)
            .ReviewAsync(loanId, new ApproveLoanRequest("Approved", 10000m, "Should fail"));
        Assert.False(approveRes.Succeeded);
        Assert.Equal(400, approveRes.StatusCode);

        var loan = await db.Loans.AsNoTracking().FirstAsync(l => l.Id == loanId);
        Assert.Equal(LoanStatus.Verified, loan.Status);
    }

    [Fact]
    public async Task Test3_SuspendedMember_ApprovalBlocked()
    {
        var (_, memberId, _, loanId) = await SeedVerifiedLoanAsync();
        var ctx = new StubTenantContext();
        var (sp, db, um) = CreateContext(ctx);
        await using var _ = sp;

        var statusRes = await new MemberService(db, ctx, um)
            .ChangeStatusAsync(memberId, new ChangeMemberStatusRequest(MemberStatus.Suspended, "Suspended"));
        Assert.True(statusRes.Succeeded, statusRes.ErrorMessage);

        var approveRes = await new LoanApplicationService(db, ctx)
            .ReviewAsync(loanId, new ApproveLoanRequest("Approved", 10000m, "Should fail"));
        Assert.False(approveRes.Succeeded);
        Assert.Equal(400, approveRes.StatusCode);

        var loan = await db.Loans.AsNoTracking().FirstAsync(l => l.Id == loanId);
        Assert.Equal(LoanStatus.Verified, loan.Status);
    }

    [Fact]
    public async Task Test4_ClosedMember_ApprovalBlocked()
    {
        var (_, memberId, _, loanId) = await SeedVerifiedLoanAsync();
        var ctx = new StubTenantContext();
        var (sp, db, _) = CreateContext(ctx);
        await using var _ = sp;

        // Simulate closed member state in DB
        await db.Members.Where(m => m.Id == memberId)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, MemberStatus.Closed));

        var approveRes = await new LoanApplicationService(db, ctx)
            .ReviewAsync(loanId, new ApproveLoanRequest("Approved", 10000m, "Should fail"));
        Assert.False(approveRes.Succeeded);
        Assert.Equal(400, approveRes.StatusCode);

        var loan = await db.Loans.AsNoTracking().FirstAsync(l => l.Id == loanId);
        Assert.Equal(LoanStatus.Verified, loan.Status);
    }

    [Fact]
    public async Task Test5_ConcurrentKycRejection_Versus_LoanApproval_SerializesAndBlocksApproval()
    {
        var (_, memberId, _, loanId) = await SeedVerifiedLoanAsync();
        var ctxA = new StubTenantContext { UserId = "kyc-checker", UserName = "kyc-checker" };
        var ctxB = new StubTenantContext { UserId = "loan-checker", UserName = "loan-checker" };
        var (spA, dbA, umA) = CreateContext(ctxA);
        var (spB, dbB, _) = CreateContext(ctxB);
        await using var _a = spA;
        await using var _b = spB;

        var lockHeldSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseLockSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var taskA = Task.Run(() => dbA.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var txA = await dbA.Database.BeginTransactionAsync();
            var kycRes = await new MemberService(dbA, ctxA, umA)
                .VerifyKycAsync(memberId, new VerifyMemberKycRequest(KycVerificationStatus.Rejected, "Concurrent KYC reject"));
            Assert.True(kycRes.Succeeded, kycRes.ErrorMessage);
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.CommitAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var approveTask = Task.Run(() => new LoanApplicationService(dbB, ctxB)
            .ReviewAsync(loanId, new ApproveLoanRequest("Approved", 10000m, "Concurrent approve")));

        var finishedEarly = await Task.WhenAny(approveTask, Task.Delay(300));
        Assert.NotSame(approveTask, finishedEarly);

        releaseLockSignal.SetResult();
        await taskA;

        var approveRes = await approveTask;
        Assert.False(approveRes.Succeeded);
        Assert.Equal(400, approveRes.StatusCode);

        var (_, verifyDb, _) = CreateContext(new StubTenantContext());
        var loan = await verifyDb.Loans.AsNoTracking().FirstAsync(l => l.Id == loanId);
        Assert.Equal(LoanStatus.Verified, loan.Status);
    }

    [Fact]
    public async Task Test6_ConcurrentLoanApproval_Versus_KycRejection_SerializesCleanly()
    {
        var (_, memberId, _, loanId) = await SeedVerifiedLoanAsync();
        var ctxA = new StubTenantContext { UserId = "loan-checker", UserName = "loan-checker" };
        var ctxB = new StubTenantContext { UserId = "kyc-checker", UserName = "kyc-checker" };
        var (spA, dbA, _) = CreateContext(ctxA);
        var (spB, dbB, umB) = CreateContext(ctxB);
        await using var _a = spA;
        await using var _b = spB;

        var lockHeldSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseLockSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var taskA = Task.Run(() => dbA.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var txA = await dbA.Database.BeginTransactionAsync();
            var approveRes = await new LoanApplicationService(dbA, ctxA)
                .ReviewAsync(loanId, new ApproveLoanRequest("Approved", 10000m, "Approved first"));
            Assert.True(approveRes.Succeeded, approveRes.ErrorMessage);
            lockHeldSignal.TrySetResult();
            await releaseLockSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await txA.CommitAsync();
        }));

        await lockHeldSignal.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var kycTask = Task.Run(() => new MemberService(dbB, ctxB, umB)
            .VerifyKycAsync(memberId, new VerifyMemberKycRequest(KycVerificationStatus.Rejected, "KYC reject after approval")));

        var finishedEarly = await Task.WhenAny(kycTask, Task.Delay(300));
        Assert.NotSame(kycTask, finishedEarly);

        releaseLockSignal.SetResult();
        await taskA;

        var kycRes = await kycTask;
        Assert.True(kycRes.Succeeded, kycRes.ErrorMessage);

        var (_, verifyDb, _) = CreateContext(new StubTenantContext());
        var loan = await verifyDb.Loans.AsNoTracking().FirstAsync(l => l.Id == loanId);
        var member = await verifyDb.Members.AsNoTracking().FirstAsync(m => m.Id == memberId);
        Assert.Equal(LoanStatus.Approved, loan.Status);
        Assert.Equal(KycVerificationStatus.Rejected, member.VerificationStatus);
    }

    [Fact]
    public async Task Test7_ApprovalValidationFailure_RollsBackWithNoPartialRecords()
    {
        var (_, _, _, loanId) = await SeedVerifiedLoanAsync();
        var ctx = new StubTenantContext();
        var (sp, db, _) = CreateContext(ctx);
        await using var _ = sp;

        // ApprovedAmount above product MaxAmount (100,000) triggers rollback
        var approveRes = await new LoanApplicationService(db, ctx)
            .ReviewAsync(loanId, new ApproveLoanRequest("Approved", 500000m, "Exceeds max"));
        Assert.False(approveRes.Succeeded);
        Assert.Equal(400, approveRes.StatusCode);

        var loan = await db.Loans.AsNoTracking().FirstAsync(l => l.Id == loanId);
        Assert.Equal(LoanStatus.Verified, loan.Status);
        Assert.Equal(0m, loan.ApprovedAmount);
        Assert.Equal(0, await db.LoanApprovalHistories.CountAsync(h => h.LoanId == loanId && h.Stage == "Approved"));
        Assert.Equal(0, await db.AuditLogs.CountAsync(a => a.RefId == loan.LoanCode && a.Action == "Approved Loan Application"));
    }

    [Fact]
    public async Task Test8_MakerCheckerAndBranchIsolation_Enforced()
    {
        var (_, _, _, loanId) = await SeedVerifiedLoanAsync();

        // Maker cannot approve own application
        var makerCtx = new StubTenantContext { UserId = "loan-maker", UserName = "loan-maker", UserRole = AppRoles.LoanOfficer };
        var (spMaker, dbMaker, _) = CreateContext(makerCtx);
        await using var _m = spMaker;
        var makerRes = await new LoanApplicationService(dbMaker, makerCtx)
            .ReviewAsync(loanId, new ApproveLoanRequest("Approved", 10000m, "Self approve"));
        Assert.False(makerRes.Succeeded);
        Assert.Equal(403, makerRes.StatusCode);

        // Cross-branch manager cannot approve
        var otherBranchCtx = new StubTenantContext { BranchId = Guid.NewGuid(), UserId = "other-mgr", UserName = "other-mgr", UserRole = AppRoles.Manager };
        var (spOther, dbOther, _) = CreateContext(otherBranchCtx);
        await using var _o = spOther;
        var branchRes = await new LoanApplicationService(dbOther, otherBranchCtx)
            .ReviewAsync(loanId, new ApproveLoanRequest("Approved", 10000m, "Cross branch"));
        Assert.False(branchRes.Succeeded);
        Assert.Equal(403, branchRes.StatusCode);

        // Valid checker succeeds and creates AuditLog
        var checkerCtx = new StubTenantContext();
        var (spChecker, dbChecker, _) = CreateContext(checkerCtx);
        await using var _c = spChecker;
        var okRes = await new LoanApplicationService(dbChecker, checkerCtx)
            .ReviewAsync(loanId, new ApproveLoanRequest("Approved", 10000m, "Valid approval"));
        Assert.True(okRes.Succeeded, okRes.ErrorMessage);
        Assert.True(await dbChecker.AuditLogs.AnyAsync(a => a.RefId == okRes.LoanCode && a.Action == "Approved Loan Application"));
    }
}
