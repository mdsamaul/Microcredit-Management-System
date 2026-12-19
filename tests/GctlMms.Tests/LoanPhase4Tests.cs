using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Web.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace GctlMms.Tests;

public class LoanPhase4Tests
{
    private static readonly string ConnStr = BuildConnStr();

    private static string BuildConnStr()
    {
        var cfg = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .Build();
        return cfg.GetConnectionString("DefaultConnection")
            ?? "Server=192.168.0.221,1433;Database=GctlMmsDb;User Id=sa;Password=123;TrustServerCertificate=True;Encrypt=False;";
    }

    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "user-maker";
        public string? UserName { get; set; } = "maker";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private static AppDbContext CreateDbContext(ITenantContext tenant)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(ConnStr)
            .Options;
        return new AppDbContext(opts, tenant);
    }

    private static async Task<(string ConnStr, Branch Branch)> CreateIsolatedLocalDbAsync()
    {
        var dbName = $"GctlMmsDb_P4Test_{Guid.NewGuid():N}";
        var isoConn = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;";
        var adminCtx = new StubTenantContext { UserRole = AppRoles.Admin };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
        await using var db = new AppDbContext(opts, adminCtx);
        await db.Database.EnsureCreatedAsync();

        db.Tenants.Add(new Tenant
        {
            Id = DbSeeder.DefaultTenantId,
            Code = "GCTL",
            NameEn = "GCTL Microcredit",
            NameBn = "জিসিটিএল",
            ShortName = "GCTL",
            CurrencyCode = "BDT",
            CurrencySymbol = "৳",
            FiscalYear = "FY 2026-27",
            IsActive = true
        });
        var branch = new Branch
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchCode = "BR-01",
            ShortCode = "DHK",
            NameEn = "Dhaka Branch",
            NameBn = "ঢাকা শাখা",
            Address = "Dhaka",
            Phone = "01700000000",
            ManagerName = "Manager",
            IsActive = true
        };
        db.Branches.Add(branch);
        db.ChartOfAccounts.AddRange(
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", NameBn = "নগদ", Category = AccountCategory.Asset, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1020", NameEn = "Cash at Bank", NameBn = "ব্যাংক", Category = AccountCategory.Asset, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1030", NameEn = "Loan Portfolio Receivable", NameBn = "ঋণ", Category = AccountCategory.Asset, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Loan Interest Income", NameBn = "সুদ", Category = AccountCategory.Income, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4030", NameEn = "Overdue Penalty Income", NameBn = "জরিমানা", Category = AccountCategory.Income, IsActive = true }
        );
        await db.SaveChangesAsync();
        return (isoConn, branch);
    }

    private static AppDbContext CreateIsolatedDbContext(string isoConn, ITenantContext tenant)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
        return new AppDbContext(opts, tenant);
    }

    private static async Task<Loan> SeedActiveLoanAsync(AppDbContext db, Guid branchId, bool markFirstPaid = true)
    {
        var prod = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = $"PRD-{Random.Shared.Next(1000, 9999)}",
            NameEn = "Phase4 Product",
            NameBn = "পণ্য",
            MinAmount = 1000m,
            MaxAmount = 100000m,
            DefaultInterestRate = 12m,
            IsActive = true
        };
        var member = new Member
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branchId,
            MemberCode = $"MEM-{Random.Shared.Next(10000, 99999)}",
            FullName = "Phase4 Member",
            FatherOrSpouseName = "Father",
            DateOfBirth = new DateOnly(1990, 1, 1),
            Occupation = "Trader",
            Phone = "01711111111",
            PresentAddress = "Dhaka",
            PermanentAddress = "Dhaka",
            NidNumber = $"88{Random.Shared.Next(10000000, 99999999)}",
            Status = MemberStatus.Active,
            VerificationStatus = KycVerificationStatus.Verified
        };
        var loan = new Loan
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = branchId,
            MemberId = member.Id,
            LoanProductId = prod.Id,
            LoanCode = $"LN-P4-{Random.Shared.Next(1000, 9999)}",
            Purpose = "Business",
            RequestedAmount = 3000m,
            ApprovedAmount = 3000m,
            NetDisbursedAmount = 3000m,
            AnnualInterestRate = 12m,
            InterestMethod = InterestMethod.Flat,
            RepaymentMethod = RepaymentMethod.EqualPrincipal,
            Frequency = InstallmentFrequency.Monthly,
            InstallmentCount = 3,
            FirstInstallmentDate = new DateOnly(2027, 1, 1),
            Status = LoanStatus.Active,
            DisbursedDate = new DateOnly(2026, 12, 1)
        };
        db.LoanProducts.Add(prod);
        db.Members.Add(member);
        db.Loans.Add(loan);

        for (var i = 1; i <= 3; i++)
        {
            var isPaid = markFirstPaid && i == 1;
            db.LoanScheduleItems.Add(new LoanScheduleItem
            {
                TenantId = DbSeeder.DefaultTenantId,
                LoanId = loan.Id,
                InstallmentNo = i,
                DueDate = new DateOnly(2027, i, 1),
                OpeningBalance = 3000m - (i - 1) * 1000m,
                PrincipalDue = 1000m,
                InterestDue = 100m,
                TotalDue = 1100m,
                ClosingBalance = 3000m - i * 1000m,
                PrincipalPaid = isPaid ? 1000m : 0m,
                InterestPaid = isPaid ? 100m : 0m,
                TotalPaid = isPaid ? 1100m : 0m,
                PaidDate = isPaid ? new DateOnly(2026, 12, 15) : null,
                Status = isPaid ? ScheduleItemStatus.Paid : ScheduleItemStatus.Due
            });
        }
        await db.SaveChangesAsync();
        return loan;
    }

    [Fact]
    public async Task Reschedule_WeeklyAndMonthly_MakerChecker_And_PreservesPaidHistory()
    {
        var (isoConn, branch) = await CreateIsolatedLocalDbAsync();
        var makerCtx = new StubTenantContext { BranchId = branch.Id, UserId = "maker-1", UserName = "maker1", UserRole = AppRoles.LoanOfficer };
        await using var setupDb = CreateIsolatedDbContext(isoConn, makerCtx);
        try
        {
            var loan = await SeedActiveLoanAsync(setupDb, branch.Id, markFirstPaid: true);
            var svcMaker = new LoanLifecycleService(setupDb, makerCtx);

            // Daily frequency must be rejected
            var dailyPreview = await svcMaker.PreviewRescheduleAsync(new ReschedulePreviewRequest(loan.Id, InstallmentFrequency.Daily, 4, new DateOnly(2027, 2, 1)));
            Assert.False(dailyPreview.Succeeded);
            Assert.Equal(400, dailyPreview.StatusCode);

            // Weekly preview succeeds on remaining 2000 principal
            var weeklyPreview = await svcMaker.PreviewRescheduleAsync(new ReschedulePreviewRequest(loan.Id, InstallmentFrequency.Weekly, 4, new DateOnly(2027, 2, 1)));
            Assert.True(weeklyPreview.Succeeded);
            Assert.Equal(2000m, weeklyPreview.ProposedPrincipalTotal);
            Assert.Equal(4, weeklyPreview.ProposedSchedule!.Count);

            // Submit monthly reschedule
            var submitRes = await svcMaker.SubmitRescheduleAsync(new SubmitRescheduleRequest(
                loan.Id, InstallmentFrequency.Monthly, 4, new DateOnly(2027, 2, 1), "Seasonal cashflow adjustment"));
            Assert.True(submitRes.Succeeded);

            // Duplicate pending reschedule rejected with 409
            var dupRes = await svcMaker.SubmitRescheduleAsync(new SubmitRescheduleRequest(
                loan.Id, InstallmentFrequency.Weekly, 4, new DateOnly(2027, 2, 1), "Duplicate"));
            Assert.False(dupRes.Succeeded);
            Assert.Equal(409, dupRes.StatusCode);

            // Self-approval rejected (403)
            var selfApprove = await svcMaker.ReviewRescheduleAsync(submitRes.RequestId!.Value, new ReviewLifecycleRequest(true, "Self"));
            Assert.False(selfApprove.Succeeded);
            Assert.Equal(403, selfApprove.StatusCode);

            // Checker approves
            var checkerCtx = new StubTenantContext { BranchId = branch.Id, UserId = "checker-1", UserName = "checker1", UserRole = AppRoles.Manager };
            await using var checkerDb = CreateIsolatedDbContext(isoConn, checkerCtx);
            var svcChecker = new LoanLifecycleService(checkerDb, checkerCtx);
            var approveRes = await svcChecker.ReviewRescheduleAsync(submitRes.RequestId!.Value, new ReviewLifecycleRequest(true, "Approved"));
            Assert.True(approveRes.Succeeded);

            // Paid installment #1 preserved + 4 new installments appended (#2..#5)
            var reloaded = await checkerDb.Loans.AsNoTracking().Include(l => l.ScheduleItems).SingleAsync(l => l.Id == loan.Id);
            Assert.Equal(5, reloaded.ScheduleItems.Count);
            Assert.Equal(ScheduleItemStatus.Paid, reloaded.ScheduleItems.Single(s => s.InstallmentNo == 1).Status);
            Assert.Equal(2000m, reloaded.ScheduleItems.Where(s => s.InstallmentNo > 1).Sum(s => s.PrincipalDue));
        }
        finally
        {
            await setupDb.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task WriteOff_FailClosedWithoutGlAccount_And_PostsBalancedJV_WhenConfigured()
    {
        var (isoConn, branch) = await CreateIsolatedLocalDbAsync();
        var makerCtx = new StubTenantContext { BranchId = branch.Id, UserId = "maker-wo", UserName = "makerwo", UserRole = AppRoles.LoanOfficer };
        await using var setupDb = CreateIsolatedDbContext(isoConn, makerCtx);
        try
        {
            var loan = await SeedActiveLoanAsync(setupDb, branch.Id, markFirstPaid: true);
            var svcMaker = new LoanLifecycleService(setupDb, makerCtx);

            var badSubmit = await svcMaker.SubmitWriteOffAsync(new SubmitWriteOffRequest(loan.Id, "   "));
            Assert.False(badSubmit.Succeeded);
            Assert.Equal(400, badSubmit.StatusCode);

            var sub = await svcMaker.SubmitWriteOffAsync(new SubmitWriteOffRequest(loan.Id, "Borrower absconded"));
            Assert.True(sub.Succeeded);

            // Self-approval blocked (403)
            var selfRev = await svcMaker.ReviewWriteOffAsync(sub.RequestId!.Value, new ReviewLifecycleRequest(true));
            Assert.False(selfRev.Succeeded);
            Assert.Equal(403, selfRev.StatusCode);

            // Strict Fail-Closed (Option A): No write-off expense GL account -> 400 and loan stays Active
            var checkerCtx = new StubTenantContext { BranchId = branch.Id, UserId = "checker-wo", UserName = "checkerwo", UserRole = AppRoles.Admin };
            await using var checkerDb = CreateIsolatedDbContext(isoConn, checkerCtx);
            var svcChecker = new LoanLifecycleService(checkerDb, checkerCtx);

            var failClosed = await svcChecker.ReviewWriteOffAsync(sub.RequestId!.Value, new ReviewLifecycleRequest(true));
            Assert.False(failClosed.Succeeded);
            Assert.Equal(400, failClosed.StatusCode);
            Assert.Contains("Write-off Expense", failClosed.ErrorMessage);
            Assert.Equal(LoanStatus.Active, (await checkerDb.Loans.AsNoTracking().SingleAsync(l => l.Id == loan.Id)).Status);

            // Now configure an active Write-off Expense GL account in isolated DB and approve
            checkerDb.ChartOfAccounts.Add(new ChartOfAccount
            {
                TenantId = DbSeeder.DefaultTenantId,
                AccountCode = "5040",
                NameEn = "Loan Write-off Expense",
                NameBn = "ঋণ অবলোপন ব্যয়",
                Category = AccountCategory.Expense,
                IsActive = true
            });
            await checkerDb.SaveChangesAsync();

            var approved = await svcChecker.ReviewWriteOffAsync(sub.RequestId!.Value, new ReviewLifecycleRequest(true, "Board approved"));
            Assert.True(approved.Succeeded);
            Assert.False(string.IsNullOrEmpty(approved.VoucherNo));

            var woLoan = await checkerDb.Loans.AsNoTracking().SingleAsync(l => l.Id == loan.Id);
            Assert.Equal(LoanStatus.WrittenOff, woLoan.Status);

            var jv = await checkerDb.Vouchers.AsNoTracking().Include(v => v.Lines).SingleAsync(v => v.VoucherNo == approved.VoucherNo);
            Assert.Equal(VoucherType.JV, jv.VoucherType);
            Assert.Equal(2000m, jv.TotalDebit);
            Assert.Equal(2000m, jv.TotalCredit);

            // Duplicate write-off on WrittenOff loan blocked (fresh request DbContext)
            await using var makerDb2 = CreateIsolatedDbContext(isoConn, makerCtx);
            var svcMaker2 = new LoanLifecycleService(makerDb2, makerCtx);
            var dupWo = await svcMaker2.SubmitWriteOffAsync(new SubmitWriteOffRequest(loan.Id, "Retry"));
            Assert.False(dupWo.Succeeded);
            Assert.Equal(400, dupWo.StatusCode);
        }
        finally
        {
            await setupDb.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task Settlement_Partial_Full_Overpayment_Duplicate_And_Accounting_Work()
    {
        var (isoConn, branch) = await CreateIsolatedLocalDbAsync();
        var cashierCtx = new StubTenantContext { BranchId = branch.Id, UserId = "cashier-1", UserName = "cashier1", UserRole = AppRoles.Cashier };
        await using var db = CreateIsolatedDbContext(isoConn, cashierCtx);
        try
        {
            var loan = await SeedActiveLoanAsync(db, branch.Id, markFirstPaid: true); // Remaining: P=2000, I=200, Total=2200
            var svc = new LoanLifecycleService(db, cashierCtx);

            var quote = await svc.CalculateSettlementQuoteAsync(new SettlementQuoteRequest(loan.Id, IsEarlyClosure: true, RebatePercent: 50m, Charges: 50m, OverduePenalty: 25m));
            Assert.True(quote.Succeeded);
            Assert.Equal(2000m, quote.OutstandingPrincipal);
            Assert.Equal(200m, quote.OutstandingInterest);
            Assert.Equal(100m, quote.RebateAmount);
            Assert.Equal(2175m, quote.NetPayable);

            // Overpayment blocked (400)
            var over = await svc.SettleLoanAsync(new PostSettlementRequest(loan.Id, IsPartial: true, PartialAmount: 5000m, PaymentMethod: "Cash"));
            Assert.False(over.Succeeded);
            Assert.Equal(400, over.StatusCode);

            // Eligible partial settlement via Bank (1020)
            var partial = await svc.SettleLoanAsync(new PostSettlementRequest(loan.Id, IsPartial: true, PartialAmount: 600m, PaymentMethod: "Bank", ReferenceNo: "TXN-100", Reason: "Partial"));
            Assert.True(partial.Succeeded);
            Assert.Equal("Active", partial.LoanStatus);
            Assert.Equal(600m, partial.TotalPaid);

            // Full settlement with 50% early rebate via Cash (1010)
            var full = await svc.SettleLoanAsync(new PostSettlementRequest(loan.Id, IsPartial: false, IsEarlyClosure: true, RebatePercent: 50m, PaymentMethod: "Cash", Reason: "Final close"));
            Assert.True(full.Succeeded);
            Assert.Equal("Closed", full.LoanStatus);
            Assert.NotNull(full.SettlementId);

            // Printable receipt DTO available
            var receipt = await svc.GetSettlementReceiptAsync(full.SettlementId!.Value);
            Assert.NotNull(receipt);
            Assert.Equal("Full", receipt!.SettlementType);
            Assert.False(string.IsNullOrEmpty(receipt.VoucherNo));

            // Duplicate settlement blocked
            var dup = await svc.SettleLoanAsync(new PostSettlementRequest(loan.Id, IsPartial: false, PaymentMethod: "Cash"));
            Assert.False(dup.Succeeded);
            Assert.Equal(400, dup.StatusCode);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task Lifecycle_ConcurrentSettlement_PreventsDoubleSettlement()
    {
        var (isoConn, branch) = await CreateIsolatedLocalDbAsync();
        var adminCtx = new StubTenantContext { UserRole = AppRoles.Admin };
        await using var setupDb = CreateIsolatedDbContext(isoConn, adminCtx);
        try
        {
            var loan = await SeedActiveLoanAsync(setupDb, branch.Id, markFirstPaid: false);
            using var gate = new Barrier(2);

            var t1 = Task.Run(async () =>
            {
                var ctx = new StubTenantContext { BranchId = branch.Id, UserId = "c1", UserName = "c1", UserRole = AppRoles.Cashier };
                await using var db1 = CreateIsolatedDbContext(isoConn, ctx);
                var svc1 = new LoanLifecycleService(db1, ctx);
                gate.SignalAndWait();
                return await svc1.SettleLoanAsync(new PostSettlementRequest(loan.Id, IsPartial: false, PaymentMethod: "Cash"));
            });
            var t2 = Task.Run(async () =>
            {
                var ctx = new StubTenantContext { BranchId = branch.Id, UserId = "c2", UserName = "c2", UserRole = AppRoles.Cashier };
                await using var db2 = CreateIsolatedDbContext(isoConn, ctx);
                var svc2 = new LoanLifecycleService(db2, ctx);
                gate.SignalAndWait();
                return await svc2.SettleLoanAsync(new PostSettlementRequest(loan.Id, IsPartial: false, PaymentMethod: "Cash"));
            });

            var results = await Task.WhenAll(t1, t2);
            Assert.Single(results, r => r.Succeeded);
            Assert.Single(results, r => !r.Succeeded);

            var settlements = await setupDb.LoanSettlements.AsNoTracking().Where(s => s.LoanId == loan.Id).ToListAsync();
            Assert.Single(settlements);
        }
        finally
        {
            await setupDb.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task Lifecycle_BranchIsolation_And_MvcAntiForgery_Verified()
    {
        await using var db = CreateDbContext(new StubTenantContext { UserRole = AppRoles.Admin });
        await using var tx = await db.Database.BeginTransactionAsync();

        var b1 = await db.Branches.AsNoTracking().FirstAsync(b => b.IsActive);
        var b2 = new Branch
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchCode = $"BR-ISO-{Random.Shared.Next(100, 999)}",
            ShortCode = "ISO",
            NameEn = "Other Branch",
            NameBn = "অন্য শাখা",
            Address = "Sylhet",
            Phone = "01799999999",
            ManagerName = "Mgr",
            IsActive = true
        };
        db.Branches.Add(b2);
        await db.SaveChangesAsync();

        var b1Loan = await SeedActiveLoanAsync(db, b1.Id, markFirstPaid: false);

        var lockedSvc = new LoanLifecycleService(db, new StubTenantContext { BranchId = b2.Id, UserId = "b2", UserName = "b2", UserRole = AppRoles.Manager });
        Assert.Null(await lockedSvc.GetLoanSummaryAsync(b1Loan.Id));
        Assert.Equal(403, (await lockedSvc.PreviewRescheduleAsync(new ReschedulePreviewRequest(b1Loan.Id, InstallmentFrequency.Monthly, 4, new DateOnly(2027, 2, 1)))).StatusCode);
        Assert.Equal(403, (await lockedSvc.SubmitWriteOffAsync(new SubmitWriteOffRequest(b1Loan.Id, "Cross branch"))).StatusCode);
        Assert.Equal(403, (await lockedSvc.SettleLoanAsync(new PostSettlementRequest(b1Loan.Id, IsPartial: false, PaymentMethod: "Cash"))).StatusCode);

        await tx.RollbackAsync();

        // CSRF attribute verification on Phase 4 MVC POST endpoints
        var postMethods = new[] { "PreviewReschedule", "SubmitReschedule", "ReviewReschedule", "SubmitWriteOff", "ReviewWriteOff", "CloseLoan" };
        foreach (var name in postMethods)
        {
            var method = typeof(LoansMvcController).GetMethod(name);
            Assert.NotNull(method);
            Assert.NotNull(method!.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), false).FirstOrDefault());
        }
    }

    [Fact]
    public async Task SettlementReceiptReversal_IsRejected_WhileOrdinaryCollectionReversalWorks()
    {
        var (isoConn, branch) = await CreateIsolatedLocalDbAsync();
        var ctx = new StubTenantContext { BranchId = branch.Id, UserId = "mgr-1", UserName = "mgr1", UserRole = AppRoles.Manager };
        await using var db = CreateIsolatedDbContext(isoConn, ctx);
        try
        {
            var loan = await SeedActiveLoanAsync(db, branch.Id, markFirstPaid: false); // 3 installments x 1100 = 3300
            var colSvc = new CollectionService(db, ctx);
            var lifeSvc = new LoanLifecycleService(db, ctx);

            // 1. Ordinary installment collection & reversal still works
            var ordinary = await colSvc.CollectAsync(new RecordCollectionRequest(loan.Id, 1100m, 0m, "Cash", new DateOnly(2026, 12, 19)));
            Assert.True(ordinary.Succeeded);
            var ordRev = await colSvc.ReverseAsync(ordinary.CollectionId!.Value, new ReverseCollectionRequest("Test ordinary reversal"));
            Assert.True(ordRev.Succeeded);

            // 2. Partial settlement receipt cannot be reversed via CollectionService.ReverseAsync
            var partSettle = await lifeSvc.SettleLoanAsync(new PostSettlementRequest(loan.Id, IsPartial: true, PartialAmount: 500m, PaymentMethod: "Cash"));
            Assert.True(partSettle.Succeeded);
            var partCol = await db.LoanCollections.AsNoTracking().SingleAsync(c => c.ReceiptNo == partSettle.ReceiptNo);
            var revPart = await colSvc.ReverseAsync(partCol.Id, new ReverseCollectionRequest("Attempt partial settlement reversal"));
            Assert.False(revPart.Succeeded);
            Assert.Equal(400, revPart.StatusCode);

            // 3. Full settlement with rebate cannot be reversed via CollectionService.ReverseAsync and leaves zero DB mutations
            var fullSettle = await lifeSvc.SettleLoanAsync(new PostSettlementRequest(loan.Id, IsPartial: false, IsEarlyClosure: true, RebatePercent: 50m, PaymentMethod: "Cash"));
            Assert.True(fullSettle.Succeeded);
            var fullCol = await db.LoanCollections.AsNoTracking().SingleAsync(c => c.ReceiptNo == fullSettle.ReceiptNo);

            var voucherCountBefore = await db.Vouchers.AsNoTracking().CountAsync();
            var revFull = await colSvc.ReverseAsync(fullCol.Id, new ReverseCollectionRequest("Attempt full settlement reversal"));
            Assert.False(revFull.Succeeded);
            Assert.Equal(400, revFull.StatusCode);

            Assert.Equal(voucherCountBefore, await db.Vouchers.AsNoTracking().CountAsync());
            var reloadedLoan = await db.Loans.AsNoTracking().Include(l => l.ScheduleItems).SingleAsync(l => l.Id == loan.Id);
            Assert.Equal(LoanStatus.Closed, reloadedLoan.Status);
            Assert.True(reloadedLoan.EarlyClosureRebate > 0m);
            Assert.All(reloadedLoan.ScheduleItems, s => Assert.Equal(ScheduleItemStatus.Paid, s.Status));
            Assert.Equal(CollectionStatus.Posted, (await db.LoanCollections.AsNoTracking().SingleAsync(c => c.Id == fullCol.Id)).Status);
            Assert.Equal(2, await db.LoanSettlements.AsNoTracking().CountAsync(s => s.LoanId == loan.Id));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task WriteOff_GlAccountMatching_HandlesUnrelated_Inactive_Multiple_And_SingleValidAccount()
    {
        var (isoConn, branch) = await CreateIsolatedLocalDbAsync();
        var makerCtx = new StubTenantContext { BranchId = branch.Id, UserId = "m-gl", UserName = "mgl", UserRole = AppRoles.LoanOfficer };
        var checkerCtx = new StubTenantContext { BranchId = branch.Id, UserId = "c-gl", UserName = "cgl", UserRole = AppRoles.Admin };
        await using var setupDb = CreateIsolatedDbContext(isoConn, makerCtx);
        try
        {
            var loan = await SeedActiveLoanAsync(setupDb, branch.Id, markFirstPaid: true);
            var sub = await new LoanLifecycleService(setupDb, makerCtx).SubmitWriteOffAsync(new SubmitWriteOffRequest(loan.Id, "Uncollectible"));
            Assert.True(sub.Succeeded);

            await using var checkerDb = CreateIsolatedDbContext(isoConn, checkerCtx);
            var checkerSvc = new LoanLifecycleService(checkerDb, checkerCtx);

            // 1. Unrelated Expense account ("Office Write-off Supplies") must NOT match
            var unrelated = new ChartOfAccount
            {
                TenantId = DbSeeder.DefaultTenantId,
                AccountCode = "5091",
                NameEn = "Office Write-off Supplies",
                NameBn = "অফিস",
                Category = AccountCategory.Expense,
                IsActive = true
            };
            checkerDb.ChartOfAccounts.Add(unrelated);
            await checkerDb.SaveChangesAsync();
            var resUnrelated = await checkerSvc.ReviewWriteOffAsync(sub.RequestId!.Value, new ReviewLifecycleRequest(true));
            Assert.False(resUnrelated.Succeeded);
            Assert.Equal(400, resUnrelated.StatusCode);

            // 2. Inactive matching account must NOT match
            var validAcc1 = new ChartOfAccount
            {
                TenantId = DbSeeder.DefaultTenantId,
                AccountCode = "5040",
                NameEn = "Loan Write-off Expense",
                NameBn = "ঋণ অবলোপন ব্যয়",
                Category = AccountCategory.Expense,
                IsActive = false
            };
            checkerDb.ChartOfAccounts.Add(validAcc1);
            await checkerDb.SaveChangesAsync();
            var resInactive = await checkerSvc.ReviewWriteOffAsync(sub.RequestId!.Value, new ReviewLifecycleRequest(true));
            Assert.False(resInactive.Succeeded);
            Assert.Equal(400, resInactive.StatusCode);

            // 3. Multiple active matching accounts -> ambiguous -> fail closed (400)
            validAcc1.IsActive = true;
            var validAcc2 = new ChartOfAccount
            {
                TenantId = DbSeeder.DefaultTenantId,
                AccountCode = "5041",
                NameEn = "Loan Loss Provision Expense",
                NameBn = "ঋণ ক্ষতি",
                Category = AccountCategory.Expense,
                IsActive = true
            };
            checkerDb.ChartOfAccounts.Add(validAcc2);
            await checkerDb.SaveChangesAsync();
            var resMultiple = await checkerSvc.ReviewWriteOffAsync(sub.RequestId!.Value, new ReviewLifecycleRequest(true));
            Assert.False(resMultiple.Succeeded);
            Assert.Equal(400, resMultiple.StatusCode);
            Assert.Contains("ambiguous", resMultiple.ErrorMessage, StringComparison.OrdinalIgnoreCase);

            // 4. Exactly one active matching account -> succeeds and posts balanced JV
            validAcc2.IsActive = false;
            await checkerDb.SaveChangesAsync();
            var resValid = await checkerSvc.ReviewWriteOffAsync(sub.RequestId!.Value, new ReviewLifecycleRequest(true));
            Assert.True(resValid.Succeeded);
            var jv = await checkerDb.Vouchers.AsNoTracking().Include(v => v.Lines).SingleAsync(v => v.VoucherNo == resValid.VoucherNo);
            Assert.Equal(2000m, jv.TotalDebit);
            Assert.Equal(2000m, jv.TotalCredit);
            Assert.Contains(jv.Lines, l => l.AccountId == validAcc1.Id && l.Debit == 2000m);
        }
        finally
        {
            await setupDb.Database.EnsureDeletedAsync();
        }
    }
}
