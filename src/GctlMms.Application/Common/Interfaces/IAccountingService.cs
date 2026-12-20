using GctlMms.Application.DTOs;

namespace GctlMms.Application.Common.Interfaces;

public interface IAccountingService
{
    Task<CashBookResultDto> GetCashBookAsync(CashBookFilterRequest filter, CancellationToken ct = default);
    Task<GeneralLedgerResultDto> GetGeneralLedgerAsync(GeneralLedgerFilterRequest filter, CancellationToken ct = default);
    Task<CreateCoaResultDto> CreateCoaAccountAsync(CreateCoaRequest request, CancellationToken ct = default);
    Task<VoucherRegisterResultDto> GetVouchersAsync(VoucherFilterRequest filter, CancellationToken ct = default);
    Task<VoucherOperationResultDto> SaveDraftVoucherAsync(CreateVoucherRequest request, CancellationToken ct = default);
    Task<VoucherOperationResultDto> UpdateDraftVoucherAsync(Guid voucherId, CreateVoucherRequest request, CancellationToken ct = default);
    Task<VoucherOperationResultDto> PostDraftVoucherAsync(Guid voucherId, CancellationToken ct = default);
    Task<VoucherOperationResultDto> PostVoucherAsync(CreateVoucherRequest request, CancellationToken ct = default);
    Task<VoucherOperationResultDto> ReverseVoucherAsync(Guid voucherId, ReverseVoucherRequest request, CancellationToken ct = default);
    Task<IncomeExpenseResultDto> GetIncomeExpenseAsync(IncomeExpenseFilterRequest filter, CancellationToken ct = default);
    Task<VoucherOperationResultDto> PostIncomeExpenseAsync(PostIncomeExpenseRequest request, CancellationToken ct = default);
    Task<BankTransactionsResultDto> GetBankTransactionsAsync(BankTransactionFilterRequest filter, CancellationToken ct = default);
    Task<VoucherOperationResultDto> PostBankTransactionAsync(PostBankTransactionRequest request, CancellationToken ct = default);
    Task<BankAccountOperationResultDto> CreateBankAccountAsync(CreateBankAccountRequest request, CancellationToken ct = default);
    Task<BankAccountOperationResultDto> VerifyBankAccountAsync(Guid bankAccountId, CancellationToken ct = default);
    Task<TrialBalanceResultDto> GetTrialBalanceAsync(TrialBalanceFilterRequest filter, CancellationToken ct = default);
    Task<BalanceSheetResultDto> GetBalanceSheetAsync(BalanceSheetFilterRequest filter, CancellationToken ct = default);
    Task<CashFlowResultDto> GetCashFlowAsync(CashFlowFilterRequest filter, CancellationToken ct = default);
}
