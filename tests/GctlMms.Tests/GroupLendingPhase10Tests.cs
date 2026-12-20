using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GctlMms.Tests;

public class GroupLendingPhase10Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "maker-user";
        public string? UserName { get; set; } = "maker";
        public string? UserRole { get; set; } = AppRoles.LoanOfficer;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed record TestFixture(
        string ConnStr,
        Branch B1,
        Branch B2,
        LoanProduct Product,
        Member M1,
        Member M2,
        Member M3,
        Member M4OtherBranch,
        Member M5Unverified);

    private static async Task<TestFixture> CreateIsolatedLocalDbAsync()
    {
        var dbName = $"GctlMmsDb_GrpTest_{Guid.NewGuid():N}";
        var isoConn = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;";
        var ctx = new StubTenantContext { UserRole = AppRoles.Admin };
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

        db.ChartOfAccounts.AddRange(
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", NameBn = "নগদ", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1020", NameEn = "Cash at Bank", NameBn = "ব্যাংক", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1030", NameEn = "Loan Portfolio", NameBn = "ঋণ পোর্টফোলিও", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4010", NameEn = "Interest Income", NameBn = "সুদ আয়", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4020", NameEn = "Processing Fee Income", NameBn = "প্রসেসিং ফি আয়", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true },
            new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "4030", NameEn = "Penalty Income", NameBn = "জরিমানা আয়", Category = AccountCategory.Income, IsSystemAccount = true, IsActive = true }
        );

        var product = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = "LP-GRP",
            NameEn = "Group Microcredit",
            NameBn = "দলগত ক্ষুদ্রঋণ",
            MinAmount = 5000m,
            MaxAmount = 50000m,
            DefaultInterestRate = 20m,
            DefaultInterestMethod = InterestMethod.Declining,
            DefaultRepaymentMethod = RepaymentMethod.Emi,
            DefaultFrequency = InstallmentFrequency.Weekly,
            DefaultInstallments = 10,
            ProcessingFeePercent = 1m,
            InsurancePercent = 0m,
            IsActive = true,
            IsGroupLoanEligible = true,
            MinGroupSize = 2,
            GroupMaxAmount = 200000m,
            RequireGroupGuarantee = true,
            MinSavingsPercent = 0m
        };
        db.LoanProducts.Add(product);

        Member Mk(Branch br, string code, string name, KycVerificationStatus kyc = KycVerificationStatus.Verified, MemberStatus st = MemberStatus.Active) => new()
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = br.Id,
            MemberCode = code,
            FullName = name,
            FatherOrSpouseName = "Parent",
            DateOfBirth = new DateOnly(1992, 1, 1),
            Occupation = "Trade",
            MonthlyIncome = 25000m,
            Phone = "01711000000",
            PresentAddress = "Dhaka",
            PermanentAddress = "Dhaka",
            NidNumber = code.Replace("-", "") + "99",
            NidVerified = kyc == KycVerificationStatus.Verified,
            VerificationStatus = kyc,
            Status = st
        };

        var m1 = Mk(b1, "MEM-001", "Rahima Begum");
        var m2 = Mk(b1, "MEM-002", "Karima Khatun");
        var m3 = Mk(b1, "MEM-003", "Salma Akter");
        var m4 = Mk(b2, "MEM-004", "Chattogram Member");
        var m5 = Mk(b1, "MEM-005", "Unverified Member", KycVerificationStatus.Pending);
        db.Members.AddRange(m1, m2, m3, m4, m5);

        await db.SaveChangesAsync();
        return new TestFixture(isoConn, b1, b2, product, m1, m2, m3, m4, m5);
    }

    private static async Task DropLocalDbAsync(string isoConn)
    {
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, new StubTenantContext());
            await db.Database.EnsureDeletedAsync();
        }
        catch { /* ignore cleanup errors */ }
    }

    private static GroupLendingService CreateService(AppDbContext db, ITenantContext tenant)
    {
        var disb = new LoanDisbursementService(db, tenant);
        var col = new CollectionService(db, tenant);
        return new GroupLendingService(db, tenant, disb, col);
    }

    [Fact]
    public async Task Samity_DuplicateActiveMembership_And_MakerCheckerVerification_AreEnforced()
    {
        var fx = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;
            var makerCtx = new StubTenantContext { UserId = "maker-1", UserName = "maker1", UserRole = AppRoles.LoanOfficer, BranchId = fx.B1.Id };

            await using var dbMaker = new AppDbContext(opts, makerCtx);
            var svcMaker = CreateService(dbMaker, makerCtx);

            var createRes = await svcMaker.SaveSamityAsync(new SaveSamityRequest(
                null, "Padma Samity", "Dhaka Center", fx.B1.Id, fx.M1.Id, fx.M2.Id,
                "FO Karim", "Sunday", "10:00", "Ward 4", new DateOnly(2026, 12, 1), 2, 10, "Active",
                new List<Guid> { fx.M1.Id, fx.M2.Id }));
            Assert.True(createRes.Succeeded);
            var samityId = createRes.Samity!.Id;

            // Duplicate active membership in a second samity must fail with 409
            var dupRes = await svcMaker.SaveSamityAsync(new SaveSamityRequest(
                null, "Meghna Samity", "Dhaka Center", fx.B1.Id, fx.M1.Id, null,
                "FO Karim", "Monday", "10:00", "Ward 5", new DateOnly(2026, 12, 1), 2, 10, "Active",
                new List<Guid> { fx.M1.Id, fx.M3.Id }));
            Assert.False(dupRes.Succeeded);
            Assert.Equal(409, dupRes.StatusCode);

            // Maker cannot verify own samity
            var selfVerify = await svcMaker.VerifySamityAsync(samityId, new VerifySamityRequest(true, "Self"));
            Assert.False(selfVerify.Succeeded);
            Assert.Equal(403, selfVerify.StatusCode);

            // Checker in same branch verifies
            var checkerCtx = new StubTenantContext { UserId = "checker-1", UserName = "checker1", UserRole = AppRoles.Manager, BranchId = fx.B1.Id };
            await using var dbChecker = new AppDbContext(opts, checkerCtx);
            var svcChecker = CreateService(dbChecker, checkerCtx);
            var verifyOk = await svcChecker.VerifySamityAsync(samityId, new VerifySamityRequest(true, "Verified OK"));
            Assert.True(verifyOk.Succeeded);
            Assert.Equal("Verified", verifyOk.Samity!.VerificationStatus);

            // Enroll M3, then withdraw M3, then re-enroll in another samity
            var enroll = await svcChecker.EnrollMemberAsync(samityId, new EnrollSamityMemberRequest(fx.M3.Id));
            Assert.True(enroll.Succeeded);
            var withdraw = await svcChecker.WithdrawMemberAsync(samityId, new WithdrawSamityMemberRequest(fx.M3.Id, "Moved group"));
            Assert.True(withdraw.Succeeded);
            Assert.Contains(withdraw.Samity!.Members, m => m.MemberId == fx.M3.Id && !m.IsActive && m.WithdrawalReason == "Moved group");
        }
        finally
        {
            await DropLocalDbAsync(fx.ConnStr);
        }
    }

    [Fact]
    public async Task GroupLoan_EndToEnd_Approval_Disbursement_Collection_Reversal_And_Accounting()
    {
        var fx = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;
            var makerCtx = new StubTenantContext { UserId = "fo-1", UserName = "fo1", UserRole = AppRoles.LoanOfficer, BranchId = fx.B1.Id };
            var mgrCtx = new StubTenantContext { UserId = "mgr-1", UserName = "mgr1", UserRole = AppRoles.Manager, BranchId = fx.B1.Id };

            Guid samityId;
            await using (var db = new AppDbContext(opts, makerCtx))
            {
                var svc = CreateService(db, makerCtx);
                var s = await svc.SaveSamityAsync(new SaveSamityRequest(
                    null, "Surma Samity", "Center A", fx.B1.Id, fx.M1.Id, fx.M2.Id,
                    "FO Rahim", "Sunday", "10:00", "Hall", new DateOnly(2026, 12, 1), 2, 20, "Active",
                    new List<Guid> { fx.M1.Id, fx.M2.Id }));
                Assert.True(s.Succeeded);
                samityId = s.Samity!.Id;
            }

            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var svc = CreateService(db, mgrCtx);
                var v = await svc.VerifySamityAsync(samityId, new VerifySamityRequest(true, "Verified"));
                Assert.True(v.Succeeded);
            }

            // Reconcile mismatch must fail
            await using (var db = new AppDbContext(opts, makerCtx))
            {
                var svc = CreateService(db, makerCtx);
                var badSum = await svc.SaveGroupLoanApplicationAsync(new SaveGroupLoanApplicationRequest(
                    null, samityId, fx.Product.Id, "Trade", 25000m, 20m, InterestMethod.Declining,
                    RepaymentMethod.Emi, InstallmentFrequency.Weekly, 10, new DateOnly(2026, 12, 10),
                    0, HolidayAdjustmentRule.NextBusinessDay, "clamp", true,
                    new List<GroupMemberLoanInput>
                    {
                        new(fx.M1.Id, 10000m),
                        new(fx.M2.Id, 10000m)
                    }));
                Assert.False(badSum.Succeeded);
                Assert.Equal(400, badSum.StatusCode);
            }

            // Submit valid group loan (10,000 + 15,000 = 25,000)
            Guid appId;
            await using (var db = new AppDbContext(opts, makerCtx))
            {
                var svc = CreateService(db, makerCtx);
                var appRes = await svc.SaveGroupLoanApplicationAsync(new SaveGroupLoanApplicationRequest(
                    null, samityId, fx.Product.Id, "Micro-trade", 25000m, 20m, InterestMethod.Declining,
                    RepaymentMethod.Emi, InstallmentFrequency.Weekly, 10, new DateOnly(2026, 12, 10),
                    0, HolidayAdjustmentRule.NextBusinessDay, "clamp", true,
                    new List<GroupMemberLoanInput>
                    {
                        new(fx.M1.Id, 10000m),
                        new(fx.M2.Id, 15000m)
                    }));
                Assert.True(appRes.Succeeded);
                appId = appRes.Application!.Id;

                // Maker cannot verify/approve own application
                var selfRev = await svc.ReviewGroupLoanAsync(appId, new ReviewGroupLoanRequest("Verify", "Self"));
                Assert.False(selfRev.Succeeded);
                Assert.Equal(403, selfRev.StatusCode);
            }

            // Manager verifies, approves, and disburses
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var svc = CreateService(db, mgrCtx);
                var r1 = await svc.ReviewGroupLoanAsync(appId, new ReviewGroupLoanRequest("Verify", "Checked"));
                Assert.True(r1.Succeeded);
                var r2 = await svc.ReviewGroupLoanAsync(appId, new ReviewGroupLoanRequest("Approve", "Approved"));
                Assert.True(r2.Succeeded);
                Assert.Equal(25000m, r2.Application!.ApprovedAmount);
                Assert.All(r2.Application.Allocations, a => Assert.NotNull(a.LoanId));

                var disb = await svc.DisburseGroupLoanAsync(appId, new DisburseGroupLoanRequest("Cash", new DateOnly(2026, 12, 5), "GRP-REF-1", "Disbursed"));
                Assert.True(disb.Succeeded);
                Assert.Equal("Disbursed", disb.Application!.Status);

                // Duplicate disbursement prevented
                var dupDisb = await svc.DisburseGroupLoanAsync(appId, new DisburseGroupLoanRequest("Cash", new DateOnly(2026, 12, 5), "GRP-REF-2", "Dup"));
                Assert.False(dupDisb.Succeeded);
                Assert.Equal(409, dupDisb.StatusCode);

                // Verify each member has 10 schedule items and vouchers balance
                var memberLoans = await db.Loans.Include(l => l.ScheduleItems).Where(l => l.GroupLoanApplicationId == appId).ToListAsync();
                Assert.Equal(2, memberLoans.Count);
                Assert.All(memberLoans, l => Assert.Equal(10, l.ScheduleItems.Count));

                var vouchers = await db.Vouchers.Include(v => v.Lines).Where(v => v.Status == VoucherStatus.Posted).ToListAsync();
                Assert.Equal(2, vouchers.Count);
                Assert.All(vouchers, v => Assert.Equal(v.Lines.Sum(x => x.Debit), v.Lines.Sum(x => x.Credit)));

                // Group Meeting Collection (partial on M1, full on M2)
                var sheet = await svc.GetGroupCollectionSheetAsync(samityId, new DateOnly(2026, 12, 10));
                Assert.NotNull(sheet);
                Assert.Equal(2, sheet!.Rows.Count);

                var colRes = await svc.CollectGroupMeetingAsync(new CollectGroupMeetingRequest(
                    samityId, new DateOnly(2026, 12, 10), "Cash", "COL-GRP-1", "Meeting 1",
                    new List<GroupMemberCollectionInput>
                    {
                        new(sheet.Rows[0].LoanId, 500m),
                        new(sheet.Rows[1].LoanId, sheet.Rows[1].ScheduledDue)
                    }));
                Assert.True(colRes.Succeeded);
                Assert.Equal(2, colRes.Receipts!.Count);

                // Reverse first receipt via CollectionService
                var colSvc = new CollectionService(db, mgrCtx);
                var revRes = await colSvc.ReverseAsync(colRes.Receipts[0].CollectionId, new ReverseCollectionRequest("Test reversal"));
                Assert.True(revRes.Succeeded);

                // Performance summary check
                var perf = await svc.GetPerformanceSummaryAsync();
                Assert.Equal(1, perf.ActiveGroups);
                Assert.Equal(25000m, perf.TotalDisbursed);
            }
        }
        finally
        {
            await DropLocalDbAsync(fx.ConnStr);
        }
    }

    [Fact]
    public async Task BranchIsolation_And_IneligibleMember_AreRejected()
    {
        var fx = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;
            var br1Ctx = new StubTenantContext { UserId = "u1", UserName = "u1", UserRole = AppRoles.Manager, BranchId = fx.B1.Id };
            var br2Ctx = new StubTenantContext { UserId = "u2", UserName = "u2", UserRole = AppRoles.Manager, BranchId = fx.B2.Id };

            Guid samityId;
            await using (var db = new AppDbContext(opts, br1Ctx))
            {
                var svc = CreateService(db, br1Ctx);
                // Cannot enroll member from Branch 2 into Branch 1 samity
                var crossMember = await svc.SaveSamityAsync(new SaveSamityRequest(
                    null, "Bad Samity", "Center", fx.B1.Id, fx.M1.Id, null,
                    "FO", "Sunday", "10:00", "Loc", new DateOnly(2026, 12, 1), 2, 10, "Active",
                    new List<Guid> { fx.M1.Id, fx.M4OtherBranch.Id }));
                Assert.False(crossMember.Succeeded);
                Assert.Equal(400, crossMember.StatusCode);

                // Create samity with M1 and unverified M5
                var s = await svc.SaveSamityAsync(new SaveSamityRequest(
                    null, "Dhaka Samity", "Center", fx.B1.Id, fx.M1.Id, null,
                    "FO", "Sunday", "10:00", "Loc", new DateOnly(2026, 12, 1), 2, 10, "Active",
                    new List<Guid> { fx.M1.Id, fx.M5Unverified.Id }));
                Assert.True(s.Succeeded);
                Assert.False(s.Samity!.Checklist.IsReadyForVerification);
                samityId = s.Samity.Id;
            }

            // Branch 2 user cannot access or verify Branch 1 samity
            await using (var db2 = new AppDbContext(opts, br2Ctx))
            {
                var svc2 = CreateService(db2, br2Ctx);
                Assert.Null(await svc2.GetSamityByIdAsync(samityId));
                var crossVerify = await svc2.VerifySamityAsync(samityId, new VerifySamityRequest(true, "Cross branch"));
                Assert.False(crossVerify.Succeeded);
                Assert.Equal(403, crossVerify.StatusCode);
            }
        }
        finally
        {
            await DropLocalDbAsync(fx.ConnStr);
        }
    }
}
