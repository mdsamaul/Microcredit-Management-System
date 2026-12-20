using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs;

public record CreateCoaRequest(
    string AccountCode,
    string NameEn,
    string? NameBn,
    AccountCategory Category
);

public record VoucherLineInput(
    Guid AccountId,
    decimal Debit,
    decimal Credit,
    string? Memo = null
);

public record CreateVoucherRequest(
    Guid BranchId,
    VoucherType VoucherType,
    DateOnly? PostingDate,
    string Narration,
    string? ReferenceNo,
    List<VoucherLineInput> Lines
);

public record ReverseVoucherRequest(string Reason);

public record CashBookFilterRequest(
    Guid? BranchId = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 100
);

public record CashBookBranchOptionDto(
    Guid Id,
    string BranchCode,
    string NameEn
);

public record CashBookEntryDto(
    Guid VoucherId,
    DateOnly Date,
    string VoucherNo,
    string VoucherType,
    string Status,
    Guid BranchId,
    string BranchName,
    string Narration,
    decimal Debit,
    decimal Credit,
    decimal RunningBalance
);

public record CashBookResultDto(
    bool Success,
    string? Error,
    int StatusCode,
    string OrgName,
    string CashAccountCode,
    string CashAccountName,
    Guid? SelectedBranchId,
    DateOnly? FromDate,
    DateOnly? ToDate,
    string? Search,
    bool IsBranchLocked,
    decimal OpeningBalance,
    decimal TotalReceived,
    decimal TotalPaid,
    decimal ClosingBalance,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    List<CashBookEntryDto> Entries,
    List<CashBookBranchOptionDto> Branches
);

public record GeneralLedgerFilterRequest(
    string? AccountCode = "1010",
    Guid? BranchId = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 100
);

public record GeneralLedgerAccountSummaryDto(
    Guid Id,
    string AccountCode,
    string NameEn,
    string NameBn,
    AccountCategory Category,
    bool IsDebitNormal,
    bool IsSystemAccount,
    bool IsActive,
    decimal Balance
);

public record GeneralLedgerEntryDto(
    Guid VoucherId,
    DateOnly Date,
    string VoucherNo,
    string VoucherType,
    string? ReferenceNo,
    string Status,
    Guid BranchId,
    string BranchName,
    string Narration,
    decimal Debit,
    decimal Credit,
    decimal RunningBalance
);

public record GeneralLedgerResultDto(
    bool Success,
    string? Error,
    int StatusCode,
    string OrgName,
    GeneralLedgerAccountSummaryDto? SelectedAccount,
    Guid? SelectedBranchId,
    DateOnly? FromDate,
    DateOnly? ToDate,
    string? Search,
    bool IsBranchLocked,
    decimal OpeningBalance,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal ClosingBalance,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    List<GeneralLedgerEntryDto> Entries,
    List<GeneralLedgerAccountSummaryDto> Accounts,
    List<CashBookBranchOptionDto> Branches
);

public record CreateCoaResultDto(
    bool Success,
    string? Error,
    int StatusCode,
    Guid? Id = null,
    string? AccountCode = null,
    string? NameEn = null,
    string? Category = null
);

public record VoucherFilterRequest(
    Guid? BranchId = null,
    VoucherType? VoucherType = null,
    VoucherStatus? Status = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 50
);

public record VoucherLineDto(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    decimal Debit,
    decimal Credit,
    string? Memo
);

public record VoucherListItemDto(
    Guid Id,
    string VoucherNo,
    string VoucherType,
    DateOnly PostingDate,
    Guid BranchId,
    string BranchCode,
    string BranchName,
    string Narration,
    string? ReferenceNo,
    decimal TotalDebit,
    decimal TotalCredit,
    string Status,
    string PostedBy,
    Guid? ReversedVoucherId,
    string? ReversalReason,
    List<VoucherLineDto> Lines
);

public record VoucherRegisterResultDto(
    bool Success,
    string? Error,
    int StatusCode,
    string OrgName,
    Guid? SelectedBranchId,
    VoucherType? SelectedVoucherType,
    VoucherStatus? SelectedStatus,
    DateOnly? FromDate,
    DateOnly? ToDate,
    string? Search,
    bool IsBranchLocked,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    List<VoucherListItemDto> Vouchers,
    List<GeneralLedgerAccountSummaryDto> Accounts,
    List<CashBookBranchOptionDto> Branches
);

