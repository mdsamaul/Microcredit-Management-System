using GctlMms.Application.DTOs;
using GctlMms.Application.DTOs.AccountsFinance;

namespace GctlMms.Application.Common.Interfaces.AccountsFinance;

public interface IBalanceSheetService
{
    Task<BalanceSheetResultDto> GetBalanceSheetAsync(BalanceSheetFilterRequest filter, CancellationToken ct = default);
    Task<BalanceSheetModuleResultDto> GetModuleBalanceSheetAsync(BalanceSheetQueryRequest request, CancellationToken ct = default);
    Task<BalanceSheetModuleResultDto> GetModuleBalanceSheetExportAsync(BalanceSheetQueryRequest request, CancellationToken ct = default);
}
