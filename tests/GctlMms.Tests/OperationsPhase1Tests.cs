using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GctlMms.Tests;

public class OperationsPhase1Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "officer1";
        public string? UserName { get; set; } = "officer1";
        public string? UserRole { get; set; } = AppRoles.LoanOfficer;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed record Fixture(
        string ConnStr,
        Branch B1,
        Branch B2,
        ChartOfAccount Acc1010,
        ChartOfAccount Acc1020,
        ChartOfAccount Acc1030,
        ChartOfAccount Acc2010,
        ChartOfAccount Acc4010,
        ChartOfAccount Acc4030,
        ChartOfAccount Acc5040,
        Loan Loan1,
        Loan LoanApproved,
        SavingsAccount Sav1);

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var dbName = $"GctlMmsDb_Ops1_{Guid.NewGuid():N}";
        var isoConn = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;";
        var ctx = new StubTenantContext { UserRole = AppRoles.Admin, UserName = "admin" };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
        await using var db = new AppDbContext(opts, ctx);
        await db.Database.EnsureCreatedAsync();

        db.Tenants.Add(new Tenant
        {
            Id = DbSeeder.DefaultTenantId,
            Code = "GCTL",
            NameEn = "GCTL Microcredit",
            NameBn = "জিসিটিএল",
            ShortName = "GCTL",
            CashGlAccountCode = "1010",
            CashShortageGlAccountCode = "5040",
            CashExcessGlAccountCode = "4040",
            IsActive = true
        });

        var b1 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-01", ShortCode = "DHK", NameEn = "Dhaka Branch", NameBn = "ঢাকা", IsActive = true };
        var b2 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-02", ShortCode = "CTG", NameEn = "Chattogram Branch", NameBn = "চট্টগ্রাম", IsActive = true };
        db.Branches.AddRange(b1, b2);

        var acc1010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", NameBn = "হাতে নগদ", Category = AccountCategory.Asset, IsActive = true };
        var acc1020 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1020", NameEn = "Cash at Bank", NameBn = "ব্যাংকে জমা", Category = AccountCategory.Asset, IsActive = true };
        var acc1030 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1030", NameEn = "Loan Portfolio", NameBn = "ঋণ পোর্টফোলিও", Category = AccountCategory.Asset, IsActive = true };
        var acc2010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "2010", NameEn = "Member Savings Liability", NameBn = "সদস্য সঞ্চয়", Category = AccountCategory.Liability, IsActive = true };
        var acc4010 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Interest Income", NameBn = "সুদ আয়", Category = AccountCategory.Income, IsActive = true };
        var acc4030 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4030", NameEn = "Penalty Income", NameBn = "জরিমানা আয়", Category = AccountCategory.Income, IsActive = true };
        var acc4040 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4040", NameEn = "Cash Excess Income", NameBn = "নগদ উদ্বৃত্ত", Category = AccountCategory.Income, IsActive = true };
        var acc5040 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5040", NameEn = "Cash Shortage Expense", NameBn = "নগদ ঘাটতি", Category = AccountCategory.Expense, IsActive = true };
        var acc5050 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5050", NameEn = "Loan Write-off Expense", NameBn = "ঋণ অবলোপন", Category = AccountCategory.Expense, IsActive = true };
        db.ChartOfAccounts.AddRange(acc1010, acc1020, acc1030, acc2010, acc4010, acc4030, acc4040, acc5040, acc5050);

        var m1 = new Member
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = b1.Id,
            MemberCode = "MEM-0001",
            FullName = "Rahim Uddin",
            FullNameBn = "রহিম",
            FatherOrSpouseName = "Karim",
            Phone = "01711000001",
            NidNumber = "1234567890",
            PresentAddress = "Dhaka",
            PermanentAddress = "Dhaka",
            Status = MemberStatus.Active,
            VerificationStatus = KycVerificationStatus.Verified
        };
        db.Members.Add(m1);

        var prod = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = "LP-GEN",
            NameEn = "General Loan",
            NameBn = "সাধারণ ঋণ",
            MinAmount = 1000m,
            MaxAmount = 200000m,
            DefaultInterestRate = 12m,
            IsActive = true
        };
        db.LoanProducts.Add(prod);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var loan1 = new Loan
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = b1.Id,
            MemberId = m1.Id,
            LoanProductId = prod.Id,
            LoanCode = "LN-2026-0001",
            Purpose = "Business",
            RequestedAmount = 10000m,
            ApprovedAmount = 10000m,
            NetDisbursedAmount = 10000m,
            AnnualInterestRate = 12m,
            InstallmentCount = 2,
            FirstInstallmentDate = today,
            Status = LoanStatus.Active,
            DisbursedDate = today.AddDays(-1),
            DisbursementMethod = "Cash"
        };
        loan1.ScheduleItems.Add(new LoanScheduleItem
        {
            TenantId = DbSeeder.DefaultTenantId,
            InstallmentNo = 1,
            DueDate = today,
            OpeningBalance = 10000m,
            PrincipalDue = 5000m,
            InterestDue = 100m,
            TotalDue = 5100m,
            ClosingBalance = 5000m,
            Status = ScheduleItemStatus.Due
        });
        loan1.ScheduleItems.Add(new LoanScheduleItem
        {
            TenantId = DbSeeder.DefaultTenantId,
            InstallmentNo = 2,
            DueDate = today.AddMonths(1),
            OpeningBalance = 5000m,
            PrincipalDue = 5000m,
            InterestDue = 50m,
            TotalDue = 5050m,
            ClosingBalance = 0m,
            Status = ScheduleItemStatus.Due
        });

        var loanApproved = new Loan
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = b1.Id,
            MemberId = m1.Id,
            LoanProductId = prod.Id,
            LoanCode = "LN-2026-0002",
            Purpose = "Trade",
            RequestedAmount = 5000m,
            ApprovedAmount = 5000m,
            AnnualInterestRate = 12m,
            InstallmentCount = 2,
            FirstInstallmentDate = today.AddMonths(1),
            Status = LoanStatus.Approved
        };
        db.Loans.AddRange(loan1, loanApproved);

        var sav1 = new SavingsAccount
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = b1.Id,
            MemberId = m1.Id,
            AccountNo = "SAV-2026-0001",
            AccountType = SavingsAccountType.General,
            Balance = 0m,
            IsActive = true
        };
        db.SavingsAccounts.Add(sav1);

        // Opening Cash Voucher on yesterday so closing cash is positive
        var openingVoucher = new Voucher
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = b1.Id,
            VoucherNo = "JV-2026-0001",
            VoucherType = VoucherType.JV,
            PostingDate = today.AddDays(-1),
            Narration = "Opening Cash Balance",
            TotalDebit = 50000m,
            TotalCredit = 50000m,
            Status = VoucherStatus.Posted,
            PostedBy = "admin",
            Lines = new List<VoucherLine>
            {
                new() { TenantId = DbSeeder.DefaultTenantId, AccountId = acc1010.Id, Debit = 50000m, Credit = 0m, Memo = "Opening Cash" },
                new() { TenantId = DbSeeder.DefaultTenantId, AccountId = acc1020.Id, Debit = 0m, Credit = 50000m, Memo = "Offset" }
            }
        };
        db.Vouchers.Add(openingVoucher);
        db.BranchDayEndCloses.Add(new BranchDayEndClose
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = b1.Id,
            BusinessDate = today.AddDays(-1),
            Status = DayEndCloseStatus.Closed,
            CloseVersion = 1,
            CashClosingBalance = 50000m,
            RequestedBy = "cashier1",
            ApprovedBy = "manager1",
            ApprovedAtUtc = DateTime.UtcNow
        });

        await db.SaveChangesAsync();
        return new Fixture(isoConn, b1, b2, acc1010, acc1020, acc1030, acc2010, acc4010, acc4030, acc5040, loan1, loanApproved, sav1);
    }

    private static async Task CleanupAsync(string connStr)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connStr).Options;
        await using var db = new AppDbContext(opts, new StubTenantContext());
        await db.Database.EnsureDeletedAsync();
    }

    [Fact]
    public async Task CashHandover_EndToEnd_OfficerToCashierToManager_ComputesExpectedWithoutDuplicateVouchers()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

            // 1. Officer posts a Cash loan collection (1000) and a Cash savings deposit (500)
            var officerCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "officer1", UserRole = AppRoles.LoanOfficer };
            await using (var db = new AppDbContext(opts, officerCtx))
            {
                var colSvc = new CollectionService(db, officerCtx);
                var colRes = await colSvc.CollectAsync(new RecordCollectionRequest(fx.Loan1.Id, 1000m, 0m, "Cash", today));
                Assert.True(colRes.Succeeded, colRes.ErrorMessage);

                var savSvc = new SavingsService(db, officerCtx);
                var savRes = await savSvc.DepositAsync(new SavingsDepositRequest(fx.Sav1.Id, 500m, "Cash", today, "Field deposit"));
                Assert.True(savRes.Succeeded, savRes.ErrorMessage);
            }

            // 2. Expected breakdown must equal 1500 (1000 + 500), and Officer submits physical 1500
            Guid handoverId;
            int voucherCountBefore;
            await using (var db = new AppDbContext(opts, officerCtx))
            {
                voucherCountBefore = await db.Vouchers.CountAsync();
                var ops = new OperationsControlService(db, officerCtx);
                var exp = await ops.GetExpectedHandoverBreakdownAsync(fx.B1.Id, today);
                Assert.NotNull(exp);
                Assert.Equal(1000m, exp!.CashCollectionsTotal);
                Assert.Equal(500m, exp.CashSavingsDepositsTotal);
                Assert.Equal(1500m, exp.ExpectedCashAmount);

                var subRes = await ops.SubmitHandoverAsync(new SubmitCashHandoverRequest(fx.B1.Id, today, null, 1500m, "All cash counted"));
                Assert.True(subRes.Success, subRes.Message);
                Assert.Equal(CashHandoverStage.Submitted, subRes.Data!.Stage);
                Assert.Equal(0m, subRes.Data.VarianceAmount);
                handoverId = subRes.Data.Id;

                // Maker-checker: Officer cannot receive own handover
                var selfRec = await ops.CashierReceiveHandoverAsync(handoverId, new CashierReceiveHandoverRequest(null, null));
                Assert.False(selfRec.Success);
                Assert.Equal(403, selfRec.StatusCode);
            }

            // 3. Cashier receives handover
            var cashierCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "cashier1", UserRole = AppRoles.Cashier };
            await using (var db = new AppDbContext(opts, cashierCtx))
            {
                var ops = new OperationsControlService(db, cashierCtx);
                var recRes = await ops.CashierReceiveHandoverAsync(handoverId, new CashierReceiveHandoverRequest(1500m, "Counted OK"));
                Assert.True(recRes.Success, recRes.Message);
                Assert.Equal(CashHandoverStage.CashierReceived, recRes.Data!.Stage);
            }

            // 4. Manager approves handover; verify NO duplicate vouchers or LoanCollections were created
            var mgrCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "manager1", UserRole = AppRoles.Manager };
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var ops = new OperationsControlService(db, mgrCtx);
                var appRes = await ops.ManagerApproveHandoverAsync(handoverId, new ManagerApproveHandoverRequest(true, "Approved"));
                Assert.True(appRes.Success, appRes.Message);
                Assert.Equal(CashHandoverStage.ManagerApproved, appRes.Data!.Stage);
                Assert.Equal(3, appRes.Data.History.Count);

                var voucherCountAfter = await db.Vouchers.CountAsync();
                Assert.Equal(voucherCountBefore, voucherCountAfter);
            }
        }
        finally
        {
            await CleanupAsync(fx.ConnStr);
        }
    }

    [Fact]
    public async Task CashHandover_DiscrepancyAdjustment_FailsClosedWhenOffsetAccountMissing_AndPostsBalancedJvWhenConfigured()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

            var officerCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "officer1", UserRole = AppRoles.LoanOfficer };
            Guid handoverId;
            await using (var db = new AppDbContext(opts, officerCtx))
            {
                var colSvc = new CollectionService(db, officerCtx);
                await colSvc.CollectAsync(new RecordCollectionRequest(fx.Loan1.Id, 1000m, 0m, "Cash", today));

                var ops = new OperationsControlService(db, officerCtx);
                var sub = await ops.SubmitHandoverAsync(new SubmitCashHandoverRequest(fx.B1.Id, today, null, 950m, "Short by 50"));
                Assert.True(sub.Success);
                Assert.Equal(-50m, sub.Data!.VarianceAmount);
                Assert.Equal(DiscrepancyResolutionStatus.PendingReview, sub.Data.DiscrepancyStatus);
                handoverId = sub.Data.Id;
            }

            var cashierCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "cashier1", UserRole = AppRoles.Cashier };
            await using (var db = new AppDbContext(opts, cashierCtx))
            {
                var ops = new OperationsControlService(db, cashierCtx);
                var rec = await ops.CashierReceiveHandoverAsync(handoverId, new CashierReceiveHandoverRequest(950m, "Confirmed 50 shortage"));
                Assert.True(rec.Success);
            }

            var mgrCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "manager1", UserRole = AppRoles.Manager };
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var ops = new OperationsControlService(db, mgrCtx);

                // Must be ManagerApproved before posting adjustment voucher
                var preApprove = await ops.ResolveDiscrepancyAsync(handoverId, new ResolveHandoverDiscrepancyRequest(true, null, "Shortage"));
                Assert.False(preApprove.Success);
                Assert.Equal(400, preApprove.StatusCode);

                var app = await ops.ManagerApproveHandoverAsync(handoverId, new ManagerApproveHandoverRequest(true, "Approved with variance"));
                Assert.True(app.Success, app.Message);

                // Strict COA policy: arbitrary offset account code must return 400
                var failArbitrary = await ops.ResolveDiscrepancyAsync(handoverId, new ResolveHandoverDiscrepancyRequest(true, "9999", "Shortage"));
                Assert.False(failArbitrary.Success);
                Assert.Equal(400, failArbitrary.StatusCode);

                // Configured Cash Shortage GL 5040 posts a balanced JV
                var ok = await ops.ResolveDiscrepancyAsync(handoverId, new ResolveHandoverDiscrepancyRequest(true, null, "Booked to configured Cash Shortage 5040"));
                Assert.True(ok.Success, ok.Message);
                Assert.Equal(DiscrepancyResolutionStatus.AdjustedViaVoucher, ok.Data!.DiscrepancyStatus);
                Assert.NotNull(ok.Data.AdjustmentVoucherId);

                // Duplicate adjustment posting is prevented
                var dupAdj = await ops.ResolveDiscrepancyAsync(handoverId, new ResolveHandoverDiscrepancyRequest(true, null, "Duplicate"));
                Assert.False(dupAdj.Success);
                Assert.Equal(400, dupAdj.StatusCode);

                var jv = await db.Vouchers.Include(v => v.Lines).FirstAsync(v => v.Id == ok.Data.AdjustmentVoucherId);
                Assert.Equal(50m, jv.TotalDebit);
                Assert.Equal(50m, jv.TotalCredit);
                Assert.Equal(VoucherStatus.Posted, jv.Status);
            }
        }
        finally
        {
            await CleanupAsync(fx.ConnStr);
        }
    }

    [Fact]
    public async Task DayEndClose_EnforcesChecklist_MakerChecker_ClosedDateLocks_AndControlledReopen()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

            // 1. Officer records an unverified collection today -> Day-End checklist must FAIL (blocking)
            var officerCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "officer1", UserRole = AppRoles.LoanOfficer };
            Guid collectionId;
            await using (var db = new AppDbContext(opts, officerCtx))
            {
                var colSvc = new CollectionService(db, officerCtx);
                var colRes = await colSvc.CollectAsync(new RecordCollectionRequest(fx.Loan1.Id, 1000m, 0m, "Cash", today));
                Assert.True(colRes.Succeeded, colRes.ErrorMessage);
                collectionId = colRes.CollectionId!.Value;
            }

            var cashierCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "cashier1", UserRole = AppRoles.Cashier };
            await using (var db = new AppDbContext(opts, cashierCtx))
            {
                var ops = new OperationsControlService(db, cashierCtx);
                var blocked = await ops.RequestDayEndCloseAsync(new RequestDayEndCloseRequest(fx.B1.Id, today, "Attempt early close"));
                Assert.False(blocked.Success);
                Assert.Equal(400, blocked.StatusCode);

                // Verify the collection via Cashier
                var colSvc = new CollectionService(db, cashierCtx);
                var verRes = await colSvc.VerifyCashAsync(collectionId);
                Assert.True(verRes.Succeeded, verRes.ErrorMessage);

                // Now checklist passes and Cashier requests Day-End Close
                var reqRes = await ops.RequestDayEndCloseAsync(new RequestDayEndCloseRequest(fx.B1.Id, today, "Ready to close"));
                Assert.True(reqRes.Success, reqRes.Message);
                Assert.Equal(DayEndCloseStatus.PendingApproval, reqRes.Data!.Status);
            }

            // 2. Manager approves Day-End Close (maker-checker enforced)
            var mgrCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "manager1", UserRole = AppRoles.Manager };
            Guid dayEndId;
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var ops = new OperationsControlService(db, mgrCtx);
                var prev = await ops.GetDayEndPreviewAsync(fx.B1.Id, today);
                dayEndId = prev!.ExistingClose!.Id;

                var appRes = await ops.ApproveDayEndCloseAsync(dayEndId, new ApproveDayEndCloseRequest(true, "EOD Approved"));
                Assert.True(appRes.Success, appRes.Message);
                Assert.Equal(DayEndCloseStatus.Closed, appRes.Data!.Status);
            }

            // 3. Closed-date transaction locks MUST reject mutations on today across Collection, Disbursement, Savings, Accounting
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var colSvc = new CollectionService(db, mgrCtx);
                var colBlocked = await colSvc.CollectAsync(new RecordCollectionRequest(fx.Loan1.Id, 100m, 0m, "Cash", today));
                Assert.False(colBlocked.Succeeded);
                Assert.Equal(400, colBlocked.StatusCode);

                var disbSvc = new LoanDisbursementService(db, mgrCtx);
                var disbBlocked = await disbSvc.DisburseAsync(fx.LoanApproved.Id, new DisburseLoanRequest("Cash", 0m, 0m, today));
                Assert.False(disbBlocked.Succeeded);
                Assert.Equal(400, disbBlocked.StatusCode);

                var savSvc = new SavingsService(db, mgrCtx);
                var savBlocked = await savSvc.DepositAsync(new SavingsDepositRequest(fx.Sav1.Id, 200m, "Cash", today, null));
                Assert.False(savBlocked.Succeeded);
                Assert.Equal(400, savBlocked.StatusCode);

                var accSvc = new AccountingService(db, mgrCtx);
                var accBlocked = await accSvc.PostVoucherAsync(new CreateVoucherRequest(
                    fx.B1.Id,
                    VoucherType.JV,
                    today,
                    "Should be blocked",
                    null,
                    new List<VoucherLineInput>
                    {
                        new(fx.Acc1010.Id, 100m, 0m, "Dr"),
                        new(fx.Acc1020.Id, 0m, 100m, "Cr")
                    }));
                Assert.False(accBlocked.Success);
                Assert.Equal(400, accBlocked.StatusCode);
            }

            // 4. Controlled Reopen increments version & unlocks transactions
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var ops = new OperationsControlService(db, mgrCtx);
                var reopenRes = await ops.ReopenDayEndCloseAsync(dayEndId, new ReopenDayEndCloseRequest("Late adjustment required"));
                Assert.True(reopenRes.Success, reopenRes.Message);
                Assert.Equal(DayEndCloseStatus.Reopened, reopenRes.Data!.Status);
                Assert.Equal(2, reopenRes.Data.CloseVersion);

                var savSvc = new SavingsService(db, mgrCtx);
                var savAllowed = await savSvc.DepositAsync(new SavingsDepositRequest(fx.Sav1.Id, 200m, "Cash", today, "Post-reopen"));
                Assert.True(savAllowed.Succeeded, savAllowed.ErrorMessage);
            }
        }
        finally
        {
            await CleanupAsync(fx.ConnStr);
        }
    }

    [Fact]
    public async Task OperationsControl_EnforcesBranchIsolation_AndConcurrentDuplicateHandoverProtection()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

            // Branch-locked officer in B1 cannot access B2
            var b1Ctx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "officer1", UserRole = AppRoles.LoanOfficer };
            await using (var db = new AppDbContext(opts, b1Ctx))
            {
                var ops = new OperationsControlService(db, b1Ctx);
                var b2Breakdown = await ops.GetExpectedHandoverBreakdownAsync(fx.B2.Id, today);
                Assert.Null(b2Breakdown);

                var b2Submit = await ops.SubmitHandoverAsync(new SubmitCashHandoverRequest(fx.B2.Id, today, null, 100m, null));
                Assert.False(b2Submit.Success);
                Assert.Equal(403, b2Submit.StatusCode);
            }

            // Seed a cash collection for officer1 in B1 and fire two concurrent handover submissions
            await using (var db = new AppDbContext(opts, b1Ctx))
            {
                var colSvc = new CollectionService(db, b1Ctx);
                await colSvc.CollectAsync(new RecordCollectionRequest(fx.Loan1.Id, 500m, 0m, "Cash", today));
            }

            var t1 = Task.Run(async () =>
            {
                await using var db = new AppDbContext(opts, b1Ctx);
                var ops = new OperationsControlService(db, b1Ctx);
                return await ops.SubmitHandoverAsync(new SubmitCashHandoverRequest(fx.B1.Id, today, null, 500m, "Concurrent 1"));
            });
            var t2 = Task.Run(async () =>
            {
                await using var db = new AppDbContext(opts, b1Ctx);
                var ops = new OperationsControlService(db, b1Ctx);
                return await ops.SubmitHandoverAsync(new SubmitCashHandoverRequest(fx.B1.Id, today, null, 500m, "Concurrent 2"));
            });

            var results = await Task.WhenAll(t1, t2);
            Assert.Equal(1, results.Count(r => r.Success));
            Assert.Equal(1, results.Count(r => !r.Success && r.StatusCode == 409));
        }
        finally
        {
            await CleanupAsync(fx.ConnStr);
        }
    }

    [Fact]
    public async Task LoanLifecycle_ClosedDateLocks_CrossBranch_AndDuplicatePrevention()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

            var mgrCtx = new StubTenantContext { BranchId = fx.B1.Id, UserId = "mgr1", UserName = "manager1", UserRole = AppRoles.Manager };
            var officerCtx = new StubTenantContext { BranchId = fx.B1.Id, UserId = "off1", UserName = "officer1", UserRole = AppRoles.LoanOfficer };
            var b2MgrCtx = new StubTenantContext { BranchId = fx.B2.Id, UserId = "mgr2", UserName = "manager2", UserRole = AppRoles.Manager };

            // Submit write-off request on Loan1 while open
            Guid woId;
            await using (var db = new AppDbContext(opts, officerCtx))
            {
                var lc = new LoanLifecycleService(db, officerCtx);
                var woReq = await lc.SubmitWriteOffAsync(new SubmitWriteOffRequest(fx.Loan1.Id, "Irrecoverable", WriteOffDate: today));
                Assert.True(woReq.Succeeded, woReq.ErrorMessage);
                woId = woReq.RequestId!.Value;
            }

            // Close today via Cashier -> Manager
            var cashierCtx = new StubTenantContext { BranchId = fx.B1.Id, UserId = "cash1", UserName = "cashier1", UserRole = AppRoles.Cashier };
            Guid dayEndId;
            await using (var db = new AppDbContext(opts, cashierCtx))
            {
                var ops = new OperationsControlService(db, cashierCtx);
                var req = await ops.RequestDayEndCloseAsync(new RequestDayEndCloseRequest(fx.B1.Id, today, "Close"));
                Assert.True(req.Success, req.Message);
                dayEndId = req.Data!.Id;
            }
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var ops = new OperationsControlService(db, mgrCtx);
                var app = await ops.ApproveDayEndCloseAsync(dayEndId, new ApproveDayEndCloseRequest(true, "Closed"));
                Assert.True(app.Success, app.Message);
            }

            // 1. Write-off approval MUST be rejected on closed date
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var lc = new LoanLifecycleService(db, mgrCtx);
                var woBlocked = await lc.ReviewWriteOffAsync(woId, new ReviewLifecycleRequest(true, "Approve on closed"));
                Assert.False(woBlocked.Succeeded);
                Assert.Equal(400, woBlocked.StatusCode);
            }

            // 2. Cross-branch rejection (403)
            await using (var db = new AppDbContext(opts, b2MgrCtx))
            {
                var lc = new LoanLifecycleService(db, b2MgrCtx);
                var crossWo = await lc.ReviewWriteOffAsync(woId, new ReviewLifecycleRequest(true, "Cross"));
                Assert.False(crossWo.Succeeded);
                Assert.Equal(403, crossWo.StatusCode);

                var crossSet = await lc.SettleLoanAsync(new PostSettlementRequest(fx.Loan1.Id, PaymentMethod: "Cash", SettlementDate: today, Reason: "Cross"));
                Assert.False(crossSet.Succeeded);
                Assert.Equal(403, crossSet.StatusCode);
            }

            // 3. Reopen day, reject pending write-off, re-close day, verify SettleLoanAsync is rejected on closed date (400), then reopen & settle
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var ops = new OperationsControlService(db, mgrCtx);
                var reopen = await ops.ReopenDayEndCloseAsync(dayEndId, new ReopenDayEndCloseRequest("Reject write-off first"));
                Assert.True(reopen.Success, reopen.Message);

                var lc = new LoanLifecycleService(db, mgrCtx);
                var woRej = await lc.ReviewWriteOffAsync(woId, new ReviewLifecycleRequest(false, "Member will settle"));
                Assert.True(woRej.Succeeded, woRej.ErrorMessage);
            }
            await using (var db = new AppDbContext(opts, cashierCtx))
            {
                var req = await new OperationsControlService(db, cashierCtx).RequestDayEndCloseAsync(new RequestDayEndCloseRequest(fx.B1.Id, today, "Re-close"));
                Assert.True(req.Success, req.Message);
            }
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var ops = new OperationsControlService(db, mgrCtx);
                var app = await ops.ApproveDayEndCloseAsync(dayEndId, new ApproveDayEndCloseRequest(true, "Re-closed"));
                Assert.True(app.Success, app.Message);
            }
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var lc = new LoanLifecycleService(db, mgrCtx);
                var setBlocked = await lc.SettleLoanAsync(new PostSettlementRequest(fx.Loan1.Id, PaymentMethod: "Cash", SettlementDate: today, Reason: "Blocked"));
                Assert.False(setBlocked.Succeeded);
                Assert.Equal(400, setBlocked.StatusCode);
            }
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var ops = new OperationsControlService(db, mgrCtx);
                var reopen2 = await ops.ReopenDayEndCloseAsync(dayEndId, new ReopenDayEndCloseRequest("Reopen for settlement"));
                Assert.True(reopen2.Success, reopen2.Message);
            }
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var lc = new LoanLifecycleService(db, mgrCtx);
                var setOk = await lc.SettleLoanAsync(new PostSettlementRequest(fx.Loan1.Id, PaymentMethod: "Cash", SettlementDate: today, Reason: "Full settlement"));
                Assert.True(setOk.Succeeded, setOk.ErrorMessage);

                var dupSet = await lc.SettleLoanAsync(new PostSettlementRequest(fx.Loan1.Id, PaymentMethod: "Cash", SettlementDate: today, Reason: "Dup"));
                Assert.False(dupSet.Succeeded);
                Assert.Equal(400, dupSet.StatusCode);

                var dupWo = await lc.ReviewWriteOffAsync(woId, new ReviewLifecycleRequest(true, "Dup"));
                Assert.False(dupWo.Succeeded);
                Assert.Equal(409, dupWo.StatusCode);
            }
        }
        finally
        {
            await CleanupAsync(fx.ConnStr);
        }
    }

    [Fact]
    public async Task StrictCoa_MissingInactiveOrWrongCategory_BlocksOperations()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

            var officerCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "officer1", UserRole = AppRoles.LoanOfficer };
            var cashierCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "cashier1", UserRole = AppRoles.Cashier };
            var mgrCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "manager1", UserRole = AppRoles.Manager };

            Guid handoverId;
            await using (var db = new AppDbContext(opts, officerCtx))
            {
                await new CollectionService(db, officerCtx).CollectAsync(new RecordCollectionRequest(fx.Loan1.Id, 1000m, 0m, "Cash", today));
                var sub = await new OperationsControlService(db, officerCtx).SubmitHandoverAsync(new SubmitCashHandoverRequest(fx.B1.Id, today, null, 950m, "Short"));
                handoverId = sub.Data!.Id;
            }
            await using (var db = new AppDbContext(opts, cashierCtx))
            {
                await new OperationsControlService(db, cashierCtx).CashierReceiveHandoverAsync(handoverId, new CashierReceiveHandoverRequest(950m, "OK"));
            }
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                await new OperationsControlService(db, mgrCtx).ManagerApproveHandoverAsync(handoverId, new ManagerApproveHandoverRequest(true, "Approved variance"));
            }

            // 1. Missing CashGlAccountCode blocks Day-End Close & discrepancy JV
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var t = await db.Tenants.FirstAsync();
                t.CashGlAccountCode = null;
                await db.SaveChangesAsync();

                var ops = new OperationsControlService(db, mgrCtx);
                var dayEndFail = await ops.RequestDayEndCloseAsync(new RequestDayEndCloseRequest(fx.B1.Id, today, null));
                Assert.False(dayEndFail.Success);
                Assert.Equal(400, dayEndFail.StatusCode);

                var adjFail = await ops.ResolveDiscrepancyAsync(handoverId, new ResolveHandoverDiscrepancyRequest(true, null, "No cash COA"));
                Assert.False(adjFail.Success);
                Assert.Equal(400, adjFail.StatusCode);
            }

            // 2. Wrong category (Expense "5040" configured as CashGlAccountCode) blocks operation
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var t = await db.Tenants.FirstAsync();
                t.CashGlAccountCode = "5040";
                await db.SaveChangesAsync();

                var ops = new OperationsControlService(db, mgrCtx);
                var preview = await ops.GetDayEndPreviewAsync(fx.B1.Id, today);
                Assert.False(preview!.AllBlockingPassed);
            }

            // 3. Inactive Cash GL blocks operation; Missing CashShortageGlAccountCode blocks discrepancy JV
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var t = await db.Tenants.FirstAsync();
                t.CashGlAccountCode = "1010";
                t.CashShortageGlAccountCode = null;
                await db.SaveChangesAsync();

                var ops = new OperationsControlService(db, mgrCtx);
                var missingOffset = await ops.ResolveDiscrepancyAsync(handoverId, new ResolveHandoverDiscrepancyRequest(true, null, "Missing shortage"));
                Assert.False(missingOffset.Success);
                Assert.Equal(400, missingOffset.StatusCode);

                var c1010 = await db.ChartOfAccounts.FirstAsync(a => a.AccountCode == "1010");
                c1010.IsActive = false;
                t.CashShortageGlAccountCode = "5040";
                await db.SaveChangesAsync();

                var inactiveCash = await ops.ResolveDiscrepancyAsync(handoverId, new ResolveHandoverDiscrepancyRequest(true, null, "Inactive 1010"));
                Assert.False(inactiveCash.Success);
                Assert.Equal(400, inactiveCash.StatusCode);
            }
        }
        finally
        {
            await CleanupAsync(fx.ConnStr);
        }
    }

    [Fact]
    public async Task DayEndClose_DetectsUnbalancedTrialBalance_UnvoucheredCash_MissingPriorDay_AndUnauthorizedReopen()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

            var cashierCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "cashier1", UserRole = AppRoles.Cashier };
            var mgrCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "manager1", UserRole = AppRoles.Manager };

            // 1. Missing prior active day (seed a posted voucher 2 days ago without a Closed BranchDayEndClose) -> blocks
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                db.Vouchers.Add(new Voucher
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    BranchId = fx.B1.Id,
                    VoucherNo = "JV-2026-0099",
                    VoucherType = VoucherType.JV,
                    PostingDate = today.AddDays(-2),
                    Narration = "Unclosed prior day activity",
                    TotalDebit = 100m,
                    TotalCredit = 100m,
                    Status = VoucherStatus.Posted,
                    PostedBy = "admin",
                    Lines = new List<VoucherLine>
                    {
                        new() { TenantId = DbSeeder.DefaultTenantId, AccountId = fx.Acc1010.Id, Debit = 100m, Credit = 0m, Memo = "Dr" },
                        new() { TenantId = DbSeeder.DefaultTenantId, AccountId = fx.Acc1020.Id, Debit = 0m, Credit = 100m, Memo = "Cr" }
                    }
                });
                await db.SaveChangesAsync();

                var ops = new OperationsControlService(db, mgrCtx);
                var prev = await ops.GetDayEndPreviewAsync(fx.B1.Id, today);
                Assert.False(prev!.Checklist.First(c => c.Code == "NO_PRIOR_OPEN_DAY").Passed);

                // Close today.AddDays(-2) so prior days are clean
                db.BranchDayEndCloses.Add(new BranchDayEndClose
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    BranchId = fx.B1.Id,
                    BusinessDate = today.AddDays(-2),
                    Status = DayEndCloseStatus.Closed,
                    CloseVersion = 1
                });
                await db.SaveChangesAsync();
            }

            // 2. Unbalanced Trial Balance blocks close
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var badVoucher = new Voucher
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    BranchId = fx.B1.Id,
                    VoucherNo = "JV-2026-BAD1",
                    VoucherType = VoucherType.JV,
                    PostingDate = today.AddDays(-1),
                    Narration = "Corrupt unbalanced voucher",
                    TotalDebit = 100m,
                    TotalCredit = 100m,
                    Status = VoucherStatus.Posted,
                    PostedBy = "admin",
                    Lines = new List<VoucherLine>
                    {
                        new() { TenantId = DbSeeder.DefaultTenantId, AccountId = fx.Acc1010.Id, Debit = 100m, Credit = 0m, Memo = "Dr only" }
                    }
                };
                db.Vouchers.Add(badVoucher);
                await db.SaveChangesAsync();

                var ops = new OperationsControlService(db, mgrCtx);
                var prev = await ops.GetDayEndPreviewAsync(fx.B1.Id, today);
                Assert.False(prev!.Checklist.First(c => c.Code == "TRIAL_BALANCE_BALANCED").Passed);
                var blocked = await ops.RequestDayEndCloseAsync(new RequestDayEndCloseRequest(fx.B1.Id, today, null));
                Assert.False(blocked.Success);

                db.Vouchers.Remove(badVoucher);
                await db.SaveChangesAsync();
            }

            // 3. Un-vouchered Cash LoanCollection blocks CASH_GL_RECONCILED
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var orphanCol = new LoanCollection
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    BranchId = fx.B1.Id,
                    LoanId = fx.Loan1.Id,
                    MemberId = fx.Loan1.MemberId,
                    ReceiptNo = "ORPHAN-001",
                    CollectionDate = today,
                    PrincipalPaid = 100m,
                    TotalPaid = 100m,
                    PaymentMethod = "Cash",
                    Status = CollectionStatus.Posted,
                    CollectorName = "officer1",
                    CashierVerified = true
                };
                db.LoanCollections.Add(orphanCol);
                await db.SaveChangesAsync();

                var ops = new OperationsControlService(db, mgrCtx);
                var prev = await ops.GetDayEndPreviewAsync(fx.B1.Id, today);
                Assert.False(prev!.Checklist.First(c => c.Code == "CASH_GL_RECONCILED").Passed);

                db.LoanCollections.Remove(orphanCol);
                await db.SaveChangesAsync();
            }

            // 4. Close cleanly, verify unauthorized Cashier reopen is 403, and Manager reopen preserves History
            Guid dayEndId;
            await using (var db = new AppDbContext(opts, cashierCtx))
            {
                var req = await new OperationsControlService(db, cashierCtx).RequestDayEndCloseAsync(new RequestDayEndCloseRequest(fx.B1.Id, today, "Close"));
                Assert.True(req.Success, req.Message);
                dayEndId = req.Data!.Id;
            }
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var app = await new OperationsControlService(db, mgrCtx).ApproveDayEndCloseAsync(dayEndId, new ApproveDayEndCloseRequest(true, "Approved"));
                Assert.True(app.Success);
            }
            await using (var db = new AppDbContext(opts, cashierCtx))
            {
                var unauth = await new OperationsControlService(db, cashierCtx).ReopenDayEndCloseAsync(dayEndId, new ReopenDayEndCloseRequest("Attempt"));
                Assert.False(unauth.Success);
                Assert.Equal(403, unauth.StatusCode);
            }
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var reopen = await new OperationsControlService(db, mgrCtx).ReopenDayEndCloseAsync(dayEndId, new ReopenDayEndCloseRequest("Authorized reopen"));
                Assert.True(reopen.Success);
                Assert.Equal(3, reopen.Data!.History.Count);
            }
        }
        finally
        {
            await CleanupAsync(fx.ConnStr);
        }
    }

    [Fact]
    public async Task CashHandover_ReversalBeforeAndAfterSubmission_ConcurrentCashierReceive_AndCrossCustodian()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

            var officerCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "officer1", UserRole = AppRoles.LoanOfficer };
            var cashier1Ctx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "cashier1", UserRole = AppRoles.Cashier };
            var cashier2Ctx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "cashier2", UserRole = AppRoles.Cashier };
            var mgrCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "manager1", UserRole = AppRoles.Manager };

            // 1. Collect 600 (kept) + Collect 400 (reversed newest-first before handover)
            Guid colToReverseAfter;
            Guid colToReverseBefore;
            await using (var db = new AppDbContext(opts, officerCtx))
            {
                var colSvc = new CollectionService(db, officerCtx);
                var c1 = await colSvc.CollectAsync(new RecordCollectionRequest(fx.Loan1.Id, 600m, 0m, "Cash", today));
                var c2 = await colSvc.CollectAsync(new RecordCollectionRequest(fx.Loan1.Id, 400m, 0m, "Cash", today));
                colToReverseAfter = c1.CollectionId!.Value;
                colToReverseBefore = c2.CollectionId!.Value;
            }
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var rev1 = await new CollectionService(db, mgrCtx).ReverseAsync(colToReverseBefore, new ReverseCollectionRequest("Wrong entry"));
                Assert.True(rev1.Succeeded, rev1.ErrorMessage);
            }

            // 2. Officer2 cannot claim/submit Officer1's handover; Officer1 expected = 600
            Guid handoverId;
            await using (var db = new AppDbContext(opts, officerCtx))
            {
                var ops = new OperationsControlService(db, officerCtx);
                var crossSubmit = await ops.SubmitHandoverAsync(new SubmitCashHandoverRequest(fx.B1.Id, today, "officer2", 600m, null));
                Assert.False(crossSubmit.Success);
                Assert.Equal(403, crossSubmit.StatusCode);

                var exp = await ops.GetExpectedHandoverBreakdownAsync(fx.B1.Id, today);
                Assert.Equal(600m, exp!.ExpectedCashAmount);

                var sub = await ops.SubmitHandoverAsync(new SubmitCashHandoverRequest(fx.B1.Id, today, null, 600m, "Submitted 600"));
                Assert.True(sub.Success, sub.Message);
                handoverId = sub.Data!.Id;
            }

            // 3. Reversal AFTER handover submission flags DiscrepancyStatus = PendingReview without mutating ExpectedCashAmount
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var rev2 = await new CollectionService(db, mgrCtx).ReverseAsync(colToReverseAfter, new ReverseCollectionRequest("Post-handover reversal"));
                Assert.True(rev2.Succeeded, rev2.ErrorMessage);

                var h = await new OperationsControlService(db, mgrCtx).GetHandoverByIdAsync(handoverId);
                Assert.Equal(600m, h!.ExpectedCashAmount);
                Assert.Equal(DiscrepancyResolutionStatus.PendingReview, h.DiscrepancyStatus);
                Assert.Contains(h.History, x => x.Action == "Post-Handover Reversal Flagged");
            }

            // 4. Concurrent Cashier receive -> only 1 succeeds, other gets 409
            var t1 = Task.Run(async () =>
            {
                await using var db = new AppDbContext(opts, cashier1Ctx);
                return await new OperationsControlService(db, cashier1Ctx).CashierReceiveHandoverAsync(handoverId, new CashierReceiveHandoverRequest(600m, "C1"));
            });
            var t2 = Task.Run(async () =>
            {
                await using var db = new AppDbContext(opts, cashier2Ctx);
                return await new OperationsControlService(db, cashier2Ctx).CashierReceiveHandoverAsync(handoverId, new CashierReceiveHandoverRequest(600m, "C2"));
            });
            var recResults = await Task.WhenAll(t1, t2);
            Assert.Equal(1, recResults.Count(r => r.Success));
            Assert.Equal(1, recResults.Count(r => !r.Success && r.StatusCode == 409));
        }
        finally
        {
            await CleanupAsync(fx.ConnStr);
        }
    }

    [Fact]
    public async Task Concurrency_PostingVsDayEndClose_SimultaneousPostings_AndSimultaneousCloses_SerializeCleanly()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

            var cashierCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "cashier1", UserRole = AppRoles.Cashier };
            var mgrCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "manager1", UserRole = AppRoles.Manager };

            // 1. Two simultaneous RequestDayEndCloseAsync when no row exists yet -> 1 succeeds, 1 gets 409
            var req1 = Task.Run(async () =>
            {
                await using var db = new AppDbContext(opts, cashierCtx);
                return await new OperationsControlService(db, cashierCtx).RequestDayEndCloseAsync(new RequestDayEndCloseRequest(fx.B1.Id, today, "R1"));
            });
            var req2 = Task.Run(async () =>
            {
                await using var db = new AppDbContext(opts, cashierCtx);
                return await new OperationsControlService(db, cashierCtx).RequestDayEndCloseAsync(new RequestDayEndCloseRequest(fx.B1.Id, today, "R2"));
            });
            var reqResults = await Task.WhenAll(req1, req2);
            Assert.Equal(1, reqResults.Count(r => r.Success));
            Assert.Equal(1, reqResults.Count(r => !r.Success && r.StatusCode == 409));

            var dayEndId = reqResults.First(r => r.Success).Data!.Id;

            // 2. Concurrent ApproveDayEndCloseAsync vs PostVoucherAsync -> serialized by sp_getapplock; never commits after Close
            var appTask = Task.Run(async () =>
            {
                await using var db = new AppDbContext(opts, mgrCtx);
                return await new OperationsControlService(db, mgrCtx).ApproveDayEndCloseAsync(dayEndId, new ApproveDayEndCloseRequest(true, "Close"));
            });
            var postTask = Task.Run(async () =>
            {
                await using var db = new AppDbContext(opts, mgrCtx);
                return await new AccountingService(db, mgrCtx).PostVoucherAsync(new CreateVoucherRequest(
                    fx.B1.Id,
                    VoucherType.JV,
                    today,
                    "Concurrent JV",
                    null,
                    new List<VoucherLineInput>
                    {
                        new(fx.Acc1010.Id, 100m, 0m, "Dr"),
                        new(fx.Acc1020.Id, 0m, 100m, "Cr")
                    }));
            });

            await Task.WhenAll(appTask, postTask);
            var appOutcome = await appTask;
            var postOutcome = await postTask;
            Assert.True(appOutcome.Success);
            // Whether postTask ran before or after appTask, if postTask ran after close it MUST be rejected (400),
            // and if it ran before close it committed BEFORE DayEndClose read & closed the day!
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var closedRow = await db.BranchDayEndCloses.AsNoTracking().FirstAsync(d => d.Id == dayEndId);
                var jvCommitted = await db.Vouchers.AsNoTracking().AnyAsync(v => v.Narration == "Concurrent JV");
                if (postOutcome.Success)
                {
                    Assert.True(jvCommitted);
                    Assert.Equal(50100m, closedRow.CashClosingBalance); // DayEnd saw the committed JV!
                }
                else
                {
                    Assert.False(jvCommitted);
                    Assert.Equal(400, postOutcome.StatusCode);
                }
            }

            // 3. Reopen and fire two simultaneous journal postings on the same branch/date -> both serialize & succeed cleanly
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                await new OperationsControlService(db, mgrCtx).ReopenDayEndCloseAsync(dayEndId, new ReopenDayEndCloseRequest("Reopen for concurrent test"));
            }

            var jv1 = Task.Run(async () =>
            {
                await using var db = new AppDbContext(opts, mgrCtx);
                return await new AccountingService(db, mgrCtx).PostVoucherAsync(new CreateVoucherRequest(
                    fx.B1.Id, VoucherType.JV, today, "Concurrent Open JV 1", null,
                    new List<VoucherLineInput> { new(fx.Acc1010.Id, 250m, 0m, "Dr"), new(fx.Acc1020.Id, 0m, 250m, "Cr") }));
            });
            var jv2 = Task.Run(async () =>
            {
                await using var db = new AppDbContext(opts, mgrCtx);
                return await new AccountingService(db, mgrCtx).PostVoucherAsync(new CreateVoucherRequest(
                    fx.B1.Id, VoucherType.JV, today, "Concurrent Open JV 2", null,
                    new List<VoucherLineInput> { new(fx.Acc1010.Id, 350m, 0m, "Dr"), new(fx.Acc1020.Id, 0m, 350m, "Cr") }));
            });
            var jvResults = await Task.WhenAll(jv1, jv2);
            Assert.All(jvResults, r => Assert.True(r.Success, r.Error));
        }
        finally
        {
            await CleanupAsync(fx.ConnStr);
        }
    }

    [Fact]
    public async Task Concurrency_DeterministicTwoConnectionOrdering_PostingWins_And_DayEndWins()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

            var cashierCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "cashier1", UserRole = AppRoles.Cashier };
            var mgrCtx = new StubTenantContext { BranchId = fx.B1.Id, UserName = "manager1", UserRole = AppRoles.Manager };

            Guid dayEndId;
            await using (var db = new AppDbContext(opts, cashierCtx))
            {
                var req = await new OperationsControlService(db, cashierCtx).RequestDayEndCloseAsync(new RequestDayEndCloseRequest(fx.B1.Id, today, "Close"));
                Assert.True(req.Success, req.Message);
                dayEndId = req.Data!.Id;
            }

            // SCENARIO 1: Posting acquires lock first -> Day-End Close waits -> Posting commits -> Day-End Close validates new total (50,150)
            await using (var dbA = new AppDbContext(opts, mgrCtx))
            {
                await using var txA = await dbA.Database.BeginTransactionAsync();
                var postRes = await new AccountingService(dbA, mgrCtx).PostVoucherAsync(new CreateVoucherRequest(
                    fx.B1.Id, VoucherType.JV, today, "Scenario 1 Posting Wins", null,
                    new List<VoucherLineInput> { new(fx.Acc1010.Id, 150m, 0m, "Dr"), new(fx.Acc1020.Id, 0m, 150m, "Cr") }));
                Assert.True(postRes.Success, postRes.Error);

                var closeTask = Task.Run(async () =>
                {
                    await using var dbB = new AppDbContext(opts, mgrCtx);
                    return await new OperationsControlService(dbB, mgrCtx).ApproveDayEndCloseAsync(dayEndId, new ApproveDayEndCloseRequest(true, "Close after posting"));
                });

                // Close MUST block while txA holds the exclusive business-date lock
                var finishedEarly = await Task.WhenAny(closeTask, Task.Delay(350)) == closeTask;
                Assert.False(finishedEarly, "Day-End Close should wait while Posting holds the business-date lock.");

                await txA.CommitAsync();
                var closeRes = await closeTask;
                Assert.True(closeRes.Success, closeRes.Message);
                Assert.Equal(50150m, closeRes.Data!.CashClosingBalance);
            }

            // Reopen for Scenario 2
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var reopen = await new OperationsControlService(db, mgrCtx).ReopenDayEndCloseAsync(dayEndId, new ReopenDayEndCloseRequest("Reopen for Scenario 2"));
                Assert.True(reopen.Success, reopen.Message);
            }
            await using (var db = new AppDbContext(opts, cashierCtx))
            {
                var req = await new OperationsControlService(db, cashierCtx).RequestDayEndCloseAsync(new RequestDayEndCloseRequest(fx.B1.Id, today, "Close again"));
                Assert.True(req.Success, req.Message);
            }

            // SCENARIO 2: Day-End Close acquires lock first -> Posting waits -> Close commits -> Posting is rejected (400)
            await using (var dbA = new AppDbContext(opts, mgrCtx))
            {
                await using var txA = await dbA.Database.BeginTransactionAsync();
                var closeRes = await new OperationsControlService(dbA, mgrCtx).ApproveDayEndCloseAsync(dayEndId, new ApproveDayEndCloseRequest(true, "Scenario 2 Day-End Wins"));
                Assert.True(closeRes.Success, closeRes.Message);

                var postTask = Task.Run(async () =>
                {
                    await using var dbB = new AppDbContext(opts, mgrCtx);
                    return await new AccountingService(dbB, mgrCtx).PostVoucherAsync(new CreateVoucherRequest(
                        fx.B1.Id, VoucherType.JV, today, "Scenario 2 Should Fail", null,
                        new List<VoucherLineInput> { new(fx.Acc1010.Id, 200m, 0m, "Dr"), new(fx.Acc1020.Id, 0m, 200m, "Cr") }));
                });

                // Posting MUST block while txA holds the exclusive business-date lock
                var postFinishedEarly = await Task.WhenAny(postTask, Task.Delay(350)) == postTask;
                Assert.False(postFinishedEarly, "Posting should wait while Day-End Close holds the business-date lock.");

                await txA.CommitAsync();
                var postRes = await postTask;
                Assert.False(postRes.Success);
                Assert.Equal(400, postRes.StatusCode);
            }
        }
        finally
        {
            await CleanupAsync(fx.ConnStr);
        }
    }
}
