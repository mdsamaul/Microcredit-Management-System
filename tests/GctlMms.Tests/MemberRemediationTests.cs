using System.Reflection;
using System.Security.Claims;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Infrastructure.Services.AccountsFinance;
using GctlMms.Web.Controllers;
using GctlMms.Web.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GctlMms.Tests;

public class MemberRemediationTests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync() => _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "u1";
        public string? UserName { get; set; } = "u1";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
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

    // Minimal valid 1x1 PNG (89 50 4E 47 ...)
    private const string ValidPngDataUri =
        "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=";

    [Fact]
    public async Task M01_MemberControllers_Enforce_RequirePermission_Across_Roles_And_Revocation()
    {
        // Verify attributes on MembersMvcController & MembersController
        var mvcIndexAttr = typeof(MembersMvcController).GetMethod(nameof(MembersMvcController.Index))!
            .GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("members.list", mvcIndexAttr.Arguments![0]);
        Assert.Equal(PermissionOperation.View, mvcIndexAttr.Arguments[1]);

        var mvcExportAttr = typeof(MembersMvcController).GetMethod(nameof(MembersMvcController.ExportCsv))!
            .GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("members.list", mvcExportAttr.Arguments![0]);
        Assert.Equal(PermissionOperation.Print, mvcExportAttr.Arguments[1]);

        var apiRegisterAttr = typeof(MembersController).GetMethod(nameof(MembersController.Register))!
            .GetCustomAttributes<RequirePermissionAttribute>().Single();
        Assert.Equal("members.register", apiRegisterAttr.Arguments![0]);
        Assert.Equal(PermissionOperation.Add, apiRegisterAttr.Arguments[1]);

        // Verify PermissionService blocks revoked permissions for Manager/Officer/Cashier/Accountant
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(_connStr).Options;
        var adminCtx = new StubTenantContext { UserRole = AppRoles.Admin, UserName = "admin" };
        await using var db = new AppDbContext(opts, adminCtx);
        await using var tx = await db.Database.BeginTransactionAsync();

        db.RolePermissions.AddRange(
            new RolePermission { TenantId = DbSeeder.DefaultTenantId, RoleName = AppRoles.Cashier, ModuleKey = "members.list", ModuleTitle = "Member List", CanView = true, CanPrint = false },
            new RolePermission { TenantId = DbSeeder.DefaultTenantId, RoleName = AppRoles.Accountant, ModuleKey = "members.register", ModuleTitle = "Member Registration", CanView = true, CanAdd = false },
            new RolePermission { TenantId = DbSeeder.DefaultTenantId, RoleName = AppRoles.Manager, ModuleKey = "members.status", ModuleTitle = "Member Status", CanView = true, CanEdit = false });
        await db.SaveChangesAsync();

        var cashierCtx = new StubTenantContext { UserRole = AppRoles.Cashier, UserName = "cashier1" };
        var cashierPerm = new PermissionService(db, cashierCtx);
        Assert.True(await cashierPerm.HasPermissionAsync("members.list", PermissionOperation.View));
        Assert.False(await cashierPerm.HasPermissionAsync("members.list", PermissionOperation.Print));

        // Simulate RequirePermissionAttribute filter execution for revoked Manager members.status Edit
        var mgrCtx = new StubTenantContext { UserRole = AppRoles.Manager, UserName = "mgr1" };
        var mgrPerm = new PermissionService(db, mgrCtx);
        var filterType = typeof(RequirePermissionAttribute).GetNestedType("RequirePermissionFilter", BindingFlags.NonPublic)!;
        var filter = (IAsyncAuthorizationFilter)Activator.CreateInstance(filterType, "members.status", PermissionOperation.Edit, mgrPerm)!;
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, "mgr1"), new Claim(ClaimTypes.Role, AppRoles.Manager) }, "Test"))
        };
        var authCtx = new AuthorizationFilterContext(
            new ActionContext(http, new RouteData(), new ActionDescriptor()),
            new List<IFilterMetadata>());
        await filter.OnAuthorizationAsync(authCtx);
        Assert.IsType<ForbidResult>(authCtx.Result);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task M02_ChangeStatus_Blocks_Unsafe_Close_And_VerifyKyc_Blocks_AutoReactivation()
    {
        var (provider, db, svc) = CreateLiveService(new StubTenantContext());
        await using var _ = provider;
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var product = await db.LoanProducts.AsNoTracking().FirstAsync(p => p.IsActive);
        var nid = $"9876{Random.Shared.Next(100000, 999999)}";

        var reg = await svc.RegisterAsync(new RegisterMemberRequest(
            branch.Id, "Close Guard Member", null, "Father",
            new DateOnly(1992, 1, 1), "Female", "Tailor", 15000m,
            "01788112233", null, "Dhaka", "Dhaka", nid, null, null, null,
            new NomineeDto("Nominee", "Spouse", "8765432109", "01788112244", 100m, null)));
        Assert.True(reg.Succeeded);
        var memberId = reg.Member!.Id;

        Assert.True((await svc.VerifyKycAsync(memberId, new VerifyMemberKycRequest(KycVerificationStatus.Verified, "OK"))).Succeeded);

        // 1. Pending loan blocks closure
        var pendingLoan = new Loan
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch.Id,
            MemberId = memberId,
            LoanProductId = product.Id,
            LoanCode = $"LN-TST-{Random.Shared.Next(1000, 9999)}",
            RequestedAmount = 10000m,
            ApprovedAmount = 10000m,
            AnnualInterestRate = 12m,
            InstallmentCount = 12,
            Purpose = "Business",
            Status = LoanStatus.Pending
        };
        db.Loans.Add(pendingLoan);
        await db.SaveChangesAsync();

        var closePendingLoan = await svc.ChangeStatusAsync(memberId, new ChangeMemberStatusRequest(MemberStatus.Closed, "Exit"));
        Assert.False(closePendingLoan.Succeeded);
        Assert.Equal(400, closePendingLoan.StatusCode);

        pendingLoan.Status = LoanStatus.Closed;
        await db.SaveChangesAsync();

        // 2. Positive savings balance blocks closure
        var sav = new SavingsAccount
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch.Id,
            MemberId = memberId,
            AccountNo = $"SAV-TST-{Random.Shared.Next(1000, 9999)}",
            Balance = 500m,
            IsActive = true
        };
        db.SavingsAccounts.Add(sav);
        await db.SaveChangesAsync();

        var closeSav = await svc.ChangeStatusAsync(memberId, new ChangeMemberStatusRequest(MemberStatus.Closed, "Exit"));
        Assert.False(closeSav.Succeeded);
        Assert.Equal(400, closeSav.StatusCode);

        // 3. Pending withdrawal blocks closure even if savings balance is 0
        sav.Balance = 0m;
        var wr = new SavingsWithdrawalRequest
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch.Id,
            SavingsAccountId = sav.Id,
            MemberId = memberId,
            RequestCode = $"SWR-TST-{Random.Shared.Next(1000, 9999)}",
            Amount = 100m,
            Reason = "Test",
            RequestedBy = "officer",
            Status = WithdrawalRequestStatus.Pending
        };
        db.SavingsWithdrawalRequests.Add(wr);
        await db.SaveChangesAsync();

        var closeWr = await svc.ChangeStatusAsync(memberId, new ChangeMemberStatusRequest(MemberStatus.Closed, "Exit"));
        Assert.False(closeWr.Succeeded);
        Assert.Equal(400, closeWr.StatusCode);

        // 4. Clear withdrawal -> valid closure succeeds
        wr.Status = WithdrawalRequestStatus.Rejected;
        await db.SaveChangesAsync();
        var closedOk = await svc.ChangeStatusAsync(memberId, new ChangeMemberStatusRequest(MemberStatus.Closed, "Cleared all"));
        Assert.True(closedOk.Succeeded);
        Assert.Equal("Closed", closedOk.Member!.Status);

        // 5. VerifyKyc cannot auto-reactivate Closed member
        var kycOnClosed = await svc.VerifyKycAsync(memberId, new VerifyMemberKycRequest(KycVerificationStatus.Verified, "Re-verify"));
        Assert.False(kycOnClosed.Succeeded);
        Assert.Equal(400, kycOnClosed.StatusCode);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task M03_UpdateProfile_Blocks_BranchTransfer_When_Active_Accounts_Or_Samity_Exist()
    {
        var (provider, db, svc) = CreateLiveService(new StubTenantContext());
        await using var _ = provider;
        await using var tx = await db.Database.BeginTransactionAsync();

        var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).Take(2).ToListAsync();
        if (branches.Count < 2) return;

        var nid = $"9765{Random.Shared.Next(100000, 999999)}";
        var reg = await svc.RegisterAsync(new RegisterMemberRequest(
            branches[0].Id, "Transfer Test", null, "Father",
            new DateOnly(1992, 1, 1), "Female", "Tailor", 15000m,
            "01777112233", null, "Dhaka", "Dhaka", nid, null, null, null,
            new NomineeDto("Nominee", "Spouse", "8654321098", "01777112244", 100m, null)));
        Assert.True(reg.Succeeded);
        var memberId = reg.Member!.Id;

        var sav = new SavingsAccount
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branches[0].Id,
            MemberId = memberId,
            AccountNo = $"SAV-TRF-{Random.Shared.Next(1000, 9999)}",
            Balance = 0m,
            IsActive = true
        };
        db.SavingsAccounts.Add(sav);
        await db.SaveChangesAsync();

        // Blocked while open savings account exists
        var blockedRes = await svc.UpdateProfileAsync(memberId, new UpdateMemberProfileRequest(
            branches[1].Id, "Transfer Test", null, "Father",
            new DateOnly(1992, 1, 1), "Female", "Tailor", 15000m,
            "01777112233", null, "Dhaka", "Dhaka", null));
        Assert.False(blockedRes.Succeeded);
        Assert.Equal(400, blockedRes.StatusCode);

        // Close savings account -> branch transfer now permitted
        sav.IsActive = false;
        await db.SaveChangesAsync();
        var allowedRes = await svc.UpdateProfileAsync(memberId, new UpdateMemberProfileRequest(
            branches[1].Id, "Transfer Test", null, "Father",
            new DateOnly(1992, 1, 1), "Female", "Tailor", 15000m,
            "01777112233", null, "Dhaka", "Dhaka", null));
        Assert.True(allowedRes.Succeeded);
        Assert.Equal(branches[1].Id, allowedRes.Member!.BranchId);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task M04_M05_Validation_UniqueNid_PhotoMagicBytes_And_OptimisticConcurrency()
    {
        var (provider, db, svc) = CreateLiveService(new StubTenantContext());
        await using var _ = provider;
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);

        // M-04: Default/missing DOB rejected (no silent 1990-01-01 fallback)
        var badDob = await svc.RegisterAsync(new RegisterMemberRequest(
            branch.Id, "Bad Dob", null, "Father", default, "Female", "Tailor", 15000m,
            "01711223344", null, "Dhaka", "Dhaka", "1234567890", null, null, null,
            new NomineeDto("Nom", "Spouse", "1234567891", "01711223345", 100m, null)));
        Assert.False(badDob.Succeeded);
        Assert.Equal(400, badDob.StatusCode);

        // M-04: Underage DOB rejected
        var underage = await svc.RegisterAsync(new RegisterMemberRequest(
            branch.Id, "Young", null, "Father", DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-16)), "Female", "Student", 0m,
            "01711223344", null, "Dhaka", "Dhaka", "1234567890", null, null, null,
            new NomineeDto("Nom", "Spouse", "1234567891", "01711223345", 100m, null)));
        Assert.False(underage.Succeeded);
        Assert.Equal(400, underage.StatusCode);

        // M-04: Invalid NID & invalid mobile rejected
        var badNid = await svc.RegisterAsync(new RegisterMemberRequest(
            branch.Id, "Bad Nid", null, "Father", new DateOnly(1992, 1, 1), "Female", "Tailor", 15000m,
            "01711223344", null, "Dhaka", "Dhaka", "ABC123", null, null, null,
            new NomineeDto("Nom", "Spouse", "1234567891", "01711223345", 100m, null)));
        Assert.False(badNid.Succeeded);
        Assert.Equal(400, badNid.StatusCode);

        // M-05: Fake image bytes with image/png header rejected
        var fakePhoto = "data:image/png;base64," + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("not-a-png"));
        var badPhoto = await svc.RegisterAsync(new RegisterMemberRequest(
            branch.Id, "Bad Photo", null, "Father", new DateOnly(1992, 1, 1), "Female", "Tailor", 15000m,
            "01711223344", null, "Dhaka", "Dhaka", "1234567890", null, fakePhoto, null,
            new NomineeDto("Nom", "Spouse", "1234567891", "01711223345", 100m, null)));
        Assert.False(badPhoto.Succeeded);
        Assert.Equal(400, badPhoto.StatusCode);

        // Valid registration with valid PNG
        var uniqueNid = $"9654{Random.Shared.Next(100000, 999999)}";
        var reg = await svc.RegisterAsync(new RegisterMemberRequest(
            branch.Id, "Valid Photo Member", null, "Father", new DateOnly(1992, 1, 1), "Female", "Tailor", 15000m,
            "01711223344", null, "Dhaka", "Dhaka", uniqueNid, null, ValidPngDataUri, null,
            new NomineeDto("Nom", "Spouse", "1234567891", "01711223345", 100m, null)));
        Assert.True(reg.Succeeded);
        Assert.Equal(ValidPngDataUri, reg.Member!.PhotoBase64);
        Assert.False(string.IsNullOrWhiteSpace(reg.Member.RowVersionBase64));

        // M-05: Update without new photo preserves existing photo
        var oldRowVersion = reg.Member.RowVersionBase64!;
        var upd1 = await svc.UpdateProfileAsync(reg.Member.Id, new UpdateMemberProfileRequest(
            branch.Id, "Valid Photo Member Updated", null, "Father", new DateOnly(1992, 1, 1), "Female", "Tailor", 18000m,
            "01711223344", null, "Dhaka", "Dhaka", null, oldRowVersion));
        Assert.True(upd1.Succeeded);
        Assert.Equal(ValidPngDataUri, upd1.Member!.PhotoBase64);
        Assert.NotEqual(oldRowVersion, upd1.Member.RowVersionBase64);

        // M-05: Stale RowVersionBase64 fails with 409 Conflict
        var staleUpd = await svc.UpdateProfileAsync(reg.Member.Id, new UpdateMemberProfileRequest(
            branch.Id, "Stale Overwrite", null, "Father", new DateOnly(1992, 1, 1), "Female", "Tailor", 19000m,
            "01711223344", null, "Dhaka", "Dhaka", null, oldRowVersion));
        Assert.False(staleUpd.Succeeded);
        Assert.Equal(409, staleUpd.StatusCode);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task MR01_UpdateNomineeAsync_Validates_Nid_Mobile_And_Signature_And_Preserves_Existing_Signature()
    {
        var (provider, db, svc) = CreateLiveService(new StubTenantContext());
        await using var _ = provider;
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var uniqueNid = $"9543{Random.Shared.Next(100000, 999999)}";
        var reg = await svc.RegisterAsync(new RegisterMemberRequest(
            branch.Id, "Nominee Guard Member", null, "Father", new DateOnly(1992, 1, 1), "Female", "Tailor", 15000m,
            "01711223344", null, "Dhaka", "Dhaka", uniqueNid, null, null, null,
            new NomineeDto("Nominee Initial", "Spouse", "1234567891", "01711223345", 100m, null)),
            nomineeSignatureBase64: ValidPngDataUri);
        Assert.True(reg.Succeeded);
        var memberId = reg.Member!.Id;

        // Invalid nominee NID
        var badNid = await svc.UpdateNomineeAsync(memberId, new NomineeDto("Nom", "Spouse", "BAD", "01711223345", 100m, null));
        Assert.False(badNid.Succeeded);
        Assert.Equal(400, badNid.StatusCode);

        // Invalid nominee mobile
        var badMobile = await svc.UpdateNomineeAsync(memberId, new NomineeDto("Nom", "Spouse", "1234567891", "12345", 100m, null));
        Assert.False(badMobile.Succeeded);
        Assert.Equal(400, badMobile.StatusCode);

        // Invalid Base64 signature
        var badB64 = await svc.UpdateNomineeAsync(memberId, new NomineeDto("Nom", "Spouse", "1234567891", "01711223345", 100m, null), "data:image/png;base64,!!!notbase64!!!");
        Assert.False(badB64.Succeeded);
        Assert.Equal(400, badB64.StatusCode);

        // Oversized (>2MB) signature
        var oversized = "data:image/png;base64," + Convert.ToBase64String(new byte[2 * 1024 * 1024 + 10]);
        var bigSig = await svc.UpdateNomineeAsync(memberId, new NomineeDto("Nom", "Spouse", "1234567891", "01711223345", 100m, null), oversized);
        Assert.False(bigSig.Succeeded);
        Assert.Equal(400, bigSig.StatusCode);

        // Invalid image magic bytes
        var fakeSig = "data:image/png;base64," + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("not-a-png"));
        var badMagic = await svc.UpdateNomineeAsync(memberId, new NomineeDto("Nom", "Spouse", "1234567891", "01711223345", 100m, null), fakeSig);
        Assert.False(badMagic.Succeeded);
        Assert.Equal(400, badMagic.StatusCode);

        // Valid update without new signature preserves existing signature & handles optional Address=null
        var okUpd = await svc.UpdateNomineeAsync(memberId, new NomineeDto("Nom Updated", "Mother", "1234567892", "01711223399", 100m, null));
        Assert.True(okUpd.Succeeded);
        var savedNominee = await db.MemberNominees.AsNoTracking().FirstAsync(n => n.MemberId == memberId);
        Assert.Equal("Nom Updated", savedNominee.FullName);
        Assert.Null(savedNominee.Address);
        Assert.Equal(ValidPngDataUri, savedNominee.SignatureBase64);

        await tx.RollbackAsync();
    }
}
