using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;

namespace GctlMms.Web.Models;

public class CashHandoverPageViewModel
{
    public Guid? SelectedBranchId { get; set; }
    public DateOnly SelectedDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    public CashHandoverStage? StageFilter { get; set; }
    public string? OfficerFilter { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;

    public bool IsBranchLocked { get; set; }
    public string CurrentUserName { get; set; } = string.Empty;
    public string CurrentUserRole { get; set; } = string.Empty;

    public List<BranchDto> Branches { get; set; } = new();
    public CashHandoverExpectedBreakdownDto? ExpectedBreakdown { get; set; }
    public CashHandoverListResultDto Handovers { get; set; } = new(
        new List<CashHandoverDto>(),
        new CashHandoverSummaryDto(0, 0, 0, 0, 0, 0, 0m, 0m, 0m),
        0, 1, 25);
}

public class DayEndPageViewModel
{
    public Guid SelectedBranchId { get; set; }
    public DateOnly SelectedBusinessDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public bool IsBranchLocked { get; set; }
    public string CurrentUserName { get; set; } = string.Empty;
    public string CurrentUserRole { get; set; } = string.Empty;

    public List<BranchDto> Branches { get; set; } = new();
    public DayEndPreviewDto? Preview { get; set; }
    public List<BranchDayEndCloseDto> HistoryList { get; set; } = new();
}
