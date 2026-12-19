using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace GctlMms.Tests;

public class BranchBrowserQaTests
{
    private readonly ITestOutputHelper _output;
    private static readonly string BaseUrl = Environment.GetEnvironmentVariable("BRANCH_QA_URL") ?? "http://localhost:5099";
    private static readonly string ScreenshotDir = Environment.GetEnvironmentVariable("BRANCH_QA_SHOTS")
        ?? Path.Combine(Path.GetTempPath(), "GctlMms_BranchQA");

    public BranchBrowserQaTests(ITestOutputHelper output)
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

    private async Task LoginAndNavigateToBranchesAsync(IPage page)
    {
        await page.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.ClickAsync("#lg-submit");
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 15000 });
        await page.WaitForSelectorAsync(".dashboard-hero", new PageWaitForSelectorOptions { Timeout = 15000 });
        var resp = await page.GotoAsync($"{BaseUrl}/BranchesMvc/Index", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        _output.WriteLine($"Navigated to {page.Url} (HTTP {resp?.Status})");
        await page.WaitForSelectorAsync("#branch-table-body tr", new PageWaitForSelectorOptions { Timeout = 15000 });
        await page.WaitForTimeoutAsync(400);
    }

    [Theory]
    [InlineData(1440, 900)]
    [InlineData(1366, 768)]
    [InlineData(768, 1024)]
    [InlineData(390, 844)]
    public async Task Branches_Viewport_VisualAndLayoutQa(int width, int height)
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

        await LoginAndNavigateToBranchesAsync(page);

        var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth");
        var kpiOverlap = await page.EvaluateAsync<int>(@"() => {
            const cards = Array.from(document.querySelectorAll('.kpi-card'));
            let overlaps = 0;
            for (let i = 0; i < cards.length; i++) {
                const a = cards[i].getBoundingClientRect();
                for (let j = i + 1; j < cards.length; j++) {
                    const b = cards[j].getBoundingClientRect();
                    if (a.left < b.right - 2 && a.right > b.left + 2 && a.top < b.bottom - 2 && a.bottom > b.top + 2) overlaps++;
                }
            }
            return overlaps;
        }");

        var shotPath = Path.Combine(ScreenshotDir, $"branch_{width}x{height}.png");
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = shotPath, FullPage = true });
        _output.WriteLine($"Viewport {width}x{height} -> overflow={overflow}, kpiOverlap={kpiOverlap}, shot={shotPath}");

        Assert.False(overflow, $"Horizontal overflow detected at {width}x{height}");
        Assert.Equal(0, kpiOverlap);
        Assert.Empty(consoleErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task Branches_Interactive_Filters_Details_And_EditModal_Work()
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

        await LoginAndNavigateToBranchesAsync(page);

        // Search filter
        await page.FillAsync("#branch-search-input", "BR-01");
        await page.WaitForTimeoutAsync(500);
        var countText = await page.TextContentAsync("#branch-count-badge");
        Assert.Equal("1", countText?.Trim());

        // Reset filter
        await page.ClickAsync("#branch-reset-btn");
        await page.WaitForTimeoutAsync(500);
        var resetCount = int.Parse((await page.TextContentAsync("#branch-count-badge"))?.Trim() ?? "0");
        Assert.True(resetCount >= 1);

        // Details modal
        await page.ClickAsync(".view-branch-btn");
        await page.WaitForSelectorAsync("#branchDetailsModal.show", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync("#db-content:not(.d-none)", new PageWaitForSelectorOptions { Timeout = 10000 });
        var detailsName = await page.TextContentAsync("#db-name");
        Assert.False(string.IsNullOrWhiteSpace(detailsName));
        await page.ClickAsync("#branchDetailsModal .btn-close");
        await page.WaitForTimeoutAsync(300);

        // Edit modal
        var editBtns = await page.QuerySelectorAllAsync(".edit-branch-btn");
        Assert.NotEmpty(editBtns);
        await editBtns[0].ClickAsync();
        await page.WaitForSelectorAsync("#editBranchModal.show", new PageWaitForSelectorOptions { Timeout = 10000 });
        var editName = await page.InputValueAsync("#eb-name");
        Assert.False(string.IsNullOrWhiteSpace(editName));

        Assert.Empty(consoleErrors);
        Assert.Empty(failedRequests);
    }
}
