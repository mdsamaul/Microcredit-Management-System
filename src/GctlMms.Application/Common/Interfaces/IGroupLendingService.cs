using GctlMms.Application.DTOs;

namespace GctlMms.Application.Common.Interfaces;

public interface IGroupLendingService
{
    // A & B. Samity / Group Management & Formation Verification
    Task<List<SamityListItemDto>> GetSamitiesAsync(Guid? branchId = null, string? status = null, string? search = null, CancellationToken ct = default);
    Task<SamityListItemDto?> GetSamityByIdAsync(Guid id, CancellationToken ct = default);
    Task<SamityOperationResult> SaveSamityAsync(SaveSamityRequest request, CancellationToken ct = default);
    Task<SamityOperationResult> VerifySamityAsync(Guid id, VerifySamityRequest request, CancellationToken ct = default);
    Task<SamityOperationResult> EnrollMemberAsync(Guid samityId, EnrollSamityMemberRequest request, CancellationToken ct = default);
    Task<SamityOperationResult> WithdrawMemberAsync(Guid samityId, WithdrawSamityMemberRequest request, CancellationToken ct = default);
    Task<SamityOperationResult> DeleteSamityAsync(Guid id, CancellationToken ct = default);

    // D & E. Group Loan Applications & Maker-Checker Approval
    Task<List<GroupLoanApplicationListItemDto>> GetGroupLoansAsync(Guid? branchId = null, Guid? samityId = null, string? status = null, CancellationToken ct = default);
    Task<GroupLoanApplicationDetailDto?> GetGroupLoanByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<GroupLoanAllocationDto>> EvaluateGroupMembersEligibilityAsync(Guid samityId, Guid loanProductId, CancellationToken ct = default);
    Task<GroupLoanOperationResult> SaveGroupLoanApplicationAsync(SaveGroupLoanApplicationRequest request, CancellationToken ct = default);
    Task<GroupLoanOperationResult> ReviewGroupLoanAsync(Guid id, ReviewGroupLoanRequest request, CancellationToken ct = default);

    // F. Group Loan Disbursement
    Task<GroupLoanOperationResult> DisburseGroupLoanAsync(Guid id, DisburseGroupLoanRequest request, CancellationToken ct = default);

    // G. Group Meeting Collection
    Task<GroupCollectionSheetDto?> GetGroupCollectionSheetAsync(Guid samityId, DateOnly? asOfDate = null, CancellationToken ct = default);
    Task<GroupCollectionOperationResult> CollectGroupMeetingAsync(CollectGroupMeetingRequest request, CancellationToken ct = default);

    // H. Group Performance & Monitoring
    Task<GroupPerformanceSummaryDto> GetPerformanceSummaryAsync(Guid? branchId = null, Guid? samityId = null, DateOnly? fromDate = null, DateOnly? toDate = null, CancellationToken ct = default);
}
