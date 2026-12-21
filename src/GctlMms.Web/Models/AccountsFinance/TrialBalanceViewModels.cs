using GctlMms.Application.DTOs.AccountsFinance;

namespace GctlMms.Web.Models.AccountsFinance;

public class TrialBalanceStandaloneViewModel
{
    public required TrialBalanceModuleResultDto TrialBalance { get; init; }
    public bool CanDrilldownLedger { get; init; }
}
