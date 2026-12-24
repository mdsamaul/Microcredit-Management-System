using GctlMms.Application.Common.Interfaces;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public sealed class CashBankAccountResolver : ICashBankAccountResolver
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public CashBankAccountResolver(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    private bool IsHeadOfficeRole =>
        _tenant.UserRole is AppRoles.Admin or AppRoles.Accountant;

    public async Task<CashAccountResolutionResult> ResolveCashAccountAsync(CancellationToken ct = default)
    {
        if (!_tenant.HasTenant || _tenant.TenantId == Guid.Empty)
            return new CashAccountResolutionResult(false, "Tenant context is required.", 403);

        var tenant = await _db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == _tenant.TenantId && t.IsActive, ct);
        if (tenant is null)
            return new CashAccountResolutionResult(false, "Active tenant configuration was not found.", 400);

        if (string.IsNullOrWhiteSpace(tenant.CashGlAccountCode))
            return new CashAccountResolutionResult(false, "Accounting configuration incomplete: Tenant Cash GL account is not configured.", 400);

        var cashCode = tenant.CashGlAccountCode.Trim();
        var matches = await _db.ChartOfAccounts.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId && c.AccountCode == cashCode)
            .ToListAsync(ct);

        if (matches.Count == 0)
            return new CashAccountResolutionResult(false, $"Configured Cash GL account '{cashCode}' is missing, inactive, or not an Asset account.", 400);

        if (matches.Count > 1)
            return new CashAccountResolutionResult(false, $"Configured Cash GL account '{cashCode}' is ambiguous across multiple COA entries.", 400);

        var coa = matches[0];
        if (!coa.IsActive || coa.Category != AccountCategory.Asset)
            return new CashAccountResolutionResult(false, $"Configured Cash GL account '{cashCode}' is missing, inactive, or not an Asset account.", 400);

        return new CashAccountResolutionResult(
            true,
            null,
            200,
            new ResolvedCashAccountDto(
                coa.Id,
                coa.AccountCode,
                coa.NameEn,
                coa.Category,
                coa.TenantId));
    }

    public async Task<BankAccountResolutionResult> ResolveBankAccountAsync(Guid? bankAccountId, CancellationToken ct = default)
    {
        if (!_tenant.HasTenant || _tenant.TenantId == Guid.Empty)
            return new BankAccountResolutionResult(false, "Tenant context is required.", 403);

        if (!bankAccountId.HasValue || bankAccountId.Value == Guid.Empty)
            return new BankAccountResolutionResult(false, "Bank account selection is required when Payment Source is Bank.", 400);

        var bank = await _db.BankAccounts.AsNoTracking()
            .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId && b.Id == bankAccountId.Value, ct);
        if (bank is null)
            return new BankAccountResolutionResult(false, "Selected bank account was not found.", 400);

        if (!IsHeadOfficeRole)
        {
            if (!_tenant.BranchId.HasValue || _tenant.BranchId.Value == Guid.Empty)
                return new BankAccountResolutionResult(false, "Branch authorization context is required.", 403);

            if (bank.BranchId != _tenant.BranchId.Value)
                return new BankAccountResolutionResult(false, "You are not authorized to use a bank account from another branch.", 403);
        }

        if (!bank.IsActive)
            return new BankAccountResolutionResult(false, "Selected bank account is inactive.", 400);

        if (!bank.IsVerified)
            return new BankAccountResolutionResult(false, "Selected bank account is not verified.", 400);

        if (bank.ChartOfAccountId == Guid.Empty)
            return new BankAccountResolutionResult(false, $"Bank account '{bank.Code}' is mapped to a missing, inactive, or non-Asset GL account.", 400);

        var coa = await _db.ChartOfAccounts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.Id == bank.ChartOfAccountId, ct);

        if (coa is null || !coa.IsActive || coa.Category != AccountCategory.Asset)
            return new BankAccountResolutionResult(false, $"Bank account '{bank.Code}' is mapped to a missing, inactive, or non-Asset GL account.", 400);

        return new BankAccountResolutionResult(
            true,
            null,
            200,
            new ResolvedBankAccountDto(
                bank.Id,
                bank.BranchId,
                coa.Id,
                coa.AccountCode,
                coa.NameEn,
                coa.Category,
                bank.TenantId));
    }
}
