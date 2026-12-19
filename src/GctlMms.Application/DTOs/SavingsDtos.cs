using GctlMms.Domain.Enums;

namespace GctlMms.Application.DTOs;

public record OpenSavingsAccountRequest(
    Guid MemberId,
    SavingsAccountType AccountType = SavingsAccountType.General,
    decimal InitialDeposit = 0m,
    string PaymentMethod = "Cash"
);

public record SavingsDepositRequest(
    Guid SavingsAccountId,
    decimal Amount,
    string PaymentMethod = "Cash",
    DateOnly? Date = null,
    string? Remarks = null
);

public record RequestWithdrawalDto(
    Guid SavingsAccountId,
    decimal Amount,
    string Reason
);

public record ReviewWithdrawalDto(
    bool Approve,
    string? Remarks
);

public record PostSavingsInterestRequest(
    decimal AnnualRatePercent,
    int PeriodMonths,
    decimal MinEligibleBalance = 500m
);

public sealed record BatchPeriodicDepositRequest(
    DateOnly DepositDate,
    List<BatchPeriodicDepositItem> Items
);

public sealed record BatchPeriodicDepositItem(
    Guid SavingsAccountId,
    decimal Amount
);

public sealed record SavingsMemberOptionDto(
    Guid Id,
    string MemberCode,
    string FullName,
    string BranchName
);

public sealed record SavingsAccountDto(
    Guid Id,
    Guid BranchId,
    Guid MemberId,
    string AccountNo,
    string MemberCode,
    string MemberName,
    string BranchName,
    SavingsAccountType AccountType,
    string CollectionFrequency,
    DateOnly OpenedDate,
    decimal Balance,
    bool IsActive,
    decimal TotalDeposits,
    decimal TotalWithdrawals
);

public sealed record SavingsTransactionDto(
    Guid Id,
    Guid SavingsAccountId,
    string AccountNo,
    string MemberCode,
    string MemberName,
    string BranchName,
    string RefNo,
    DateOnly TransactionDate,
    SavingsTransactionType Type,
    decimal Amount,
    decimal BalanceAfter,
    string PaymentMethod,
    string PerformedBy,
    string? Remarks,
    string? VoucherNo
);

public sealed record SavingsWithdrawalRequestDto(
    Guid Id,
    Guid SavingsAccountId,
    string AccountNo,
    string MemberCode,
    string MemberName,
    string RequestCode,
    decimal Amount,
    string Reason,
    WithdrawalRequestStatus Status,
    string RequestedBy,
    string? ApprovedBy,
    DateTime? ApprovedAtUtc,
    string? DisbursedBy,
    DateTime? DisbursedAtUtc,
    string? Remarks,
    DateTime CreatedAtUtc
);

public sealed record SavingsInterestRunDto(
    Guid Id,
    string RunCode,
    DateOnly PostingDate,
    decimal AnnualRatePercent,
    int PeriodMonths,
    int AccountsCredited,
    decimal TotalInterestPosted,
    string PostedBy,
    DateTime CreatedAtUtc
);

public sealed record SavingsWorkspaceDto(
    string ActiveTab,
    Guid? SelectedAccountId,
    decimal GlSavingsLiability,
    int PendingWithdrawalsCount,
    string OrgName,
    List<SavingsMemberOptionDto> ActiveMembers,
    List<SavingsAccountDto> Accounts,
    List<SavingsWithdrawalRequestDto> Withdrawals,
    List<SavingsTransactionDto> PassbookTransactions,
    List<SavingsTransactionDto> RecentDeposits,
    List<SavingsInterestRunDto> InterestRuns
);

public sealed record SavingsAccountListResultDto(
    decimal TotalSavingsLiability,
    int Count,
    List<SavingsAccountDto> Items
);

public sealed record SavingsStatementDto(
    Guid AccountId,
    string AccountNo,
    SavingsAccountType AccountType,
    string CollectionFrequency,
    DateOnly OpenedDate,
    decimal Balance,
    bool IsActive,
    string MemberCode,
    string MemberName,
    string? MemberPhone,
    string BranchName,
    List<SavingsTransactionDto> Transactions
);

public sealed record SavingsDepositReceiptDto(
    Guid TransactionId,
    string RefNo,
    DateOnly TransactionDate,
    SavingsTransactionType Type,
    decimal Amount,
    decimal BalanceAfter,
    string PaymentMethod,
    string PerformedBy,
    string? Remarks,
    string AccountNo,
    string MemberCode,
    string MemberName,
    string BranchName,
    string OrgName,
    string? OrgMraLicense
);

public sealed record SavingsOperationResult(
    bool Succeeded,
    string? ErrorMessage,
    int StatusCode,
    Guid? AccountId = null,
    string? AccountNo = null,
    Guid? TransactionId = null,
    string? RefNo = null,
    Guid? RequestId = null,
    string? RequestCode = null,
    string? Status = null,
    string? VoucherNo = null,
    decimal Amount = 0m,
    decimal BalanceAfter = 0m,
    int AccountsCredited = 0
);
