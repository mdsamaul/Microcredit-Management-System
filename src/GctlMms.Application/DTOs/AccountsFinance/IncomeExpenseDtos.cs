namespace GctlMms.Application.DTOs.AccountsFinance;

public record IncomeExpenseQueryRequest(
    Guid? BranchId = null,
    string? FiscalYear = null,
    int? AccountingMonth = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? EntryType = null,
    Guid? CategoryAccountId = null,
    string? Search = null,
    bool IncludeZeroBalances = false,
    bool ComparePreviousYear = false,
    int Page = 1,
    int PageSize = 25
);

public record RecordIncomeExpenseRequest(
    string EntryType,
    Guid BranchId,
    Guid CategoryAccountId,
    string PaymentSource,
    Guid? BankAccountId,
    decimal Amount,
    string Description,
    DateOnly? PostingDate = null,
    string? ReferenceNo = null,
    bool SaveAsDraft = false
);

public record IncomeExpenseCategoryDetailDto(
    Guid AccountId,
    string AccountCode,
    string NameEn,
    string NameBn,
    string Category,
    bool IsActive,
    decimal Amount,
    decimal? PreviousAmount,
    decimal? AbsoluteChange,
    decimal? PercentageChange,
    int TransactionCount
);

public record IncomeExpenseRegisterLineDto(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    string Category,
    decimal Debit,
    decimal Credit
);

public record IncomeExpenseRegisterRowDto(
    Guid VoucherId,
    string VoucherNo,
    DateOnly PostingDate,
    string VoucherType,
    string EntryType,
    Guid BranchId,
    string BranchCode,
    string BranchName,
    string CategorySummary,
    string SourceSummary,
    string Description,
    string? ReferenceNo,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal NetAmount,
    string Status,
    string PostedBy,
    Guid? ReversedVoucherId,
    List<IncomeExpenseRegisterLineDto> Lines
);

public record IncomeExpenseBankOptionDto(
    Guid BankAccountId,
    string Code,
    string BankName,
    string AccountNo,
    Guid BranchId,
    Guid ChartOfAccountId,
    string GlAccountCode,
    string GlAccountName
);

public record IncomeExpenseComparativeTotalsDto(
    DateOnly PrevFromDate,
    DateOnly PrevToDate,
    decimal PrevTotalIncome,
    decimal PrevTotalExpense,
    decimal PrevNetSurplus
);

public record IncomeExpenseModuleResultDto(
    IncomeExpenseResultDto Core,
    string SelectedFiscalYear,
    List<string> FiscalYearOptions,
    int? SelectedAccountingMonth,
    bool IncludeZeroBalances,
    bool ComparePreviousYear,
    GeneralLedgerAccountSummaryDto? ConfiguredCashAccount,
    List<IncomeExpenseBankOptionDto> BankOptions,
    List<IncomeExpenseCategoryDetailDto> IncomeBreakdown,
    List<IncomeExpenseCategoryDetailDto> ExpenseBreakdown,
    List<IncomeExpenseRegisterRowDto> Register,
    IncomeExpenseComparativeTotalsDto? ComparativeTotals
);
