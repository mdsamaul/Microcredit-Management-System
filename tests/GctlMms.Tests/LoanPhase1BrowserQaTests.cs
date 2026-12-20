using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace GctlMms.Tests;

public class LoanPhase1BrowserQaTests
{
    private readonly ITestOutputHelper _output;
    private static readonly string BaseUrl = Environment.GetEnvironmentVariable("LOAN_QA_URL") ?? "http://localhost:5099";
    private static readonly string ScreenshotDir = Environment.GetEnvironmentVariable("LOAN_QA_SHOTS")
        ?? Path.Combine(Path.GetTempPath(), "GctlMms_LoanPhase1QA");

    public LoanPhase1BrowserQaTests(ITestOutputHelper output)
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
    public async Task LoanProducts_And_Applications_ViewportQa(int width, int height)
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

        // 1. Loan Products page
        await page.GotoAsync($"{BaseUrl}/GroupsMvc/LoanProducts", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#prd-table-body tr", new PageWaitForSelectorOptions { Timeout = 15000 });
        await page.WaitForTimeoutAsync(300);
        var prdOverflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth");
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(ScreenshotDir, $"loan_products_{width}x{height}.png"), FullPage = true });
        Assert.False(prdOverflow, $"Horizontal overflow on LoanProducts at {width}x{height}");

        // 2. Loan Applications page
        await page.GotoAsync($"{BaseUrl}/LoansMvc/Index", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#loan-table-body tr", new PageWaitForSelectorOptions { Timeout = 15000 });
        await page.WaitForTimeoutAsync(300);
        var appOverflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth");
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(ScreenshotDir, $"loan_applications_{width}x{height}.png"), FullPage = true });
        Assert.False(appOverflow, $"Horizontal overflow on LoanApplications at {width}x{height}");

        Assert.Empty(consoleErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task LoanPhase1_Interactive_Products_Applications_Details_And_Form_Work()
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

        // Loan Products interactive QA
        await page.GotoAsync($"{BaseUrl}/GroupsMvc/LoanProducts", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#prd-table-body tr", new PageWaitForSelectorOptions { Timeout = 15000 });

        await page.ClickAsync(".prd-view-btn");
        await page.WaitForSelectorAsync("#prdDetailsModal.show", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync("#pd-content:not(.d-none)", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.ClickAsync("#prdDetailsModal .btn-close");
        await page.WaitForSelectorAsync("#prdDetailsModal", new PageWaitForSelectorOptions { State = WaitForSelectorState.Hidden, Timeout = 10000 });

        await page.ClickAsync("#prd-add-btn");
        await page.WaitForSelectorAsync("#prdModal.show", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForFunctionAsync("() => (document.getElementById('pf-prev')?.textContent || '').includes('Server Preview')", null, new PageWaitForFunctionOptions { Timeout = 10000 });
        var previewText = await page.TextContentAsync("#pf-prev");
        Assert.Contains("Server Preview", previewText ?? "");
        // Wait for Bootstrap 5 modal fade-in transition (_isTransitioning) to settle before clicking close
        await page.WaitForTimeoutAsync(400);
        await page.ClickAsync("#prdModal .btn-close");
        await page.WaitForSelectorAsync("#prdModal", new PageWaitForSelectorOptions { State = WaitForSelectorState.Hidden, Timeout = 10000 });

        // Loan Applications interactive QA
        await page.GotoAsync($"{BaseUrl}/LoansMvc/Index", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#loan-table-body tr", new PageWaitForSelectorOptions { Timeout = 15000 });

        await page.FillAsync("#loan-search-input", "LN-");
        await page.WaitForTimeoutAsync(500);
        await page.ClickAsync("#loan-reset-btn");
        await page.WaitForTimeoutAsync(500);

        await page.ClickAsync(".loan-view-btn");
        await page.WaitForSelectorAsync("#loanDetailsModal.show", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync("#ld-content:not(.d-none)", new PageWaitForSelectorOptions { Timeout = 10000 });
        var ldMember = await page.TextContentAsync("#ld-member");
        Assert.False(string.IsNullOrWhiteSpace(ldMember));

        // New Loan Application form renders & uses server-side preview without Daily option
        await page.GotoAsync($"{BaseUrl}/LoansMvc/Application", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("form[action*='Apply']", new PageWaitForSelectorOptions { Timeout = 10000 });
        Assert.Equal(0, await page.Locator("#la-freq option[value='2']").CountAsync());
        await page.WaitForFunctionAsync("() => (document.getElementById('est-tot')?.textContent || '') !== '৳ 0.00'", null, new PageWaitForFunctionOptions { Timeout = 10000 });

        Assert.Empty(consoleErrors);
        Assert.Empty(failedRequests);

        // CSRF check: SimulateSchedule without token must fail (400), with token must succeed (200)
        var csrfNoTokenStatus = await page.EvaluateAsync<int>(@"async () => {
            const r = await fetch('/LoansMvc/SimulateSchedule', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ principal: 10000, annualInterestRate: 12, installments: 12, interestMethod: 0, repaymentMethod: 0, frequency: 1, firstInstallmentDate: '2027-02-01' })
            });
            return r.status;
        }");
        Assert.Equal(400, csrfNoTokenStatus);

        var csrfWithTokenStatus = await page.EvaluateAsync<int>(@"async () => {
            const token = document.querySelector('input[name=""__RequestVerificationToken""]')?.value || '';
            const r = await fetch('/LoansMvc/SimulateSchedule', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token },
                body: JSON.stringify({ principal: 10000, annualInterestRate: 12, installments: 12, interestMethod: 0, repaymentMethod: 0, frequency: 1, firstInstallmentDate: '2027-02-01' })
            });
            return r.status;
        }");
        Assert.Equal(200, csrfWithTokenStatus);
    }
}
