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
