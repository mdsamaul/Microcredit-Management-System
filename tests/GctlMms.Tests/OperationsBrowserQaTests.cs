using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace GctlMms.Tests;

public class OperationsBrowserQaTests
{
    private readonly ITestOutputHelper _output;
    private static readonly string BaseUrl = Environment.GetEnvironmentVariable("ACCOUNTING_QA_URL") ?? "http://localhost:5099";
    private static readonly string ScreenshotDir = Environment.GetEnvironmentVariable("ACCOUNTING_QA_SHOTS")
        ?? Path.Combine(Path.GetTempPath(), "GctlMms_OperationsPhase1QA");

    public OperationsBrowserQaTests(ITestOutputHelper output)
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
    public async Task OperationsControl_AllPages_ViewportQa_PassWithoutOverflowOrErrors(int width, int height)
    {
        if (!await IsServerReachableAsync())
        {
            _output.WriteLine($"SKIPPED: Dev server not reachable at {BaseUrl}");
            return;
        }

        Directory.CreateDirectory(ScreenshotDir);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        await using var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = width, Height = height }
        });

        var page = await context.NewPageAsync();
        var consoleErrors = new List<string>();
        var pageErrors = new List<string>();
        var networkFailures = new List<string>();

        page.Console += (_, msg) =>
        {
            if (msg.Type == "error")
                consoleErrors.Add(msg.Text);
        };
        page.PageError += (_, err) => pageErrors.Add(err);
        page.Response += (_, res) =>
        {
            if (res.Status >= 500 || (res.Status >= 400 && !res.Url.Contains("favicon", StringComparison.OrdinalIgnoreCase)))
                networkFailures.Add($"{res.Status} {res.Url}");
        };

        await LoginAsync(page);
        consoleErrors.Clear();
        pageErrors.Clear();
        networkFailures.Clear();

        var routes = new (string Name, string Url)[]
        {
            ("Rescheduling", $"{BaseUrl}/LoansMvc/Rescheduling"),
            ("CashHandover", $"{BaseUrl}/OpsMvc/CashHandover"),
            ("DayEnd", $"{BaseUrl}/OpsMvc/DayEnd"),
            ("ProvisioningWriteOff", $"{BaseUrl}/LoansMvc/WriteOff"),
            ("OfficerPerformance", $"{BaseUrl}/OpsMvc/OfficerPerformance"),
            ("AuditTrail", $"{BaseUrl}/AuditMvc/Index"),
            ("BackupRestore", $"{BaseUrl}/OpsMvc/BackupRestore")
        };

        foreach (var (name, url) in routes)
        {
            await page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            var overflow = await page.EvaluateAsync<int>(
                "() => Math.max(0, document.documentElement.scrollWidth - document.documentElement.clientWidth)");
            Assert.True(overflow == 0, $"{name} at {width}x{height} has horizontal overflow: {overflow}px");

            var shotPath = Path.Combine(ScreenshotDir, $"{name}_{width}x{height}.png");
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = shotPath, FullPage = true });

            if (name == "Rescheduling")
            {
                await page.ClickAsync("#rs-new-btn");
                await page.WaitForSelectorAsync("#rsNewModal.show", new PageWaitForSelectorOptions { Timeout = 5000 });
                Assert.True(await page.IsVisibleAsync("#rs-form"));
                Assert.True(await page.IsVisibleAsync("#rs-preview-btn"));
                await page.ClickAsync("#rsNewModal .btn-close");
                await page.WaitForSelectorAsync("#rsNewModal.show", new PageWaitForSelectorOptions { State = WaitForSelectorState.Hidden, Timeout = 5000 });
            }
        }

        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);
        Assert.Empty(networkFailures);
    }
}
