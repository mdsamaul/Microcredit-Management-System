using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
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

    public async Task<CashBookResultDto> GetCashBookAsync(CashBookFilterRequest filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 200);
        var search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim();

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

        if (filter.BranchId.HasValue && filter.BranchId.Value != Guid.Empty)
        {
            if (!CanAccessBranch(filter.BranchId.Value))
                return Fail(403, "You are not authorized to access the Cash Book for another branch.", _tenant.BranchId);

            var branchExists = await _db.Branches.AsNoTracking()
                .AnyAsync(b => b.TenantId == _tenant.TenantId && b.Id == filter.BranchId.Value, ct);
            if (!branchExists)
                return Fail(400, "Selected branch was not found.", null);
        }

        Guid? effectiveBranchId = IsBranchLocked
            ? _tenant.BranchId!.Value
            : (filter.BranchId.HasValue && filter.BranchId.Value != Guid.Empty ? filter.BranchId.Value : null);

        if (filter.FromDate.HasValue && filter.ToDate.HasValue && filter.FromDate.Value > filter.ToDate.Value)
            return Fail(400, "From Date cannot be later than To Date.", effectiveBranchId);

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
}
