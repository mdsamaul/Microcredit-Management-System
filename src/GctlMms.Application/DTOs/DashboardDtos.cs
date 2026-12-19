namespace GctlMms.Application.DTOs;

public sealed record DashboardFilterRequest(
    string DateRange = "all",
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? BranchId = null,
    Guid? LoanProductId = null,
    int? LoanStatus = null);

public sealed record DashboardOptionDto(Guid Id, string Label);

public sealed record DashboardSummaryDto(
    int TotalMembers,
    int ActiveMembers,
    int InactiveMembers,
    int ActiveRatio,
    int TotalGroups,
    int ActiveLoansCount,
    int PendingLoanApplications,
    int ApprovedLoansCount,
    decimal TotalDisbursed,
    decimal TotalOutstanding,
    decimal TodayCollection,
    int TodayColCount,
    decimal MonthlyCollection,
    decimal TodaySavings,
    decimal TotalSavings,
    decimal TotalSavingsDeposits,
    decimal TotalSavingsWithdrawals,
    int OverdueInstallmentsCount,
    decimal TotalOverdue,
    decimal Par1Pct,
    decimal Par30Amt,
    decimal Par30Pct,
    int PendingApprovals,
    int PendingApps,
    decimal CashBalance,
    decimal BankBalance,
    decimal NetSurplus,
    bool IsTrialBalanced);

public sealed record DashboardMonthTrendDto(
    string Label,
    decimal Collected,
    decimal Disbursed,
    decimal SavingsDeposits,
    decimal SavingsWithdrawals);

public sealed record DashboardBranchPerfDto(
    string BranchName,
    decimal Disbursed,
    decimal Collections,
    decimal Savings);

public sealed record DashboardTxDto(
    DateOnly Date,
    string Ref,
    string Type,
    string MemberName,
    string BranchCode,
    decimal Amount,
    bool IsInflow);

public sealed record DashboardTaskDto(
    string IconClass,
    string Title,
    string Meta,
    string Controller,
    string Action,
    string RouteTab,
    string ButtonText);

public sealed record DashboardDataDto(
    DashboardSummaryDto Summary,
    List<DashboardMonthTrendDto> MonthlyTrends,
    List<DashboardBranchPerfDto> BranchPerformance,
    List<DashboardTxDto> RecentTransactions,
    List<DashboardTaskDto> PendingTasks,
    List<DashboardOptionDto> Branches,
    List<DashboardOptionDto> LoanProducts,
    string OrgName,
    string ActiveBranchLabel,
    bool IsBranchLocked,
    Guid? EffectiveBranchId,
    string EffectiveDateRange,
    DateOnly? EffectiveFromDate,
    DateOnly? EffectiveToDate);
