using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Application.DTOs.AccountsFinance;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services.AccountsFinance;

public class CashBookService : ICashBookService
{
    private const string DefaultCashAccountCode = "1010";
    private const string DefaultBankAccountCode = "1020";

    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IVoucherService _voucherService;

    public CashBookService(AppDbContext db, ITenantContext tenant, IVoucherService voucherService)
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

    public async Task<CashBookResultDto> GetCashBookAsync(CashBookFilterRequest filter, CancellationToken ct = default)
    {
        var tenant = await _db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == _tenant.TenantId, ct);
        var cashCode = string.IsNullOrWhiteSpace(tenant?.CashGlAccountCode)
            ? DefaultCashAccountCode
            : tenant.CashGlAccountCode.Trim();

        var mod = await GetModuleCashBookInternalAsync(new CashBookQueryRequest(
            AccountCode: cashCode,
            Scope: "CASH",
            BranchId: filter.BranchId,
            FiscalYear: "ALL",
            AccountingMonth: null,
            FromDate: filter.FromDate,
            ToDate: filter.ToDate,
            Direction: CashBookDirectionFilter.All,
            VoucherType: null,
            VoucherNo: null,
            ReferenceNo: null,
            Search: filter.Search,
            Page: filter.Page,
            PageSize: filter.PageSize), exportAll: false, ct);

        if (!mod.Success)
        {
            var errMsg = mod.Error ?? "Unable to load Cash Book.";
            if (errMsg.Contains("was not found or is inactive", StringComparison.OrdinalIgnoreCase))
                errMsg = $"Accounting configuration incomplete: active GL account {cashCode} (Cash in Hand) is required.";

            return new CashBookResultDto(
                Success: false,
                Error: errMsg,
                StatusCode: mod.StatusCode,
                OrgName: mod.OrgName,
                CashAccountCode: cashCode,
                CashAccountName: mod.SelectedAccount?.NameEn ?? "Cash in Hand",
                SelectedBranchId: mod.SelectedBranchId,
                FromDate: filter.FromDate,
                ToDate: filter.ToDate,
                Search: mod.Search,
                IsBranchLocked: mod.IsBranchLocked,
                OpeningBalance: 0m,
                TotalReceived: 0m,
                TotalPaid: 0m,
                ClosingBalance: 0m,
                TotalCount: 0,
                Page: mod.Page,
                PageSize: mod.PageSize,
                TotalPages: 0,
                Entries: new List<CashBookEntryDto>(),
                Branches: mod.Branches);
        }

