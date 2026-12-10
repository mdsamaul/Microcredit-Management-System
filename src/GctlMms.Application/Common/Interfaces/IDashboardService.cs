using GctlMms.Application.DTOs;

namespace GctlMms.Application.Common.Interfaces;

public interface IDashboardService
{
    Task<DashboardDataDto> GetDashboardAsync(DashboardFilterRequest filter, CancellationToken ct = default);
}
