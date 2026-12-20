using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Domain.Services;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public sealed class LoanProductService : ILoanProductService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public LoanProductService(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<LoanProductListResultDto> GetProductsAsync(LoanProductFilterRequest filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize <= 0 ? 10 : filter.PageSize, 1, 100);
        var search = filter.Search?.Trim();

        var allProducts = await _db.LoanProducts.AsNoTracking()
            .OrderBy(p => p.Code)
            .ToListAsync(ct);

        var loanCounts = await _db.Loans.AsNoTracking()
            .GroupBy(l => l.LoanProductId)
            .Select(g => new { ProductId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ProductId, x => x.Count, ct);

        IEnumerable<LoanProduct> filtered = allProducts;
        if (!string.IsNullOrWhiteSpace(search))
        {
            filtered = filtered.Where(p =>
                p.Code.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                p.NameEn.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                p.NameBn.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        if (filter.IsActive.HasValue)
        {
            filtered = filtered.Where(p => p.IsActive == filter.IsActive.Value);
        }

        var filteredList = filtered.ToList();
        var totalCount = filteredList.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var items = filteredList
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => ToDetailDto(p, loanCounts.GetValueOrDefault(p.Id, 0)))
            .ToList();

        return new LoanProductListResultDto(
            items,
            totalCount,
            page,
            pageSize,
            totalPages,
            allProducts.Count,
            allProducts.Count(p => p.IsActive),
            allProducts.Count(p => p.DefaultFrequency == InstallmentFrequency.Weekly),
            allProducts.Count(p => p.DefaultFrequency == InstallmentFrequency.Monthly));
    }

    public async Task<List<LoanProductDetailDto>> GetActiveProductsAsync(CancellationToken ct = default)
    {
        var products = await _db.LoanProducts.AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Code)
            .ToListAsync(ct);

        return products.Select(p => ToDetailDto(p, 0)).ToList();
    }

    public async Task<LoanProductDetailDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var p = await _db.LoanProducts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return null;

        var refCount = await _db.Loans.AsNoTracking().CountAsync(l => l.LoanProductId == id, ct);
        return ToDetailDto(p, refCount);
    }

    public async Task<LoanProductOperationResult> SaveAsync(SaveLoanProductRequest request, CancellationToken ct = default)
    {
        var nameEn = (request.NameEn ?? string.Empty).Trim();
        var nameBn = string.IsNullOrWhiteSpace(request.NameBn) ? nameEn : request.NameBn.Trim();

        if (string.IsNullOrWhiteSpace(nameEn))
            return new LoanProductOperationResult(false, "Product Name (English) is required.", 400);

        if (request.MinAmount <= 0 || request.MaxAmount < request.MinAmount)
            return new LoanProductOperationResult(false, "Minimum amount must be positive and less than or equal to maximum amount.", 400);

        if (request.DefaultInterestRate < 0 || request.DefaultInterestRate > 100)
            return new LoanProductOperationResult(false, "Interest rate must be between 0% and 100%.", 400);

        if (request.DefaultInstallments < 1)
            return new LoanProductOperationResult(false, "Default installments must be at least 1.", 400);

        if (request.ProcessingFeePercent < 0 || request.InsurancePercent < 0)
            return new LoanProductOperationResult(false, "Fee and insurance percentages cannot be negative.", 400);

        if (!Enum.IsDefined(request.DefaultInterestMethod) ||
            !Enum.IsDefined(request.DefaultRepaymentMethod) ||
            request.DefaultFrequency is not (InstallmentFrequency.Weekly or InstallmentFrequency.Monthly))
        {
            return new LoanProductOperationResult(false, "Invalid interest method, repayment method, or frequency. Only Weekly and Monthly frequencies are supported.", 400);
        }

        if (request.MinGroupSize < 2)
            return new LoanProductOperationResult(false, "Minimum group size must be at least 2.", 400);

        if (request.GroupMaxAmount.HasValue && request.GroupMaxAmount.Value < request.MaxAmount)
            return new LoanProductOperationResult(false, "Group maximum amount must be greater than or equal to individual maximum amount.", 400);

        if (request.MinSavingsPercent < 0m || request.MinSavingsPercent > 100m)
            return new LoanProductOperationResult(false, "Minimum savings percentage must be between 0% and 100%.", 400);

        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            var existing = await _db.LoanProducts.FirstOrDefaultAsync(x => x.Id == request.Id.Value, ct);
            if (existing is null)
                return new LoanProductOperationResult(false, "Loan product not found.", 404);

            existing.NameEn = nameEn;
            existing.NameBn = nameBn;
            existing.MinAmount = request.MinAmount;
            existing.MaxAmount = request.MaxAmount;
            existing.DefaultInterestRate = request.DefaultInterestRate;
            existing.DefaultInterestMethod = request.DefaultInterestMethod;
            existing.DefaultRepaymentMethod = request.DefaultRepaymentMethod;
            existing.DefaultFrequency = request.DefaultFrequency;
            existing.DefaultInstallments = request.DefaultInstallments;
            existing.ProcessingFeePercent = request.ProcessingFeePercent;
            existing.InsurancePercent = request.InsurancePercent;
            existing.IsActive = request.IsActive;
            existing.IsGroupLoanEligible = request.IsGroupLoanEligible;
            existing.MinGroupSize = request.MinGroupSize;
            existing.GroupMaxAmount = request.GroupMaxAmount;
            existing.RequireGroupGuarantee = request.RequireGroupGuarantee;
            existing.MinSavingsPercent = request.MinSavingsPercent;

            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = _tenant.BranchId ?? Guid.Empty,
                Module = "Loan Product",
                Action = "Updated Product",
                RefId = existing.Code,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.Admin,
                Details = $"{existing.NameEn} ({existing.Code}); Active={existing.IsActive}"
            });

            await _db.SaveChangesAsync(ct);
            var refCount = await _db.Loans.AsNoTracking().CountAsync(l => l.LoanProductId == existing.Id, ct);
            return new LoanProductOperationResult(true, null, 200, ToDetailDto(existing, refCount));
        }

        var isAutoCode = string.IsNullOrWhiteSpace(request.Code);
        var code = (request.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (isAutoCode)
        {
            var seq = await _db.LoanProducts.CountAsync(ct) + 1;
            code = $"PRD-{seq:D2}";
            while (await _db.LoanProducts.AnyAsync(p => p.Code == code, ct))
            {
                seq++;
                code = $"PRD-{seq:D2}";
            }
        }
        else
        {
            if (code.Length > 32)
                return new LoanProductOperationResult(false, "Product Code must be at most 32 characters.", 400);

            if (await _db.LoanProducts.AnyAsync(p => p.Code == code, ct))
                return new LoanProductOperationResult(false, $"Product code '{code}' already exists.", 409);
        }

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var product = new LoanProduct
            {
                TenantId = _tenant.TenantId,
                Code = code,
                NameEn = nameEn,
                NameBn = nameBn,
                MinAmount = request.MinAmount,
                MaxAmount = request.MaxAmount,
                DefaultInterestRate = request.DefaultInterestRate,
                DefaultInterestMethod = request.DefaultInterestMethod,
                DefaultRepaymentMethod = request.DefaultRepaymentMethod,
                DefaultFrequency = request.DefaultFrequency,
                DefaultInstallments = request.DefaultInstallments,
                ProcessingFeePercent = request.ProcessingFeePercent,
                InsurancePercent = request.InsurancePercent,
                IsActive = request.IsActive,
                IsGroupLoanEligible = request.IsGroupLoanEligible,
                MinGroupSize = request.MinGroupSize,
                GroupMaxAmount = request.GroupMaxAmount,
                RequireGroupGuarantee = request.RequireGroupGuarantee,
                MinSavingsPercent = request.MinSavingsPercent
            };

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = _tenant.BranchId ?? Guid.Empty,
                Module = "Loan Product",
                Action = "Created Product",
                RefId = product.Code,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.Admin,
                Details = $"Created {product.NameEn} ({product.Code})"
            };

            _db.LoanProducts.Add(product);
            _db.AuditLogs.Add(audit);

            try
            {
                await _db.SaveChangesAsync(ct);
                return new LoanProductOperationResult(true, null, 201, ToDetailDto(product, 0));
            }
            catch (DbUpdateException)
            {
                _db.Entry(product).State = EntityState.Detached;
                _db.Entry(audit).State = EntityState.Detached;

                if (!isAutoCode || attempt == 2)
                    return new LoanProductOperationResult(false, $"Product code '{code}' already exists.", 409);

                var seq = await _db.LoanProducts.CountAsync(ct) + 1 + attempt;
                code = $"PRD-{seq:D2}";
                while (await _db.LoanProducts.AnyAsync(p => p.Code == code, ct))
                {
                    seq++;
                    code = $"PRD-{seq:D2}";
                }
            }
        }

        return new LoanProductOperationResult(false, $"Product code '{code}' already exists.", 409);
    }

    public async Task<LoanProductOperationResult> ToggleStatusAsync(Guid id, bool isActive, CancellationToken ct = default)
    {
        var product = await _db.LoanProducts.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (product is null)
            return new LoanProductOperationResult(false, "Loan product not found.", 404);

        product.IsActive = isActive;
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = _tenant.BranchId ?? Guid.Empty,
            Module = "Loan Product",
            Action = isActive ? "Activated Product" : "Deactivated Product",
            RefId = product.Code,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"{product.NameEn} ({product.Code})"
        });

        await _db.SaveChangesAsync(ct);
        var refCount = await _db.Loans.AsNoTracking().CountAsync(l => l.LoanProductId == product.Id, ct);
        return new LoanProductOperationResult(true, null, 200, ToDetailDto(product, refCount));
    }

    public async Task<LoanProductOperationResult> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        if (await _db.Loans.AsNoTracking().AnyAsync(l => l.LoanProductId == id, ct))
        {
            return new LoanProductOperationResult(
                false,
                "This product is referenced by existing loan applications or loans. Deactivate it instead.",
                400);
        }

        var product = await _db.LoanProducts.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (product is null)
            return new LoanProductOperationResult(false, "Loan product not found.", 404);

        _db.LoanProducts.Remove(product);
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = _tenant.BranchId ?? Guid.Empty,
            Module = "Loan Product",
            Action = "Deleted Product",
            RefId = product.Code,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Deleted {product.NameEn} ({product.Code})"
        });

        await _db.SaveChangesAsync(ct);
        return new LoanProductOperationResult(true, null, 200);
    }

    private static LoanProductDetailDto ToDetailDto(LoanProduct p, int refCount)
    {
        var sampleInstallment = 0m;
        if (p.MinAmount > 0 && p.DefaultInstallments > 0 && p.DefaultInterestRate >= 0)
        {
            var sched = LoanScheduleCalculator.Generate(
                p.MinAmount,
                p.DefaultInterestRate,
                p.DefaultInstallments,
                p.DefaultInterestMethod,
                p.DefaultRepaymentMethod,
                p.DefaultFrequency,
                DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)));
            sampleInstallment = sched.FirstInstallment;
        }

        return new LoanProductDetailDto(
            p.Id,
            p.Code,
            p.NameEn,
            p.NameBn,
            p.MinAmount,
            p.MaxAmount,
            p.DefaultInterestRate,
            p.DefaultInterestMethod,
            p.DefaultRepaymentMethod,
            p.DefaultFrequency,
            p.DefaultInstallments,
            p.ProcessingFeePercent,
            p.InsurancePercent,
            p.IsActive,
            refCount,
            sampleInstallment,
            p.IsGroupLoanEligible,
            p.MinGroupSize,
            p.GroupMaxAmount,
            p.RequireGroupGuarantee,
            p.MinSavingsPercent);
    }
}
