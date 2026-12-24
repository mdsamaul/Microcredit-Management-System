using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace GctlMms.Tests;

public class MemberBrowserQaTests
{
    private readonly ITestOutputHelper _output;
    private static readonly string BaseUrl = Environment.GetEnvironmentVariable("MEMBER_QA_URL") ?? "http://localhost:5099";
    private static readonly string ScreenshotDir = Environment.GetEnvironmentVariable("MEMBER_QA_SHOTS")
        ?? Path.Combine(Path.GetTempPath(), "GctlMms_MemberQA");

    public MemberBrowserQaTests(ITestOutputHelper output)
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

    private async Task LoginAndNavigateToMembersAsync(IPage page)
    {
        await page.GotoAsync($"{BaseUrl}/Account/Login?ReturnUrl=%2FMembersMvc%2FIndex", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.ClickAsync("#lg-submit");
        await page.WaitForURLAsync(url => url.Contains("/MembersMvc/Index", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 15000 });
        _output.WriteLine($"Navigated to {page.Url}");
        await page.WaitForSelectorAsync("#member-table-body tr", new PageWaitForSelectorOptions { Timeout = 15000 });
        await page.WaitForTimeoutAsync(400);
    }

    [Theory]
    [InlineData(1440, 900)]
    [InlineData(1366, 768)]
    [InlineData(768, 1024)]
    [InlineData(390, 844)]
    public async Task Members_Viewport_VisualAndLayoutQa(int width, int height)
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

        await LoginAndNavigateToMembersAsync(page);

        var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth");
        var shotPath = Path.Combine(ScreenshotDir, $"member_{width}x{height}.png");
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = shotPath, FullPage = true });
        _output.WriteLine($"Viewport {width}x{height} -> overflow={overflow}, shot={shotPath}");

        Assert.False(overflow, $"Horizontal overflow detected at {width}x{height}");
        Assert.Empty(consoleErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task Members_Interactive_Filters_EditModal_Register_And_Details_Work()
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

        await LoginAndNavigateToMembersAsync(page);

        var initialCount = int.Parse((await page.TextContentAsync("#member-total-badge"))?.Trim() ?? "0");
        if (initialCount == 0)
        {
            await page.GotoAsync($"{BaseUrl}/MembersMvc/Register", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            await page.FillAsync("input[name='fullName']", "Playwright QA Member");
            await page.FillAsync("input[name='fatherOrSpouseName']", "QA Father");
            await page.FillAsync("input[name='occupation']", "Tailoring");
            await page.FillAsync("input[name='phone']", "01711000999");
            await page.FillAsync("input[name='presentAddress']", "Dhaka");
            await page.FillAsync("input[name='permanentAddress']", "Dhaka");
            await page.FillAsync("input[name='nidNumber']", "9988776655");
            await page.FillAsync("input[name='nomineeName']", "QA Nominee");
            await page.FillAsync("input[name='nomineeNid']", "1122334455");
            await page.FillAsync("input[name='nomineePhone']", "01711000888");
            await page.ClickAsync("form[action*='Register'] button[type='submit']");
            await page.WaitForURLAsync(url => !url.Contains("/Register", StringComparison.OrdinalIgnoreCase),
                new PageWaitForURLOptions { Timeout = 15000 });
            await page.WaitForSelectorAsync("#member-table-body tr", new PageWaitForSelectorOptions { Timeout = 15000 });
        }

        // Search filter
        await page.FillAsync("#member-search-input", "MEM-");
        await page.WaitForTimeoutAsync(500);
        var countText = await page.TextContentAsync("#member-total-badge");
        Assert.True(int.Parse(countText?.Trim() ?? "0") >= 1);

        // Reset filter
        await page.ClickAsync("#member-reset-btn");
        await page.WaitForTimeoutAsync(500);

        // Edit modal
        var editBtns = await page.QuerySelectorAllAsync(".btn-edit-member");
        Assert.NotEmpty(editBtns);
        await editBtns[0].ClickAsync();
        await page.WaitForSelectorAsync("#editMemberModal.show", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForTimeoutAsync(350);
        var editName = await page.InputValueAsync("#em-name");
        Assert.False(string.IsNullOrWhiteSpace(editName));
        await page.ClickAsync("#editMemberModal .btn-close");
        await page.WaitForSelectorAsync("#editMemberModal", new PageWaitForSelectorOptions { State = WaitForSelectorState.Hidden, Timeout = 10000 });

        // Details page
        await page.ClickAsync("a[title='View Profile']");
        await page.WaitForSelectorAsync(".page-title", new PageWaitForSelectorOptions { Timeout = 10000 });
        var detailsTitle = await page.TextContentAsync(".page-title");
        Assert.Contains("Member Profile", detailsTitle ?? "");

        // Register page
        await page.GotoAsync($"{BaseUrl}/MembersMvc/Register", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("form[action*='Register']", new PageWaitForSelectorOptions { Timeout = 10000 });

        Assert.Empty(consoleErrors);
        Assert.Empty(failedRequests);
    }
}
