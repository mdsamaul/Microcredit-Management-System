using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace GctlMms.Tests;

public class LoanPhase2BrowserQaTests
{
    private readonly ITestOutputHelper _output;
    private static readonly string BaseUrl = Environment.GetEnvironmentVariable("LOAN_QA_URL") ?? "http://localhost:5099";
    private static readonly string ScreenshotDir = Environment.GetEnvironmentVariable("LOAN_QA_SHOTS")
        ?? Path.Combine(Path.GetTempPath(), "GctlMms_LoanPhase2QA");

    public LoanPhase2BrowserQaTests(ITestOutputHelper output)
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
    public async Task Disbursement_And_Schedule_ViewportQa_PassesWithoutOverflowOrErrors(int width, int height)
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

        await page.GotoAsync($"{BaseUrl}/LoansMvc/Disbursement", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#ld-ready-body", new PageWaitForSelectorOptions { Timeout = 15000 });
        await page.WaitForTimeoutAsync(200);
        var disbOverflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth");
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(ScreenshotDir, $"disbursement_{width}x{height}.png"), FullPage = true });
        Assert.False(disbOverflow, $"Horizontal overflow on Disbursement at {width}x{height}");

        await page.GotoAsync($"{BaseUrl}/LoansMvc/Schedule", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync(".mms-card", new PageWaitForSelectorOptions { Timeout = 15000 });
        await page.WaitForTimeoutAsync(200);
        var schedOverflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth");
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(ScreenshotDir, $"schedule_{width}x{height}.png"), FullPage = true });
        Assert.False(schedOverflow, $"Horizontal overflow on Schedule at {width}x{height}");

        Assert.Empty(consoleErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task Disbursement_And_Schedule_InteractiveQa_Work()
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

        // Disbursement dynamic search, method filter & reset
        await page.GotoAsync($"{BaseUrl}/LoansMvc/Disbursement", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#ld-history-body", new PageWaitForSelectorOptions { Timeout = 15000 });

        await page.FillAsync("#ld-search", "LN-");
        await page.WaitForTimeoutAsync(400);
        await page.SelectOptionAsync("#ld-method-filter", "Cash");
        await page.WaitForTimeoutAsync(300);
        await page.ClickAsync("#ld-reset-btn");
        await page.WaitForTimeoutAsync(400);

        // Schedule page renders KPI summary and table
        await page.GotoAsync($"{BaseUrl}/LoansMvc/Schedule", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("table.table-mms", new PageWaitForSelectorOptions { Timeout = 15000 });

        Assert.Empty(consoleErrors);
        Assert.Empty(failedRequests);
    }
}
