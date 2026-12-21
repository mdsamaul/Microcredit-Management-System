using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;

namespace GctlMms.Application.Common.Interfaces;

public interface IOperationsControlService
{
    // Cash Handover (Officer -> Cashier -> Manager)
    Task<CashHandoverExpectedBreakdownDto?> GetExpectedHandoverBreakdownAsync(
        Guid branchId, DateOnly date, string? officerUserName = null, CancellationToken ct = default);

    Task<CashHandoverListResultDto> GetHandoversAsync(
        Guid? branchId = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CashHandoverStage? stage = null,
        string? officerUserName = null,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default);

    Task<CashHandoverDto?> GetHandoverByIdAsync(Guid id, CancellationToken ct = default);

    Task<CashHandoverOperationResult> SubmitHandoverAsync(
        SubmitCashHandoverRequest request, CancellationToken ct = default);

    Task<CashHandoverOperationResult> CashierReceiveHandoverAsync(
        Guid id, CashierReceiveHandoverRequest request, CancellationToken ct = default);

    Task<CashHandoverOperationResult> ManagerApproveHandoverAsync(
        Guid id, ManagerApproveHandoverRequest request, CancellationToken ct = default);

    Task<CashHandoverOperationResult> ResolveDiscrepancyAsync(
        Guid id, ResolveHandoverDiscrepancyRequest request, CancellationToken ct = default);

    // Day-End Close & Controlled Reopening
    Task<DayEndPreviewDto?> GetDayEndPreviewAsync(
        Guid branchId, DateOnly businessDate, CancellationToken ct = default);

    Task<List<BranchDayEndCloseDto>> GetDayEndHistoryListAsync(
        Guid? branchId = null, DateOnly? fromDate = null, DateOnly? toDate = null, CancellationToken ct = default);

    Task<BranchDayEndCloseDto?> GetDayEndByIdAsync(Guid id, CancellationToken ct = default);

    Task<DayEndOperationResult> RequestDayEndCloseAsync(
        RequestDayEndCloseRequest request, CancellationToken ct = default);

    Task<DayEndOperationResult> ApproveDayEndCloseAsync(
        Guid id, ApproveDayEndCloseRequest request, CancellationToken ct = default);

    Task<DayEndOperationResult> ReopenDayEndCloseAsync(
        Guid id, ReopenDayEndCloseRequest request, CancellationToken ct = default);

    // Closed-Date Guard for Financial Transaction Services
    Task<ClosedDateGuardResult> EnsureBranchBusinessDateOpenAsync(
        Guid branchId, DateOnly businessDate, CancellationToken ct = default);
}
