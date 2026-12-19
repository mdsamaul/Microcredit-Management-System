using GctlMms.Application.DTOs;

namespace GctlMms.Application.Common.Interfaces;

public interface ISavingsService
{
    Task<SavingsWorkspaceDto> GetWorkspaceAsync(string? tab = "accounts", Guid? accountId = null, string? search = null, CancellationToken ct = default);
    Task<SavingsAccountListResultDto> GetAccountsAsync(Guid? branchId = null, Guid? memberId = null, string? search = null, CancellationToken ct = default);
    Task<SavingsStatementDto?> GetStatementAsync(Guid accountId, CancellationToken ct = default);
    Task<SavingsDepositReceiptDto?> GetDepositReceiptAsync(Guid transactionId, CancellationToken ct = default);

    Task<SavingsOperationResult> OpenAccountAsync(OpenSavingsAccountRequest request, string collectionFrequency = "Weekly", DateOnly? openedDate = null, CancellationToken ct = default);
    Task<SavingsOperationResult> DepositAsync(SavingsDepositRequest request, string? collector = null, CancellationToken ct = default);
    Task<SavingsOperationResult> PostBatchPeriodicDepositAsync(BatchPeriodicDepositRequest request, CancellationToken ct = default);
    Task<SavingsOperationResult> RequestWithdrawalAsync(RequestWithdrawalDto request, CancellationToken ct = default);
    Task<SavingsOperationResult> ReviewWithdrawalAsync(Guid requestId, ReviewWithdrawalDto request, CancellationToken ct = default);
    Task<SavingsOperationResult> DisburseWithdrawalAsync(Guid requestId, string paymentMethod = "Cash", CancellationToken ct = default);
    Task<SavingsOperationResult> PostBatchInterestAsync(PostSavingsInterestRequest request, DateOnly? postingDate = null, CancellationToken ct = default);
}
