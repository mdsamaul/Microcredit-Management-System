using System.Security.Claims;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Web.Controllers;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GctlMms.Tests;

public class DashboardTests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync()
    {
        _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
        await IsolatedTestDbHelper.EnsureDashboardStoredProceduresAsync(_connStr);
    }

    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; init; }
        public Guid? BranchId { get; init; }
        public string? UserId { get; init; } = "test-user";
        public string? UserName { get; init; } = "test-user";
        public string? UserRole { get; init; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed class StubDashboardService : IDashboardService
    {
        public DashboardFilterRequest? LastFilter { get; private set; }
        public DashboardDataDto Result { get; set; } = new(
            new DashboardSummaryDto(10, 8, 2, 80, 3, 5, 1, 2, 200000m, 150000m, 5000m, 2, 25000m, 1200m, 40000m, 50000m, 10000m, 1, 3000m, 20m, 10000m, 6.7m, 3, 1, 120000m, 300000m, 18000m, true),
            new List<DashboardMonthTrendDto> { new("Dec", 25000m, 60000m, 10000m, 2000m) },
            new List<DashboardBranchPerfDto> { new("Dhaka Main", 200000m, 50000m, 40000m) },
            new List<DashboardTxDto> { new(new DateOnly(2026, 12, 10), "RCP-1001", "Loan Collection", "Fatema", "BR-01", 5000m, true) },
            new List<DashboardTaskDto>(),
            new List<DashboardOptionDto>(),
            new List<DashboardOptionDto>(),
            "Surma MMS", "Head Office (All Branches)", false, null, "all", null, null);

        public Task<DashboardDataDto> GetDashboardAsync(DashboardFilterRequest filter, CancellationToken ct = default)
        {
            LastFilter = filter;
            return Task.FromResult(Result);
        }
    }

    private AppDbContext CreateSqlDb(ITenantContext tenant)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(_connStr).Options;
        return new AppDbContext(opts, tenant);
    }

    [Theory]
    [InlineData("today", 0, 0)]
    [InlineData("week", -6, 0)]
    [InlineData("all", null, null)]
    public void ResolveDateRange_ComputesExpectedBounds(string range, int? fromOffset, int? toOffset)
    {
        var today = new DateOnly(2026, 12, 10);
        var (key, from, to) = DashboardService.ResolveDateRange(new DashboardFilterRequest(range), today);

        Assert.Equal(range, key);
        Assert.Equal(fromOffset.HasValue ? today.AddDays(fromOffset.Value) : null, from);
        Assert.Equal(toOffset.HasValue ? today.AddDays(toOffset.Value) : null, to);
    }

    [Fact]
    public void ResolveDateRange_CustomMonthAndYear_ReturnsExactCalendarBounds()
    {
        var today = new DateOnly(2026, 12, 10);
        var (_, mFrom, mTo) = DashboardService.ResolveDateRange(new DashboardFilterRequest("month"), today);
        Assert.Equal(new DateOnly(2026, 12, 1), mFrom);
        Assert.Equal(new DateOnly(2026, 12, 31), mTo);

        var (_, yFrom, yTo) = DashboardService.ResolveDateRange(new DashboardFilterRequest("year"), today);
        Assert.Equal(new DateOnly(2026, 1, 1), yFrom);
        Assert.Equal(new DateOnly(2026, 12, 31), yTo);
    }

    [Fact]
    public void ViewModel_FromDto_MapsAllFieldsAndJson()
    {
        var svc = new StubDashboardService();
        var filter = new DashboardFilterRequest("month");
        var vm = DashboardViewModel.FromDto(svc.Result, filter, AppRoles.Admin);

        Assert.Equal(10, vm.Summary.TotalMembers);
        Assert.Equal(150000m, vm.Summary.TotalOutstanding);
        Assert.Equal("Surma MMS", vm.OrgName);
        Assert.Contains("Dec", vm.InitialPayloadJson);
        Assert.Contains("Dhaka Main", vm.InitialPayloadJson);
    }

    [Fact]
    public async Task DashboardController_IndexAndGetData_UseServiceAndReturnExpectedResults()
    {
        var svc = new StubDashboardService();
        var ctrl = new DashboardController(svc)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, AppRoles.Manager) }, "Test"))
                }
            }
        };

        var viewRes = await ctrl.Index("week") as ViewResult;
        Assert.NotNull(viewRes);
        var vm = Assert.IsType<DashboardViewModel>(viewRes!.Model);
        Assert.Equal(AppRoles.Manager, vm.UserRole);
        Assert.Equal("week", svc.LastFilter!.DateRange);

        var jsonRes = await ctrl.GetData("today") as JsonResult;
        Assert.NotNull(jsonRes);
        Assert.IsType<DashboardDataDto>(jsonRes!.Value);
    }

    [Fact]
    public async Task DashboardService_EmptyTenantDataset_ReturnsZeroesSafely()
    {
        var emptyTenant = new StubTenantContext { TenantId = Guid.NewGuid(), UserRole = AppRoles.Admin };
        await using var db = CreateSqlDb(emptyTenant);
        var svc = new DashboardService(db, emptyTenant);

        var dto = await svc.GetDashboardAsync(new DashboardFilterRequest("all"));

        Assert.Equal(0, dto.Summary.TotalMembers);
        Assert.Equal(0m, dto.Summary.TotalDisbursed);
        Assert.Equal(0m, dto.Summary.CashBalance);
        Assert.True(dto.Summary.IsTrialBalanced);
        Assert.Equal(6, dto.MonthlyTrends.Count);
        Assert.Empty(dto.RecentTransactions);
    }

    [Fact]
    public async Task DashboardService_LiveDatabase_EnforcesBranchAndTenantIsolation()
    {
        var probeTenant = new StubTenantContext { TenantId = Guid.Empty, UserRole = AppRoles.Admin };
        await using var probeDb = CreateSqlDb(probeTenant);
        var tenant = await probeDb.Tenants.AsNoTracking().FirstOrDefaultAsync();
        var branches = await probeDb.Branches.AsNoTracking().OrderBy(b => b.BranchCode).ToListAsync();
        if (tenant is null || branches.Count < 2) return;

        var adminCtx = new StubTenantContext { TenantId = tenant.Id, UserRole = AppRoles.Admin };
        await using var adminDb = CreateSqlDb(adminCtx);
        var adminSvc = new DashboardService(adminDb, adminCtx);
        var adminData = await adminSvc.GetDashboardAsync(new DashboardFilterRequest("all"));
        Assert.False(adminData.IsBranchLocked);
        Assert.True(adminData.Summary.IsTrialBalanced);

        var branchCtx = new StubTenantContext { TenantId = tenant.Id, BranchId = branches[0].Id, UserRole = AppRoles.LoanOfficer };
        await using var branchDb = CreateSqlDb(branchCtx);
        var branchSvc = new DashboardService(branchDb, branchCtx);
        // Even if officer passes another branchId, service locks to their assigned BranchId
        var officerData = await branchSvc.GetDashboardAsync(new DashboardFilterRequest("all", BranchId: branches[1].Id));
        Assert.True(officerData.IsBranchLocked);
        Assert.Equal(branches[0].Id, officerData.EffectiveBranchId);
        Assert.Single(officerData.BranchPerformance);
    }

    [Fact]
    public async Task DashboardController_GetData_RejectsInvalidCustomDateRange()
    {
        var svc = new StubDashboardService();
        var ctrl = new DashboardController(svc);
        var res = await ctrl.GetData("custom", new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 1));
        Assert.IsType<BadRequestObjectResult>(res);
    }

    [Fact]
    public async Task DashboardService_LiveDatabase_FinancialTotalsMatchIndependentEfQueries()
    {
        var probeCtx = new StubTenantContext { TenantId = Guid.Empty, UserRole = AppRoles.Admin };
        await using var probeDb = CreateSqlDb(probeCtx);
        var tenant = await probeDb.Tenants.AsNoTracking().FirstOrDefaultAsync();
        if (tenant is null) return;

        var adminCtx = new StubTenantContext { TenantId = tenant.Id, UserRole = AppRoles.Admin };
        await using var db = CreateSqlDb(adminCtx);
        var svc = new DashboardService(db, adminCtx);
        var dto = await svc.GetDashboardAsync(new DashboardFilterRequest("all"));

        var expectedMembers = await db.Members.AsNoTracking().CountAsync();
        var expectedDisbursed = await db.Loans.AsNoTracking()
            .Where(l => l.Status == LoanStatus.Active || l.Status == LoanStatus.Closed)
            .SumAsync(l => (decimal?)l.ApprovedAmount) ?? 0m;
        var expectedSavings = await db.SavingsAccounts.AsNoTracking()
            .SumAsync(s => (decimal?)s.Balance) ?? 0m;

        Assert.Equal(expectedMembers, dto.Summary.TotalMembers);
        Assert.Equal(expectedDisbursed, dto.Summary.TotalDisbursed);
        Assert.Equal(expectedSavings, dto.Summary.TotalSavings);

        // Also test Product & Status filters execute cleanly
        var product = await db.LoanProducts.AsNoTracking().FirstOrDefaultAsync();
        if (product is not null)
        {
            var prodFiltered = await svc.GetDashboardAsync(new DashboardFilterRequest("month", LoanProductId: product.Id, LoanStatus: (int)LoanStatus.Active));
            Assert.Equal("month", prodFiltered.EffectiveDateRange);
            Assert.Equal(6, prodFiltered.MonthlyTrends.Count);
        }
    }
}
