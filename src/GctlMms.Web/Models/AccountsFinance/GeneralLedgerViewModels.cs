using GctlMms.Application.DTOs.AccountsFinance;

namespace GctlMms.Web.Models.AccountsFinance;

public class GeneralLedgerStandaloneViewModel
{
    public required GeneralLedgerModuleResultDto Ledger { get; init; }
    public bool CanManageCoa { get; init; }
    public bool CanDrilldownVoucher { get; init; }
}
