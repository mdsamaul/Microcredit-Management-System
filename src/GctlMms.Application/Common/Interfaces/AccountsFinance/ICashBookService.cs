using GctlMms.Application.DTOs;
using GctlMms.Application.DTOs.AccountsFinance;

namespace GctlMms.Application.Common.Interfaces.AccountsFinance;

public interface ICashBookService
{
    Task<CashBookResultDto> GetCashBookAsync(CashBookFilterRequest filter, CancellationToken ct = default);
    Task<CashBookModuleResultDto> GetModuleCashBookAsync(CashBookQueryRequest request, CancellationToken ct = default);
    Task<CashBookModuleResultDto> GetModuleCashBookExportAsync(CashBookQueryRequest request, CancellationToken ct = default);
    Task<VoucherListItemDto?> GetVoucherDrilldownAsync(Guid voucherId, CancellationToken ct = default);
}
