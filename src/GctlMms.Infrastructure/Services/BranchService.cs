using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public sealed class BranchService : IBranchService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public BranchService(AppDbContext db, ITenantContext tenant)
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

    public async Task<BranchListResultDto> GetBranchesAsync(BranchFilterRequest filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize <= 0 ? 10 : filter.PageSize, 1, 100);
        var search = filter.Search?.Trim();
        var status = filter.Status?.Trim().ToLowerInvariant();
        var isLocked = IsBranchLocked;
        var lockedBranchId = _tenant.BranchId;

        var baseQuery = _db.Branches.AsNoTracking();
        if (isLocked && lockedBranchId.HasValue)
        {
            baseQuery = baseQuery.Where(b => b.Id == lockedBranchId.Value);
        }

        // KPI totals across all accessible branches (unfiltered by search/status)
        var allAccessible = await baseQuery
            .OrderBy(b => b.BranchCode)
            .ToListAsync(ct);

        var accessibleIds = allAccessible.Select(b => b.Id).ToList();

        var filteredBranches = allAccessible.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            filteredBranches = filteredBranches.Where(b =>
                b.BranchCode.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                b.ShortCode.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                b.NameEn.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                b.NameBn.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                b.ManagerName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                b.Phone.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                b.Address.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        if (status == "active")
        {
            filteredBranches = filteredBranches.Where(b => b.IsActive);
        }
        else if (status == "inactive")
        {
            filteredBranches = filteredBranches.Where(b => !b.IsActive);
        }

        var filteredList = filteredBranches.ToList();
        var totalCount = filteredList.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var pagedBranches = filteredList
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        // Aggregate metrics for accessible branches
        var memberCounts = await _db.Members.AsNoTracking()
            .Where(m => accessibleIds.Contains(m.BranchId))
            .GroupBy(m => m.BranchId)
            .Select(g => new { BranchId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BranchId, x => x.Count, ct);

        var activeLoanCounts = await _db.Loans.AsNoTracking()
            .Where(l => accessibleIds.Contains(l.BranchId) && l.Status == LoanStatus.Active)
            .GroupBy(l => l.BranchId)
            .Select(g => new { BranchId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BranchId, x => x.Count, ct);

        var outstandingByBranch = await _db.LoanScheduleItems.AsNoTracking()
            .Where(s => s.Loan != null && accessibleIds.Contains(s.Loan.BranchId) && s.Loan.Status == LoanStatus.Active)
            .GroupBy(s => s.Loan!.BranchId)
            .Select(g => new { BranchId = g.Key, Outstanding = g.Sum(x => x.PrincipalDue - x.PrincipalPaid) })
            .ToDictionaryAsync(x => x.BranchId, x => x.Outstanding, ct);

        var savingsByBranch = await _db.SavingsAccounts.AsNoTracking()
            .Where(s => accessibleIds.Contains(s.BranchId))
            .GroupBy(s => s.BranchId)
            .Select(g => new { BranchId = g.Key, Count = g.Count(), Balance = g.Sum(x => x.Balance) })
            .ToDictionaryAsync(x => x.BranchId, x => new { x.Count, x.Balance }, ct);

        var cashAcc = await _db.ChartOfAccounts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.AccountCode == "1010", ct);

        var cashByBranch = cashAcc is null
            ? new Dictionary<Guid, decimal>()
            : await _db.VoucherLines.AsNoTracking()
                .Where(l => l.AccountId == cashAcc.Id && l.Voucher != null && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed) && accessibleIds.Contains(l.Voucher.BranchId))
                .GroupBy(l => l.Voucher!.BranchId)
                .Select(g => new { BranchId = g.Key, Balance = g.Sum(x => x.Debit - x.Credit) })
                .ToDictionaryAsync(x => x.BranchId, x => x.Balance, ct);

        var items = pagedBranches.Select(b =>
        {
            var sav = savingsByBranch.GetValueOrDefault(b.Id);
            return new BranchListItemDto(
                b.Id,
                b.BranchCode,
                b.ShortCode,
                b.NameEn,
                b.NameBn,
                b.Address,
                b.Phone,
                b.ManagerName,
                b.OpenedDate,
                b.IsActive,
                memberCounts.GetValueOrDefault(b.Id, 0),
                activeLoanCounts.GetValueOrDefault(b.Id, 0),
                outstandingByBranch.GetValueOrDefault(b.Id, 0m),
                sav?.Count ?? 0,
                sav?.Balance ?? 0m,
                cashByBranch.GetValueOrDefault(b.Id, 0m));
        }).ToList();

        var totalMembers = memberCounts.Values.Sum();
        var grossPortfolio = outstandingByBranch.Values.Sum();

        return new BranchListResultDto(
            items,
            totalCount,
            page,
            pageSize,
            totalPages,
            allAccessible.Count,
            allAccessible.Count(b => b.IsActive),
            totalMembers,
            grossPortfolio,
            isLocked);
    }

    public async Task<List<BranchDto>> GetAllAccessibleAsync(CancellationToken ct = default)
    {
        var query = _db.Branches.AsNoTracking();
        if (IsBranchLocked && _tenant.BranchId.HasValue)
        {
            query = query.Where(b => b.Id == _tenant.BranchId.Value);
        }

        return await query
            .OrderBy(b => b.BranchCode)
            .Select(b => new BranchDto(
                b.Id, b.BranchCode, b.ShortCode, b.NameEn, b.NameBn,
                b.Address, b.Phone, b.ManagerName, b.OpenedDate, b.IsActive))
            .ToListAsync(ct);
    }

    public async Task<BranchDetailsDto?> GetDetailsAsync(Guid id, CancellationToken ct = default)
    {
        if (!CanAccessBranch(id))
            return null;

        var branch = await _db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        if (branch is null)
            return null;

        var memberCount = await _db.Members.AsNoTracking()
            .CountAsync(m => m.BranchId == id, ct);

        var activeMemberCount = await _db.Members.AsNoTracking()
            .CountAsync(m => m.BranchId == id && m.Status == MemberStatus.Active, ct);

        var activeLoanCount = await _db.Loans.AsNoTracking()
            .CountAsync(l => l.BranchId == id && l.Status == LoanStatus.Active, ct);

        var outstanding = await _db.LoanScheduleItems.AsNoTracking()
            .Where(s => s.Loan != null && s.Loan.BranchId == id && s.Loan.Status == LoanStatus.Active)
            .SumAsync(s => (decimal?)(s.PrincipalDue - s.PrincipalPaid), ct) ?? 0m;

        var savingsAccountCount = await _db.SavingsAccounts.AsNoTracking()
            .CountAsync(s => s.BranchId == id, ct);

        var savingsBalance = await _db.SavingsAccounts.AsNoTracking()
            .Where(s => s.BranchId == id)
            .SumAsync(s => (decimal?)s.Balance, ct) ?? 0m;

        var cashAcc = await _db.ChartOfAccounts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.AccountCode == "1010", ct);

        var cashBalance = cashAcc is null
            ? 0m
            : await _db.VoucherLines.AsNoTracking()
                .Where(l => l.AccountId == cashAcc.Id && l.Voucher != null && (l.Voucher.Status == VoucherStatus.Posted || l.Voucher.Status == VoucherStatus.Reversed) && l.Voucher.BranchId == id)
                .SumAsync(l => (decimal?)(l.Debit - l.Credit), ct) ?? 0m;

        var assignedUsers = await _db.Users.AsNoTracking()
            .Where(u => u.TenantId == _tenant.TenantId && u.BranchId == id)
            .OrderBy(u => u.FullName)
            .Select(u => new BranchAssignedUserDto(
                u.Id,
                u.UserName ?? string.Empty,
                u.FullName,
                u.Email,
                u.IsActive))
            .ToListAsync(ct);

        return new BranchDetailsDto(
            branch.Id,
            branch.BranchCode,
            branch.ShortCode,
            branch.NameEn,
            branch.NameBn,
            branch.Address,
            branch.Phone,
            branch.ManagerName,
            branch.OpenedDate,
            branch.IsActive,
            memberCount,
            activeMemberCount,
            activeLoanCount,
            outstanding,
            savingsAccountCount,
            savingsBalance,
            cashBalance,
            assignedUsers);
    }

    public async Task<BranchOperationResult> CreateAsync(CreateBranchRequest request, CancellationToken ct = default)
    {
        if (IsBranchLocked)
        {
            return new BranchOperationResult(false, "Branch-scoped users cannot create new branches.", 403);
        }

        var shortCode = (request.ShortCode ?? string.Empty).Trim().ToUpperInvariant();
        var nameEn = (request.NameEn ?? string.Empty).Trim();
        var address = (request.Address ?? string.Empty).Trim();
        var managerName = (request.ManagerName ?? string.Empty).Trim();
        var phone = (request.Phone ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(shortCode) || shortCode.Length > 10)
        {
            return new BranchOperationResult(false, "Short Code is required and must be at most 10 characters.", 400);
        }

        if (string.IsNullOrWhiteSpace(nameEn))
        {
            return new BranchOperationResult(false, "Branch Name (English) is required.", 400);
        }

        if (string.IsNullOrWhiteSpace(managerName))
        {
            return new BranchOperationResult(false, "Branch Manager name is required.", 400);
        }

        if (string.IsNullOrWhiteSpace(address))
        {
            return new BranchOperationResult(false, "Branch Address is required.", 400);
        }

        var isAutoCode = string.IsNullOrWhiteSpace(request.BranchCode);
        var branchCode = (request.BranchCode ?? string.Empty).Trim().ToUpperInvariant();
        if (isAutoCode)
        {
            var seq = await _db.Branches.CountAsync(ct) + 1;
            branchCode = $"BR-{seq:D2}";
            while (await _db.Branches.AnyAsync(b => b.BranchCode == branchCode, ct))
            {
                seq++;
                branchCode = $"BR-{seq:D2}";
            }
        }
        else
        {
            if (branchCode.Length > 20)
            {
                return new BranchOperationResult(false, "Branch Code must be at most 20 characters.", 400);
            }

            var codeExists = await _db.Branches.AnyAsync(b => b.BranchCode == branchCode, ct);
            if (codeExists)
            {
                return new BranchOperationResult(false, $"Branch code '{branchCode}' already exists.", 409);
            }
        }

        var shortCodeExists = await _db.Branches.AnyAsync(b => b.ShortCode == shortCode, ct);
        if (shortCodeExists)
        {
            return new BranchOperationResult(false, $"Short code '{shortCode}' already exists.", 409);
        }

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var branch = new Branch
            {
                TenantId = _tenant.TenantId,
                BranchCode = branchCode,
                ShortCode = shortCode,
                NameEn = nameEn,
                NameBn = string.IsNullOrWhiteSpace(request.NameBn) ? nameEn : request.NameBn.Trim(),
                Address = address,
                Phone = phone,
                ManagerName = managerName,
                OpenedDate = request.OpenedDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
                IsActive = true
            };

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = branch.Id,
                Module = "Branch Management",
                Action = "Created Branch",
                RefId = branch.BranchCode,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.Admin,
                Details = $"Created branch {branch.NameEn} ({branch.BranchCode} / {branch.ShortCode})"
            };

            _db.Branches.Add(branch);
            _db.AuditLogs.Add(audit);

            try
            {
                await _db.SaveChangesAsync(ct);
                return new BranchOperationResult(true, null, 201, ToDto(branch));
            }
            catch (DbUpdateException)
            {
                _db.Entry(branch).State = EntityState.Detached;
                _db.Entry(audit).State = EntityState.Detached;

                if (!isAutoCode || attempt == 2)
                {
                    return new BranchOperationResult(false, $"Branch code '{branchCode}' already exists.", 409);
                }

                var seq = await _db.Branches.CountAsync(ct) + 1 + attempt;
                branchCode = $"BR-{seq:D2}";
                while (await _db.Branches.AnyAsync(b => b.BranchCode == branchCode, ct))
                {
                    seq++;
                    branchCode = $"BR-{seq:D2}";
                }
            }
        }

        return new BranchOperationResult(false, $"Branch code '{branchCode}' already exists.", 409);
    }

    public async Task<BranchOperationResult> UpdateAsync(Guid id, UpdateBranchRequest request, CancellationToken ct = default)
    {
        if (!CanAccessBranch(id))
        {
            return new BranchOperationResult(false, "You are not authorized to modify this branch.", 403);
        }

        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (branch is null)
        {
            return new BranchOperationResult(false, "Branch not found.", 404);
        }

        var nameEn = (request.NameEn ?? string.Empty).Trim();
        var address = (request.Address ?? string.Empty).Trim();
        var managerName = (request.ManagerName ?? string.Empty).Trim();
        var phone = (request.Phone ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(nameEn))
        {
            return new BranchOperationResult(false, "Branch Name (English) is required.", 400);
        }

        if (string.IsNullOrWhiteSpace(managerName))
        {
            return new BranchOperationResult(false, "Branch Manager name is required.", 400);
        }

        if (string.IsNullOrWhiteSpace(address))
        {
            return new BranchOperationResult(false, "Branch Address is required.", 400);
        }

        if (branch.IsActive && !request.IsActive)
        {
            var depError = await CheckDeactivationDependenciesAsync(id, ct);
            if (depError is not null)
            {
                return new BranchOperationResult(false, depError, 400);
            }
        }

        branch.NameEn = nameEn;
        branch.NameBn = string.IsNullOrWhiteSpace(request.NameBn) ? nameEn : request.NameBn.Trim();
        branch.Address = address;
        branch.Phone = phone;
        branch.ManagerName = managerName;
        branch.IsActive = request.IsActive;

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = branch.Id,
            Module = "Branch Management",
            Action = "Updated Branch",
            RefId = branch.BranchCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Updated branch {branch.NameEn} ({branch.BranchCode}); Active={branch.IsActive}"
        });

        await _db.SaveChangesAsync(ct);

        return new BranchOperationResult(true, null, 200, ToDto(branch));
    }

    public async Task<BranchOperationResult> ToggleStatusAsync(Guid id, bool isActive, CancellationToken ct = default)
    {
        if (!CanAccessBranch(id))
        {
            return new BranchOperationResult(false, "You are not authorized to change status for this branch.", 403);
        }

        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (branch is null)
        {
            return new BranchOperationResult(false, "Branch not found.", 404);
        }

        if (!isActive && branch.IsActive)
        {
            var depError = await CheckDeactivationDependenciesAsync(id, ct);
            if (depError is not null)
            {
                return new BranchOperationResult(false, depError, 400);
            }
        }

        branch.IsActive = isActive;

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = branch.Id,
            Module = "Branch Management",
            Action = isActive ? "Activated Branch" : "Deactivated Branch",
            RefId = branch.BranchCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"{(isActive ? "Activated" : "Deactivated")} branch {branch.NameEn} ({branch.BranchCode})"
        });

        await _db.SaveChangesAsync(ct);

        return new BranchOperationResult(true, null, 200, ToDto(branch));
    }

    private async Task<string?> CheckDeactivationDependenciesAsync(Guid branchId, CancellationToken ct)
    {
        var activeLoans = await _db.Loans.AsNoTracking()
            .CountAsync(l => l.BranchId == branchId && l.Status == LoanStatus.Active, ct);

        var pendingLoans = await _db.Loans.AsNoTracking()
            .CountAsync(l => l.BranchId == branchId &&
                (l.Status == LoanStatus.Pending || l.Status == LoanStatus.Verified || l.Status == LoanStatus.Approved || l.Status == LoanStatus.Returned), ct);

        var activeSavings = await _db.SavingsAccounts.AsNoTracking()
            .CountAsync(s => s.BranchId == branchId && s.IsActive, ct);

        var pendingWithdrawals = await _db.SavingsWithdrawalRequests.AsNoTracking()
            .CountAsync(w => w.BranchId == branchId && w.Status == WithdrawalRequestStatus.Pending, ct);

        if (activeLoans > 0 || pendingLoans > 0 || activeSavings > 0 || pendingWithdrawals > 0)
        {
            return $"Cannot deactivate branch: {activeLoans} active loan(s), {pendingLoans} pending loan(s), {activeSavings} active savings account(s), and {pendingWithdrawals} pending withdrawal(s) exist.";
        }

        return null;
    }

    private static BranchDto ToDto(Branch b) => new(
        b.Id, b.BranchCode, b.ShortCode, b.NameEn, b.NameBn,
        b.Address, b.Phone, b.ManagerName, b.OpenedDate, b.IsActive);
}
