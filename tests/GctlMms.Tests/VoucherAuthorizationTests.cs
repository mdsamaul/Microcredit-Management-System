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
using GctlMms.Web.Controllers.AccountsFinance;
using GctlMms.Web.Filters;
using GctlMms.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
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

public class VoucherAuthorizationTests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "acc1";
        public string? UserName { get; set; } = "acc1";
        public string? UserRole { get; set; } = AppRoles.Accountant;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed class StubTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private sealed record Fixture(
        string ConnStr,
        Branch B1,
        Branch B2,
        ChartOfAccount Acc1010,
        ChartOfAccount Acc4010);

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var dbName = $"GctlMmsDb_VchAuth_{Guid.NewGuid():N}";
        var conn = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;";
        var ctx = new StubTenantContext { UserRole = AppRoles.Admin, UserName = "admin" };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(conn).Options;
        await using var db = new AppDbContext(opts, ctx);
        await db.Database.EnsureCreatedAsync();

        db.Tenants.Add(new Tenant
        {
            Id = DbSeeder.DefaultTenantId,
            Code = "GCTL",
            NameEn = "GCTL",
            NameBn = "GCTL",
            ShortName = "GCTL",
            CashGlAccountCode = "1010",
            IsActive = true
        });

        var b1 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-01", ShortCode = "DHK", NameEn = "Dhaka", NameBn = "ঢাকা", IsActive = true };
        var b2 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-02", ShortCode = "CTG", NameEn = "Chattogram", NameBn = "চট্টগ্রাম", IsActive = true };
        db.Branches.AddRange(b1, b2);

        var acc1010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", NameBn = "নগদ", Category = AccountCategory.Asset, IsActive = true };
        var acc4010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Interest Income", NameBn = "সুদ আয়", Category = AccountCategory.Income, IsActive = true };
        db.ChartOfAccounts.AddRange(acc1010, acc4010);
        await db.SaveChangesAsync();

        return new Fixture(conn, b1, b2, acc1010, acc4010);
    }

    private static ClaimsPrincipal MakePrincipal(string userName, string role, Guid? branchId = null, string scheme = CookieAuthenticationDefaults.AuthenticationScheme)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new(ClaimTypes.Name, userName),
            new(ClaimTypes.Role, role),
            new("tenant_id", DbSeeder.DefaultTenantId.ToString())
        };
        if (branchId.HasValue)
            claims.Add(new Claim("branch_id", branchId.Value.ToString()));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, scheme));
    }

    private static HttpContext MakeHttpContext(ClaimsPrincipal principal, AppDbContext db)
    {
        var services = new ServiceCollection();
        services.AddControllersWithViews();
        var accessor = new HttpContextAccessor();
        services.AddSingleton<IHttpContextAccessor>(accessor);
        services.AddScoped<ITenantContext, HttpTenantContext>();
        services.AddSingleton(db);
        services.AddScoped<IPermissionService, PermissionService>();
        var sp = services.BuildServiceProvider();

        var http = new DefaultHttpContext
        {
            User = principal,
            RequestServices = sp
        };
        accessor.HttpContext = http;
        return http;
    }

    private static async Task<IActionResult?> RunPermissionFilterAsync(HttpContext http, PermissionOperation op)
    {
        var attr = new RequirePermissionAttribute("accounting.vouchers", op);
        var filter = (IAsyncAuthorizationFilter)attr.CreateInstance(http.RequestServices);
        var actionContext = new ActionContext(http, new RouteData(), new ActionDescriptor());
        var authContext = new AuthorizationFilterContext(actionContext, new List<IFilterMetadata>());
        await filter.OnAuthorizationAsync(authContext);
        return authContext.Result;
    }

    [Fact]
    public async Task PermissionService_And_Filter_Enforce_Flags_MissingRecords_And_UserOverrides_ForCookieAndJwt()
    {
        var fx = await CreateFixtureAsync();
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            await using var db = new AppDbContext(opts, new StubTenantContext());

            // 1. Missing permission record denies access (fail closed)
            var noPermHttp = MakeHttpContext(MakePrincipal("acc1", AppRoles.Accountant), db);
            Assert.IsType<ForbidResult>(await RunPermissionFilterAsync(noPermHttp, PermissionOperation.View));

            // 2. Unauthenticated user receives 401 UnauthorizedResult
            var anonHttp = MakeHttpContext(new ClaimsPrincipal(new ClaimsIdentity()), db);
            Assert.IsType<UnauthorizedResult>(await RunPermissionFilterAsync(anonHttp, PermissionOperation.View));

            // 3. Seed Accountant role permission: CanView=true, CanAdd=false, CanEdit=false
            db.RolePermissions.Add(new RolePermission
            {
                TenantId = DbSeeder.DefaultTenantId,
                RoleName = AppRoles.Accountant,
                ModuleKey = "accounting.vouchers",
                ModuleTitle = "Voucher Management",
                CanView = true,
                CanAdd = false,
                CanEdit = false,
                CanDelete = false,
                CanPrint = true
            });
            await db.SaveChangesAsync();

            // Role-level fallback works for both Cookie and JWT principals
            var cookieAccHttp = MakeHttpContext(MakePrincipal("acc1", AppRoles.Accountant, scheme: CookieAuthenticationDefaults.AuthenticationScheme), db);
            var jwtAccHttp = MakeHttpContext(MakePrincipal("acc1", AppRoles.Accountant, scheme: JwtBearerDefaults.AuthenticationScheme), db);

            Assert.Null(await RunPermissionFilterAsync(cookieAccHttp, PermissionOperation.View));
            Assert.Null(await RunPermissionFilterAsync(jwtAccHttp, PermissionOperation.View));
            Assert.IsType<ForbidResult>(await RunPermissionFilterAsync(cookieAccHttp, PermissionOperation.Add));
            Assert.IsType<ForbidResult>(await RunPermissionFilterAsync(jwtAccHttp, PermissionOperation.Add));
            Assert.IsType<ForbidResult>(await RunPermissionFilterAsync(cookieAccHttp, PermissionOperation.Edit));
            Assert.IsType<ForbidResult>(await RunPermissionFilterAsync(jwtAccHttp, PermissionOperation.Edit));

            // 4. User override replaces role permissions (User:acc2 denies View even though Accountant role allows View)
            db.RolePermissions.Add(new RolePermission
            {
                TenantId = DbSeeder.DefaultTenantId,
                RoleName = "User:acc2",
                ModuleKey = "accounting.vouchers",
                ModuleTitle = "Voucher Management",
                CanView = false,
                CanAdd = true,
                CanEdit = true,
                CanDelete = false,
                CanPrint = false
            });
            await db.SaveChangesAsync();

            var overrideDeniedViewHttp = MakeHttpContext(MakePrincipal("acc2", AppRoles.Accountant, scheme: JwtBearerDefaults.AuthenticationScheme), db);
            Assert.IsType<ForbidResult>(await RunPermissionFilterAsync(overrideDeniedViewHttp, PermissionOperation.View));
            Assert.Null(await RunPermissionFilterAsync(overrideDeniedViewHttp, PermissionOperation.Add));
            Assert.Null(await RunPermissionFilterAsync(overrideDeniedViewHttp, PermissionOperation.Edit));
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, new StubTenantContext());
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task LegacyAccountingMvc_And_VoucherController_Enforce_CashierBlock_And_DynamicDraftPermissions()
    {
        var fx = await CreateFixtureAsync();
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            await using var db = new AppDbContext(opts, new StubTenantContext());

            // Even if Cashier has accounting.vouchers CanView/CanAdd/CanEdit in RolePermissions, Cashier must be denied
            db.RolePermissions.AddRange(
                new RolePermission
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    RoleName = AppRoles.Cashier,
                    ModuleKey = "accounting.cashbook",
                    ModuleTitle = "Cash Book",
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanPrint = true
                },
                new RolePermission
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    RoleName = AppRoles.Cashier,
                    ModuleKey = "accounting.vouchers",
                    ModuleTitle = "Voucher Management",
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanPrint = true
                },
                new RolePermission
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    RoleName = AppRoles.Accountant,
                    ModuleKey = "accounting.vouchers",
                    ModuleTitle = "Voucher Management",
                    CanView = true,
                    CanAdd = true,
                    CanEdit = false,
                    CanDelete = false,
                    CanPrint = true
                });
            await db.SaveChangesAsync();

            // Cashier denied on /AccountingMvc/Index?tab=vouchers, but allowed on tab=cashbook
            var cashierPrincipal = MakePrincipal("cashier1", AppRoles.Cashier, fx.B1.Id);
            var cashierHttp = MakeHttpContext(cashierPrincipal, db);
            var cashierTenant = new HttpTenantContext(new HttpContextAccessor { HttpContext = cashierHttp });
            var cashierAccSvc = new AccountingService(db, cashierTenant);
            var cashierPermSvc = new PermissionService(db, cashierTenant);
            var legacyCtrl = new AccountingMvcController(db, cashierTenant, cashierAccSvc, cashierPermSvc)
            {
                ControllerContext = new ControllerContext { HttpContext = cashierHttp },
                TempData = new TempDataDictionary(cashierHttp, new StubTempDataProvider())
            };

            var cashierVoucherTab = await legacyCtrl.Index(tab: "vouchers");
            Assert.IsType<ForbidResult>(cashierVoucherTab);

            var cashierCashBookTab = await legacyCtrl.Index(tab: "cashbook");
            Assert.IsType<ViewResult>(cashierCashBookTab);

            // Accountant with CanAdd=true, CanEdit=false can create new draft, but gets ForbidResult on updating existing draft
            var accPrincipal = MakePrincipal("acc1", AppRoles.Accountant);
            var accHttp = MakeHttpContext(accPrincipal, db);
            var accTenant = new HttpTenantContext(new HttpContextAccessor { HttpContext = accHttp });
            var accCore = new VoucherCoreService(db, accTenant);
            var accVchSvc = new VoucherService(db, accTenant, accCore);
            var accPermSvc = new PermissionService(db, accTenant);
            var vchCtrl = new VoucherController(accVchSvc, accTenant, accPermSvc)
            {
                ControllerContext = new ControllerContext(new ActionContext(
                    accHttp,
                    new RouteData(),
                    new Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor { ControllerName = "Voucher", ActionName = "SaveDraft" })),
                TempData = new TempDataDictionary(accHttp, new StubTempDataProvider())
            };

            var createRes = await vchCtrl.SaveDraft(
                draftId: null,
                branchId: fx.B1.Id,
                voucherType: VoucherType.JV,
                postingDate: null,
                narration: "Permitted draft create",
                referenceNo: null,
                accountIds: new List<Guid> { fx.Acc1010.Id, fx.Acc4010.Id },
                debits: new List<decimal> { 100m, 0m },
                credits: new List<decimal> { 0m, 100m },
                memos: null);
            Assert.IsType<RedirectToActionResult>(createRes);

            var createdVoucher = await db.Vouchers.AsNoTracking().SingleAsync();
            var updateRes = await vchCtrl.SaveDraft(
                draftId: createdVoucher.Id,
                branchId: fx.B1.Id,
                voucherType: VoucherType.JV,
                postingDate: null,
                narration: "Forbidden draft edit",
                referenceNo: null,
                accountIds: new List<Guid> { fx.Acc1010.Id, fx.Acc4010.Id },
                debits: new List<decimal> { 200m, 0m },
                credits: new List<decimal> { 0m, 200m },
                memos: null);
            Assert.IsType<ForbidResult>(updateRes);
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, new StubTenantContext());
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public void AllVoucherEndpoints_Have_RoleRestriction_OperationPermission_And_AntiForgery_OnMvcPosts()
    {
        // VoucherController
        AssertHasPermission<VoucherController>(nameof(VoucherController.Index), PermissionOperation.View);
        AssertHasPermission<VoucherController>(nameof(VoucherController.Details), PermissionOperation.View);
        AssertHasPermission<VoucherController>(nameof(VoucherController.Post), PermissionOperation.Add, requireAntiForgery: true, excludeCashier: true);
        AssertHasPermission<VoucherController>(nameof(VoucherController.PostDraft), PermissionOperation.Edit, requireAntiForgery: true, excludeCashier: true);
        AssertHasPermission<VoucherController>(nameof(VoucherController.PostSimple), PermissionOperation.Add, requireAntiForgery: true, excludeCashier: true);
        AssertHasPermission<VoucherController>(nameof(VoucherController.Reverse), PermissionOperation.Edit, requireAntiForgery: true, excludeCashier: true);
        AssertAntiForgeryAndRole<VoucherController>(nameof(VoucherController.SaveDraft), excludeCashier: true);

        // AccountingController (API)
        AssertHasPermission<AccountingController>(nameof(AccountingController.GetVouchers), PermissionOperation.View);
        AssertHasPermission<AccountingController>(nameof(AccountingController.PostVoucher), PermissionOperation.Add, excludeCashier: true);
        AssertHasPermission<AccountingController>(nameof(AccountingController.SaveDraftVoucher), PermissionOperation.Add, excludeCashier: true);
        AssertHasPermission<AccountingController>(nameof(AccountingController.UpdateDraftVoucher), PermissionOperation.Edit, excludeCashier: true);
        AssertHasPermission<AccountingController>(nameof(AccountingController.PostDraftVoucher), PermissionOperation.Edit, excludeCashier: true);
        AssertHasPermission<AccountingController>(nameof(AccountingController.ReverseVoucher), PermissionOperation.Edit, excludeCashier: true);

        // AccountingMvcController (legacy)
        AssertHasPermission<AccountingMvcController>(nameof(AccountingMvcController.PostVoucher), PermissionOperation.Add, requireAntiForgery: true, excludeCashier: true);
        AssertHasPermission<AccountingMvcController>(nameof(AccountingMvcController.PostDraftVoucher), PermissionOperation.Edit, requireAntiForgery: true, excludeCashier: true);
        AssertHasPermission<AccountingMvcController>(nameof(AccountingMvcController.PostSimpleVoucher), PermissionOperation.Add, requireAntiForgery: true, excludeCashier: true);
        AssertHasPermission<AccountingMvcController>(nameof(AccountingMvcController.ReverseVoucher), PermissionOperation.Edit, requireAntiForgery: true, excludeCashier: true);
        AssertAntiForgeryAndRole<AccountingMvcController>(nameof(AccountingMvcController.SaveDraftVoucher), excludeCashier: true);
    }

    private static void AssertHasPermission<TController>(
        string methodName,
        PermissionOperation expectedOp,
        bool requireAntiForgery = false,
        bool excludeCashier = false)
    {
        var method = typeof(TController).GetMethod(methodName);
        Assert.NotNull(method);

        var permAttr = method!.GetCustomAttributes<RequirePermissionAttribute>().SingleOrDefault();
        Assert.NotNull(permAttr);
        Assert.Equal("accounting.vouchers", permAttr!.Arguments![0]);
        Assert.Equal(expectedOp, permAttr.Arguments[1]);

        if (requireAntiForgery)
            Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());

        if (excludeCashier)
        {
            var auth = method.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(auth);
            Assert.DoesNotContain(AppRoles.Cashier, auth!.Roles ?? string.Empty);
        }
    }

    private static void AssertAntiForgeryAndRole<TController>(string methodName, bool excludeCashier = false)
    {
        var method = typeof(TController).GetMethod(methodName);
        Assert.NotNull(method);
        Assert.NotNull(method!.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        if (excludeCashier)
        {
            var auth = method.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(auth);
            Assert.DoesNotContain(AppRoles.Cashier, auth!.Roles ?? string.Empty);
        }
    }
}
