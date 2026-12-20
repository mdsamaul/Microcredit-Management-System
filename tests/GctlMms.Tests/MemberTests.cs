using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Web.Controllers;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GctlMms.Tests;

public class MemberTests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync() => _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; init; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; init; }
        public string? UserId { get; init; } = "test-user";
        public string? UserName { get; init; } = "test-user";
        public string? UserRole { get; init; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed class StubMemberService : IMemberService
    {
        public MemberFilterRequest? LastFilter { get; private set; }
        public MemberDetailsSnapshot? DetailsSnapshot { get; set; }
        public MemberOperationResult OperationResult { get; set; } = new(true, null, 200);

        public Task<MemberListResultDto> GetMembersAsync(MemberFilterRequest filter, CancellationToken ct = default)
        {
            LastFilter = filter;
            var item = new MemberDirectoryItemDto(
                Guid.NewGuid(), "MEM-DH-1001", "Fatema Begum", "ফাতেমা বেগম", "Karim",
                new DateOnly(1992, 1, 1), "Female", "Tailoring", 15000m,
                Guid.NewGuid(), "Dhaka Main Branch", "01711-000001", null, "Dhaka", "Dhaka",
                "1234567890", true, "Verified", "Active", new DateOnly(2025, 1, 1),
                null, "mem-dh-1001", 1, 5000m, "Dhaka Samity 1", "Karim", "Spouse", "01711-000002");
            return Task.FromResult(new MemberListResultDto(
                new List<MemberDirectoryItemDto> { item }, 1, 1, 15, 1, false, null,
                new List<MemberOptionDto>(), new List<MemberOptionDto>()));
        }

        public Task<List<MemberOptionDto>> GetAccessibleBranchesAsync(CancellationToken ct = default) =>
            Task.FromResult(new List<MemberOptionDto>());

        public Task<(bool IsBranchLocked, Guid? AssignedBranchId)> GetBranchScopeAsync() =>
            Task.FromResult((false, (Guid?)null));

        public Task<MemberDetailDto?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<MemberDetailDto?>(null);

        public Task<List<MemberSamityDto>> GetMemberSamitiesAsync(Guid memberId, CancellationToken ct = default) =>
            Task.FromResult(new List<MemberSamityDto>());

        public Task<string> ExportCsvAsync(MemberFilterRequest filter, CancellationToken ct = default) =>
            Task.FromResult(string.Empty);

        public Task<Guid?> GetLatestMemberIdAsync(CancellationToken ct = default) =>
            Task.FromResult<Guid?>(null);

        public Task<MemberDetailsSnapshot?> GetDetailsSnapshotAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(DetailsSnapshot);

        public Task<MemberSubPageSnapshot> GetSubPageSnapshotAsync(bool orderByVerification = false, CancellationToken ct = default) =>
            Task.FromResult(new MemberSubPageSnapshot(new(), new(), new()));

        public Task<MemberOperationResult> RegisterAsync(RegisterMemberRequest request, string? nomineeSignatureBase64 = null, CancellationToken ct = default) =>
            Task.FromResult(OperationResult);

        public Task<MemberOperationResult> UpdateProfileAsync(Guid id, UpdateMemberProfileRequest request, string? nidNumber = null, bool? nidVerified = null, string? nomineeName = null, string? nomineeRelation = null, string? nomineePhone = null, CancellationToken ct = default) =>
            Task.FromResult(OperationResult);

        public Task<MemberOperationResult> UpdateNidAsync(Guid id, UpdateMemberNidRequest request, CancellationToken ct = default) =>
            Task.FromResult(OperationResult);

        public Task<MemberOperationResult> UpdateNomineeAsync(Guid id, NomineeDto request, string? signatureBase64 = null, bool removeSignature = false, CancellationToken ct = default) =>
            Task.FromResult(OperationResult);

        public Task<MemberOperationResult> VerifyKycAsync(Guid id, VerifyMemberKycRequest request, CancellationToken ct = default) =>
            Task.FromResult(OperationResult);

        public Task<MemberOperationResult> ChangeStatusAsync(Guid id, ChangeMemberStatusRequest request, CancellationToken ct = default) =>
            Task.FromResult(OperationResult);
    }

    private (ServiceProvider Provider, AppDbContext Db, MemberService Service) CreateLiveService(ITenantContext tenant)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(tenant);
        services.AddDbContext<AppDbContext>(opts => opts.UseSqlServer(_connStr));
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

        var provider = services.BuildServiceProvider();
        var db = provider.GetRequiredService<AppDbContext>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        return (provider, db, new MemberService(db, tenant, userManager));
    }

    [Fact]
    public void MemberViewModel_FromDto_MapsAllProperties()
    {
        var branchId = Guid.NewGuid();
        var samityId = Guid.NewGuid();
        var dto = new MemberListResultDto(
            new List<MemberDirectoryItemDto>(), 25, 2, 15, 2, true, branchId,
            new List<MemberOptionDto> { new(branchId, "Dhaka") },
            new List<MemberOptionDto> { new(samityId, "Samity 1") });

        var filter = new MemberFilterRequest("Fatema", MemberStatus.Active, KycVerificationStatus.Verified, branchId, samityId, 2, 15);
        var vm = MemberViewModel.FromDto(dto, filter);

        Assert.Equal(25, vm.TotalCount);
        Assert.Equal(2, vm.Page);
        Assert.Equal(2, vm.TotalPages);
        Assert.True(vm.IsBranchLocked);
        Assert.Equal(branchId, vm.EffectiveBranchId);
        Assert.Equal("Fatema", vm.Search);
        Assert.Equal(MemberStatus.Active, vm.Status);
        Assert.Equal(KycVerificationStatus.Verified, vm.VerificationStatus);
        Assert.Equal(samityId, vm.SamityId);
    }

    [Fact]
    public async Task MembersMvcController_Index_DelegatesToService()
    {
        var stub = new StubMemberService();
        var controller = new MembersMvcController(stub);

        var result = await controller.Index("Fatema", MemberStatus.Active, KycVerificationStatus.Verified, null, null, 2, 10);

        var viewResult = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<MemberViewModel>(viewResult.Model);
        Assert.Single(vm.Members);
        Assert.NotNull(stub.LastFilter);
        Assert.Equal("Fatema", stub.LastFilter!.Search);
        Assert.Equal(2, stub.LastFilter.Page);
        Assert.Equal(10, stub.LastFilter.PageSize);
    }

    [Fact]
    public async Task MembersMvcController_Details_ReturnsNotFound_WhenNull()
    {
        var stub = new StubMemberService { DetailsSnapshot = null };
        var controller = new MembersMvcController(stub);

        var result = await controller.Details(Guid.NewGuid());
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task MembersController_Register_ReturnsConflict_WhenServiceReturns409()
    {
        var stub = new StubMemberService
        {
            OperationResult = new MemberOperationResult(false, "Duplicate NID", 409)
        };
        var controller = new MembersController(stub);

        var req = new RegisterMemberRequest(
            Guid.NewGuid(), "Test", null, "Father", new DateOnly(1992, 1, 1), "Female", "Tailor", 10000m,
            "01700", null, "Dhaka", "Dhaka", "9999999999", null, null, null,
            new NomineeDto("Nom", "Spouse", "8888888888", "01711", 100m, null));

        var result = await controller.Register(req);
        var status = Assert.IsType<ObjectResult>(result);
        Assert.Equal(409, status.StatusCode);
    }

    [Fact]
    public async Task MemberService_Register_RejectsInvalidInput()
    {
        var (provider, _, svc) = CreateLiveService(new StubTenantContext());
        await using var _ = provider;

        var badReq = new RegisterMemberRequest(
            Guid.NewGuid(), "", null, "Father", new DateOnly(1992, 1, 1), "Female", "Tailor", 10000m,
            "01700", null, "Dhaka", "Dhaka", "9999999999", null, null, null,
            new NomineeDto("Nom", "Spouse", "8888888888", "01711", 100m, null));

        var res = await svc.RegisterAsync(badReq);
        Assert.False(res.Succeeded);
        Assert.Equal(400, res.StatusCode);
    }

    [Fact]
    public async Task MemberService_Register_Update_Verify_Status_And_DuplicateNid_WorkEndToEnd()
    {
        var (provider, db, svc) = CreateLiveService(new StubTenantContext());
        await using var _ = provider;
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var uniqueNid = $"9988{Random.Shared.Next(100000, 999999)}";

        var reg = await svc.RegisterAsync(new RegisterMemberRequest(
            branch.Id, "QA Member One", "কিউএ সদস্য", "Father One",
            new DateOnly(1993, 3, 15), "Female", "Business", 25000m,
            "01799-112233", "qa@test.local", "Mirpur", "Mirpur",
            uniqueNid, null, null, null,
            new NomineeDto("Nominee One", "Spouse", "7766554433", "01799-445566", 100m, "Mirpur")));

        Assert.True(reg.Succeeded);
        Assert.Equal(201, reg.StatusCode);
        Assert.NotNull(reg.Member);
        Assert.StartsWith("MEM-", reg.Member!.MemberCode);
        Assert.False(string.IsNullOrWhiteSpace(reg.PortalUsername));

        // Duplicate NID must be rejected with 409
        var dupNid = await svc.RegisterAsync(new RegisterMemberRequest(
            branch.Id, "QA Member Two", null, "Father Two",
            new DateOnly(1994, 4, 15), "Female", "Business", 20000m,
            "01799-112244", null, "Mirpur", "Mirpur",
            uniqueNid, null, null, null,
            new NomineeDto("Nominee Two", "Spouse", "7766554444", "01799-445577", 100m, "Mirpur")));
        Assert.False(dupNid.Succeeded);
        Assert.Equal(409, dupNid.StatusCode);

        // Update Profile
        var upd = await svc.UpdateProfileAsync(reg.Member.Id, new UpdateMemberProfileRequest(
            branch.Id, "QA Member Updated", "আপডেটেড", "Father One",
            new DateOnly(1993, 3, 15), "Female", "Shopkeeper", 30000m,
            "01799-112233", "qa2@test.local", "Dhanmondi", "Dhanmondi", null));
        Assert.True(upd.Succeeded);
        Assert.Equal("QA Member Updated", upd.Member!.FullName);

        // Verify KYC
        var ver = await svc.VerifyKycAsync(reg.Member.Id, new VerifyMemberKycRequest(KycVerificationStatus.Verified, "All docs valid"));
        Assert.True(ver.Succeeded);
        Assert.Equal("Verified", ver.Member!.VerificationStatus);
        Assert.Equal("Active", ver.Member.Status);

        // Change Status (requires reason)
        var noReason = await svc.ChangeStatusAsync(reg.Member.Id, new ChangeMemberStatusRequest(MemberStatus.Suspended, ""));
        Assert.False(noReason.Succeeded);
        Assert.Equal(400, noReason.StatusCode);

        var suspended = await svc.ChangeStatusAsync(reg.Member.Id, new ChangeMemberStatusRequest(MemberStatus.Suspended, "Temporary hold"));
        Assert.True(suspended.Succeeded);
        Assert.Equal("Suspended", suspended.Member!.Status);

        var auditCount = await db.AuditLogs.CountAsync(a => a.Module == "Member Management" && a.RefId == reg.Member.MemberCode);
        Assert.True(auditCount >= 4);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task MemberService_BranchIsolation_BlocksCrossBranchAccess()
    {
        var (provider, db, _) = CreateLiveService(new StubTenantContext());
        await using var _ = provider;

        var branches = await db.Branches.AsNoTracking().OrderBy(b => b.BranchCode).Take(2).ToListAsync();
        if (branches.Count < 2) return;

        var otherBranchMember = await db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.BranchId == branches[1].Id);
        if (otherBranchMember is null) return;

        var lockedCtx = new StubTenantContext { BranchId = branches[0].Id, UserRole = AppRoles.LoanOfficer };
        var (lockedProvider, _, lockedSvc) = CreateLiveService(lockedCtx);
        await using var __ = lockedProvider;

        var list = await lockedSvc.GetMembersAsync(new MemberFilterRequest());
        Assert.True(list.IsBranchLocked);
        Assert.All(list.Items, m => Assert.Equal(branches[0].Id, m.BranchId));

        var details = await lockedSvc.GetByIdAsync(otherBranchMember.Id);
        Assert.Null(details);

        var verifyOther = await lockedSvc.VerifyKycAsync(otherBranchMember.Id, new VerifyMemberKycRequest(KycVerificationStatus.Verified, "Hack"));
        Assert.False(verifyOther.Succeeded);
        Assert.Equal(403, verifyOther.StatusCode);
    }

    [Fact]
    public async Task MemberService_TenantIsolation_DoesNotLeakOtherTenantMembers()
    {
        var foreignTenant = new StubTenantContext { TenantId = Guid.NewGuid(), UserRole = AppRoles.Admin };
        var (provider, _, svc) = CreateLiveService(foreignTenant);
        await using var _ = provider;

        var list = await svc.GetMembersAsync(new MemberFilterRequest());
        Assert.Empty(list.Items);
        Assert.Equal(0, list.TotalCount);
    }

    [Fact]
    public async Task MemberService_Search_SamityFilter_And_Pagination_WorkCorrectly()
    {
        var (provider, db, svc) = CreateLiveService(new StubTenantContext());
        await using var _ = provider;

        var page1 = await svc.GetMembersAsync(new MemberFilterRequest(Page: 1, PageSize: 1));
        Assert.True(page1.Items.Count <= 1);
        Assert.Equal(1, page1.Page);

        var firstSamity = await db.Samities.AsNoTracking().FirstOrDefaultAsync();
        if (firstSamity is not null)
        {
            var samityFiltered = await svc.GetMembersAsync(new MemberFilterRequest(SamityId: firstSamity.Id));
            Assert.NotNull(samityFiltered.Items);
        }
    }

    [Fact]
    public async Task MemberService_ExportCsv_EscapesQuotesCommasBangla_AndNeutralizesFormulaInjection()
    {
        Assert.Equal("\"'=SUM(A1:A2)\"", MemberService.EscapeCsvCell("=SUM(A1:A2)"));
        Assert.Equal("\"'+8801711\"", MemberService.EscapeCsvCell("+8801711"));
        Assert.Equal("\"'-100\"", MemberService.EscapeCsvCell("-100"));
        Assert.Equal("\"'@cmd\"", MemberService.EscapeCsvCell("@cmd"));
        Assert.Equal("\"'\tcmd\"", MemberService.EscapeCsvCell("\tcmd"));
        Assert.Equal("\"'\rcmd\"", MemberService.EscapeCsvCell("\rcmd"));
        Assert.Equal("\"01711000001\"", MemberService.EscapeCsvCell("01711000001"));

        var (provider, db, svc) = CreateLiveService(new StubTenantContext());
        await using var _ = provider;
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var uniqueNid = $"9977{Random.Shared.Next(100000, 999999)}";

        var reg = await svc.RegisterAsync(new RegisterMemberRequest(
            branch.Id, "=CMD|'/C calc'!A0, \"আলী\"", "আলী", "Father",
            new DateOnly(1992, 1, 1), "Male", "Business", 20000m,
            "01711000099", null, "Dhaka", "Dhaka", uniqueNid, null, null, null,
            new NomineeDto("Nom", "Spouse", "8877665544", "01711000088", 100m, null)));

        Assert.True(reg.Succeeded);

        var csv = await svc.ExportCsvAsync(new MemberFilterRequest(Search: uniqueNid));
        Assert.Contains("\"'=CMD|'/C calc'!A0, \"\"আলী\"\"\"", csv);
        Assert.Contains("\"01711000099\"", csv);
        Assert.Contains($"\"{uniqueNid}\"", csv);

        await tx.RollbackAsync();
    }

    private sealed class FailingRoleUserManager : UserManager<ApplicationUser>
    {
        public FailingRoleUserManager(
            IUserStore<ApplicationUser> store,
            Microsoft.Extensions.Options.IOptions<IdentityOptions> optionsAccessor,
            IPasswordHasher<ApplicationUser> passwordHasher,
            IEnumerable<IUserValidator<ApplicationUser>> userValidators,
            IEnumerable<IPasswordValidator<ApplicationUser>> passwordValidators,
            ILookupNormalizer keyNormalizer,
            IdentityErrorDescriber errors,
            IServiceProvider services,
            Microsoft.Extensions.Logging.ILogger<UserManager<ApplicationUser>> logger)
            : base(store, optionsAccessor, passwordHasher, userValidators, passwordValidators, keyNormalizer, errors, services, logger)
        {
        }

        public override Task<IdentityResult> AddToRoleAsync(ApplicationUser user, string role) =>
            Task.FromResult(IdentityResult.Failed(new IdentityError { Description = "Internal role store secret failure" }));
    }

    [Fact]
    public async Task MemberService_Register_ThrowsAndRollsBack_WhenRoleAssignmentFails()
    {
        var tenant = new StubTenantContext();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ITenantContext>(tenant);
        services.AddDbContext<AppDbContext>(opts => opts.UseSqlServer(_connStr));
        services.AddIdentityCore<ApplicationUser>(opts =>
            {
                opts.Password.RequireDigit = true;
                opts.Password.RequiredLength = 6;
                opts.Password.RequireNonAlphanumeric = false;
                opts.Password.RequireUppercase = false;
                opts.User.RequireUniqueEmail = false;
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddUserManager<FailingRoleUserManager>();

        await using var provider = services.BuildServiceProvider();
        var db = provider.GetRequiredService<AppDbContext>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var svc = new MemberService(db, tenant, userManager);

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var uniqueNid = $"9966{Random.Shared.Next(100000, 999999)}";
        var uniquePhone = $"01766{Random.Shared.Next(100000, 999999)}";

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.RegisterAsync(new RegisterMemberRequest(
                branch.Id, "Rollback Test Member", null, "Father",
                new DateOnly(1992, 1, 1), "Female", "Tailor", 15000m,
                uniquePhone, null, "Dhaka", "Dhaka", uniqueNid, null, null, null,
                new NomineeDto("Nom", "Spouse", "8866554433", "01711000077", 100m, null))));

        Assert.DoesNotContain("secret", ex.Message, StringComparison.OrdinalIgnoreCase);

        var memberPersisted = await db.Members.AsNoTracking().AnyAsync(m => m.NidNumber == uniqueNid);
        var userPersisted = await db.Users.AsNoTracking().AnyAsync(u => u.PhoneNumber == uniquePhone);
        Assert.False(memberPersisted);
        Assert.False(userPersisted);
    }

    [Fact]
    public async Task MemberService_ExportCsv_Exceeds100Records_IgnoresPagination_AndEnforcesFiltersAndBranchIsolation()
    {
        var (provider, db, svc) = CreateLiveService(new StubTenantContext());
        await using var _ = provider;
        await using var tx = await db.Database.BeginTransactionAsync();

        var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).Take(2).ToListAsync();
        Assert.NotEmpty(branches);
        var primaryBranch = branches[0];
        var tag = $"CSVBULK{Random.Shared.Next(1000, 9999)}";

        for (var i = 1; i <= 105; i++)
        {
            db.Members.Add(new GctlMms.Domain.Entities.Member
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = primaryBranch.Id,
                MemberCode = $"{tag}-{i:D3}",
                FullName = i == 1 ? $"=CMD {tag}" : $"Bulk বাংলা {tag} {i}",
                FatherOrSpouseName = "Father",
                DateOfBirth = new DateOnly(1990, 1, 1),
                Gender = "Female",
                Occupation = "Business",
                MonthlyIncome = 10000m,
                Phone = $"01755{i:D6}",
                PresentAddress = "Dhaka",
                PermanentAddress = "Dhaka",
                NidNumber = $"88{Random.Shared.Next(1000, 9999)}{i:D4}",
                Status = i <= 102 ? MemberStatus.Active : MemberStatus.Inactive,
                VerificationStatus = KycVerificationStatus.Verified
            });
        }
        await db.SaveChangesAsync();

        // Pagination independence: Page=2, PageSize=1 must still export all 105 matching records
        var allCsv = await svc.ExportCsvAsync(new MemberFilterRequest(Search: tag, Page: 2, PageSize: 1));
        var dataLines = allCsv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1).ToList();
        Assert.Equal(105, dataLines.Count);
        Assert.Contains($"\"'=CMD {tag}\"", allCsv);
        Assert.Contains($"Bulk বাংলা {tag} 105", allCsv);

        // Status filtering
        var inactiveCsv = await svc.ExportCsvAsync(new MemberFilterRequest(Search: tag, Status: MemberStatus.Inactive));
        var inactiveLines = inactiveCsv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1).ToList();
        Assert.Equal(3, inactiveLines.Count);

        // Branch isolation: locked user on secondary branch requesting primaryBranch.Id must NOT get primaryBranch rows
        if (branches.Count >= 2)
        {
            var lockedCtx = new StubTenantContext { BranchId = branches[1].Id, UserRole = AppRoles.LoanOfficer };
            var lockedSvc = new MemberService(db, lockedCtx, ((ServiceProvider)provider).GetRequiredService<UserManager<ApplicationUser>>());
            var isolatedCsv = await lockedSvc.ExportCsvAsync(new MemberFilterRequest(Search: tag, BranchId: primaryBranch.Id));
            var isolatedLines = isolatedCsv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1).ToList();
            Assert.Empty(isolatedLines);
        }

        await tx.RollbackAsync();
    }
}
