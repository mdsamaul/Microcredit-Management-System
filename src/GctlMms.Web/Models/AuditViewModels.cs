using GctlMms.Application.DTOs;

namespace GctlMms.Web.Models;

public class AuditDashboardPageViewModel
{
    public required string ActiveSection { get; init; }
    public required AuditControlDashboardResultDto Data { get; init; }
}
