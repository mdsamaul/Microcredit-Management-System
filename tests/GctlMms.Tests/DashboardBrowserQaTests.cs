using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace GctlMms.Tests;

public class DashboardBrowserQaTests
{
    private readonly ITestOutputHelper _output;
    private static readonly string BaseUrl = Environment.GetEnvironmentVariable("DASHBOARD_QA_URL") ?? "http://localhost:5099";
    private static readonly string ScreenshotDir = Environment.GetEnvironmentVariable("DASHBOARD_QA_SHOTS")
        ?? Path.Combine(Path.GetTempPath(), "GctlMms_DashboardQA");

    public DashboardBrowserQaTests(ITestOutputHelper output)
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

    private static async Task LoginAsAdminAsync(IPage page)
    {
        await page.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.ClickAsync("#lg-submit");
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 15000 });
        await page.WaitForSelectorAsync(".dashboard-hero", new PageWaitForSelectorOptions { Timeout = 15000 });
        await page.WaitForTimeoutAsync(500);
    }

    [Theory]
    [InlineData(1440, 900)]
    [InlineData(1366, 768)]
    [InlineData(768, 1024)]
    [InlineData(390, 844)]
    public async Task Dashboard_ViewportResponsiveAndVisualQa_PassesWithoutOverflowOrErrors(int width, int height)
    {
        if (!await IsServerReachableAsync())
        {
            _output.WriteLine($"SKIPPED: Server not reachable at {BaseUrl}");
            return;
        }

        Directory.CreateDirectory(ScreenshotDir);

        var consoleErrors = new List<string>();
        var pageErrors = new List<string>();
        var failedRequests = new List<string>();

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = width, Height = height }
        });
        var page = await context.NewPageAsync();

        page.Console += (_, msg) => { if (msg.Type == "error") consoleErrors.Add(msg.Text); };
        page.PageError += (_, err) => pageErrors.Add(err);
        page.Response += (_, res) =>
        {
            if (res.Status >= 400 && res.Url.StartsWith(BaseUrl, StringComparison.OrdinalIgnoreCase))
                failedRequests.Add($"{res.Status} {res.Url}");
        };

        await LoginAsAdminAsync(page);

        var metrics = await page.EvaluateAsync<ViewportMetrics>(@"() => {
            const docEl = document.documentElement;
            const kpis = Array.from(document.querySelectorAll('.kpi-card'));
            const charts = ['chart-monthly-col', 'chart-loan-disb', 'chart-savings', 'chart-branch-perf'].map(id => {
                const el = document.getElementById(id);
                const r = el ? el.getBoundingClientRect() : { width: 0, height: 0 };
                const inst = (typeof Chart !== 'undefined' && el) ? !!Chart.getChart(el) : false;
                return { id, w: Math.round(r.width), h: Math.round(r.height), hasChart: inst };
            });
            let kpiOverlaps = 0;
            for (let i = 0; i < kpis.length; i++) {
                const a = kpis[i].getBoundingClientRect();
                for (let j = i + 1; j < kpis.length; j++) {
                    const b = kpis[j].getBoundingClientRect();
                    if (a.left < b.right - 1 && a.right > b.left + 1 && a.top < b.bottom - 1 && a.bottom > b.top + 1) {
                        kpiOverlaps++;
                    }
                }
            }
            return {
                scrollWidth: docEl.scrollWidth,
                innerWidth: window.innerWidth,
                kpiCount: kpis.length,
                kpiOverlaps,
                hasFilterForm: !!document.getElementById('dash-filter-form'),
                hasRecentTable: !!document.getElementById('dash-recent-tx-body'),
                hasPendingTasks: !!document.getElementById('dash-pending-tasks-body'),
                charts
            };
        }");

        var shotPath = Path.Combine(ScreenshotDir, $"dashboard_{width}x{height}.png");
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = shotPath, FullPage = true });

        _output.WriteLine($"Viewport {width}x{height}: scrollWidth={metrics.ScrollWidth}, innerWidth={metrics.InnerWidth}, kpis={metrics.KpiCount}, overlaps={metrics.KpiOverlaps}, screenshot={shotPath}");
        foreach (var c in metrics.Charts)
            _output.WriteLine($"  Chart {c.Id}: {c.W}x{c.H}, ChartJS={c.HasChart}");

        Assert.True(metrics.ScrollWidth <= metrics.InnerWidth, $"Horizontal overflow at {width}x{height}: scrollWidth={metrics.ScrollWidth} > innerWidth={metrics.InnerWidth}");
        Assert.Equal(12, metrics.KpiCount);
        Assert.Equal(0, metrics.KpiOverlaps);
        Assert.True(metrics.HasFilterForm);
        Assert.True(metrics.HasRecentTable);
        Assert.True(metrics.HasPendingTasks);
        Assert.All(metrics.Charts, c =>
        {
            Assert.True(c.W > 0 && c.H > 0, $"Chart {c.Id} has zero size at {width}x{height}");
            Assert.True(c.HasChart, $"Chart.js instance missing for {c.Id}");
        });
        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task Dashboard_InteractiveFiltersChartsAndNavigation_WorkWithoutConsoleOrNetworkErrors()
    {
        if (!await IsServerReachableAsync())
        {
            _output.WriteLine($"SKIPPED: Server not reachable at {BaseUrl}");
            return;
        }

        var consoleErrors = new List<string>();
        var pageErrors = new List<string>();
        var failedRequests = new List<string>();
        var getDataCalls = 0;

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 1440, Height = 900 }
        });
        var page = await context.NewPageAsync();

        page.Console += (_, msg) => { if (msg.Type == "error") consoleErrors.Add(msg.Text); };
        page.PageError += (_, err) => pageErrors.Add(err);
        page.Response += (_, res) =>
        {
            if (res.Url.Contains("/Dashboard/GetData", StringComparison.OrdinalIgnoreCase)) getDataCalls++;
            if (res.Status >= 400 && res.Url.StartsWith(BaseUrl, StringComparison.OrdinalIgnoreCase))
                failedRequests.Add($"{res.Status} {res.Url}");
        };

        await LoginAsAdminAsync(page);

        var initialDisb = await page.InnerTextAsync("#kpi-total-disbursed");
        Assert.Contains("60,000.00", initialDisb);

        // Today filter -> Disbursed drops to 0.00 and status clears
        await page.SelectOptionAsync("#df-range", "today");
        await page.WaitForFunctionAsync("() => document.getElementById('kpi-total-disbursed')?.textContent?.includes('0.00') && document.getElementById('df-status-msg')?.textContent === ''");

        // Week, Month, Year
        await page.SelectOptionAsync("#df-range", "week");
        await page.WaitForTimeoutAsync(250);
        await page.SelectOptionAsync("#df-range", "month");
        await page.WaitForFunctionAsync("() => document.getElementById('kpi-total-disbursed')?.textContent?.includes('60,000.00')");
        await page.SelectOptionAsync("#df-range", "year");
        await page.WaitForTimeoutAsync(250);

        // Custom valid range
        await page.SelectOptionAsync("#df-range", "custom");
        Assert.False(await page.Locator("#df-custom-dates").EvaluateAsync<bool>("el => el.classList.contains('d-none')"));
        await page.FillAsync("#df-from", "2026-01-01");
        await page.FillAsync("#df-to", "2026-12-31");
        await page.WaitForFunctionAsync("() => document.getElementById('kpi-total-disbursed')?.textContent?.includes('60,000.00') && document.getElementById('df-status-msg')?.textContent === ''");

        // Custom invalid range (From > To) -> client validation blocks without infinite loading
        await page.FillAsync("#df-from", "2026-12-20");
        await page.FillAsync("#df-to", "2026-12-01");
        var errMsg = await page.InnerTextAsync("#df-status-msg");
        Assert.Contains("From Date cannot be later than To Date", errMsg);

        // Reset to All, test Branch, Product, Status, Refresh
        await page.SelectOptionAsync("#df-range", "all");
        await page.WaitForTimeoutAsync(250);
        var branchOpts = (await page.Locator("#df-branch option").EvaluateAllAsync<string[]>("els => els.map(e => e.value)")).ToList();
        if (branchOpts.Count > 1)
        {
            await page.SelectOptionAsync("#df-branch", branchOpts[1]);
            await page.WaitForTimeoutAsync(300);
            await page.SelectOptionAsync("#df-branch", "");
            await page.WaitForTimeoutAsync(300);
        }
        var prodOpts = (await page.Locator("#df-product option").EvaluateAllAsync<string[]>("els => els.map(e => e.value)")).ToList();
        if (prodOpts.Count > 1)
        {
            await page.SelectOptionAsync("#df-product", prodOpts[1]);
            await page.WaitForTimeoutAsync(300);
            await page.SelectOptionAsync("#df-product", "");
            await page.WaitForTimeoutAsync(300);
        }
        await page.SelectOptionAsync("#df-loan-status", "5");
        await page.WaitForTimeoutAsync(300);
        await page.ClickAsync("#df-refresh");
        await page.WaitForTimeoutAsync(300);

        // Verify Chart.js instances still exist cleanly
        var chartsOk = await page.EvaluateAsync<bool>(@"() =>
            ['chart-monthly-col', 'chart-loan-disb', 'chart-savings', 'chart-branch-perf']
                .every(id => !!Chart.getChart(document.getElementById(id)))");
        Assert.True(chartsOk);

        // Verify View Ledger navigation
        await page.ClickAsync("a:has-text('View Ledger')");
        await page.WaitForURLAsync(url => url.Contains("/AccountingMvc", StringComparison.OrdinalIgnoreCase));

        _output.WriteLine($"Interactive QA complete: GetDataCalls={getDataCalls}, ConsoleErrors={consoleErrors.Count}, FailedRequests={failedRequests.Count}");
        Assert.True(getDataCalls >= 6);
        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);
        Assert.Empty(failedRequests);
    }

    private sealed class ChartMetric
    {
        public string Id { get; set; } = "";
        public int W { get; set; }
        public int H { get; set; }
        public bool HasChart { get; set; }
    }

    private sealed class ViewportMetrics
    {
        public int ScrollWidth { get; set; }
        public int InnerWidth { get; set; }
        public int KpiCount { get; set; }
        public int KpiOverlaps { get; set; }
        public bool HasFilterForm { get; set; }
        public bool HasRecentTable { get; set; }
        public bool HasPendingTasks { get; set; }
        public List<ChartMetric> Charts { get; set; } = new();
    }
}
