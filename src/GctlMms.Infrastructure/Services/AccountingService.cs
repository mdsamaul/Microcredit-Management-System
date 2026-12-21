using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services.AccountsFinance;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public class AccountingService : IAccountingService
{
    private const string CashAccountCode = "1010";
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IVoucherService _voucherService;

    public AccountingService(AppDbContext db, ITenantContext tenant)
        : this(db, tenant, new VoucherService(db, tenant, new VoucherCoreService(db, tenant)))
    {
    }

    public AccountingService(AppDbContext db, ITenantContext tenant, IVoucherService voucherService)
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

    public Task<VoucherRegisterResultDto> GetVouchersAsync(VoucherFilterRequest filter, CancellationToken ct = default) =>
        _voucherService.GetVouchersAsync(filter, ct);

    public Task<VoucherOperationResultDto> SaveDraftVoucherAsync(CreateVoucherRequest request, CancellationToken ct = default) =>
        _voucherService.SaveDraftVoucherAsync(request, ct);

    public Task<VoucherOperationResultDto> UpdateDraftVoucherAsync(Guid voucherId, CreateVoucherRequest request, CancellationToken ct = default) =>
        _voucherService.UpdateDraftVoucherAsync(voucherId, request, ct);

    public Task<VoucherOperationResultDto> PostDraftVoucherAsync(Guid voucherId, CancellationToken ct = default) =>
        _voucherService.PostDraftVoucherAsync(voucherId, ct);

    public Task<VoucherOperationResultDto> PostVoucherAsync(CreateVoucherRequest request, CancellationToken ct = default) =>
        _voucherService.PostVoucherAsync(request, ct);

    public Task<VoucherOperationResultDto> ReverseVoucherAsync(Guid voucherId, ReverseVoucherRequest request, CancellationToken ct = default) =>
        _voucherService.ReverseVoucherAsync(voucherId, request, ct);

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

    public async Task<BankTransactionsResultDto> GetBankTransactionsAsync(BankTransactionFilterRequest filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim();
        var txTypeFilter = string.IsNullOrWhiteSpace(filter.TxType) ? null : filter.TxType.Trim();

        var (orgName, branches) = await LoadTenantAndBranchesAsync(ct);

        BankTransactionsResultDto Fail(int statusCode, string error, Guid? selectedBranchId = null, List<BankAccountSummaryDto>? bankAccounts = null) => new(
            Success: false,
            Error: error,
            StatusCode: statusCode,
            OrgName: orgName,
            SelectedBranchId: selectedBranchId,
            SelectedTxType: txTypeFilter,
            FromDate: filter.FromDate,
            ToDate: filter.ToDate,
            Search: search,
            IsBranchLocked: IsBranchLocked,
            TotalCount: 0,
            Page: page,
            PageSize: pageSize,
            TotalPages: 0,
            GlBankBalance: 0m,
            AllocatedSubledgerBalance: 0m,
            UnallocatedReconciliationBalance: 0m,
            BankAccounts: bankAccounts ?? new List<BankAccountSummaryDto>(),
            Transactions: new List<BankTransactionRowDto>(),
            Branches: branches);

        var validation = await ValidateBranchAndDatesAsync(filter.BranchId, filter.FromDate, filter.ToDate, ct);
        if (!validation.Ok)
            return Fail(validation.StatusCode, validation.Error!, validation.EffectiveBranchId);

        var effectiveBranchId = validation.EffectiveBranchId;

        if (txTypeFilter is not null &&
            !txTypeFilter.Equals("Deposit", StringComparison.OrdinalIgnoreCase) &&
            !txTypeFilter.Equals("Withdrawal", StringComparison.OrdinalIgnoreCase) &&
            !txTypeFilter.Equals("Transfer", StringComparison.OrdinalIgnoreCase) &&
            !txTypeFilter.Equals("Reversal", StringComparison.OrdinalIgnoreCase))
        {
            return Fail(400, "Transaction type filter must be Deposit, Withdrawal, Transfer, or Reversal.", effectiveBranchId);
        }

        var cashAcc = await _db.ChartOfAccounts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.AccountCode == CashAccountCode, ct);
        var bankAcc = await _db.ChartOfAccounts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.AccountCode == "1020", ct);

        if (cashAcc is null || !cashAcc.IsActive || bankAcc is null || !bankAcc.IsActive)
            return Fail(400, "Accounting configuration incomplete: active GL accounts 1010 (Cash) and 1020 (Bank) are required.", effectiveBranchId);

        var (allBankDefs, allTxs, glBankBalance) = await ComputeBankStateInternalAsync(effectiveBranchId, branches.Select(b => b.Id).ToList(), bankAcc.Id, ct);

        var authorizedBranchIds = branches.Select(b => b.Id).ToHashSet();
        var visibleBanks = effectiveBranchId.HasValue
            ? allBankDefs.Where(b => b.BranchId == effectiveBranchId.Value).ToList()
            : allBankDefs.Where(b => authorizedBranchIds.Contains(b.BranchId)).ToList();

        var allocatedSubledgerBalance = R2(visibleBanks.Sum(b => b.Balance));
        var unallocatedReconciliationBalance = R2(glBankBalance - allocatedSubledgerBalance);

        var filteredTxs = allTxs.AsEnumerable();
        if (effectiveBranchId.HasValue)
            filteredTxs = filteredTxs.Where(t => t.BranchId == effectiveBranchId.Value);
        else
            filteredTxs = filteredTxs.Where(t => authorizedBranchIds.Contains(t.BranchId));

        if (txTypeFilter is not null)
            filteredTxs = filteredTxs.Where(t => string.Equals(t.TxType, txTypeFilter, StringComparison.OrdinalIgnoreCase));
        if (filter.FromDate.HasValue)
            filteredTxs = filteredTxs.Where(t => t.Date >= filter.FromDate.Value);
        if (filter.ToDate.HasValue)
            filteredTxs = filteredTxs.Where(t => t.Date <= filter.ToDate.Value);
        if (search is not null)
        {
            filteredTxs = filteredTxs.Where(t =>
                t.VoucherNo.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (t.ReferenceNo != null && t.ReferenceNo.Contains(search, StringComparison.OrdinalIgnoreCase))
                || t.BankName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || t.Remarks.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        var matchedList = filteredTxs.ToList();
        var totalCount = matchedList.Count;
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);
        if (totalPages > 0 && page > totalPages)
            page = totalPages;

        var pagedTxs = matchedList
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new BankTransactionsResultDto(
            Success: true,
            Error: null,
            StatusCode: 200,
            OrgName: orgName,
            SelectedBranchId: effectiveBranchId,
            SelectedTxType: txTypeFilter,
            FromDate: filter.FromDate,
            ToDate: filter.ToDate,
            Search: search,
            IsBranchLocked: IsBranchLocked,
            TotalCount: totalCount,
            Page: page,
            PageSize: pageSize,
            TotalPages: totalPages,
            GlBankBalance: glBankBalance,
            AllocatedSubledgerBalance: allocatedSubledgerBalance,
            UnallocatedReconciliationBalance: unallocatedReconciliationBalance,
            BankAccounts: visibleBanks,
            Transactions: pagedTxs,
            Branches: branches);
    }

    public async Task<VoucherOperationResultDto> PostBankTransactionAsync(PostBankTransactionRequest request, CancellationToken ct = default)
    {
        var txNorm = (request.TxType ?? string.Empty).Trim();
        var isDeposit = txNorm.Equals("Deposit", StringComparison.OrdinalIgnoreCase);
        var isWithdrawal = txNorm.Equals("Withdrawal", StringComparison.OrdinalIgnoreCase);
        var isTransfer = txNorm.Equals("Transfer", StringComparison.OrdinalIgnoreCase);
        if (!isDeposit && !isWithdrawal && !isTransfer)
            return new VoucherOperationResultDto(false, "Transaction type must be Deposit, Withdrawal, or Transfer.", 400);

        if (request.Amount <= 0m)
            return new VoucherOperationResultDto(false, "Amount must be greater than zero.", 400);

        var amt = R2(request.Amount);
        if (amt <= 0m)
            return new VoucherOperationResultDto(false, "Amount must be greater than zero.", 400);

        var cleanRemarks = (request.Remarks ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanRemarks) || cleanRemarks.Length > 400)
            return new VoucherOperationResultDto(false, "Reference / Remarks is required (max 400 characters).", 400);

        var cashAcc = await _db.ChartOfAccounts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.AccountCode == CashAccountCode, ct);
        var bankAcc = await _db.ChartOfAccounts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.AccountCode == "1020", ct);

        if (cashAcc is null || !cashAcc.IsActive || bankAcc is null || !bankAcc.IsActive)
            return new VoucherOperationResultDto(false, "Accounting configuration incomplete: active GL accounts 1010 (Cash) and 1020 (Bank) are required.", 400);

        var srcCode = (request.PrimaryBankCode ?? string.Empty).Trim();
        var srcBank = await _db.BankAccounts.AsNoTracking()
            .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId && b.Code == srcCode, ct);
        if (srcBank is null || !srcBank.IsActive)
            return new VoucherOperationResultDto(false, "Selected primary bank account was not found or is inactive.", 400);

        if (!srcBank.IsVerified)
            return new VoucherOperationResultDto(false, $"Bank account '{srcBank.BankName}' is pending verification and cannot be used for financial posting.", 400);

        if (!CanAccessBranch(srcBank.BranchId))
            return new VoucherOperationResultDto(false, "You are not authorized to post bank transactions for another branch.", 403);

        var bankTxDate = request.TxDate.HasValue && request.TxDate.Value != default
            ? request.TxDate.Value
            : DateOnly.FromDateTime(DateTime.UtcNow);

        BankAccount? dstBank = null;
        if (isTransfer)
        {
            var dstCode = (request.DestBankCode ?? string.Empty).Trim();
            dstBank = await _db.BankAccounts.AsNoTracking()
                .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId && b.Code == dstCode, ct);
            if (dstBank is null || !dstBank.IsActive || dstBank.Id == srcBank.Id)
                return new VoucherOperationResultDto(false, "Select a different active destination bank account for Inter-Bank Transfer.", 400);

            if (!dstBank.IsVerified)
                return new VoucherOperationResultDto(false, $"Destination bank account '{dstBank.BankName}' is pending verification and cannot be used for financial posting.", 400);

            if (!CanAccessBranch(dstBank.BranchId))
                return new VoucherOperationResultDto(false, "You are not authorized to transfer funds to a bank account in another branch.", 403);

            // Fail closed on cross-branch transfers when no inter-branch Due-To/Due-From GL accounts exist.
            if (srcBank.BranchId != dstBank.BranchId)
                return new VoucherOperationResultDto(false, "Cross-branch inter-bank transfers are not permitted because inter-branch Due-To/Due-From GL accounts are not configured.", 400);
        }

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(_db, _tenant.TenantId, srcBank.BranchId, bankTxDate, ct);
            if (!dateLock.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new VoucherOperationResultDto(false, dateLock.ErrorMessage!, dateLock.StatusCode);
            }

            var lockIds = dstBank is not null
                ? new[] { srcBank.Id, dstBank.Id }.Distinct().OrderBy(id => id).ToList()
                : new List<Guid> { srcBank.Id };
            await LockBankAccountsAsync(lockIds, ct);

            var srcBalance = await GetBankAccountBalanceInternalAsync(srcBank.Id, ct);

            Guid drId, crId;
            string desc;

            if (isTransfer)
            {
                if (!request.SaveAsDraft && amt > srcBalance)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new VoucherOperationResultDto(false, $"Insufficient source bank balance ({srcBank.BankName}: ৳ {srcBalance:N2}).", 400);
                }

                drId = bankAcc.Id;
                crId = bankAcc.Id;
                desc = $"Inter-Bank Transfer {srcBank.BankName} -> {dstBank!.BankName}: {cleanRemarks}";
            }
            else
            {
                if (isWithdrawal && !request.SaveAsDraft && amt > srcBalance)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new VoucherOperationResultDto(false, $"Insufficient bank account balance ({srcBank.BankName}: ৳ {srcBalance:N2}).", 400);
                }

                drId = isDeposit ? bankAcc.Id : cashAcc.Id;
                crId = isDeposit ? cashAcc.Id : bankAcc.Id;
                desc = isDeposit
                    ? $"Bank Deposit to {srcBank.BankName}: {cleanRemarks}"
                    : $"Bank Withdrawal from {srcBank.BankName}: {cleanRemarks}";
            }

            if (desc.Length > 500)
                desc = desc[..500];

            var voucherReq = new CreateVoucherRequest(
                srcBank.BranchId,
                VoucherType.CV,
                request.TxDate,
                desc,
                request.ReferenceNo,
                new List<VoucherLineInput>
                {
                    new(drId, amt, 0m, desc),
                    new(crId, 0m, amt, desc)
                });

            var result = request.SaveAsDraft
                ? await SaveDraftVoucherAsync(voucherReq, ct)
                : await PostVoucherAsync(voucherReq, ct);

            if (!result.Success || !result.VoucherId.HasValue)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return result;
            }

            var postingDate = request.TxDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var subStatus = request.SaveAsDraft ? VoucherStatus.Draft : VoucherStatus.Posted;

            if (isTransfer)
            {
                _db.BankTransactions.Add(new BankTransaction
                {
                    TenantId = _tenant.TenantId,
                    BankAccountId = srcBank.Id,
                    VoucherId = result.VoucherId.Value,
                    BranchId = srcBank.BranchId,
                    CounterpartyBankAccountId = dstBank!.Id,
                    TxType = "TransferOut",
                    PostingDate = postingDate,
                    Debit = 0m,
                    Credit = amt,
                    Status = subStatus,
                    Remarks = cleanRemarks
                });
                _db.BankTransactions.Add(new BankTransaction
                {
                    TenantId = _tenant.TenantId,
                    BankAccountId = dstBank.Id,
                    VoucherId = result.VoucherId.Value,
                    BranchId = dstBank.BranchId,
                    CounterpartyBankAccountId = srcBank.Id,
                    TxType = "TransferIn",
                    PostingDate = postingDate,
                    Debit = amt,
                    Credit = 0m,
                    Status = subStatus,
                    Remarks = cleanRemarks
                });
            }
            else
            {
                _db.BankTransactions.Add(new BankTransaction
                {
                    TenantId = _tenant.TenantId,
                    BankAccountId = srcBank.Id,
                    VoucherId = result.VoucherId.Value,
                    BranchId = srcBank.BranchId,
                    TxType = isDeposit ? "Deposit" : "Withdrawal",
                    PostingDate = postingDate,
                    Debit = isDeposit ? amt : 0m,
                    Credit = isDeposit ? 0m : amt,
                    Status = subStatus,
                    Remarks = cleanRemarks
                });
            }

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);
            return result;
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new VoucherOperationResultDto(false, "Concurrent bank transaction conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<BankAccountOperationResultDto> CreateBankAccountAsync(CreateBankAccountRequest request, CancellationToken ct = default)
    {
        var bankName = (request.BankName ?? string.Empty).Trim();
        var accountNo = (request.AccountNo ?? string.Empty).Trim();
        var branchSub = (request.BranchSub ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(bankName) || bankName.Length > 150)
            return new BankAccountOperationResultDto(false, "Bank name is required (max 150 characters).", 400);
        if (string.IsNullOrWhiteSpace(accountNo) || accountNo.Length > 64)
            return new BankAccountOperationResultDto(false, "Bank account number is required (max 64 characters).", 400);
        if (string.IsNullOrWhiteSpace(branchSub) || branchSub.Length > 150)
            return new BankAccountOperationResultDto(false, "Bank branch / sub-branch name is required (max 150 characters).", 400);

        if (!CanAccessBranch(request.BranchId))
            return new BankAccountOperationResultDto(false, "You are not authorized to create a bank account for another branch.", 403);

        var branch = await _db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId && b.Id == request.BranchId && b.IsActive, ct);
        if (branch is null)
            return new BankAccountOperationResultDto(false, "Selected branch was not found or is inactive.", 400);

        var bankAcc = await _db.ChartOfAccounts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.AccountCode == "1020" && c.IsActive, ct);
        if (bankAcc is null)
            return new BankAccountOperationResultDto(false, "Active GL account 1020 (Cash at Bank) is required.", 400);

        var dupAcct = await _db.BankAccounts.AsNoTracking()
            .AnyAsync(b => b.TenantId == _tenant.TenantId && b.AccountNo == accountNo, ct);
        if (dupAcct)
            return new BankAccountOperationResultDto(false, $"Bank account number '{accountNo}' already exists.", 400);

        var actor = _tenant.UserName ?? "system";
        var existingCount = await _db.BankAccounts.AsNoTracking()
            .CountAsync(b => b.TenantId == _tenant.TenantId, ct);
        var seq = existingCount + 1;
        var code = $"BNK-{seq:D2}";
        while (await _db.BankAccounts.AsNoTracking().AnyAsync(b => b.TenantId == _tenant.TenantId && b.Code == code, ct))
        {
            seq++;
            code = $"BNK-{seq:D2}";
        }

        var entity = new BankAccount
        {
            TenantId = _tenant.TenantId,
            BranchId = branch.Id,
            ChartOfAccountId = bankAcc.Id,
            Code = code,
            BankName = bankName,
            AccountNo = accountNo,
            BranchSub = branchSub,
            IsVerified = request.IsVerified,
            IsActive = true
        };

        _db.BankAccounts.Add(entity);
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = branch.Id,
            Module = "Accounts & Finance",
            Action = "Created Bank Account",
            RefId = code,
            ActorName = actor,
            ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
            Details = $"Registered bank account {code}: {bankName} ({accountNo}, {branchSub}) — Verified={request.IsVerified}"
        });

        await _db.SaveChangesAsync(ct);
        return new BankAccountOperationResultDto(true, null, 200, entity.Id, entity.Code);
    }

    public async Task<BankAccountOperationResultDto> VerifyBankAccountAsync(Guid bankAccountId, CancellationToken ct = default)
    {
        var entity = await _db.BankAccounts
            .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId && b.Id == bankAccountId, ct);
        if (entity is null)
            return new BankAccountOperationResultDto(false, "Bank account not found.", 404);

        if (!CanAccessBranch(entity.BranchId))
            return new BankAccountOperationResultDto(false, "You are not authorized to verify a bank account for another branch.", 403);

        if (!entity.IsActive)
            return new BankAccountOperationResultDto(false, "Inactive bank accounts cannot be verified.", 400);

        if (string.IsNullOrWhiteSpace(entity.BankName) || string.IsNullOrWhiteSpace(entity.AccountNo) || string.IsNullOrWhiteSpace(entity.BranchSub))
            return new BankAccountOperationResultDto(false, "Bank name, account number, and sub-branch are required before verification.", 400);

        if (!entity.IsVerified)
        {
            entity.IsVerified = true;
            var actor = _tenant.UserName ?? "system";
            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = entity.BranchId,
                Module = "Accounts & Finance",
                Action = "Verified Bank Account",
                RefId = entity.Code,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
                Details = $"Verified bank account {entity.Code}: {entity.BankName} ({entity.AccountNo})"
            });
            await _db.SaveChangesAsync(ct);
        }

        return new BankAccountOperationResultDto(true, null, 200, entity.Id, entity.Code);
    }

    private async Task LockBankAccountsAsync(IReadOnlyList<Guid> bankAccountIds, CancellationToken ct)
    {
        if (!_db.Database.IsSqlServer() || bankAccountIds.Count == 0)
            return;

        foreach (var id in bankAccountIds)
        {
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT TOP 1 Id FROM BankAccounts WITH (UPDLOCK, ROWLOCK) WHERE Id = {id} AND TenantId = {_tenant.TenantId}",
                ct);
        }
    }

    private async Task<decimal> GetBankAccountBalanceInternalAsync(Guid bankAccountId, CancellationToken ct)
    {
        var net = await _db.BankTransactions.AsNoTracking()
            .Where(bt => bt.TenantId == _tenant.TenantId
                && bt.BankAccountId == bankAccountId
                && bt.Voucher != null
                && bt.Voucher.TenantId == _tenant.TenantId
                && (bt.Voucher.Status == VoucherStatus.Posted || bt.Voucher.Status == VoucherStatus.Reversed))
            .Select(bt => (decimal?)(bt.Debit - bt.Credit))
            .SumAsync(ct);

        return R2(net ?? 0m);
    }

    private async Task<(List<BankAccountSummaryDto> Accounts, List<BankTransactionRowDto> Transactions, decimal GlBankBalance)> ComputeBankStateInternalAsync(
        Guid? effectiveBranchId,
        List<Guid> authorizedBranchIds,
        Guid glBankAccountId,
        CancellationToken ct)
    {
        var bankAccounts = await _db.BankAccounts.AsNoTracking()
            .Include(b => b.Branch)
            .Where(b => b.TenantId == _tenant.TenantId && b.IsActive)
            .OrderBy(b => b.Code)
            .ToListAsync(ct);

        var allSubRows = await _db.BankTransactions.AsNoTracking()
            .Include(bt => bt.Voucher)
            .Include(bt => bt.BankAccount)
            .Include(bt => bt.CounterpartyBankAccount)
            .Include(bt => bt.Branch)
            .Where(bt => bt.TenantId == _tenant.TenantId
                && bt.Voucher != null
                && bt.Voucher.TenantId == _tenant.TenantId
                && (bt.Voucher.Status == VoucherStatus.Posted || bt.Voucher.Status == VoucherStatus.Reversed || bt.Voucher.Status == VoucherStatus.Draft))
            .OrderByDescending(bt => bt.Voucher!.PostingDate)
            .ThenByDescending(bt => bt.Voucher!.CreatedAtUtc)
            .ThenByDescending(bt => bt.Voucher!.VoucherNo)
            .ToListAsync(ct);

        var balancesByBankId = bankAccounts.ToDictionary(b => b.Id, _ => 0m);
        foreach (var bt in allSubRows)
        {
            var vStatus = bt.Voucher!.Status;
            if ((vStatus == VoucherStatus.Posted || vStatus == VoucherStatus.Reversed) && balancesByBankId.ContainsKey(bt.BankAccountId))
                balancesByBankId[bt.BankAccountId] = R2(balancesByBankId[bt.BankAccountId] + (bt.Debit - bt.Credit));
        }

        var summaries = bankAccounts
            .Select(b => new BankAccountSummaryDto(
                b.Id,
                b.Code,
                b.BankName,
                b.AccountNo,
                b.BranchSub,
                b.Branch?.BranchCode ?? "-",
                b.BranchId,
                balancesByBankId[b.Id],
                b.IsVerified,
                b.IsActive))
            .ToList();

        var bankTxs = new List<BankTransactionRowDto>();
        foreach (var grp in allSubRows.GroupBy(bt => bt.VoucherId))
        {
            var first = grp.First();
            var v = first.Voucher!;
            var brCode = first.Branch?.BranchCode ?? "-";

            var transferOut = grp.FirstOrDefault(x => x.TxType == "TransferOut");
            var transferIn = grp.FirstOrDefault(x => x.TxType == "TransferIn");
            if (transferOut is not null && transferIn is not null)
            {
                bankTxs.Add(new BankTransactionRowDto(
                    v.Id,
                    v.VoucherNo,
                    v.PostingDate,
                    $"{transferOut.BankAccount?.BankName ?? "-"} → {transferIn.BankAccount?.BankName ?? "-"}",
                    "Transfer",
                    v.BranchId,
                    brCode,
                    R2(transferOut.Credit),
                    transferOut.Remarks,
                    v.ReferenceNo,
                    v.Status.ToString(),
                    v.PostedBy,
                    v.ReversedVoucherId));
                continue;
            }

            if (grp.Count() == 2 && grp.All(x => x.TxType == "Reversal"))
            {
                var revOut = grp.FirstOrDefault(x => x.Debit > 0) ?? first;
                var revIn = grp.FirstOrDefault(x => x.Credit > 0) ?? first;
                bankTxs.Add(new BankTransactionRowDto(
                    v.Id,
                    v.VoucherNo,
                    v.PostingDate,
                    $"{revOut.BankAccount?.BankName ?? "-"} ← {revIn.BankAccount?.BankName ?? "-"}",
                    "Reversal",
                    v.BranchId,
                    brCode,
                    R2(revOut.Debit > 0 ? revOut.Debit : revIn.Credit),
                    first.Remarks,
                    v.ReferenceNo,
                    v.Status.ToString(),
                    v.PostedBy,
                    v.ReversedVoucherId));
                continue;
            }

            var amt = R2(first.Debit > 0 ? first.Debit : first.Credit);
            bankTxs.Add(new BankTransactionRowDto(
                v.Id,
                v.VoucherNo,
                v.PostingDate,
                first.BankAccount?.BankName ?? "Cash at Bank",
                first.TxType,
                v.BranchId,
                brCode,
                amt,
                first.Remarks,
                v.ReferenceNo,
                v.Status.ToString(),
                v.PostedBy,
                v.ReversedVoucherId));
        }

        var glQuery = _db.VoucherLines.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId
                && l.AccountId == glBankAccountId
                && l.Voucher != null
                && l.Voucher.TenantId == _tenant.TenantId
                && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed));

        if (effectiveBranchId.HasValue)
            glQuery = glQuery.Where(l => l.Voucher!.BranchId == effectiveBranchId.Value);
        else
            glQuery = glQuery.Where(l => authorizedBranchIds.Contains(l.Voucher!.BranchId));

        var glNet = await glQuery.Select(l => (decimal?)(l.Debit - l.Credit)).SumAsync(ct);

        return (summaries, bankTxs, R2(glNet ?? 0m));
    }

    public async Task<TrialBalanceResultDto> GetTrialBalanceAsync(TrialBalanceFilterRequest filter, CancellationToken ct = default)
    {
        var (orgName, branches) = await LoadTenantAndBranchesAsync(ct);
        var tenantFiscalYear = await _db.Tenants.AsNoTracking()
            .Where(t => t.Id == _tenant.TenantId)
            .Select(t => t.FiscalYear)
            .FirstOrDefaultAsync(ct) ?? "FY 2026-27";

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

        var rawFy = string.IsNullOrWhiteSpace(filter.FiscalYear) ? null : filter.FiscalYear.Trim();
        var selectedFy = rawFy ?? (filter.FromDate.HasValue || filter.ToDate.HasValue ? "ALL" : tenantFiscalYear);

        DateOnly? fyStart = null, fyEnd = null;
        if (!string.Equals(selectedFy, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryParseFiscalYear(selectedFy, out var s, out var e))
            {
                return new TrialBalanceResultDto(
                    false,
                    "Fiscal year must be in 'FY YYYY-YY' format (e.g., FY 2026-27) or 'ALL'.",
                    400,
                    orgName,
                    tenantFiscalYear,
                    selectedFy,
                    fyOptions,
                    null,
                    filter.FromDate,
                    filter.ToDate,
                    filter.IncludeZeroBalances,
                    IsBranchLocked,
                    0m, 0m, 0m, 0m, 0m, 0m,
                    false, 0m,
                    new List<TrialBalanceRowDto>(),
                    branches);
            }
            fyStart = s;
            fyEnd = e;
        }

        var effectiveFrom = filter.FromDate ?? fyStart;
        var effectiveTo = filter.ToDate ?? fyEnd;

        TrialBalanceResultDto Fail(int statusCode, string error, Guid? selectedBranchId = null) => new(
            Success: false,
            Error: error,
            StatusCode: statusCode,
            OrgName: orgName,
            TenantFiscalYear: tenantFiscalYear,
            SelectedFiscalYear: selectedFy,
            FiscalYearOptions: fyOptions,
            SelectedBranchId: selectedBranchId,
            FromDate: effectiveFrom,
            ToDate: effectiveTo,
            IncludeZeroBalances: filter.IncludeZeroBalances,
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

        var validation = await ValidateBranchAndDatesAsync(filter.BranchId, effectiveFrom, effectiveTo, ct);
        if (!validation.Ok)
            return Fail(validation.StatusCode, validation.Error!, validation.EffectiveBranchId);

        var effectiveBranchId = validation.EffectiveBranchId;
        var authorizedBranchIds = branches.Select(b => b.Id).ToList();

        var accounts = await _db.ChartOfAccounts.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId)
            .OrderBy(c => c.AccountCode)
            .ToListAsync(ct);

        if (!accounts.Any(a => a.IsActive))
            return Fail(400, "Accounting configuration incomplete: no active Chart of Accounts found.", effectiveBranchId);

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

        var rows = new List<TrialBalanceRowDto>();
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
            if (!filter.IncludeZeroBalances && !hasActivity)
                continue;

            totOpDr = R2(totOpDr + opDr);
            totOpCr = R2(totOpCr + opCr);
            totPerDr = R2(totPerDr + perDr);
            totPerCr = R2(totPerCr + perCr);
            totClDr = R2(totClDr + clDr);
            totClCr = R2(totClCr + clCr);

            rows.Add(new TrialBalanceRowDto(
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

        var imbalance = R2(Math.Abs(totClDr - totClCr));
        var isBalanced = totClDr == totClCr && totPerDr == totPerCr && totOpDr == totOpCr;

        return new TrialBalanceResultDto(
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
            IncludeZeroBalances: filter.IncludeZeroBalances,
            IsBranchLocked: IsBranchLocked,
            TotalOpeningDebit: totOpDr,
            TotalOpeningCredit: totOpCr,
            TotalPeriodDebit: totPerDr,
            TotalPeriodCredit: totPerCr,
            TotalClosingDebit: totClDr,
            TotalClosingCredit: totClCr,
            IsBalanced: isBalanced,
            ImbalanceAmount: imbalance,
            Rows: rows,
            Branches: branches);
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

        var parts = trimmed.Split('-', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || parts[0].Length != 4 || !int.TryParse(parts[0], out var startYear) || !int.TryParse(parts[1], out var endPart))
            return false;

        var expectedEndTwoDigit = (startYear + 1) % 100;
        if (endPart != startYear + 1 && endPart != expectedEndTwoDigit)
            return false;

        start = new DateOnly(startYear, 7, 1);
        end = new DateOnly(startYear + 1, 6, 30);
        return true;
    }

    public async Task<BalanceSheetResultDto> GetBalanceSheetAsync(BalanceSheetFilterRequest filter, CancellationToken ct = default)
    {
        var (orgName, branches) = await LoadTenantAndBranchesAsync(ct);
        var tenantFiscalYear = await _db.Tenants.AsNoTracking()
            .Where(t => t.Id == _tenant.TenantId)
            .Select(t => t.FiscalYear)
            .FirstOrDefaultAsync(ct) ?? "FY 2026-27";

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

        var rawFy = string.IsNullOrWhiteSpace(filter.FiscalYear) ? null : filter.FiscalYear.Trim();
        var selectedFy = rawFy ?? (filter.AsOfDate.HasValue ? "ALL" : tenantFiscalYear);

        DateOnly? fyEnd = null;
        if (!string.Equals(selectedFy, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryParseFiscalYear(selectedFy, out _, out var e))
            {
                return new BalanceSheetResultDto(
                    false,
                    "Fiscal year must be in 'FY YYYY-YY' format (e.g., FY 2026-27) or 'ALL'.",
                    400,
                    orgName,
                    tenantFiscalYear,
                    selectedFy,
                    fyOptions,
                    null,
                    filter.AsOfDate,
                    filter.IncludeZeroBalances,
                    IsBranchLocked,
                    new List<BalanceSheetAccountRowDto>(),
                    new List<BalanceSheetAccountRowDto>(),
                    new List<BalanceSheetAccountRowDto>(),
                    0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m,
                    false, 0m,
                    branches);
            }
            fyEnd = e;
        }

        var effectiveAsOfDate = filter.AsOfDate ?? fyEnd;

        BalanceSheetResultDto Fail(int statusCode, string error, Guid? selectedBranchId = null) => new(
            Success: false,
            Error: error,
            StatusCode: statusCode,
            OrgName: orgName,
            TenantFiscalYear: tenantFiscalYear,
            SelectedFiscalYear: selectedFy,
            FiscalYearOptions: fyOptions,
            SelectedBranchId: selectedBranchId,
            AsOfDate: effectiveAsOfDate,
            IncludeZeroBalances: filter.IncludeZeroBalances,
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

        var validation = await ValidateBranchAndDatesAsync(filter.BranchId, null, effectiveAsOfDate, ct);
        if (!validation.Ok)
            return Fail(validation.StatusCode, validation.Error!, validation.EffectiveBranchId);

        var effectiveBranchId = validation.EffectiveBranchId;
        var authorizedBranchIds = branches.Select(b => b.Id).ToList();

        var accounts = await _db.ChartOfAccounts.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId)
            .OrderBy(c => c.AccountCode)
            .ToListAsync(ct);

        if (!accounts.Any(a => a.IsActive))
            return Fail(400, "Accounting configuration incomplete: no active Chart of Accounts found.", effectiveBranchId);

        var linesQuery = _db.VoucherLines.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId
                && l.Voucher != null
                && l.Voucher.TenantId == _tenant.TenantId
                && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed));

        if (effectiveBranchId.HasValue)
            linesQuery = linesQuery.Where(l => l.Voucher!.BranchId == effectiveBranchId.Value);
        else
            linesQuery = linesQuery.Where(l => authorizedBranchIds.Contains(l.Voucher!.BranchId));

        if (effectiveAsOfDate.HasValue)
            linesQuery = linesQuery.Where(l => l.Voucher!.PostingDate <= effectiveAsOfDate.Value);

        var sums = await linesQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId, x => (x.Dr, x.Cr), ct);

        var assets = new List<BalanceSheetAccountRowDto>();
        var liabilities = new List<BalanceSheetAccountRowDto>();
        var equity = new List<BalanceSheetAccountRowDto>();
        decimal totalAssets = 0m, totalLiabilities = 0m, totalEquityBase = 0m, totalIncome = 0m, totalExpense = 0m;

        foreach (var a in accounts)
        {
            var hasSum = sums.TryGetValue(a.Id, out var s);
            var dr = hasSum ? R2(s.Dr) : 0m;
            var cr = hasSum ? R2(s.Cr) : 0m;
            var hasActivity = dr != 0m || cr != 0m;

            if (!Enum.IsDefined(typeof(AccountCategory), a.Category))
            {
                if (a.IsActive || hasActivity)
                    return Fail(400, $"Accounting configuration incomplete: account '{a.AccountCode}' has an invalid classification.", effectiveBranchId);
                continue;
            }

            if (!a.IsActive && !hasActivity)
                continue;

            switch (a.Category)
            {
                case AccountCategory.Asset:
                {
                    var bal = R2(dr - cr);
                    totalAssets = R2(totalAssets + bal);
                    if (filter.IncludeZeroBalances || bal != 0m || hasActivity)
                        assets.Add(new BalanceSheetAccountRowDto(a.Id, a.AccountCode, a.NameEn, a.NameBn, a.Category.ToString(), bal));
                    break;
                }
                case AccountCategory.Liability:
                {
                    var bal = R2(cr - dr);
                    totalLiabilities = R2(totalLiabilities + bal);
                    if (filter.IncludeZeroBalances || bal != 0m || hasActivity)
                        liabilities.Add(new BalanceSheetAccountRowDto(a.Id, a.AccountCode, a.NameEn, a.NameBn, a.Category.ToString(), bal));
                    break;
                }
                case AccountCategory.Equity:
                {
                    var bal = R2(cr - dr);
                    totalEquityBase = R2(totalEquityBase + bal);
                    if (filter.IncludeZeroBalances || bal != 0m || hasActivity)
                        equity.Add(new BalanceSheetAccountRowDto(a.Id, a.AccountCode, a.NameEn, a.NameBn, a.Category.ToString(), bal));
                    break;
                }
                case AccountCategory.Income:
                {
                    totalIncome = R2(totalIncome + (cr - dr));
                    break;
                }
                case AccountCategory.Expense:
                {
                    totalExpense = R2(totalExpense + (dr - cr));
                    break;
                }
            }
        }

        var netSurplus = R2(totalIncome - totalExpense);
        var totalEquity = R2(totalEquityBase + netSurplus);
        var totalLiabAndEq = R2(totalLiabilities + totalEquity);
        var imbalance = R2(Math.Abs(totalAssets - totalLiabAndEq));
        var isBalanced = totalAssets == totalLiabAndEq;

        return new BalanceSheetResultDto(
            Success: true,
            Error: null,
            StatusCode: 200,
            OrgName: orgName,
            TenantFiscalYear: tenantFiscalYear,
            SelectedFiscalYear: selectedFy,
            FiscalYearOptions: fyOptions,
            SelectedBranchId: effectiveBranchId,
            AsOfDate: effectiveAsOfDate,
            IncludeZeroBalances: filter.IncludeZeroBalances,
            IsBranchLocked: IsBranchLocked,
            Assets: assets,
            Liabilities: liabilities,
            Equity: equity,
            TotalAssets: totalAssets,
            TotalLiabilities: totalLiabilities,
            TotalEquityBase: totalEquityBase,
            TotalIncome: totalIncome,
            TotalExpense: totalExpense,
            NetSurplus: netSurplus,
            TotalEquity: totalEquity,
            TotalLiabilitiesAndEquity: totalLiabAndEq,
            IsBalanced: isBalanced,
            ImbalanceAmount: imbalance,
            Branches: branches);
    }

    public async Task<CashFlowResultDto> GetCashFlowAsync(CashFlowFilterRequest filter, CancellationToken ct = default)
    {
        var (orgName, branches) = await LoadTenantAndBranchesAsync(ct);
        var tenantFiscalYear = await _db.Tenants.AsNoTracking()
            .Where(t => t.Id == _tenant.TenantId)
            .Select(t => t.FiscalYear)
            .FirstOrDefaultAsync(ct) ?? "FY 2026-27";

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

        var rawFy = string.IsNullOrWhiteSpace(filter.FiscalYear) ? null : filter.FiscalYear.Trim();
        var selectedFy = rawFy ?? (filter.FromDate.HasValue || filter.ToDate.HasValue ? "ALL" : tenantFiscalYear);

        DateOnly? fyStart = null, fyEnd = null;
        if (!string.Equals(selectedFy, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryParseFiscalYear(selectedFy, out var s, out var e))
            {
                return new CashFlowResultDto(
                    false,
                    "Fiscal year must be in 'FY YYYY-YY' format (e.g., FY 2026-27) or 'ALL'.",
                    400,
                    orgName, tenantFiscalYear, selectedFy, fyOptions,
                    null, filter.FromDate, filter.ToDate, filter.IncludeZeroBalances, IsBranchLocked,
                    new List<CashFlowLineItemDto>(), new List<CashFlowLineItemDto>(), new List<CashFlowLineItemDto>(),
                    0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, false, 0m, branches);
            }
            fyStart = s;
            fyEnd = e;
        }

        var effectiveFrom = filter.FromDate ?? fyStart;
        var effectiveTo = filter.ToDate ?? fyEnd;

        CashFlowResultDto Fail(int statusCode, string error, Guid? selectedBranchId = null) => new(
            Success: false,
            Error: error,
            StatusCode: statusCode,
            OrgName: orgName,
            TenantFiscalYear: tenantFiscalYear,
            SelectedFiscalYear: selectedFy,
            FiscalYearOptions: fyOptions,
            SelectedBranchId: selectedBranchId,
            FromDate: effectiveFrom,
            ToDate: effectiveTo,
            IncludeZeroBalances: filter.IncludeZeroBalances,
            IsBranchLocked: IsBranchLocked,
            OperatingActivities: new List<CashFlowLineItemDto>(),
            InvestingActivities: new List<CashFlowLineItemDto>(),
            FinancingActivities: new List<CashFlowLineItemDto>(),
            NetCashFromOperating: 0m,
            NetCashFromInvesting: 0m,
            NetCashFromFinancing: 0m,
            NetChangeInCash: 0m,
            OpeningCashInHand: 0m,
            OpeningCashAtBank: 0m,
            OpeningCashAndEquivalents: 0m,
            ClosingCashInHand: 0m,
            ClosingCashAtBank: 0m,
            ClosingCashAndEquivalents: 0m,
            IsReconciled: false,
            ReconciliationDifference: 0m,
            Branches: branches);

        var validation = await ValidateBranchAndDatesAsync(filter.BranchId, effectiveFrom, effectiveTo, ct);
        if (!validation.Ok)
            return Fail(validation.StatusCode, validation.Error!, validation.EffectiveBranchId);

        var effectiveBranchId = validation.EffectiveBranchId;
        var authorizedBranchIds = branches.Select(b => b.Id).ToList();

        var accounts = await _db.ChartOfAccounts.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId)
            .OrderBy(c => c.AccountCode)
            .ToListAsync(ct);

        var cashAcc = accounts.FirstOrDefault(c => c.AccountCode == CashAccountCode && c.IsActive);
        var bankAcc = accounts.FirstOrDefault(c => c.AccountCode == "1020" && c.IsActive);
        if (cashAcc is null || bankAcc is null)
            return Fail(400, "Accounting configuration incomplete: active GL accounts 1010 (Cash in Hand) and 1020 (Cash at Bank) are required.", effectiveBranchId);

        var cashAccountIds = new HashSet<Guid> { cashAcc.Id, bankAcc.Id };
        var accountMap = accounts.ToDictionary(a => a.Id);

        var baseVouchersQuery = _db.Vouchers.AsNoTracking()
            .Include(v => v.Lines)
            .Where(v => v.TenantId == _tenant.TenantId
                && (v.Status == VoucherStatus.Posted || v.Status == VoucherStatus.Reversed));

        if (effectiveBranchId.HasValue)
            baseVouchersQuery = baseVouchersQuery.Where(v => v.BranchId == effectiveBranchId.Value);
        else
            baseVouchersQuery = baseVouchersQuery.Where(v => authorizedBranchIds.Contains(v.BranchId));

        if (effectiveTo.HasValue)
            baseVouchersQuery = baseVouchersQuery.Where(v => v.PostingDate <= effectiveTo.Value);

        var allEligibleVouchers = await baseVouchersQuery.ToListAsync(ct);

        decimal opCashHand = 0m, opCashBank = 0m, perCashHand = 0m, perCashBank = 0m;
        var flowByAccount = new Dictionary<Guid, decimal>();

        foreach (var v in allEligibleVouchers)
        {
            var isOpening = effectiveFrom.HasValue && v.PostingDate < effectiveFrom.Value;
            decimal vHand = 0m, vBank = 0m;

            foreach (var l in v.Lines)
            {
                if (l.AccountId == cashAcc.Id)
                    vHand = R2(vHand + (l.Debit - l.Credit));
                else if (l.AccountId == bankAcc.Id)
                    vBank = R2(vBank + (l.Debit - l.Credit));
            }

            if (isOpening)
            {
                opCashHand = R2(opCashHand + vHand);
                opCashBank = R2(opCashBank + vBank);
                continue;
            }

            perCashHand = R2(perCashHand + vHand);
            perCashBank = R2(perCashBank + vBank);

            var vCashNet = R2(vHand + vBank);
            if (vCashNet == 0m)
                continue; // Internal cash/bank transfer or non-cash voucher

            foreach (var l in v.Lines)
            {
                if (cashAccountIds.Contains(l.AccountId))
                    continue;

                if (!accountMap.TryGetValue(l.AccountId, out var acc))
                    return Fail(400, $"Accounting configuration incomplete: voucher {v.VoucherNo} references an unknown GL account.", effectiveBranchId);

                if (ClassifyCashFlowActivity(acc) is null)
                    return Fail(400, $"Accounting configuration incomplete: GL account '{acc.AccountCode} — {acc.NameEn}' cannot be reliably classified for Cash Flow Statement.", effectiveBranchId);

                var cashImpact = R2(l.Credit - l.Debit);
                flowByAccount[l.AccountId] = R2(flowByAccount.GetValueOrDefault(l.AccountId) + cashImpact);
            }
        }

        var operating = new List<CashFlowLineItemDto>();
        var investing = new List<CashFlowLineItemDto>();
        var financing = new List<CashFlowLineItemDto>();

        foreach (var a in accounts)
        {
            if (cashAccountIds.Contains(a.Id))
                continue;

            var netFlow = R2(flowByAccount.GetValueOrDefault(a.Id));
            if (netFlow == 0m && (!filter.IncludeZeroBalances || !a.IsActive))
                continue;

            var section = ClassifyCashFlowActivity(a);
            if (section is null)
                return Fail(400, $"Accounting configuration incomplete: GL account '{a.AccountCode} — {a.NameEn}' cannot be reliably classified for Cash Flow Statement.", effectiveBranchId);

            var item = new CashFlowLineItemDto(a.Id, a.AccountCode, a.NameEn, a.NameBn, section, netFlow);
            switch (section)
            {
                case "Operating": operating.Add(item); break;
                case "Investing": investing.Add(item); break;
                case "Financing": financing.Add(item); break;
            }
        }

        var netOperating = R2(operating.Sum(x => x.NetCashFlow));
        var netInvesting = R2(investing.Sum(x => x.NetCashFlow));
        var netFinancing = R2(financing.Sum(x => x.NetCashFlow));
        var netChange = R2(netOperating + netInvesting + netFinancing);

        var opTotal = R2(opCashHand + opCashBank);
        var clCashHand = R2(opCashHand + perCashHand);
        var clCashBank = R2(opCashBank + perCashBank);
        var clTotal = R2(clCashHand + clCashBank);
        var expectedClosing = R2(opTotal + netChange);
        var reconDiff = R2(Math.Abs(clTotal - expectedClosing));

        return new CashFlowResultDto(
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
            IncludeZeroBalances: filter.IncludeZeroBalances,
            IsBranchLocked: IsBranchLocked,
            OperatingActivities: operating,
            InvestingActivities: investing,
            FinancingActivities: financing,
            NetCashFromOperating: netOperating,
            NetCashFromInvesting: netInvesting,
            NetCashFromFinancing: netFinancing,
            NetChangeInCash: netChange,
            OpeningCashInHand: opCashHand,
            OpeningCashAtBank: opCashBank,
            OpeningCashAndEquivalents: opTotal,
            ClosingCashInHand: clCashHand,
            ClosingCashAtBank: clCashBank,
            ClosingCashAndEquivalents: clTotal,
            IsReconciled: reconDiff == 0m,
            ReconciliationDifference: reconDiff,
            Branches: branches);
    }

    private static string? ClassifyCashFlowActivity(ChartOfAccount account)
    {
        if (!Enum.IsDefined(typeof(AccountCategory), account.Category))
            return null;

        if (!int.TryParse(account.AccountCode?.Trim(), out var codeNum))
            return null;

        return account.Category switch
        {
            AccountCategory.Income => "Operating",
            AccountCategory.Expense => "Operating",
            AccountCategory.Equity => "Financing",
            AccountCategory.Asset => codeNum switch
            {
                >= 1500 and <= 1999 => "Investing",
                >= 1030 and <= 1499 => "Operating",
                _ => null
            },
            AccountCategory.Liability => codeNum switch
            {
                >= 2500 and <= 2999 => "Financing",
                >= 2000 and <= 2499 => "Operating",
                _ => null
            },
            _ => null
        };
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