        return new CashBookResultDto(
            Success: true,
            Error: null,
            StatusCode: 200,
            OrgName: mod.OrgName,
            CashAccountCode: mod.SelectedAccount?.AccountCode ?? cashCode,
            CashAccountName: mod.SelectedAccount?.NameEn ?? "Cash in Hand",
            SelectedBranchId: mod.SelectedBranchId,
            FromDate: mod.FromDate,
            ToDate: mod.ToDate,
            Search: mod.Search,
            IsBranchLocked: mod.IsBranchLocked,
            OpeningBalance: mod.SelectedSummary.OpeningBalance,
            TotalReceived: mod.SelectedSummary.TotalReceipts,
            TotalPaid: mod.SelectedSummary.TotalPayments,
            ClosingBalance: mod.SelectedSummary.ClosingBalance,
            TotalCount: mod.TotalCount,
            Page: mod.Page,
            PageSize: mod.PageSize,
            TotalPages: mod.TotalPages,
            Entries: mod.Entries.Select(e => new CashBookEntryDto(
                e.VoucherId,
                e.Date,
                e.VoucherNo,
                e.VoucherType,
                e.Status,
                e.BranchId,
                e.BranchName,
                e.Narration,
                e.Receipt,
                e.Payment,
                e.RunningBalance)).ToList(),
            Branches: mod.Branches);
    }

    public Task<CashBookModuleResultDto> GetModuleCashBookAsync(CashBookQueryRequest request, CancellationToken ct = default) =>
        GetModuleCashBookInternalAsync(request, exportAll: false, ct);

    public Task<CashBookModuleResultDto> GetModuleCashBookExportAsync(CashBookQueryRequest request, CancellationToken ct = default) =>
        GetModuleCashBookInternalAsync(request, exportAll: true, ct);

    public Task<VoucherListItemDto?> GetVoucherDrilldownAsync(Guid voucherId, CancellationToken ct = default) =>
        _voucherService.GetVoucherByIdAsync(voucherId, ct);

    private async Task<CashBookModuleResultDto> GetModuleCashBookInternalAsync(
        CashBookQueryRequest request,
        bool exportAll,
        CancellationToken ct)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = exportAll ? int.MaxValue : Math.Clamp(request.PageSize, 1, 200);
        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        var voucherNoFilter = string.IsNullOrWhiteSpace(request.VoucherNo) ? null : request.VoucherNo.Trim();
        var referenceNoFilter = string.IsNullOrWhiteSpace(request.ReferenceNo) ? null : request.ReferenceNo.Trim();
        var requestedCode = string.IsNullOrWhiteSpace(request.AccountCode) ? null : request.AccountCode.Trim();
        var normalizedScope = NormalizeScope(request.Scope);

        var tenant = await _db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == _tenant.TenantId, ct);
        var orgName = tenant?.NameEn ?? "Surma Microcredit Management System";
        var tenantFiscalYear = tenant?.FiscalYear ?? "FY 2026-27";
        var primaryCashCode = string.IsNullOrWhiteSpace(tenant?.CashGlAccountCode)
            ? DefaultCashAccountCode
            : tenant.CashGlAccountCode.Trim();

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

        CashBookModuleResultDto Fail(
            int statusCode,
            string error,
            Guid? selectedBranchId = null,
            List<CashBookAccountOptionDto>? accounts = null,
            CashBookAccountOptionDto? selectedAccount = null,
            DateOnly? effectiveFrom = null,
            DateOnly? effectiveTo = null)
        {
            var zero = new CashBookSectionSummaryDto(0m, 0m, 0m, 0m, 0m);
            return new CashBookModuleResultDto(
                Success: false,
                Error: error,
                StatusCode: statusCode,
                OrgName: orgName,
                TenantFiscalYear: tenantFiscalYear,
                SelectedFiscalYear: selectedFy,
                FiscalYearOptions: fyOptions,
                SelectedAccountingMonth: request.AccountingMonth,
                SelectedScope: normalizedScope ?? "CASH",
                SelectedAccount: selectedAccount,
                SelectedBranchId: selectedBranchId,
                FromDate: effectiveFrom ?? request.FromDate,
                ToDate: effectiveTo ?? request.ToDate,
                Direction: request.Direction,
                SelectedVoucherType: request.VoucherType,
                VoucherNo: voucherNoFilter,
                ReferenceNo: referenceNoFilter,
                Search: search,
                IsBranchLocked: IsBranchLocked,
                CashSummary: zero,
                BankSummary: zero,
                SelectedSummary: zero,
                TotalCount: 0,
                Page: page,
                PageSize: exportAll ? 0 : pageSize,
                TotalPages: 0,
                Entries: new List<CashBookModuleEntryDto>(),
                Accounts: accounts ?? new List<CashBookAccountOptionDto>(),
                Branches: branches);
        }

        if (normalizedScope is null)
            return Fail(400, "Scope must be CASH, BANK, or ALL.");

        if (!Enum.IsDefined(request.Direction))
            return Fail(400, "Invalid Cash Book direction filter.");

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

        var bankControlCoaIds = await _db.BankAccounts.AsNoTracking()
            .Where(b => b.TenantId == _tenant.TenantId && b.IsActive)
            .Select(b => b.ChartOfAccountId)
            .Distinct()
            .ToListAsync(ct);
        var bankCoaIdSet = bankControlCoaIds.ToHashSet();

        var activeAssetAccounts = await _db.ChartOfAccounts.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId && c.IsActive && c.Category == AccountCategory.Asset)
            .OrderBy(c => c.AccountCode)
            .ToListAsync(ct);

        var eligibleAccountsRaw = new List<(ChartOfAccount Account, CashBookAccountKind Kind)>();
        foreach (var c in activeAssetAccounts)
        {
            if (IsCashAccount(c, primaryCashCode))
                eligibleAccountsRaw.Add((c, CashBookAccountKind.Cash));
            else if (IsBankAccount(c, bankCoaIdSet))
                eligibleAccountsRaw.Add((c, CashBookAccountKind.Bank));
        }

        if (eligibleAccountsRaw.Count == 0)
            return Fail(400, $"Accounting configuration incomplete: active Cash ({primaryCashCode}) or Bank GL account is required.", effectiveBranchId, effectiveFrom: effectiveFrom, effectiveTo: effectiveTo);

        var eligibleIds = eligibleAccountsRaw.Select(x => x.Account.Id).ToList();
        var kindByAccountId = eligibleAccountsRaw.ToDictionary(x => x.Account.Id, x => x.Kind);

        var eligibleBaseLines = _db.VoucherLines.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId
                && eligibleIds.Contains(l.AccountId)
                && l.Voucher != null
                && l.Voucher.TenantId == _tenant.TenantId
                && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed));

        if (effectiveBranchId.HasValue)
            eligibleBaseLines = eligibleBaseLines.Where(l => l.Voucher!.BranchId == effectiveBranchId.Value);

        var openingByAcc = effectiveFrom.HasValue
            ? await eligibleBaseLines
                .Where(l => l.Voucher!.PostingDate < effectiveFrom.Value)
                .GroupBy(l => l.AccountId)
                .Select(g => new { AccountId = g.Key, Net = g.Sum(x => x.Debit - x.Credit) })
                .ToDictionaryAsync(x => x.AccountId, x => R2(x.Net), ct)
            : new Dictionary<Guid, decimal>();

        var periodBaseLines = eligibleBaseLines;
        if (effectiveFrom.HasValue)
            periodBaseLines = periodBaseLines.Where(l => l.Voucher!.PostingDate >= effectiveFrom.Value);
        if (effectiveTo.HasValue)
            periodBaseLines = periodBaseLines.Where(l => l.Voucher!.PostingDate <= effectiveTo.Value);

        var periodByAcc = await periodBaseLines
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId, x => (Dr: R2(x.Dr), Cr: R2(x.Cr)), ct);

        var accountOptions = eligibleAccountsRaw.Select(x =>
        {
            openingByAcc.TryGetValue(x.Account.Id, out var op);
            periodByAcc.TryGetValue(x.Account.Id, out var p);
            var close = R2(op + p.Dr - p.Cr);
            return new CashBookAccountOptionDto(
                x.Account.Id,
                x.Account.AccountCode,
                x.Account.NameEn,
                x.Account.NameBn,
                x.Account.Category,
                x.Kind,
                x.Account.IsActive,
                op,
                p.Dr,
                p.Cr,
                close);
        }).ToList();

        var cashSummary = BuildSummary(accountOptions.Where(a => a.Kind == CashBookAccountKind.Cash));
        var bankSummary = BuildSummary(accountOptions.Where(a => a.Kind == CashBookAccountKind.Bank));

        CashBookAccountOptionDto? selectedAccount = null;
        List<Guid> targetAccountIds;

        if (requestedCode is not null)
        {
            selectedAccount = accountOptions.FirstOrDefault(a =>
                string.Equals(a.AccountCode, requestedCode, StringComparison.OrdinalIgnoreCase));
            if (selectedAccount is null)
                return Fail(400, $"Eligible active Cash/Bank account '{requestedCode}' was not found.", effectiveBranchId, accountOptions, effectiveFrom: effectiveFrom, effectiveTo: effectiveTo);

            normalizedScope = selectedAccount.Kind == CashBookAccountKind.Cash ? "CASH" : "BANK";
            targetAccountIds = new List<Guid> { selectedAccount.Id };
        }
        else if (normalizedScope == "CASH")
        {
            var cashAccounts = accountOptions.Where(a => a.Kind == CashBookAccountKind.Cash).ToList();
            if (cashAccounts.Count == 0)
                return Fail(400, $"Accounting configuration incomplete: active Cash GL account ({primaryCashCode}) is required.", effectiveBranchId, accountOptions, effectiveFrom: effectiveFrom, effectiveTo: effectiveTo);

            if (cashAccounts.Count == 1)
                selectedAccount = cashAccounts[0];

            targetAccountIds = cashAccounts.Select(a => a.Id).ToList();
        }
        else if (normalizedScope == "BANK")
        {
            var bankAccounts = accountOptions.Where(a => a.Kind == CashBookAccountKind.Bank).ToList();
            if (bankAccounts.Count == 0)
                return Fail(400, "No active Bank GL accounts are configured for Cash Book.", effectiveBranchId, accountOptions, effectiveFrom: effectiveFrom, effectiveTo: effectiveTo);

            if (bankAccounts.Count == 1)
                selectedAccount = bankAccounts[0];

            targetAccountIds = bankAccounts.Select(a => a.Id).ToList();
        }
        else
        {
            targetAccountIds = accountOptions.Select(a => a.Id).ToList();
        }

        var targetBaseQuery = eligibleBaseLines.Where(l => targetAccountIds.Contains(l.AccountId));

        var openingBalance = 0m;
        if (effectiveFrom.HasValue)
        {
            openingBalance = R2(await targetBaseQuery
                .Where(l => l.Voucher!.PostingDate < effectiveFrom.Value)
                .SumAsync(l => (decimal?)(l.Debit - l.Credit), ct) ?? 0m);
        }

        var periodQuery = targetBaseQuery;
        if (effectiveFrom.HasValue)
            periodQuery = periodQuery.Where(l => l.Voucher!.PostingDate >= effectiveFrom.Value);
        if (effectiveTo.HasValue)
            periodQuery = periodQuery.Where(l => l.Voucher!.PostingDate <= effectiveTo.Value);

        if (request.Direction == CashBookDirectionFilter.Receipt)
            periodQuery = periodQuery.Where(l => l.Debit > 0m);
        else if (request.Direction == CashBookDirectionFilter.Payment)
            periodQuery = periodQuery.Where(l => l.Credit > 0m);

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
        var totalReceipts = totalCount == 0 ? 0m : R2(await periodQuery.SumAsync(x => (decimal?)x.Debit, ct) ?? 0m);
        var totalPayments = totalCount == 0 ? 0m : R2(await periodQuery.SumAsync(x => (decimal?)x.Credit, ct) ?? 0m);
        var netMovement = R2(totalReceipts - totalPayments);
        var closingBalance = R2(openingBalance + netMovement);
        var totalPages = exportAll
            ? (totalCount == 0 ? 0 : 1)
            : (totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize));
        if (!exportAll && totalPages > 0 && page > totalPages)
            page = totalPages;

        var orderedQuery = periodQuery
            .OrderBy(l => l.Voucher!.PostingDate)
            .ThenBy(l => l.Voucher!.CreatedAtUtc)
            .ThenBy(l => l.Voucher!.VoucherNo)
            .ThenBy(l => l.Id);

        var skip = exportAll ? 0 : (page - 1) * pageSize;
        var running = openingBalance;
        if (skip > 0 && totalCount > 0)
        {
            var priorNet = await orderedQuery
                .Take(skip)
                .SumAsync(l => (decimal?)(l.Debit - l.Credit), ct) ?? 0m;
            running = R2(openingBalance + priorNet);
        }

        var projectedQuery = orderedQuery.Skip(skip);
        if (!exportAll)
            projectedQuery = projectedQuery.Take(pageSize);

        var rawRows = await projectedQuery
            .Select(l => new
            {
                l.VoucherId,
                l.AccountId,
                l.Voucher!.PostingDate,
                l.Voucher.VoucherNo,
                l.Voucher.VoucherType,
                l.Voucher.ReferenceNo,
                l.Voucher.Status,
                l.Voucher.BranchId,
                BranchName = l.Voucher.Branch != null ? l.Voucher.Branch.NameEn : "-",
                AccountCode = l.Account != null ? l.Account.AccountCode : string.Empty,
                AccountName = l.Account != null ? l.Account.NameEn : string.Empty,
                Narration = !string.IsNullOrWhiteSpace(l.Memo) ? l.Memo! : l.Voucher.Narration,
                l.Debit,
                l.Credit
            })
            .ToListAsync(ct);

        var entries = new List<CashBookModuleEntryDto>(rawRows.Count);
        foreach (var r in rawRows)
        {
            var dr = R2(r.Debit);
            var cr = R2(r.Credit);
            running = R2(running + dr - cr);
            var kind = kindByAccountId.TryGetValue(r.AccountId, out var k) ? k : CashBookAccountKind.Cash;
            entries.Add(new CashBookModuleEntryDto(
                r.VoucherId,
                r.PostingDate,
                r.VoucherNo,
                r.VoucherType.ToString(),
                r.ReferenceNo,
                r.Status.ToString(),
                r.BranchId,
                r.BranchName,
                r.AccountCode,
                r.AccountName,
                kind,
                r.Narration,
                dr,
                cr,
                running));
        }

        var selectedSummary = new CashBookSectionSummaryDto(
            openingBalance,
            totalReceipts,
            totalPayments,
            netMovement,
            closingBalance);

        return new CashBookModuleResultDto(
            Success: true,
            Error: null,
            StatusCode: 200,
            OrgName: orgName,
            TenantFiscalYear: tenantFiscalYear,
            SelectedFiscalYear: selectedFy,
            FiscalYearOptions: fyOptions,
            SelectedAccountingMonth: request.AccountingMonth,
            SelectedScope: normalizedScope,
            SelectedAccount: selectedAccount,
            SelectedBranchId: effectiveBranchId,
            FromDate: effectiveFrom,
            ToDate: effectiveTo,
            Direction: request.Direction,
            SelectedVoucherType: request.VoucherType,
            VoucherNo: voucherNoFilter,
            ReferenceNo: referenceNoFilter,
            Search: search,
            IsBranchLocked: IsBranchLocked,
            CashSummary: cashSummary,
            BankSummary: bankSummary,
            SelectedSummary: selectedSummary,
            TotalCount: totalCount,
            Page: page,
            PageSize: exportAll ? totalCount : pageSize,
            TotalPages: totalPages,
            Entries: entries,
            Accounts: accountOptions,
            Branches: branches);
    }

    private static string? NormalizeScope(string? scope)
    {
        if (string.IsNullOrWhiteSpace(scope))
            return "CASH";
        var s = scope.Trim().ToUpperInvariant();
        return s is "CASH" or "BANK" or "ALL" ? s : null;
    }

    private static bool IsCashAccount(ChartOfAccount c, string primaryCashCode)
    {
        if (string.Equals(c.AccountCode, primaryCashCode, StringComparison.OrdinalIgnoreCase))
            return true;
        if (int.TryParse(c.AccountCode, out var num) && num >= 1010 && num <= 1019)
            return true;
        return false;
    }

    private static bool IsBankAccount(ChartOfAccount c, HashSet<Guid> bankCoaIds)
    {
        if (bankCoaIds.Contains(c.Id))
            return true;
        if (string.Equals(c.AccountCode, DefaultBankAccountCode, StringComparison.OrdinalIgnoreCase))
            return true;
        if (int.TryParse(c.AccountCode, out var num) && num >= 1020 && num <= 1029)
            return true;
        return false;
    }

    private static CashBookSectionSummaryDto BuildSummary(IEnumerable<CashBookAccountOptionDto> items)
    {
        decimal op = 0m, dr = 0m, cr = 0m;
        foreach (var i in items)
        {
            op += i.OpeningBalance;
            dr += i.PeriodReceipts;
            cr += i.PeriodPayments;
        }
        op = R2(op);
        dr = R2(dr);
        cr = R2(cr);
        var net = R2(dr - cr);
        return new CashBookSectionSummaryDto(op, dr, cr, net, R2(op + net));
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