public record VoucherOperationResultDto(
    bool Success,
    string? Error,
    int StatusCode,
    Guid? VoucherId = null,
    string? VoucherNo = null,
    string? ReversingVoucherNo = null,
    decimal TotalDebit = 0m,
    decimal TotalCredit = 0m,
    string? Status = null
);

public record IncomeExpenseFilterRequest(
    Guid? BranchId = null,
    string? EntryType = null,
    Guid? CategoryAccountId = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 25
);

public record PostIncomeExpenseRequest(
    string EntryType,
    Guid BranchId,
    Guid CategoryAccountId,
    Guid CashBankAccountId,
    decimal Amount,
    string Description,
    DateOnly? PostingDate = null,
    string? ReferenceNo = null,
    bool SaveAsDraft = false
);

public record IncomeExpenseCategoryRowDto(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    decimal Amount
);

public record IncomeExpenseTxRowDto(
    Guid VoucherId,
    string VoucherNo,
    DateOnly PostingDate,
    string EntryType,
    Guid BranchId,
    string BranchCode,
    string BranchName,
    string CategoryCode,
    string CategoryName,
    string CashBankName,
    string Description,
    string? ReferenceNo,
    decimal Amount,
    string Status,
    string PostedBy,
    Guid? ReversedVoucherId
);

public record IncomeExpenseResultDto(
    bool Success,
    string? Error,
    int StatusCode,
    string OrgName,
    Guid? SelectedBranchId,
    string? SelectedEntryType,
    Guid? SelectedCategoryAccountId,
    DateOnly? FromDate,
    DateOnly? ToDate,
    string? Search,
    bool IsBranchLocked,
    decimal TotalIncome,
    decimal TotalExpense,
    decimal NetSurplus,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    List<IncomeExpenseCategoryRowDto> IncomeCategories,
    List<IncomeExpenseCategoryRowDto> ExpenseCategories,
    List<IncomeExpenseTxRowDto> Transactions,
    List<GeneralLedgerAccountSummaryDto> IncomeAccounts,
    List<GeneralLedgerAccountSummaryDto> ExpenseAccounts,
    List<GeneralLedgerAccountSummaryDto> CashBankAccounts,
    List<CashBookBranchOptionDto> Branches
);

public record BankTransactionFilterRequest(
    Guid? BranchId = null,
    string? TxType = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 25
);

public record PostBankTransactionRequest(
    string TxType,
    string PrimaryBankCode,
    string? DestBankCode,
    decimal Amount,
    DateOnly? TxDate,
    string Remarks,
    string? ReferenceNo = null,
    bool SaveAsDraft = false
);

public record CreateBankAccountRequest(
    Guid BranchId,
    string BankName,
    string AccountNo,
    string BranchSub,
    bool IsVerified = false
);

public record BankAccountOperationResultDto(
    bool Success,
    string? Error,
    int StatusCode,
    Guid? BankAccountId = null,
    string? Code = null
);

public record BankAccountSummaryDto(
    Guid Id,
    string Code,
    string BankName,
    string AccountNo,
    string BranchSub,
    string BranchCode,
    Guid BranchId,
    decimal Balance,
    bool IsVerified,
    bool IsActive
);

public record BankTransactionRowDto(
    Guid VoucherId,
    string VoucherNo,
    DateOnly Date,
    string BankName,
    string TxType,
    Guid BranchId,
    string BranchCode,
    decimal Amount,
    string Remarks,
    string? ReferenceNo,
    string Status,
    string PostedBy,
    Guid? ReversedVoucherId
);

public record BankTransactionsResultDto(
    bool Success,
    string? Error,
    int StatusCode,
    string OrgName,
    Guid? SelectedBranchId,
    string? SelectedTxType,
    DateOnly? FromDate,
    DateOnly? ToDate,
    string? Search,
    bool IsBranchLocked,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    decimal GlBankBalance,
    decimal AllocatedSubledgerBalance,
    decimal UnallocatedReconciliationBalance,
    List<BankAccountSummaryDto> BankAccounts,
    List<BankTransactionRowDto> Transactions,
    List<CashBookBranchOptionDto> Branches
);

