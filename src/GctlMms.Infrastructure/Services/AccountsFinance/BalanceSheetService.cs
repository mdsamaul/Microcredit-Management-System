using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Application.DTOs.AccountsFinance;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services.AccountsFinance;

public class BalanceSheetService : IBalanceSheetService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public BalanceSheetService(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    private bool IsHeadOfficeRole =>
        _tenant.UserRole is AppRoles.Admin or AppRoles.Accountant;

    private bool IsBranchLocked =>
        !IsHeadOfficeRole && _tenant.BranchId.HasValue && _tenant.BranchId.Value != Guid.Empty;

    private bool CanAccessBranch(Guid branchId) =>
        !IsBranchLocked || _tenant.BranchId == branchId;

    private static decimal R2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public async Task<BalanceSheetResultDto> GetBalanceSheetAsync(BalanceSheetFilterRequest filter, CancellationToken ct = default)
    {
        var mod = await GetModuleBalanceSheetInternalAsync(new BalanceSheetQueryRequest(
            BranchId: filter.BranchId,
            FiscalYear: filter.FiscalYear,
            AccountingMonth: null,
            AsOfDate: filter.AsOfDate,
            ComparePreviousYear: false,
            CompareAsOfDate: null,
            AccountCode: null,
            AccountName: null,
            Category: null,
            IncludeZeroBalances: filter.IncludeZeroBalances,
            Search: null), ct);

        return mod.Core;
    }

    public Task<BalanceSheetModuleResultDto> GetModuleBalanceSheetAsync(BalanceSheetQueryRequest request, CancellationToken ct = default) =>
        GetModuleBalanceSheetInternalAsync(request, ct);

    public Task<BalanceSheetModuleResultDto> GetModuleBalanceSheetExportAsync(BalanceSheetQueryRequest request, CancellationToken ct = default) =>
        GetModuleBalanceSheetInternalAsync(request, ct);

    private async Task<BalanceSheetModuleResultDto> GetModuleBalanceSheetInternalAsync(
        BalanceSheetQueryRequest request,
        CancellationToken ct)
    {
        var codeFilter = string.IsNullOrWhiteSpace(request.AccountCode) ? null : request.AccountCode.Trim();
        var nameFilter = string.IsNullOrWhiteSpace(request.AccountName) ? null : request.AccountName.Trim();
        var searchFilter = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();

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
            .Where(v => v.TenantId == _tenant.TenantId && (v.Status == VoucherStatus.Posted || v.Status == VoucherStatus.Reversed))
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
        var selectedFy = rawFy ?? (request.AsOfDate.HasValue ? "ALL" : tenantFiscalYear);

        BalanceSheetModuleResultDto Fail(
            int statusCode,
            string error,
            Guid? selectedBranchId = null,
            DateOnly? effectiveAsOf = null)
        {
            var core = new BalanceSheetResultDto(
                Success: false,
                Error: error,
                StatusCode: statusCode,
                OrgName: orgName,
                TenantFiscalYear: tenantFiscalYear,
                SelectedFiscalYear: selectedFy,
                FiscalYearOptions: fyOptions,
                SelectedBranchId: selectedBranchId,
                AsOfDate: effectiveAsOf ?? request.AsOfDate,
                IncludeZeroBalances: request.IncludeZeroBalances,
                IsBranchLocked: IsBranchLocked,
                Assets: new List<BalanceSheetAccountRowDto>(),
                Liabilities: new List<BalanceSheetAccountRowDto>(),
                Equity: new List<BalanceSheetAccountRowDto>(),
                TotalAssets: 0m,
                TotalLiabilities: 0m,
                TotalEquityBase: 0m,
                TotalIncome: 0m,
                TotalExpense: 0m,
                NetSurplus: 0m,
                TotalEquity: 0m,
                TotalLiabilitiesAndEquity: 0m,
                IsBalanced: false,
                ImbalanceAmount: 0m,
                Branches: branches);

            return new BalanceSheetModuleResultDto(
                core,
                request.AccountingMonth,
                request.ComparePreviousYear,
                request.CompareAsOfDate,
                codeFilter,
                nameFilter,
                request.Category,
                searchFilter,
                FullLedgerIsBalanced: false,
                FullLedgerImbalanceAmount: 0m,
                ComparativeAssets: new List<BalanceSheetComparativeRowDto>(),
                ComparativeLiabilities: new List<BalanceSheetComparativeRowDto>(),
                ComparativeEquity: new List<BalanceSheetComparativeRowDto>(),
                ComparativeTotals: null);
        }

        DateOnly? fyStart = null, fyEnd = null;
        if (!string.Equals(selectedFy, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryParseFiscalYear(selectedFy, out var s, out var e))
                return Fail(400, "Fiscal year must be in 'FY YYYY-YY' format (e.g., FY 2026-27) or 'ALL'.");
            fyStart = s;
            fyEnd = e;
        }

        DateOnly? periodEnd = null;
        if (request.AccountingMonth.HasValue)
        {
            var m = request.AccountingMonth.Value;
            if (m < 1 || m > 12)
                return Fail(400, "Accounting period month must be between 1 and 12.");

            var refFyStart = fyStart ?? (TryParseFiscalYear(tenantFiscalYear, out var ts, out _) ? ts : new DateOnly(DateTime.UtcNow.Year, 7, 1));
            var year = m >= 7 ? refFyStart.Year : refFyStart.Year + 1;
            periodEnd = new DateOnly(year, m, DateTime.DaysInMonth(year, m));
        }

        var effectiveAsOfDate = request.AsOfDate ?? periodEnd ?? fyEnd;
        if (effectiveAsOfDate.HasValue && fyStart.HasValue && fyEnd.HasValue
            && (effectiveAsOfDate.Value < fyStart.Value || effectiveAsOfDate.Value > fyEnd.Value))
        {
            return Fail(400, $"As-of Date ({effectiveAsOfDate.Value:yyyy-MM-dd}) must fall within {selectedFy} ({fyStart.Value:yyyy-MM-dd} to {fyEnd.Value:yyyy-MM-dd}).", effectiveAsOf: effectiveAsOfDate);
        }

        DateOnly? effectiveCompareDate = null;
        if (request.ComparePreviousYear || request.CompareAsOfDate.HasValue)
        {
            var baseDate = effectiveAsOfDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
            effectiveCompareDate = request.CompareAsOfDate ?? baseDate.AddYears(-1);
            if (effectiveAsOfDate.HasValue && effectiveCompareDate.Value > effectiveAsOfDate.Value)
                return Fail(400, "Comparative date cannot be later than As-of Date.", effectiveAsOf: effectiveAsOfDate);
        }

        Guid? effectiveBranchId;
        if (IsBranchLocked)
        {
            if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty && !CanAccessBranch(request.BranchId.Value))
                return Fail(403, "You are not authorized to access accounting data for another branch.", _tenant.BranchId, effectiveAsOfDate);
            effectiveBranchId = _tenant.BranchId!.Value;
        }
        else if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty)
        {
            var branchExists = await _db.Branches.AsNoTracking()
                .AnyAsync(b => b.TenantId == _tenant.TenantId && b.Id == request.BranchId.Value, ct);
            if (!branchExists)
                return Fail(400, "Selected branch was not found.", effectiveAsOf: effectiveAsOfDate);
            effectiveBranchId = request.BranchId.Value;
        }
        else
        {
            effectiveBranchId = null;
        }

        var authorizedBranchIds = branches.Select(b => b.Id).ToList();

        var accounts = await _db.ChartOfAccounts.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId)
            .OrderBy(c => c.AccountCode)
            .ToListAsync(ct);

        if (!accounts.Any(a => a.IsActive))
            return Fail(400, "Accounting configuration incomplete: no active Chart of Accounts found.", effectiveBranchId, effectiveAsOfDate);

        var baseLines = _db.VoucherLines.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId
                && l.Voucher != null
                && l.Voucher.TenantId == _tenant.TenantId
                && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed));

        if (effectiveBranchId.HasValue)
            baseLines = baseLines.Where(l => l.Voucher!.BranchId == effectiveBranchId.Value);
        else
            baseLines = baseLines.Where(l => authorizedBranchIds.Contains(l.Voucher!.BranchId));

        var curLines = effectiveAsOfDate.HasValue
            ? baseLines.Where(l => l.Voucher!.PostingDate <= effectiveAsOfDate.Value)
            : baseLines;

        var curSums = await curLines
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId, x => (Dr: R2(x.Dr), Cr: R2(x.Cr)), ct);

        Dictionary<Guid, (decimal Dr, decimal Cr)>? prevSums = null;
        if (effectiveCompareDate.HasValue)
        {
            prevSums = await baseLines
                .Where(l => l.Voucher!.PostingDate <= effectiveCompareDate.Value)
                .GroupBy(l => l.AccountId)
                .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
                .ToDictionaryAsync(x => x.AccountId, x => (Dr: R2(x.Dr), Cr: R2(x.Cr)), ct);
        }

        var assets = new List<BalanceSheetAccountRowDto>();
        var liabilities = new List<BalanceSheetAccountRowDto>();
        var equity = new List<BalanceSheetAccountRowDto>();
        var compAssets = new List<BalanceSheetComparativeRowDto>();
        var compLiabilities = new List<BalanceSheetComparativeRowDto>();
        var compEquity = new List<BalanceSheetComparativeRowDto>();

        decimal fullAssets = 0m, fullLiab = 0m, fullEqBase = 0m, fullIncome = 0m, fullExpense = 0m;
        decimal filtAssets = 0m, filtLiab = 0m, filtEqBase = 0m, filtIncome = 0m, filtExpense = 0m;
        decimal prevAssets = 0m, prevLiab = 0m, prevEqBase = 0m, prevIncome = 0m, prevExpense = 0m;

        foreach (var a in accounts)
        {
            var hasCur = curSums.TryGetValue(a.Id, out var cs);
            var dr = hasCur ? cs.Dr : 0m;
            var cr = hasCur ? cs.Cr : 0m;
            var hasActivity = dr != 0m || cr != 0m;

            decimal pDr = 0m, pCr = 0m;
            if (prevSums is not null && prevSums.TryGetValue(a.Id, out var ps))
            {
                pDr = ps.Dr;
                pCr = ps.Cr;
            }
            var hasAnyActivity = hasActivity || pDr != 0m || pCr != 0m;

            if (!Enum.IsDefined(typeof(AccountCategory), a.Category))
            {
                if (a.IsActive || hasAnyActivity)
                    return Fail(400, $"Accounting configuration incomplete: account '{a.AccountCode}' has an invalid classification.", effectiveBranchId, effectiveAsOfDate);
                continue;
            }

            if (!a.IsActive && !hasAnyActivity)
                continue;

            var matchesFilter = MatchesFilter(a, request.Category, codeFilter, nameFilter, searchFilter);

            switch (a.Category)
            {
                case AccountCategory.Asset:
                {
                    var bal = R2(dr - cr);
                    var pBal = prevSums is not null ? R2(pDr - pCr) : (decimal?)null;
                    fullAssets = R2(fullAssets + bal);
                    if (pBal.HasValue) prevAssets = R2(prevAssets + pBal.Value);

                    if (matchesFilter)
                    {
                        filtAssets = R2(filtAssets + bal);
                        if (request.IncludeZeroBalances || bal != 0m || hasAnyActivity)
                        {
                            assets.Add(new BalanceSheetAccountRowDto(a.Id, a.AccountCode, a.NameEn, a.NameBn, a.Category.ToString(), bal));
                            compAssets.Add(BuildCompRow(a, bal, pBal));
                        }
                    }
                    break;
                }
                case AccountCategory.Liability:
                {
                    var bal = R2(cr - dr);
                    var pBal = prevSums is not null ? R2(pCr - pDr) : (decimal?)null;
                    fullLiab = R2(fullLiab + bal);
                    if (pBal.HasValue) prevLiab = R2(prevLiab + pBal.Value);

                    if (matchesFilter)
                    {
                        filtLiab = R2(filtLiab + bal);
                        if (request.IncludeZeroBalances || bal != 0m || hasAnyActivity)
                        {
                            liabilities.Add(new BalanceSheetAccountRowDto(a.Id, a.AccountCode, a.NameEn, a.NameBn, a.Category.ToString(), bal));
                            compLiabilities.Add(BuildCompRow(a, bal, pBal));
                        }
                    }
                    break;
                }
                case AccountCategory.Equity:
                {
                    var bal = R2(cr - dr);
                    var pBal = prevSums is not null ? R2(pCr - pDr) : (decimal?)null;
                    fullEqBase = R2(fullEqBase + bal);
                    if (pBal.HasValue) prevEqBase = R2(prevEqBase + pBal.Value);

                    if (matchesFilter)
                    {
                        filtEqBase = R2(filtEqBase + bal);
                        if (request.IncludeZeroBalances || bal != 0m || hasAnyActivity)
                        {
                            equity.Add(new BalanceSheetAccountRowDto(a.Id, a.AccountCode, a.NameEn, a.NameBn, a.Category.ToString(), bal));
                            compEquity.Add(BuildCompRow(a, bal, pBal));
                        }
                    }
                    break;
                }
                case AccountCategory.Income:
                {
                    var bal = R2(cr - dr);
                    var pBal = prevSums is not null ? R2(pCr - pDr) : 0m;
                    fullIncome = R2(fullIncome + bal);
                    if (prevSums is not null) prevIncome = R2(prevIncome + pBal);
                    if (matchesFilter) filtIncome = R2(filtIncome + bal);
                    break;
                }
                case AccountCategory.Expense:
                {
                    var bal = R2(dr - cr);
                    var pBal = prevSums is not null ? R2(pDr - pCr) : 0m;
                    fullExpense = R2(fullExpense + bal);
                    if (prevSums is not null) prevExpense = R2(prevExpense + pBal);
                    if (matchesFilter) filtExpense = R2(filtExpense + bal);
                    break;
                }
            }
        }

        var filtNetSurplus = R2(filtIncome - filtExpense);
        var filtTotalEquity = R2(filtEqBase + filtNetSurplus);
        var filtTotalLiabAndEq = R2(filtLiab + filtTotalEquity);
        var filtImbalance = R2(Math.Abs(filtAssets - filtTotalLiabAndEq));
        var filtIsBalanced = filtAssets == filtTotalLiabAndEq;

        var fullNetSurplus = R2(fullIncome - fullExpense);
        var fullTotalEquity = R2(fullEqBase + fullNetSurplus);
        var fullTotalLiabAndEq = R2(fullLiab + fullTotalEquity);
        var fullImbalance = R2(Math.Abs(fullAssets - fullTotalLiabAndEq));
        var fullIsBalanced = fullAssets == fullTotalLiabAndEq;

        BalanceSheetComparativeTotalsDto? compTotals = null;
        if (effectiveCompareDate.HasValue)
        {
            var prevSurplus = R2(prevIncome - prevExpense);
            var prevEq = R2(prevEqBase + prevSurplus);
            compTotals = new BalanceSheetComparativeTotalsDto(
                effectiveCompareDate.Value,
                prevAssets,
                prevLiab,
                prevEqBase,
                prevIncome,
                prevExpense,
                prevSurplus,
                prevEq,
                R2(prevLiab + prevEq));
        }

        var coreResult = new BalanceSheetResultDto(
            Success: true,
            Error: null,
            StatusCode: 200,
            OrgName: orgName,
            TenantFiscalYear: tenantFiscalYear,
            SelectedFiscalYear: selectedFy,
            FiscalYearOptions: fyOptions,
            SelectedBranchId: effectiveBranchId,
            AsOfDate: effectiveAsOfDate,
            IncludeZeroBalances: request.IncludeZeroBalances,
            IsBranchLocked: IsBranchLocked,
            Assets: assets,
            Liabilities: liabilities,
            Equity: equity,
            TotalAssets: filtAssets,
            TotalLiabilities: filtLiab,
            TotalEquityBase: filtEqBase,
            TotalIncome: filtIncome,
            TotalExpense: filtExpense,
            NetSurplus: filtNetSurplus,
            TotalEquity: filtTotalEquity,
            TotalLiabilitiesAndEquity: filtTotalLiabAndEq,
            IsBalanced: filtIsBalanced,
            ImbalanceAmount: filtImbalance,
            Branches: branches);

        return new BalanceSheetModuleResultDto(
            coreResult,
            request.AccountingMonth,
            effectiveCompareDate.HasValue,
            effectiveCompareDate,
            codeFilter,
            nameFilter,
            request.Category,
            searchFilter,
            FullLedgerIsBalanced: fullIsBalanced,
            FullLedgerImbalanceAmount: fullImbalance,
            ComparativeAssets: compAssets,
            ComparativeLiabilities: compLiabilities,
            ComparativeEquity: compEquity,
            ComparativeTotals: compTotals);
    }

    private static bool MatchesFilter(
        ChartOfAccount a,
        AccountCategory? category,
        string? codeFilter,
        string? nameFilter,
        string? searchFilter)
    {
        if (category.HasValue && a.Category != category.Value)
            return false;
        if (codeFilter is not null && !a.AccountCode.Contains(codeFilter, StringComparison.OrdinalIgnoreCase))
            return false;
        if (nameFilter is not null
            && !a.NameEn.Contains(nameFilter, StringComparison.OrdinalIgnoreCase)
            && !a.NameBn.Contains(nameFilter, StringComparison.OrdinalIgnoreCase))
            return false;
        if (searchFilter is not null
            && !a.AccountCode.Contains(searchFilter, StringComparison.OrdinalIgnoreCase)
            && !a.NameEn.Contains(searchFilter, StringComparison.OrdinalIgnoreCase)
            && !a.NameBn.Contains(searchFilter, StringComparison.OrdinalIgnoreCase)
            && !a.Category.ToString().Contains(searchFilter, StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }

    private static BalanceSheetComparativeRowDto BuildCompRow(ChartOfAccount a, decimal cur, decimal? prev)
    {
        decimal? absChange = prev.HasValue ? R2(cur - prev.Value) : null;
        decimal? pctChange = prev.HasValue && prev.Value != 0m
            ? R2(((cur - prev.Value) / Math.Abs(prev.Value)) * 100m)
            : null;
        return new BalanceSheetComparativeRowDto(a.Id, a.AccountCode, a.NameEn, a.NameBn, a.Category.ToString(), cur, prev, absChange, pctChange);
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
