namespace GctlMms.Domain.Enums;

public enum SavingsAccountType
{
    General = 0,
    Daily = 1,
    Weekly = 2,
    Dps = 3
}

public enum SavingsTransactionType
{
    Deposit = 0,
    Withdrawal = 1,
    InterestCredit = 2
}

public enum WithdrawalRequestStatus
{
    Pending = 0,
    Approved = 1,
    Disbursed = 2,
    Rejected = 3
}
