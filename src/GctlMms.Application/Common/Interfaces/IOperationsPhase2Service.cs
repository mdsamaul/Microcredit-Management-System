using GctlMms.Application.DTOs;

namespace GctlMms.Application.Common.Interfaces;

public interface IOperationsPhase2Service
{
    // Provisioning Configuration & Runs
    Task<List<LoanProvisionConfigDto>> GetProvisionConfigsAsync(CancellationToken ct = default);
    Task<(bool Success, string Message, int StatusCode)> SaveProvisionConfigsAsync(
        List<SaveProvisionConfigItemRequest> items, CancellationToken ct = default);
    Task<ProvisionOperationResult> CreateProvisionRunAsync(
        CreateProvisionRunRequest request, CancellationToken ct = default);
    Task<ProvisionOperationResult> PostProvisionRunAsync(
        Guid runId, CancellationToken ct = default);
    Task<List<LoanProvisionRunDto>> GetProvisionRunsAsync(
        Guid? branchId = null, CancellationToken ct = default);

    // Officer Performance Targets, History & Authoritative Scorecard
    Task<OfficerPerformanceOperationResult> UpsertOfficerTargetAsync(
        UpsertOfficerTargetRequest request, CancellationToken ct = default);
    Task<List<OfficerPerformanceTargetDto>> GetOfficerTargetsAsync(
        Guid? branchId = null, string? periodMonth = null, CancellationToken ct = default);
    Task<List<OfficerScorecardRowDto>> GetOfficerScorecardAsync(
        Guid? branchId, DateOnly fromDate, DateOnly toDate, string? periodMonth = null, bool persistSnapshot = false, CancellationToken ct = default);

    // Backup, Restore & Data Integrity Persistence
    Task<SystemBackupLogDto> RecordBackupMetadataAsync(
        RecordBackupMetadataRequest request, CancellationToken ct = default);
    Task<(bool Success, string Message, int StatusCode, SystemBackupLogDto? Data)> VerifyBackupLogAsync(
        Guid backupLogId, string? remarks = null, CancellationToken ct = default);
    Task<List<SystemBackupLogDto>> GetBackupLogsAsync(CancellationToken ct = default);
    Task<DataIntegrityCheckLogDto> RunAndPersistIntegrityCheckAsync(
        Guid? branchId = null, CancellationToken ct = default);
    Task<List<DataIntegrityCheckLogDto>> GetIntegrityCheckLogsAsync(CancellationToken ct = default);
}
