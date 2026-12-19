using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Web.Controllers;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GctlMms.Tests;

public class LoanPhase1Tests
{
    private const string TestConn = "Server=192.168.0.221,1433;Database=GctlMmsDb;User Id=sa;Password=GCTL#123;TrustServerCertificate=True;MultipleActiveResultSets=true";

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; init; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; init; }
        public string? UserId { get; init; } = "qa-officer";
        public string? UserName { get; init; } = "qa-officer";
        public string? UserRole { get; init; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed class StubLoanProductService : ILoanProductService
    {
        public Task<LoanProductListResultDto> GetProductsAsync(LoanProductFilterRequest filter, CancellationToken ct = default) =>
            Task.FromResult(new LoanProductListResultDto(new(), 0, 1, 10, 1, 0, 0, 0, 0));
        public Task<List<LoanProductDetailDto>> GetActiveProductsAsync(CancellationToken ct = default) =>
            Task.FromResult(new List<LoanProductDetailDto>());
        public Task<LoanProductDetailDto?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<LoanProductDetailDto?>(null);
        public Task<LoanProductOperationResult> SaveAsync(SaveLoanProductRequest request, CancellationToken ct = default) =>
            Task.FromResult(new LoanProductOperationResult(true));
        public Task<LoanProductOperationResult> ToggleStatusAsync(Guid id, bool isActive, CancellationToken ct = default) =>
            Task.FromResult(new LoanProductOperationResult(true));
        public Task<LoanProductOperationResult> DeleteAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(new LoanProductOperationResult(true));
    }

    private sealed class StubLoanApplicationService : ILoanApplicationService
    {
        public LoanOperationResult OpResult { get; set; } = new(true, null, 200);
        public Task<LoanApplicationListResultDto> GetApplicationsAsync(LoanApplicationFilterRequest filter, CancellationToken ct = default) =>
            Task.FromResult(new LoanApplicationListResultDto(new(), 0, 1, 15, 1, false, null, new(), new()));
        public Task<LoanApplicationDetailDto?> GetDetailsAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<LoanApplicationDetailDto?>(null);
        public Task<LoanApplicationFormContextDto> GetApplicationFormContextAsync(CancellationToken ct = default) =>
            Task.FromResult(new LoanApplicationFormContextDto("LN-2026-0001", false, new(), new()));
        public Task<LoanOperationResult> SubmitApplicationAsync(ApplyLoanRequest request, string monthEndRule = "clamp", CancellationToken ct = default) =>
            Task.FromResult(OpResult);
        public Task<LoanOperationResult> VerifyAsync(Guid id, VerifyLoanRequest request, CancellationToken ct = default) =>
            Task.FromResult(OpResult);
        public Task<LoanOperationResult> ReviewAsync(Guid id, ApproveLoanRequest request, CancellationToken ct = default) =>
            Task.FromResult(OpResult);
    }

    private static AppDbContext CreateDbContext(ITenantContext tenant)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(TestConn)
            .Options;
        return new AppDbContext(opts, tenant);
    }

    [Fact]
    public void LoanViewModels_FromDto_MapAllProperties()
    {
        var prodDto = new LoanProductListResultDto(new(), 5, 1, 10, 1, 5, 4, 2, 3);
        var prodVm = LoanProductViewModel.FromDto(prodDto, "Jagoron", true);
        Assert.Equal(5, prodVm.TotalProducts);
        Assert.Equal(4, prodVm.ActiveProducts);
        Assert.Equal("Jagoron", prodVm.Search);
        Assert.True(prodVm.IsActive);

        var appDto = new LoanApplicationListResultDto(new(), 12, 2, 10, 2, true, Guid.NewGuid(), new(), new());
        var appFilter = new LoanApplicationFilterRequest("LN-", null, null, null, null, LoanStatus.Pending, 2, 10);
        var appVm = LoanApplicationViewModel.FromDto(appDto, appFilter, "Loan Applications");
        Assert.Equal(12, appVm.TotalCount);
        Assert.Equal(2, appVm.Page);
        Assert.True(appVm.IsBranchLocked);
        Assert.Equal(LoanStatus.Pending, appVm.Status);
    }

    [Fact]
    public async Task LoanProductService_Save_Validation_DuplicateCode_Delete_And_TenantIsolation()
    {
        await using var db = CreateDbContext(new StubTenantContext());
        await using var tx = await db.Database.BeginTransactionAsync();
        var svc = new LoanProductService(db, new StubTenantContext());

        // Invalid range rejected
        var badRange = await svc.SaveAsync(new SaveLoanProductRequest(
            null, "PRD-BAD", "Bad", null, 50000m, 10000m, 12m,
            InterestMethod.Flat, RepaymentMethod.Emi, InstallmentFrequency.Weekly, 40, 1m, 0.5m));
        Assert.False(badRange.Succeeded);
        Assert.Equal(400, badRange.StatusCode);

        // Create Flat Weekly product
        var code = $"PRD-QA{Random.Shared.Next(10, 99)}";
        var created = await svc.SaveAsync(new SaveLoanProductRequest(
            null, code, "QA Weekly Flat", "সাপ্তাহিক ফ্ল্যাট", 5000m, 50000m, 12m,
            InterestMethod.Flat, RepaymentMethod.Emi, InstallmentFrequency.Weekly, 46, 1m, 0.5m));
        Assert.True(created.Succeeded);
        Assert.Equal(201, created.StatusCode);
        Assert.True(created.Product!.SampleFirstInstallment > 0m);

        // Duplicate code rejected with 409
        var dup = await svc.SaveAsync(new SaveLoanProductRequest(
            null, code.ToLowerInvariant(), "Dup", null, 5000m, 50000m, 12m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly, 12, 1m, 0.5m));
        Assert.False(dup.Succeeded);
        Assert.Equal(409, dup.StatusCode);

        // Update & Toggle
        var updated = await svc.SaveAsync(new SaveLoanProductRequest(
            created.Product.Id, code, "QA Weekly Updated", "আপডেটেড", 6000m, 60000m, 14m,
            InterestMethod.Declining, RepaymentMethod.EqualPrincipal, InstallmentFrequency.Monthly, 12, 1m, 0.5m));
        Assert.True(updated.Succeeded);
        Assert.Equal("QA Weekly Updated", updated.Product!.NameEn);

        var toggled = await svc.ToggleStatusAsync(created.Product.Id, false);
        Assert.True(toggled.Succeeded);
        Assert.False(toggled.Product!.IsActive);

        // Referenced product cannot be deleted
        var usedProductId = await db.Loans.AsNoTracking().Select(l => (Guid?)l.LoanProductId).FirstOrDefaultAsync();
        if (usedProductId.HasValue)
        {
            var delBlocked = await svc.DeleteAsync(usedProductId.Value);
            Assert.False(delBlocked.Succeeded);
            Assert.Equal(400, delBlocked.StatusCode);
        }

        // Unreferenced product can be deleted
        var deleted = await svc.DeleteAsync(created.Product.Id);
        Assert.True(deleted.Succeeded);

        // Foreign tenant isolation
        await using var foreignDb = CreateDbContext(new StubTenantContext { TenantId = Guid.NewGuid() });
        var foreignSvc = new LoanProductService(foreignDb, new StubTenantContext { TenantId = Guid.NewGuid() });
        var foreignList = await foreignSvc.GetProductsAsync(new LoanProductFilterRequest());
        Assert.Empty(foreignList.Items);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task LoanApplicationService_Eligibility_DuplicatePending_Workflow_MakerChecker_And_Isolation()
    {
        await using var db = CreateDbContext(new StubTenantContext { UserName = "officer-maker", UserRole = AppRoles.LoanOfficer });
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var officerCtx = new StubTenantContext { BranchId = branch.Id, UserName = "officer-maker", UserRole = AppRoles.LoanOfficer };
        var officerSvc = new LoanApplicationService(db, officerCtx);

        // Create a fresh Verified & Active member and fresh active product inside tx
        var freshProduct = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = $"PRD-T{Random.Shared.Next(100, 999)}",
            NameEn = "QA Loan Product",
            NameBn = "কিউএ প্রোডাক্ট",
            MinAmount = 5000m,
            MaxAmount = 50000m,
            DefaultInterestRate = 18m,
            DefaultInterestMethod = InterestMethod.Declining,
            DefaultRepaymentMethod = RepaymentMethod.Emi,
            DefaultFrequency = InstallmentFrequency.Monthly,
            DefaultInstallments = 12,
            IsActive = true
        };
        var unverifiedMember = new Member
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch.Id,
            MemberCode = $"MEM-QA-{Random.Shared.Next(1000, 9999)}",
            FullName = "Unverified Member",
            FatherOrSpouseName = "Father",
            DateOfBirth = new DateOnly(1992, 1, 1),
            Occupation = "Tailor",
            Phone = "01799000111",
            PresentAddress = "Dhaka",
            PermanentAddress = "Dhaka",
            NidNumber = $"9911{Random.Shared.Next(100000, 999999)}",
            Status = MemberStatus.Inactive,
            VerificationStatus = KycVerificationStatus.Pending
        };
        var verifiedMember = new Member
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch.Id,
            MemberCode = $"MEM-QA-{Random.Shared.Next(1000, 9999)}",
            FullName = "Verified Member",
            FatherOrSpouseName = "Father",
            DateOfBirth = new DateOnly(1992, 1, 1),
            Occupation = "Tailor",
            Phone = "01799000222",
            PresentAddress = "Dhaka",
            PermanentAddress = "Dhaka",
            NidNumber = $"9922{Random.Shared.Next(100000, 999999)}",
            Status = MemberStatus.Active,
            VerificationStatus = KycVerificationStatus.Verified
        };

        db.LoanProducts.Add(freshProduct);
        db.Members.AddRange(unverifiedMember, verifiedMember);
        await db.SaveChangesAsync();

        // Unverified/inactive member rejected
        var badMemberRes = await officerSvc.SubmitApplicationAsync(new ApplyLoanRequest(
            unverifiedMember.Id, freshProduct.Id, "Sewing", 10000m, 18m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly,
            12, new DateOnly(2027, 2, 1)));
        Assert.False(badMemberRes.Succeeded);
        Assert.Equal(400, badMemberRes.StatusCode);

        // Out-of-range amount rejected
        var badAmtRes = await officerSvc.SubmitApplicationAsync(new ApplyLoanRequest(
            verifiedMember.Id, freshProduct.Id, "Sewing", 90000m, 18m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly,
            12, new DateOnly(2027, 2, 1)));
        Assert.False(badAmtRes.Succeeded);
        Assert.Equal(400, badAmtRes.StatusCode);

        // Valid application succeeds
        var applied = await officerSvc.SubmitApplicationAsync(new ApplyLoanRequest(
            verifiedMember.Id, freshProduct.Id, "Tailoring expansion", 20000m, 18m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly,
            12, new DateOnly(2027, 2, 1)));
        Assert.True(applied.Succeeded);
        Assert.Equal(201, applied.StatusCode);

        // Duplicate pending application rejected with 409
        var dupPending = await officerSvc.SubmitApplicationAsync(new ApplyLoanRequest(
            verifiedMember.Id, freshProduct.Id, "Duplicate", 15000m, 18m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly,
            12, new DateOnly(2027, 2, 1)));
        Assert.False(dupPending.Succeeded);
        Assert.Equal(409, dupPending.StatusCode);

        // Verify transitions Pending -> Verified
        var verified = await officerSvc.VerifyAsync(applied.LoanId!.Value, new VerifyLoanRequest(20000m, "Verified field"));
        Assert.True(verified.Succeeded);
        Assert.Equal("Verified", verified.Status);

        // Maker-checker: same non-Admin user (officer-maker) cannot approve their own application
        var selfApproveSvc = new LoanApplicationService(db, new StubTenantContext
        {
            BranchId = branch.Id,
            UserName = "officer-maker",
            UserRole = AppRoles.Manager
        });
        var selfApprove = await selfApproveSvc.ReviewAsync(applied.LoanId.Value, new ApproveLoanRequest("Approved", 20000m, "Self"));
        Assert.False(selfApprove.Succeeded);
        Assert.Equal(403, selfApprove.StatusCode);

        // Different Manager approves successfully
        var checkerSvc = new LoanApplicationService(db, new StubTenantContext
        {
            BranchId = branch.Id,
            UserName = "branch-manager",
            UserRole = AppRoles.Manager
        });
        var approved = await checkerSvc.ReviewAsync(applied.LoanId.Value, new ApproveLoanRequest("Approved", 20000m, "Approved"));
        Assert.True(approved.Succeeded);
        Assert.Equal("Approved", approved.Status);

        // Cannot re-approve already Approved loan
        var reApprove = await checkerSvc.ReviewAsync(applied.LoanId.Value, new ApproveLoanRequest("Approved", 20000m, "Again"));
        Assert.False(reApprove.Succeeded);
        Assert.Equal(400, reApprove.StatusCode);

        // Cross-branch isolation
        var otherBranchSvc = new LoanApplicationService(db, new StubTenantContext
        {
            BranchId = Guid.NewGuid(),
            UserName = "other-mgr",
            UserRole = AppRoles.Manager
        });
        Assert.Null(await otherBranchSvc.GetDetailsAsync(applied.LoanId.Value));

        // Details & schedule preview
        var details = await checkerSvc.GetDetailsAsync(applied.LoanId.Value);
        Assert.NotNull(details);
        Assert.True(details!.PreviewTotalPayable > 20000m);
        Assert.Equal(3, details.History.Count);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task LoansController_Apply_Returns409_WhenServiceReturnsConflict()
    {
        var controller = new LoansController(
            CreateDbContext(new StubTenantContext()),
            new StubTenantContext(),
            new StubLoanProductService(),
            new StubLoanApplicationService { OpResult = new LoanOperationResult(false, "Duplicate pending", 409) });

        var res = await controller.Apply(new ApplyLoanRequest(
            Guid.NewGuid(), Guid.NewGuid(), "Test", 10000m, 18m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly,
            12, new DateOnly(2027, 1, 1)));

        var status = Assert.IsType<ObjectResult>(res);
        Assert.Equal(409, status.StatusCode);
    }
}
