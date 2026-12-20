using GctlMms.Application.DTOs;

namespace GctlMms.Application.Common.Interfaces;

public interface IAuditControlService
{
    Task<AuditControlDashboardResultDto> GetDashboardAsync(AuditTrailFilterRequest filter, CancellationToken ct = default);
    Task<byte[]> ExportTrailCsvAsync(AuditTrailFilterRequest filter, CancellationToken ct = default);
    Task<AuditReviewOperationResultDto> ReviewExceptionAsync(ReviewAuditExceptionRequest request, CancellationToken ct = default);
}
