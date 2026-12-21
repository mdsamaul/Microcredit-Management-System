using GctlMms.Application.DTOs;
using GctlMms.Application.DTOs.AccountsFinance;

namespace GctlMms.Application.Common.Interfaces.AccountsFinance;

public interface IIncomeExpenseService
{
    Task<IncomeExpenseResultDto> GetIncomeExpenseAsync(IncomeExpenseFilterRequest filter, CancellationToken ct = default);
    Task<VoucherOperationResultDto> PostIncomeExpenseAsync(PostIncomeExpenseRequest request, CancellationToken ct = default);
    Task<IncomeExpenseModuleResultDto> GetModuleIncomeExpenseAsync(IncomeExpenseQueryRequest request, CancellationToken ct = default);
    Task<IncomeExpenseModuleResultDto> GetModuleIncomeExpenseExportAsync(IncomeExpenseQueryRequest request, CancellationToken ct = default);
    Task<VoucherOperationResultDto> RecordModuleEntryAsync(RecordIncomeExpenseRequest request, CancellationToken ct = default);
}
