using GctlMms.Domain.Enums;

namespace GctlMms.Application.Common.Interfaces;

public sealed record ResolvedCashAccountDto(
    Guid ChartOfAccountId,
    string AccountCode,
    string AccountName,
    AccountCategory AccountCategory,
    Guid TenantId);

public sealed record ResolvedBankAccountDto(
    Guid BankAccountId,
    Guid BranchId,
    Guid ChartOfAccountId,
    string AccountCode,
    string AccountName,
    AccountCategory AccountCategory,
    Guid TenantId);

public sealed record CashAccountResolutionResult(
    bool Success,
    string? Error,
    int StatusCode,
    ResolvedCashAccountDto? Account = null);

public sealed record BankAccountResolutionResult(
    bool Success,
    string? Error,
    int StatusCode,
    ResolvedBankAccountDto? Account = null);

public interface ICashBankAccountResolver
{
    Task<CashAccountResolutionResult> ResolveCashAccountAsync(CancellationToken ct = default);
    Task<BankAccountResolutionResult> ResolveBankAccountAsync(Guid? bankAccountId, CancellationToken ct = default);
}
