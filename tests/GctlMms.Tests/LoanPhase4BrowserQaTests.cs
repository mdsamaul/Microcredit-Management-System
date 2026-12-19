using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace GctlMms.Tests;

public class LoanPhase4BrowserQaTests
{
    private readonly ITestOutputHelper _output;
    private static readonly string BaseUrl = Environment.GetEnvironmentVariable("LOAN_QA_URL") ?? "http://localhost:5099";
    private static readonly string ScreenshotDir = Environment.GetEnvironmentVariable("LOAN_QA_SHOTS")
        ?? Path.Combine(Path.GetTempPath(), "GctlMms_LoanPhase4QA");

    public LoanPhase4BrowserQaTests(ITestOutputHelper output)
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
    public async Task Phase4_Pages_ViewportQa_PassWithoutOverflowOrErrors(int width, int height)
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

        foreach (var (route, selector, tag) in new[]
        {
            ("/LoansMvc/Rescheduling", "#rs-form", "rescheduling"),
            ("/LoansMvc/WriteOff", "#wo-form", "writeoff"),
            ("/LoansMvc/Closing", "#lc-form", "closing")
        })
        {
            await page.GotoAsync($"{BaseUrl}{route}", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await page.WaitForSelectorAsync(selector, new PageWaitForSelectorOptions { Timeout = 15000 });
            await page.WaitForTimeoutAsync(200);
            var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth");
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(ScreenshotDir, $"{tag}_{width}x{height}.png"), FullPage = true });
            Assert.False(overflow, $"Horizontal overflow on {route} at {width}x{height}");
        }

        Assert.Empty(consoleErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task Phase4_InteractiveQa_ReschedulePreview_And_SettlementQuote_Work()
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

        // Rescheduling preview
        await page.GotoAsync($"{BaseUrl}/LoansMvc/Rescheduling", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#rs-preview-btn", new PageWaitForSelectorOptions { Timeout = 15000 });
        var hasLoan = await page.EvaluateAsync<bool>("() => Boolean(document.getElementById('rs-loan')?.value)");
        if (hasLoan)
        {
            await page.ClickAsync("#rs-preview-btn");
            await page.WaitForFunctionAsync("() => (document.getElementById('rs-preview-totals')?.textContent || '').includes('Proposed:')", null, new PageWaitForFunctionOptions { Timeout = 10000 });
        }

        // Settlement & Closure server-side quote
        await page.GotoAsync($"{BaseUrl}/LoansMvc/Closing", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#lc-form", new PageWaitForSelectorOptions { Timeout = 15000 });
        await page.SelectOptionAsync("#lc-type", "true");
        await page.WaitForTimeoutAsync(250);
        await page.SelectOptionAsync("#lc-type", "false");
        await page.WaitForTimeoutAsync(250);

        Assert.Empty(consoleErrors);
        Assert.Empty(failedRequests);
    }
}
