using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Web.Controllers;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GctlMms.Tests;

public class BranchTests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync() => _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; init; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; init; }
        public string? UserId { get; init; } = "test-user";
        public string? UserName { get; init; } = "test-user";
        public string? UserRole { get; init; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed class StubBranchService : IBranchService
    {
        public BranchFilterRequest? LastFilter { get; private set; }
        public BranchDetailsDto? DetailsResult { get; set; }
        public BranchOperationResult OperationResult { get; set; } = new(true, null, 200);

        public Task<BranchListResultDto> GetBranchesAsync(BranchFilterRequest filter, CancellationToken ct = default)
        {
            LastFilter = filter;
            var items = new List<BranchListItemDto>
            {
                new(Guid.NewGuid(), "BR-01", "DH", "Dhaka Main Branch", "ঢাকা প্রধান শাখা", "Motijheel", "01711-000001", "Md. Karim", new DateOnly(2025, 1, 1), true, 12, 5, 120000m, 10, 45000m, 80000m)
            };
            return Task.FromResult(new BranchListResultDto(items, 1, 1, 10, 1, 1, 1, 12, 120000m, false));
        }

        public Task<List<BranchDto>> GetAllAccessibleAsync(CancellationToken ct = default) =>
            Task.FromResult(new List<BranchDto>());

        public Task<BranchDetailsDto?> GetDetailsAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(DetailsResult);

        public Task<BranchOperationResult> CreateAsync(CreateBranchRequest request, CancellationToken ct = default) =>
            Task.FromResult(OperationResult);

        public Task<BranchOperationResult> UpdateAsync(Guid id, UpdateBranchRequest request, CancellationToken ct = default) =>
            Task.FromResult(OperationResult);

        public Task<BranchOperationResult> ToggleStatusAsync(Guid id, bool isActive, CancellationToken ct = default) =>
            Task.FromResult(OperationResult);
    }

    private AppDbContext CreateDbContext(ITenantContext tenant)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(_connStr)
            .Options;
        return new AppDbContext(opts, tenant);
    }

    [Fact]
    public void BranchViewModel_FromDto_MapsAllProperties()
    {
        var item = new BranchListItemDto(
            Guid.NewGuid(), "BR-01", "DH", "Dhaka Main", "ঢাকা", "Dhaka", "01700", "Karim",
            new DateOnly(2025, 1, 1), true, 10, 4, 50000m, 8, 20000m, 30000m);

        var dto = new BranchListResultDto(new List<BranchListItemDto> { item }, 1, 1, 10, 1, 3, 2, 25, 150000m, true);
        var vm = BranchViewModel.FromDto(dto, "Dhaka", "active");

        Assert.Single(vm.Branches);
        Assert.Equal(3, vm.TotalBranches);
        Assert.Equal(2, vm.ActiveBranches);
        Assert.Equal(25, vm.TotalMembers);
        Assert.Equal(150000m, vm.GrossPortfolio);
        Assert.True(vm.IsBranchLocked);
        Assert.Equal("Dhaka", vm.Search);
        Assert.Equal("active", vm.Status);
    }

    [Fact]
    public async Task BranchesMvcController_Index_DelegatesToService()
    {
        var stub = new StubBranchService();
        var controller = new BranchesMvcController(stub);

        var result = await controller.Index("DH", "active", 2, 5);

        var viewResult = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<BranchViewModel>(viewResult.Model);
        Assert.Single(vm.Branches);
        Assert.NotNull(stub.LastFilter);
        Assert.Equal("DH", stub.LastFilter!.Search);
        Assert.Equal("active", stub.LastFilter.Status);
        Assert.Equal(2, stub.LastFilter.Page);
        Assert.Equal(5, stub.LastFilter.PageSize);
    }

    [Fact]
    public async Task BranchesMvcController_Details_ReturnsNotFound_WhenNull()
    {
        var stub = new StubBranchService { DetailsResult = null };
        var controller = new BranchesMvcController(stub);

        var result = await controller.Details(Guid.NewGuid());

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task BranchesController_Create_ReturnsConflict_WhenServiceReturns409()
    {
        var stub = new StubBranchService
        {
            OperationResult = new BranchOperationResult(false, "Duplicate code", 409)
        };
        var controller = new BranchesController(stub);

        var result = await controller.Create(new CreateBranchRequest("BR-01", "DH", "Dhaka", "", "Addr", "017", "Mgr", null));

        var status = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(409, status.StatusCode);
    }

    [Fact]
    public async Task BranchService_Create_RejectsInvalidInput()
    {
        await using var db = CreateDbContext(new StubTenantContext());
        var svc = new BranchService(db, new StubTenantContext());

        var noShortCode = await svc.CreateAsync(new CreateBranchRequest("BR-99", "", "Test Branch", "", "Addr", "017", "Mgr", null));
        Assert.False(noShortCode.Succeeded);
        Assert.Equal(400, noShortCode.StatusCode);

        var noName = await svc.CreateAsync(new CreateBranchRequest("BR-99", "TS", "", "", "Addr", "017", "Mgr", null));
        Assert.False(noName.Succeeded);
        Assert.Equal(400, noName.StatusCode);
    }

    [Fact]
    public async Task BranchService_Create_EnforcesUniqueness_AndWritesAuditLog()
    {
        await using var db = CreateDbContext(new StubTenantContext());
        await using var tx = await db.Database.BeginTransactionAsync();
        var svc = new BranchService(db, new StubTenantContext());

        var created = await svc.CreateAsync(new CreateBranchRequest(
            "BR-98", "T98", "QA Test Branch", "কিউএ শাখা", "Test Road", "01799-000098", "QA Manager", new DateOnly(2026, 1, 15)));

        Assert.True(created.Succeeded);
        Assert.Equal(201, created.StatusCode);
        Assert.NotNull(created.Branch);
        Assert.Equal("BR-98", created.Branch!.BranchCode);

        var auditExists = await db.AuditLogs.AnyAsync(a => a.Module == "Branch Management" && a.RefId == "BR-98" && a.Action == "Created Branch");
        Assert.True(auditExists);

        var dupCode = await svc.CreateAsync(new CreateBranchRequest(
            "br-98", "T99", "Another Branch", "", "Addr", "017", "Mgr", null));
        Assert.False(dupCode.Succeeded);
        Assert.Equal(409, dupCode.StatusCode);

        var dupShort = await svc.CreateAsync(new CreateBranchRequest(
            "BR-97", "t98", "Another Branch", "", "Addr", "017", "Mgr", null));
        Assert.False(dupShort.Succeeded);
        Assert.Equal(409, dupShort.StatusCode);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task BranchService_Update_And_DeactivationRules_WorkCorrectly()
    {
        await using var db = CreateDbContext(new StubTenantContext());
        await using var tx = await db.Database.BeginTransactionAsync();
        var svc = new BranchService(db, new StubTenantContext());

        var created = await svc.CreateAsync(new CreateBranchRequest(
            "BR-96", "T96", "Deactivate Test", "", "Addr", "017", "Mgr", null));
        Assert.True(created.Succeeded);

        var updated = await svc.UpdateAsync(created.Branch!.Id, new UpdateBranchRequest(
            "Deactivate Test Updated", "", "New Addr", "018", "New Mgr", true));
        Assert.True(updated.Succeeded);
        Assert.Equal("Deactivate Test Updated", updated.Branch!.NameEn);

        var deactivated = await svc.ToggleStatusAsync(created.Branch.Id, false);
        Assert.True(deactivated.Succeeded);
        Assert.False(deactivated.Branch!.IsActive);

        // Existing BR-01 branch has active loans/savings in seed data -> deactivation must be blocked
        var dhaka = await db.Branches.FirstOrDefaultAsync(b => b.BranchCode == "BR-01");
        if (dhaka is not null)
        {
            var hasActiveDeps = await db.Loans.AnyAsync(l => l.BranchId == dhaka.Id && l.Status == LoanStatus.Active)
                             || await db.SavingsAccounts.AnyAsync(s => s.BranchId == dhaka.Id && s.IsActive);
            if (hasActiveDeps)
            {
                var blocked = await svc.ToggleStatusAsync(dhaka.Id, false);
                Assert.False(blocked.Succeeded);
                Assert.Equal(400, blocked.StatusCode);
            }
        }

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task BranchService_BranchIsolation_BlocksCrossBranchAccess()
    {
        await using var db = CreateDbContext(new StubTenantContext());
        var branches = await db.Branches.AsNoTracking().OrderBy(b => b.BranchCode).Take(2).ToListAsync();
        if (branches.Count < 2) return;

        var assignedBranch = branches[0];
        var otherBranch = branches[1];

        var branchManagerCtx = new StubTenantContext
        {
            BranchId = assignedBranch.Id,
            UserRole = AppRoles.Manager
        };

        await using var lockedDb = CreateDbContext(branchManagerCtx);
        var svc = new BranchService(lockedDb, branchManagerCtx);

        var list = await svc.GetBranchesAsync(new BranchFilterRequest());
        Assert.True(list.IsBranchLocked);
        Assert.Single(list.Items);
        Assert.Equal(assignedBranch.Id, list.Items[0].Id);

        var otherDetails = await svc.GetDetailsAsync(otherBranch.Id);
        Assert.Null(otherDetails);

        var otherUpdate = await svc.UpdateAsync(otherBranch.Id, new UpdateBranchRequest("Hack", "", "Addr", "017", "Mgr", true));
        Assert.False(otherUpdate.Succeeded);
        Assert.Equal(403, otherUpdate.StatusCode);

        var createBlocked = await svc.CreateAsync(new CreateBranchRequest("BR-95", "T95", "Blocked", "", "Addr", "017", "Mgr", null));
        Assert.False(createBlocked.Succeeded);
        Assert.Equal(403, createBlocked.StatusCode);
    }

    [Fact]
    public async Task BranchService_TenantIsolation_DoesNotLeakOtherTenantBranches()
    {
        var foreignTenant = new StubTenantContext { TenantId = Guid.NewGuid(), UserRole = AppRoles.Admin };
        await using var db = CreateDbContext(foreignTenant);
        var svc = new BranchService(db, foreignTenant);

        var list = await svc.GetBranchesAsync(new BranchFilterRequest());
        Assert.Empty(list.Items);
        Assert.Equal(0, list.TotalBranches);
    }

    [Fact]
    public async Task BranchService_FilteringAndPagination_WorkCorrectly()
    {
        await using var db = CreateDbContext(new StubTenantContext());
        var svc = new BranchService(db, new StubTenantContext());

        var page1 = await svc.GetBranchesAsync(new BranchFilterRequest(Page: 1, PageSize: 1));
        Assert.Single(page1.Items);
        Assert.Equal(1, page1.Page);
        Assert.True(page1.TotalPages >= 1);

        var searchRes = await svc.GetBranchesAsync(new BranchFilterRequest(Search: "BR-01", Status: "active"));
        Assert.Single(searchRes.Items);
        Assert.Equal("BR-01", searchRes.Items[0].BranchCode);
    }

    [Fact]
    public async Task BranchService_CashBalance_HandlesReversedVouchers_AndMatchesAccountingParity()
    {
        await using var db = CreateDbContext(new StubTenantContext());
        await using var tx = await db.Database.BeginTransactionAsync();
        var svc = new BranchService(db, new StubTenantContext());

        var cashAcc = await db.ChartOfAccounts.AsNoTracking().FirstOrDefaultAsync(c => c.AccountCode == "1010");
        if (cashAcc is null) return;

        var created = await svc.CreateAsync(new CreateBranchRequest("BR-94", "T94", "Cash Parity", "", "Addr", "017", "Mgr", null));
        Assert.True(created.Succeeded);
        var branchId = created.Branch!.Id;

        var origVoucher = new Voucher
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branchId,
            VoucherNo = "JV-TEST-001",
            VoucherType = VoucherType.JV,
            PostingDate = new DateOnly(2026, 12, 1),
            Narration = "Original",
            Status = VoucherStatus.Reversed
        };
        origVoucher.Lines.Add(new VoucherLine
        {
            TenantId = DbSeeder.DefaultTenantId,
            AccountId = cashAcc.Id,
            Debit = 5000m,
            Credit = 0m
        });

        var revVoucher = new Voucher
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branchId,
            VoucherNo = "RV-TEST-001",
            VoucherType = VoucherType.JV,
            PostingDate = new DateOnly(2026, 12, 1),
            Narration = "Reversal",
            Status = VoucherStatus.Posted,
            ReversedVoucherId = origVoucher.Id
        };
        revVoucher.Lines.Add(new VoucherLine
        {
            TenantId = DbSeeder.DefaultTenantId,
            AccountId = cashAcc.Id,
            Debit = 0m,
            Credit = 5000m
        });

        db.Vouchers.AddRange(origVoucher, revVoucher);
        await db.SaveChangesAsync();

        var list = await svc.GetBranchesAsync(new BranchFilterRequest(Search: "BR-94"));
        Assert.Single(list.Items);
        Assert.Equal(0m, list.Items[0].CashBalance);

        var details = await svc.GetDetailsAsync(branchId);
        Assert.NotNull(details);
        Assert.Equal(0m, details!.CashBalance);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task BranchService_Deactivation_BlockedByPendingLoan()
    {
        await using var db = CreateDbContext(new StubTenantContext());
        await using var tx = await db.Database.BeginTransactionAsync();
        var svc = new BranchService(db, new StubTenantContext());

        var member = await db.Members.AsNoTracking().FirstOrDefaultAsync();
        var product = await db.LoanProducts.AsNoTracking().FirstOrDefaultAsync();
        if (member is null || product is null) return;

        var created = await svc.CreateAsync(new CreateBranchRequest("BR-93", "T93", "Pending Loan Block", "", "Addr", "017", "Mgr", null));
        Assert.True(created.Succeeded);

        db.Loans.Add(new Loan
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = created.Branch!.Id,
            MemberId = member.Id,
            LoanProductId = product.Id,
            LoanCode = "LN-TEST-BR93",
            Purpose = "QA Test",
            RequestedAmount = 10000m,
            AnnualInterestRate = 12m,
            InstallmentCount = 12,
            FirstInstallmentDate = new DateOnly(2027, 1, 1),
            Status = LoanStatus.Pending
        });
        await db.SaveChangesAsync();

        var blocked = await svc.ToggleStatusAsync(created.Branch.Id, false);
        Assert.False(blocked.Succeeded);
        Assert.Equal(400, blocked.StatusCode);

        await tx.RollbackAsync();
    }
}
