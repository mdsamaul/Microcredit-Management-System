using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace GctlMms.Tests;

public class SavingsBrowserQaTests
{
    private readonly ITestOutputHelper _output;
    private static readonly string BaseUrl = Environment.GetEnvironmentVariable("SAVINGS_QA_URL") ?? "http://localhost:5099";
    private static readonly string ScreenshotDir = Environment.GetEnvironmentVariable("SAVINGS_QA_SHOTS")
        ?? Path.Combine(Path.GetTempPath(), "GctlMms_SavingsPhase1QA");

    public SavingsBrowserQaTests(ITestOutputHelper output)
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
        await page.WaitForSelectorAsync(".dashboard-hero", new PageWaitForSelectorOptions { Timeout = 15000 });
    }

    [Theory]
    [InlineData(1440, 900)]
    [InlineData(1366, 768)]
    [InlineData(768, 1024)]
    [InlineData(390, 844)]
    public async Task Savings_AllTabs_ViewportQa_PassWithoutOverflowOrErrors(int width, int height)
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
        var failedRequests = new List<string>();
        page.Console += (_, msg) => { if (msg.Type == "error") consoleErrors.Add(msg.Text); };
        page.Response += (_, resp) => { if (resp.Status >= 400 && !resp.Url.Contains("favicon.ico")) failedRequests.Add($"{resp.Status} {resp.Url}"); };

        await LoginAsync(page);

        foreach (var tab in new[] { "accounts", "periodic", "deposit", "withdraw", "interest", "balance", "statement" })
        {
            await page.GotoAsync($"{BaseUrl}/SavingsMvc/Index?tab={tab}", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await page.WaitForSelectorAsync(".page-title", new PageWaitForSelectorOptions { Timeout = 15000 });
            await page.WaitForTimeoutAsync(150);
            var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth");
            if (tab is "accounts" or "deposit" or "withdraw" or "statement")
                await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(ScreenshotDir, $"savings_{tab}_{width}x{height}.png"), FullPage = true });
            Assert.False(overflow, $"Horizontal overflow on Savings tab '{tab}' at {width}x{height}");
        }

        Assert.Empty(consoleErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task Savings_InteractiveQa_InterestPreview_WorksWithoutErrors()
    {
        if (!await IsServerReachableAsync())
        {
            _output.WriteLine($"SKIPPED: Dev server not reachable at {BaseUrl}");
            return;
        }

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        var context = await browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1440, Height = 900 } });
        var page = await context.NewPageAsync();

        var consoleErrors = new List<string>();
        var failedRequests = new List<string>();
        page.Console += (_, msg) => { if (msg.Type == "error") consoleErrors.Add(msg.Text); };
        page.Response += (_, resp) => { if (resp.Status >= 400 && !resp.Url.Contains("favicon.ico")) failedRequests.Add($"{resp.Status} {resp.Url}"); };

        await LoginAsync(page);

        await page.GotoAsync($"{BaseUrl}/SavingsMvc/Index?tab=interest", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#si-elig", new PageWaitForSelectorOptions { Timeout = 15000 });
        await page.FillAsync("#si-r", "8");
        await page.WaitForTimeoutAsync(200);

        Assert.Empty(consoleErrors);
        Assert.Empty(failedRequests);
    }
}
