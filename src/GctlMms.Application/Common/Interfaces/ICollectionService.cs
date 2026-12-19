using GctlMms.Application.DTOs;

namespace GctlMms.Application.Common.Interfaces;

public interface ICollectionService
{
    Task<CollectionHistoryResultDto> GetCollectionsAsync(CollectionFilterRequest filter, CancellationToken ct = default);
    Task<List<CollectionLoanOptionDto>> SearchActiveLoansAsync(string? search = null, Guid? branchId = null, CancellationToken ct = default);
    Task<CollectionReceiptDto?> GetReceiptAsync(Guid id, CancellationToken ct = default);
    Task<CollectionOperationResult> CollectAsync(RecordCollectionRequest request, CancellationToken ct = default);
    Task<CollectionVerifyResult> VerifyCashAsync(Guid id, CancellationToken ct = default);
    Task<CollectionReversalResult> ReverseAsync(Guid id, ReverseCollectionRequest request, CancellationToken ct = default);
    Task<ParReportResultDto> GetParReportAsync(Guid? branchId = null, CancellationToken ct = default);
    Task<List<CollectorSummaryItemDto>> GetCollectorSummaryAsync(Guid? branchId = null, DateOnly? fromDate = null, DateOnly? toDate = null, CancellationToken ct = default);
}
