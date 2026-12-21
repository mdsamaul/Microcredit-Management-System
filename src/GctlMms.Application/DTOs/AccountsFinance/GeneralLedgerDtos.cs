using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs.AccountsFinance;

public record GeneralLedgerQueryRequest(
    string? AccountCode = "1010",
    Guid? BranchId = null,
    string? FiscalYear = null,
    int? AccountingMonth = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    VoucherType? VoucherType = null,
    string? VoucherNo = null,
    string? ReferenceNo = null,
    string? Search = null,
    string? AccountSearch = null,
    int Page = 1,
    int PageSize = 100
);

public record GeneralLedgerCategoryGroupDto(
    AccountCategory Category,
    string CategoryName,
    bool IsDebitNormal,
    decimal TotalBalance,
    List<GeneralLedgerAccountSummaryDto> Accounts
);

public record GeneralLedgerModuleResultDto(
    GeneralLedgerResultDto Core,
    string TenantFiscalYear,
    string SelectedFiscalYear,
    List<string> FiscalYearOptions,
    int? SelectedAccountingMonth,
    VoucherType? SelectedVoucherType,
    string? VoucherNo,
    string? ReferenceNo,
    string? AccountSearch,
    List<GeneralLedgerCategoryGroupDto> HierarchyGroups
);
