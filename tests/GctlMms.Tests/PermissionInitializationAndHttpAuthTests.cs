using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services.AccountsFinance;
using GctlMms.Web.Controllers;
using GctlMms.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace GctlMms.Tests;

public sealed class PermissionInitializationAndHttpAuthTests
{
    private const string JwtKey = "GCTL_MMS_SUPER_SECRET_KEY_2026_CHANGE_IN_PROD_64CHARS_MINIMUM!!";
    private const string JwtIssuer = "GctlMms.Api";
    private const string JwtAudience = "GctlMms.Clients";

    private static AppDbContext CreateDbContext(string connStr, ITenantContext? tenant = null)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connStr).Options;
        return new AppDbContext(opts, tenant ?? new IsolatedTestDbHelper.TestTenantContext());
    }

    private static async Task<(WebApplication App, HttpClient NoRedirectClient, string BaseUrl)> StartRealHttpServerAsync(string connStr)
    {
        var webRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "GctlMms.Web"));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = webRoot,
            EnvironmentName = "Development"
        });

        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = connStr,
            ["Jwt:SecretKey"] = JwtKey,
            ["Jwt:Issuer"] = JwtIssuer,
            ["Jwt:Audience"] = JwtAudience
        });

        builder.WebHost.UseUrls("http://127.0.0.1:0");

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
        builder.Services.AddInfrastructure(builder.Configuration);

        builder.Services.AddAuthentication(options =>
        {
            options.DefaultScheme = "SmartAuth";
            options.DefaultChallengeScheme = "SmartAuth";
        })
        .AddPolicyScheme("SmartAuth", "Cookie for MVC, JWT for API", options =>
        {
            options.ForwardDefaultSelector = context =>
                context.Request.Path.StartsWithSegments("/api")
                    ? JwtBearerDefaults.AuthenticationScheme
                    : CookieAuthenticationDefaults.AuthenticationScheme;
        })
        .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
        {
            options.LoginPath = "/Account/Login";
            options.LogoutPath = "/Account/Logout";
            options.AccessDeniedPath = "/Account/AccessDenied";
        })
        .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = JwtIssuer,
                ValidAudience = JwtAudience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtKey))
            };
        });

        builder.Services.AddAuthorization();
        builder.Services.AddControllersWithViews()
            .AddApplicationPart(typeof(AdminMvcController).Assembly);

        var app = builder.Build();
        app.UseStaticFiles();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.MapControllerRoute(
            name: "default",
            pattern: "{controller=Account}/{action=Login}/{id?}");

        await app.StartAsync();

        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
        var baseUrl = addresses.Addresses.First();

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
            await DbSeeder.SeedAsync(db, userManager, roleManager);
        }

        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            CookieContainer = new CookieContainer()
        };
        var client = new HttpClient(handler) { BaseAddress = new Uri(baseUrl) };
        return (app, client, baseUrl);
    }

    private static string MintJwt(string userId, string userName, string role, Guid? branchId = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new("sub", userId),
            new(ClaimTypes.Name, userName),
            new(ClaimTypes.Role, role),
            new("tenant_id", DbSeeder.DefaultTenantId.ToString())
        };
        if (branchId.HasValue)
            claims.Add(new("branch_id", branchId.Value.ToString()));

        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtKey)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: JwtIssuer,
            audience: JwtAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static async Task SignInCookieAsync(HttpClient client, string username, string password)
    {
        var loginPage = await client.GetAsync("/Account/Login");
        var html = await loginPage.Content.ReadAsStringAsync();
        var marker = "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"";
        var idx = html.IndexOf(marker, StringComparison.Ordinal);
        string? token = null;
        if (idx >= 0)
        {
            var start = idx + marker.Length;
            var end = html.IndexOf('"', start);
            token = html[start..end];
        }

        var form = new Dictionary<string, string>
        {
            ["username"] = username,
            ["password"] = password
        };
        if (!string.IsNullOrEmpty(token))
            form["__RequestVerificationToken"] = token;

        var resp = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
    }

    [Fact]
    public async Task ScenarioA_FreshDbSeeding_IsIdempotent_ConcurrencySafe_AndPreservesOverrides()
    {
        var dbName = $"GctlMmsDb_Seed_{Guid.NewGuid():N}";
        var connStr = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;";

        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connStr).Options;
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDataProtection();
            services.AddHttpContextAccessor();
            services.AddScoped<ITenantContext>(_ => new IsolatedTestDbHelper.TestTenantContext());
            services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connStr));
            services.AddIdentityCore<ApplicationUser>()
                .AddRoles<ApplicationRole>()
                .AddEntityFrameworkStores<AppDbContext>()
                .AddDefaultTokenProviders();

            await using var sp = services.BuildServiceProvider();

            // 1. Fresh DB seed
            using (var scope = sp.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var rm = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
                await DbSeeder.SeedAsync(db, um, rm);
            }

            int expectedCount = RolePermissionCatalog.ManagedRoles.Length * RolePermissionCatalog.ModuleCatalog.Length;
            await using (var verifyDb = CreateDbContext(connStr))
            {
                var seeded = await verifyDb.RolePermissions
                    .Where(r => RolePermissionCatalog.ManagedRoles.Contains(r.RoleName))
                    .ToListAsync();
                Assert.Equal(expectedCount, seeded.Count);

                // Customize one role row & add a User:* override
                var loanRow = seeded.First(r => r.RoleName == AppRoles.LoanOfficer && r.ModuleKey == "reports");
                loanRow.CanView = false;
                verifyDb.RolePermissions.Add(new RolePermission
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    RoleName = "User:officer",
                    ModuleKey = "members",
                    ModuleTitle = "Member Management",
                    CanView = false,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanPrint = false
                });
                await verifyDb.SaveChangesAsync();
            }

            // 2. Concurrent re-seeding across 6 parallel tasks must not throw or duplicate or overwrite
            await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
            {
                await using var concurrentDb = CreateDbContext(connStr);
                await RolePermissionCatalog.EnsureDefaultRolePermissionsAsync(concurrentDb, DbSeeder.DefaultTenantId);
            }));

            await using (var finalDb = CreateDbContext(connStr))
            {
                var roleRows = await finalDb.RolePermissions
                    .Where(r => RolePermissionCatalog.ManagedRoles.Contains(r.RoleName))
                    .ToListAsync();
                Assert.Equal(expectedCount, roleRows.Count);

                var customized = roleRows.Single(r => r.RoleName == AppRoles.LoanOfficer && r.ModuleKey == "reports");
                Assert.False(customized.CanView);

                var userOverride = await finalDb.RolePermissions
                    .SingleOrDefaultAsync(r => r.RoleName == "User:officer" && r.ModuleKey == "members");
                Assert.NotNull(userOverride);
                Assert.False(userOverride!.CanView);

                // Unrelated tracked entities must not be detached by EnsureDefaultRolePermissionsAsync
                var unrelatedBranch = new Branch
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    BranchCode = "BR-99",
                    ShortCode = "T9",
                    NameEn = "Tracked Test Branch",
                    NameBn = "ট্র্যাকড ব্রাঞ্চ",
                    IsActive = true
                };
                finalDb.Branches.Add(unrelatedBranch);
                await RolePermissionCatalog.EnsureDefaultRolePermissionsAsync(finalDb, DbSeeder.DefaultTenantId);
                Assert.Equal(EntityState.Added, finalDb.Entry(unrelatedBranch).State);
            }
        }
        finally
        {
            await IsolatedTestDbHelper.DropLocalDbAsync(connStr);
        }
    }

    [Fact]
    public void ScenarioB_SixRoleDefaultPermissionMatrix_IsAccurate()
    {
        // Admin: full access everywhere
        Assert.Equal((true, true, true, true, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.Admin, "access-control"));
        Assert.Equal((true, true, true, true, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.Admin, "groups.samity"));

        // Manager: preserves operational permissions, no users/access-control/settings
        Assert.Equal((true, true, true, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.Manager, "groups.samity"));
        Assert.Equal((true, false, false, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.Manager, "reports"));
        Assert.Equal((false, false, false, false, false), RolePermissionCatalog.GetDefaultPermission(AppRoles.Manager, "access-control"));

        // LoanOfficer: granted groups.* without Delete/admin privileges
        Assert.Equal((true, true, false, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.LoanOfficer, "groups"));
        Assert.Equal((true, true, false, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.LoanOfficer, "groups.samity"));
        Assert.Equal((true, true, false, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.LoanOfficer, "groups.loans"));
        Assert.Equal((true, true, false, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.LoanOfficer, "groups.collection"));
        Assert.Equal((true, false, false, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.LoanOfficer, "groups.performance"));
        Assert.Equal((true, false, false, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.LoanOfficer, "groups.products"));
        Assert.Equal((true, true, false, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.LoanOfficer, "groups.sms"));

        // Cashier: granted groups.samity (view), groups.loans (view+add), groups.collection (view+add)
        Assert.Equal((true, false, false, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.Cashier, "groups"));
        Assert.Equal((true, false, false, false, false), RolePermissionCatalog.GetDefaultPermission(AppRoles.Cashier, "groups.samity"));
        Assert.Equal((true, true, false, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.Cashier, "groups.loans"));
        Assert.Equal((true, true, false, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.Cashier, "groups.collection"));
        Assert.Equal((false, false, false, false, false), RolePermissionCatalog.GetDefaultPermission(AppRoles.Cashier, "groups.performance"));

        // Accountant: granted collections.receipts Edit=true, groups.collection View+Add+Edit+Print, groups.performance View+Print
        Assert.Equal((true, true, true, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.Accountant, "collections.receipts"));
        Assert.Equal((true, true, true, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.Accountant, "groups.collection"));
        Assert.Equal((true, false, false, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.Accountant, "groups.performance"));
        Assert.Equal((true, false, false, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.Accountant, "members"));
        Assert.Equal((true, false, false, false, true), RolePermissionCatalog.GetDefaultPermission(AppRoles.Accountant, "loans"));
        Assert.Equal((false, false, false, false, false), RolePermissionCatalog.GetDefaultPermission(AppRoles.Accountant, "groups.samity"));

        // Member: dashboard view only
        Assert.Equal((true, false, false, false, false), RolePermissionCatalog.GetDefaultPermission(AppRoles.Member, "dashboard"));
        Assert.Equal((false, false, false, false, false), RolePermissionCatalog.GetDefaultPermission(AppRoles.Member, "groups.samity"));
    }

    [Fact]
    public async Task ScenariosC_To_G_RealHttpPipeline_EnforcesPermissions_RoleGates_And_FailClosed()
    {
        var connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
        WebApplication? app = null;
        HttpClient? mvcClient = null;

        try
        {
            (app, mvcClient, var baseUrl) = await StartRealHttpServerAsync(connStr);

            Guid branchId;
            string officerId;
            string accountantId;
            string managerId;
            string memberId;
            await using (var db = CreateDbContext(connStr))
            {
                branchId = await db.Branches.Select(b => b.Id).FirstAsync();
                officerId = (await db.Users.FirstAsync(u => u.UserName == "loanofficer")).Id.ToString();
                accountantId = (await db.Users.FirstAsync(u => u.UserName == "accountant")).Id.ToString();
                managerId = (await db.Users.FirstAsync(u => u.UserName == "manager")).Id.ToString();

                var memberUser = await db.Users.FirstOrDefaultAsync(u => u.UserName == "member1");
                memberId = (memberUser?.Id ?? Guid.NewGuid()).ToString();
            }

            // Scenario F: Verify OpsMvcController has NO Rescheduling action; LoansMvcController & LoansController do
            Assert.Null(typeof(OpsMvcController).GetMethod("Rescheduling", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase));
            Assert.NotNull(typeof(LoansMvcController).GetMethod("Rescheduling", BindingFlags.Public | BindingFlags.Instance));
            Assert.NotNull(typeof(LoansController).GetMethod("SubmitReschedule", BindingFlags.Public | BindingFlags.Instance));
            Assert.NotNull(typeof(LoansController).GetMethod("ReviewReschedule", BindingFlags.Public | BindingFlags.Instance));

            // Scenario E: PermissionService check on Group Lending for freshly seeded DB
            await using (var db = CreateDbContext(connStr))
            {
                var officerSvc = new PermissionService(db, new IsolatedTestDbHelper.TestTenantContext
                {
                    TenantId = DbSeeder.DefaultTenantId, UserName = "loanofficer", UserRole = AppRoles.LoanOfficer
                });
                Assert.True(await officerSvc.HasPermissionAsync("groups.samity", PermissionOperation.Add));
                Assert.False(await officerSvc.HasPermissionAsync("groups.samity", PermissionOperation.Delete));

                var cashierSvc = new PermissionService(db, new IsolatedTestDbHelper.TestTenantContext
                {
                    TenantId = DbSeeder.DefaultTenantId, UserName = "cashier", UserRole = AppRoles.Cashier
                });
                Assert.True(await cashierSvc.HasPermissionAsync("groups.collection", PermissionOperation.Add));
                Assert.False(await cashierSvc.HasPermissionAsync("groups.performance", PermissionOperation.View));
            }

            // Scenario G (MVC Cookie): Accountant accessing /Voucher -> 200 OK; Cashier -> 302 to /Account/AccessDenied
            using var accHandler = new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() };
            using var accClient = new HttpClient(accHandler) { BaseAddress = new Uri(baseUrl) };
            await SignInCookieAsync(accClient, "accountant", "Mms@1234");
            var accVouchers = await accClient.GetAsync("/Voucher");
            Assert.Equal(HttpStatusCode.OK, accVouchers.StatusCode);

            using var cashierVoucherHandler = new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() };
            using var cashierVoucherClient = new HttpClient(cashierVoucherHandler) { BaseAddress = new Uri(baseUrl) };
            await SignInCookieAsync(cashierVoucherClient, "cashier", "Mms@1234");
            var cashierVouchers = await cashierVoucherClient.GetAsync("/Voucher");
            Assert.Equal(HttpStatusCode.Redirect, cashierVouchers.StatusCode);
            Assert.StartsWith("/Account/AccessDenied", cashierVouchers.Headers.Location?.PathAndQuery, StringComparison.OrdinalIgnoreCase);

            // Scenario C (API JWT): LoanOfficer accessing /api/members -> 200 OK before revocation
            using var apiClient = new HttpClient { BaseAddress = new Uri(baseUrl) };
            apiClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", MintJwt(officerId, "loanofficer", AppRoles.LoanOfficer, branchId));
            var officerMembersOk = await apiClient.GetAsync("/api/members");
            Assert.Equal(HttpStatusCode.OK, officerMembersOk.StatusCode);

            // Revoke "members" View via User:loanofficer override -> 403 Forbidden
            await using (var db = CreateDbContext(connStr))
            {
                db.RolePermissions.Add(new RolePermission
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    RoleName = "User:loanofficer",
                    ModuleKey = "members",
                    ModuleTitle = "Member Management",
                    CanView = false,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanPrint = false
                });
                await db.SaveChangesAsync();
            }

            var officerMembersDenied = await apiClient.GetAsync("/api/members");
            Assert.Equal(HttpStatusCode.Forbidden, officerMembersDenied.StatusCode);

            // Scenario C (MVC Cookie): loanofficer signed in via cookie hitting /MembersMvc/Index -> redirected to /Account/AccessDenied
            await SignInCookieAsync(mvcClient, "loanofficer", "Mms@1234");
            var mvcDenied = await mvcClient.GetAsync("/MembersMvc/Index");
            Assert.Equal(HttpStatusCode.Redirect, mvcDenied.StatusCode);
            Assert.StartsWith("/Account/AccessDenied", mvcDenied.Headers.Location?.PathAndQuery, StringComparison.OrdinalIgnoreCase);

            // Scenario D (MVC Cookie): [Authorize(Roles)] + [RequirePermission] interaction on /AdminMvc/Reports
            // Cashier is excluded by [Authorize(Roles)] on AdminMvcController
            using var cashierHandler = new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() };
            using var cashierClient = new HttpClient(cashierHandler) { BaseAddress = new Uri(baseUrl) };
            await SignInCookieAsync(cashierClient, "cashier", "Mms@1234");
            var cashierReports = await cashierClient.GetAsync("/AdminMvc/Reports");
            Assert.Equal(HttpStatusCode.Redirect, cashierReports.StatusCode);
            Assert.StartsWith("/Account/AccessDenied", cashierReports.Headers.Location?.PathAndQuery, StringComparison.OrdinalIgnoreCase);

            // Accountant is allowed by [Authorize(Roles)] AND has default reports.View = true -> 200 OK
            var accReportsOk = await accClient.GetAsync("/AdminMvc/Reports");
            Assert.Equal(HttpStatusCode.OK, accReportsOk.StatusCode);

            // Revoke "reports" View for User:accountant -> [RequirePermission] redirects to /Account/AccessDenied
            await using (var db = CreateDbContext(connStr))
            {
                db.RolePermissions.Add(new RolePermission
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    RoleName = "User:accountant",
                    ModuleKey = "reports",
                    ModuleTitle = "Reports",
                    CanView = false,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanPrint = false
                });
                await db.SaveChangesAsync();
            }

            var accReportsDenied = await accClient.GetAsync("/AdminMvc/Reports");
            Assert.Equal(HttpStatusCode.Redirect, accReportsDenied.StatusCode);
            Assert.StartsWith("/Account/AccessDenied", accReportsDenied.Headers.Location?.PathAndQuery, StringComparison.OrdinalIgnoreCase);

            // Remove User:loanofficer override and verify role-level Group Lending + Rescheduling access works
            await using (var db = CreateDbContext(connStr))
            {
                var overrides = await db.RolePermissions.Where(r => r.RoleName == "User:loanofficer").ToListAsync();
                db.RolePermissions.RemoveRange(overrides);
                await db.SaveChangesAsync();
            }

            // Integrated P1 + P2 HTTP checks for LoanOfficer (Group Lending + Rescheduling)
            var officerGroupsOk = await mvcClient.GetAsync("/GroupsMvc/Samity");
            Assert.Equal(HttpStatusCode.OK, officerGroupsOk.StatusCode);
            var officerReschedOk = await mvcClient.GetAsync("/LoansMvc/Rescheduling");
            Assert.Equal(HttpStatusCode.OK, officerReschedOk.StatusCode);

            // Integrated Admin HTTP checks
            using var adminHandler = new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() };
            using var adminClient = new HttpClient(adminHandler) { BaseAddress = new Uri(baseUrl) };
            await SignInCookieAsync(adminClient, "admin", "Mms@1234");
            Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/AdminMvc/AccessControl")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/LoansMvc/Rescheduling")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/GroupsMvc/Samity")).StatusCode);

            // Integrated Manager HTTP checks (Rescheduling & Groups allowed; AccessControl denied)
            using var mgrHandler = new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() };
            using var mgrClient = new HttpClient(mgrHandler) { BaseAddress = new Uri(baseUrl) };
            await SignInCookieAsync(mgrClient, "manager", "Mms@1234");
            Assert.Equal(HttpStatusCode.OK, (await mgrClient.GetAsync("/LoansMvc/Rescheduling")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await mgrClient.GetAsync("/GroupsMvc/Samity")).StatusCode);
            var mgrAccessControlDenied = await mgrClient.GetAsync("/AdminMvc/AccessControl");
            Assert.Equal(HttpStatusCode.Redirect, mgrAccessControlDenied.StatusCode);
            Assert.StartsWith("/Account/AccessDenied", mgrAccessControlDenied.Headers.Location?.PathAndQuery, StringComparison.OrdinalIgnoreCase);

            // Scenario C (Fail-closed when role permissions are missing): delete all LoanOfficer RolePermissions -> PermissionService returns false
            await using (var db = CreateDbContext(connStr))
            {
                var officerRows = await db.RolePermissions
                    .Where(r => r.RoleName == AppRoles.LoanOfficer || r.RoleName == "User:loanofficer")
                    .ToListAsync();
                db.RolePermissions.RemoveRange(officerRows);
                await db.SaveChangesAsync();

                var failClosedSvc = new PermissionService(db, new IsolatedTestDbHelper.TestTenantContext
                {
                    TenantId = DbSeeder.DefaultTenantId, UserName = "loanofficer", UserRole = AppRoles.LoanOfficer
                });
                Assert.False(await failClosedSvc.HasPermissionAsync("members", PermissionOperation.View));
                Assert.False(await failClosedSvc.HasPermissionAsync("dashboard", PermissionOperation.View));
            }
        }
        finally
        {
            mvcClient?.Dispose();
            if (app is not null)
                await app.DisposeAsync();
            await IsolatedTestDbHelper.DropLocalDbAsync(connStr);
        }
    }
}
