using GctlMms.Application.DTOs;

namespace GctlMms.Web.Models;

public class CashBookPageViewModel
{
    public required CashBookResultDto CashBook { get; init; }
}

public class GeneralLedgerPageViewModel
{
    public required GeneralLedgerResultDto GeneralLedger { get; init; }
    public bool CanManageCoa { get; init; }
}

public class VoucherManagementPageViewModel
{
    public required VoucherRegisterResultDto Register { get; init; }
    public bool CanPost { get; init; }
    public bool CanReverse { get; init; }
    public string CurrentActor { get; init; } = string.Empty;
}

public class IncomeExpensePageViewModel
{
    public required IncomeExpenseResultDto Data { get; init; }
    public bool CanPost { get; init; }
    public bool CanReverse { get; init; }
    public string CurrentActor { get; init; } = string.Empty;
}

public class BankTransactionsPageViewModel
{
    public required BankTransactionsResultDto Data { get; init; }
    public bool CanPost { get; init; }
    public bool CanReverse { get; init; }
    public bool CanManageBankAccounts { get; init; }
    public string CurrentActor { get; init; } = string.Empty;
}

public class TrialBalancePageViewModel
{
    public required TrialBalanceResultDto Data { get; init; }
}

public class BalanceSheetPageViewModel
{
    public required BalanceSheetResultDto Data { get; init; }
}

public class CashFlowPageViewModel
{
    public required CashFlowResultDto Data { get; init; }
}
