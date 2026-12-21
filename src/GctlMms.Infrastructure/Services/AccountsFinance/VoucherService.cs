using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services.AccountsFinance;

public class VoucherService : IVoucherService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IVoucherCoreService _core;

    public VoucherService(AppDbContext db, ITenantContext tenant, IVoucherCoreService core)
    {
        _db = db;
        _tenant = tenant;
        _core = core;
    }

    private bool IsHeadOfficeRole =>
        _tenant.UserRole is AppRoles.Admin or AppRoles.Accountant;

    private bool IsBranchLocked =>
        !IsHeadOfficeRole && _tenant.BranchId.HasValue && _tenant.BranchId.Value != Guid.Empty;

    private bool CanAccessBranch(Guid branchId) =>
        !IsBranchLocked || _tenant.BranchId == branchId;

    public async Task<VoucherRegisterResultDto> GetVouchersAsync(VoucherFilterRequest filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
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

        if (filter.BranchId.HasValue && filter.BranchId.Value != Guid.Empty)
        {
            if (!CanAccessBranch(filter.BranchId.Value))
                return Fail(403, "You are not authorized to access accounting data for another branch.", _tenant.BranchId);

            var branchExists = await _db.Branches.AsNoTracking()
                .AnyAsync(b => b.TenantId == _tenant.TenantId && b.Id == filter.BranchId.Value, ct);
            if (!branchExists)
                return Fail(400, "Selected branch was not found.");
        }

        Guid? effectiveBranchId = IsBranchLocked
            ? _tenant.BranchId!.Value
            : (filter.BranchId.HasValue && filter.BranchId.Value != Guid.Empty ? filter.BranchId.Value : null);

        if (filter.FromDate.HasValue && filter.ToDate.HasValue && filter.FromDate.Value > filter.ToDate.Value)
            return Fail(400, "From Date cannot be later than To Date.", effectiveBranchId);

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

    public async Task<VoucherListItemDto?> GetVoucherByIdAsync(Guid voucherId, CancellationToken ct = default)
    {
        var v = await _db.Vouchers.AsNoTracking()
            .Include(x => x.Branch)
            .Include(x => x.Lines).ThenInclude(l => l.Account)
            .FirstOrDefaultAsync(x => x.TenantId == _tenant.TenantId && x.Id == voucherId, ct);

        if (v is null || !CanAccessBranch(v.BranchId))
            return null;

        return new VoucherListItemDto(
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
                l.Memo)).ToList());
    }

    public Task<VoucherOperationResultDto> SaveDraftVoucherAsync(CreateVoucherRequest request, CancellationToken ct = default) =>
        _core.SaveDraftVoucherAsync(request, ct);

    public Task<VoucherOperationResultDto> UpdateDraftVoucherAsync(Guid voucherId, CreateVoucherRequest request, CancellationToken ct = default) =>
        _core.UpdateDraftVoucherAsync(voucherId, request, ct);

    public Task<VoucherOperationResultDto> PostDraftVoucherAsync(Guid voucherId, CancellationToken ct = default) =>
        _core.PostDraftVoucherAsync(voucherId, ct);

    public Task<VoucherOperationResultDto> PostVoucherAsync(CreateVoucherRequest request, CancellationToken ct = default) =>
        _core.PostVoucherAsync(request, ct);

    public Task<VoucherOperationResultDto> ReverseVoucherAsync(Guid voucherId, ReverseVoucherRequest request, CancellationToken ct = default) =>
        _core.ReverseVoucherAsync(voucherId, request, ct);
}
