using GctlMms.Application.DTOs.AccountsFinance;

namespace GctlMms.Web.Models.AccountsFinance;

public class IncomeExpenseStandaloneViewModel
{
    public required IncomeExpenseModuleResultDto IncomeExpense { get; init; }
    public bool CanAdd { get; init; }
    public bool CanReverseVoucher { get; init; }
    public bool CanDrilldownLedger { get; init; }
}
