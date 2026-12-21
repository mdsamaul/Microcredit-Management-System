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
        var acc5040 = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "5040", NameEn = "Cash Shortage Expense", NameBn = "নগদ ঘাটতি", Category = AccountCategory.Expense, IsActive = true };
        db.ChartOfAccounts.AddRange(acc1010, acc1020, acc1030, acc2010, acc4010, acc4030, acc5040);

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
            DisbursedDate = today.AddDays(-10),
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

                // Fail-closed: missing or invalid offset account code must return 400
                var fail1 = await ops.ResolveDiscrepancyAsync(handoverId, new ResolveHandoverDiscrepancyRequest(true, null, "Shortage"));
                Assert.False(fail1.Success);
                Assert.Equal(400, fail1.StatusCode);

                var fail2 = await ops.ResolveDiscrepancyAsync(handoverId, new ResolveHandoverDiscrepancyRequest(true, "9999", "Shortage"));
                Assert.False(fail2.Success);
                Assert.Equal(400, fail2.StatusCode);

                // Valid active offset GL 5040 posts a balanced JV
                var ok = await ops.ResolveDiscrepancyAsync(handoverId, new ResolveHandoverDiscrepancyRequest(true, "5040", "Booked to Cash Shortage 5040"));
                Assert.True(ok.Success, ok.Message);
                Assert.Equal(DiscrepancyResolutionStatus.AdjustedViaVoucher, ok.Data!.DiscrepancyStatus);
                Assert.NotNull(ok.Data.AdjustmentVoucherId);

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
}
