using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs.AccountsFinance;

public record BalanceSheetQueryRequest(
    Guid? BranchId = null,
    string? FiscalYear = null,
    int? AccountingMonth = null,
    DateOnly? AsOfDate = null,
    bool ComparePreviousYear = false,
    DateOnly? CompareAsOfDate = null,
    string? AccountCode = null,
    string? AccountName = null,
    AccountCategory? Category = null,
    bool IncludeZeroBalances = false,
    string? Search = null
);

public record BalanceSheetComparativeRowDto(
    Guid AccountId,
    string AccountCode,
    string NameEn,
    string NameBn,
    string Category,
    decimal CurrentBalance,
    decimal? PreviousBalance,
    decimal? AbsoluteChange,
    decimal? PercentageChange
);

public record BalanceSheetComparativeTotalsDto(
    DateOnly CompareAsOfDate,
    decimal PrevTotalAssets,
    decimal PrevTotalLiabilities,
    decimal PrevTotalEquityBase,
    decimal PrevTotalIncome,
    decimal PrevTotalExpense,
    decimal PrevNetSurplus,
    decimal PrevTotalEquity,
    decimal PrevTotalLiabilitiesAndEquity
);

public record BalanceSheetModuleResultDto(
    BalanceSheetResultDto Core,
    int? SelectedAccountingMonth,
    bool ComparePreviousYear,
    DateOnly? CompareAsOfDate,
    string? AccountCode,
    string? AccountName,
    AccountCategory? SelectedCategory,
    string? Search,
    bool FullLedgerIsBalanced,
    decimal FullLedgerImbalanceAmount,
    List<BalanceSheetComparativeRowDto> ComparativeAssets,
    List<BalanceSheetComparativeRowDto> ComparativeLiabilities,
    List<BalanceSheetComparativeRowDto> ComparativeEquity,
    BalanceSheetComparativeTotalsDto? ComparativeTotals
);
