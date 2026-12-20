using GctlMms.Application.DTOs;

namespace GctlMms.Application.Common.Interfaces;

public interface IAccountingService
{
    Task<CashBookResultDto> GetCashBookAsync(CashBookFilterRequest filter, CancellationToken ct = default);
    Task<GeneralLedgerResultDto> GetGeneralLedgerAsync(GeneralLedgerFilterRequest filter, CancellationToken ct = default);
    Task<CreateCoaResultDto> CreateCoaAccountAsync(CreateCoaRequest request, CancellationToken ct = default);
}
