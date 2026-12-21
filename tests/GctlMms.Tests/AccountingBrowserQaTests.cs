using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace GctlMms.Tests;

public class AccountingBrowserQaTests
{
    private readonly ITestOutputHelper _output;
    private static readonly string BaseUrl = Environment.GetEnvironmentVariable("ACCOUNTING_QA_URL") ?? "http://localhost:5099";
    private static readonly string ScreenshotDir = Environment.GetEnvironmentVariable("ACCOUNTING_QA_SHOTS")
        ?? Path.Combine(Path.GetTempPath(), "GctlMms_AccountingPhase1QA");

    public AccountingBrowserQaTests(ITestOutputHelper output)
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
    public async Task Accounting_CashBook_ViewportQa_PassWithoutOverflowOrErrors(int width, int height)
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

        await LoginAsync(page);

        var consoleErrors = new List<string>();
        var pageErrors = new List<string>();
        var failedRequests = new List<string>();
        page.Console += (_, msg) => { if (msg.Type == "error") consoleErrors.Add(msg.Text); };
        page.PageError += (_, err) => pageErrors.Add(err);
        page.Response += (_, res) => { if (res.Status >= 500 || (res.Status >= 400 && !res.Url.Contains("favicon", StringComparison.OrdinalIgnoreCase))) failedRequests.Add($"{res.Status} {res.Url}"); };

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=cashbook", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#cbOpeningBalance", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync(".table-mms", new PageWaitForSelectorOptions { Timeout = 10000 });

        var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(overflow, $"Horizontal overflow detected on Cash Book (legacy) at {width}x{height}");

