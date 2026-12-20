using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Domain.Services;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Web.Controllers;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Reflection;
using Xunit;

namespace GctlMms.Tests;

public class LoanPhase1Tests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync() => _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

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

    private AppDbContext CreateDbContext(ITenantContext tenant)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(_connStr)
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
        var officerCtx = new StubTenantContext { BranchId = branch.Id, UserId = "officer-maker-id", UserName = "officer-maker", UserRole = AppRoles.LoanOfficer };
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

        // Maker-checker: same user (officer-maker) cannot approve their own application
        var selfApproveSvc = new LoanApplicationService(db, new StubTenantContext
        {
            BranchId = branch.Id,
            UserId = "officer-maker-id",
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
            UserId = "branch-manager-id",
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

    [Fact]
    public void LoansMvcController_SimulateSchedule_RequiresAntiForgeryToken()
    {
        var method = typeof(LoansMvcController).GetMethod(nameof(LoansMvcController.SimulateSchedule));
        Assert.NotNull(method);
        Assert.NotNull(method!.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }

    [Fact]
    public async Task LoanApplicationService_WorkflowEnforcement_RejectsInvalidTransitions()
    {
        await using var db = CreateDbContext(new StubTenantContext { UserId = "maker-1", UserName = "maker-1", UserRole = AppRoles.LoanOfficer });
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var product = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = $"PRD-W{Random.Shared.Next(100, 999)}",
            NameEn = "Workflow Product",
            NameBn = "ওয়ার্কফ্লো",
            MinAmount = 5000m,
            MaxAmount = 50000m,
            DefaultInterestRate = 18m,
            DefaultInterestMethod = InterestMethod.Declining,
            DefaultRepaymentMethod = RepaymentMethod.Emi,
            DefaultFrequency = InstallmentFrequency.Monthly,
            DefaultInstallments = 12,
            IsActive = true
        };
        var member = new Member
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch.Id,
            MemberCode = $"MEM-WF-{Random.Shared.Next(1000, 9999)}",
            FullName = "Workflow Member",
            FatherOrSpouseName = "Father",
            DateOfBirth = new DateOnly(1990, 1, 1),
            Occupation = "Trader",
            Phone = "01799000333",
            PresentAddress = "Dhaka",
            PermanentAddress = "Dhaka",
            NidNumber = $"9933{Random.Shared.Next(100000, 999999)}",
            Status = MemberStatus.Active,
            VerificationStatus = KycVerificationStatus.Verified
        };
        db.LoanProducts.Add(product);
        db.Members.Add(member);
        await db.SaveChangesAsync();

        var makerSvc = new LoanApplicationService(db, new StubTenantContext { BranchId = branch.Id, UserId = "maker-1", UserName = "maker-1", UserRole = AppRoles.LoanOfficer });
        var checkerSvc = new LoanApplicationService(db, new StubTenantContext { BranchId = branch.Id, UserId = "checker-1", UserName = "checker-1", UserRole = AppRoles.Manager });

        var applied = await makerSvc.SubmitApplicationAsync(new ApplyLoanRequest(
            member.Id, product.Id, "Business", 20000m, 18m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly,
            12, new DateOnly(2027, 2, 1)));
        Assert.True(applied.Succeeded);
        var loanId = applied.LoanId!.Value;

        // Pending -> Approved must be rejected; state stays Pending
        var directApprove = await checkerSvc.ReviewAsync(loanId, new ApproveLoanRequest("Approved", 20000m, "Skip verify"));
        Assert.False(directApprove.Succeeded);
        Assert.Equal(400, directApprove.StatusCode);
        Assert.Equal(LoanStatus.Pending, (await db.Loans.AsNoTracking().FirstAsync(l => l.Id == loanId)).Status);

        // Pending -> Verified -> Approved succeeds
        var verified = await makerSvc.VerifyAsync(loanId, new VerifyLoanRequest(20000m, "Field OK"));
        Assert.True(verified.Succeeded);
        var approved = await checkerSvc.ReviewAsync(loanId, new ApproveLoanRequest("Approved", 20000m, "OK"));
        Assert.True(approved.Succeeded);

        // Active (Disbursed) -> Approved rejected
        var loanEntity = await db.Loans.FirstAsync(l => l.Id == loanId);
        loanEntity.Status = LoanStatus.Active;
        await db.SaveChangesAsync();
        var activeReview = await checkerSvc.ReviewAsync(loanId, new ApproveLoanRequest("Approved", 20000m, "Bad"));
        Assert.False(activeReview.Succeeded);
        Assert.Equal(400, activeReview.StatusCode);
        Assert.Equal(LoanStatus.Active, (await db.Loans.AsNoTracking().FirstAsync(l => l.Id == loanId)).Status);

        // Rejected -> Approved rejected
        loanEntity.Status = LoanStatus.Rejected;
        await db.SaveChangesAsync();
        var rejectedReview = await checkerSvc.ReviewAsync(loanId, new ApproveLoanRequest("Approved", 20000m, "Bad"));
        Assert.False(rejectedReview.Succeeded);
        Assert.Equal(400, rejectedReview.StatusCode);
        Assert.Equal(LoanStatus.Rejected, (await db.Loans.AsNoTracking().FirstAsync(l => l.Id == loanId)).Status);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task LoanApplicationService_MakerChecker_EnforcesImmutableUserId_IncludingAdmin()
    {
        await using var db = CreateDbContext(new StubTenantContext { UserId = "admin-1", UserName = "admin1", UserRole = AppRoles.Admin });
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var product = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = $"PRD-M{Random.Shared.Next(100, 999)}",
            NameEn = "MC Product",
            NameBn = "এমসি",
            MinAmount = 5000m,
            MaxAmount = 50000m,
            DefaultInterestRate = 18m,
            DefaultInterestMethod = InterestMethod.Declining,
            DefaultRepaymentMethod = RepaymentMethod.Emi,
            DefaultFrequency = InstallmentFrequency.Monthly,
            DefaultInstallments = 12,
            IsActive = true
        };
        var member = new Member
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch.Id,
            MemberCode = $"MEM-MC-{Random.Shared.Next(1000, 9999)}",
            FullName = "MC Member",
            FatherOrSpouseName = "Father",
            DateOfBirth = new DateOnly(1990, 1, 1),
            Occupation = "Trader",
            Phone = "01799000444",
            PresentAddress = "Dhaka",
            PermanentAddress = "Dhaka",
            NidNumber = $"9944{Random.Shared.Next(100000, 999999)}",
            Status = MemberStatus.Active,
            VerificationStatus = KycVerificationStatus.Verified
        };
        db.LoanProducts.Add(product);
        db.Members.Add(member);
        await db.SaveChangesAsync();

        var adminMakerSvc = new LoanApplicationService(db, new StubTenantContext { BranchId = branch.Id, UserId = "admin-1", UserName = "admin1", UserRole = AppRoles.Admin });
        var applied = await adminMakerSvc.SubmitApplicationAsync(new ApplyLoanRequest(
            member.Id, product.Id, "MC Test", 15000m, 18m,
            InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly,
            12, new DateOnly(2027, 2, 1)));
        Assert.True(applied.Succeeded);
        await adminMakerSvc.VerifyAsync(applied.LoanId!.Value, new VerifyLoanRequest(15000m, "OK"));

        // Admin cannot self-approve (even if username changed, UserId matches)
        var adminSameId = new LoanApplicationService(db, new StubTenantContext { BranchId = branch.Id, UserId = "admin-1", UserName = "admin-renamed", UserRole = AppRoles.Admin });
        var adminSelfApprove = await adminSameId.ReviewAsync(applied.LoanId.Value, new ApproveLoanRequest("Approved", 15000m, "Self"));
        Assert.False(adminSelfApprove.Succeeded);
        Assert.Equal(403, adminSelfApprove.StatusCode);

        // Missing identity fails closed
        var anonSvc = new LoanApplicationService(db, new StubTenantContext { BranchId = branch.Id, UserId = null, UserName = null, UserRole = AppRoles.Manager });
        var anonApprove = await anonSvc.ReviewAsync(applied.LoanId.Value, new ApproveLoanRequest("Approved", 15000m, "Anon"));
        Assert.False(anonApprove.Succeeded);
        Assert.Equal(403, anonApprove.StatusCode);

        // Different authorized user approves successfully
        var otherAdminSvc = new LoanApplicationService(db, new StubTenantContext { BranchId = branch.Id, UserId = "admin-2", UserName = "admin2", UserRole = AppRoles.Admin });
        var okApprove = await otherAdminSvc.ReviewAsync(applied.LoanId.Value, new ApproveLoanRequest("Approved", 15000m, "Approved by second admin"));
        Assert.True(okApprove.Succeeded);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task LoansMvcController_BranchIsolation_BlocksCrossBranchAccess()
    {
        await using var db = CreateDbContext(new StubTenantContext { UserId = "admin-1", UserName = "admin1", UserRole = AppRoles.Admin });
        await using var tx = await db.Database.BeginTransactionAsync();

        var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).Take(2).ToListAsync();
        if (branches.Count < 2)
        {
            await tx.RollbackAsync();
            return;
        }

        var branchA = branches[0];
        var branchB = branches[1];
        var product = await db.LoanProducts.AsNoTracking().FirstAsync(p => p.IsActive);
        var memberB = new Member
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branchB.Id,
            MemberCode = $"MEM-BRB-{Random.Shared.Next(1000, 9999)}",
            FullName = "Branch B Member",
            FatherOrSpouseName = "Father",
            DateOfBirth = new DateOnly(1990, 1, 1),
            Occupation = "Trader",
            Phone = "01799000555",
            PresentAddress = "Chattogram",
            PermanentAddress = "Chattogram",
            NidNumber = $"9955{Random.Shared.Next(100000, 999999)}",
            Status = MemberStatus.Active,
            VerificationStatus = KycVerificationStatus.Verified
        };
        db.Members.Add(memberB);
        var loanB = new Loan
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branchB.Id,
            MemberId = memberB.Id,
            LoanProductId = product.Id,
            LoanCode = $"LN-BRB-{Random.Shared.Next(1000, 9999)}",
            Purpose = "Branch B Loan",
            RequestedAmount = 15000m,
            ApprovedAmount = 15000m,
            AnnualInterestRate = 18m,
            InterestMethod = InterestMethod.Declining,
            RepaymentMethod = RepaymentMethod.Emi,
            Frequency = InstallmentFrequency.Monthly,
            InstallmentCount = 12,
            FirstInstallmentDate = new DateOnly(2027, 2, 1),
            Status = LoanStatus.Approved
        };
        db.Loans.Add(loanB);
        await db.SaveChangesAsync();

        var branchACtx = new StubTenantContext { BranchId = branchA.Id, UserId = "mgr-a", UserName = "mgr-a", UserRole = AppRoles.Manager };
        var branchAController = new LoansMvcController(db, branchACtx, new LoanApplicationService(db, branchACtx));

        Assert.IsType<ForbidResult>(await branchAController.Schedule(loanB.Id));
        Assert.IsType<ForbidResult>(await branchAController.Disburse(loanB.Id));

        var approvalView = Assert.IsType<ViewResult>(await branchAController.Approval());
        var approvalLoans = Assert.IsAssignableFrom<List<Loan>>(approvalView.Model);
        Assert.DoesNotContain(approvalLoans, l => l.Id == loanB.Id);

        var verView = Assert.IsType<ViewResult>(await branchAController.Verification());
        var verLoans = Assert.IsAssignableFrom<List<Loan>>(verView.Model);
        Assert.DoesNotContain(verLoans, l => l.Id == loanB.Id);

        var disbView = Assert.IsType<ViewResult>(await branchAController.Disbursement());
        var disbVm = Assert.IsType<LoanDisbursementViewModel>(disbView.Model);
        Assert.DoesNotContain(disbVm.ReadyLoans, l => l.Id == loanB.Id);
        Assert.DoesNotContain(disbVm.HistoryLoans, l => l.Id == loanB.Id);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task LoanApplicationService_ConcurrentDuplicatePending_AllowsAtMostOne()
    {
        var adminCtx = new StubTenantContext { UserId = "conc-admin", UserName = "conc-admin", UserRole = AppRoles.Admin };
        await using var setupDb = CreateDbContext(adminCtx);
        var branch = await setupDb.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var product = await setupDb.LoanProducts.AsNoTracking().FirstAsync(p => p.IsActive);
        var member = new Member
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch.Id,
            MemberCode = $"MEM-CC-{Random.Shared.Next(10000, 99999)}",
            FullName = "Concurrency Member",
            FatherOrSpouseName = "Father",
            DateOfBirth = new DateOnly(1990, 1, 1),
            Occupation = "Trader",
            Phone = "01799000666",
            PresentAddress = "Dhaka",
            PermanentAddress = "Dhaka",
            NidNumber = $"9966{Random.Shared.Next(100000, 999999)}",
            Status = MemberStatus.Active,
            VerificationStatus = KycVerificationStatus.Verified
        };
        setupDb.Members.Add(member);
        await setupDb.SaveChangesAsync();

        try
        {
            var amt = Math.Clamp(10000m, product.MinAmount, product.MaxAmount);
            var req = new ApplyLoanRequest(
                member.Id, product.Id, "Concurrent test", amt, product.DefaultInterestRate,
                product.DefaultInterestMethod, product.DefaultRepaymentMethod, InstallmentFrequency.Monthly,
                12, new DateOnly(2027, 3, 1));

            var t1 = Task.Run(async () =>
            {
                await using var db1 = CreateDbContext(new StubTenantContext { BranchId = branch.Id, UserId = "u1", UserName = "u1", UserRole = AppRoles.LoanOfficer });
                return await new LoanApplicationService(db1, new StubTenantContext { BranchId = branch.Id, UserId = "u1", UserName = "u1", UserRole = AppRoles.LoanOfficer }).SubmitApplicationAsync(req);
            });
            var t2 = Task.Run(async () =>
            {
                await using var db2 = CreateDbContext(new StubTenantContext { BranchId = branch.Id, UserId = "u2", UserName = "u2", UserRole = AppRoles.LoanOfficer });
                return await new LoanApplicationService(db2, new StubTenantContext { BranchId = branch.Id, UserId = "u2", UserName = "u2", UserRole = AppRoles.LoanOfficer }).SubmitApplicationAsync(req);
            });

            var results = await Task.WhenAll(t1, t2);
            Assert.Equal(1, results.Count(r => r.Succeeded));
            Assert.Equal(1, results.Count(r => !r.Succeeded && r.StatusCode == 409));
        }
        finally
        {
            var createdLoans = await setupDb.Loans.Where(l => l.MemberId == member.Id).ToListAsync();
            var loanIds = createdLoans.Select(l => l.Id).ToList();
            if (loanIds.Count > 0)
            {
                var hist = await setupDb.LoanApprovalHistories.Where(h => loanIds.Contains(h.LoanId)).ToListAsync();
                setupDb.LoanApprovalHistories.RemoveRange(hist);
                var codes = createdLoans.Select(l => l.LoanCode).ToList();
                var logs = await setupDb.AuditLogs.Where(a => a.RefId != null && codes.Contains(a.RefId)).ToListAsync();
                setupDb.AuditLogs.RemoveRange(logs);
                setupDb.Loans.RemoveRange(createdLoans);
            }
            setupDb.Members.Remove(member);
            await setupDb.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task LoanValidation_DailyFrequencyRejected_And_InvalidDateRangeRejected()
    {
        var ctx = new StubTenantContext { UserId = "val-1", UserName = "val-1", UserRole = AppRoles.Admin };
        await using var db = CreateDbContext(ctx);
        var prodSvc = new LoanProductService(db, ctx);

        var dailyProd = await prodSvc.SaveAsync(new SaveLoanProductRequest(
            null, null, "Daily Test", "ডেইলি", 1000m, 10000m, 10m,
            InterestMethod.Flat, RepaymentMethod.Emi, InstallmentFrequency.Daily, 30, 1m, 0.5m, true));
        Assert.False(dailyProd.Succeeded);
        Assert.Equal(400, dailyProd.StatusCode);

        var appSvc = new LoanApplicationService(db, ctx);
        var dailyApp = await appSvc.SubmitApplicationAsync(new ApplyLoanRequest(
            Guid.NewGuid(), Guid.NewGuid(), "Daily Loan", 5000m, 10m,
            InterestMethod.Flat, RepaymentMethod.Emi, InstallmentFrequency.Daily, 30, new DateOnly(2027, 2, 1)));
        Assert.False(dailyApp.Succeeded);
        Assert.Equal(400, dailyApp.StatusCode);

        await Assert.ThrowsAsync<ArgumentException>(() => appSvc.GetApplicationsAsync(
            new LoanApplicationFilterRequest(null, new DateOnly(2027, 5, 10), new DateOnly(2027, 5, 1), null, null, null, 1, 15)));
    }

    [Fact]
    public void LoanScheduleCalculator_AllScenarios_MatchExactDecimalRules()
    {
        var start = new DateOnly(2027, 1, 31);

        // 0% Interest (Declining EMI)
        var zeroInt = LoanScheduleCalculator.Generate(12000m, 0m, 12, InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly, start, HolidayAdjustmentRule.None, "clamp");
        Assert.Equal(0m, zeroInt.TotalInterest);
        Assert.Equal(12000m, zeroInt.TotalPayable);
        Assert.Equal(0m, zeroInt.Rows.Last().ClosingBalance);

        // Flat Interest (Monthly)
        var flat = LoanScheduleCalculator.Generate(10000m, 12m, 12, InterestMethod.Flat, RepaymentMethod.Emi, InstallmentFrequency.Monthly, start, HolidayAdjustmentRule.None, "clamp");
        Assert.Equal(1200m, flat.TotalInterest);
        Assert.Equal(11200m, flat.TotalPayable);
        Assert.Equal(10000m, flat.Rows.Sum(r => r.PrincipalDue));
        Assert.Equal(new DateOnly(2027, 2, 28), flat.Rows[1].DueDate);

        // Declining + EMI (Monthly)
        var decEmi = LoanScheduleCalculator.Generate(60000m, 24m, 12, InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly, new DateOnly(2027, 1, 7), HolidayAdjustmentRule.NextBusinessDay, "clamp");
        Assert.Equal(60000m, decEmi.Rows.Sum(r => r.PrincipalDue));
        Assert.Equal(0m, decEmi.Rows.Last().ClosingBalance);
        Assert.Equal(decEmi.TotalPayable, decEmi.Rows.Sum(r => r.TotalDue));

        // Declining + Equal Principal (Weekly)
        var decEqWeekly = LoanScheduleCalculator.Generate(52000m, 26m, 26, InterestMethod.Declining, RepaymentMethod.EqualPrincipal, InstallmentFrequency.Weekly, new DateOnly(2027, 1, 3), HolidayAdjustmentRule.None, "clamp");
        Assert.Equal(52000m, decEqWeekly.Rows.Sum(r => r.PrincipalDue));
        Assert.Equal(0m, decEqWeekly.Rows.Last().ClosingBalance);
        Assert.True(decEqWeekly.FirstInstallment > decEqWeekly.FinalInstallment);

        // Small and large valid amounts
        var small = LoanScheduleCalculator.Generate(100m, 10m, 3, InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly, new DateOnly(2027, 1, 10), HolidayAdjustmentRule.None);
        Assert.Equal(100m, small.Rows.Sum(r => r.PrincipalDue));
        Assert.Equal(0m, small.Rows.Last().ClosingBalance);

        var large = LoanScheduleCalculator.Generate(10_000_000m, 18m, 24, InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Monthly, new DateOnly(2027, 1, 10), HolidayAdjustmentRule.None);
        Assert.Equal(10_000_000m, large.Rows.Sum(r => r.PrincipalDue));
        Assert.Equal(0m, large.Rows.Last().ClosingBalance);

        // Invalid inputs throw ArgumentException
        Assert.Throws<ArgumentException>(() => LoanScheduleCalculator.Generate(10000m, 12m, 0, InterestMethod.Flat, RepaymentMethod.Emi, InstallmentFrequency.Monthly, start));
        Assert.Throws<ArgumentException>(() => LoanScheduleCalculator.Generate(10000m, -1m, 12, InterestMethod.Flat, RepaymentMethod.Emi, InstallmentFrequency.Monthly, start));
        Assert.Throws<ArgumentException>(() => LoanScheduleCalculator.Generate(10000m, 12m, 12, InterestMethod.Flat, RepaymentMethod.Emi, (InstallmentFrequency)999, start));
    }
}
