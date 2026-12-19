using GctlMms.Application.DTOs;

namespace GctlMms.Application.Common.Interfaces;

public interface IAccountingService
{
    Task<CashBookResultDto> GetCashBookAsync(CashBookFilterRequest filter, CancellationToken ct = default);
}
