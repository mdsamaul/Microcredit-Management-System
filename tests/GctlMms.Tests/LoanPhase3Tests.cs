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
using System.Reflection;
using Xunit;

namespace GctlMms.Tests;

public class LoanPhase3Tests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync() => _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; init; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; init; }
        public string? UserId { get; init; } = "qa-collector-id";
        public string? UserName { get; init; } = "qa-collector";
        public string? UserRole { get; init; } = AppRoles.Cashier;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private AppDbContext CreateDbContext(ITenantContext tenant)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(_connStr)
            .Options;
        return new AppDbContext(opts, tenant);
    }

    private static AppDbContext CreateIsolatedDbContext(string connStr, ITenantContext tenant)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connStr)
            .Options;
        return new AppDbContext(opts, tenant);
    }

    private static async Task<(string ConnStr, Branch Branch)> CreateIsolatedLocalDbAsync()
    {
        var dbName = $"GctlMmsDb_P3Test_{Guid.NewGuid():N}";
        var connStr = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;MultipleActiveResultSets=true";
        var adminCtx = new StubTenantContext { UserRole = AppRoles.Admin };
        await using var db = CreateIsolatedDbContext(connStr, adminCtx);
        await db.Database.EnsureCreatedAsync();

        db.Tenants.Add(new Tenant { Id = DbSeeder.DefaultTenantId, Code = "T1", NameEn = "Test Tenant", IsActive = true });
        var branch = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-01", NameEn = "Test Branch", IsActive = true };
        db.Branches.Add(branch);
        db.ChartOfAccounts.AddRange(
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1020", NameEn = "Cash at Bank", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1030", NameEn = "Loan Portfolio Receivable", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Loan Interest Income", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4020", NameEn = "Loan Processing Fee Income", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4030", NameEn = "Overdue Penalty Income", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true }
        );
        await db.SaveChangesAsync();
        return (connStr, branch);
    }

    private static async Task<Loan> SeedActiveLoanWith3InstallmentsAsync(AppDbContext db, Guid branchId, LoanStatus status = LoanStatus.Active)
    {
        var product = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = $"PRD-P3-{Random.Shared.Next(1000, 9999)}",
            NameEn = "Phase 3 Product",
            NameBn = "ফেজ ৩",
            MinAmount = 1000m,
            MaxAmount = 100000m,
            DefaultInterestRate = 12m,
            DefaultInterestMethod = InterestMethod.Flat,
            DefaultRepaymentMethod = RepaymentMethod.Emi,
            DefaultFrequency = InstallmentFrequency.Monthly,
            DefaultInstallments = 3,
            IsActive = true
        };
        var member = new Member
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branchId,
            MemberCode = $"MEM-P3-{Random.Shared.Next(10000, 99999)}",
            FullName = "Phase 3 Member",
            FatherOrSpouseName = "Father",
            DateOfBirth = new DateOnly(1990, 1, 1),
            Occupation = "Trader",
            Phone = "01777000111",
            PresentAddress = "Dhaka",
            PermanentAddress = "Dhaka",
            NidNumber = $"7711{Random.Shared.Next(100000, 999999)}",
            Status = MemberStatus.Active,
            VerificationStatus = KycVerificationStatus.Verified
        };
        var loan = new Loan
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branchId,
            MemberId = member.Id,
            LoanProductId = product.Id,
            LoanCode = $"LN-P3-{Random.Shared.Next(10000, 99999)}",
            Purpose = "Phase 3 Collection Test",
            RequestedAmount = 3000m,
            RecommendedAmount = 3000m,
            ApprovedAmount = 3000m,
            NetDisbursedAmount = 3000m,
            AnnualInterestRate = 12m,
            InterestMethod = InterestMethod.Flat,
            RepaymentMethod = RepaymentMethod.Emi,
            Frequency = InstallmentFrequency.Monthly,
            InstallmentCount = 3,
            FirstInstallmentDate = new DateOnly(2026, 11, 1),
            DisbursedDate = new DateOnly(2026, 10, 1),
            Status = status
        };
        loan.ScheduleItems.Add(new LoanScheduleItem { TenantId = DbSeeder.DefaultTenantId, InstallmentNo = 1, DueDate = new DateOnly(2026, 11, 1), OpeningBalance = 3000m, PrincipalDue = 1000m, InterestDue = 100m, TotalDue = 1100m, ClosingBalance = 2000m, Status = ScheduleItemStatus.Due });
        loan.ScheduleItems.Add(new LoanScheduleItem { TenantId = DbSeeder.DefaultTenantId, InstallmentNo = 2, DueDate = new DateOnly(2026, 12, 1), OpeningBalance = 2000m, PrincipalDue = 1000m, InterestDue = 100m, TotalDue = 1100m, ClosingBalance = 1000m, Status = ScheduleItemStatus.Due });
        loan.ScheduleItems.Add(new LoanScheduleItem { TenantId = DbSeeder.DefaultTenantId, InstallmentNo = 3, DueDate = new DateOnly(2027, 2, 1), OpeningBalance = 1000m, PrincipalDue = 1000m, InterestDue = 100m, TotalDue = 1100m, ClosingBalance = 0m, Status = ScheduleItemStatus.Due });

        db.LoanProducts.Add(product);
        db.Members.Add(member);
        db.Loans.Add(loan);
        await db.SaveChangesAsync();
        return loan;
    }

    [Fact]
    public void CollectionViewModels_And_MvcAntiForgery_Verified()
    {
        var dto = new CollectionHistoryResultDto(
            new List<CollectionReceiptDto>(), 5, 1, 15, 1, 3000m, 300m, 50m, 3350m, true, Guid.NewGuid(), new(), new());
        var filter = new CollectionFilterRequest("RC-", null, null, null, null, "Cash", CollectionStatus.Posted, null, 1, 15);
        var vm = CollectionReceiptsViewModel.FromDto(dto, filter);
        Assert.Equal(5, vm.TotalCount);
        Assert.Equal(3350m, vm.TotalAmountCollected);
        Assert.True(vm.IsBranchLocked);

        foreach (var action in new[] { nameof(CollectionsMvcController.Collect), nameof(CollectionsMvcController.VerifyCash), nameof(CollectionsMvcController.Reverse), nameof(CollectionsMvcController.LogRecovery), nameof(CollectionsMvcController.MarkRecovered) })
        {
            var m = typeof(CollectionsMvcController).GetMethod(action);
            Assert.NotNull(m);
            Assert.NotNull(m!.GetCustomAttribute<HttpPostAttribute>());
            Assert.NotNull(m.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        }
    }

    [Fact]
    public async Task CollectionService_Partial_Full_Multi_Advance_And_Accounting_Work()
    {
        await using var db = CreateDbContext(new StubTenantContext { UserRole = AppRoles.Admin });
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var loan = await SeedActiveLoanWith3InstallmentsAsync(db, branch.Id);
        var svc = new CollectionService(db, new StubTenantContext { BranchId = branch.Id, UserRole = AppRoles.Cashier, UserName = "cashier-1" });

        // 1. Partial payment on #1: 500 -> InterestPaid 100, PrincipalPaid 400
        var p1 = await svc.CollectAsync(new RecordCollectionRequest(loan.Id, 500m, 0m, "Cash", new DateOnly(2026, 12, 19), false, "Partial 1", "REF-1"));
        Assert.True(p1.Succeeded);
        Assert.Equal(100m, p1.InterestPaid);
        Assert.Equal(400m, p1.PrincipalPaid);
        Assert.Equal("Partial", p1.PaymentType);

        // 2. Complete #1 (600) + #2 (1100) + Penalty 50 via Bank = 1700 + 50
        var p2 = await svc.CollectAsync(new RecordCollectionRequest(loan.Id, 1700m, 50m, "Bank", new DateOnly(2026, 12, 19), false, "Multi", "CHQ-2"));
        Assert.True(p2.Succeeded);
        Assert.Equal(100m, p2.InterestPaid);
        Assert.Equal(1600m, p2.PrincipalPaid);
        Assert.Equal(50m, p2.PenaltyPaid);
        Assert.Equal(1750m, p2.TotalPaid);

        // Verify balanced RV voucher (Dr 1020 = 1750, Cr 1030 = 1600, Cr 4010 = 100, Cr 4030 = 50)
        var rv = await db.Vouchers.AsNoTracking().Include(v => v.Lines).ThenInclude(l => l.Account).FirstAsync(v => v.VoucherNo == p2.VoucherNo);
        Assert.Equal(VoucherType.RV, rv.VoucherType);
        Assert.Equal(1750m, rv.TotalDebit);
        Assert.Equal(1750m, rv.TotalCredit);
        Assert.Equal(1750m, rv.Lines.First(l => l.Account!.AccountCode == "1020").Debit);
        Assert.Equal(1600m, rv.Lines.First(l => l.Account!.AccountCode == "1030").Credit);
        Assert.Equal(100m, rv.Lines.First(l => l.Account!.AccountCode == "4010").Credit);
        Assert.Equal(50m, rv.Lines.First(l => l.Account!.AccountCode == "4030").Credit);

        // 3. Advance payment settling #3 (1100) -> Loan Closed
        var p3 = await svc.CollectAsync(new RecordCollectionRequest(loan.Id, 1100m, 0m, "Cheque", new DateOnly(2026, 12, 19), true, "Final", "CHQ-3", true, new List<int> { 3 }));
        Assert.True(p3.Succeeded);
        Assert.Equal("Closed", p3.LoanStatus);
        Assert.Equal(0m, p3.RemainingLoanBalance);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task CollectionService_Validation_And_MissingCoa_FailsClosed()
    {
        await using var db = CreateDbContext(new StubTenantContext { UserRole = AppRoles.Admin });
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var loan = await SeedActiveLoanWith3InstallmentsAsync(db, branch.Id);
        var closedLoan = await SeedActiveLoanWith3InstallmentsAsync(db, branch.Id, LoanStatus.Closed);
        var svc = new CollectionService(db, new StubTenantContext { BranchId = branch.Id, UserRole = AppRoles.Cashier });

        // Excess payment (> 3300) rejected
        var excess = await svc.CollectAsync(new RecordCollectionRequest(loan.Id, 3500m));
        Assert.False(excess.Succeeded);
        Assert.Equal(400, excess.StatusCode);

        // Closed loan rejected
        var closed = await svc.CollectAsync(new RecordCollectionRequest(closedLoan.Id, 100m));
        Assert.False(closed.Succeeded);
        Assert.Equal(400, closed.StatusCode);

        // Missing/inactive COA 4010 fails closed
        var acc4010 = await db.ChartOfAccounts.FirstAsync(a => a.AccountCode == "4010");
        acc4010.IsActive = false;
        await db.SaveChangesAsync();

        var failCoa = await svc.CollectAsync(new RecordCollectionRequest(loan.Id, 1100m));
        Assert.False(failCoa.Succeeded);
        Assert.Equal(400, failCoa.StatusCode);
        Assert.False(await db.LoanCollections.AsNoTracking().AnyAsync(c => c.LoanId == loan.Id));

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task CollectionService_Reversal_RestoresSchedule_PostsJV_And_ProtectsLaterCollections()
    {
        await using var db = CreateDbContext(new StubTenantContext { UserRole = AppRoles.Admin });
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var loan = await SeedActiveLoanWith3InstallmentsAsync(db, branch.Id);
        var cashierSvc = new CollectionService(db, new StubTenantContext { BranchId = branch.Id, UserRole = AppRoles.Cashier, UserName = "c1" });
        var acctSvc = new CollectionService(db, new StubTenantContext { BranchId = branch.Id, UserRole = AppRoles.Accountant, UserName = "acct1" });

        var c1 = await cashierSvc.CollectAsync(new RecordCollectionRequest(loan.Id, 1100m));
        Assert.True(c1.Succeeded);
        await Task.Delay(20);
        var c2 = await cashierSvc.CollectAsync(new RecordCollectionRequest(loan.Id, 2200m));
        Assert.True(c2.Succeeded);
        Assert.Equal("Closed", c2.LoanStatus);

        // Reversing earlier c1 while c2 is Posted must be blocked (409)
        var blockedRev = await acctSvc.ReverseAsync(c1.CollectionId!.Value, new ReverseCollectionRequest("Out of order"));
        Assert.False(blockedRev.Succeeded);
        Assert.Equal(409, blockedRev.StatusCode);

        // Reverse c2 -> reopens loan to Active, restores #2 & #3, posts JV & reverses RV
        var rev2 = await acctSvc.ReverseAsync(c2.CollectionId!.Value, new ReverseCollectionRequest("Wrong amount"));
        Assert.True(rev2.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(rev2.ReversingVoucherNo));

        var reloadedLoan = await db.Loans.AsNoTracking().Include(l => l.ScheduleItems).FirstAsync(l => l.Id == loan.Id);
        Assert.Equal(LoanStatus.Active, reloadedLoan.Status);
        Assert.Equal(0m, reloadedLoan.ScheduleItems.First(s => s.InstallmentNo == 2).TotalPaid);
        Assert.Equal(ScheduleItemStatus.Due, reloadedLoan.ScheduleItems.First(s => s.InstallmentNo == 2).Status);

        var origRv = await db.Vouchers.AsNoTracking().FirstAsync(v => v.ReferenceNo == c2.ReceiptNo);
        Assert.Equal(VoucherStatus.Reversed, origRv.Status);
        var revJv = await db.Vouchers.AsNoTracking().FirstAsync(v => v.VoucherNo == rev2.ReversingVoucherNo);
        Assert.Equal(VoucherType.JV, revJv.VoucherType);
        Assert.Equal(origRv.Id, revJv.ReversedVoucherId);

        // Duplicate reversal blocked (409)
        var dupRev = await acctSvc.ReverseAsync(c2.CollectionId.Value, new ReverseCollectionRequest("Again"));
        Assert.False(dupRev.Succeeded);
        Assert.Equal(409, dupRev.StatusCode);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task CollectionService_BranchAndTenantIsolation_BlocksCrossBranch()
    {
        await using var db = CreateDbContext(new StubTenantContext { UserRole = AppRoles.Admin });
        await using var tx = await db.Database.BeginTransactionAsync();

        var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).Take(2).ToListAsync();
        if (branches.Count < 2) { await tx.RollbackAsync(); return; }

        var branchA = branches[0];
        var branchB = branches[1];
        var loanB = await SeedActiveLoanWith3InstallmentsAsync(db, branchB.Id);
        var bSvc = new CollectionService(db, new StubTenantContext { BranchId = branchB.Id, UserRole = AppRoles.Cashier });
        var colB = await bSvc.CollectAsync(new RecordCollectionRequest(loanB.Id, 1100m));
        Assert.True(colB.Succeeded);

        var aSvc = new CollectionService(db, new StubTenantContext { BranchId = branchA.Id, UserRole = AppRoles.Manager });
        Assert.Null(await aSvc.GetReceiptAsync(colB.CollectionId!.Value));
        Assert.Equal(403, (await aSvc.CollectAsync(new RecordCollectionRequest(loanB.Id, 1100m))).StatusCode);
        Assert.Equal(403, (await aSvc.VerifyCashAsync(colB.CollectionId.Value)).StatusCode);
        Assert.Equal(403, (await aSvc.ReverseAsync(colB.CollectionId.Value, new ReverseCollectionRequest("Cross-branch"))).StatusCode);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task CollectionService_ConcurrentCollections_AllocateUniqueReceiptsAndVouchers()
    {
        var adminCtx = new StubTenantContext { UserRole = AppRoles.Admin };
        var (isolatedConn, branch) = await CreateIsolatedLocalDbAsync();
        await using var setupDb = CreateIsolatedDbContext(isolatedConn, adminCtx);

        try
        {
            var loan1 = await SeedActiveLoanWith3InstallmentsAsync(setupDb, branch.Id);
            var loan2 = await SeedActiveLoanWith3InstallmentsAsync(setupDb, branch.Id);

            var t1 = Task.Run(async () =>
            {
                var ctx = new StubTenantContext { BranchId = branch.Id, UserRole = AppRoles.Cashier, UserName = "c1" };
                await using var db1 = CreateIsolatedDbContext(isolatedConn, ctx);
                return await new CollectionService(db1, ctx).CollectAsync(new RecordCollectionRequest(loan1.Id, 1100m));
            });
            var t2 = Task.Run(async () =>
            {
                var ctx = new StubTenantContext { BranchId = branch.Id, UserRole = AppRoles.Cashier, UserName = "c2" };
                await using var db2 = CreateIsolatedDbContext(isolatedConn, ctx);
                return await new CollectionService(db2, ctx).CollectAsync(new RecordCollectionRequest(loan2.Id, 1100m));
            });

            var results = await Task.WhenAll(t1, t2);
            Assert.All(results, r => Assert.True(r.Succeeded, r.ErrorMessage));
            Assert.NotEqual(results[0].ReceiptNo, results[1].ReceiptNo);
            Assert.NotEqual(results[0].VoucherNo, results[1].VoucherNo);
        }
        finally
        {
            await setupDb.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task CollectionService_GetCollectorSummary_IncludesMoreThan100Receipts_AndRespectsFilters()
    {
        await using var db = CreateDbContext(new StubTenantContext { UserRole = AppRoles.Admin });
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var loan = await SeedActiveLoanWith3InstallmentsAsync(db, branch.Id);

        for (var i = 1; i <= 105; i++)
        {
            db.LoanCollections.Add(new LoanCollection
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = branch.Id,
                LoanId = loan.Id,
                MemberId = loan.MemberId,
                ReceiptNo = $"RC-SUM-{Random.Shared.Next(10000, 99999)}-{i:D3}",
                CollectionDate = new DateOnly(2026, 12, 19),
                PrincipalPaid = 10m,
                InterestPaid = 1m,
                PenaltyPaid = 0m,
                TotalPaid = 11m,
                PaymentMethod = "Cash",
                PaymentType = CollectionPaymentType.Regular,
                Status = CollectionStatus.Posted,
                CollectorName = i <= 60 ? "summary-collector-a" : "summary-collector-b"
            });
        }
        // Reversed receipt must be excluded
        db.LoanCollections.Add(new LoanCollection
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch.Id,
            LoanId = loan.Id,
            MemberId = loan.MemberId,
            ReceiptNo = $"RC-SUM-REV-{Random.Shared.Next(10000, 99999)}",
            CollectionDate = new DateOnly(2026, 12, 19),
            PrincipalPaid = 500m,
            InterestPaid = 50m,
            PenaltyPaid = 0m,
            TotalPaid = 550m,
            PaymentMethod = "Cash",
            PaymentType = CollectionPaymentType.Regular,
            Status = CollectionStatus.Reversed,
            CollectorName = "summary-collector-a",
            ReversalReason = "Test"
        });
        await db.SaveChangesAsync();

        var svc = new CollectionService(db, new StubTenantContext { BranchId = branch.Id, UserRole = AppRoles.Manager });
        var summary = await svc.GetCollectorSummaryAsync(branch.Id, new DateOnly(2026, 12, 19), new DateOnly(2026, 12, 19));

        var colA = summary.FirstOrDefault(x => x.CollectorName == "summary-collector-a");
        var colB = summary.FirstOrDefault(x => x.CollectorName == "summary-collector-b");
        Assert.NotNull(colA);
        Assert.NotNull(colB);
        Assert.True(colA!.ReceiptCount >= 60);
        Assert.True(colB!.ReceiptCount >= 45);
        Assert.True(colA.TotalCollected >= 660m);
        Assert.True(colB.TotalCollected >= 495m);

        // Cross-branch user sees empty for branch
        var otherBranchSvc = new CollectionService(db, new StubTenantContext { BranchId = Guid.NewGuid(), UserRole = AppRoles.Manager });
        var otherSummary = await otherBranchSvc.GetCollectorSummaryAsync(branch.Id, new DateOnly(2026, 12, 19), new DateOnly(2026, 12, 19));
        Assert.Empty(otherSummary);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task CollectionService_ConcurrentSameLoan_PreventsOvercollection()
    {
        var adminCtx = new StubTenantContext { UserRole = AppRoles.Admin };
        var (isolatedConn, branch) = await CreateIsolatedLocalDbAsync();
        await using var setupDb = CreateIsolatedDbContext(isolatedConn, adminCtx);

        try
        {
            var loan = await SeedActiveLoanWith3InstallmentsAsync(setupDb, branch.Id); // Total outstanding = 3300
            using var gate = new Barrier(2);

            var t1 = Task.Run(async () =>
            {
                var ctx = new StubTenantContext { BranchId = branch.Id, UserRole = AppRoles.Cashier, UserName = "c1" };
                await using var db1 = CreateIsolatedDbContext(isolatedConn, ctx);
                var svc1 = new CollectionService(db1, ctx);
                gate.SignalAndWait();
                return await svc1.CollectAsync(new RecordCollectionRequest(loan.Id, 2200m, 0m, "Cash", new DateOnly(2026, 12, 19)));
            });
            var t2 = Task.Run(async () =>
            {
                var ctx = new StubTenantContext { BranchId = branch.Id, UserRole = AppRoles.Cashier, UserName = "c2" };
                await using var db2 = CreateIsolatedDbContext(isolatedConn, ctx);
                var svc2 = new CollectionService(db2, ctx);
                gate.SignalAndWait();
                return await svc2.CollectAsync(new RecordCollectionRequest(loan.Id, 2200m, 0m, "Cash", new DateOnly(2026, 12, 19)));
            });

            var results = await Task.WhenAll(t1, t2);
            var succeeded = results.Where(r => r.Succeeded).ToList();
            var failed = results.Where(r => !r.Succeeded).ToList();

            Assert.Single(succeeded);
            Assert.Single(failed);
            Assert.True(failed[0].StatusCode is 409 or 400);

            // Verify no overcollection and exact accounting/schedule consistency
            var cols = await setupDb.LoanCollections.AsNoTracking().Where(c => c.LoanId == loan.Id).ToListAsync();
            Assert.Single(cols);
            Assert.Equal(2200m, cols[0].TotalPaid);

            var rv = await setupDb.Vouchers.AsNoTracking().Include(v => v.Lines).SingleAsync(v => v.ReferenceNo == cols[0].ReceiptNo);
            Assert.Equal(rv.TotalDebit, rv.TotalCredit);
            Assert.Equal(2200m, rv.TotalDebit);

            var reloadedLoan = await setupDb.Loans.AsNoTracking().Include(l => l.ScheduleItems).SingleAsync(l => l.Id == loan.Id);
            Assert.Equal(LoanStatus.Active, reloadedLoan.Status);
            Assert.Equal(2200m, reloadedLoan.ScheduleItems.Sum(s => s.TotalPaid));
            Assert.Equal(1100m, reloadedLoan.ScheduleItems.Sum(s => s.TotalDue - s.TotalPaid));
        }
        finally
        {
            await setupDb.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task CollectionService_SearchActiveLoans_FindsLoanBeyondFirst100()
    {
        await using var db = CreateDbContext(new StubTenantContext { UserRole = AppRoles.Admin });
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var targetToken = $"ZZZ{Random.Shared.Next(1000, 9999)}";
        var targetNid = $"9999{Random.Shared.Next(100000, 999999)}";
        var targetCode = $"LN-ZZZ-{targetToken}";

        var prod = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = $"PRD-S-{Random.Shared.Next(1000, 9999)}",
            NameEn = "Search Prod",
            NameBn = "সার্চ",
            MinAmount = 1000m,
            MaxAmount = 50000m,
            DefaultInterestRate = 12m,
            IsActive = true
        };
        db.LoanProducts.Add(prod);

        for (var i = 1; i <= 105; i++)
        {
            var isTarget = i == 105;
            var mem = new Member
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = branch.Id,
                MemberCode = isTarget ? $"MEM-{targetToken}" : $"MEM-S-{Random.Shared.Next(10000, 99999)}-{i:D3}",
                FullName = isTarget ? $"Target Member {targetToken}" : $"Search Member {i:D3}",
                FatherOrSpouseName = "Father",
                DateOfBirth = new DateOnly(1990, 1, 1),
                Occupation = "Trader",
                Phone = "01711000111",
                PresentAddress = "Dhaka",
                PermanentAddress = "Dhaka",
                NidNumber = isTarget ? targetNid : $"7000{Random.Shared.Next(100000, 999999)}",
                Status = MemberStatus.Active,
                VerificationStatus = KycVerificationStatus.Verified
            };
            db.Members.Add(mem);
            db.Loans.Add(new Loan
            {
                TenantId = DbSeeder.DefaultTenantId,
                BranchId = branch.Id,
                MemberId = mem.Id,
                LoanProductId = prod.Id,
                LoanCode = isTarget ? targetCode : $"LN-AAA-{Random.Shared.Next(1000, 9999)}-{i:D3}",
                Purpose = "Search test",
                RequestedAmount = 5000m,
                ApprovedAmount = 5000m,
                NetDisbursedAmount = 5000m,
                AnnualInterestRate = 12m,
                InstallmentCount = 1,
                FirstInstallmentDate = new DateOnly(2027, 1, 1),
                Status = LoanStatus.Active
            });
        }
        await db.SaveChangesAsync();

        var svc = new CollectionService(db, new StubTenantContext { BranchId = branch.Id, UserRole = AppRoles.Cashier });
        var initial = await svc.SearchActiveLoansAsync(null, branch.Id);
        Assert.Equal(100, initial.Count);
        Assert.DoesNotContain(initial, l => l.LoanCode == targetCode);

        // Searching by LoanCode, MemberCode, Name, or NID finds the 105th loan
        Assert.Contains(await svc.SearchActiveLoansAsync(targetCode, branch.Id), l => l.LoanCode == targetCode);
        Assert.Contains(await svc.SearchActiveLoansAsync($"MEM-{targetToken}", branch.Id), l => l.LoanCode == targetCode);
        Assert.Contains(await svc.SearchActiveLoansAsync(targetToken, branch.Id), l => l.LoanCode == targetCode);
        Assert.Contains(await svc.SearchActiveLoansAsync(targetNid, branch.Id), l => l.LoanCode == targetCode);

        await tx.RollbackAsync();
    }
}
