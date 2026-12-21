using GctlMms.Application.DTOs.AccountsFinance;

namespace GctlMms.Web.Models.AccountsFinance;

public class BalanceSheetStandaloneViewModel
{
    public required BalanceSheetModuleResultDto BalanceSheet { get; init; }
    public bool CanDrilldownLedger { get; init; }
}
