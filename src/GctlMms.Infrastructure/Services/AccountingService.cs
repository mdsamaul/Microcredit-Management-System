using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public class AccountingService : IAccountingService
{
    private const string CashAccountCode = "1010";
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public AccountingService(AppDbContext db, ITenantContext tenant)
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

    private static bool IsDebitNormalCategory(AccountCategory category) =>
        category is AccountCategory.Asset or AccountCategory.Expense;

    private async Task<(string OrgName, List<CashBookBranchOptionDto> Branches)> LoadTenantAndBranchesAsync(CancellationToken ct)
    {
        var tenant = await _db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == _tenant.TenantId, ct);
        var orgName = tenant?.NameEn ?? "Surma Microcredit Management System";

        var branchesQuery = _db.Branches.AsNoTracking()
            .Where(b => b.TenantId == _tenant.TenantId && b.IsActive);

        if (IsBranchLocked)
            branchesQuery = branchesQuery.Where(b => b.Id == _tenant.BranchId!.Value);

        var branches = await branchesQuery
            .OrderBy(b => b.BranchCode)
            .Select(b => new CashBookBranchOptionDto(b.Id, b.BranchCode, b.NameEn))
            .ToListAsync(ct);

        return (orgName, branches);
    }

    private async Task<(bool Ok, int StatusCode, string? Error, Guid? EffectiveBranchId)> ValidateBranchAndDatesAsync(
        Guid? requestedBranchId,
        DateOnly? fromDate,
        DateOnly? toDate,
        CancellationToken ct)
    {
        if (requestedBranchId.HasValue && requestedBranchId.Value != Guid.Empty)
        {
            if (!CanAccessBranch(requestedBranchId.Value))
                return (false, 403, "You are not authorized to access accounting data for another branch.", _tenant.BranchId);

            var branchExists = await _db.Branches.AsNoTracking()
                .AnyAsync(b => b.TenantId == _tenant.TenantId && b.Id == requestedBranchId.Value, ct);
            if (!branchExists)
                return (false, 400, "Selected branch was not found.", null);
        }

        Guid? effectiveBranchId = IsBranchLocked
            ? _tenant.BranchId!.Value
            : (requestedBranchId.HasValue && requestedBranchId.Value != Guid.Empty ? requestedBranchId.Value : null);

        if (fromDate.HasValue && toDate.HasValue && fromDate.Value > toDate.Value)
            return (false, 400, "From Date cannot be later than To Date.", effectiveBranchId);

        return (true, 200, null, effectiveBranchId);
    }

    public async Task<CashBookResultDto> GetCashBookAsync(CashBookFilterRequest filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 200);
        var search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim();

        var (orgName, branches) = await LoadTenantAndBranchesAsync(ct);

        CashBookResultDto Fail(int statusCode, string error, Guid? selectedBranchId = null) => new(
            Success: false,
            Error: error,
            StatusCode: statusCode,
            OrgName: orgName,
            CashAccountCode: CashAccountCode,
            CashAccountName: "Cash in Hand",
            SelectedBranchId: selectedBranchId,
            FromDate: filter.FromDate,
            ToDate: filter.ToDate,
            Search: search,
            IsBranchLocked: IsBranchLocked,
            OpeningBalance: 0m,
            TotalReceived: 0m,
            TotalPaid: 0m,
            ClosingBalance: 0m,
            TotalCount: 0,
            Page: page,
            PageSize: pageSize,
            TotalPages: 0,
            Entries: new List<CashBookEntryDto>(),
            Branches: branches);

        var validation = await ValidateBranchAndDatesAsync(filter.BranchId, filter.FromDate, filter.ToDate, ct);
        if (!validation.Ok)
            return Fail(validation.StatusCode, validation.Error!, validation.EffectiveBranchId);

        var effectiveBranchId = validation.EffectiveBranchId;

        var cashAcc = await _db.ChartOfAccounts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.AccountCode == CashAccountCode, ct);

        if (cashAcc is null || !cashAcc.IsActive)
            return Fail(400, "Accounting configuration incomplete: active GL account 1010 (Cash in Hand) is required.", effectiveBranchId);

        var baseQuery = _db.VoucherLines.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId
                && l.AccountId == cashAcc.Id
                && l.Voucher != null
                && l.Voucher.TenantId == _tenant.TenantId
                && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed));

        if (effectiveBranchId.HasValue)
            baseQuery = baseQuery.Where(l => l.Voucher!.BranchId == effectiveBranchId.Value);

        var openingBalance = 0m;
        if (filter.FromDate.HasValue)
        {
            openingBalance = R2(await baseQuery
                .Where(l => l.Voucher!.PostingDate < filter.FromDate.Value)
                .SumAsync(l => (decimal?)(l.Debit - l.Credit), ct) ?? 0m);
        }

        var periodQuery = baseQuery;
        if (filter.FromDate.HasValue)
            periodQuery = periodQuery.Where(l => l.Voucher!.PostingDate >= filter.FromDate.Value);
        if (filter.ToDate.HasValue)
            periodQuery = periodQuery.Where(l => l.Voucher!.PostingDate <= filter.ToDate.Value);

        if (search is not null)
        {
            periodQuery = periodQuery.Where(l =>
                l.Voucher!.VoucherNo.Contains(search)
                || l.Voucher.Narration.Contains(search)
                || (l.Memo != null && l.Memo.Contains(search)));
        }

        var totalCount = await periodQuery.CountAsync(ct);
        var totalReceived = totalCount == 0 ? 0m : R2(await periodQuery.SumAsync(x => (decimal?)x.Debit, ct) ?? 0m);
        var totalPaid = totalCount == 0 ? 0m : R2(await periodQuery.SumAsync(x => (decimal?)x.Credit, ct) ?? 0m);
        var closingBalance = R2(openingBalance + totalReceived - totalPaid);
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
                .SumAsync(l => (decimal?)(l.Debit - l.Credit), ct) ?? 0m;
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
                l.Voucher.Status,
                l.Voucher.BranchId,
                BranchName = l.Voucher.Branch != null ? l.Voucher.Branch.NameEn : "-",
                Narration = !string.IsNullOrWhiteSpace(l.Memo) ? l.Memo! : l.Voucher.Narration,
                l.Debit,
                l.Credit
            })
            .ToListAsync(ct);

        var entries = new List<CashBookEntryDto>(rawRows.Count);
        foreach (var r in rawRows)
        {
            var dr = R2(r.Debit);
            var cr = R2(r.Credit);
            running = R2(running + dr - cr);
            entries.Add(new CashBookEntryDto(
                r.VoucherId,
                r.PostingDate,
                r.VoucherNo,
                r.VoucherType.ToString(),
                r.Status.ToString(),
                r.BranchId,
                r.BranchName,
                r.Narration,
                dr,
                cr,
                running));
        }

        return new CashBookResultDto(
            Success: true,
            Error: null,
            StatusCode: 200,
            OrgName: orgName,
            CashAccountCode: cashAcc.AccountCode,
            CashAccountName: cashAcc.NameEn,
            SelectedBranchId: effectiveBranchId,
            FromDate: filter.FromDate,
            ToDate: filter.ToDate,
            Search: search,
            IsBranchLocked: IsBranchLocked,
            OpeningBalance: openingBalance,
            TotalReceived: totalReceived,
            TotalPaid: totalPaid,
            ClosingBalance: closingBalance,
            TotalCount: totalCount,
            Page: page,
            PageSize: pageSize,
            TotalPages: totalPages,
            Entries: entries,
            Branches: branches);
    }

    public async Task<GeneralLedgerResultDto> GetGeneralLedgerAsync(GeneralLedgerFilterRequest filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 200);
        var search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim();
        var requestedCode = string.IsNullOrWhiteSpace(filter.AccountCode) ? null : filter.AccountCode.Trim();

        var (orgName, branches) = await LoadTenantAndBranchesAsync(ct);

        var coaList = await _db.ChartOfAccounts.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId && c.IsActive)
            .OrderBy(c => c.AccountCode)
            .ToListAsync(ct);

        GeneralLedgerResultDto Fail(
            int statusCode,
            string error,
            Guid? selectedBranchId = null,
            List<GeneralLedgerAccountSummaryDto>? accounts = null,
            GeneralLedgerAccountSummaryDto? selectedAccount = null) => new(
            Success: false,
            Error: error,
            StatusCode: statusCode,
            OrgName: orgName,
            SelectedAccount: selectedAccount,
            SelectedBranchId: selectedBranchId,
            FromDate: filter.FromDate,
            ToDate: filter.ToDate,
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
            Accounts: accounts ?? new List<GeneralLedgerAccountSummaryDto>(),
            Branches: branches);

        var validation = await ValidateBranchAndDatesAsync(filter.BranchId, filter.FromDate, filter.ToDate, ct);
        if (!validation.Ok)
            return Fail(validation.StatusCode, validation.Error!, validation.EffectiveBranchId);

        var effectiveBranchId = validation.EffectiveBranchId;

        var coaSumsQuery = _db.VoucherLines.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId
                && l.Voucher != null
                && l.Voucher.TenantId == _tenant.TenantId
                && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed));

        if (effectiveBranchId.HasValue)
            coaSumsQuery = coaSumsQuery.Where(l => l.Voucher!.BranchId == effectiveBranchId.Value);

        if (filter.ToDate.HasValue)
            coaSumsQuery = coaSumsQuery.Where(l => l.Voucher!.PostingDate <= filter.ToDate.Value);

        var rawSums = await coaSumsQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId, x => (x.Dr, x.Cr), ct);

        var accountSummaries = coaList.Select(a =>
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

        if (accountSummaries.Count == 0)
            return Fail(400, "Accounting configuration incomplete: no active Chart of Accounts entries found.", effectiveBranchId, accountSummaries);

        GeneralLedgerAccountSummaryDto? selectedAcc;
        if (requestedCode is not null)
        {
            selectedAcc = accountSummaries.FirstOrDefault(a =>
                string.Equals(a.AccountCode, requestedCode, StringComparison.OrdinalIgnoreCase));
            if (selectedAcc is null)
                return Fail(400, $"Ledger account '{requestedCode}' was not found or is inactive.", effectiveBranchId, accountSummaries);
        }
        else
        {
            selectedAcc = accountSummaries.FirstOrDefault(a => a.AccountCode == CashAccountCode)
                ?? accountSummaries.First();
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
        if (filter.FromDate.HasValue)
        {
            openingBalance = R2(await baseQuery
                .Where(l => l.Voucher!.PostingDate < filter.FromDate.Value)
                .SumAsync(l => (decimal?)(isDebitNormal ? (l.Debit - l.Credit) : (l.Credit - l.Debit)), ct) ?? 0m);
        }

        var periodQuery = baseQuery;
        if (filter.FromDate.HasValue)
            periodQuery = periodQuery.Where(l => l.Voucher!.PostingDate >= filter.FromDate.Value);
        if (filter.ToDate.HasValue)
            periodQuery = periodQuery.Where(l => l.Voucher!.PostingDate <= filter.ToDate.Value);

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

        return new GeneralLedgerResultDto(
            Success: true,
            Error: null,
            StatusCode: 200,
            OrgName: orgName,
            SelectedAccount: selectedAcc,
            SelectedBranchId: effectiveBranchId,
            FromDate: filter.FromDate,
            ToDate: filter.ToDate,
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
            Accounts: accountSummaries,
            Branches: branches);
    }

    public async Task<CreateCoaResultDto> CreateCoaAccountAsync(CreateCoaRequest request, CancellationToken ct = default)
    {
        var code = (request.AccountCode ?? string.Empty).Trim();
        var nameEn = (request.NameEn ?? string.Empty).Trim();
        var nameBn = string.IsNullOrWhiteSpace(request.NameBn) ? nameEn : request.NameBn.Trim();

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(nameEn))
            return new CreateCoaResultDto(false, "Account code and name are required.", 400);

        if (code.Length > 20 || nameEn.Length > 160 || nameBn.Length > 160)
            return new CreateCoaResultDto(false, "Account code or name exceeds maximum allowed length.", 400);

        if (!Enum.IsDefined(request.Category))
            return new CreateCoaResultDto(false, "Invalid account category.", 400);

        if (await _db.ChartOfAccounts.AsNoTracking().AnyAsync(c => c.TenantId == _tenant.TenantId && c.AccountCode == code, ct))
            return new CreateCoaResultDto(false, $"Account code {code} already exists.", 409, AccountCode: code);

        var coa = new ChartOfAccount
        {
            TenantId = _tenant.TenantId,
            AccountCode = code,
            NameEn = nameEn,
            NameBn = nameBn,
            Category = request.Category,
            IsSystemAccount = false,
            IsActive = true
        };

        _db.ChartOfAccounts.Add(coa);
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = _tenant.BranchId ?? Guid.Empty,
            Module = "Accounts & Finance",
            Action = "Added COA Account",
            RefId = code,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
            Details = $"Added {code} — {nameEn} ({request.Category})"
        });

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsCoaUniqueConflict(ex))
        {
            return new CreateCoaResultDto(false, $"Account code {code} already exists.", 409, AccountCode: code);
        }

        return new CreateCoaResultDto(true, null, 200, coa.Id, coa.AccountCode, coa.NameEn, coa.Category.ToString());
    }

    private static bool IsCoaUniqueConflict(Exception ex)
    {
        for (var cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is SqlException sqlEx && (sqlEx.Number == 2601 || sqlEx.Number == 2627))
                return true;
        }
        return false;
    }
}
