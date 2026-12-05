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
