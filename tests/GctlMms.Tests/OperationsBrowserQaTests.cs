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
            if (msg.Type == "error" && !msg.Text.Contains("404", StringComparison.OrdinalIgnoreCase))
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
            ("LoanRescheduling", $"{BaseUrl}/LoansMvc/Rescheduling"),
            ("CashHandover", $"{BaseUrl}/OpsMvc/CashHandover"),
            ("DayEnd", $"{BaseUrl}/OpsMvc/DayEnd"),
            ("Provisioning", $"{BaseUrl}/OpsMvc/Provisioning"),
            ("OfficerPerformance", $"{BaseUrl}/OpsMvc/OfficerPerformance"),
            ("AuditTrail", $"{BaseUrl}/AuditMvc/Index"),
            ("BackupRestore", $"{BaseUrl}/OpsMvc/BackupRestore")
        };

        foreach (var (name, url) in routes)
        {
            var resp = await page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            if (resp is not null && resp.Status >= 500)
            {
                var errSnippet = await page.EvaluateAsync<string>("() => (document.body?.innerText || '').slice(0, 800)");
                Assert.Fail($"{name} returned HTTP {resp.Status}: {errSnippet}");
            }
            var overflow = await page.EvaluateAsync<int>(
                "() => Math.max(0, document.documentElement.scrollWidth - document.documentElement.clientWidth)");
            if (overflow > 0)
            {
                var offenders = await page.EvaluateAsync<string>(
                    @"() => Array.from(document.querySelectorAll('*')).filter(el => el.getBoundingClientRect().right > document.documentElement.clientWidth + 1).slice(0, 5).map(el => el.tagName + '#' + el.id + '.' + el.className + '=' + Math.round(el.getBoundingClientRect().right)).join('; ')");
                Assert.True(overflow == 0, $"{name} at {width}x{height} has horizontal overflow: {overflow}px ({offenders})");
            }

            var shotPath = Path.Combine(ScreenshotDir, $"{name}_{width}x{height}.png");
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = shotPath, FullPage = true });
        }

        // Verify sidebar Operations & Control has the exact 7 items in order and no duplicates in Loan Management
        if (width >= 992)
        {
            await page.GotoAsync($"{BaseUrl}/LoansMvc/Rescheduling", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            var sidebarLabels = await page.EvaluateAsync<string[]>(
                @"() => Array.from(document.querySelectorAll('#ops-nav-group .nav-submenu .nav-sub-btn')).map(a => a.textContent.trim())");
            Assert.Equal(new[]
            {
                "Loan Rescheduling",
                "Cash Handover",
                "Day-End Close",
                "Provisioning & Write-off",
                "Officer Performance",
                "Audit Trail",
                "Backup & Restore"
            }, sidebarLabels);

            var allSidebarHrefs = await page.EvaluateAsync<string[]>(
                @"() => Array.from(document.querySelectorAll('#sidebar a.nav-sub-btn, #sidebar a.nav-item-btn')).map(a => a.getAttribute('href') || '')");
            Assert.DoesNotContain(allSidebarHrefs, h => h.Contains("/LoansMvc/WriteOff", StringComparison.OrdinalIgnoreCase));
            Assert.Single(allSidebarHrefs, h => h.Contains("/LoansMvc/Rescheduling", StringComparison.OrdinalIgnoreCase));
            Assert.Single(allSidebarHrefs, h => h.Contains("/AuditMvc", StringComparison.OrdinalIgnoreCase));

            // Verify New Request modal opens and closes cleanly
            await page.ClickAsync("#rs-new-btn");
            await page.WaitForSelectorAsync("#rsNewModal.show", new PageWaitForSelectorOptions { Timeout = 5000 });
            await page.ClickAsync("#rsNewModal .btn-close");

            // Verify Bangla localization translates Operations & Control navigation & headings
            await page.ClickAsync("#lang-toggle-btn");
            var bnLabels = await page.EvaluateAsync<string[]>(
                @"() => Array.from(document.querySelectorAll('#ops-nav-group .nav-submenu .nav-sub-btn')).map(a => a.textContent.trim())");
            Assert.Equal("ঋণ পুনঃতফসিল", bnLabels[0]);
            Assert.Equal("ব্যাকআপ ও রিস্টোর", bnLabels[6]);
            await page.ClickAsync("#lang-toggle-btn");

            // Verify DOM XSS protection on actual Audit Detail modal click handler
            await page.GotoAsync($"{BaseUrl}/AuditMvc/Index", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
            var hasAuditBtn = await page.Locator(".au-detail-btn").CountAsync() > 0;
            if (hasAuditBtn)
            {
                await page.EvaluateAsync(@"() => {
                    window.__xssTriggered = false;
                    const btn = document.querySelector('.au-detail-btn');
                    btn.dataset.details = '<img src=x onerror=""window.__xssTriggered=true""><script>window.__xssTriggered=true<\/script>';
                    btn.click();
                }");
                await page.WaitForSelectorAsync("#auditDetailModal.show", new PageWaitForSelectorOptions { Timeout = 5000 });
                var detailText = await page.TextContentAsync("#au-detail-body");
                Assert.Contains("<img src=x onerror=", detailText);
                Assert.False(await page.EvaluateAsync<bool>("() => Boolean(window.__xssTriggered)"));
                await page.ClickAsync("#auditDetailModal .btn-close");
            }
        }

        Assert.True(networkFailures.Count == 0, $"Network failures: {string.Join(" | ", networkFailures)}");
        Assert.True(pageErrors.Count == 0, $"Page errors: {string.Join(" | ", pageErrors)}");
        Assert.True(consoleErrors.Count == 0, $"Console errors: {string.Join(" | ", consoleErrors)}");
    }
}
