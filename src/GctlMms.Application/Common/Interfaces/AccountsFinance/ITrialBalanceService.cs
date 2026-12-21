using GctlMms.Application.DTOs;
using GctlMms.Application.DTOs.AccountsFinance;

namespace GctlMms.Application.Common.Interfaces.AccountsFinance;

public interface ITrialBalanceService
{
    Task<TrialBalanceResultDto> GetTrialBalanceAsync(TrialBalanceFilterRequest filter, CancellationToken ct = default);
    Task<TrialBalanceModuleResultDto> GetModuleTrialBalanceAsync(TrialBalanceQueryRequest request, CancellationToken ct = default);
    Task<TrialBalanceModuleResultDto> GetModuleTrialBalanceExportAsync(TrialBalanceQueryRequest request, CancellationToken ct = default);
}
