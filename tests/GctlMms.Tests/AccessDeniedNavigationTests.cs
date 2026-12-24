using System.Net;
using System.Reflection;
using System.Security.Claims;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Web.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using Xunit;

namespace GctlMms.Tests;

public class AccessDeniedNavigationTests
{
    private static string BaseUrl =>
        Environment.GetEnvironmentVariable("ACCESS_DENIED_QA_URL") ?? "http://localhost:5099";

    private sealed class StubUrlHelper : IUrlHelper
    {
        public ActionContext ActionContext { get; }
        public StubUrlHelper(ActionContext ctx) => ActionContext = ctx;
        public string? Action(UrlActionContext actionContext) => $"/{actionContext.Controller}/{actionContext.Action}";
        public string? Content(string? contentPath) => contentPath;
        public bool IsLocalUrl(string? url) =>
            !string.IsNullOrEmpty(url) && url.StartsWith('/') && !url.StartsWith("//") && !url.StartsWith("/\\");
        public string? Link(string? routeName, object? values) => null;
        public string? RouteUrl(UrlRouteContext routeContext) => null;
    }

    private sealed class NoopUserStore : IUserStore<ApplicationUser>
    {
        public void Dispose() { }
        public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.Id.ToString());
        public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.UserName);
        public Task SetUserNameAsync(ApplicationUser user, string? userName, CancellationToken ct) => Task.CompletedTask;
        public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.NormalizedUserName);
        public Task SetNormalizedUserNameAsync(ApplicationUser user, string? normalizedName, CancellationToken ct) => Task.CompletedTask;
        public Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(IdentityResult.Success);
        public Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(IdentityResult.Success);
        public Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(IdentityResult.Success);
        public Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken ct) => Task.FromResult<ApplicationUser?>(null);
        public Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken ct) => Task.FromResult<ApplicationUser?>(null);
    }

    private static UserManager<ApplicationUser> CreateStubUserManager() =>
        new(
            new NoopUserStore(),
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            new DummyServiceProvider(),
            new LoggerFactory().CreateLogger<UserManager<ApplicationUser>>());

    private sealed class DummyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }

    [Fact]
    public void AccountController_AccessDenied_Returns403_RequiresAuth_And_HasNoDashboardDependency()
    {
        var ctors = typeof(AccountController).GetConstructors();
        Assert.All(ctors, c => Assert.DoesNotContain(c.GetParameters(), p => p.ParameterType.Name.Contains("Dashboard", StringComparison.OrdinalIgnoreCase)));

        var method = typeof(AccountController).GetMethod(nameof(AccountController.AccessDenied))!;
        Assert.NotNull(method.GetCustomAttribute<AuthorizeAttribute>());
        Assert.Null(method.GetCustomAttribute<AllowAnonymousAttribute>());

        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Name, "cashier"),
                new Claim(ClaimTypes.Role, AppRoles.Cashier)
            }, "Test"))
        };
        var ctrl = new AccountController(CreateStubUserManager())
        {
            ControllerContext = new ControllerContext { HttpContext = http }
        };
        ctrl.Url = new StubUrlHelper(ctrl.ControllerContext);

        var res = Assert.IsType<ViewResult>(ctrl.AccessDenied());
        Assert.Equal(StatusCodes.Status403Forbidden, http.Response.StatusCode);
        Assert.Equal("/Dashboard/Index", res.ViewData["HomeUrl"]);
    }

    [Fact]
    public void AccountController_Login_PreservesLocalReturnUrl_And_RejectsExternalReturnUrl()
    {
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) };
        var ctrl = new AccountController(CreateStubUserManager())
        {
            ControllerContext = new ControllerContext { HttpContext = http }
        };
        ctrl.Url = new StubUrlHelper(ctrl.ControllerContext);

        var localRes = Assert.IsType<ViewResult>(ctrl.Login("/AdminMvc/Reports"));
        Assert.Equal("/AdminMvc/Reports", localRes.ViewData["ReturnUrl"]);

        var extRes = Assert.IsType<ViewResult>(ctrl.Login("https://evil.example/phish"));
        Assert.Null(extRes.ViewData["ReturnUrl"]);

        var protoRelRes = Assert.IsType<ViewResult>(ctrl.Login("//evil.example/phish"));
        Assert.Null(protoRelRes.ViewData["ReturnUrl"]);
    }

    private static async Task<bool> IsServerReachableAsync()
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            var resp = await client.GetAsync($"{BaseUrl}/Account/Login");
            return resp.StatusCode == HttpStatusCode.OK;
        }
        catch { return false; }
    }

    [Fact]
    public async Task LiveHttp_And_Playwright_Verify_AccessDenied_Flow_Redirects_And_4Viewports()
    {
        if (!await IsServerReachableAsync())
            return;

        // 1. Anonymous GET /AdminMvc/Reports -> 302 to /Account/Login?ReturnUrl=...
        using (var noRedirectHandler = new HttpClientHandler { AllowAutoRedirect = false })
        using (var anonClient = new HttpClient(noRedirectHandler) { BaseAddress = new Uri(BaseUrl) })
        {
            var anonReports = await anonClient.GetAsync("/AdminMvc/Reports");
            Assert.Equal(HttpStatusCode.Redirect, anonReports.StatusCode);
            Assert.Contains("/Account/Login", anonReports.Headers.Location?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

            var anonDenied = await anonClient.GetAsync("/Account/AccessDenied");
            Assert.Equal(HttpStatusCode.Redirect, anonDenied.StatusCode);
            Assert.Contains("/Account/Login", anonDenied.Headers.Location?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        // 2. Playwright E2E across Cashier (4 viewports), Admin, Accountant, Anonymous ReturnUrl & External ReturnUrl, Logout
        using var pw = await Playwright.CreateAsync();
        await using var browser = await pw.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });

        // Cashier at all 4 viewports -> /Account/AccessDenied with HTTP 403, never /Dashboard/Index or HTTP 500
        foreach (var (w, h) in new[] { (1440, 900), (1366, 768), (768, 1024), (390, 844) })
        {
            var ctx = await browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = w, Height = h } });
            var page = await ctx.NewPageAsync();
            await page.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await page.FillAsync("#login-username", "cashier");
            await page.FillAsync("#login-password", "Mms@1234");
            await page.ClickAsync("#lg-submit");
            await page.WaitForURLAsync(u => !u.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase), new PageWaitForURLOptions { Timeout = 15000 });

            var consoleErrs = new List<string>();
            var pageErrs = new List<string>();
            page.Console += (_, m) => { if (m.Type == "error" && !m.Text.Contains("favicon", StringComparison.OrdinalIgnoreCase) && !m.Text.Contains("403")) consoleErrs.Add(m.Text); };
            page.PageError += (_, e) => pageErrs.Add(e);

            var resp = await page.GotoAsync($"{BaseUrl}/AdminMvc/Reports", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            Assert.NotNull(resp);
            Assert.Equal(403, resp!.Status);
            Assert.Contains("/Account/AccessDenied", page.Url, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("/Dashboard/Index", page.Url, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("/Account/Login", page.Url, StringComparison.OrdinalIgnoreCase);

            await page.WaitForSelectorAsync("#accessDeniedCard");
            var body = await page.InnerTextAsync("body");
            Assert.Contains("Access Denied", body);
            Assert.DoesNotContain("Head Office & Branch-wise Portfolio Performance", body);
            var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
            Assert.False(overflow, $"Overflow on AccessDenied at {w}x{h}");
            Assert.Empty(consoleErrs);
            Assert.Empty(pageErrs);
            await ctx.CloseAsync();
        }

        // Anonymous -> /AdminMvc/Reports -> Login -> safe ReturnUrl back to /AdminMvc/Reports -> Logout
        {
            var ctx = await browser.NewContextAsync();
            var page = await ctx.NewPageAsync();
            await page.GotoAsync($"{BaseUrl}/AdminMvc/Reports", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            Assert.Contains("/Account/Login", page.Url, StringComparison.OrdinalIgnoreCase);
            await page.FillAsync("#login-username", "admin");
            await page.FillAsync("#login-password", "Mms@1234");
            await page.ClickAsync("#lg-submit");
            await page.WaitForURLAsync(u => u.Contains("/AdminMvc/Reports", StringComparison.OrdinalIgnoreCase), new PageWaitForURLOptions { Timeout = 15000 });
            var adminBody = await page.InnerTextAsync("body");
            Assert.Contains("Head Office & Branch-wise Portfolio Performance", adminBody);

            // Verify Logout redirects to Login (/ or /Account/Login), then external ReturnUrl is rejected
            await page.EvaluateAsync("() => { const f = document.querySelector('form[action*=\"logout\" i]'); if (!f) throw new Error('Logout form not found'); f.submit(); }");
            await page.WaitForSelectorAsync("#login-username", new PageWaitForSelectorOptions { Timeout = 15000 });
            Assert.True(page.Url.TrimEnd('/') == BaseUrl || page.Url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase), $"Expected Login URL after logout, got {page.Url}");
            await page.GotoAsync($"{BaseUrl}/Account/Login?ReturnUrl=https://evil.example/phish", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await page.FillAsync("#login-username", "admin");
            await page.FillAsync("#login-password", "Mms@1234");
            await page.ClickAsync("#lg-submit");
            await page.WaitForURLAsync(u => !u.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase), new PageWaitForURLOptions { Timeout = 15000 });
            Assert.StartsWith(BaseUrl, page.Url, StringComparison.OrdinalIgnoreCase);

            // Initialize Accountant RolePermissions via AccessControl, then test Accountant 200 and Revoked 403
            await page.GotoAsync($"{BaseUrl}/AdminMvc/AccessControl?scope=Role&key=Accountant", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await ctx.CloseAsync();
        }

        // Accountant authorized -> 200 OK on /AdminMvc/Reports
        {
            var ctx = await browser.NewContextAsync();
            var page = await ctx.NewPageAsync();
            await page.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await page.FillAsync("#login-username", "accountant");
            await page.FillAsync("#login-password", "Mms@1234");
            await page.ClickAsync("#lg-submit");
            await page.WaitForURLAsync(u => !u.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase), new PageWaitForURLOptions { Timeout = 15000 });
            var accResp = await page.GotoAsync($"{BaseUrl}/AdminMvc/Reports", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            Assert.NotNull(accResp);
            Assert.Equal(200, accResp!.Status);
            Assert.Contains("Head Office & Branch-wise Portfolio Performance", await page.InnerTextAsync("body"));
            await ctx.CloseAsync();
        }

        // Revoke Accountant 'reports' permission -> 403 /Account/AccessDenied, then restore
        {
            var adminCtx = await browser.NewContextAsync();
            var adminPage = await adminCtx.NewPageAsync();
            await adminPage.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await adminPage.FillAsync("#login-username", "admin");
            await adminPage.FillAsync("#login-password", "Mms@1234");
            await adminPage.ClickAsync("#lg-submit");
            await adminPage.WaitForURLAsync(u => !u.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase), new PageWaitForURLOptions { Timeout = 15000 });

            await adminPage.GotoAsync($"{BaseUrl}/AdminMvc/AccessControl?scope=Role&key=Accountant", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await adminPage.EvaluateAsync("() => { const cb = document.querySelector('input[name=\"viewKeys\"][value=\"reports\"]'); if (!cb) throw new Error('reports checkbox not found'); cb.checked = false; cb.closest('form').submit(); }");
            await adminPage.WaitForLoadStateAsync(LoadState.NetworkIdle);

            var accCtx = await browser.NewContextAsync();
            var accPage = await accCtx.NewPageAsync();
            await accPage.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await accPage.FillAsync("#login-username", "accountant");
            await accPage.FillAsync("#login-password", "Mms@1234");
            await accPage.ClickAsync("#lg-submit");
            await accPage.WaitForURLAsync(u => !u.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase), new PageWaitForURLOptions { Timeout = 15000 });
            var revokedResp = await accPage.GotoAsync($"{BaseUrl}/AdminMvc/Reports", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            Assert.NotNull(revokedResp);
            Assert.Equal(403, revokedResp!.Status);
            Assert.Contains("/Account/AccessDenied", accPage.Url, StringComparison.OrdinalIgnoreCase);
            await accCtx.CloseAsync();

            // Restore Accountant 'reports' permission
            await adminPage.GotoAsync($"{BaseUrl}/AdminMvc/AccessControl?scope=Role&key=Accountant", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await adminPage.EvaluateAsync("() => { const cb = document.querySelector('input[name=\"viewKeys\"][value=\"reports\"]'); if (cb) { cb.checked = true; cb.closest('form').submit(); } }");
            await adminPage.WaitForLoadStateAsync(LoadState.NetworkIdle);
            await adminCtx.CloseAsync();
        }
    }
}
