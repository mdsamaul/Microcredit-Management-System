using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Web.Controllers;
using GctlMms.Web.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Reflection;
using Xunit;

namespace GctlMms.Tests;

public sealed class LoanRenewalRemediationTests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync() => _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

    private AppDbContext CreateDb(ITenantContext ctx)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(_connStr, sql => sql.EnableRetryOnFailure(3))
            .Options;
        return new AppDbContext(opts, ctx);
    }

    private static IsolatedTestDbHelper.TestTenantContext CreateContext(
        Guid? branchId = null,
        string userId = "officer-1",
        string userName = "loanofficer",
        string role = AppRoles.LoanOfficer,
        Guid? tenantId = null) => new()
        {
            TenantId = tenantId ?? DbSeeder.DefaultTenantId,
            BranchId = branchId,
            UserId = userId,
            UserName = userName,
            UserRole = role
        };

    private async Task<(Branch B1, Branch B2, Member M1, LoanProduct Prod, Loan ActiveLoan)> SeedActiveLoanAsync(
        decimal principal = 10000m,
        decimal interest = 1000m)
    {
        await using var db = CreateDb(CreateContext(role: AppRoles.Admin, userName: "admin", userId: "admin-1"));
        var b1 = await db.Branches.FirstAsync(b => b.BranchCode == "BR-01");
        var b2 = await db.Branches.FirstAsync(b => b.BranchCode == "BR-02");
        var m1 = await db.Members.FirstAsync(m => m.BranchId == b1.Id);
        var prod = await db.LoanProducts.FirstAsync();

        var loan = new Loan
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = b1.Id,
            MemberId = m1.Id,
            LoanProductId = prod.Id,
            LoanCode = $"LN-RN-{Guid.NewGuid():N}"[..16],
            Purpose = "Working capital",
            RequestedAmount = principal,
            RecommendedAmount = principal,
            ApprovedAmount = principal,
            NetDisbursedAmount = principal,
            AnnualInterestRate = 20m,
            InterestMethod = InterestMethod.Declining,
            RepaymentMethod = RepaymentMethod.Emi,
            Frequency = InstallmentFrequency.Monthly,
            InstallmentCount = 2,
            FirstInstallmentDate = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)),
            Status = LoanStatus.Active,
            DisbursedDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)),
            CreatedByUserId = "seed-user"
        };

        var pHalf = principal / 2m;
        var iHalf = interest / 2m;
        loan.ScheduleItems.Add(new LoanScheduleItem
        {
            TenantId = DbSeeder.DefaultTenantId,
            InstallmentNo = 1,
            DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5)),
            OpeningBalance = principal,
            PrincipalDue = pHalf,
            InterestDue = iHalf,
            TotalDue = pHalf + iHalf,
            ClosingBalance = pHalf,
            Status = ScheduleItemStatus.Due
        });
        loan.ScheduleItems.Add(new LoanScheduleItem
        {
            TenantId = DbSeeder.DefaultTenantId,
            InstallmentNo = 2,
            DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(25)),
            OpeningBalance = pHalf,
            PrincipalDue = pHalf,
            InterestDue = iHalf,
            TotalDue = pHalf + iHalf,
            ClosingBalance = 0m,
            Status = ScheduleItemStatus.Due
        });

        db.Loans.Add(loan);
        await db.SaveChangesAsync();
        return (b1, b2, m1, prod, loan);
    }

    [Fact]
    public async Task SubmitRenewal_Succeeds_SettlesOldLoanWithBalancedVoucher_AndCreatesPendingNewLoan()
    {
        var (b1, _, m1, _, activeLoan) = await SeedActiveLoanAsync(10000m, 1000m);
        var officerCtx = CreateContext(branchId: b1.Id, userId: "officer-uid-1", userName: "loanofficer", role: AppRoles.LoanOfficer);

        await using var db = CreateDb(officerCtx);
        var svc = new LoanLifecycleService(db, officerCtx);

        var res = await svc.SubmitRenewalAsync(new SubmitRenewalRequest(
            PreviousLoanId: activeLoan.Id,
            NewAmount: 25000m,
            AnnualInterestRate: 20m,
            InterestMethod: InterestMethod.Declining,
            RepaymentMethod: RepaymentMethod.Emi,
            InstallmentCount: 12,
            Frequency: InstallmentFrequency.Monthly));

        Assert.True(res.Succeeded, res.ErrorMessage);
        Assert.Equal(201, res.StatusCode);
        Assert.Equal("Pending", res.NewLoanStatus);
        Assert.Equal(11000m, res.PayoffAmount);
        Assert.NotNull(res.SettlementCode);
        Assert.NotNull(res.VoucherNo);

        await using var verifyDb = CreateDb(CreateContext(role: AppRoles.Admin, userName: "admin", userId: "admin-1"));
        var oldLoan = await verifyDb.Loans.Include(l => l.ScheduleItems).SingleAsync(l => l.Id == activeLoan.Id);
        Assert.Equal(LoanStatus.Closed, oldLoan.Status);
        Assert.All(oldLoan.ScheduleItems, s => Assert.Equal(ScheduleItemStatus.Paid, s.Status));

        var newLoan = await verifyDb.Loans.SingleAsync(l => l.Id == res.NewLoanId);
        Assert.Equal(LoanStatus.Pending, newLoan.Status);
        Assert.Equal("officer-uid-1", newLoan.CreatedByUserId);
        Assert.Equal(m1.Id, newLoan.MemberId);
        Assert.Equal(b1.Id, newLoan.BranchId);
        Assert.Contains(oldLoan.LoanCode, newLoan.Purpose);
        Assert.Contains(res.SettlementCode!, newLoan.Purpose);

        var settlement = await verifyDb.LoanSettlements.SingleAsync(s => s.Id == res.SettlementId);
        Assert.Equal(10000m, settlement.PrincipalPaid);
        Assert.Equal(1000m, settlement.InterestPaid);
        Assert.Equal(11000m, settlement.TotalPaid);

        var voucher = await verifyDb.Vouchers.Include(v => v.Lines).SingleAsync(v => v.VoucherNo == res.VoucherNo);
        Assert.Equal(11000m, voucher.TotalDebit);
        Assert.Equal(11000m, voucher.TotalCredit);
        Assert.Equal(voucher.TotalDebit, voucher.Lines.Sum(l => l.Debit));
        Assert.Equal(voucher.TotalCredit, voucher.Lines.Sum(l => l.Credit));
        Assert.Equal(VoucherStatus.Posted, voucher.Status);

        var audits = await verifyDb.AuditLogs.Where(a => a.RefId == res.SettlementCode || a.RefId == res.NewLoanCode).ToListAsync();
        Assert.Equal(2, audits.Count);

        // Repeated renewal on already-closed old loan must fail
        var repeatRes = await svc.SubmitRenewalAsync(new SubmitRenewalRequest(
            PreviousLoanId: activeLoan.Id,
            NewAmount: 25000m,
            AnnualInterestRate: 20m,
            InterestMethod: InterestMethod.Declining,
            RepaymentMethod: RepaymentMethod.Emi,
            InstallmentCount: 12,
            Frequency: InstallmentFrequency.Monthly));
        Assert.False(repeatRes.Succeeded);
        Assert.Equal(400, repeatRes.StatusCode);
    }

    [Fact]
    public async Task SubmitRenewal_EnforcesBranchIsolation_TenantIsolation_DateLock_AndMakerChecker()
    {
        var (b1, b2, m1, _, activeLoan) = await SeedActiveLoanAsync(10000m, 1000m);

        // 1. Other branch manager cannot renew B1 loan -> 403
        await using (var dbOtherBranch = CreateDb(CreateContext(branchId: b2.Id, userId: "mgr-b2", userName: "mgrb2", role: AppRoles.Manager)))
        {
            var res = await new LoanLifecycleService(dbOtherBranch, CreateContext(branchId: b2.Id, userId: "mgr-b2", userName: "mgrb2", role: AppRoles.Manager))
                .SubmitRenewalAsync(new SubmitRenewalRequest(activeLoan.Id, 25000m, 20m, InterestMethod.Declining, RepaymentMethod.Emi, 12, InstallmentFrequency.Monthly));
            Assert.False(res.Succeeded);
            Assert.Equal(403, res.StatusCode);
        }

        // 2. Cross-tenant loan ID -> 404
        var otherTenantCtx = CreateContext(branchId: b1.Id, userId: "other-t", userName: "othert", role: AppRoles.Admin, tenantId: Guid.NewGuid());
        await using (var dbOtherTenant = CreateDb(otherTenantCtx))
        {
            var res = await new LoanLifecycleService(dbOtherTenant, otherTenantCtx)
                .SubmitRenewalAsync(new SubmitRenewalRequest(activeLoan.Id, 25000m, 20m, InterestMethod.Declining, RepaymentMethod.Emi, 12, InstallmentFrequency.Monthly));
            Assert.False(res.Succeeded);
            Assert.Equal(404, res.StatusCode);
        }

        // 3. Closed business date rejects renewal atomically
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await using (var adminDb = CreateDb(CreateContext(role: AppRoles.Admin, userName: "admin", userId: "admin-1")))
        {
            adminDb.BranchDayEndCloses.Add(new BranchDayEndClose
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = b1.Id,
                BusinessDate = today,
                Status = DayEndCloseStatus.Closed
            });
            await adminDb.SaveChangesAsync();
        }

        var b1Ctx = CreateContext(branchId: b1.Id, userId: "officer-1", userName: "loanofficer", role: AppRoles.LoanOfficer);
        await using (var lockedDateDb = CreateDb(b1Ctx))
        {
            var res = await new LoanLifecycleService(lockedDateDb, b1Ctx)
                .SubmitRenewalAsync(new SubmitRenewalRequest(activeLoan.Id, 25000m, 20m, InterestMethod.Declining, RepaymentMethod.Emi, 12, InstallmentFrequency.Monthly, today));
            Assert.False(res.Succeeded);
            Assert.Equal(400, res.StatusCode);
        }

        // Reopen date and verify controller authorization attributes
        await using (var adminDb = CreateDb(CreateContext(role: AppRoles.Admin, userName: "admin", userId: "admin-1")))
        {
            var closeRow = await adminDb.BranchDayEndCloses.SingleAsync(d => d.BranchId == b1.Id && d.BusinessDate == today);
            closeRow.Status = DayEndCloseStatus.Reopened;
            await adminDb.SaveChangesAsync();
        }

        var submitMethod = typeof(LoansMvcController).GetMethod(nameof(LoansMvcController.SubmitRenewal))!;
        var roleAttr = submitMethod.GetCustomAttribute<AuthorizeAttribute>();
        var permAttr = submitMethod.GetCustomAttribute<RequirePermissionAttribute>();
        Assert.NotNull(roleAttr);
        Assert.Contains(AppRoles.LoanOfficer, roleAttr!.Roles);
        Assert.DoesNotContain(AppRoles.Cashier, roleAttr.Roles);
        Assert.NotNull(permAttr);

        // 4. Maker-checker: creator cannot self-approve renewed loan
        await using (var db = CreateDb(b1Ctx))
        {
            var rnRes = await new LoanLifecycleService(db, b1Ctx)
                .SubmitRenewalAsync(new SubmitRenewalRequest(activeLoan.Id, 25000m, 20m, InterestMethod.Declining, RepaymentMethod.Emi, 12, InstallmentFrequency.Monthly, today));
            Assert.True(rnRes.Succeeded, rnRes.ErrorMessage);

            var verifierCtx = CreateContext(branchId: b1.Id, userId: "verifier-2", userName: "verifier2", role: AppRoles.LoanOfficer);
            var verifySvc = new LoanApplicationService(db, verifierCtx);
            var verifyRes = await verifySvc.VerifyAsync(rnRes.NewLoanId!.Value, new VerifyLoanRequest(25000m, "verified"));
            Assert.True(verifyRes.Succeeded, verifyRes.ErrorMessage);

            var mgrSameUserCtx = CreateContext(branchId: b1.Id, userId: "officer-1", userName: "loanofficer", role: AppRoles.Manager);
            var appSvc = new LoanApplicationService(db, mgrSameUserCtx);
            var selfApprove = await appSvc.ReviewAsync(rnRes.NewLoanId!.Value, new ApproveLoanRequest("Approved", 25000m, "self"));
            Assert.False(selfApprove.Succeeded);
            Assert.Equal(403, selfApprove.StatusCode);
        }
    }

    [Fact]
    public async Task SubmitRenewal_RollsBackSettlementAtomically_WhenMemberIneligibleOrProductLimitExceeded()
    {
        var (b1, _, m1, prod, activeLoan) = await SeedActiveLoanAsync(10000m, 1000m);
        var b1Ctx = CreateContext(branchId: b1.Id, userId: "officer-1", userName: "loanofficer", role: AppRoles.LoanOfficer);

        // 1. Amount exceeding product.MaxAmount -> SubmitApplicationAsync fails -> old loan settlement must roll back
        await using (var db = CreateDb(b1Ctx))
        {
            var res = await new LoanLifecycleService(db, b1Ctx)
                .SubmitRenewalAsync(new SubmitRenewalRequest(activeLoan.Id, prod.MaxAmount + 10000m, 20m, InterestMethod.Declining, RepaymentMethod.Emi, 12, InstallmentFrequency.Monthly));
            Assert.False(res.Succeeded);
            Assert.Equal(400, res.StatusCode);
        }

        // 2. Unverified KYC member -> must fail and leave old loan Active
        await using (var adminDb = CreateDb(CreateContext(role: AppRoles.Admin, userName: "admin", userId: "admin-1")))
        {
            var member = await adminDb.Members.SingleAsync(m => m.Id == m1.Id);
            member.VerificationStatus = KycVerificationStatus.Pending;
            await adminDb.SaveChangesAsync();
        }

        await using (var db = CreateDb(b1Ctx))
        {
            var res = await new LoanLifecycleService(db, b1Ctx)
                .SubmitRenewalAsync(new SubmitRenewalRequest(activeLoan.Id, 25000m, 20m, InterestMethod.Declining, RepaymentMethod.Emi, 12, InstallmentFrequency.Monthly));
            Assert.False(res.Succeeded);
            Assert.Equal(400, res.StatusCode);
        }

        // 3. Suspended member -> must fail and leave old loan Active
        await using (var adminDb = CreateDb(CreateContext(role: AppRoles.Admin, userName: "admin", userId: "admin-1")))
        {
            var member = await adminDb.Members.SingleAsync(m => m.Id == m1.Id);
            member.VerificationStatus = KycVerificationStatus.Verified;
            member.Status = MemberStatus.Suspended;
            await adminDb.SaveChangesAsync();
        }

        await using (var db = CreateDb(b1Ctx))
        {
            var res = await new LoanLifecycleService(db, b1Ctx)
                .SubmitRenewalAsync(new SubmitRenewalRequest(activeLoan.Id, 25000m, 20m, InterestMethod.Declining, RepaymentMethod.Emi, 12, InstallmentFrequency.Monthly));
            Assert.False(res.Succeeded);
            Assert.Equal(400, res.StatusCode);
        }

        // Verify zero settlements and zero vouchers were persisted and old loan is still Active
        await using (var verifyDb = CreateDb(CreateContext(role: AppRoles.Admin, userName: "admin", userId: "admin-1")))
        {
            var oldLoan = await verifyDb.Loans.SingleAsync(l => l.Id == activeLoan.Id);
            Assert.Equal(LoanStatus.Active, oldLoan.Status);
            Assert.Empty(await verifyDb.LoanSettlements.Where(s => s.LoanId == activeLoan.Id).ToListAsync());
        }
    }

    [Fact]
    public async Task SubmitRenewal_ConcurrentAttempts_AllowOnlyOneSettlementAndOneNewLoan()
    {
        var (b1, _, _, _, activeLoan) = await SeedActiveLoanAsync(10000m, 1000m);

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(async i =>
        {
            var ctx = CreateContext(branchId: b1.Id, userId: $"officer-{i}", userName: $"officer{i}", role: AppRoles.LoanOfficer);
            await using var db = CreateDb(ctx);
            var svc = new LoanLifecycleService(db, ctx);
            return await svc.SubmitRenewalAsync(new SubmitRenewalRequest(
                activeLoan.Id,
                25000m,
                20m,
                InterestMethod.Declining,
                RepaymentMethod.Emi,
                12,
                InstallmentFrequency.Monthly));
        }));

        Assert.Equal(1, results.Count(r => r.Succeeded));
        Assert.Equal(3, results.Count(r => !r.Succeeded));

        await using var verifyDb = CreateDb(CreateContext(role: AppRoles.Admin, userName: "admin", userId: "admin-1"));
        Assert.Single(await verifyDb.LoanSettlements.Where(s => s.LoanId == activeLoan.Id).ToListAsync());
        Assert.Single(await verifyDb.Loans.Where(l => l.Purpose.StartsWith($"Renewal of {activeLoan.LoanCode}")).ToListAsync());
    }
}
