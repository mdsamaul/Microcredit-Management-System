using System.Data.Common;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GctlMms.Tests;

public class RetryStateRemediationTests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync() => _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "v8-checker";
        public string? UserName { get; set; } = "v8-checker";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed class TestTransientException : Exception
    {
        public TestTransientException() : base("Simulated transient SQL failure.") { }
    }

    private sealed class TestRetryingExecutionStrategy : ExecutionStrategy
    {
        public int RetryCount { get; private set; }

        public TestRetryingExecutionStrategy(ExecutionStrategyDependencies dependencies)
            : base(dependencies, maxRetryCount: 3, maxRetryDelay: TimeSpan.FromMilliseconds(10)) { }

        protected override bool ShouldRetryOn(Exception exception)
        {
            if (exception is TestTransientException || exception.InnerException is TestTransientException)
            {
                RetryCount++;
                return true;
            }
            return false;
        }
    }

    private sealed class FailOnceOnSaveInterceptor : SaveChangesInterceptor
    {
        private int _triggered;
        public int FailuresInjected => _triggered;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.CompareExchange(ref _triggered, 1, 0) == 0)
                throw new TestTransientException();

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private (ServiceProvider Provider, AppDbContext Db, UserManager<ApplicationUser> UserManager) CreateContext(
        ITenantContext tenant,
        IInterceptor? interceptor = null,
        bool useTestRetryStrategy = false)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(tenant);
        services.AddDbContext<AppDbContext>(opts =>
        {
            opts.UseSqlServer(_connStr, sql =>
            {
                if (useTestRetryStrategy)
                    sql.ExecutionStrategy(deps => new TestRetryingExecutionStrategy(deps));
                else
                    sql.EnableRetryOnFailure(3);
            });
            if (interceptor is not null)
                opts.AddInterceptors(interceptor);
        });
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

    private async Task<(Guid MemberId, Guid LoanId, string LoanCode, string MemberCode)> SeedVerifiedLoanAsync()
    {
        var makerCtx = new StubTenantContext { UserId = "v8-maker", UserName = "v8-maker", UserRole = AppRoles.LoanOfficer };
        var (sp, db, um) = CreateContext(makerCtx);
        await using var _ = sp;

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var product = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = $"LP-V8-{Random.Shared.Next(1000, 9999)}",
            NameEn = "V8 Retry Loan",
            NameBn = "ভি৮ লোন",
            MinAmount = 1000m,
            MaxAmount = 100000m,
            DefaultInterestRate = 12m,
            IsActive = true
        };
        db.LoanProducts.Add(product);
        await db.SaveChangesAsync();

        var memberSvc = new MemberService(db, makerCtx, um);
        var nid = $"9700{Random.Shared.Next(100000, 999999)}";
        var reg = await memberSvc.RegisterAsync(new RegisterMemberRequest(
            branch.Id, "V8 Member", null, "Father",
            new DateOnly(1992, 5, 20), "Female", "Tailor", 25000m,
            "01711556677", null, "Dhaka", "Dhaka", nid, null, null, null,
            new NomineeDto("Nominee", "Spouse", "1234567890", "01711556678", 100m, null)));
        Assert.True(reg.Succeeded, reg.ErrorMessage);

        var ver = await memberSvc.VerifyKycAsync(reg.Member!.Id, new VerifyMemberKycRequest(KycVerificationStatus.Verified, "Verified"));
        Assert.True(ver.Succeeded, ver.ErrorMessage);

        var apply = await new LoanApplicationService(db, makerCtx).SubmitApplicationAsync(new ApplyLoanRequest(
            reg.Member.Id, product.Id, "Working capital", 10000m, 12m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly, 12,
            DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)),
            0, HolidayAdjustmentRule.NextBusinessDay, null));
        Assert.True(apply.Succeeded, apply.ErrorMessage);

        var verifierCtx = new StubTenantContext { UserId = "v8-verifier", UserName = "v8-verifier", UserRole = AppRoles.Manager };
        var (spV, dbV, _) = CreateContext(verifierCtx);
        await using var _v = spV;
        var verifyLoan = await new LoanApplicationService(dbV, verifierCtx)
            .VerifyAsync(apply.LoanId!.Value, new VerifyLoanRequest(10000m, "Field verified"));
        Assert.True(verifyLoan.Succeeded, verifyLoan.ErrorMessage);

        return (reg.Member.Id, apply.LoanId.Value, apply.LoanCode!, reg.Member.MemberCode);
    }

    [Fact]
    public async Task TransientFailureDuringSaveChanges_RetriesCleanly_WithZeroDuplicateLogs()
    {
        var (_, loanId, loanCode, _) = await SeedVerifiedLoanAsync();
        var interceptor = new FailOnceOnSaveInterceptor();
        var checkerCtx = new StubTenantContext();
        var (sp, db, _) = CreateContext(checkerCtx, interceptor, useTestRetryStrategy: true);
        await using var _ = sp;

        var res = await new LoanApplicationService(db, checkerCtx)
            .ReviewAsync(loanId, new ApproveLoanRequest("Approved", 10000m, "Approved after transient retry"));

        Assert.True(res.Succeeded, res.ErrorMessage);
        Assert.Equal(1, interceptor.FailuresInjected);

        var (_, verifyDb, _) = CreateContext(new StubTenantContext());
        await using var _v = verifyDb;
        var loan = await verifyDb.Loans.AsNoTracking().FirstAsync(l => l.Id == loanId);
        Assert.Equal(LoanStatus.Approved, loan.Status);
        Assert.Equal(1, await verifyDb.LoanApprovalHistories.CountAsync(h => h.LoanId == loanId && h.Stage == "Approved"));
        Assert.Equal(1, await verifyDb.AuditLogs.CountAsync(a => a.RefId == loanCode && a.Action == "Approved Loan Application"));
    }

    [Fact]
    public async Task TransientFailureDuringVerifyKyc_RetriesCleanly_WithZeroDuplicateLogs()
    {
        var (memberId, _, _, memberCode) = await SeedVerifiedLoanAsync();
        var interceptor = new FailOnceOnSaveInterceptor();
        var checkerCtx = new StubTenantContext();
        var (sp, db, um) = CreateContext(checkerCtx, interceptor, useTestRetryStrategy: true);
        await using var _ = sp;

        var res = await new MemberService(db, checkerCtx, um)
            .VerifyKycAsync(memberId, new VerifyMemberKycRequest(KycVerificationStatus.Rejected, "Rejected after transient retry"));

        Assert.True(res.Succeeded, res.ErrorMessage);
        Assert.Equal(1, interceptor.FailuresInjected);

        var (_, verifyDb, _) = CreateContext(new StubTenantContext());
        await using var _v = verifyDb;
        var member = await verifyDb.Members.AsNoTracking().FirstAsync(m => m.Id == memberId);
        Assert.Equal(KycVerificationStatus.Rejected, member.VerificationStatus);
        Assert.Equal(1, await verifyDb.AuditLogs.CountAsync(a => a.RefId == memberCode && a.Action == "KYC Rejected"));
    }

    [Fact]
    public async Task TransientFailureDuringChangeStatus_RetriesCleanly_WithZeroDuplicateLogs()
    {
        var (memberId, _, _, memberCode) = await SeedVerifiedLoanAsync();
        var interceptor = new FailOnceOnSaveInterceptor();
        var checkerCtx = new StubTenantContext();
        var (sp, db, um) = CreateContext(checkerCtx, interceptor, useTestRetryStrategy: true);
        await using var _ = sp;

        var res = await new MemberService(db, checkerCtx, um)
            .ChangeStatusAsync(memberId, new ChangeMemberStatusRequest(MemberStatus.Suspended, "Suspended after transient retry"));

        Assert.True(res.Succeeded, res.ErrorMessage);
        Assert.Equal(1, interceptor.FailuresInjected);

        var (_, verifyDb, _) = CreateContext(new StubTenantContext());
        await using var _v = verifyDb;
        var member = await verifyDb.Members.AsNoTracking().FirstAsync(m => m.Id == memberId);
        Assert.Equal(MemberStatus.Suspended, member.Status);
        Assert.Equal(1, await verifyDb.AuditLogs.CountAsync(a => a.RefId == memberCode && a.Action == "Changed Member Status"));
    }

    [Fact]
    public async Task OuterTransaction_DoesNotClearChangeTracker_And_CommitsCleanly()
    {
        var (memberId, loanId, loanCode, memberCode) = await SeedVerifiedLoanAsync();
        var checkerCtx = new StubTenantContext();
        var (sp, db, um) = CreateContext(checkerCtx);
        await using var _ = sp;

        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var outerTx = await db.Database.BeginTransactionAsync();

            db.AuditLogs.Add(new AuditLog
            {
                TenantId = DbSeeder.DefaultTenantId,
                Module = "Member Management",
                Action = "Outer Tx Marker",
                RefId = memberCode,
                ActorName = "outer-caller",
                ActorRole = AppRoles.Admin,
                Details = "Must survive inner VerifyKycAsync and ReviewAsync"
            });

            var approveRes = await new LoanApplicationService(db, checkerCtx)
                .ReviewAsync(loanId, new ApproveLoanRequest("Approved", 10000m, "Inside outer tx"));
            Assert.True(approveRes.Succeeded, approveRes.ErrorMessage);

            var kycRes = await new MemberService(db, checkerCtx, um)
                .VerifyKycAsync(memberId, new VerifyMemberKycRequest(KycVerificationStatus.Rejected, "Inside outer tx"));
            Assert.True(kycRes.Succeeded, kycRes.ErrorMessage);

            await outerTx.CommitAsync();
        });

        var (_, verifyDb, _) = CreateContext(new StubTenantContext());
        await using var _v = verifyDb;
        Assert.True(await verifyDb.AuditLogs.AnyAsync(a => a.RefId == memberCode && a.Action == "Outer Tx Marker"));
        Assert.True(await verifyDb.AuditLogs.AnyAsync(a => a.RefId == loanCode && a.Action == "Approved Loan Application"));
        Assert.True(await verifyDb.AuditLogs.AnyAsync(a => a.RefId == memberCode && a.Action == "KYC Rejected"));
    }
}