public record TrialBalanceFilterRequest(
    Guid? BranchId = null,
    string? FiscalYear = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    bool IncludeZeroBalances = false
);

public record TrialBalanceRowDto(
    Guid AccountId,
    string AccountCode,
    string NameEn,
    string NameBn,
    string Category,
    decimal OpeningDebit,
    decimal OpeningCredit,
    decimal PeriodDebit,
    decimal PeriodCredit,
    decimal ClosingDebit,
    decimal ClosingCredit
);

public record TrialBalanceResultDto(
    bool Success,
    string? Error,
    int StatusCode,
    string OrgName,
    string TenantFiscalYear,
    string SelectedFiscalYear,
    List<string> FiscalYearOptions,
    Guid? SelectedBranchId,
    DateOnly? FromDate,
    DateOnly? ToDate,
    bool IncludeZeroBalances,
    bool IsBranchLocked,
    decimal TotalOpeningDebit,
    decimal TotalOpeningCredit,
    decimal TotalPeriodDebit,
    decimal TotalPeriodCredit,
    decimal TotalClosingDebit,
    decimal TotalClosingCredit,
    bool IsBalanced,
    decimal ImbalanceAmount,
    List<TrialBalanceRowDto> Rows,
    List<CashBookBranchOptionDto> Branches
);

public record BalanceSheetFilterRequest(
    Guid? BranchId = null,
    string? FiscalYear = null,
    DateOnly? AsOfDate = null,
    bool IncludeZeroBalances = false
);

public record BalanceSheetAccountRowDto(
    Guid AccountId,
    string AccountCode,
    string NameEn,
    string NameBn,
    string Category,
    decimal Balance
);

public record BalanceSheetResultDto(
    bool Success,
    string? Error,
    int StatusCode,
    string OrgName,
    string TenantFiscalYear,
    string SelectedFiscalYear,
    List<string> FiscalYearOptions,
    Guid? SelectedBranchId,
    DateOnly? AsOfDate,
    bool IncludeZeroBalances,
    bool IsBranchLocked,
    List<BalanceSheetAccountRowDto> Assets,
    List<BalanceSheetAccountRowDto> Liabilities,
    List<BalanceSheetAccountRowDto> Equity,
    decimal TotalAssets,
    decimal TotalLiabilities,
    decimal TotalEquityBase,
    decimal TotalIncome,
    decimal TotalExpense,
    decimal NetSurplus,
    decimal TotalEquity,
    decimal TotalLiabilitiesAndEquity,
    bool IsBalanced,
    decimal ImbalanceAmount,
    List<CashBookBranchOptionDto> Branches
);

public record CashFlowFilterRequest(
    Guid? BranchId = null,
    string? FiscalYear = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    bool IncludeZeroBalances = false
);

public record CashFlowLineItemDto(
    Guid AccountId,
    string AccountCode,
    string NameEn,
    string NameBn,
    string ActivitySection,
    decimal NetCashFlow
);

public record CashFlowResultDto(
    bool Success,
    string? Error,
    int StatusCode,
    string OrgName,
    string TenantFiscalYear,
    string SelectedFiscalYear,
    List<string> FiscalYearOptions,
    Guid? SelectedBranchId,
    DateOnly? FromDate,
    DateOnly? ToDate,
    bool IncludeZeroBalances,
    bool IsBranchLocked,
    List<CashFlowLineItemDto> OperatingActivities,
    List<CashFlowLineItemDto> InvestingActivities,
    List<CashFlowLineItemDto> FinancingActivities,
    decimal NetCashFromOperating,
    decimal NetCashFromInvesting,
    decimal NetCashFromFinancing,
    decimal NetChangeInCash,
    decimal OpeningCashInHand,
    decimal OpeningCashAtBank,
    decimal OpeningCashAndEquivalents,
    decimal ClosingCashInHand,
    decimal ClosingCashAtBank,
    decimal ClosingCashAndEquivalents,
    bool IsReconciled,
    decimal ReconciliationDifference,
    List<CashBookBranchOptionDto> Branches
);
