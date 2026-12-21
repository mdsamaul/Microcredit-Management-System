using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs.AccountsFinance;

public record TrialBalanceQueryRequest(
    Guid? BranchId = null,
    string? FiscalYear = null,
    int? AccountingMonth = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? AccountCode = null,
    string? AccountName = null,
    AccountCategory? Category = null,
    bool IncludeZeroBalances = false,
    string? Search = null,
    int Page = 1,
    int PageSize = 100
);

public record TrialBalanceModuleResultDto(
    TrialBalanceResultDto Core,
    int? SelectedAccountingMonth,
    string? AccountCode,
    string? AccountName,
    AccountCategory? SelectedCategory,
    string? Search,
    bool FullLedgerIsBalanced,
    decimal FullLedgerImbalanceAmount,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages
);
