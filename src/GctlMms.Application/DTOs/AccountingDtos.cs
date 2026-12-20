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
