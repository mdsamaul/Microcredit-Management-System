using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Application.DTOs.AccountsFinance;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services.AccountsFinance;

public class GeneralLedgerService : IGeneralLedgerService
{
    private const string CashAccountCode = "1010";
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IVoucherService _voucherService;

    public GeneralLedgerService(AppDbContext db, ITenantContext tenant, IVoucherService voucherService)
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

    private static bool IsDebitNormalCategory(AccountCategory category) =>
        category is AccountCategory.Asset or AccountCategory.Expense;

    public async Task<GeneralLedgerResultDto> GetGeneralLedgerAsync(GeneralLedgerFilterRequest filter, CancellationToken ct = default)
    {
        var mod = await GetModuleLedgerAsync(new GeneralLedgerQueryRequest(
            AccountCode: filter.AccountCode,
            BranchId: filter.BranchId,
            FiscalYear: "ALL",
            AccountingMonth: null,
            FromDate: filter.FromDate,
            ToDate: filter.ToDate,
            VoucherType: null,
            VoucherNo: null,
            ReferenceNo: null,
            Search: filter.Search,
            AccountSearch: null,
            Page: filter.Page,
            PageSize: filter.PageSize), ct);

        return mod.Core;
    }

    public async Task<GeneralLedgerModuleResultDto> GetModuleLedgerAsync(GeneralLedgerQueryRequest request, CancellationToken ct = default)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 200);
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        var voucherNoFilter = string.IsNullOrWhiteSpace(request.VoucherNo) ? null : request.VoucherNo.Trim();
        var referenceNoFilter = string.IsNullOrWhiteSpace(request.ReferenceNo) ? null : request.ReferenceNo.Trim();
        var accountSearch = string.IsNullOrWhiteSpace(request.AccountSearch) ? null : request.AccountSearch.Trim();
        var requestedCode = string.IsNullOrWhiteSpace(request.AccountCode) ? null : request.AccountCode.Trim();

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

        GeneralLedgerModuleResultDto Fail(
            int statusCode,
            string error,
            Guid? selectedBranchId = null,
            List<GeneralLedgerAccountSummaryDto>? accounts = null,
            GeneralLedgerAccountSummaryDto? selectedAccount = null,
            DateOnly? effectiveFrom = null,
            DateOnly? effectiveTo = null)
        {
            var accList = accounts ?? new List<GeneralLedgerAccountSummaryDto>();
            var core = new GeneralLedgerResultDto(
                Success: false,
                Error: error,
                StatusCode: statusCode,
                OrgName: orgName,
                SelectedAccount: selectedAccount,
                SelectedBranchId: selectedBranchId,
                FromDate: effectiveFrom ?? request.FromDate,
                ToDate: effectiveTo ?? request.ToDate,
                Search: search,
                IsBranchLocked: IsBranchLocked,
                OpeningBalance: 0m,
                TotalDebit: 0m,
                TotalCredit: 0m,
                ClosingBalance: 0m,
                TotalCount: 0,
                Page: page,
                PageSize: pageSize,
                TotalPages: 0,
                Entries: new List<GeneralLedgerEntryDto>(),
                Accounts: accList,
                Branches: branches);

            return new GeneralLedgerModuleResultDto(
                core,
                tenantFiscalYear,
                selectedFy,
                fyOptions,
                request.AccountingMonth,
                request.VoucherType,
                voucherNoFilter,
                referenceNoFilter,
                accountSearch,
                BuildHierarchy(accList));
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
                return Fail(403, "You are not authorized to access accounting data for another branch.", _tenant.BranchId, effectiveFrom: effectiveFrom, effectiveTo: effectiveTo);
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

        var coaList = await _db.ChartOfAccounts.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId && c.IsActive)
            .OrderBy(c => c.AccountCode)
            .ToListAsync(ct);

        var coaSumsQuery = _db.VoucherLines.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId
                && l.Voucher != null
                && l.Voucher.TenantId == _tenant.TenantId
                && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed));

        if (effectiveBranchId.HasValue)
            coaSumsQuery = coaSumsQuery.Where(l => l.Voucher!.BranchId == effectiveBranchId.Value);

        if (effectiveTo.HasValue)
            coaSumsQuery = coaSumsQuery.Where(l => l.Voucher!.PostingDate <= effectiveTo.Value);

        var rawSums = await coaSumsQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId, x => (x.Dr, x.Cr), ct);

        var allAccountSummaries = coaList.Select(a =>
        {
            rawSums.TryGetValue(a.Id, out var s);
            var isDr = IsDebitNormalCategory(a.Category);
            var bal = R2(isDr ? (s.Dr - s.Cr) : (s.Cr - s.Dr));
            return new GeneralLedgerAccountSummaryDto(
                a.Id,
                a.AccountCode,
                a.NameEn,
                a.NameBn,
                a.Category,
                isDr,
                a.IsSystemAccount,
                a.IsActive,
                bal);
        }).ToList();

        if (allAccountSummaries.Count == 0)
            return Fail(400, "Accounting configuration incomplete: no active Chart of Accounts entries found.", effectiveBranchId, allAccountSummaries, effectiveFrom: effectiveFrom, effectiveTo: effectiveTo);

        var visibleAccounts = accountSearch is null
            ? allAccountSummaries
            : allAccountSummaries.Where(a =>
                a.AccountCode.Contains(accountSearch, StringComparison.OrdinalIgnoreCase)
                || a.NameEn.Contains(accountSearch, StringComparison.OrdinalIgnoreCase)
                || a.NameBn.Contains(accountSearch, StringComparison.OrdinalIgnoreCase)).ToList();

        GeneralLedgerAccountSummaryDto? selectedAcc;
        if (requestedCode is not null)
        {
            selectedAcc = allAccountSummaries.FirstOrDefault(a =>
                string.Equals(a.AccountCode, requestedCode, StringComparison.OrdinalIgnoreCase));
            if (selectedAcc is null)
                return Fail(400, $"Ledger account '{requestedCode}' was not found or is inactive.", effectiveBranchId, visibleAccounts, effectiveFrom: effectiveFrom, effectiveTo: effectiveTo);
        }
        else
        {
            selectedAcc = allAccountSummaries.FirstOrDefault(a => a.AccountCode == CashAccountCode)
                ?? allAccountSummaries.First();
        }

        var isDebitNormal = selectedAcc.IsDebitNormal;

        var baseQuery = _db.VoucherLines.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId
                && l.AccountId == selectedAcc.Id
                && l.Voucher != null
                && l.Voucher.TenantId == _tenant.TenantId
                && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed));

        if (effectiveBranchId.HasValue)
            baseQuery = baseQuery.Where(l => l.Voucher!.BranchId == effectiveBranchId.Value);

        var openingBalance = 0m;
        if (effectiveFrom.HasValue)
        {
            openingBalance = R2(await baseQuery
                .Where(l => l.Voucher!.PostingDate < effectiveFrom.Value)
                .SumAsync(l => (decimal?)(isDebitNormal ? (l.Debit - l.Credit) : (l.Credit - l.Debit)), ct) ?? 0m);
        }

        var periodQuery = baseQuery;
        if (effectiveFrom.HasValue)
            periodQuery = periodQuery.Where(l => l.Voucher!.PostingDate >= effectiveFrom.Value);
        if (effectiveTo.HasValue)
            periodQuery = periodQuery.Where(l => l.Voucher!.PostingDate <= effectiveTo.Value);

        if (request.VoucherType.HasValue)
            periodQuery = periodQuery.Where(l => l.Voucher!.VoucherType == request.VoucherType.Value);

        if (voucherNoFilter is not null)
            periodQuery = periodQuery.Where(l => l.Voucher!.VoucherNo.Contains(voucherNoFilter));

        if (referenceNoFilter is not null)
            periodQuery = periodQuery.Where(l => l.Voucher!.ReferenceNo != null && l.Voucher.ReferenceNo.Contains(referenceNoFilter));

        if (search is not null)
        {
            periodQuery = periodQuery.Where(l =>
                l.Voucher!.VoucherNo.Contains(search)
                || (l.Voucher.ReferenceNo != null && l.Voucher.ReferenceNo.Contains(search))
                || l.Voucher.Narration.Contains(search)
                || (l.Memo != null && l.Memo.Contains(search)));
        }

        var totalCount = await periodQuery.CountAsync(ct);
        var totalDebit = totalCount == 0 ? 0m : R2(await periodQuery.SumAsync(x => (decimal?)x.Debit, ct) ?? 0m);
        var totalCredit = totalCount == 0 ? 0m : R2(await periodQuery.SumAsync(x => (decimal?)x.Credit, ct) ?? 0m);
        var closingBalance = R2(openingBalance + (isDebitNormal ? (totalDebit - totalCredit) : (totalCredit - totalDebit)));
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);
        if (totalPages > 0 && page > totalPages)
            page = totalPages;

        var orderedQuery = periodQuery
            .OrderBy(l => l.Voucher!.PostingDate)
            .ThenBy(l => l.Voucher!.CreatedAtUtc)
            .ThenBy(l => l.Voucher!.VoucherNo)
            .ThenBy(l => l.Id);

        var skip = (page - 1) * pageSize;
        var running = openingBalance;
        if (skip > 0 && totalCount > 0)
        {
            var priorNet = await orderedQuery
                .Take(skip)
                .SumAsync(l => (decimal?)(isDebitNormal ? (l.Debit - l.Credit) : (l.Credit - l.Debit)), ct) ?? 0m;
            running = R2(openingBalance + priorNet);
        }

        var rawRows = await orderedQuery
            .Skip(skip)
            .Take(pageSize)
            .Select(l => new
            {
                l.VoucherId,
                l.Voucher!.PostingDate,
                l.Voucher.VoucherNo,
                l.Voucher.VoucherType,
                l.Voucher.ReferenceNo,
                l.Voucher.Status,
                l.Voucher.BranchId,
                BranchName = l.Voucher.Branch != null ? l.Voucher.Branch.NameEn : "-",
                Narration = !string.IsNullOrWhiteSpace(l.Memo) ? l.Memo! : l.Voucher.Narration,
                l.Debit,
                l.Credit
            })
            .ToListAsync(ct);

        var entries = new List<GeneralLedgerEntryDto>(rawRows.Count);
        foreach (var r in rawRows)
        {
            var dr = R2(r.Debit);
            var cr = R2(r.Credit);
            running = R2(running + (isDebitNormal ? (dr - cr) : (cr - dr)));
            entries.Add(new GeneralLedgerEntryDto(
                r.VoucherId,
                r.PostingDate,
                r.VoucherNo,
                r.VoucherType.ToString(),
                r.ReferenceNo,
                r.Status.ToString(),
                r.BranchId,
                r.BranchName,
                r.Narration,
                dr,
                cr,
                running));
        }

        var coreResult = new GeneralLedgerResultDto(
            Success: true,
            Error: null,
            StatusCode: 200,
            OrgName: orgName,
            SelectedAccount: selectedAcc,
            SelectedBranchId: effectiveBranchId,
            FromDate: effectiveFrom,
            ToDate: effectiveTo,
            Search: search,
            IsBranchLocked: IsBranchLocked,
            OpeningBalance: openingBalance,
            TotalDebit: totalDebit,
            TotalCredit: totalCredit,
            ClosingBalance: closingBalance,
            TotalCount: totalCount,
            Page: page,
            PageSize: pageSize,
            TotalPages: totalPages,
            Entries: entries,
            Accounts: visibleAccounts,
            Branches: branches);

        return new GeneralLedgerModuleResultDto(
            coreResult,
            tenantFiscalYear,
            selectedFy,
            fyOptions,
            request.AccountingMonth,
            request.VoucherType,
            voucherNoFilter,
            referenceNoFilter,
            accountSearch,
            BuildHierarchy(visibleAccounts));
    }

    public Task<VoucherListItemDto?> GetVoucherDrilldownAsync(Guid voucherId, CancellationToken ct = default) =>
        _voucherService.GetVoucherByIdAsync(voucherId, ct);

    private static List<GeneralLedgerCategoryGroupDto> BuildHierarchy(List<GeneralLedgerAccountSummaryDto> accounts)
    {
        var order = new[]
        {
            AccountCategory.Asset,
            AccountCategory.Liability,
            AccountCategory.Equity,
            AccountCategory.Income,
            AccountCategory.Expense
        };

        return order
            .Select(cat =>
            {
                var items = accounts.Where(a => a.Category == cat).ToList();
                return new GeneralLedgerCategoryGroupDto(
                    cat,
                    cat.ToString(),
                    IsDebitNormalCategory(cat),
                    R2(items.Sum(i => i.Balance)),
                    items);
            })
            .Where(g => g.Accounts.Count > 0)
            .ToList();
    }

    private static bool TryParseFiscalYear(string fy, out DateOnly start, out DateOnly end)
    {
        start = default;
        end = default;
        var trimmed = fy.Trim();
        if (!trimmed.StartsWith("FY ", StringComparison.OrdinalIgnoreCase))
            return false;

        var parts = trimmed[3..].Split('-', StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !int.TryParse(parts[0], out var y1) || !int.TryParse(parts[1], out var y2Short))
            return false;
        if (y1 < 2000 || y1 > 2100 || y2Short != (y1 + 1) % 100)
            return false;

        start = new DateOnly(y1, 7, 1);
        end = new DateOnly(y1 + 1, 6, 30);
        return true;
    }
}
