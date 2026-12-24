using GctlMms.Application.DTOs;

namespace GctlMms.Application.Common.Interfaces;

public interface ILoanLifecycleService
{
    Task<List<LoanLifecycleLoanSummaryDto>> SearchEligibleLoansAsync(string? search = null, Guid? branchId = null, CancellationToken ct = default);
    Task<LoanLifecycleLoanSummaryDto?> GetLoanSummaryAsync(Guid loanId, CancellationToken ct = default);

    // Loan Rescheduling
    Task<ReschedulePreviewResult> PreviewRescheduleAsync(ReschedulePreviewRequest request, CancellationToken ct = default);
    Task<List<RescheduleRequestDto>> GetRescheduleRequestsAsync(Guid? branchId = null, CancellationToken ct = default);
    Task<RescheduleOperationResult> SubmitRescheduleAsync(SubmitRescheduleRequest request, CancellationToken ct = default);
    Task<RescheduleOperationResult> ReviewRescheduleAsync(Guid requestId, ReviewLifecycleRequest request, CancellationToken ct = default);

    // Loan Write-off
    Task<List<WriteOffRequestDto>> GetWriteOffRequestsAsync(Guid? branchId = null, CancellationToken ct = default);
    Task<WriteOffOperationResult> SubmitWriteOffAsync(SubmitWriteOffRequest request, CancellationToken ct = default);
    Task<WriteOffOperationResult> ReviewWriteOffAsync(Guid requestId, ReviewLifecycleRequest request, CancellationToken ct = default);

    // Loan Settlement (Full & Eligible Partial)
    Task<SettlementQuoteResult> CalculateSettlementQuoteAsync(SettlementQuoteRequest request, CancellationToken ct = default);
    Task<List<LoanSettlementDto>> GetSettlementsAsync(Guid? branchId = null, CancellationToken ct = default);
    Task<List<ClosedLoanItemDto>> GetClosedLoansAsync(Guid? branchId = null, CancellationToken ct = default);
    Task<LoanSettlementDto?> GetSettlementReceiptAsync(Guid settlementId, CancellationToken ct = default);
    Task<LoanSettlementReceiptDetailDto?> GetSettlementReceiptDetailAsync(Guid settlementId, CancellationToken ct = default);
    Task<SettlementOperationResult> SettleLoanAsync(PostSettlementRequest request, CancellationToken ct = default);

    // Loan Renewal (Atomic Old-Loan Settlement + New Loan Application)
    Task<RenewalOperationResult> SubmitRenewalAsync(SubmitRenewalRequest request, CancellationToken ct = default);
}
