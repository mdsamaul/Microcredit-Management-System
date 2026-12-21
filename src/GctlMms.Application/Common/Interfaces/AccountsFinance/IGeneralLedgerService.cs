using GctlMms.Application.DTOs;
using GctlMms.Application.DTOs.AccountsFinance;

namespace GctlMms.Application.Common.Interfaces.AccountsFinance;

public interface IGeneralLedgerService
{
    Task<GeneralLedgerResultDto> GetGeneralLedgerAsync(GeneralLedgerFilterRequest filter, CancellationToken ct = default);
    Task<GeneralLedgerModuleResultDto> GetModuleLedgerAsync(GeneralLedgerQueryRequest request, CancellationToken ct = default);
    Task<VoucherListItemDto?> GetVoucherDrilldownAsync(Guid voucherId, CancellationToken ct = default);
}
