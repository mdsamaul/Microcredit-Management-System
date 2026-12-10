using System.Text.Json;
using GctlMms.Application.DTOs;

namespace GctlMms.Web.Models;

public sealed class DashboardViewModel
{
    public DashboardSummaryDto Summary { get; init; } = null!;
    public List<DashboardMonthTrendDto> MonthlyTrends { get; init; } = new();
    public List<DashboardBranchPerfDto> BranchPerformance { get; init; } = new();
    public List<DashboardTxDto> RecentTransactions { get; init; } = new();
    public List<DashboardTaskDto> PendingTasks { get; init; } = new();
    public List<DashboardOptionDto> Branches { get; init; } = new();
    public List<DashboardOptionDto> LoanProducts { get; init; } = new();

    public string OrgName { get; init; } = "GCTL Microcredit Management System";
    public string ActiveBranchLabel { get; init; } = "Head Office (All Branches)";
    public string UserRole { get; init; } = "Staff";
    public bool IsBranchLocked { get; init; }

    public Guid? EffectiveBranchId { get; init; }
    public string EffectiveDateRange { get; init; } = "all";
    public DateOnly? EffectiveFromDate { get; init; }
    public DateOnly? EffectiveToDate { get; init; }
    public Guid? LoanProductId { get; init; }
    public int? LoanStatus { get; init; }

    public string InitialPayloadJson => JsonSerializer.Serialize(new
    {
        monthLabels = MonthlyTrends.Select(m => m.Label),
        monthCol = MonthlyTrends.Select(m => m.Collected),
        monthDisb = MonthlyTrends.Select(m => m.Disbursed),
        monthSavDep = MonthlyTrends.Select(m => m.SavingsDeposits),
        monthSavWith = MonthlyTrends.Select(m => m.SavingsWithdrawals),
        branchLabels = BranchPerformance.Select(b => b.BranchName),
        branchDisb = BranchPerformance.Select(b => b.Disbursed),
        branchCol = BranchPerformance.Select(b => b.Collections),
        branchSav = BranchPerformance.Select(b => b.Savings)
    });

    public static DashboardViewModel FromDto(DashboardDataDto dto, DashboardFilterRequest filter, string userRole) => new()
    {
        Summary = dto.Summary,
        MonthlyTrends = dto.MonthlyTrends,
        BranchPerformance = dto.BranchPerformance,
        RecentTransactions = dto.RecentTransactions,
        PendingTasks = dto.PendingTasks,
        Branches = dto.Branches,
        LoanProducts = dto.LoanProducts,
        OrgName = dto.OrgName,
        ActiveBranchLabel = dto.ActiveBranchLabel,
        UserRole = userRole,
        IsBranchLocked = dto.IsBranchLocked,
        EffectiveBranchId = dto.EffectiveBranchId,
        EffectiveDateRange = dto.EffectiveDateRange,
        EffectiveFromDate = dto.EffectiveFromDate,
        EffectiveToDate = dto.EffectiveToDate,
        LoanProductId = filter.LoanProductId,
        LoanStatus = filter.LoanStatus
    };
}
