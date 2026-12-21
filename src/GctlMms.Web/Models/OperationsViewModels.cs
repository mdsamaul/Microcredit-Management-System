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

public sealed record ProvisionClassBucketDto(
    string Key,
    int MinDpd,
    int MaxDpd,
    decimal RatePct,
    int LoanCount,
    decimal OutstandingPrincipal,
    decimal RequiredProvision);

public sealed record LoanProvisionRowDto(
    Guid LoanId,
    string LoanCode,
    string MemberName,
    string BranchName,
    int Dpd,
    string ClassKey,
    decimal OutstandingPrincipal,
    decimal RatePct,
    decimal RequiredProvision,
    bool EligibleForWriteOff);

public class ProvisioningPageViewModel
{
    public Guid? SelectedBranchId { get; set; }
    public bool IsBranchLocked { get; set; }
    public bool CanApproveWriteOff { get; set; }
    public int WriteOffDpdThreshold { get; set; } = 180;
    public decimal TotalOutstandingPrincipal { get; set; }
    public decimal TotalRequiredProvision { get; set; }
    public decimal ReserveBookedGl1115 { get; set; }
    public decimal ShortfallOrExcess => TotalRequiredProvision - ReserveBookedGl1115;
    public List<BranchDto> Branches { get; set; } = new();
    public List<ProvisionClassBucketDto> ClassSummary { get; set; } = new();
    public List<LoanProvisionRowDto> LoanRows { get; set; } = new();
    public List<LoanLifecycleLoanSummaryDto> WriteOffEligibleLoans { get; set; } = new();
    public List<WriteOffRequestDto> WriteOffRequests { get; set; } = new();
}

public sealed record OfficerPerformanceRowDto(
    string OfficerName,
    int ReceiptsCount,
    int MemberCount,
    decimal TotalCollected,
    decimal PrincipalCollected,
    decimal InterestCollected,
    decimal PenaltyCollected,
    decimal? TargetAmount,
    decimal? AchievementPct,
    int CashVerifiedPct,
    int ApplicationsSubmitted,
    decimal ApplicationsAmount);

public class OfficerPerformancePageViewModel
{
    public string Period { get; set; } = "month";
    public string PeriodLabel { get; set; } = "This month";
    public Guid? SelectedBranchId { get; set; }
    public bool IsBranchLocked { get; set; }
    public bool TargetPersistenceAvailable { get; set; }
    public List<BranchDto> Branches { get; set; } = new();
    public List<OfficerPerformanceRowDto> Rows { get; set; } = new();
    public decimal TotalCollected => Rows.Sum(r => r.TotalCollected);
    public int TotalReceipts => Rows.Sum(r => r.ReceiptsCount);
    public int TotalApplications => Rows.Sum(r => r.ApplicationsSubmitted);
}

public class BackupRestorePageViewModel
{
    public int MembersCount { get; set; }
    public int LoansCount { get; set; }
    public int CollectionsCount { get; set; }
    public int SavingsAccountsCount { get; set; }
    public int VouchersCount { get; set; }
    public int AuditEventsCount { get; set; }
    public bool BackupPersistenceAvailable { get; set; }
}
