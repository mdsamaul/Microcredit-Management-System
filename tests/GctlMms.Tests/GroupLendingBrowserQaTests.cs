using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace GctlMms.Tests;

public class GroupLendingBrowserQaTests
{
    private readonly ITestOutputHelper _output;
    private static readonly string BaseUrl = Environment.GetEnvironmentVariable("ACCOUNTING_QA_URL") ?? "http://localhost:5099";
    private static readonly string ScreenshotDir = Environment.GetEnvironmentVariable("ACCOUNTING_QA_SHOTS")
        ?? Path.Combine(Path.GetTempPath(), "GctlMms_GroupLendingPhase10QA");

    public GroupLendingBrowserQaTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static async Task<bool> IsServerReachableAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            var res = await http.GetAsync($"{BaseUrl}/Account/Login");
            return res.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static async Task LoginAsync(IPage page)
    {
        await page.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.ClickAsync("#lg-submit");
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 15000 });
    }

    [Theory]
    [InlineData(1440, 900)]
    [InlineData(1366, 768)]
    [InlineData(768, 1024)]
    [InlineData(390, 844)]
    public async Task GroupLending_AllPages_ViewportQa_PassWithoutOverflowOrErrors(int width, int height)
    {
        if (!await IsServerReachableAsync())
        {
            _output.WriteLine($"SKIPPED: Dev server not reachable at {BaseUrl}");
            return;
        }

        Directory.CreateDirectory(ScreenshotDir);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        var context = await browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = width, Height = height } });
        var page = await context.NewPageAsync();

        var consoleErrors = new List<string>();
        var pageErrors = new List<string>();
        var failedRequests = new List<string>();
        page.Console += (_, msg) => { if (msg.Type == "error") consoleErrors.Add(msg.Text); };
        page.PageError += (_, err) => pageErrors.Add(err);
        page.Response += (_, res) => { if (res.Status >= 500 || (res.Status >= 400 && !res.Url.Contains("favicon", StringComparison.OrdinalIgnoreCase))) failedRequests.Add($"{res.Status} {res.Url}"); };

        await LoginAsync(page);
        consoleErrors.Clear();
        pageErrors.Clear();
        failedRequests.Clear();

        var routes = new[]
        {
            ("samity", "/GroupsMvc/Samity"),
            ("group-loans", "/GroupsMvc/GroupLoans"),
            ("group-collection", "/GroupsMvc/GroupCollection"),
            ("group-performance", "/GroupsMvc/Performance")
        };

        foreach (var (name, route) in routes)
        {
            await page.GotoAsync($"{BaseUrl}{route}", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth");
            Assert.False(overflow, $"Horizontal overflow detected on {route} at {width}x{height}");
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = Path.Combine(ScreenshotDir, $"{name}-{width}x{height}.png"),
                FullPage = true
            });
        }

        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);
        Assert.Empty(failedRequests);
    }
}
