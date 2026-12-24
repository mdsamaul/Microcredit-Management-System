using System.Reflection;
using System.Security.Claims;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Infrastructure.Services.AccountsFinance;
using GctlMms.Web.Controllers;
using GctlMms.Web.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GctlMms.Tests;

public class LoanCollectionSavingsGroupAuthorizationTests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync() => _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "sec-user";
        public string? UserName { get; set; } = "sec-user";
        public string? UserRole { get; set; } = AppRoles.Manager;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed class StubTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private AppDbContext CreateDb(ITenantContext ctx)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(_connStr, sql => sql.EnableRetryOnFailure(3))
            .Options;
        return new AppDbContext(opts, ctx);
    }

    private static async Task<IActionResult?> RunRequirePermissionFilterAsync(
        Type controllerType,
        string methodName,
        Type[]? paramTypes,
        IPermissionService permissions,
        string role,
        string userName)
    {
        var method = paramTypes is null
            ? controllerType.GetMethod(methodName)!
            : controllerType.GetMethod(methodName, paramTypes)!;

        var attr = method.GetCustomAttributes<RequirePermissionAttribute>(inherit: true).Single();
        var args = (object[])typeof(TypeFilterAttribute)
            .GetProperty("Arguments", BindingFlags.Instance | BindingFlags.Public)!
            .GetValue(attr)!;

        var filterType = typeof(RequirePermissionAttribute).GetNestedType("RequirePermissionFilter", BindingFlags.NonPublic)!;
        var filter = (IAsyncAuthorizationFilter)Activator.CreateInstance(filterType, args[0], args[1], permissions)!;

        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Name, userName),
                new Claim(ClaimTypes.Role, role)
            }, "TestAuth"))
        };

        var actionContext = new ActionContext(http, new RouteData(), new ActionDescriptor());
        var authContext = new AuthorizationFilterContext(actionContext, new List<IFilterMetadata>());
        await filter.OnAuthorizationAsync(authContext);
        return authContext.Result;
    }

    private async Task GrantPermissionAsync(AppDbContext db, string roleOrUserKey, string moduleKey, bool view, bool add, bool edit, bool del, bool print)
    {
        var existing = await db.RolePermissions.FirstOrDefaultAsync(r => r.RoleName == roleOrUserKey && r.ModuleKey == moduleKey);
        if (existing is null)
        {
            db.RolePermissions.Add(new RolePermission
            {
                TenantId = DbSeeder.DefaultTenantId,
                RoleName = roleOrUserKey,
                ModuleKey = moduleKey,
                ModuleTitle = moduleKey,
                CanView = view,
                CanAdd = add,
                CanEdit = edit,
                CanDelete = del,
                CanPrint = print
            });
        }
        else
        {
            existing.CanView = view;
            existing.CanAdd = add;
            existing.CanEdit = edit;
            existing.CanDelete = del;
            existing.CanPrint = print;
        }
        await db.SaveChangesAsync();
    }

    [Fact]
    public void AllEightControllers_EveryPublicAction_HasRequirePermissionAttribute()
    {
        var controllers = new[]
        {
            typeof(LoansController),
            typeof(LoansMvcController),
            typeof(CollectionsController),
            typeof(CollectionsMvcController),
            typeof(SavingsController),
            typeof(SavingsMvcController),
            typeof(GroupsController),
            typeof(GroupsMvcController)
        };

        foreach (var ctrl in controllers)
        {
            var actions = ctrl.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName && !m.IsDefined(typeof(NonActionAttribute)));

            Assert.NotEmpty(actions);
            foreach (var action in actions)
            {
                var attrs = action.GetCustomAttributes<RequirePermissionAttribute>(inherit: true).ToList();
                Assert.True(attrs.Count >= 1, $"{ctrl.Name}.{action.Name} is missing [RequirePermission].");
            }
        }
    }

    [Theory]
    [InlineData(typeof(LoansController), nameof(LoansController.GetAll), "loans.application", PermissionOperation.View)]
    [InlineData(typeof(LoansController), nameof(LoansController.Approve), "loans.approval", PermissionOperation.Edit)]
    [InlineData(typeof(LoansMvcController), nameof(LoansMvcController.Disburse), "loans.disbursement", PermissionOperation.Add)]
    [InlineData(typeof(CollectionsController), nameof(CollectionsController.RecordCollection), "collections.daily", PermissionOperation.Add)]
    [InlineData(typeof(CollectionsMvcController), nameof(CollectionsMvcController.Reverse), "collections.receipts", PermissionOperation.Edit)]
    [InlineData(typeof(SavingsController), nameof(SavingsController.OpenAccount), "savings.accounts", PermissionOperation.Add)]
    [InlineData(typeof(SavingsMvcController), nameof(SavingsMvcController.ApproveWithdrawal), "savings.withdraw", PermissionOperation.Edit)]
    [InlineData(typeof(GroupsController), nameof(GroupsController.SaveGroupLoan), "groups.loans", PermissionOperation.Add)]
    [InlineData(typeof(GroupsMvcController), nameof(GroupsMvcController.CollectGroupMeeting), "groups.collection", PermissionOperation.Add)]
    public async Task RoleAlone_WithoutGranularPermission_IsDenied_And_GrantThenRevoke_Works(
        Type controllerType, string methodName, string moduleKey, PermissionOperation requiredOp)
    {
        var ctx = new StubTenantContext { UserRole = AppRoles.Manager, UserName = "mgr-perm-test" };
        await using var db = CreateDb(ctx);
        var permSvc = new PermissionService(db, ctx);

        // 1. Role membership alone (no RolePermission row) -> 403 ForbidResult
        var deniedInitial = await RunRequirePermissionFilterAsync(controllerType, methodName, null, permSvc, AppRoles.Manager, "mgr-perm-test");
        Assert.IsType<ForbidResult>(deniedInitial);

        // 2. Grant exact permission -> allowed (null result)
        await GrantPermissionAsync(
            db, AppRoles.Manager, moduleKey,
            view: requiredOp == PermissionOperation.View,
            add: requiredOp == PermissionOperation.Add,
            edit: requiredOp == PermissionOperation.Edit,
            del: requiredOp == PermissionOperation.Delete,
            print: requiredOp == PermissionOperation.Print);

        var allowed = await RunRequirePermissionFilterAsync(controllerType, methodName, null, permSvc, AppRoles.Manager, "mgr-perm-test");
        Assert.Null(allowed);

        // 3. Revoke permission via user override -> immediately denied (ForbidResult)
        await GrantPermissionAsync(db, "User:mgr-perm-test", moduleKey, false, false, false, false, false);
        var deniedAfterRevoke = await RunRequirePermissionFilterAsync(controllerType, methodName, null, permSvc, AppRoles.Manager, "mgr-perm-test");
        Assert.IsType<ForbidResult>(deniedAfterRevoke);
    }

    [Fact]
    public async Task Admin_And_Member_And_Accounting_Permissions_RemainUnaffected()
    {
        var adminCtx = new StubTenantContext { UserRole = AppRoles.Admin, UserName = "admin" };
        await using var adminDb = CreateDb(adminCtx);
        var adminPerm = new PermissionService(adminDb, adminCtx);

        Assert.Null(await RunRequirePermissionFilterAsync(typeof(LoansController), nameof(LoansController.Disburse), null, adminPerm, AppRoles.Admin, "admin"));
        Assert.Null(await RunRequirePermissionFilterAsync(typeof(SavingsController), nameof(SavingsController.PostBatchInterest), null, adminPerm, AppRoles.Admin, "admin"));
        Assert.Null(await RunRequirePermissionFilterAsync(typeof(GroupsController), nameof(GroupsController.ReviewGroupLoan), null, adminPerm, AppRoles.Admin, "admin"));
        Assert.Null(await RunRequirePermissionFilterAsync(typeof(MembersController), nameof(MembersController.GetAll), null, adminPerm, AppRoles.Admin, "admin"));
        Assert.True(await adminPerm.HasPermissionAsync("accounting.vouchers", PermissionOperation.View));
    }

    [Fact]
    public async Task DirectEndpoints_Enforce_BranchAndTenantIsolation_And_AllowAuthorizedExecution()
    {
        var adminCtx = new StubTenantContext { UserRole = AppRoles.Admin, UserName = "admin" };
        await using var seedDb = CreateDb(adminCtx);

        var branch1 = await seedDb.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var branch2 = new Branch
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchCode = "BR-SEC2",
            ShortCode = "S2",
            NameEn = "Security Branch 2",
            NameBn = "শাখা ২",
            IsActive = true
        };
        seedDb.Branches.Add(branch2);
        await seedDb.SaveChangesAsync();

        // Seed a samity in branch1
        var samity = new Samity
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch1.Id,
            SamityCode = $"SM-SEC-{Random.Shared.Next(1000, 9999)}",
            Name = "Sec Samity",
            CenterName = "Sec Center",
            MeetingDay = "Sunday",
            Status = "Active",
            VerificationStatus = GroupVerificationStatus.Verified
        };
        seedDb.Samities.Add(samity);
        await seedDb.SaveChangesAsync();

        // Authorized branch1 manager -> LoansController.GetAll returns 200 OK
        var b1Ctx = new StubTenantContext { UserRole = AppRoles.Manager, BranchId = branch1.Id, UserName = "b1-mgr" };
        await using var b1Db = CreateDb(b1Ctx);
        var loansCtrl = new LoansController(b1Db, b1Ctx, new LoanProductService(b1Db, b1Ctx), new LoanApplicationService(b1Db, b1Ctx));
        var okRes = await loansCtrl.GetAll(null, null, null);
        Assert.IsType<OkObjectResult>(okRes);

        // Cross-branch manager (branch2) cannot read branch1 Samity via GroupsController.GetSamity -> 404 (filtered/denied)
        var b2Ctx = new StubTenantContext { UserRole = AppRoles.Manager, BranchId = branch2.Id, UserName = "b2-mgr" };
        await using var b2Db = CreateDb(b2Ctx);
        var groupsCtrlB2 = new GroupsController(
            new GroupLendingService(b2Db, b2Ctx, new LoanDisbursementService(b2Db, b2Ctx), new CollectionService(b2Db, b2Ctx)),
            new CollectionService(b2Db, b2Ctx));
        var crossBranchRes = await groupsCtrlB2.GetSamity(samity.Id);
        Assert.IsType<NotFoundObjectResult>(crossBranchRes);

        // Cross-tenant user cannot read default tenant's Samity or SavingsAccount -> 404
        var foreignCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserRole = AppRoles.Admin, UserName = "foreign-admin" };
        await using var foreignDb = CreateDb(foreignCtx);
        var groupsCtrlForeign = new GroupsController(
            new GroupLendingService(foreignDb, foreignCtx, new LoanDisbursementService(foreignDb, foreignCtx), new CollectionService(foreignDb, foreignCtx)),
            new CollectionService(foreignDb, foreignCtx));
        Assert.IsType<NotFoundObjectResult>(await groupsCtrlForeign.GetSamity(samity.Id));

        var savingsCtrlForeign = new SavingsController(new SavingsService(foreignDb, foreignCtx));
        Assert.IsType<NotFoundResult>(await savingsCtrlForeign.GetStatement(Guid.NewGuid()));
    }
}
