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

    public async Task<VoucherRegisterResultDto> GetVouchersAsync(VoucherFilterRequest filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim();

        var (orgName, branches) = await LoadTenantAndBranchesAsync(ct);

        var accounts = await _db.ChartOfAccounts.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId && c.IsActive)
            .OrderBy(c => c.AccountCode)
            .Select(c => new GeneralLedgerAccountSummaryDto(
                c.Id,
                c.AccountCode,
                c.NameEn,
                c.NameBn,
                c.Category,
                c.Category == AccountCategory.Asset || c.Category == AccountCategory.Expense,
                c.IsSystemAccount,
                c.IsActive,
                0m))
            .ToListAsync(ct);

        VoucherRegisterResultDto Fail(int statusCode, string error, Guid? selectedBranchId = null) => new(
            Success: false,
            Error: error,
            StatusCode: statusCode,
            OrgName: orgName,
            SelectedBranchId: selectedBranchId,
            SelectedVoucherType: filter.VoucherType,
            SelectedStatus: filter.Status,
            FromDate: filter.FromDate,
            ToDate: filter.ToDate,
            Search: search,
            IsBranchLocked: IsBranchLocked,
            TotalCount: 0,
            Page: page,
            PageSize: pageSize,
            TotalPages: 0,
            Vouchers: new List<VoucherListItemDto>(),
            Accounts: accounts,
            Branches: branches);

        var validation = await ValidateBranchAndDatesAsync(filter.BranchId, filter.FromDate, filter.ToDate, ct);
        if (!validation.Ok)
            return Fail(validation.StatusCode, validation.Error!, validation.EffectiveBranchId);

        var effectiveBranchId = validation.EffectiveBranchId;

        var q = _db.Vouchers.AsNoTracking()
            .Where(v => v.TenantId == _tenant.TenantId);

        if (effectiveBranchId.HasValue)
            q = q.Where(v => v.BranchId == effectiveBranchId.Value);

        if (filter.VoucherType.HasValue)
            q = q.Where(v => v.VoucherType == filter.VoucherType.Value);

        if (filter.Status.HasValue)
            q = q.Where(v => v.Status == filter.Status.Value);

        if (filter.FromDate.HasValue)
            q = q.Where(v => v.PostingDate >= filter.FromDate.Value);

        if (filter.ToDate.HasValue)
            q = q.Where(v => v.PostingDate <= filter.ToDate.Value);

        if (search is not null)
        {
            q = q.Where(v =>
                v.VoucherNo.Contains(search)
                || (v.ReferenceNo != null && v.ReferenceNo.Contains(search))
                || v.Narration.Contains(search)
                || v.PostedBy.Contains(search));
        }

        var totalCount = await q.CountAsync(ct);
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);
        if (totalPages > 0 && page > totalPages)
            page = totalPages;

        var vouchers = await q
            .Include(v => v.Branch)
            .Include(v => v.Lines).ThenInclude(l => l.Account)
            .OrderByDescending(v => v.PostingDate)
            .ThenByDescending(v => v.CreatedAtUtc)
            .ThenByDescending(v => v.VoucherNo)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(v => new VoucherListItemDto(
                v.Id,
                v.VoucherNo,
                v.VoucherType.ToString(),
                v.PostingDate,
                v.BranchId,
                v.Branch != null ? v.Branch.BranchCode : "-",
                v.Branch != null ? v.Branch.NameEn : "-",
                v.Narration,
                v.ReferenceNo,
                v.TotalDebit,
                v.TotalCredit,
                v.Status.ToString(),
                v.PostedBy,
                v.ReversedVoucherId,
                v.ReversalReason,
                v.Lines.OrderBy(l => l.Id).Select(l => new VoucherLineDto(
                    l.AccountId,
                    l.Account != null ? l.Account.AccountCode : string.Empty,
                    l.Account != null ? l.Account.NameEn : string.Empty,
                    l.Debit,
                    l.Credit,
                    l.Memo)).ToList()))
            .ToListAsync(ct);

        return new VoucherRegisterResultDto(
            Success: true,
            Error: null,
            StatusCode: 200,
            OrgName: orgName,
            SelectedBranchId: effectiveBranchId,
            SelectedVoucherType: filter.VoucherType,
            SelectedStatus: filter.Status,
            FromDate: filter.FromDate,
            ToDate: filter.ToDate,
            Search: search,
            IsBranchLocked: IsBranchLocked,
            TotalCount: totalCount,
            Page: page,
            PageSize: pageSize,
            TotalPages: totalPages,
            Vouchers: vouchers,
            Accounts: accounts,
            Branches: branches);
    }

    private async Task<(bool Ok, int StatusCode, string? Error, string Narration, string? ReferenceNo, decimal TotalDr, decimal TotalCr, List<VoucherLine> Lines)> ValidateVoucherRequestAsync(
        CreateVoucherRequest request,
        Guid? excludeVoucherId,
        CancellationToken ct)
    {
        if (!Enum.IsDefined(request.VoucherType))
            return (false, 400, "Invalid voucher type.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        if (request.BranchId == Guid.Empty)
            return (false, 400, "Branch is required.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        if (!CanAccessBranch(request.BranchId))
            return (false, 403, "You are not authorized to access vouchers for another branch.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        var branch = await _db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId && b.Id == request.BranchId, ct);
        if (branch is null || !branch.IsActive)
            return (false, 400, "Selected branch was not found or is inactive.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        var narration = (request.Narration ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(narration) || narration.Length > 500)
            return (false, 400, "Narration is required (max 500 characters).", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        var referenceNo = string.IsNullOrWhiteSpace(request.ReferenceNo) ? null : request.ReferenceNo.Trim();
        if (referenceNo is not null && referenceNo.Length > 64)
            return (false, 400, "Reference number exceeds maximum length (64).", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        if (referenceNo is not null)
        {
            var dupRef = await _db.Vouchers.AsNoTracking()
                .AnyAsync(v => v.TenantId == _tenant.TenantId && v.ReferenceNo == referenceNo && (!excludeVoucherId.HasValue || v.Id != excludeVoucherId.Value), ct);
            if (dupRef)
                return (false, 409, $"Duplicate reference number '{referenceNo}' is not allowed.", string.Empty, null, 0m, 0m, new List<VoucherLine>());
        }

        if (request.Lines is null || request.Lines.Count < 2)
            return (false, 400, "Double-entry voucher requires at least 2 lines.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        var normalizedLines = new List<VoucherLine>();
        foreach (var line in request.Lines)
        {
            if (line.Debit < 0m || line.Credit < 0m)
                return (false, 400, "Voucher line amounts cannot be negative.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

            var dr = R2(line.Debit);
            var cr = R2(line.Credit);
            if (dr == 0m && cr == 0m)
                continue;

            if (dr > 0m && cr > 0m)
                return (false, 400, "A voucher line cannot have both Debit and Credit amounts.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

            if (line.AccountId == Guid.Empty)
                return (false, 400, "Every active voucher line must select a valid GL account.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

            var memo = string.IsNullOrWhiteSpace(line.Memo) ? narration : line.Memo.Trim();
            if (memo.Length > 300)
                memo = memo[..300];

            normalizedLines.Add(new VoucherLine
            {
                TenantId = _tenant.TenantId,
                AccountId = line.AccountId,
                Debit = dr,
                Credit = cr,
                Memo = memo
            });
        }

        if (normalizedLines.Count < 2)
            return (false, 400, "Double-entry voucher requires at least 2 non-zero lines.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        var totalDr = R2(normalizedLines.Sum(l => l.Debit));
        var totalCr = R2(normalizedLines.Sum(l => l.Credit));
        if (totalDr <= 0m || totalDr != totalCr)
            return (false, 400, $"Total Debit ({totalDr:N2}) must equal Total Credit ({totalCr:N2}) and be positive.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        var accountIds = normalizedLines.Select(l => l.AccountId).Distinct().ToList();
        var activeAccounts = await _db.ChartOfAccounts.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId && c.IsActive && accountIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(ct);

        if (activeAccounts.Count != accountIds.Count)
            return (false, 400, "One or more selected GL accounts were not found or are inactive.", string.Empty, null, 0m, 0m, new List<VoucherLine>());

        return (true, 200, null, narration, referenceNo, totalDr, totalCr, normalizedLines);
    }

    public async Task<VoucherOperationResultDto> SaveDraftVoucherAsync(CreateVoucherRequest request, CancellationToken ct = default)
    {
        var check = await ValidateVoucherRequestAsync(request, null, ct);
        if (!check.Ok)
            return new VoucherOperationResultDto(false, check.Error, check.StatusCode);

        var postDate = request.PostingDate.HasValue && request.PostingDate.Value != default
            ? request.PostingDate.Value
            : DateOnly.FromDateTime(DateTime.UtcNow);
        var actor = _tenant.UserName ?? "system";

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var draftNo = await NextDraftVoucherNoAsync(request.VoucherType, ct, 0);
            var voucher = new Voucher
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                VoucherNo = draftNo,
                VoucherType = request.VoucherType,
                PostingDate = postDate,
                Narration = check.Narration,
                ReferenceNo = check.ReferenceNo,
                TotalDebit = check.TotalDr,
                TotalCredit = check.TotalCr,
                Status = VoucherStatus.Draft,
                PostedBy = actor,
                Lines = check.Lines
            };

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                Module = "Accounts & Finance",
                Action = $"Saved Draft {request.VoucherType} Voucher",
                RefId = draftNo,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
                Details = $"Draft {draftNo}: {check.TotalDr:N2} — {check.Narration}"
            };

            _db.Vouchers.Add(voucher);
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("VoucherDraftSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("VoucherDraftSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsVoucherNoUniqueConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("VoucherDraftSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new VoucherOperationResultDto(false, "Unable to allocate a unique draft voucher number. Please retry.", 409);
                    }
                    draftNo = await NextDraftVoucherNoAsync(request.VoucherType, ct, attempt + 1);
                    voucher.VoucherNo = draftNo;
                    audit.RefId = draftNo;
                    audit.Details = $"Draft {draftNo}: {check.TotalDr:N2} — {check.Narration}";
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);

            return new VoucherOperationResultDto(
                Success: true,
                Error: null,
                StatusCode: 200,
                VoucherId: voucher.Id,
                VoucherNo: voucher.VoucherNo,
                TotalDebit: voucher.TotalDebit,
                TotalCredit: voucher.TotalCredit,
                Status: voucher.Status.ToString());
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Concurrent draft voucher save conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<VoucherOperationResultDto> UpdateDraftVoucherAsync(Guid voucherId, CreateVoucherRequest request, CancellationToken ct = default)
    {
        var check = await ValidateVoucherRequestAsync(request, voucherId, ct);
        if (!check.Ok)
            return new VoucherOperationResultDto(false, check.Error, check.StatusCode);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            if (_db.Database.IsSqlServer())
            {
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT TOP 1 Id FROM Vouchers WITH (UPDLOCK, ROWLOCK) WHERE Id = {voucherId} AND TenantId = {_tenant.TenantId}",
                    ct);
            }

            var voucher = await _db.Vouchers
                .Include(v => v.Lines)
                .FirstOrDefaultAsync(v => v.TenantId == _tenant.TenantId && v.Id == voucherId, ct);

            if (voucher is null)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "Voucher not found.", 404);
            }

            if (!CanAccessBranch(voucher.BranchId))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "You are not authorized to edit vouchers in another branch.", 403);
            }

            if (voucher.Status != VoucherStatus.Draft)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, $"Only Draft vouchers can be edited (current status: {voucher.Status}).", 400);
            }

            voucher.BranchId = request.BranchId;
            voucher.VoucherType = request.VoucherType;
            voucher.PostingDate = request.PostingDate.HasValue && request.PostingDate.Value != default
                ? request.PostingDate.Value
                : voucher.PostingDate;
            voucher.Narration = check.Narration;
            voucher.ReferenceNo = check.ReferenceNo;
            voucher.TotalDebit = check.TotalDr;
            voucher.TotalCredit = check.TotalCr;

            _db.VoucherLines.RemoveRange(voucher.Lines);
            foreach (var l in check.Lines)
            {
                l.VoucherId = voucher.Id;
                _db.VoucherLines.Add(l);
            }

            var actor = _tenant.UserName ?? "system";
            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = voucher.BranchId,
                Module = "Accounts & Finance",
                Action = "Updated Draft Voucher",
                RefId = voucher.VoucherNo,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
                Details = $"Updated Draft {voucher.VoucherNo}: {check.TotalDr:N2} — {check.Narration}"
            });

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            return new VoucherOperationResultDto(
                Success: true,
                Error: null,
                StatusCode: 200,
                VoucherId: voucher.Id,
                VoucherNo: voucher.VoucherNo,
                TotalDebit: voucher.TotalDebit,
                TotalCredit: voucher.TotalCredit,
                Status: voucher.Status.ToString());
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Draft voucher was modified concurrently. Please refresh and retry.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Concurrent draft voucher edit conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<VoucherOperationResultDto> PostDraftVoucherAsync(Guid voucherId, CancellationToken ct = default)
    {
        var actor = _tenant.UserName ?? "system";
        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            if (_db.Database.IsSqlServer())
            {
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT TOP 1 Id FROM Vouchers WITH (UPDLOCK, ROWLOCK) WHERE Id = {voucherId} AND TenantId = {_tenant.TenantId}",
                    ct);
            }

            var voucher = await _db.Vouchers
                .Include(v => v.Lines)
                .FirstOrDefaultAsync(v => v.TenantId == _tenant.TenantId && v.Id == voucherId, ct);

            if (voucher is null)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "Voucher not found.", 404);
            }

            if (!CanAccessBranch(voucher.BranchId))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "You are not authorized to post vouchers in another branch.", 403);
            }

            if (voucher.Status == VoucherStatus.Reversed)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "Reversed vouchers cannot be posted again.", 400);
            }

            if (voucher.Status != VoucherStatus.Draft)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, $"Only Draft vouchers can be posted (current status: {voucher.Status}).", 400);
            }

            if (string.Equals(voucher.PostedBy, actor, StringComparison.OrdinalIgnoreCase))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "Maker-checker violation: you cannot post a draft voucher you created.", 403);
            }

            var lineInputs = voucher.Lines.Select(l => new VoucherLineInput(l.AccountId, l.Debit, l.Credit, l.Memo)).ToList();
            var check = await ValidateVoucherRequestAsync(
                new CreateVoucherRequest(voucher.BranchId, voucher.VoucherType, voucher.PostingDate, voucher.Narration, voucher.ReferenceNo, lineInputs),
                voucher.Id,
                ct);

            if (!check.Ok)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, check.Error, check.StatusCode);
            }

            var draftNo = voucher.VoucherNo;
            var postedNo = await NextVoucherNoAsync(voucher.VoucherType, ct, 0);
            voucher.VoucherNo = postedNo;
            voucher.Status = VoucherStatus.Posted;
            voucher.PostedBy = actor;
            voucher.TotalDebit = check.TotalDr;
            voucher.TotalCredit = check.TotalCr;

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = voucher.BranchId,
                Module = "Accounts & Finance",
                Action = $"Posted Draft {voucher.VoucherType} Voucher",
                RefId = postedNo,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
                Details = $"Posted draft {draftNo} as {postedNo}: {check.TotalDr:N2} — {voucher.Narration}"
            };
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("VoucherPostDraftSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("VoucherPostDraftSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsVoucherNoUniqueConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("VoucherPostDraftSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new VoucherOperationResultDto(false, "Unable to allocate a unique voucher number. Please retry.", 409);
                    }
                    postedNo = await NextVoucherNoAsync(voucher.VoucherType, ct, attempt + 1);
                    voucher.VoucherNo = postedNo;
                    audit.RefId = postedNo;
                    audit.Details = $"Posted draft {draftNo} as {postedNo}: {check.TotalDr:N2} — {voucher.Narration}";
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);

            return new VoucherOperationResultDto(
                Success: true,
                Error: null,
                StatusCode: 200,
                VoucherId: voucher.Id,
                VoucherNo: voucher.VoucherNo,
                TotalDebit: voucher.TotalDebit,
                TotalCredit: voucher.TotalCredit,
                Status: voucher.Status.ToString());
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Draft voucher was modified concurrently. Please refresh and retry.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Concurrent draft voucher posting conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<VoucherOperationResultDto> PostVoucherAsync(CreateVoucherRequest request, CancellationToken ct = default)
    {
        var check = await ValidateVoucherRequestAsync(request, null, ct);
        if (!check.Ok)
            return new VoucherOperationResultDto(false, check.Error, check.StatusCode);

        var narration = check.Narration;
        var referenceNo = check.ReferenceNo;
        var totalDr = check.TotalDr;
        var totalCr = check.TotalCr;
        var normalizedLines = check.Lines;

        var postDate = request.PostingDate.HasValue && request.PostingDate.Value != default
            ? request.PostingDate.Value
            : DateOnly.FromDateTime(DateTime.UtcNow);
        var actor = _tenant.UserName ?? "system";

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var voucherNo = await NextVoucherNoAsync(request.VoucherType, ct, 0);
            var voucher = new Voucher
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                VoucherNo = voucherNo,
                VoucherType = request.VoucherType,
                PostingDate = postDate,
                Narration = narration,
                ReferenceNo = referenceNo,
                TotalDebit = totalDr,
                TotalCredit = totalCr,
                Status = VoucherStatus.Posted,
                PostedBy = actor,
                Lines = normalizedLines
            };

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                Module = "Accounts & Finance",
                Action = $"Posted {request.VoucherType} Voucher",
                RefId = voucherNo,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
                Details = $"{voucherNo}: {totalDr:N2} — {narration}"
            };

            _db.Vouchers.Add(voucher);
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("VoucherPostSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("VoucherPostSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsVoucherNoUniqueConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("VoucherPostSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new VoucherOperationResultDto(false, "Unable to allocate a unique voucher number under concurrent requests. Please retry.", 409);
                    }
                    voucherNo = await NextVoucherNoAsync(request.VoucherType, ct, attempt + 1);
                    voucher.VoucherNo = voucherNo;
                    audit.RefId = voucherNo;
                    audit.Details = $"{voucherNo}: {totalDr:N2} — {narration}";
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);

            return new VoucherOperationResultDto(
                Success: true,
                Error: null,
                StatusCode: 200,
                VoucherId: voucher.Id,
                VoucherNo: voucher.VoucherNo,
                TotalDebit: voucher.TotalDebit,
                TotalCredit: voucher.TotalCredit,
                Status: voucher.Status.ToString());
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Concurrent voucher posting conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<VoucherOperationResultDto> ReverseVoucherAsync(Guid voucherId, ReverseVoucherRequest request, CancellationToken ct = default)
    {
        var reason = (request.Reason ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
            return new VoucherOperationResultDto(false, "Reversal reason is required (max 500 characters).", 400);

        var actor = _tenant.UserName ?? "system";
        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            if (_db.Database.IsSqlServer())
            {
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT TOP 1 Id FROM Vouchers WITH (UPDLOCK, ROWLOCK) WHERE Id = {voucherId} AND TenantId = {_tenant.TenantId}",
                    ct);
            }

            var orig = await _db.Vouchers
                .Include(v => v.Lines)
                .FirstOrDefaultAsync(v => v.TenantId == _tenant.TenantId && v.Id == voucherId, ct);

            if (orig is null)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "Voucher not found.", 404);
            }

            if (!CanAccessBranch(orig.BranchId))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "You are not authorized to reverse vouchers in another branch.", 403);
            }

            if (orig.Status != VoucherStatus.Posted)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, $"Only Posted vouchers can be reversed (current status: {orig.Status}).", 400);
            }

            if (orig.ReversedVoucherId.HasValue)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "A reversing voucher cannot be reversed.", 400);
            }

            if (string.Equals(orig.PostedBy, actor, StringComparison.OrdinalIgnoreCase))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, "Maker-checker violation: you cannot reverse a voucher you posted.", 403);
            }

            var revNo = await NextVoucherNoAsync(VoucherType.JV, ct, 0);
            var reversing = new Voucher
            {
                TenantId = _tenant.TenantId,
                BranchId = orig.BranchId,
                VoucherNo = revNo,
                VoucherType = VoucherType.JV,
                PostingDate = DateOnly.FromDateTime(DateTime.UtcNow),
                Narration = $"Reversal of {orig.VoucherNo}: {reason}",
                ReferenceNo = orig.VoucherNo,
                TotalDebit = orig.TotalCredit,
                TotalCredit = orig.TotalDebit,
                Status = VoucherStatus.Posted,
                PostedBy = actor,
                ReversedVoucherId = orig.Id,
                Lines = orig.Lines.Select(l => new VoucherLine
                {
                    TenantId = _tenant.TenantId,
                    AccountId = l.AccountId,
                    Debit = l.Credit,
                    Credit = l.Debit,
                    Memo = $"Reversal: {l.Memo}"
                }).ToList()
            };

            orig.Status = VoucherStatus.Reversed;
            orig.ReversalReason = reason;
            orig.ReversedAtUtc = DateTime.UtcNow;

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = orig.BranchId,
                Module = "Accounts & Finance",
                Action = "Reversed Voucher",
                RefId = orig.VoucherNo,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
                Details = $"Reversed {orig.VoucherNo} via {revNo}. Reason: {reason}"
            };

            _db.Vouchers.Add(reversing);
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("VoucherRevSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("VoucherRevSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsVoucherNoUniqueConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("VoucherRevSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new VoucherOperationResultDto(false, "Unable to allocate a unique reversing voucher number. Please retry.", 409);
                    }
                    revNo = await NextVoucherNoAsync(VoucherType.JV, ct, attempt + 1);
                    reversing.VoucherNo = revNo;
                    audit.Details = $"Reversed {orig.VoucherNo} via {revNo}. Reason: {reason}";
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);

            return new VoucherOperationResultDto(
                Success: true,
                Error: null,
                StatusCode: 200,
                VoucherId: orig.Id,
                VoucherNo: orig.VoucherNo,
                ReversingVoucherNo: revNo,
                TotalDebit: reversing.TotalDebit,
                TotalCredit: reversing.TotalCredit,
                Status: VoucherStatus.Reversed.ToString());
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Voucher was modified concurrently. Please refresh and retry.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Concurrent voucher reversal conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<IncomeExpenseResultDto> GetIncomeExpenseAsync(IncomeExpenseFilterRequest filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim();
        var entryTypeFilter = string.IsNullOrWhiteSpace(filter.EntryType) ? null : filter.EntryType.Trim();

        var (orgName, branches) = await LoadTenantAndBranchesAsync(ct);

        var activeCoa = await _db.ChartOfAccounts.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId && c.IsActive)
            .OrderBy(c => c.AccountCode)
            .ToListAsync(ct);

        var incomeAccounts = activeCoa
            .Where(c => c.Category == AccountCategory.Income)
            .Select(c => new GeneralLedgerAccountSummaryDto(c.Id, c.AccountCode, c.NameEn, c.NameBn, c.Category, false, c.IsSystemAccount, c.IsActive, 0m))
            .ToList();

        var expenseAccounts = activeCoa
            .Where(c => c.Category == AccountCategory.Expense)
            .Select(c => new GeneralLedgerAccountSummaryDto(c.Id, c.AccountCode, c.NameEn, c.NameBn, c.Category, true, c.IsSystemAccount, c.IsActive, 0m))
            .ToList();

        var cashBankAccounts = activeCoa
            .Where(c => c.Category == AccountCategory.Asset && (c.AccountCode == "1010" || c.AccountCode == "1020"))
            .Select(c => new GeneralLedgerAccountSummaryDto(c.Id, c.AccountCode, c.NameEn, c.NameBn, c.Category, true, c.IsSystemAccount, c.IsActive, 0m))
            .ToList();

        IncomeExpenseResultDto Fail(int statusCode, string error, Guid? selectedBranchId = null) => new(
            Success: false,
            Error: error,
            StatusCode: statusCode,
            OrgName: orgName,
            SelectedBranchId: selectedBranchId,
            SelectedEntryType: entryTypeFilter,
            SelectedCategoryAccountId: filter.CategoryAccountId,
            FromDate: filter.FromDate,
            ToDate: filter.ToDate,
            Search: search,
            IsBranchLocked: IsBranchLocked,
            TotalIncome: 0m,
            TotalExpense: 0m,
            NetSurplus: 0m,
            TotalCount: 0,
            Page: page,
            PageSize: pageSize,
            TotalPages: 0,
            IncomeCategories: new List<IncomeExpenseCategoryRowDto>(),
            ExpenseCategories: new List<IncomeExpenseCategoryRowDto>(),
            Transactions: new List<IncomeExpenseTxRowDto>(),
            IncomeAccounts: incomeAccounts,
            ExpenseAccounts: expenseAccounts,
            CashBankAccounts: cashBankAccounts,
            Branches: branches);

        var validation = await ValidateBranchAndDatesAsync(filter.BranchId, filter.FromDate, filter.ToDate, ct);
        if (!validation.Ok)
            return Fail(validation.StatusCode, validation.Error!, validation.EffectiveBranchId);

        var effectiveBranchId = validation.EffectiveBranchId;

        if (entryTypeFilter is not null &&
            !entryTypeFilter.Equals("Income", StringComparison.OrdinalIgnoreCase) &&
            !entryTypeFilter.Equals("Expense", StringComparison.OrdinalIgnoreCase))
        {
            return Fail(400, "Entry type filter must be Income or Expense.", effectiveBranchId);
        }

        var summaryLinesQ = _db.VoucherLines.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId
                && l.Voucher != null
                && l.Voucher.TenantId == _tenant.TenantId
                && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed)
                && l.Account != null
                && (l.Account.Category == AccountCategory.Income || l.Account.Category == AccountCategory.Expense));

        if (effectiveBranchId.HasValue)
            summaryLinesQ = summaryLinesQ.Where(l => l.Voucher!.BranchId == effectiveBranchId.Value);
        if (filter.FromDate.HasValue)
            summaryLinesQ = summaryLinesQ.Where(l => l.Voucher!.PostingDate >= filter.FromDate.Value);
        if (filter.ToDate.HasValue)
            summaryLinesQ = summaryLinesQ.Where(l => l.Voucher!.PostingDate <= filter.ToDate.Value);

        var sumsByAcc = await summaryLinesQ
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId, x => (x.Dr, x.Cr), ct);

        var incomeCategories = incomeAccounts.Select(a =>
        {
            sumsByAcc.TryGetValue(a.Id, out var s);
            return new IncomeExpenseCategoryRowDto(a.Id, a.AccountCode, a.NameEn, R2(s.Cr - s.Dr));
        }).ToList();

        var expenseCategories = expenseAccounts.Select(a =>
        {
            sumsByAcc.TryGetValue(a.Id, out var s);
            return new IncomeExpenseCategoryRowDto(a.Id, a.AccountCode, a.NameEn, R2(s.Dr - s.Cr));
        }).ToList();

        var totalIncome = R2(incomeCategories.Sum(x => x.Amount));
        var totalExpense = R2(expenseCategories.Sum(x => x.Amount));
        var netSurplus = R2(totalIncome - totalExpense);

        var txQuery = _db.Vouchers.AsNoTracking()
            .Where(v => v.TenantId == _tenant.TenantId
                && v.Lines.Any(l => l.Account != null && (l.Account.Category == AccountCategory.Income || l.Account.Category == AccountCategory.Expense)));

        if (effectiveBranchId.HasValue)
            txQuery = txQuery.Where(v => v.BranchId == effectiveBranchId.Value);
        if (filter.FromDate.HasValue)
            txQuery = txQuery.Where(v => v.PostingDate >= filter.FromDate.Value);
        if (filter.ToDate.HasValue)
            txQuery = txQuery.Where(v => v.PostingDate <= filter.ToDate.Value);

        if (entryTypeFilter is not null)
        {
            var cat = entryTypeFilter.Equals("Income", StringComparison.OrdinalIgnoreCase)
                ? AccountCategory.Income
                : AccountCategory.Expense;
            txQuery = txQuery.Where(v => v.Lines.Any(l => l.Account != null && l.Account.Category == cat));
        }

        if (filter.CategoryAccountId.HasValue && filter.CategoryAccountId.Value != Guid.Empty)
            txQuery = txQuery.Where(v => v.Lines.Any(l => l.AccountId == filter.CategoryAccountId.Value));

        if (search is not null)
        {
            txQuery = txQuery.Where(v =>
                v.VoucherNo.Contains(search)
                || (v.ReferenceNo != null && v.ReferenceNo.Contains(search))
                || v.Narration.Contains(search)
                || v.PostedBy.Contains(search));
        }

        var totalCount = await txQuery.CountAsync(ct);
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);
        if (totalPages > 0 && page > totalPages)
            page = totalPages;

        var rawVouchers = await txQuery
            .Include(v => v.Branch)
            .Include(v => v.Lines).ThenInclude(l => l.Account)
            .OrderByDescending(v => v.PostingDate)
            .ThenByDescending(v => v.CreatedAtUtc)
            .ThenByDescending(v => v.VoucherNo)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var transactions = rawVouchers.Select(v =>
        {
            var catLine = v.Lines.FirstOrDefault(l => l.Account is not null && (l.Account.Category == AccountCategory.Income || l.Account.Category == AccountCategory.Expense));
            var cbLine = v.Lines.FirstOrDefault(l => l.Account is not null && l.Account.Category == AccountCategory.Asset);
            var isInc = catLine?.Account?.Category == AccountCategory.Income;
            var amt = catLine is not null ? R2(Math.Max(catLine.Debit, catLine.Credit)) : R2(v.TotalDebit);

            return new IncomeExpenseTxRowDto(
                v.Id,
                v.VoucherNo,
                v.PostingDate,
                isInc ? "Income" : "Expense",
                v.BranchId,
                v.Branch?.BranchCode ?? "-",
                v.Branch?.NameEn ?? "-",
                catLine?.Account?.AccountCode ?? "-",
                catLine?.Account?.NameEn ?? "-",
                cbLine?.Account is not null ? $"{cbLine.Account.AccountCode} — {cbLine.Account.NameEn}" : "-",
                v.Narration,
                v.ReferenceNo,
                amt,
                v.Status.ToString(),
                v.PostedBy,
                v.ReversedVoucherId);
        }).ToList();

        return new IncomeExpenseResultDto(
            Success: true,
            Error: null,
            StatusCode: 200,
            OrgName: orgName,
            SelectedBranchId: effectiveBranchId,
            SelectedEntryType: entryTypeFilter,
            SelectedCategoryAccountId: filter.CategoryAccountId,
            FromDate: filter.FromDate,
            ToDate: filter.ToDate,
            Search: search,
            IsBranchLocked: IsBranchLocked,
            TotalIncome: totalIncome,
            TotalExpense: totalExpense,
            NetSurplus: netSurplus,
            TotalCount: totalCount,
            Page: page,
            PageSize: pageSize,
            TotalPages: totalPages,
            IncomeCategories: incomeCategories,
            ExpenseCategories: expenseCategories,
            Transactions: transactions,
            IncomeAccounts: incomeAccounts,
            ExpenseAccounts: expenseAccounts,
            CashBankAccounts: cashBankAccounts,
            Branches: branches);
    }

    public async Task<VoucherOperationResultDto> PostIncomeExpenseAsync(PostIncomeExpenseRequest request, CancellationToken ct = default)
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

        var desc = (request.Description ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(desc) || desc.Length > 500)
            return new VoucherOperationResultDto(false, "Description is required (max 500 characters).", 400);

        var expectedCategory = isIncome ? AccountCategory.Income : AccountCategory.Expense;
        var catAcc = await _db.ChartOfAccounts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.Id == request.CategoryAccountId && c.IsActive, ct);

        if (catAcc is null || catAcc.Category != expectedCategory)
            return new VoucherOperationResultDto(false, $"Selected {(isIncome ? "Income" : "Expense")} category account is invalid or inactive.", 400);

        var cashBankAcc = await _db.ChartOfAccounts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.Id == request.CashBankAccountId && c.IsActive, ct);

        if (cashBankAcc is null || cashBankAcc.Category != AccountCategory.Asset || (cashBankAcc.AccountCode != "1010" && cashBankAcc.AccountCode != "1020"))
            return new VoucherOperationResultDto(false, "Selected Cash/Bank account is invalid or inactive (must be active 1010 or 1020).", 400);

        var voucherType = isIncome ? VoucherType.RV : VoucherType.PV;
        var drId = isIncome ? cashBankAcc.Id : catAcc.Id;
        var crId = isIncome ? catAcc.Id : cashBankAcc.Id;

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
            ? await SaveDraftVoucherAsync(voucherReq, ct)
            : await PostVoucherAsync(voucherReq, ct);
    }

    private async Task<string> NextDraftVoucherNoAsync(VoucherType type, CancellationToken ct, int offset = 0)
    {
        var prefix = $"DRF-{type}-{DateTime.UtcNow.Year}-";
        var seq = await _db.Vouchers.AsNoTracking()
            .CountAsync(v => v.TenantId == _tenant.TenantId && v.VoucherNo.StartsWith(prefix), ct) + 1 + offset;
        var vNo = $"{prefix}{seq:D4}";
        while (await _db.Vouchers.AsNoTracking().AnyAsync(v => v.TenantId == _tenant.TenantId && v.VoucherNo == vNo, ct))
        {
            seq++;
            vNo = $"{prefix}{seq:D4}";
        }
        return vNo;
    }

    private async Task<string> NextVoucherNoAsync(VoucherType type, CancellationToken ct, int offset = 0)
    {
        var prefix = $"{type}-{DateTime.UtcNow.Year}-";
        var seq = await _db.Vouchers.AsNoTracking()
            .CountAsync(v => v.TenantId == _tenant.TenantId && v.VoucherNo.StartsWith(prefix), ct) + 1 + offset;
        var vNo = $"{prefix}{seq:D4}";
        while (await _db.Vouchers.AsNoTracking().AnyAsync(v => v.TenantId == _tenant.TenantId && v.VoucherNo == vNo, ct))
        {
            seq++;
            vNo = $"{prefix}{seq:D4}";
        }
        return vNo;
    }

    private static bool IsVoucherNoUniqueConflict(Exception ex)
    {
        for (var cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is SqlException sqlEx &&
                (sqlEx.Number == 2601 || sqlEx.Number == 2627) &&
                sqlEx.Message.Contains("VoucherNo", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsDeadlockException(Exception ex)
    {
        for (var cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is SqlException sqlEx && sqlEx.Number == 1205)
                return true;
        }
        return false;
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