        await page.GotoAsync($"{BaseUrl}/CashBook", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#cbOpeningBalance", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync(".table-mms", new PageWaitForSelectorOptions { Timeout = 10000 });

        var dedicatedOverflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(dedicatedOverflow, $"Horizontal overflow detected on /CashBook at {width}x{height}");

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"cashbook-{width}x{height}.png"),
            FullPage = false
        });

        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task Accounting_CashBook_InteractiveFilters_And_ApiWork()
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

        await page.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        var uname = await page.InputValueAsync("#login-username");
        var pwd = await page.InputValueAsync("#login-password");
        await page.ClickAsync("#lg-submit");
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 15000 });

        var jwt = await page.EvaluateAsync<string>(@"async ([u, p]) => {
            const r = await fetch('/api/auth/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ username: u, password: p })
            });
            const j = await r.json();
            return j.token || '';
        }", new[] { uname, pwd });

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=cashbook", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#cbSearch", new PageWaitForSelectorOptions { Timeout = 10000 });

        // Filter by search text
        await page.FillAsync("#cbSearch", "RV-");
        await page.ClickAsync("#cbFilterForm button[type='submit']");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        Assert.Contains("search=RV-", page.Url, StringComparison.OrdinalIgnoreCase);

        // Invalid date range shows validation alert without crashing
        await page.FillAsync("#cbFromDate", "2026-12-20");
        await page.FillAsync("#cbToDate", "2026-12-10");
        await page.ClickAsync("#cbFilterForm button[type='submit']");
        await page.WaitForSelectorAsync(".alert-danger", new PageWaitForSelectorOptions { Timeout = 10000 });

        // API endpoint returns 401 without token, 200 with JWT, and 400 for invalid date range
        var apiUnauth = await page.EvaluateAsync<int>("async () => (await fetch('/api/accounting/cashbook')).status");
        Assert.Equal(401, apiUnauth);

        var apiOk = await page.EvaluateAsync<int>("async (tok) => (await fetch('/api/accounting/cashbook', { headers: { Authorization: 'Bearer ' + tok } })).status", jwt);
        Assert.Equal(200, apiOk);

        var apiBadDate = await page.EvaluateAsync<int>("async (tok) => (await fetch('/api/accounting/cashbook?fromDate=2026-12-20&toDate=2026-12-10', { headers: { Authorization: 'Bearer ' + tok } })).status", jwt);
        Assert.Equal(400, apiBadDate);
    }

    [Theory]
    [InlineData(1440, 900)]
    [InlineData(1366, 768)]
    [InlineData(768, 1024)]
    [InlineData(390, 844)]
    public async Task Accounting_GeneralLedger_ViewportQa_PassWithoutOverflowOrErrors(int width, int height)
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

        await LoginAsync(page);

        var consoleErrors = new List<string>();
        var pageErrors = new List<string>();
        var failedRequests = new List<string>();
        page.Console += (_, msg) => { if (msg.Type == "error") consoleErrors.Add(msg.Text); };
        page.PageError += (_, err) => pageErrors.Add(err);
        page.Response += (_, res) => { if (res.Status >= 500 || (res.Status >= 400 && !res.Url.Contains("favicon", StringComparison.OrdinalIgnoreCase))) failedRequests.Add($"{res.Status} {res.Url}"); };

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=ledger&code=1010", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#glSelectedTitle", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync(".table-mms", new PageWaitForSelectorOptions { Timeout = 10000 });

        var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(overflow, $"Horizontal overflow detected on General Ledger (legacy) at {width}x{height}");

        await page.GotoAsync($"{BaseUrl}/GeneralLedger?code=1010", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#glSelectedTitle", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync(".table-mms", new PageWaitForSelectorOptions { Timeout = 10000 });

        var dedicatedOverflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(dedicatedOverflow, $"Horizontal overflow detected on /GeneralLedger at {width}x{height}");

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"general-ledger-{width}x{height}.png"),
            FullPage = false
        });

        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task Accounting_GeneralLedger_InteractiveAccountSwitch_Filters_And_ApiWork()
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

        await page.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        var uname = await page.InputValueAsync("#login-username");
        var pwd = await page.InputValueAsync("#login-password");
        await page.ClickAsync("#lg-submit");
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 15000 });

        var jwt = await page.EvaluateAsync<string>(@"async ([u, p]) => {
            const r = await fetch('/api/auth/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ username: u, password: p })
            });
            const j = await r.json();
            return j.token || '';
        }", new[] { uname, pwd });

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=ledger&code=1010", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#glSelectedTitle", new PageWaitForSelectorOptions { Timeout = 10000 });

        // Switch to another COA account from sidebar
        var coaLink = page.Locator(".list-group-item", new PageLocatorOptions { HasText = "2010" }).First;
        if (await coaLink.CountAsync() > 0)
        {
            await coaLink.ClickAsync();
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            Assert.Contains("code=2010", page.Url, StringComparison.OrdinalIgnoreCase);
        }

        // Filter by search text
        await page.FillAsync("#glSearch", "RV-");
        await page.ClickAsync("#glFilterForm button[type='submit']");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        Assert.Contains("search=RV-", page.Url, StringComparison.OrdinalIgnoreCase);

        // Invalid date range shows validation alert
        await page.FillAsync("#glFromDate", "2026-12-20");
        await page.FillAsync("#glToDate", "2026-12-10");
        await page.ClickAsync("#glFilterForm button[type='submit']");
        await page.WaitForSelectorAsync(".alert-danger", new PageWaitForSelectorOptions { Timeout = 10000 });

        // API endpoint returns 401 without token, 200 with JWT, and 400 for invalid date range / unknown account
        var apiUnauth = await page.EvaluateAsync<int>("async () => (await fetch('/api/accounting/ledger?code=1010')).status");
        Assert.Equal(401, apiUnauth);

        var apiOk = await page.EvaluateAsync<int>("async (tok) => (await fetch('/api/accounting/ledger?code=1010', { headers: { Authorization: 'Bearer ' + tok } })).status", jwt);
        Assert.Equal(200, apiOk);

        var apiBadAccount = await page.EvaluateAsync<int>("async (tok) => (await fetch('/api/accounting/ledger?code=UNKNOWN999', { headers: { Authorization: 'Bearer ' + tok } })).status", jwt);
        Assert.Equal(400, apiBadAccount);
    }

    [Theory]
    [InlineData(1440, 900)]
    [InlineData(1366, 768)]
    [InlineData(768, 1024)]
    [InlineData(390, 844)]
    public async Task Accounting_VoucherManagement_ViewportQa_PassWithoutOverflowOrErrors(int width, int height)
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

        await LoginAsync(page);

        var consoleErrors = new List<string>();
        var pageErrors = new List<string>();
        var failedRequests = new List<string>();
        page.Console += (_, msg) => { if (msg.Type == "error") consoleErrors.Add(msg.Text); };
        page.PageError += (_, err) => pageErrors.Add(err);
        page.Response += (_, res) => { if (res.Status >= 500 || (res.Status >= 400 && !res.Url.Contains("favicon", StringComparison.OrdinalIgnoreCase))) failedRequests.Add($"{res.Status} {res.Url}"); };

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=vouchers", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#vchRegisterHeader", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync(".table-mms", new PageWaitForSelectorOptions { Timeout = 10000 });

        var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(overflow, $"Horizontal overflow detected on Voucher Management (legacy) at {width}x{height}");

        await page.GotoAsync($"{BaseUrl}/Voucher", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#vchRegisterHeader", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync(".table-mms", new PageWaitForSelectorOptions { Timeout = 10000 });

        var dedicatedOverflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(dedicatedOverflow, $"Horizontal overflow detected on /Voucher at {width}x{height}");

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"vouchers-{width}x{height}.png"),
            FullPage = false
        });

        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task Accounting_VoucherManagement_InteractiveFilters_ViewModal_And_ApiWork()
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

        await page.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        var uname = await page.InputValueAsync("#login-username");
        var pwd = await page.InputValueAsync("#login-password");
        await page.ClickAsync("#lg-submit");
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 15000 });

        var jwt = await page.EvaluateAsync<string>(@"async ([u, p]) => {
            const r = await fetch('/api/auth/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ username: u, password: p })
            });
            const j = await r.json();
            return j.token || '';
        }", new[] { uname, pwd });

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=vouchers", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#vchRegisterHeader", new PageWaitForSelectorOptions { Timeout = 10000 });

        // Live balance badge updates as debit/credit lines are edited
        await page.FillAsync("#v-lines-body tr:nth-child(1) .vl-dr", "250");
        await page.FillAsync("#v-lines-body tr:nth-child(2) .vl-cr", "250");
        var balText = await page.InnerTextAsync("#vch-bal-status");
        Assert.Contains("Balanced", balText, StringComparison.OrdinalIgnoreCase);

        // Filter register by type
        await page.SelectOptionAsync("#vfType", "1");
        await page.ClickAsync("#vFilterForm button[type='submit']");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        Assert.Contains("voucherType=1", page.Url, StringComparison.OrdinalIgnoreCase);

        // API endpoint returns 401 without token, 200 with JWT, and 400 for unbalanced POST
        var apiUnauth = await page.EvaluateAsync<int>("async () => (await fetch('/api/accounting/vouchers')).status");
        Assert.Equal(401, apiUnauth);

        var apiOk = await page.EvaluateAsync<int>("async (tok) => (await fetch('/api/accounting/vouchers', { headers: { Authorization: 'Bearer ' + tok } })).status", jwt);
        Assert.Equal(200, apiOk);

        var apiBadPost = await page.EvaluateAsync<int>(@"async (tok) => {
            const r = await fetch('/api/accounting/vouchers', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', Authorization: 'Bearer ' + tok },
                body: JSON.stringify({ branchId: '00000000-0000-0000-0000-000000000000', voucherType: 1, narration: 'bad', lines: [] })
            });
            return r.status;
        }", jwt);
        Assert.Equal(400, apiBadPost);
    }

    [Theory]
    [InlineData(1440, 900)]
    [InlineData(1366, 768)]
    [InlineData(768, 1024)]
    [InlineData(390, 844)]
    public async Task Accounting_IncomeExpense_ViewportQa_PassWithoutOverflowOrErrors(int width, int height)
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

        await LoginAsync(page);

        var consoleErrors = new List<string>();
        var pageErrors = new List<string>();
        var failedRequests = new List<string>();
        page.Console += (_, msg) => { if (msg.Type == "error") consoleErrors.Add(msg.Text); };
        page.PageError += (_, err) => pageErrors.Add(err);
        page.Response += (_, res) => { if (res.Status >= 500 || (res.Status >= 400 && !res.Url.Contains("favicon", StringComparison.OrdinalIgnoreCase))) failedRequests.Add($"{res.Status} {res.Url}"); };

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=income-expense", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#ieTotalIncome", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync("#ieRegisterHeader", new PageWaitForSelectorOptions { Timeout = 10000 });

        var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(overflow, $"Horizontal overflow detected on Income & Expense (legacy) at {width}x{height}");

        await page.GotoAsync($"{BaseUrl}/IncomeExpense", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#ieTotalIncome", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync("#ieNetSurplus", new PageWaitForSelectorOptions { Timeout = 10000 });
        var dedicatedOverflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(dedicatedOverflow, $"Horizontal overflow detected on /IncomeExpense at {width}x{height}");

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"income-expense-{width}x{height}.png"),
            FullPage = false
        });

        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task Accounting_IncomeExpense_InteractiveFilters_And_ApiWork()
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

        await page.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        var uname = await page.InputValueAsync("#login-username");
        var pwd = await page.InputValueAsync("#login-password");
        await page.ClickAsync("#lg-submit");
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 15000 });

        var jwt = await page.EvaluateAsync<string>(@"async ([u, p]) => {
            const r = await fetch('/api/auth/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ username: u, password: p })
            });
            const j = await r.json();
            return j.token || '';
        }", new[] { uname, pwd });

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=income-expense", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#ieFilterForm", new PageWaitForSelectorOptions { Timeout = 10000 });

        await page.SelectOptionAsync("#ieEntryType", "Income");
        await page.ClickAsync("#ieFilterForm button[type='submit']");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        Assert.Contains("entryType=Income", page.Url, StringComparison.OrdinalIgnoreCase);

        var apiUnauth = await page.EvaluateAsync<int>("async () => (await fetch('/api/accounting/income-expense')).status");
        Assert.Equal(401, apiUnauth);

        var apiOk = await page.EvaluateAsync<int>("async (tok) => (await fetch('/api/accounting/income-expense', { headers: { Authorization: 'Bearer ' + tok } })).status", jwt);
        Assert.Equal(200, apiOk);

        var apiBadPost = await page.EvaluateAsync<int>(@"async (tok) => {
            const r = await fetch('/api/accounting/income-expense', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', Authorization: 'Bearer ' + tok },
                body: JSON.stringify({ entryType: 'Income', branchId: '00000000-0000-0000-0000-000000000000', categoryAccountId: '00000000-0000-0000-0000-000000000000', cashBankAccountId: '00000000-0000-0000-0000-000000000000', amount: -5, description: 'bad' })
            });
            return r.status;
        }", jwt);
        Assert.Equal(400, apiBadPost);
    }

    [Theory]
    [InlineData(1440, 900)]
    [InlineData(1366, 768)]
    [InlineData(768, 1024)]
    [InlineData(390, 844)]
    public async Task Accounting_BankTransactions_ViewportQa_PassWithoutOverflowOrErrors(int width, int height)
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

        await LoginAsync(page);

        var consoleErrors = new List<string>();
        var pageErrors = new List<string>();
        var failedRequests = new List<string>();
        page.Console += (_, msg) => { if (msg.Type == "error") consoleErrors.Add(msg.Text); };
        page.PageError += (_, err) => pageErrors.Add(err);
        page.Response += (_, res) => { if (res.Status >= 500 || (res.Status >= 400 && !res.Url.Contains("favicon", StringComparison.OrdinalIgnoreCase))) failedRequests.Add($"{res.Status} {res.Url}"); };

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=bank", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#bkReconciliationCard", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync("#bkAccountsRow", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync("#bkHistoryHeader", new PageWaitForSelectorOptions { Timeout = 10000 });

        var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(overflow, $"Horizontal overflow detected on Bank Transactions at {width}x{height}");

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"bank-{width}x{height}.png"),
            FullPage = false
        });

        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task Accounting_BankTransactions_InteractiveTypeToggle_Filters_And_ApiWork()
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

        await page.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        var uname = await page.InputValueAsync("#login-username");
        var pwd = await page.InputValueAsync("#login-password");
        await page.ClickAsync("#lg-submit");
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 15000 });

        var jwt = await page.EvaluateAsync<string>(@"async ([u, p]) => {
            const r = await fetch('/api/auth/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ username: u, password: p })
            });
            const j = await r.json();
            return j.token || '';
        }", new[] { uname, pwd });

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=bank", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#bt-type", new PageWaitForSelectorOptions { Timeout = 10000 });

        // Destination bank selector toggles visibility when Transfer is selected
        Assert.True(await page.Locator("#bt-to-wrap").EvaluateAsync<bool>("el => el.classList.contains('d-none')"));
        await page.SelectOptionAsync("#bt-type", "Transfer");
        Assert.False(await page.Locator("#bt-to-wrap").EvaluateAsync<bool>("el => el.classList.contains('d-none')"));

        // Filter history by Deposit
        await page.SelectOptionAsync("#bkTxType", "Deposit");
        await page.ClickAsync("#bkFilterForm button[type='submit']");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        Assert.Contains("txType=Deposit", page.Url, StringComparison.OrdinalIgnoreCase);

        // API endpoint returns 401 without token, 200 with JWT, and 400 for invalid POST
        var apiUnauth = await page.EvaluateAsync<int>("async () => (await fetch('/api/accounting/bank')).status");
        Assert.Equal(401, apiUnauth);

        var apiOk = await page.EvaluateAsync<int>("async (tok) => (await fetch('/api/accounting/bank', { headers: { Authorization: 'Bearer ' + tok } })).status", jwt);
        Assert.Equal(200, apiOk);

        var apiBadPost = await page.EvaluateAsync<int>(@"async (tok) => {
            const r = await fetch('/api/accounting/bank', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', Authorization: 'Bearer ' + tok },
                body: JSON.stringify({ txType: 'Deposit', primaryBankCode: 'BNK-01', amount: -10, remarks: 'bad' })
            });
            return r.status;
        }", jwt);
        Assert.Equal(400, apiBadPost);
    }

    [Theory]
    [InlineData(1440, 900)]
    [InlineData(1366, 768)]
    [InlineData(768, 1024)]
    [InlineData(390, 844)]
    public async Task Accounting_TrialBalance_ViewportQa_PassWithoutOverflowOrErrors(int width, int height)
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

        await LoginAsync(page);

        var consoleErrors = new List<string>();
        var pageErrors = new List<string>();
        var failedRequests = new List<string>();
        page.Console += (_, msg) => { if (msg.Type == "error") consoleErrors.Add(msg.Text); };
        page.PageError += (_, err) => pageErrors.Add(err);
        page.Response += (_, res) => { if (res.Status >= 500 || (res.Status >= 400 && !res.Url.Contains("favicon", StringComparison.OrdinalIgnoreCase))) failedRequests.Add($"{res.Status} {res.Url}"); };

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=trial-balance", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#tbBalanceBanner", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync("#tbCardHeader", new PageWaitForSelectorOptions { Timeout = 10000 });

        var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(overflow, $"Horizontal overflow detected on Trial Balance (legacy) at {width}x{height}");

        await page.GotoAsync($"{BaseUrl}/TrialBalance", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#tbBalanceBanner", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync("#tbCardHeader", new PageWaitForSelectorOptions { Timeout = 10000 });

        var dedicatedOverflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(dedicatedOverflow, $"Horizontal overflow detected on /TrialBalance at {width}x{height}");

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"trial-balance-{width}x{height}.png"),
            FullPage = false
        });

        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task Accounting_TrialBalance_Filters_And_ApiWork()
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

        await page.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        var uname = await page.InputValueAsync("#login-username");
        var pwd = await page.InputValueAsync("#login-password");
        await page.ClickAsync("#lg-submit");
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 15000 });

        var jwt = await page.EvaluateAsync<string>(@"async ([u, p]) => {
            const r = await fetch('/api/auth/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ username: u, password: p })
            });
            const j = await r.json();
            return j.token || '';
        }", new[] { uname, pwd });

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=trial-balance", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#tbBalanceBanner", new PageWaitForSelectorOptions { Timeout = 10000 });
        var bannerText = await page.InnerTextAsync("#tbBalanceBanner");
        Assert.Contains("TRIAL BALANCE VERIFIED", bannerText);

        await page.CheckAsync("#tbIncludeZero");
        await page.ClickAsync("#tbFilterForm button[type='submit']");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        Assert.Contains("includeZero=true", page.Url, StringComparison.OrdinalIgnoreCase);

        var apiUnauth = await page.EvaluateAsync<int>("async () => (await fetch('/api/accounting/trial-balance')).status");
        Assert.Equal(401, apiUnauth);

        var apiOk = await page.EvaluateAsync<int>("async (tok) => (await fetch('/api/accounting/trial-balance', { headers: { Authorization: 'Bearer ' + tok } })).status", jwt);
        Assert.Equal(200, apiOk);

        var apiBadFy = await page.EvaluateAsync<int>("async (tok) => (await fetch('/api/accounting/trial-balance?fiscalYear=INVALID', { headers: { Authorization: 'Bearer ' + tok } })).status", jwt);
        Assert.Equal(400, apiBadFy);
    }

    [Theory]
    [InlineData(1440, 900)]
    [InlineData(1366, 768)]
    [InlineData(768, 1024)]
    [InlineData(390, 844)]
    public async Task Accounting_BalanceSheet_ViewportQa_PassWithoutOverflowOrErrors(int width, int height)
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

        await LoginAsync(page);

        var consoleErrors = new List<string>();
        var pageErrors = new List<string>();
        var failedRequests = new List<string>();
        page.Console += (_, msg) => { if (msg.Type == "error") consoleErrors.Add(msg.Text); };
        page.PageError += (_, err) => pageErrors.Add(err);
        page.Response += (_, res) => { if (res.Status >= 500 || (res.Status >= 400 && !res.Url.Contains("favicon", StringComparison.OrdinalIgnoreCase))) failedRequests.Add($"{res.Status} {res.Url}"); };

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=balance-sheet", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#bsBalanceBanner", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync("#bsTotalAssets", new PageWaitForSelectorOptions { Timeout = 10000 });

        var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(overflow, $"Horizontal overflow detected on Balance Sheet (legacy) at {width}x{height}");

        await page.GotoAsync($"{BaseUrl}/BalanceSheet", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#bsBalanceBanner", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync("#bsTotalAssets", new PageWaitForSelectorOptions { Timeout = 10000 });
        var unfilteredBanner = await page.InnerTextAsync("#bsBalanceBanner");
        Assert.Contains("BALANCE SHEET BALANCED: Total Assets = Total Liabilities + Equity", unfilteredBanner);

        var dedicatedOverflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(dedicatedOverflow, $"Horizontal overflow detected on /BalanceSheet at {width}x{height}");

        // Filtered state (Category = Asset) must clearly distinguish Full Ledger Status from Filtered Totals
        await page.GotoAsync($"{BaseUrl}/BalanceSheet?category=1", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#bsBalanceBanner", new PageWaitForSelectorOptions { Timeout = 10000 });
        var catBanner = await page.InnerTextAsync("#bsBalanceBanner");
        Assert.Contains("FULL LEDGER BALANCED: Total Assets = Total Liabilities + Equity (Filtered View)", catBanner);
        Assert.Contains("Filtered Assets", catBanner);
        Assert.Contains("Filtered Liab & Equity", catBanner);
        Assert.DoesNotContain("!=", catBanner);
        var catOverflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(catOverflow, $"Horizontal overflow detected on /BalanceSheet?category=1 at {width}x{height}");

        // AccountCode + Search filtered state
        await page.GotoAsync($"{BaseUrl}/BalanceSheet?accountCode=1010&search=Cash", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#bsBalanceBanner", new PageWaitForSelectorOptions { Timeout = 10000 });
        var searchBanner = await page.InnerTextAsync("#bsBalanceBanner");
        Assert.Contains("FULL LEDGER BALANCED: Total Assets = Total Liabilities + Equity (Filtered View)", searchBanner);
        Assert.Contains("Filtered Assets", searchBanner);
        Assert.DoesNotContain("!=", searchBanner);

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"balance-sheet-{width}x{height}.png"),
            FullPage = false
        });

        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task Accounting_BalanceSheet_Filters_And_ApiWork()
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

        await page.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        var uname = await page.InputValueAsync("#login-username");
        var pwd = await page.InputValueAsync("#login-password");
        await page.ClickAsync("#lg-submit");
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 15000 });

        var jwt = await page.EvaluateAsync<string>(@"async ([u, p]) => {
            const r = await fetch('/api/auth/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ username: u, password: p })
            });
            const j = await r.json();
            return j.token || '';
        }", new[] { uname, pwd });

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=balance-sheet", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#bsBalanceBanner", new PageWaitForSelectorOptions { Timeout = 10000 });
        var bannerText = await page.InnerTextAsync("#bsBalanceBanner");
        Assert.Contains("BALANCE SHEET BALANCED", bannerText);

        await page.CheckAsync("#bsIncludeZero");
        await page.ClickAsync("#bsFilterForm button[type='submit']");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        Assert.Contains("includeZero=true", page.Url, StringComparison.OrdinalIgnoreCase);

        var apiUnauth = await page.EvaluateAsync<int>("async () => (await fetch('/api/accounting/balance-sheet')).status");
        Assert.Equal(401, apiUnauth);

        var apiOk = await page.EvaluateAsync<int>("async (tok) => (await fetch('/api/accounting/balance-sheet', { headers: { Authorization: 'Bearer ' + tok } })).status", jwt);
        Assert.Equal(200, apiOk);

        var apiBadFy = await page.EvaluateAsync<int>("async (tok) => (await fetch('/api/accounting/balance-sheet?fiscalYear=INVALID', { headers: { Authorization: 'Bearer ' + tok } })).status", jwt);
        Assert.Equal(400, apiBadFy);
    }

    [Theory]
    [InlineData(1440, 900)]
    [InlineData(1366, 768)]
    [InlineData(768, 1024)]
    [InlineData(390, 844)]
    public async Task Accounting_CashFlow_ViewportQa_PassWithoutOverflowOrErrors(int width, int height)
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

        await LoginAsync(page);

        var consoleErrors = new List<string>();
        var pageErrors = new List<string>();
        var failedRequests = new List<string>();
        page.Console += (_, msg) => { if (msg.Type == "error") consoleErrors.Add(msg.Text); };
        page.PageError += (_, err) => pageErrors.Add(err);
        page.Response += (_, res) => { if (res.Status >= 500 || (res.Status >= 400 && !res.Url.Contains("favicon", StringComparison.OrdinalIgnoreCase))) failedRequests.Add($"{res.Status} {res.Url}"); };

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=cash-flow", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#cfBalanceBanner", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync("#cfClosingTotal", new PageWaitForSelectorOptions { Timeout = 10000 });

        var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(overflow, $"Horizontal overflow detected on Cash Flow at {width}x{height}");

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"cash-flow-{width}x{height}.png"),
            FullPage = false
        });

        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task Accounting_CashFlow_Filters_And_ApiWork()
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

        await page.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        var uname = await page.InputValueAsync("#login-username");
        var pwd = await page.InputValueAsync("#login-password");
        await page.ClickAsync("#lg-submit");
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 15000 });

        var jwt = await page.EvaluateAsync<string>(@"async ([u, p]) => {
            const r = await fetch('/api/auth/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ username: u, password: p })
            });
            const j = await r.json();
            return j.token || '';
        }", new[] { uname, pwd });

        await page.GotoAsync($"{BaseUrl}/AccountingMvc/Index?tab=cash-flow", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#cfBalanceBanner", new PageWaitForSelectorOptions { Timeout = 10000 });
        var bannerText = await page.InnerTextAsync("#cfBalanceBanner");
        Assert.Contains("CASH FLOW RECONCILED", bannerText);

        await page.CheckAsync("#cfIncludeZero");
        await page.ClickAsync("#cfFilterForm button[type='submit']");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        Assert.Contains("includeZero=true", page.Url, StringComparison.OrdinalIgnoreCase);

        var apiUnauth = await page.EvaluateAsync<int>("async () => (await fetch('/api/accounting/cash-flow')).status");
        Assert.Equal(401, apiUnauth);

        var apiOk = await page.EvaluateAsync<int>("async (tok) => (await fetch('/api/accounting/cash-flow', { headers: { Authorization: 'Bearer ' + tok } })).status", jwt);
        Assert.Equal(200, apiOk);

        var apiBadFy = await page.EvaluateAsync<int>("async (tok) => (await fetch('/api/accounting/cash-flow?fiscalYear=INVALID', { headers: { Authorization: 'Bearer ' + tok } })).status", jwt);
        Assert.Equal(400, apiBadFy);
    }

    [Theory]
    [InlineData(1440, 900)]
    [InlineData(1366, 768)]
    [InlineData(768, 1024)]
    [InlineData(390, 844)]
    public async Task AuditControl_ViewportQa_PassWithoutOverflowOrErrors(int width, int height)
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

        await LoginAsync(page);

        var consoleErrors = new List<string>();
        var pageErrors = new List<string>();
        var failedRequests = new List<string>();
        page.Console += (_, msg) => { if (msg.Type == "error") consoleErrors.Add(msg.Text); };
        page.PageError += (_, err) => pageErrors.Add(err);
        page.Response += (_, res) => { if (res.Status >= 500 || (res.Status >= 400 && !res.Url.Contains("favicon", StringComparison.OrdinalIgnoreCase))) failedRequests.Add($"{res.Status} {res.Url}"); };

        await page.GotoAsync($"{BaseUrl}/AuditMvc/Index", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#auditKpiRow", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.WaitForSelectorAsync("#auditMainHeader", new PageWaitForSelectorOptions { Timeout = 10000 });

        var overflow = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(overflow, $"Horizontal overflow detected on Audit Control at {width}x{height}");

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(ScreenshotDir, $"audit-control-{width}x{height}.png"),
            FullPage = false
        });

        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);
        Assert.Empty(failedRequests);
    }

    [Fact]
    public async Task AuditControl_Tabs_Filters_And_ApiWork()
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

        await page.GotoAsync($"{BaseUrl}/Account/Login", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        var uname = await page.InputValueAsync("#login-username");
        var pwd = await page.InputValueAsync("#login-password");
        await page.ClickAsync("#lg-submit");
        await page.WaitForURLAsync(url => !url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = 15000 });

        var jwt = await page.EvaluateAsync<string>(@"async ([u, p]) => {
            const r = await fetch('/api/auth/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ username: u, password: p })
            });
            const j = await r.json();
            return j.token || '';
        }", new[] { uname, pwd });

        await page.GotoAsync($"{BaseUrl}/AuditMvc/Index", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
        await page.WaitForSelectorAsync("#auditTabs", new PageWaitForSelectorOptions { Timeout = 10000 });
        await page.CheckAsync("#auSensitive");
        await page.ClickAsync("#auditFilterForm button[type='submit']");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        Assert.Contains("sensitiveOnly=true", page.Url, StringComparison.OrdinalIgnoreCase);

        var apiUnauth = await page.EvaluateAsync<int>("async () => (await fetch('/api/audit/dashboard')).status");
        Assert.Equal(401, apiUnauth);

        var apiOk = await page.EvaluateAsync<int>("async (tok) => (await fetch('/api/audit/dashboard', { headers: { Authorization: 'Bearer ' + tok } })).status", jwt);
        Assert.Equal(200, apiOk);
    }
}
