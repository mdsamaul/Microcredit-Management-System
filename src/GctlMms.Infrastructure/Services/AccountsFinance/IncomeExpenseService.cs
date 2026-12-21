using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Application.DTOs.AccountsFinance;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services.AccountsFinance;

public class IncomeExpenseService : IIncomeExpenseService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IVoucherService _voucherService;

    public IncomeExpenseService(AppDbContext db, ITenantContext tenant, IVoucherService voucherService)
    {
        _db = db;
        _tenant = tenant;
        _voucherService = voucherService;
    }

    private bool IsHeadOfficeRole =>
        _tenant.UserRole is AppRoles.Admin or AppRoles.Accountant;

    private bool IsBranchLocked =>
        !IsHeadOfficeRole && _tenant.BranchId.HasValue && _tenant.BranchId.Value != Guid.Empty;

    private bool CanAccessBranch(Guid branchId) =>
        !IsBranchLocked || _tenant.BranchId == branchId;

    private static decimal R2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public async Task<IncomeExpenseResultDto> GetIncomeExpenseAsync(IncomeExpenseFilterRequest filter, CancellationToken ct = default)
    {
        var mod = await GetModuleIncomeExpenseInternalAsync(new IncomeExpenseQueryRequest(
            BranchId: filter.BranchId,
            FiscalYear: "ALL",
            AccountingMonth: null,
            FromDate: filter.FromDate,
            ToDate: filter.ToDate,
            EntryType: filter.EntryType,
            CategoryAccountId: filter.CategoryAccountId,
            Search: filter.Search,
            IncludeZeroBalances: false,
            ComparePreviousYear: false,
            Page: filter.Page,
            PageSize: filter.PageSize), exportAll: false, ct);

        return mod.Core;
    }

    public Task<IncomeExpenseModuleResultDto> GetModuleIncomeExpenseAsync(IncomeExpenseQueryRequest request, CancellationToken ct = default) =>
        GetModuleIncomeExpenseInternalAsync(request, exportAll: false, ct);

    public Task<IncomeExpenseModuleResultDto> GetModuleIncomeExpenseExportAsync(IncomeExpenseQueryRequest request, CancellationToken ct = default) =>
        GetModuleIncomeExpenseInternalAsync(request, exportAll: true, ct);

    private async Task<IncomeExpenseModuleResultDto> GetModuleIncomeExpenseInternalAsync(
        IncomeExpenseQueryRequest request,
        bool exportAll,
        CancellationToken ct)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = exportAll ? int.MaxValue : Math.Clamp(request.PageSize, 1, 200);
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        var entryTypeFilter = string.IsNullOrWhiteSpace(request.EntryType) ? null : request.EntryType.Trim();

        var tenant = await _db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == _tenant.TenantId, ct);
        var orgName = tenant?.NameEn ?? "Surma Microcredit Management System";
        var tenantFiscalYear = tenant?.FiscalYear ?? "FY 2026-27";

        var branchesQuery = _db.Branches.AsNoTracking()
            .Where(b => b.TenantId == _tenant.TenantId && b.IsActive);
        if (IsBranchLocked)
            branchesQuery = branchesQuery.Where(b => b.Id == _tenant.BranchId!.Value);

        var branches = await branchesQuery
            .OrderBy(b => b.BranchCode)
            .Select(b => new CashBookBranchOptionDto(b.Id, b.BranchCode, b.NameEn))
            .ToListAsync(ct);

        var distinctDates = await _db.Vouchers.AsNoTracking()
            .Where(v => v.TenantId == _tenant.TenantId
                && !v.IsYearEndClosing
                && (v.Status == VoucherStatus.Posted || v.Status == VoucherStatus.Reversed))
            .Select(v => v.PostingDate)
            .Distinct()
            .ToListAsync(ct);

        var fySet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (TryParseFiscalYear(tenantFiscalYear, out _, out _))
            fySet.Add(tenantFiscalYear.Trim());
        foreach (var d in distinctDates)
        {
            var startYr = d.Month >= 7 ? d.Year : d.Year - 1;
            fySet.Add($"FY {startYr}-{(startYr + 1) % 100:D2}");
        }
        var fyOptions = fySet.OrderByDescending(x => x).ToList();

        var rawFy = string.IsNullOrWhiteSpace(request.FiscalYear) ? null : request.FiscalYear.Trim();
        var selectedFy = rawFy ?? (request.FromDate.HasValue || request.ToDate.HasValue ? "ALL" : tenantFiscalYear);

        var allCoa = await _db.ChartOfAccounts.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId)
            .OrderBy(c => c.AccountCode)
            .ToListAsync(ct);

        var activeIncomeAccounts = allCoa
            .Where(c => c.IsActive && c.Category == AccountCategory.Income)
            .Select(c => new GeneralLedgerAccountSummaryDto(c.Id, c.AccountCode, c.NameEn, c.NameBn, c.Category, false, c.IsSystemAccount, c.IsActive, 0m))
            .ToList();

        var activeExpenseAccounts = allCoa
            .Where(c => c.IsActive && c.Category == AccountCategory.Expense)
            .Select(c => new GeneralLedgerAccountSummaryDto(c.Id, c.AccountCode, c.NameEn, c.NameBn, c.Category, true, c.IsSystemAccount, c.IsActive, 0m))
            .ToList();

        GeneralLedgerAccountSummaryDto? configuredCashAcc = null;
        if (!string.IsNullOrWhiteSpace(tenant?.CashGlAccountCode))
        {
            var cashCode = tenant.CashGlAccountCode.Trim();
            var cashCoa = allCoa.FirstOrDefault(c => c.IsActive && c.Category == AccountCategory.Asset && string.Equals(c.AccountCode, cashCode, StringComparison.OrdinalIgnoreCase));
            if (cashCoa is not null)
                configuredCashAcc = new GeneralLedgerAccountSummaryDto(cashCoa.Id, cashCoa.AccountCode, cashCoa.NameEn, cashCoa.NameBn, cashCoa.Category, true, cashCoa.IsSystemAccount, cashCoa.IsActive, 0m);
        }

        var bankQuery = _db.BankAccounts.AsNoTracking()
            .Where(b => b.TenantId == _tenant.TenantId && b.IsActive && b.IsVerified);
        if (IsBranchLocked)
            bankQuery = bankQuery.Where(b => b.BranchId == _tenant.BranchId!.Value);

        var rawBanks = await bankQuery
            .OrderBy(b => b.Code)
            .ToListAsync(ct);

        var coaById = allCoa.ToDictionary(c => c.Id);
        var bankOptions = new List<IncomeExpenseBankOptionDto>();
        foreach (var b in rawBanks)
        {
            if (coaById.TryGetValue(b.ChartOfAccountId, out var bankCoa) && bankCoa.IsActive && bankCoa.Category == AccountCategory.Asset)
            {
                bankOptions.Add(new IncomeExpenseBankOptionDto(
                    b.Id, b.Code, b.BankName, b.AccountNo, b.BranchId,
                    bankCoa.Id, bankCoa.AccountCode, bankCoa.NameEn));
            }
        }

        var cashBankAccounts = new List<GeneralLedgerAccountSummaryDto>();
        if (configuredCashAcc is not null)
            cashBankAccounts.Add(configuredCashAcc);
        foreach (var bo in bankOptions)
        {
            if (!cashBankAccounts.Any(x => x.Id == bo.ChartOfAccountId) && coaById.TryGetValue(bo.ChartOfAccountId, out var bc))
                cashBankAccounts.Add(new GeneralLedgerAccountSummaryDto(bc.Id, bc.AccountCode, bc.NameEn, bc.NameBn, bc.Category, true, bc.IsSystemAccount, bc.IsActive, 0m));
        }

        IncomeExpenseModuleResultDto Fail(int statusCode, string error, Guid? selectedBranchId = null, DateOnly? effFrom = null, DateOnly? effTo = null)
        {
            var core = new IncomeExpenseResultDto(
                Success: false,
                Error: error,
                StatusCode: statusCode,
                OrgName: orgName,
                SelectedBranchId: selectedBranchId,
                SelectedEntryType: entryTypeFilter,
                SelectedCategoryAccountId: request.CategoryAccountId,
                FromDate: effFrom ?? request.FromDate,
                ToDate: effTo ?? request.ToDate,
                Search: search,
                IsBranchLocked: IsBranchLocked,
                TotalIncome: 0m,
                TotalExpense: 0m,
                NetSurplus: 0m,
                TotalCount: 0,
                Page: page,
                PageSize: exportAll ? 0 : pageSize,
                TotalPages: 0,
                IncomeCategories: new List<IncomeExpenseCategoryRowDto>(),
                ExpenseCategories: new List<IncomeExpenseCategoryRowDto>(),
                Transactions: new List<IncomeExpenseTxRowDto>(),
                IncomeAccounts: activeIncomeAccounts,
                ExpenseAccounts: activeExpenseAccounts,
                CashBankAccounts: cashBankAccounts,
                Branches: branches);

            return new IncomeExpenseModuleResultDto(
                core, selectedFy, fyOptions, request.AccountingMonth,
                request.IncludeZeroBalances, request.ComparePreviousYear,
                configuredCashAcc, bankOptions,
                new List<IncomeExpenseCategoryDetailDto>(),
                new List<IncomeExpenseCategoryDetailDto>(),
                new List<IncomeExpenseRegisterRowDto>(),
                null);
        }

        DateOnly? fyStart = null, fyEnd = null;
        if (!string.Equals(selectedFy, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryParseFiscalYear(selectedFy, out var s, out var e))
                return Fail(400, "Fiscal year must be in 'FY YYYY-YY' format (e.g., FY 2026-27) or 'ALL'.");
            fyStart = s;
            fyEnd = e;
        }

        DateOnly? periodStart = null, periodEnd = null;
        if (request.AccountingMonth.HasValue)
        {
            var m = request.AccountingMonth.Value;
            if (m < 1 || m > 12)
                return Fail(400, "Accounting period month must be between 1 and 12.");

            var refFyStart = fyStart ?? (TryParseFiscalYear(tenantFiscalYear, out var ts, out _) ? ts : new DateOnly(DateTime.UtcNow.Year, 7, 1));
            var year = m >= 7 ? refFyStart.Year : refFyStart.Year + 1;
            periodStart = new DateOnly(year, m, 1);
            periodEnd = new DateOnly(year, m, DateTime.DaysInMonth(year, m));
        }

        var effectiveFrom = request.FromDate ?? periodStart ?? fyStart;
        var effectiveTo = request.ToDate ?? periodEnd ?? fyEnd;

        if (effectiveFrom.HasValue && effectiveTo.HasValue && effectiveFrom.Value > effectiveTo.Value)
            return Fail(400, "From Date cannot be later than To Date.", effFrom: effectiveFrom, effTo: effectiveTo);

        Guid? effectiveBranchId;
        if (IsBranchLocked)
        {
            if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty && !CanAccessBranch(request.BranchId.Value))
                return Fail(403, "You are not authorized to access accounting data for another branch.", _tenant.BranchId, effectiveFrom, effectiveTo);
            effectiveBranchId = _tenant.BranchId!.Value;
        }
        else if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty)
        {
            var branchExists = await _db.Branches.AsNoTracking()
                .AnyAsync(b => b.TenantId == _tenant.TenantId && b.Id == request.BranchId.Value, ct);
            if (!branchExists)
                return Fail(400, "Selected branch was not found.", effFrom: effectiveFrom, effTo: effectiveTo);
            effectiveBranchId = request.BranchId.Value;
        }
        else
        {
            effectiveBranchId = null;
        }

        if (entryTypeFilter is not null &&
            !entryTypeFilter.Equals("Income", StringComparison.OrdinalIgnoreCase) &&
            !entryTypeFilter.Equals("Expense", StringComparison.OrdinalIgnoreCase))
        {
            return Fail(400, "Entry type filter must be Income or Expense.", effectiveBranchId, effectiveFrom, effectiveTo);
        }

        var authorizedBranchIds = branches.Select(b => b.Id).ToList();

        var baseLinesQ = _db.VoucherLines.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId
                && l.Voucher != null
                && l.Voucher.TenantId == _tenant.TenantId
                && !l.Voucher.IsYearEndClosing
                && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed)
                && l.Account != null
                && (l.Account.Category == AccountCategory.Income || l.Account.Category == AccountCategory.Expense));

        if (effectiveBranchId.HasValue)
            baseLinesQ = baseLinesQ.Where(l => l.Voucher!.BranchId == effectiveBranchId.Value);
        else
            baseLinesQ = baseLinesQ.Where(l => authorizedBranchIds.Contains(l.Voucher!.BranchId));

        var curLinesQ = baseLinesQ;
        if (effectiveFrom.HasValue)
            curLinesQ = curLinesQ.Where(l => l.Voucher!.PostingDate >= effectiveFrom.Value);
        if (effectiveTo.HasValue)
            curLinesQ = curLinesQ.Where(l => l.Voucher!.PostingDate <= effectiveTo.Value);

        var curRaw = await curLinesQ
            .Select(l => new { l.AccountId, l.VoucherId, l.Debit, l.Credit })
            .ToListAsync(ct);

        var curSums = curRaw
            .GroupBy(x => x.AccountId)
            .ToDictionary(
                g => g.Key,
                g => (
                    Dr: R2(g.Sum(x => x.Debit)),
                    Cr: R2(g.Sum(x => x.Credit)),
                    TxCount: g.Select(x => x.VoucherId).Distinct().Count()));

        DateOnly? prevFrom = null, prevTo = null;
        Dictionary<Guid, (decimal Dr, decimal Cr)>? prevSums = null;
        if (request.ComparePreviousYear && effectiveFrom.HasValue && effectiveTo.HasValue)
        {
            prevFrom = effectiveFrom.Value.AddYears(-1);
            prevTo = effectiveTo.Value.AddYears(-1);
            var prevRaw = await baseLinesQ
                .Where(l => l.Voucher!.PostingDate >= prevFrom.Value && l.Voucher!.PostingDate <= prevTo.Value)
                .GroupBy(l => l.AccountId)
                .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
                .ToDictionaryAsync(x => x.AccountId, x => (Dr: R2(x.Dr), Cr: R2(x.Cr)), ct);
            prevSums = prevRaw;
        }

        var includeIncomeSection = entryTypeFilter is null || entryTypeFilter.Equals("Income", StringComparison.OrdinalIgnoreCase);
        var includeExpenseSection = entryTypeFilter is null || entryTypeFilter.Equals("Expense", StringComparison.OrdinalIgnoreCase);

        var incomeBreakdown = new List<IncomeExpenseCategoryDetailDto>();
        var expenseBreakdown = new List<IncomeExpenseCategoryDetailDto>();
        var incomeCategories = new List<IncomeExpenseCategoryRowDto>();
        var expenseCategories = new List<IncomeExpenseCategoryRowDto>();

        decimal totalIncome = 0m, totalExpense = 0m;
        decimal prevTotalIncome = 0m, prevTotalExpense = 0m;

        foreach (var a in allCoa)
        {
            if (a.Category != AccountCategory.Income && a.Category != AccountCategory.Expense)
                continue;

            if (request.CategoryAccountId.HasValue && request.CategoryAccountId.Value != Guid.Empty && a.Id != request.CategoryAccountId.Value)
                continue;

            var hasCur = curSums.TryGetValue(a.Id, out var cs);
            var dr = hasCur ? cs.Dr : 0m;
            var cr = hasCur ? cs.Cr : 0m;
            var txCount = hasCur ? cs.TxCount : 0;
            var hasCurActivity = dr != 0m || cr != 0m || txCount > 0;

            decimal? prevAmt = null;
            var hasPrevActivity = false;
            if (prevSums is not null)
            {
                var hasPrev = prevSums.TryGetValue(a.Id, out var ps);
                var pDr = hasPrev ? ps.Dr : 0m;
                var pCr = hasPrev ? ps.Cr : 0m;
                hasPrevActivity = pDr != 0m || pCr != 0m;
                prevAmt = a.Category == AccountCategory.Income ? R2(pCr - pDr) : R2(pDr - pCr);
            }

            if (!a.IsActive && !hasCurActivity && !hasPrevActivity)
                continue;

            if (a.Category == AccountCategory.Income && includeIncomeSection)
            {
                var amt = R2(cr - dr);
                totalIncome = R2(totalIncome + amt);
                if (prevAmt.HasValue) prevTotalIncome = R2(prevTotalIncome + prevAmt.Value);

                if (request.IncludeZeroBalances || amt != 0m || hasCurActivity || hasPrevActivity)
                {
                    incomeCategories.Add(new IncomeExpenseCategoryRowDto(a.Id, a.AccountCode, a.NameEn, amt));
                    incomeBreakdown.Add(BuildCategoryDetail(a, amt, prevAmt, txCount));
                }
            }
            else if (a.Category == AccountCategory.Expense && includeExpenseSection)
            {
                var amt = R2(dr - cr);
                totalExpense = R2(totalExpense + amt);
                if (prevAmt.HasValue) prevTotalExpense = R2(prevTotalExpense + prevAmt.Value);

                if (request.IncludeZeroBalances || amt != 0m || hasCurActivity || hasPrevActivity)
                {
                    expenseCategories.Add(new IncomeExpenseCategoryRowDto(a.Id, a.AccountCode, a.NameEn, amt));
                    expenseBreakdown.Add(BuildCategoryDetail(a, amt, prevAmt, txCount));
                }
            }
        }

        var netSurplus = R2(totalIncome - totalExpense);
        IncomeExpenseComparativeTotalsDto? compTotals = null;
        if (prevFrom.HasValue && prevTo.HasValue)
        {
            compTotals = new IncomeExpenseComparativeTotalsDto(
                prevFrom.Value,
                prevTo.Value,
                prevTotalIncome,
                prevTotalExpense,
                R2(prevTotalIncome - prevTotalExpense));
        }

        var txQuery = _db.Vouchers.AsNoTracking()
            .Where(v => v.TenantId == _tenant.TenantId
                && !v.IsYearEndClosing
                && (v.Status == VoucherStatus.Posted || v.Status == VoucherStatus.Reversed)
                && v.Lines.Any(l => l.Account != null && (l.Account.Category == AccountCategory.Income || l.Account.Category == AccountCategory.Expense)));

        if (effectiveBranchId.HasValue)
            txQuery = txQuery.Where(v => v.BranchId == effectiveBranchId.Value);
        else
            txQuery = txQuery.Where(v => authorizedBranchIds.Contains(v.BranchId));

        if (effectiveFrom.HasValue)
            txQuery = txQuery.Where(v => v.PostingDate >= effectiveFrom.Value);
        if (effectiveTo.HasValue)
            txQuery = txQuery.Where(v => v.PostingDate <= effectiveTo.Value);

        if (entryTypeFilter is not null)
        {
            var cat = entryTypeFilter.Equals("Income", StringComparison.OrdinalIgnoreCase)
                ? AccountCategory.Income
                : AccountCategory.Expense;
            txQuery = txQuery.Where(v => v.Lines.Any(l => l.Account != null && l.Account.Category == cat));
        }

        if (request.CategoryAccountId.HasValue && request.CategoryAccountId.Value != Guid.Empty)
            txQuery = txQuery.Where(v => v.Lines.Any(l => l.AccountId == request.CategoryAccountId.Value));

        if (search is not null)
        {
            txQuery = txQuery.Where(v =>
                v.VoucherNo.Contains(search)
                || (v.ReferenceNo != null && v.ReferenceNo.Contains(search))
                || v.Narration.Contains(search)
                || v.PostedBy.Contains(search)
                || v.Lines.Any(l => l.Account != null && (l.Account.AccountCode.Contains(search) || l.Account.NameEn.Contains(search))));
        }

        var totalCount = await txQuery.CountAsync(ct);
        var totalPages = exportAll
            ? (totalCount == 0 ? 0 : 1)
            : (totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize));
        if (!exportAll && totalPages > 0 && page > totalPages)
            page = totalPages;

        var orderedTx = txQuery
            .Include(v => v.Branch)
            .Include(v => v.Lines).ThenInclude(l => l.Account)
            .OrderByDescending(v => v.PostingDate)
            .ThenByDescending(v => v.CreatedAtUtc)
            .ThenByDescending(v => v.VoucherNo);

        var rawVouchers = exportAll
            ? await orderedTx.ToListAsync(ct)
            : await orderedTx.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var transactions = new List<IncomeExpenseTxRowDto>(rawVouchers.Count);
        var register = new List<IncomeExpenseRegisterRowDto>(rawVouchers.Count);

        foreach (var v in rawVouchers)
        {
            var ieLines = v.Lines
                .Where(l => l.Account is not null && (l.Account.Category == AccountCategory.Income || l.Account.Category == AccountCategory.Expense))
                .ToList();
            var counterLines = v.Lines
                .Where(l => l.Account is not null && l.Account.Category != AccountCategory.Income && l.Account.Category != AccountCategory.Expense)
                .ToList();

            var incImpact = R2(ieLines.Where(l => l.Account!.Category == AccountCategory.Income).Sum(l => l.Credit - l.Debit));
            var expImpact = R2(ieLines.Where(l => l.Account!.Category == AccountCategory.Expense).Sum(l => l.Debit - l.Credit));
            var hasInc = ieLines.Any(l => l.Account!.Category == AccountCategory.Income);
            var hasExp = ieLines.Any(l => l.Account!.Category == AccountCategory.Expense);
            var rowEntryType = hasInc && hasExp ? "Mixed" : (hasInc ? "Income" : "Expense");
            var netAmt = rowEntryType switch
            {
                "Income" => incImpact,
                "Expense" => expImpact,
                _ => R2(incImpact - expImpact)
            };

            var catCodes = string.Join(", ", ieLines.Select(l => l.Account!.AccountCode).Distinct());
            var catSummary = string.Join(", ", ieLines.Select(l => $"{l.Account!.AccountCode} — {l.Account.NameEn}").Distinct());
            var srcSummary = counterLines.Count > 0
                ? string.Join(", ", counterLines.Select(l => $"{l.Account!.AccountCode} — {l.Account.NameEn}").Distinct())
                : "-";

            transactions.Add(new IncomeExpenseTxRowDto(
                v.Id,
                v.VoucherNo,
                v.PostingDate,
                rowEntryType,
                v.BranchId,
                v.Branch?.BranchCode ?? "-",
                v.Branch?.NameEn ?? "-",
                string.IsNullOrWhiteSpace(catCodes) ? "-" : catCodes,
                string.IsNullOrWhiteSpace(catSummary) ? "-" : catSummary,
                srcSummary,
                v.Narration,
                v.ReferenceNo,
                netAmt,
                v.Status.ToString(),
                v.PostedBy,
                v.ReversedVoucherId));

            var regLines = v.Lines
                .Where(l => l.Account is not null)
                .Select(l => new IncomeExpenseRegisterLineDto(
                    l.AccountId,
                    l.Account!.AccountCode,
                    l.Account.NameEn,
                    l.Account.Category.ToString(),
                    R2(l.Debit),
                    R2(l.Credit)))
                .ToList();

            register.Add(new IncomeExpenseRegisterRowDto(
                v.Id,
                v.VoucherNo,
                v.PostingDate,
                v.VoucherType.ToString(),
                rowEntryType,
                v.BranchId,
                v.Branch?.BranchCode ?? "-",
                v.Branch?.NameEn ?? "-",
                string.IsNullOrWhiteSpace(catSummary) ? "-" : catSummary,
                srcSummary,
                v.Narration,
                v.ReferenceNo,
                R2(v.TotalDebit),
                R2(v.TotalCredit),
                netAmt,
                v.Status.ToString(),
                v.PostedBy,
                v.ReversedVoucherId,
                regLines));
        }

        var coreResult = new IncomeExpenseResultDto(
            Success: true,
            Error: null,
            StatusCode: 200,
            OrgName: orgName,
            SelectedBranchId: effectiveBranchId,
            SelectedEntryType: entryTypeFilter,
            SelectedCategoryAccountId: request.CategoryAccountId,
            FromDate: effectiveFrom,
            ToDate: effectiveTo,
            Search: search,
            IsBranchLocked: IsBranchLocked,
            TotalIncome: totalIncome,
            TotalExpense: totalExpense,
            NetSurplus: netSurplus,
            TotalCount: totalCount,
            Page: page,
            PageSize: exportAll ? totalCount : pageSize,
            TotalPages: totalPages,
            IncomeCategories: incomeCategories,
            ExpenseCategories: expenseCategories,
            Transactions: transactions,
            IncomeAccounts: activeIncomeAccounts,
            ExpenseAccounts: activeExpenseAccounts,
            CashBankAccounts: cashBankAccounts,
            Branches: branches);

        return new IncomeExpenseModuleResultDto(
            coreResult,
            selectedFy,
            fyOptions,
            request.AccountingMonth,
            request.IncludeZeroBalances,
            request.ComparePreviousYear,
            configuredCashAcc,
            bankOptions,
            incomeBreakdown,
            expenseBreakdown,
            register,
            compTotals);
    }

    public async Task<VoucherOperationResultDto> PostIncomeExpenseAsync(PostIncomeExpenseRequest request, CancellationToken ct = default)
    {
        if (request.CashBankAccountId == Guid.Empty)
            return new VoucherOperationResultDto(false, "Cash or Bank account is required.", 400);

        var tenant = await _db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == _tenant.TenantId, ct);

        ChartOfAccount? cashCoa = null;
        if (!string.IsNullOrWhiteSpace(tenant?.CashGlAccountCode))
        {
            var code = tenant.CashGlAccountCode.Trim();
            cashCoa = await _db.ChartOfAccounts.AsNoTracking()
                .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.AccountCode == code && c.IsActive && c.Category == AccountCategory.Asset, ct);
        }

        if (cashCoa is not null && request.CashBankAccountId == cashCoa.Id)
        {
            return await RecordModuleEntryAsync(new RecordIncomeExpenseRequest(
                request.EntryType, request.BranchId, request.CategoryAccountId,
                "Cash", null, request.Amount, request.Description,
                request.PostingDate, request.ReferenceNo, request.SaveAsDraft), ct);
        }

        var matchingBank = await _db.BankAccounts.AsNoTracking()
            .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId
                && b.ChartOfAccountId == request.CashBankAccountId
                && b.BranchId == request.BranchId
                && b.IsActive
                && b.IsVerified, ct);

        if (matchingBank is null)
        {
            matchingBank = await _db.BankAccounts.AsNoTracking()
                .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId
                    && b.ChartOfAccountId == request.CashBankAccountId
                    && b.IsActive
                    && b.IsVerified, ct);
        }

        if (matchingBank is not null)
        {
            return await RecordModuleEntryAsync(new RecordIncomeExpenseRequest(
                request.EntryType, request.BranchId, request.CategoryAccountId,
                "Bank", matchingBank.Id, request.Amount, request.Description,
                request.PostingDate, request.ReferenceNo, request.SaveAsDraft), ct);
        }

        return new VoucherOperationResultDto(false, "Selected Cash/Bank account is not configured as the tenant's Cash GL account or an active, verified Bank Account.", 400);
    }

    public async Task<VoucherOperationResultDto> RecordModuleEntryAsync(RecordIncomeExpenseRequest request, CancellationToken ct = default)
    {
        var typeNorm = (request.EntryType ?? string.Empty).Trim();
        var isIncome = typeNorm.Equals("Income", StringComparison.OrdinalIgnoreCase);
        var isExpense = typeNorm.Equals("Expense", StringComparison.OrdinalIgnoreCase);
        if (!isIncome && !isExpense)
            return new VoucherOperationResultDto(false, "Entry type must be Income or Expense.", 400);

        if (request.Amount <= 0m)
            return new VoucherOperationResultDto(false, "Amount must be greater than zero.", 400);

        var amt = R2(request.Amount);
        if (amt <= 0m)
            return new VoucherOperationResultDto(false, "Amount must be greater than zero.", 400);

        if (request.BranchId == Guid.Empty)
            return new VoucherOperationResultDto(false, "Branch is required.", 400);

        if (!CanAccessBranch(request.BranchId))
            return new VoucherOperationResultDto(false, "You are not authorized to record income or expense for another branch.", 403);

        var branchExists = await _db.Branches.AsNoTracking()
            .AnyAsync(b => b.TenantId == _tenant.TenantId && b.Id == request.BranchId && b.IsActive, ct);
        if (!branchExists)
            return new VoucherOperationResultDto(false, "Selected branch was not found or is inactive.", 400);

        var desc = (request.Description ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(desc) || desc.Length > 500)
            return new VoucherOperationResultDto(false, "Description is required (max 500 characters).", 400);

        var expectedCategory = isIncome ? AccountCategory.Income : AccountCategory.Expense;
        var catAcc = await _db.ChartOfAccounts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.Id == request.CategoryAccountId && c.IsActive, ct);
        if (catAcc is null || catAcc.Category != expectedCategory)
            return new VoucherOperationResultDto(false, $"Selected {(isIncome ? "Income" : "Expense")} category account is invalid or inactive.", 400);

        var sourceNorm = (request.PaymentSource ?? string.Empty).Trim();
        ChartOfAccount? sourceCoa;

        if (sourceNorm.Equals("Cash", StringComparison.OrdinalIgnoreCase))
        {
            var tenant = await _db.Tenants.AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == _tenant.TenantId, ct);
            if (tenant is null || string.IsNullOrWhiteSpace(tenant.CashGlAccountCode))
                return new VoucherOperationResultDto(false, "Accounting configuration incomplete: Tenant Cash GL account is not configured.", 400);

            var cashCode = tenant.CashGlAccountCode.Trim();
            sourceCoa = await _db.ChartOfAccounts.AsNoTracking()
                .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.AccountCode == cashCode, ct);

            if (sourceCoa is null || !sourceCoa.IsActive || sourceCoa.Category != AccountCategory.Asset)
                return new VoucherOperationResultDto(false, $"Configured Cash GL account '{cashCode}' is missing, inactive, or not an Asset account.", 400);
        }
        else if (sourceNorm.Equals("Bank", StringComparison.OrdinalIgnoreCase))
        {
            if (!request.BankAccountId.HasValue || request.BankAccountId.Value == Guid.Empty)
                return new VoucherOperationResultDto(false, "Bank account selection is required when Payment Source is Bank.", 400);

            var bank = await _db.BankAccounts.AsNoTracking()
                .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId && b.Id == request.BankAccountId.Value, ct);
            if (bank is null)
                return new VoucherOperationResultDto(false, "Selected bank account was not found.", 400);

            if (!CanAccessBranch(bank.BranchId))
                return new VoucherOperationResultDto(false, "You are not authorized to use a bank account from another branch.", 403);

            if (!bank.IsActive)
                return new VoucherOperationResultDto(false, "Selected bank account is inactive.", 400);

            if (!bank.IsVerified)
                return new VoucherOperationResultDto(false, "Selected bank account is not verified.", 400);

            sourceCoa = await _db.ChartOfAccounts.AsNoTracking()
                .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.Id == bank.ChartOfAccountId, ct);

            if (sourceCoa is null || !sourceCoa.IsActive || sourceCoa.Category != AccountCategory.Asset)
                return new VoucherOperationResultDto(false, $"Bank account '{bank.Code}' is mapped to a missing, inactive, or non-Asset GL account.", 400);
        }
        else
        {
            return new VoucherOperationResultDto(false, "Payment source must be Cash or Bank.", 400);
        }

        var voucherType = isIncome ? VoucherType.RV : VoucherType.PV;
        var drId = isIncome ? sourceCoa.Id : catAcc.Id;
        var crId = isIncome ? catAcc.Id : sourceCoa.Id;

        var voucherReq = new CreateVoucherRequest(
            request.BranchId,
            voucherType,
            request.PostingDate,
            desc,
            request.ReferenceNo,
            new List<VoucherLineInput>
            {
                new(drId, amt, 0m, desc),
                new(crId, 0m, amt, desc)
            });

        return request.SaveAsDraft
            ? await _voucherService.SaveDraftVoucherAsync(voucherReq, ct)
            : await _voucherService.PostVoucherAsync(voucherReq, ct);
    }

    private static IncomeExpenseCategoryDetailDto BuildCategoryDetail(
        ChartOfAccount a,
        decimal amt,
        decimal? prevAmt,
        int txCount)
    {
        decimal? absChange = prevAmt.HasValue ? R2(amt - prevAmt.Value) : null;
        decimal? pctChange = prevAmt.HasValue && prevAmt.Value != 0m
            ? R2(((amt - prevAmt.Value) / Math.Abs(prevAmt.Value)) * 100m)
            : null;

        return new IncomeExpenseCategoryDetailDto(
            a.Id,
            a.AccountCode,
            a.NameEn,
            a.NameBn,
            a.Category.ToString(),
            a.IsActive,
            amt,
            prevAmt,
            absChange,
            pctChange,
            txCount);
    }

    private static bool TryParseFiscalYear(string fy, out DateOnly start, out DateOnly end)
    {
        start = default;
        end = default;
        if (string.IsNullOrWhiteSpace(fy))
            return false;

        var trimmed = fy.Trim();
        if (trimmed.StartsWith("FY", StringComparison.OrdinalIgnoreCase))
            trimmed = trimmed[2..].Trim();

        var parts = trimmed.Split('-', StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !int.TryParse(parts[0], out var y1) || !int.TryParse(parts[1], out var y2Short))
            return false;
        if (y1 < 2000 || y1 > 2100 || y2Short != (y1 + 1) % 100)
            return false;

        start = new DateOnly(y1, 7, 1);
        end = new DateOnly(y1 + 1, 6, 30);
        return true;
    }
}
