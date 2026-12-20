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

public class LoanPhase2Tests : IAsyncLifetime
{
    private string _connStr = string.Empty;

    public async Task InitializeAsync() => _connStr = await IsolatedTestDbHelper.CreateSeededLocalDbAsync();
    public async Task DisposeAsync() => await IsolatedTestDbHelper.DropLocalDbAsync(_connStr);

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; init; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; init; }
        public string? UserId { get; init; } = "qa-cashier-id";
        public string? UserName { get; init; } = "qa-cashier";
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

    private static async Task<(Branch Branch, LoanProduct Product, Member Member, Loan Loan)> SeedApprovedLoanAsync(
        AppDbContext db,
        Guid branchId,
        LoanStatus status = LoanStatus.Approved,
        MemberStatus memberStatus = MemberStatus.Active,
        KycVerificationStatus kyc = KycVerificationStatus.Verified,
        bool productActive = true)
    {
        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.Id == branchId);
        var product = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = $"PRD-P2-{Random.Shared.Next(1000, 9999)}",
            NameEn = "Phase 2 Product",
            NameBn = "ফেজ ২",
            MinAmount = 5000m,
            MaxAmount = 100000m,
            DefaultInterestRate = 24m,
            DefaultInterestMethod = InterestMethod.Declining,
            DefaultRepaymentMethod = RepaymentMethod.Emi,
            DefaultFrequency = InstallmentFrequency.Monthly,
            DefaultInstallments = 12,
            ProcessingFeePercent = 1m,
            InsurancePercent = 0.5m,
            IsActive = productActive
        };
        var member = new Member
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch.Id,
            MemberCode = $"MEM-P2-{Random.Shared.Next(10000, 99999)}",
            FullName = "Phase 2 Member",
            FatherOrSpouseName = "Father",
            DateOfBirth = new DateOnly(1990, 1, 1),
            Occupation = "Trader",
            Phone = "01788000111",
            PresentAddress = "Dhaka",
            PermanentAddress = "Dhaka",
            NidNumber = $"8811{Random.Shared.Next(100000, 999999)}",
            Status = memberStatus,
            VerificationStatus = kyc
        };
        var loan = new Loan
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branch.Id,
            MemberId = member.Id,
            LoanProductId = product.Id,
            LoanCode = $"LN-P2-{Random.Shared.Next(10000, 99999)}",
            Purpose = "Phase 2 Disbursement Test",
            RequestedAmount = 30000m,
            RecommendedAmount = 30000m,
            ApprovedAmount = 30000m,
            AnnualInterestRate = 24m,
            InterestMethod = InterestMethod.Declining,
            RepaymentMethod = RepaymentMethod.Emi,
            Frequency = InstallmentFrequency.Monthly,
            InstallmentCount = 12,
            FirstInstallmentDate = new DateOnly(2027, 3, 1),
            Status = status,
            ApprovedDate = new DateOnly(2027, 2, 1),
            CreatedByUserId = "maker-user"
        };

        db.LoanProducts.Add(product);
        db.Members.Add(member);
        db.Loans.Add(loan);
        await db.SaveChangesAsync();
        return (branch, product, member, loan);
    }

    [Fact]
    public void LoanDisbursementViewModels_FromDto_MapAllProperties()
    {
        var dto = new LoanDisbursementPageResultDto(
            new List<LoanDisbursementReadyItemDto>(),
            new List<LoanDisbursementHistoryItemDto>(),
            3, 12, 2, 10, 2, true, Guid.NewGuid(), new List<LoanOptionDto>());
        var filter = new LoanDisbursementFilterRequest("LN-", null, null, null, "Cash", 2, 10);
        var vm = LoanDisbursementViewModel.FromDto(dto, filter);
        Assert.Equal(3, vm.BlockedUnapprovedCount);
        Assert.Equal(12, vm.TotalHistoryCount);
        Assert.Equal("Cash", vm.Method);
        Assert.True(vm.IsBranchLocked);

        var schedDto = new LoanSchedulePageResultDto(
            true, false, Guid.NewGuid(), "LN-1", Guid.NewGuid(), "MEM-1", "Fatema", null, "Jagoron",
            20000m, 20m, "Declining", "Emi", "Monthly", "Active",
            20000m, 2232m, 22232m, 1852.67m, 0m, 22232m, new(), new());
        var schedVm = LoanScheduleViewModel.FromDto(schedDto);
        Assert.Equal("LN-1", schedVm.LoanCode);
        Assert.Equal(22232m, schedVm.TotalPayable);
    }

    [Fact]
    public async Task LoanDisbursementService_Eligibility_And_Deductions_Validated()
    {
        var ctx = new StubTenantContext { UserRole = AppRoles.Admin };
        await using var db = CreateDbContext(ctx);
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var svc = new LoanDisbursementService(db, new StubTenantContext { BranchId = branch.Id, UserRole = AppRoles.Cashier });

        // Unapproved (Verified) loan rejected
        var (_, _, _, unapprovedLoan) = await SeedApprovedLoanAsync(db, branch.Id, LoanStatus.Verified);
        var resUnapproved = await svc.DisburseAsync(unapprovedLoan.Id, new DisburseLoanRequest("Cash", 100m, 0m, null));
        Assert.False(resUnapproved.Succeeded);
        Assert.Equal(400, resUnapproved.StatusCode);

        // Unverified member rejected
        var (_, _, _, unverifiedMemLoan) = await SeedApprovedLoanAsync(db, branch.Id, LoanStatus.Approved, MemberStatus.Active, KycVerificationStatus.Pending);
        var resMem = await svc.DisburseAsync(unverifiedMemLoan.Id, new DisburseLoanRequest("Cash", 100m, 0m, null));
        Assert.False(resMem.Succeeded);
        Assert.Equal(400, resMem.StatusCode);

        // Inactive product rejected
        var (_, _, _, inactiveProdLoan) = await SeedApprovedLoanAsync(db, branch.Id, LoanStatus.Approved, MemberStatus.Active, KycVerificationStatus.Verified, false);
        var resProd = await svc.DisburseAsync(inactiveProdLoan.Id, new DisburseLoanRequest("Cash", 100m, 0m, null));
        Assert.False(resProd.Succeeded);
        Assert.Equal(400, resProd.StatusCode);

        // Valid approved loan: negative fee, invalid method, excess deductions rejected
        var (_, _, _, validLoan) = await SeedApprovedLoanAsync(db, branch.Id);
        var resNegFee = await svc.DisburseAsync(validLoan.Id, new DisburseLoanRequest("Cash", -10m, 0m, null));
        Assert.False(resNegFee.Succeeded);
        Assert.Equal(400, resNegFee.StatusCode);

        var resBadMethod = await svc.DisburseAsync(validLoan.Id, new DisburseLoanRequest("Crypto", 100m, 0m, null));
        Assert.False(resBadMethod.Succeeded);
        Assert.Equal(400, resBadMethod.StatusCode);

        var resExcess = await svc.DisburseAsync(validLoan.Id, new DisburseLoanRequest("Cash", 30000m, 0m, null));
        Assert.False(resExcess.Succeeded);
        Assert.Equal(400, resExcess.StatusCode);

        // Option A: OtherDeductions > 0 rejected with 400 (no deduction liability GL account configured)
        var resOtherDed = await svc.DisburseAsync(validLoan.Id, new DisburseLoanRequest("Cash", 300m, 150m, null));
        Assert.False(resOtherDed.Succeeded);
        Assert.Equal(400, resOtherDed.StatusCode);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task LoanDisbursementService_MissingCoa_FailsClosed_And_RollsBack()
    {
        var ctx = new StubTenantContext { UserRole = AppRoles.Admin };
        await using var db = CreateDbContext(ctx);
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var (_, _, _, loan) = await SeedApprovedLoanAsync(db, branch.Id);

        // Temporarily deactivate 1030 inside rolled-back tx
        var acc1030 = await db.ChartOfAccounts.FirstAsync(a => a.AccountCode == "1030");
        acc1030.IsActive = false;
        await db.SaveChangesAsync();

        var svc = new LoanDisbursementService(db, new StubTenantContext { BranchId = branch.Id, UserRole = AppRoles.Cashier });
        var res = await svc.DisburseAsync(loan.Id, new DisburseLoanRequest("Cash", 300m, 0m, new DateOnly(2027, 2, 1)));
        Assert.False(res.Succeeded);
        Assert.Equal(400, res.StatusCode);

        // Verify fail-closed: loan remains Approved, no schedule items, no voucher
        var reloaded = await db.Loans.AsNoTracking().Include(l => l.ScheduleItems).FirstAsync(l => l.Id == loan.Id);
        Assert.Equal(LoanStatus.Approved, reloaded.Status);
        Assert.Empty(reloaded.ScheduleItems);
        Assert.False(await db.Vouchers.AsNoTracking().AnyAsync(v => v.ReferenceNo == loan.LoanCode));

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task LoanDisbursementService_FullDisbursement_CreatesSchedule_BalancedVoucher_And_PreventsDuplicate()
    {
        var ctx = new StubTenantContext { UserRole = AppRoles.Admin };
        await using var db = CreateDbContext(ctx);
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var (_, _, _, loan) = await SeedApprovedLoanAsync(db, branch.Id);
        var svc = new LoanDisbursementService(db, new StubTenantContext { BranchId = branch.Id, UserRole = AppRoles.Cashier, UserName = "cashier-1" });

        var res = await svc.DisburseAsync(loan.Id, new DisburseLoanRequest("Bank", 300m, 0m, new DateOnly(2027, 2, 1), "CHQ-991", "Bank transfer"));
        Assert.True(res.Succeeded);
        Assert.Equal(200, res.StatusCode);
        Assert.Equal(30000m, res.ApprovedAmount);
        Assert.Equal(29700m, res.NetDisbursedAmount);
        Assert.Equal(12, res.InstallmentsGenerated);
        Assert.False(string.IsNullOrWhiteSpace(res.VoucherNo));

        // Verify schedule integrity
        var sched = await svc.GetScheduleAsync(loan.Id);
        Assert.True(sched.Found);
        Assert.False(sched.AccessDenied);
        Assert.Equal(12, sched.Rows.Count);
        Assert.Equal(30000m, sched.TotalPrincipal);
        Assert.Equal(0m, sched.Rows.Last().ClosingBalance);

        // Verify balanced PV voucher (Dr 1030 = 30000, Cr 1020 = 29700, Cr 4020 = 300)
        var voucher = await db.Vouchers.AsNoTracking()
            .Include(v => v.Lines).ThenInclude(vl => vl.Account)
            .FirstOrDefaultAsync(v => v.VoucherNo == res.VoucherNo);
        Assert.NotNull(voucher);
        Assert.Equal(VoucherType.PV, voucher!.VoucherType);
        Assert.Equal(VoucherStatus.Posted, voucher.Status);
        Assert.Equal(30000m, voucher.TotalDebit);
        Assert.Equal(30000m, voucher.TotalCredit);
        Assert.Equal(30000m, voucher.Lines.First(l => l.Account!.AccountCode == "1030").Debit);
        Assert.Equal(29700m, voucher.Lines.First(l => l.Account!.AccountCode == "1020").Credit);
        Assert.Equal(300m, voucher.Lines.First(l => l.Account!.AccountCode == "4020").Credit);

        // Duplicate disbursement returns 409 Conflict
        var dupRes = await svc.DisburseAsync(loan.Id, new DisburseLoanRequest("Bank", 300m, 0m, new DateOnly(2027, 2, 1)));
        Assert.False(dupRes.Succeeded);
        Assert.Equal(409, dupRes.StatusCode);

        await tx.RollbackAsync();
    }

    [Fact]
    public async Task LoanDisbursementService_BranchAndTenantIsolation_BlocksCrossBranch()
    {
        var adminCtx = new StubTenantContext { UserRole = AppRoles.Admin };
        await using var db = CreateDbContext(adminCtx);
        await using var tx = await db.Database.BeginTransactionAsync();

        var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).Take(2).ToListAsync();
        if (branches.Count < 2)
        {
            await tx.RollbackAsync();
            return;
        }

        var branchA = branches[0];
        var branchB = branches[1];
        var (_, _, _, loanB) = await SeedApprovedLoanAsync(db, branchB.Id);

        var branchACtx = new StubTenantContext { BranchId = branchA.Id, UserId = "cashier-a", UserName = "cashier-a", UserRole = AppRoles.Cashier };
        var branchASvc = new LoanDisbursementService(db, branchACtx);

        // Cross-branch disburse rejected with 403
        var res = await branchASvc.DisburseAsync(loanB.Id, new DisburseLoanRequest("Cash", 100m, 0m, null));
        Assert.False(res.Succeeded);
        Assert.Equal(403, res.StatusCode);

        // Cross-branch schedule & receipt rejected
        var sched = await branchASvc.GetScheduleAsync(loanB.Id);
        Assert.True(sched.Found);
        Assert.True(sched.AccessDenied);

        var mvcController = new LoansMvcController(db, branchACtx, new LoanApplicationService(db, branchACtx), branchASvc);
        Assert.IsType<ForbidResult>(await mvcController.Schedule(loanB.Id));
        Assert.IsType<ForbidResult>(await mvcController.DisbursementReceipt(loanB.Id));

        var apiController = new LoansController(db, branchACtx, new LoanProductService(db, branchACtx), new LoanApplicationService(db, branchACtx), branchASvc);
        Assert.IsType<ForbidResult>(await apiController.GetSchedule(loanB.Id));
        Assert.IsType<ForbidResult>(await apiController.Disburse(loanB.Id, new DisburseLoanRequest("Cash", 100m, 0m, null)));

        // Tenant isolation: different tenant cannot see loanB
        var otherTenantSvc = new LoanDisbursementService(CreateDbContext(new StubTenantContext { TenantId = Guid.NewGuid(), UserRole = AppRoles.Admin }), new StubTenantContext { TenantId = Guid.NewGuid(), UserRole = AppRoles.Admin });
        var otherRes = await otherTenantSvc.DisburseAsync(loanB.Id, new DisburseLoanRequest("Cash", 100m, 0m, null));
        Assert.False(otherRes.Succeeded);
        Assert.Equal(404, otherRes.StatusCode);

        await tx.RollbackAsync();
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
        var dbName = $"GctlMmsDb_Test_{Guid.NewGuid():N}";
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
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4020", NameEn = "Loan Processing Fee Income", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true }
        );
        await db.SaveChangesAsync();
        return (connStr, branch);
    }

    [Fact]
    public async Task LoanDisbursementService_ConcurrentDisbursement_AllowsOnlyOne()
    {
        var adminCtx = new StubTenantContext { UserRole = AppRoles.Admin };
        var (isolatedConn, branch) = await CreateIsolatedLocalDbAsync();
        await using var setupDb = CreateIsolatedDbContext(isolatedConn, adminCtx);

        try
        {
            var (_, _, _, loan) = await SeedApprovedLoanAsync(setupDb, branch.Id);
            var req = new DisburseLoanRequest("Cash", 300m, 0m, new DateOnly(2027, 2, 1));
            var t1 = Task.Run(async () =>
            {
                var ctx = new StubTenantContext { BranchId = branch.Id, UserId = "c1", UserName = "c1", UserRole = AppRoles.Cashier };
                await using var db1 = CreateIsolatedDbContext(isolatedConn, ctx);
                return await new LoanDisbursementService(db1, ctx).DisburseAsync(loan.Id, req);
            });
            var t2 = Task.Run(async () =>
            {
                var ctx = new StubTenantContext { BranchId = branch.Id, UserId = "c2", UserName = "c2", UserRole = AppRoles.Cashier };
                await using var db2 = CreateIsolatedDbContext(isolatedConn, ctx);
                return await new LoanDisbursementService(db2, ctx).DisburseAsync(loan.Id, req);
            });

            var results = await Task.WhenAll(t1, t2);
            Assert.Equal(1, results.Count(r => r.Succeeded));
            Assert.Equal(1, results.Count(r => !r.Succeeded && r.StatusCode == 409));

            var schedCount = await setupDb.LoanScheduleItems.CountAsync(s => s.LoanId == loan.Id);
            var voucherCount = await setupDb.Vouchers.CountAsync(v => v.ReferenceNo == loan.LoanCode && v.VoucherType == VoucherType.PV);
            Assert.Equal(12, schedCount);
            Assert.Equal(1, voucherCount);
        }
        finally
        {
            await setupDb.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task LoanDisbursementService_ConcurrentDifferentLoans_AllocateUniqueVoucherNumbers()
    {
        var adminCtx = new StubTenantContext { UserRole = AppRoles.Admin };
        var (isolatedConn, branch) = await CreateIsolatedLocalDbAsync();
        await using var setupDb = CreateIsolatedDbContext(isolatedConn, adminCtx);

        try
        {
            var (_, _, _, loan1) = await SeedApprovedLoanAsync(setupDb, branch.Id);
            var (_, _, _, loan2) = await SeedApprovedLoanAsync(setupDb, branch.Id);
            var req = new DisburseLoanRequest("Cash", 300m, 0m, new DateOnly(2027, 2, 1));

            var t1 = Task.Run(async () =>
            {
                var ctx = new StubTenantContext { BranchId = branch.Id, UserId = "c1", UserName = "c1", UserRole = AppRoles.Cashier };
                await using var db1 = CreateIsolatedDbContext(isolatedConn, ctx);
                return await new LoanDisbursementService(db1, ctx).DisburseAsync(loan1.Id, req);
            });
            var t2 = Task.Run(async () =>
            {
                var ctx = new StubTenantContext { BranchId = branch.Id, UserId = "c2", UserName = "c2", UserRole = AppRoles.Cashier };
                await using var db2 = CreateIsolatedDbContext(isolatedConn, ctx);
                return await new LoanDisbursementService(db2, ctx).DisburseAsync(loan2.Id, req);
            });

            var results = await Task.WhenAll(t1, t2);
            Assert.All(results, r => Assert.True(r.Succeeded, r.ErrorMessage));
            Assert.NotEqual(results[0].VoucherNo, results[1].VoucherNo);

            var voucherCount = await setupDb.Vouchers.CountAsync(v => v.VoucherType == VoucherType.PV);
            Assert.Equal(2, voucherCount);
        }
        finally
        {
            await setupDb.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task LoanDisbursementService_CollectionCompatibility_ReflectsPaidInstallments()
    {
        var ctx = new StubTenantContext { UserRole = AppRoles.Admin };
        await using var db = CreateDbContext(ctx);
        await using var tx = await db.Database.BeginTransactionAsync();

        var branch = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var (_, _, _, loan) = await SeedApprovedLoanAsync(db, branch.Id);
        var svc = new LoanDisbursementService(db, new StubTenantContext { BranchId = branch.Id, UserRole = AppRoles.Cashier });

        var disb = await svc.DisburseAsync(loan.Id, new DisburseLoanRequest("Cash", 0m, 0m, new DateOnly(2027, 2, 1)));
        Assert.True(disb.Succeeded);

        // Simulate collection paying 1st installment
        var firstItem = await db.LoanScheduleItems.Where(s => s.LoanId == loan.Id).OrderBy(s => s.InstallmentNo).FirstAsync();
        firstItem.PrincipalPaid = firstItem.PrincipalDue;
        firstItem.InterestPaid = firstItem.InterestDue;
        firstItem.TotalPaid = firstItem.TotalDue;
        firstItem.PaidDate = firstItem.DueDate;
        firstItem.Status = ScheduleItemStatus.Paid;
        await db.SaveChangesAsync();

        var sched = await svc.GetScheduleAsync(loan.Id);
        Assert.Equal(firstItem.TotalDue, sched.TotalPaid);
        Assert.Equal(sched.TotalPayable - firstItem.TotalDue, sched.TotalOutstanding);
        Assert.Equal("Paid", sched.Rows.First().Status);

        await tx.RollbackAsync();
    }
}
