using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services.AccountsFinance;
using GctlMms.Web.Filters;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.Cashier}")]
public class AccountingMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IAccountingService _accounting;
    private readonly IPermissionService _permissions;

    public AccountingMvcController(AppDbContext db, ITenantContext tenant, IAccountingService accounting)
        : this(db, tenant, accounting, new PermissionService(db, tenant))
    {
    }

    [ActivatorUtilitiesConstructor]
    public AccountingMvcController(AppDbContext db, ITenantContext tenant, IAccountingService accounting, IPermissionService permissions)
    {
        _db = db;
        _tenant = tenant;
        _accounting = accounting;
        _permissions = permissions;
    }

    public async Task<IActionResult> Index(
        string? tab = "cashbook",
        string? code = "1010",
        Guid? branchId = null,
        VoucherType? voucherType = null,
        VoucherStatus? status = null,
        string? entryType = null,
        Guid? categoryAccountId = null,
        string? txType = null,
        string? fiscalYear = null,
        bool includeZero = false,
        DateOnly? asOfDate = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        string? search = null,
        int page = 1,
        int pageSize = 100,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Accounts & Finance";
        var activeTab = tab is "cashbook" or "ledger" or "vouchers" or "income-expense" or "bank" or "trial-balance" or "balance-sheet" or "cash-flow"
            ? tab
            : "cashbook";
        ViewBag.ActiveTab = activeTab;

        if (activeTab == "cashbook")
        {
            if (!await _permissions.HasPermissionAsync("accounting.cashbook", PermissionOperation.View, ct))
                return Forbid();

            var cbResult = await _accounting.GetCashBookAsync(
                new CashBookFilterRequest(branchId, fromDate, toDate, search, page, pageSize), ct);
            if (!cbResult.Success && cbResult.StatusCode == 403)
                return Forbid();

            ViewBag.CashBookVm = new CashBookPageViewModel { CashBook = cbResult };
            ViewBag.AccountBalances = new Dictionary<Guid, AccountSumDto>();
            ViewBag.SelectedAccount = null;
            ViewBag.LedgerEntries = new List<LedgerEntryRow>();
            ViewBag.Branches = new List<Branch>();
            ViewBag.Vouchers = new List<Voucher>();
            ViewBag.OrgName = cbResult.OrgName;
            return View("~/Views/Accounting/Index.cshtml", new List<ChartOfAccount>());
        }

        if (activeTab == "ledger")
        {
            if (!await _permissions.HasPermissionAsync("accounting.ledger", PermissionOperation.View, ct))
                return Forbid();

            var glResult = await _accounting.GetGeneralLedgerAsync(
                new GeneralLedgerFilterRequest(code, branchId, fromDate, toDate, search, page, pageSize), ct);
            if (!glResult.Success && glResult.StatusCode == 403)
                return Forbid();

            var canManageCoa = (User is not null
                    ? (User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Accountant))
                    : (_tenant.UserRole is AppRoles.Admin or AppRoles.Accountant))
                && await _permissions.HasPermissionAsync("accounting.ledger", PermissionOperation.Add, ct);
            ViewBag.GeneralLedgerVm = new GeneralLedgerPageViewModel
            {
                GeneralLedger = glResult,
                CanManageCoa = canManageCoa
            };
            ViewBag.AccountBalances = new Dictionary<Guid, AccountSumDto>();
            ViewBag.SelectedAccount = null;
            ViewBag.LedgerEntries = new List<LedgerEntryRow>();
            ViewBag.Branches = new List<Branch>();
            ViewBag.Vouchers = new List<Voucher>();
            ViewBag.OrgName = glResult.OrgName;
            return View("~/Views/Accounting/Index.cshtml", new List<ChartOfAccount>());
        }

        if (activeTab == "vouchers")
        {
            var canViewRole = User is not null
                ? (User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Manager) || User.IsInRole(AppRoles.Accountant))
                : (_tenant.UserRole is AppRoles.Admin or AppRoles.Manager or AppRoles.Accountant);
            if (!canViewRole)
                return Forbid();

            if (!await _permissions.HasPermissionAsync("accounting.vouchers", PermissionOperation.View, ct))
                return Forbid();

            var vPageSize = pageSize == 100 ? 25 : pageSize;
            var vResult = await _accounting.GetVouchersAsync(
                new VoucherFilterRequest(branchId, voucherType, status, fromDate, toDate, search, page, vPageSize), ct);
            if (!vResult.Success && vResult.StatusCode == 403)
                return Forbid();

            var hasMutationRole = User is not null
                ? (User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Accountant))
                : (_tenant.UserRole is AppRoles.Admin or AppRoles.Accountant);
            var canAdd = hasMutationRole && await _permissions.HasPermissionAsync("accounting.vouchers", PermissionOperation.Add, ct);
            var canEdit = hasMutationRole && await _permissions.HasPermissionAsync("accounting.vouchers", PermissionOperation.Edit, ct);
            var canPost = canAdd || canEdit;
            var canReverse = canEdit;
            ViewBag.VoucherVm = new VoucherManagementPageViewModel
            {
                Register = vResult,
                CanPost = canPost,
                CanReverse = canReverse,
                CurrentActor = _tenant.UserName ?? "system"
            };
            ViewBag.AccountBalances = new Dictionary<Guid, AccountSumDto>();
            ViewBag.SelectedAccount = null;
            ViewBag.LedgerEntries = new List<LedgerEntryRow>();
            ViewBag.Branches = new List<Branch>();
            ViewBag.Vouchers = new List<Voucher>();
            ViewBag.OrgName = vResult.OrgName;
            return View("~/Views/Accounting/Index.cshtml", new List<ChartOfAccount>());
        }

        if (activeTab == "income-expense")
        {
            if (!await _permissions.HasPermissionAsync("accounting.income-expense", PermissionOperation.View, ct))
                return Forbid();

            var iePageSize = pageSize == 100 ? 25 : pageSize;
            var ieResult = await _accounting.GetIncomeExpenseAsync(
                new IncomeExpenseFilterRequest(branchId, entryType, categoryAccountId, fromDate, toDate, search, page, iePageSize), ct);
            if (!ieResult.Success && ieResult.StatusCode == 403)
                return Forbid();

            var canAddIe = await _permissions.HasPermissionAsync("accounting.income-expense", PermissionOperation.Add, ct);
            var canRevVoucher = await _permissions.HasPermissionAsync("accounting.vouchers", PermissionOperation.Delete, ct);

            ViewBag.IncomeExpenseVm = new IncomeExpensePageViewModel
            {
                Data = ieResult,
                CanPost = canAddIe && (User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Accountant) || User.IsInRole(AppRoles.Cashier)),
                CanReverse = canRevVoucher && (User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Accountant)),
                CurrentActor = _tenant.UserName ?? "system"
            };
            ViewBag.AccountBalances = new Dictionary<Guid, AccountSumDto>();
            ViewBag.SelectedAccount = null;
            ViewBag.LedgerEntries = new List<LedgerEntryRow>();
            ViewBag.Branches = new List<Branch>();
            ViewBag.Vouchers = new List<Voucher>();
            ViewBag.OrgName = ieResult.OrgName;
            return View("~/Views/Accounting/Index.cshtml", new List<ChartOfAccount>());
        }

        if (activeTab == "bank")
        {
            var bkPageSize = pageSize == 100 ? 25 : pageSize;
            var bkResult = await _accounting.GetBankTransactionsAsync(
                new BankTransactionFilterRequest(branchId, txType, fromDate, toDate, search, page, bkPageSize), ct);
            if (!bkResult.Success && bkResult.StatusCode == 403)
                return Forbid();

            ViewBag.BankVm = new BankTransactionsPageViewModel
            {
                Data = bkResult,
                CanPost = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Accountant) || User.IsInRole(AppRoles.Cashier),
                CanReverse = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Accountant),
                CanManageBankAccounts = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Accountant),
                CurrentActor = _tenant.UserName ?? "system"
            };
            ViewBag.AccountBalances = new Dictionary<Guid, AccountSumDto>();
            ViewBag.SelectedAccount = null;
            ViewBag.LedgerEntries = new List<LedgerEntryRow>();
            ViewBag.Branches = new List<Branch>();
            ViewBag.Vouchers = new List<Voucher>();
            ViewBag.OrgName = bkResult.OrgName;
            return View("~/Views/Accounting/Index.cshtml", new List<ChartOfAccount>());
        }

        if (activeTab == "trial-balance")
        {
            if (!await _permissions.HasPermissionAsync("accounting.trial-balance", PermissionOperation.View, ct))
                return Forbid();

            var tbResult = await _accounting.GetTrialBalanceAsync(
                new TrialBalanceFilterRequest(branchId, fiscalYear, fromDate, toDate, includeZero), ct);
            if (!tbResult.Success && tbResult.StatusCode == 403)
                return Forbid();

            ViewBag.TrialBalanceVm = new TrialBalancePageViewModel { Data = tbResult };
            ViewBag.AccountBalances = new Dictionary<Guid, AccountSumDto>();
            ViewBag.SelectedAccount = null;
            ViewBag.LedgerEntries = new List<LedgerEntryRow>();
            ViewBag.Branches = new List<Branch>();
            ViewBag.Vouchers = new List<Voucher>();
            ViewBag.OrgName = tbResult.OrgName;
            return View("~/Views/Accounting/Index.cshtml", new List<ChartOfAccount>());
        }

        if (activeTab == "balance-sheet")
        {
            if (!await _permissions.HasPermissionAsync("accounting.balance-sheet", PermissionOperation.View, ct))
                return Forbid();

            var bsResult = await _accounting.GetBalanceSheetAsync(
                new BalanceSheetFilterRequest(branchId, fiscalYear, asOfDate, includeZero), ct);
            if (!bsResult.Success && bsResult.StatusCode == 403)
                return Forbid();

            ViewBag.BalanceSheetVm = new BalanceSheetPageViewModel { Data = bsResult };
            ViewBag.AccountBalances = new Dictionary<Guid, AccountSumDto>();
            ViewBag.SelectedAccount = null;
            ViewBag.LedgerEntries = new List<LedgerEntryRow>();
            ViewBag.Branches = new List<Branch>();
            ViewBag.Vouchers = new List<Voucher>();
            ViewBag.OrgName = bsResult.OrgName;
            return View("~/Views/Accounting/Index.cshtml", new List<ChartOfAccount>());
        }

        if (activeTab == "cash-flow")
        {
            var cfResult = await _accounting.GetCashFlowAsync(
                new CashFlowFilterRequest(branchId, fiscalYear, fromDate, toDate, includeZero), ct);
            if (!cfResult.Success && cfResult.StatusCode == 403)
                return Forbid();

            ViewBag.CashFlowVm = new CashFlowPageViewModel { Data = cfResult };
            ViewBag.AccountBalances = new Dictionary<Guid, AccountSumDto>();
            ViewBag.SelectedAccount = null;
            ViewBag.LedgerEntries = new List<LedgerEntryRow>();
            ViewBag.Branches = new List<Branch>();
            ViewBag.Vouchers = new List<Voucher>();
            ViewBag.OrgName = cfResult.OrgName;
            return View("~/Views/Accounting/Index.cshtml", new List<ChartOfAccount>());
        }

        var coa = await _db.ChartOfAccounts.AsNoTracking().OrderBy(c => c.AccountCode).ToListAsync();
        var rawSums = await _db.VoucherLines.AsNoTracking()
            .Where(l => l.Voucher != null && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed))
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId, x => new AccountSumDto(x.Dr, x.Cr));

        var balances = new Dictionary<Guid, AccountSumDto>();
        foreach (var a in coa)
        {
            rawSums.TryGetValue(a.Id, out var s);
            balances[a.Id] = s ?? new AccountSumDto(0m, 0m);
        }
        ViewBag.AccountBalances = balances;

        var targetCode = activeTab == "cashbook" ? "1010" : (activeTab == "bank" ? "1020" : (string.IsNullOrWhiteSpace(code) ? "1010" : code.Trim()));
        var selectedAcc = coa.FirstOrDefault(a => a.AccountCode == targetCode) ?? coa.FirstOrDefault();
        ViewBag.SelectedAccount = selectedAcc;

        var entries = selectedAcc is null
            ? new List<LedgerEntryRow>()
            : await _db.VoucherLines.AsNoTracking()
                .Include(l => l.Voucher!).ThenInclude(v => v.Branch)
                .Where(l => l.AccountId == selectedAcc.Id && l.Voucher != null && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed))
                .OrderBy(l => l.Voucher!.PostingDate).ThenBy(l => l.CreatedAtUtc)
                .Select(l => new LedgerEntryRow(
                    l.Voucher!.PostingDate,
                    l.Voucher.VoucherNo,
                    l.Voucher.Branch != null ? l.Voucher.Branch.NameEn : "-",
                    string.IsNullOrWhiteSpace(l.Memo) ? l.Voucher.Narration : l.Memo,
                    l.Debit,
                    l.Credit))
                .ToListAsync();
        ViewBag.LedgerEntries = entries;

        var activeBranches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync();
        ViewBag.Branches = activeBranches;
        ViewBag.Vouchers = await _db.Vouchers.AsNoTracking()
            .Include(v => v.Branch)
            .Include(v => v.Lines).ThenInclude(l => l.Account)
            .OrderByDescending(v => v.PostingDate).ThenByDescending(v => v.CreatedAtUtc)
            .Take(50)
            .ToListAsync();

        var tenant = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == _tenant.TenantId);
        ViewBag.OrgName = tenant?.NameEn ?? "Surma Microcredit Management System";

        return View("~/Views/Accounting/Index.cshtml", coa);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.Add)]
    public async Task<IActionResult> PostVoucher(
        Guid branchId,
        VoucherType voucherType,
        DateOnly? postingDate,
        string narration,
        string? referenceNo,
        List<Guid> accountIds,
        List<decimal> debits,
        List<decimal> credits,
        List<string?>? memos,
        CancellationToken ct = default)
    {
        var lines = new List<VoucherLineInput>();
        if (accountIds is not null)
        {
            for (int i = 0; i < accountIds.Count; i++)
            {
                var dr = debits is not null && i < debits.Count ? debits[i] : 0m;
                var cr = credits is not null && i < credits.Count ? credits[i] : 0m;
                var memo = memos is not null && i < memos.Count ? memos[i] : null;
                lines.Add(new VoucherLineInput(accountIds[i], dr, cr, memo));
            }
        }

        var result = await _accounting.PostVoucherAsync(
            new CreateVoucherRequest(branchId, voucherType, postingDate, narration, referenceNo, lines), ct);

        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index), new { tab = "vouchers" });
        }

        TempData["Success"] = $"Voucher {result.VoucherNo} posted successfully (৳ {result.TotalDebit:N2})!";
        return RedirectToAction(nameof(Index), new { tab = "vouchers" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    public async Task<IActionResult> SaveDraftVoucher(
        Guid? draftId,
        Guid branchId,
        VoucherType voucherType,
        DateOnly? postingDate,
        string narration,
        string? referenceNo,
        List<Guid> accountIds,
        List<decimal> debits,
        List<decimal> credits,
        List<string?>? memos,
        CancellationToken ct = default)
    {
        var isUpdate = draftId.HasValue && draftId.Value != Guid.Empty;
        var requiredOp = isUpdate ? PermissionOperation.Edit : PermissionOperation.Add;
        if (!await _permissions.HasPermissionAsync("accounting.vouchers", requiredOp, ct))
            return Forbid();

        var lines = new List<VoucherLineInput>();
        if (accountIds is not null)
        {
            for (int i = 0; i < accountIds.Count; i++)
            {
                var dr = debits is not null && i < debits.Count ? debits[i] : 0m;
                var cr = credits is not null && i < credits.Count ? credits[i] : 0m;
                var memo = memos is not null && i < memos.Count ? memos[i] : null;
                lines.Add(new VoucherLineInput(accountIds[i], dr, cr, memo));
            }
        }

        var req = new CreateVoucherRequest(branchId, voucherType, postingDate, narration, referenceNo, lines);
        var result = draftId.HasValue && draftId.Value != Guid.Empty
            ? await _accounting.UpdateDraftVoucherAsync(draftId.Value, req, ct)
            : await _accounting.SaveDraftVoucherAsync(req, ct);

        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index), new { tab = "vouchers" });
        }

        TempData["Success"] = $"Draft voucher {result.VoucherNo} saved (৳ {result.TotalDebit:N2}).";
        return RedirectToAction(nameof(Index), new { tab = "vouchers" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.Edit)]
    public async Task<IActionResult> PostDraftVoucher(Guid id, CancellationToken ct = default)
    {
        var result = await _accounting.PostDraftVoucherAsync(id, ct);
        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index), new { tab = "vouchers" });
        }

        TempData["Success"] = $"Draft voucher posted as {result.VoucherNo} (৳ {result.TotalDebit:N2})!";
        return RedirectToAction(nameof(Index), new { tab = "vouchers" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.Add)]
    public async Task<IActionResult> PostSimpleVoucher(Guid branchId, VoucherType voucherType, Guid debitAccountId, Guid creditAccountId, decimal amount, string narration, CancellationToken ct = default)
    {
        if (debitAccountId == creditAccountId)
        {
            TempData["Error"] = "Select distinct Debit & Credit accounts.";
            return RedirectToAction(nameof(Index), new { tab = "vouchers" });
        }

        var lines = new List<VoucherLineInput>
        {
            new(debitAccountId, amount, 0m, narration),
            new(creditAccountId, 0m, amount, narration)
        };

        var result = await _accounting.PostVoucherAsync(
            new CreateVoucherRequest(branchId, voucherType, null, narration, null, lines), ct);

        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index), new { tab = "vouchers" });
        }

        TempData["Success"] = $"Voucher {result.VoucherNo} posted (৳ {result.TotalDebit:N2}).";
        return RedirectToAction(nameof(Index), new { tab = "vouchers" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.Edit)]
    public async Task<IActionResult> ReverseVoucher(Guid id, string reason, CancellationToken ct = default)
    {
        var result = await _accounting.ReverseVoucherAsync(id, new ReverseVoucherRequest(reason), ct);
        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index), new { tab = "vouchers" });
        }

        TempData["Success"] = $"Voucher {result.VoucherNo} reversed via {result.ReversingVoucherNo}.";
        return RedirectToAction(nameof(Index), new { tab = "vouchers" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    [RequirePermission("accounting.ledger", PermissionOperation.Add)]
    public async Task<IActionResult> CreateCoaAccount(string accountCode, string nameEn, AccountCategory category, CancellationToken ct = default)
    {
        var result = await _accounting.CreateCoaAccountAsync(new CreateCoaRequest(accountCode, nameEn, nameEn, category), ct);
        if (!result.Success)
        {
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index), new { tab = "ledger", code = result.AccountCode });
        }

        TempData["Success"] = $"Ledger account {result.AccountCode} ({result.NameEn}) created.";
        return RedirectToAction(nameof(Index), new { tab = "ledger", code = result.AccountCode });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission("accounting.income-expense", PermissionOperation.Add)]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> PostIncomeOrExpense(
        string entryType,
        Guid branchId,
        Guid categoryAccountId,
        Guid cashBankAccountId,
        decimal amount,
        string description,
        DateOnly? postingDate,
        string? referenceNo,
        bool saveAsDraft = false,
        CancellationToken ct = default)
    {
        var result = await _accounting.PostIncomeExpenseAsync(
            new PostIncomeExpenseRequest(entryType, branchId, categoryAccountId, cashBankAccountId, amount, description, postingDate, referenceNo, saveAsDraft),
            ct);

        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index), new { tab = "income-expense" });
        }

        var isIncome = string.Equals(entryType, "Income", StringComparison.OrdinalIgnoreCase);
        TempData["Success"] = saveAsDraft
            ? $"{(isIncome ? "Income" : "Expense")} draft saved ({result.VoucherNo}: ৳ {result.TotalDebit:N2})."
            : $"{(isIncome ? "Income" : "Expense")} recorded ({result.VoucherNo}: ৳ {result.TotalDebit:N2}).";
        return RedirectToAction(nameof(Index), new { tab = "income-expense" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> PostBankTransaction(
        string txType,
        string primaryBankCode,
        string? destBankCode,
        decimal amount,
        DateOnly? txDate,
        string remarks,
        string? referenceNo,
        bool saveAsDraft = false,
        CancellationToken ct = default)
    {
        var result = await _accounting.PostBankTransactionAsync(
            new PostBankTransactionRequest(txType, primaryBankCode, destBankCode, amount, txDate, remarks, referenceNo, saveAsDraft),
            ct);

        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index), new { tab = "bank" });
        }

        TempData["Success"] = saveAsDraft
            ? $"Bank transaction draft saved ({result.VoucherNo}: ৳ {result.TotalDebit:N2})."
            : $"Bank transaction posted ({result.VoucherNo}: ৳ {result.TotalDebit:N2}).";
        return RedirectToAction(nameof(Index), new { tab = "bank" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    public async Task<IActionResult> CreateBankAccount(
        Guid branchId,
        string bankName,
        string accountNo,
        string branchSub,
        bool isVerified = false,
        CancellationToken ct = default)
    {
        var result = await _accounting.CreateBankAccountAsync(
            new CreateBankAccountRequest(branchId, bankName, accountNo, branchSub, isVerified),
            ct);

        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index), new { tab = "bank" });
        }

        TempData["Success"] = isVerified
            ? $"Bank account registered and verified ({result.Code})."
            : $"Bank account registered as Pending Verification ({result.Code}).";
        return RedirectToAction(nameof(Index), new { tab = "bank" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    public async Task<IActionResult> VerifyBankAccount(Guid bankAccountId, CancellationToken ct = default)
    {
        var result = await _accounting.VerifyBankAccountAsync(bankAccountId, ct);
        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index), new { tab = "bank" });
        }

        TempData["Success"] = $"Bank account verified ({result.Code}) and enabled for financial posting.";
        return RedirectToAction(nameof(Index), new { tab = "bank" });
    }

    public async Task<IActionResult> Statements()
    {
        ViewData["Title"] = "Financial Statements (Trial Balance, Balance Sheet & Cash Book)";
        var accounts = await _db.ChartOfAccounts.AsNoTracking().OrderBy(a => a.AccountCode).ToListAsync();
        var sums = await _db.VoucherLines.AsNoTracking()
            .Where(l => l.Voucher != null && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed))
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId);

        ViewBag.AccountSums = sums;
        var cashAcc = accounts.FirstOrDefault(a => a.AccountCode == "1010");
        ViewBag.CashLines = cashAcc is null
            ? new List<VoucherLine>()
            : await _db.VoucherLines.AsNoTracking()
                .Include(l => l.Voucher)
                .Where(l => l.AccountId == cashAcc.Id && l.Voucher != null && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed))
                .OrderBy(l => l.Voucher!.PostingDate).ThenBy(l => l.CreatedAtUtc)
                .ToListAsync();

        return View("~/Views/Accounting/Statements.cshtml", accounts);
    }
}

public record AccountSumDto(decimal Dr, decimal Cr);
public record LedgerEntryRow(DateOnly Date, string VoucherNo, string BranchName, string Narration, decimal Debit, decimal Credit);
