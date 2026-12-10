using System.Data;
using System.Data.Common;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public sealed class DashboardService : IDashboardService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public DashboardService(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<DashboardDataDto> GetDashboardAsync(DashboardFilterRequest filter, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var (rangeKey, fromDate, toDate) = ResolveDateRange(filter, today);

        // Enforce branch isolation for branch-scoped staff
        var isHeadOfficeRole = _tenant.UserRole is AppRoles.Admin or AppRoles.Accountant;
        var isBranchLocked = !isHeadOfficeRole && _tenant.BranchId.HasValue && _tenant.BranchId.Value != Guid.Empty;
        var effectiveBranchId = isBranchLocked ? _tenant.BranchId : filter.BranchId;

        var tenant = await _db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == _tenant.TenantId, ct);
        var orgName = tenant?.NameEn ?? "GCTL Microcredit Management System";

        var branches = await _db.Branches.AsNoTracking()
            .Where(b => b.IsActive && (!isBranchLocked || b.Id == effectiveBranchId))
            .OrderBy(b => b.BranchCode)
            .Select(b => new DashboardOptionDto(b.Id, $"{b.NameEn} ({b.BranchCode})"))
            .ToListAsync(ct);

        var products = await _db.LoanProducts.AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Code)
            .Select(p => new DashboardOptionDto(p.Id, p.NameEn))
            .ToListAsync(ct);

        var activeBranchLabel = effectiveBranchId.HasValue
            ? (branches.FirstOrDefault(b => b.Id == effectiveBranchId.Value)?.Label ?? "Assigned Branch")
            : "Head Office (All Branches)";

        var conn = _db.Database.GetDbConnection();
        var shouldClose = conn.State != ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync(ct);

        try
        {
            var summary = await ExecuteSummarySpAsync(conn, _tenant.TenantId, effectiveBranchId, fromDate, toDate, filter.LoanProductId, filter.LoanStatus, today, ct);
            var trends = await ExecuteChartTrendsSpAsync(conn, _tenant.TenantId, effectiveBranchId, filter.LoanProductId, filter.LoanStatus, toDate ?? today, ct);
            var branchPerf = await ExecuteBranchPerfSpAsync(conn, _tenant.TenantId, effectiveBranchId, fromDate, toDate, filter.LoanProductId, filter.LoanStatus, ct);
            var recentTx = await ExecuteRecentActivitiesSpAsync(conn, _tenant.TenantId, effectiveBranchId, fromDate, toDate, filter.LoanProductId, filter.LoanStatus, ct);
            var tasks = await LoadPendingTasksAsync(effectiveBranchId, summary.TotalOverdue, ct);

            return new DashboardDataDto(
                summary,
                trends,
                branchPerf,
                recentTx,
                tasks,
                branches,
                products,
                orgName,
                activeBranchLabel,
                isBranchLocked,
                effectiveBranchId,
                rangeKey,
                fromDate,
                toDate);
        }
        finally
        {
            if (shouldClose && conn.State == ConnectionState.Open)
                await conn.CloseAsync();
        }
    }

    public static (string RangeKey, DateOnly? FromDate, DateOnly? ToDate) ResolveDateRange(DashboardFilterRequest filter, DateOnly today)
    {
        var key = (filter.DateRange ?? "all").Trim().ToLowerInvariant();
        return key switch
        {
            "today" => ("today", today, today),
            "week" => ("week", today.AddDays(-6), today),
            "month" => ("month", new DateOnly(today.Year, today.Month, 1), new DateOnly(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month))),
            "year" => ("year", new DateOnly(today.Year, 1, 1), new DateOnly(today.Year, 12, 31)),
            "custom" when filter.FromDate.HasValue && filter.ToDate.HasValue && filter.FromDate.Value <= filter.ToDate.Value
                => ("custom", filter.FromDate.Value, filter.ToDate.Value),
            "custom" when filter.FromDate.HasValue
                => ("custom", filter.FromDate.Value, today),
            _ => ("all", null, null)
        };
    }

    private static async Task<DashboardSummaryDto> ExecuteSummarySpAsync(
        DbConnection conn, Guid tenantId, Guid? branchId, DateOnly? fromDate, DateOnly? toDate,
        Guid? productId, int? loanStatus, DateOnly today, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "dbo.sp_Dashboard_GetSummary";
        cmd.CommandType = CommandType.StoredProcedure;
        AddParam(cmd, "@TenantId", tenantId);
        AddParam(cmd, "@BranchId", branchId);
        AddParam(cmd, "@FromDate", fromDate?.ToDateTime(TimeOnly.MinValue));
        AddParam(cmd, "@ToDate", toDate?.ToDateTime(TimeOnly.MinValue));
        AddParam(cmd, "@LoanProductId", productId);
        AddParam(cmd, "@LoanStatus", loanStatus);
        AddParam(cmd, "@Today", today.ToDateTime(TimeOnly.MinValue));

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            return new DashboardSummaryDto(0, 0, 0, 0, 0, 0, 0, 0, 0m, 0m, 0m, 0, 0m, 0m, 0m, 0m, 0m, 0, 0m, 0m, 0m, 0m, 0, 0, 0m, 0m, 0m, true);
        }

        var totalMembers = GetInt(reader, "TotalMembers");
        var activeMembers = GetInt(reader, "ActiveMembers");
        var totalOut = GetDec(reader, "TotalOutstanding");
        var par1Amt = GetDec(reader, "Par1Amt");
        var par30Amt = GetDec(reader, "Par30Amt");
        var pendingApps = GetInt(reader, "PendingLoanApplications");
        var pendingWith = GetInt(reader, "PendingWithdrawals");
        var pendingKyc = GetInt(reader, "PendingKyc");

        return new DashboardSummaryDto(
            TotalMembers: totalMembers,
            ActiveMembers: activeMembers,
            InactiveMembers: GetInt(reader, "InactiveMembers"),
            ActiveRatio: totalMembers > 0 ? (int)Math.Round(activeMembers * 100.0 / totalMembers) : 0,
            TotalGroups: GetInt(reader, "TotalGroups"),
            ActiveLoansCount: GetInt(reader, "ActiveLoansCount"),
            PendingLoanApplications: pendingApps,
            ApprovedLoansCount: GetInt(reader, "ApprovedLoansCount"),
            TotalDisbursed: GetDec(reader, "TotalDisbursed"),
            TotalOutstanding: totalOut,
            TodayCollection: GetDec(reader, "TodayCollection"),
            TodayColCount: GetInt(reader, "TodayColCount"),
            MonthlyCollection: GetDec(reader, "MonthlyCollection"),
            TodaySavings: GetDec(reader, "TodaySavings"),
            TotalSavings: GetDec(reader, "TotalSavings"),
            TotalSavingsDeposits: GetDec(reader, "TotalSavingsDeposits"),
            TotalSavingsWithdrawals: GetDec(reader, "TotalSavingsWithdrawals"),
            OverdueInstallmentsCount: GetInt(reader, "OverdueInstallmentsCount"),
            TotalOverdue: GetDec(reader, "TotalOverdue"),
            Par1Pct: totalOut > 0m ? Math.Round(par1Amt * 100m / totalOut, 1) : 0m,
            Par30Amt: par30Amt,
            Par30Pct: totalOut > 0m ? Math.Round(par30Amt * 100m / totalOut, 1) : 0m,
            PendingApprovals: pendingApps + pendingWith + pendingKyc,
            PendingApps: pendingApps,
            CashBalance: GetDec(reader, "CashBalance"),
            BankBalance: GetDec(reader, "BankBalance"),
            NetSurplus: Math.Round(GetDec(reader, "NetSurplus"), 2),
            IsTrialBalanced: GetBool(reader, "IsTrialBalanced"));
    }

    private static async Task<List<DashboardMonthTrendDto>> ExecuteChartTrendsSpAsync(
        DbConnection conn, Guid tenantId, Guid? branchId, Guid? productId, int? loanStatus, DateOnly endDate, CancellationToken ct)
    {
        var list = new List<DashboardMonthTrendDto>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "dbo.sp_Dashboard_GetChartTrends";
        cmd.CommandType = CommandType.StoredProcedure;
        AddParam(cmd, "@TenantId", tenantId);
        AddParam(cmd, "@BranchId", branchId);
        AddParam(cmd, "@LoanProductId", productId);
        AddParam(cmd, "@LoanStatus", loanStatus);
        AddParam(cmd, "@EndDate", endDate.ToDateTime(TimeOnly.MinValue));

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(new DashboardMonthTrendDto(
                GetStr(reader, "MonthLabel"),
                GetDec(reader, "Collected"),
                GetDec(reader, "Disbursed"),
                GetDec(reader, "SavingsDeposits"),
                GetDec(reader, "SavingsWithdrawals")));
        }
        return list;
    }

    private static async Task<List<DashboardBranchPerfDto>> ExecuteBranchPerfSpAsync(
        DbConnection conn, Guid tenantId, Guid? branchId, DateOnly? fromDate, DateOnly? toDate,
        Guid? productId, int? loanStatus, CancellationToken ct)
    {
        var list = new List<DashboardBranchPerfDto>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "dbo.sp_Dashboard_GetBranchPerformance";
        cmd.CommandType = CommandType.StoredProcedure;
        AddParam(cmd, "@TenantId", tenantId);
        AddParam(cmd, "@BranchId", branchId);
        AddParam(cmd, "@FromDate", fromDate?.ToDateTime(TimeOnly.MinValue));
        AddParam(cmd, "@ToDate", toDate?.ToDateTime(TimeOnly.MinValue));
        AddParam(cmd, "@LoanProductId", productId);
        AddParam(cmd, "@LoanStatus", loanStatus);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(new DashboardBranchPerfDto(
                GetStr(reader, "BranchName"),
                GetDec(reader, "Disbursed"),
                GetDec(reader, "Collections"),
                GetDec(reader, "Savings")));
        }
        return list;
    }

    private static async Task<List<DashboardTxDto>> ExecuteRecentActivitiesSpAsync(
        DbConnection conn, Guid tenantId, Guid? branchId, DateOnly? fromDate, DateOnly? toDate,
        Guid? productId, int? loanStatus, CancellationToken ct)
    {
        var list = new List<DashboardTxDto>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "dbo.sp_Dashboard_GetRecentActivities";
        cmd.CommandType = CommandType.StoredProcedure;
        AddParam(cmd, "@TenantId", tenantId);
        AddParam(cmd, "@BranchId", branchId);
        AddParam(cmd, "@FromDate", fromDate?.ToDateTime(TimeOnly.MinValue));
        AddParam(cmd, "@ToDate", toDate?.ToDateTime(TimeOnly.MinValue));
        AddParam(cmd, "@LoanProductId", productId);
        AddParam(cmd, "@LoanStatus", loanStatus);
        AddParam(cmd, "@TopN", 8);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var dt = DateOnly.FromDateTime(Convert.ToDateTime(reader["TxDate"]));
            list.Add(new DashboardTxDto(
                dt,
                GetStr(reader, "RefNo"),
                GetStr(reader, "TxType"),
                GetStr(reader, "MemberName"),
                GetStr(reader, "BranchCode"),
                GetDec(reader, "Amount"),
                GetBool(reader, "IsInflow")));
        }
        return list;
    }

    private async Task<List<DashboardTaskDto>> LoadPendingTasksAsync(Guid? branchId, decimal totalOverdue, CancellationToken ct)
    {
        var tasks = new List<DashboardTaskDto>();
        var pendingLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Where(l => (!branchId.HasValue || l.BranchId == branchId.Value)
                     && (l.Status == LoanStatus.Pending || l.Status == LoanStatus.Verified || l.Status == LoanStatus.Approved))
            .OrderByDescending(l => l.CreatedAtUtc)
            .Take(10)
            .ToListAsync(ct);

        foreach (var l in pendingLoans.Where(x => x.Status is LoanStatus.Pending or LoanStatus.Verified))
            tasks.Add(new DashboardTaskDto("fa-file-signature text-primary", $"Approve Loan {l.LoanCode}", $"{l.Member?.FullName} • ৳ {l.RequestedAmount:N2}", "LoansMvc", "Approval", "", "Review"));

        foreach (var l in pendingLoans.Where(x => x.Status == LoanStatus.Approved))
            tasks.Add(new DashboardTaskDto("fa-money-bill-transfer text-success", $"Disburse Loan {l.LoanCode}", $"{l.Member?.FullName} • ৳ {l.ApprovedAmount:N2}", "LoansMvc", "Disbursement", "", "Disburse"));

        var withdrawals = await _db.SavingsWithdrawalRequests.AsNoTracking()
            .Include(w => w.Member)
            .Where(w => (!branchId.HasValue || w.BranchId == branchId.Value)
                     && (w.Status == WithdrawalRequestStatus.Pending || w.Status == WithdrawalRequestStatus.Approved))
            .Take(5)
            .ToListAsync(ct);

        foreach (var w in withdrawals)
            tasks.Add(new DashboardTaskDto("fa-piggy-bank text-warning", $"Savings Withdrawal {w.RequestCode} ({w.Status})", $"{w.Member?.FullName} • ৳ {w.Amount:N2}", "SavingsMvc", "Index", "withdraw", "Process"));

        var pendingKyc = await _db.Members.AsNoTracking()
            .Where(m => (!branchId.HasValue || m.BranchId == branchId.Value) && m.VerificationStatus == KycVerificationStatus.Pending)
            .Take(5)
            .ToListAsync(ct);

        foreach (var m in pendingKyc)
            tasks.Add(new DashboardTaskDto("fa-user-check text-info", $"Verify Member {m.MemberCode}", $"{m.FullName} • NID {m.NidNumber}", "MembersMvc", "Verification", "", "Verify"));

        if (totalOverdue > 0m)
            tasks.Add(new DashboardTaskDto("fa-triangle-exclamation text-danger", "Recover Overdue Installments", $"Total Overdue: ৳ {totalOverdue:N2}", "CollectionsMvc", "Due", "", "View Due"));

        return tasks;
    }

    private static void AddParam(DbCommand cmd, string name, object? val)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = val ?? DBNull.Value;
        cmd.Parameters.Add(p);
    }

    private static int GetInt(DbDataReader r, string col) => r[col] is DBNull ? 0 : Convert.ToInt32(r[col]);
    private static decimal GetDec(DbDataReader r, string col) => r[col] is DBNull ? 0m : Convert.ToDecimal(r[col]);
    private static bool GetBool(DbDataReader r, string col) => r[col] is not DBNull && Convert.ToBoolean(r[col]);
    private static string GetStr(DbDataReader r, string col) => r[col] is DBNull ? "-" : Convert.ToString(r[col]) ?? "-";
}
