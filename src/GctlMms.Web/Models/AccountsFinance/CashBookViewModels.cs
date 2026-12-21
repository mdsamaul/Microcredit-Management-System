using GctlMms.Application.DTOs.AccountsFinance;

namespace GctlMms.Web.Models.AccountsFinance;

public class CashBookStandaloneViewModel
{
    public required CashBookModuleResultDto CashBook { get; init; }
    public bool CanDrilldownVoucher { get; init; }
}
