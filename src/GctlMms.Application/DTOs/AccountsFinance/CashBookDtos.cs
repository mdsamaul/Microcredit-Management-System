using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs.AccountsFinance;

public enum CashBookAccountKind
{
    Cash = 1,
    Bank = 2
}

public enum CashBookDirectionFilter
{
    All = 0,
    Receipt = 1,
    Payment = 2
}

public record CashBookAccountOptionDto(
    Guid Id,
    string AccountCode,
    string NameEn,
    string NameBn,
    AccountCategory Category,
    CashBookAccountKind Kind,
    bool IsActive,
    decimal OpeningBalance,
    decimal PeriodReceipts,
    decimal PeriodPayments,
    decimal ClosingBalance
);

public record CashBookQueryRequest(
    string? AccountCode = null,
    string? Scope = "CASH",
    Guid? BranchId = null,
    string? FiscalYear = null,
    int? AccountingMonth = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    CashBookDirectionFilter Direction = CashBookDirectionFilter.All,
    VoucherType? VoucherType = null,
    string? VoucherNo = null,
    string? ReferenceNo = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 100
);

public record CashBookModuleEntryDto(
    Guid VoucherId,
    DateOnly Date,
    string VoucherNo,
    string VoucherType,
    string? ReferenceNo,
    string Status,
    Guid BranchId,
    string BranchName,
    string AccountCode,
    string AccountName,
    CashBookAccountKind AccountKind,
    string Narration,
    decimal Receipt,
    decimal Payment,
    decimal RunningBalance
);

public record CashBookSectionSummaryDto(
    decimal OpeningBalance,
    decimal TotalReceipts,
    decimal TotalPayments,
    decimal NetMovement,
    decimal ClosingBalance
);

public record CashBookModuleResultDto(
    bool Success,
    string? Error,
    int StatusCode,
    string OrgName,
    string TenantFiscalYear,
    string SelectedFiscalYear,
    List<string> FiscalYearOptions,
    int? SelectedAccountingMonth,
    string SelectedScope,
    CashBookAccountOptionDto? SelectedAccount,
    Guid? SelectedBranchId,
    DateOnly? FromDate,
    DateOnly? ToDate,
    CashBookDirectionFilter Direction,
    VoucherType? SelectedVoucherType,
    string? VoucherNo,
    string? ReferenceNo,
    string? Search,
    bool IsBranchLocked,
    CashBookSectionSummaryDto CashSummary,
    CashBookSectionSummaryDto BankSummary,
    CashBookSectionSummaryDto SelectedSummary,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    List<CashBookModuleEntryDto> Entries,
    List<CashBookAccountOptionDto> Accounts,
    List<CashBookBranchOptionDto> Branches
);
