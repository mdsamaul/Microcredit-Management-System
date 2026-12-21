using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Application.DTOs.AccountsFinance;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services.AccountsFinance;

public class TrialBalanceService : ITrialBalanceService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public TrialBalanceService(AppDbContext db, ITenantContext tenant)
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

    public async Task<TrialBalanceResultDto> GetTrialBalanceAsync(TrialBalanceFilterRequest filter, CancellationToken ct = default)
    {
        var mod = await GetModuleTrialBalanceInternalAsync(new TrialBalanceQueryRequest(
            BranchId: filter.BranchId,
            FiscalYear: filter.FiscalYear,
            AccountingMonth: null,
            FromDate: filter.FromDate,
            ToDate: filter.ToDate,
            AccountCode: null,
            AccountName: null,
            Category: null,
            IncludeZeroBalances: filter.IncludeZeroBalances,
            Search: null,
            Page: 1,
            PageSize: int.MaxValue), exportAll: true, ct);

        return mod.Core;
    }

    public Task<TrialBalanceModuleResultDto> GetModuleTrialBalanceAsync(TrialBalanceQueryRequest request, CancellationToken ct = default) =>
        GetModuleTrialBalanceInternalAsync(request, exportAll: false, ct);

    public Task<TrialBalanceModuleResultDto> GetModuleTrialBalanceExportAsync(TrialBalanceQueryRequest request, CancellationToken ct = default) =>
        GetModuleTrialBalanceInternalAsync(request, exportAll: true, ct);

    private async Task<TrialBalanceModuleResultDto> GetModuleTrialBalanceInternalAsync(
        TrialBalanceQueryRequest request,
        bool exportAll,
        CancellationToken ct)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = exportAll ? int.MaxValue : Math.Clamp(request.PageSize, 1, 200);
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
        var selectedFy = rawFy ?? (request.FromDate.HasValue || request.ToDate.HasValue ? "ALL" : tenantFiscalYear);

        TrialBalanceModuleResultDto Fail(
            int statusCode,
            string error,
            Guid? selectedBranchId = null,
            DateOnly? effectiveFrom = null,
            DateOnly? effectiveTo = null)
        {
            var core = new TrialBalanceResultDto(
                Success: false,
                Error: error,
                StatusCode: statusCode,
                OrgName: orgName,
                TenantFiscalYear: tenantFiscalYear,
                SelectedFiscalYear: selectedFy,
                FiscalYearOptions: fyOptions,
                SelectedBranchId: selectedBranchId,
                FromDate: effectiveFrom ?? request.FromDate,
                ToDate: effectiveTo ?? request.ToDate,
                IncludeZeroBalances: request.IncludeZeroBalances,
                IsBranchLocked: IsBranchLocked,
                TotalOpeningDebit: 0m,
                TotalOpeningCredit: 0m,
                TotalPeriodDebit: 0m,
                TotalPeriodCredit: 0m,
                TotalClosingDebit: 0m,
                TotalClosingCredit: 0m,
                IsBalanced: false,
                ImbalanceAmount: 0m,
                Rows: new List<TrialBalanceRowDto>(),
                Branches: branches);

            return new TrialBalanceModuleResultDto(
                core,
                request.AccountingMonth,
                codeFilter,
                nameFilter,
                request.Category,
                searchFilter,
                FullLedgerIsBalanced: false,
                FullLedgerImbalanceAmount: 0m,
                TotalCount: 0,
                Page: page,
                PageSize: exportAll ? 0 : pageSize,
                TotalPages: 0);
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
            return Fail(400, "From Date cannot be later than To Date.", effectiveFrom: effectiveFrom, effectiveTo: effectiveTo);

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
                return Fail(400, "Selected branch was not found.", effectiveFrom: effectiveFrom, effectiveTo: effectiveTo);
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
            return Fail(400, "Accounting configuration incomplete: no active Chart of Accounts found.", effectiveBranchId, effectiveFrom, effectiveTo);

        var baseLines = _db.VoucherLines.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId
                && l.Voucher != null
                && l.Voucher.TenantId == _tenant.TenantId
                && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed));

        if (effectiveBranchId.HasValue)
            baseLines = baseLines.Where(l => l.Voucher!.BranchId == effectiveBranchId.Value);
        else
            baseLines = baseLines.Where(l => authorizedBranchIds.Contains(l.Voucher!.BranchId));

        var openingSums = effectiveFrom.HasValue
            ? await baseLines
                .Where(l => l.Voucher!.PostingDate < effectiveFrom.Value)
                .GroupBy(l => l.AccountId)
                .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
                .ToDictionaryAsync(x => x.AccountId, x => (x.Dr, x.Cr), ct)
            : new Dictionary<Guid, (decimal Dr, decimal Cr)>();

        var periodQuery = baseLines;
        if (effectiveFrom.HasValue)
            periodQuery = periodQuery.Where(l => l.Voucher!.PostingDate >= effectiveFrom.Value);
        if (effectiveTo.HasValue)
            periodQuery = periodQuery.Where(l => l.Voucher!.PostingDate <= effectiveTo.Value);

        var periodSums = await periodQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId, ct);

        var allFilteredRows = new List<TrialBalanceRowDto>();
        decimal fullOpDr = 0m, fullOpCr = 0m, fullPerDr = 0m, fullPerCr = 0m, fullClDr = 0m, fullClCr = 0m;
        decimal totOpDr = 0m, totOpCr = 0m, totPerDr = 0m, totPerCr = 0m, totClDr = 0m, totClCr = 0m;

        foreach (var a in accounts)
        {
            openingSums.TryGetValue(a.Id, out var op);
            periodSums.TryGetValue(a.Id, out var per);

            var opNet = R2(op.Dr - op.Cr);
            var opDr = opNet > 0m ? opNet : 0m;
            var opCr = opNet < 0m ? Math.Abs(opNet) : 0m;

            var perDr = R2(per?.Dr ?? 0m);
            var perCr = R2(per?.Cr ?? 0m);

            var clNet = R2(opNet + perDr - perCr);
            var clDr = clNet > 0m ? clNet : 0m;
            var clCr = clNet < 0m ? Math.Abs(clNet) : 0m;

            var hasActivity = opDr > 0m || opCr > 0m || perDr > 0m || perCr > 0m || clDr > 0m || clCr > 0m;
            if (!a.IsActive && !hasActivity)
                continue;

            fullOpDr = R2(fullOpDr + opDr);
            fullOpCr = R2(fullOpCr + opCr);
            fullPerDr = R2(fullPerDr + perDr);
            fullPerCr = R2(fullPerCr + perCr);
            fullClDr = R2(fullClDr + clDr);
            fullClCr = R2(fullClCr + clCr);

            if (!request.IncludeZeroBalances && !hasActivity)
                continue;

            if (request.Category.HasValue && a.Category != request.Category.Value)
                continue;

            if (codeFilter is not null && !a.AccountCode.Contains(codeFilter, StringComparison.OrdinalIgnoreCase))
                continue;

            if (nameFilter is not null
                && !a.NameEn.Contains(nameFilter, StringComparison.OrdinalIgnoreCase)
                && !a.NameBn.Contains(nameFilter, StringComparison.OrdinalIgnoreCase))
                continue;

            if (searchFilter is not null
                && !a.AccountCode.Contains(searchFilter, StringComparison.OrdinalIgnoreCase)
                && !a.NameEn.Contains(searchFilter, StringComparison.OrdinalIgnoreCase)
                && !a.NameBn.Contains(searchFilter, StringComparison.OrdinalIgnoreCase)
                && !a.Category.ToString().Contains(searchFilter, StringComparison.OrdinalIgnoreCase))
                continue;

            totOpDr = R2(totOpDr + opDr);
            totOpCr = R2(totOpCr + opCr);
            totPerDr = R2(totPerDr + perDr);
            totPerCr = R2(totPerCr + perCr);
            totClDr = R2(totClDr + clDr);
            totClCr = R2(totClCr + clCr);

            allFilteredRows.Add(new TrialBalanceRowDto(
                a.Id,
                a.AccountCode,
                a.NameEn,
                a.NameBn,
                a.Category.ToString(),
                opDr,
                opCr,
                perDr,
                perCr,
                clDr,
                clCr));
        }

        var totalCount = allFilteredRows.Count;
        var totalPages = exportAll
            ? (totalCount == 0 ? 0 : 1)
            : (totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize));
        if (!exportAll && totalPages > 0 && page > totalPages)
            page = totalPages;

        var pagedRows = exportAll
            ? allFilteredRows
            : allFilteredRows.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        var imbalance = R2(Math.Abs(totClDr - totClCr));
        var isBalanced = totClDr == totClCr && totPerDr == totPerCr && totOpDr == totOpCr;

        var fullImbalance = R2(Math.Abs(fullClDr - fullClCr));
        var fullIsBalanced = fullClDr == fullClCr && fullPerDr == fullPerCr && fullOpDr == fullOpCr;

        var coreResult = new TrialBalanceResultDto(
            Success: true,
            Error: null,
            StatusCode: 200,
            OrgName: orgName,
            TenantFiscalYear: tenantFiscalYear,
            SelectedFiscalYear: selectedFy,
            FiscalYearOptions: fyOptions,
            SelectedBranchId: effectiveBranchId,
            FromDate: effectiveFrom,
            ToDate: effectiveTo,
            IncludeZeroBalances: request.IncludeZeroBalances,
            IsBranchLocked: IsBranchLocked,
            TotalOpeningDebit: totOpDr,
            TotalOpeningCredit: totOpCr,
            TotalPeriodDebit: totPerDr,
            TotalPeriodCredit: totPerCr,
            TotalClosingDebit: totClDr,
            TotalClosingCredit: totClCr,
            IsBalanced: isBalanced,
            ImbalanceAmount: imbalance,
            Rows: pagedRows,
            Branches: branches);

        return new TrialBalanceModuleResultDto(
            coreResult,
            request.AccountingMonth,
            codeFilter,
            nameFilter,
            request.Category,
            searchFilter,
            FullLedgerIsBalanced: fullIsBalanced,
            FullLedgerImbalanceAmount: fullImbalance,
            TotalCount: totalCount,
            Page: page,
            PageSize: exportAll ? totalCount : pageSize,
            TotalPages: totalPages);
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
