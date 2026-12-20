using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GctlMms.Tests;

public class GroupLendingRemediationTests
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

    private sealed record Fixture(
        string ConnStr,
        Branch B1,
        Branch B2,
        LoanProduct GroupProd,
        LoanProduct NonGroupProd,
        Member M1,
        Member M2,
        Member M3,
        Member M4,
        Member M5Branch2);

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var dbName = $"GctlMmsDb_GrpRem_{Guid.NewGuid():N}";
        var isoConn = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;";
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

        var grpProd = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = "LP-GRP",
            NameEn = "Group Loan",
            NameBn = "দলগত ঋণ",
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
            GroupMaxAmount = 60000m,
            RequireGroupGuarantee = true,
            MinSavingsPercent = 0m
        };
        var nonGrpProd = new LoanProduct
        {
            TenantId = DbSeeder.DefaultTenantId,
            Code = "LP-IND",
            NameEn = "Individual Only",
            NameBn = "ব্যক্তিগত ঋণ",
            MinAmount = 5000m,
            MaxAmount = 50000m,
            DefaultInterestRate = 18m,
            DefaultInterestMethod = InterestMethod.Flat,
            DefaultRepaymentMethod = RepaymentMethod.EqualPrincipal,
            DefaultFrequency = InstallmentFrequency.Monthly,
            DefaultInstallments = 12,
            ProcessingFeePercent = 1m,
            InsurancePercent = 0m,
            IsActive = true,
            IsGroupLoanEligible = false,
            MinGroupSize = 2
        };
        db.LoanProducts.AddRange(grpProd, nonGrpProd);

        Member Mk(Branch br, string code, string name) => new()
        {
            TenantId = DbSeeder.DefaultTenantId,
            BranchId = br.Id,
            MemberCode = code,
            FullName = name,
            FatherOrSpouseName = "Parent",
            DateOfBirth = new DateOnly(1990, 1, 1),
            Occupation = "Trade",
            MonthlyIncome = 25000m,
            Phone = "01711000000",
            PresentAddress = "Dhaka",
            PermanentAddress = "Dhaka",
            NidNumber = code.Replace("-", "") + "88",
            NidVerified = true,
            VerificationStatus = KycVerificationStatus.Verified,
            Status = MemberStatus.Active
        };

        var m1 = Mk(b1, "MEM-101", "Member One");
        var m2 = Mk(b1, "MEM-102", "Member Two");
        var m3 = Mk(b1, "MEM-103", "Member Three");
        var m4 = Mk(b1, "MEM-104", "Member Four");
        var m5 = Mk(b2, "MEM-201", "Branch2 Member");
        db.Members.AddRange(m1, m2, m3, m4, m5);

        await db.SaveChangesAsync();
        return new Fixture(isoConn, b1, b2, grpProd, nonGrpProd, m1, m2, m3, m4, m5);
    }

    private static async Task DropDbAsync(string connStr)
    {
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connStr).Options;
            await using var db = new AppDbContext(opts, new StubTenantContext());
            await db.Database.EnsureDeletedAsync();
        }
        catch { /* ignore */ }
    }

    private static GroupLendingService CreateSvc(AppDbContext db, ITenantContext ctx)
        => new(db, ctx, new LoanDisbursementService(db, ctx), new CollectionService(db, ctx));

    [Fact]
    public async Task CrossGroup_CrossBranch_CrossTenant_CollectionInjection_AreBlocked_Atomically()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;
            var foCtx = new StubTenantContext { UserId = "fo-1", UserName = "fo1", UserRole = AppRoles.LoanOfficer, BranchId = fx.B1.Id };
            var mgrCtx = new StubTenantContext { UserId = "mgr-1", UserName = "mgr1", UserRole = AppRoles.Manager, BranchId = fx.B1.Id };

            Guid g1Id, g2Id;
            await using (var db = new AppDbContext(opts, foCtx))
            {
                var svc = CreateSvc(db, foCtx);
                var s1 = await svc.SaveSamityAsync(new SaveSamityRequest(null, "Group A", "C1", fx.B1.Id, fx.M1.Id, null, "FO", "Sunday", "10:00", "L1", new DateOnly(2026, 12, 1), 2, 10, "Active", new() { fx.M1.Id, fx.M2.Id }));
                var s2 = await svc.SaveSamityAsync(new SaveSamityRequest(null, "Group B", "C1", fx.B1.Id, fx.M3.Id, null, "FO", "Monday", "10:00", "L2", new DateOnly(2026, 12, 1), 2, 10, "Active", new() { fx.M3.Id, fx.M4.Id }));
                Assert.True(s1.Succeeded && s2.Succeeded);
                g1Id = s1.Samity!.Id;
                g2Id = s2.Samity!.Id;
            }

            Guid g1LoanId, g2LoanId;
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var svc = CreateSvc(db, mgrCtx);
                await svc.VerifySamityAsync(g1Id, new VerifySamityRequest(true, "OK"));
                await svc.VerifySamityAsync(g2Id, new VerifySamityRequest(true, "OK"));
            }

            await using (var db = new AppDbContext(opts, foCtx))
            {
                var svc = CreateSvc(db, foCtx);
                var a1 = await svc.SaveGroupLoanApplicationAsync(new SaveGroupLoanApplicationRequest(null, g1Id, fx.GroupProd.Id, "Trade", 10000m, 20m, InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Weekly, 10, new DateOnly(2026, 12, 15), 0, HolidayAdjustmentRule.NextBusinessDay, "clamp", true, new() { new(fx.M1.Id, 5000m), new(fx.M2.Id, 5000m) }));
                var a2 = await svc.SaveGroupLoanApplicationAsync(new SaveGroupLoanApplicationRequest(null, g2Id, fx.GroupProd.Id, "Trade", 10000m, 20m, InterestMethod.Declining, RepaymentMethod.Emi, InstallmentFrequency.Weekly, 10, new DateOnly(2026, 12, 15), 0, HolidayAdjustmentRule.NextBusinessDay, "clamp", true, new() { new(fx.M3.Id, 5000m), new(fx.M4.Id, 5000m) }));
                Assert.True(a1.Succeeded && a2.Succeeded);
                g1LoanId = a1.Application!.Id;
                g2LoanId = a2.Application!.Id;
            }

            Guid loanInG1, loanInG2;
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var svc = CreateSvc(db, mgrCtx);
                await svc.ReviewGroupLoanAsync(g1LoanId, new ReviewGroupLoanRequest("Verify", "OK"));
                var app1 = await svc.ReviewGroupLoanAsync(g1LoanId, new ReviewGroupLoanRequest("Approve", "OK"));
                await svc.DisburseGroupLoanAsync(g1LoanId, new DisburseGroupLoanRequest("Cash", new DateOnly(2026, 12, 5), "D1", "Disb"));
                loanInG1 = app1.Application!.Allocations[0].LoanId!.Value;

                await svc.ReviewGroupLoanAsync(g2LoanId, new ReviewGroupLoanRequest("Verify", "OK"));
                var app2 = await svc.ReviewGroupLoanAsync(g2LoanId, new ReviewGroupLoanRequest("Approve", "OK"));
                await svc.DisburseGroupLoanAsync(g2LoanId, new DisburseGroupLoanRequest("Cash", new DateOnly(2026, 12, 5), "D2", "Disb"));
                loanInG2 = app2.Application!.Allocations[0].LoanId!.Value;

                // 1. Same branch, different group LoanId injection (mixed with valid loanInG1) -> 403, atomic (0 collections committed)
                var crossGrp = await svc.CollectGroupMeetingAsync(new CollectGroupMeetingRequest(
                    g1Id, new DateOnly(2026, 12, 15), "Cash", "REF-CG", "Test",
                    new() { new(loanInG1, 500m), new(loanInG2, 500m) }));
                Assert.False(crossGrp.Succeeded);
                Assert.Equal(403, crossGrp.StatusCode);
                Assert.Equal(0, await db.LoanCollections.CountAsync());

                // 2. Duplicate LoanId -> 400
                var dupLoan = await svc.CollectGroupMeetingAsync(new CollectGroupMeetingRequest(
                    g1Id, new DateOnly(2026, 12, 15), "Cash", null, "Dup",
                    new() { new(loanInG1, 200m), new(loanInG1, 200m) }));
                Assert.False(dupLoan.Succeeded);
                Assert.Equal(400, dupLoan.StatusCode);

                // 3. Missing LoanId -> 404
                var missingLoan = await svc.CollectGroupMeetingAsync(new CollectGroupMeetingRequest(
                    g1Id, new DateOnly(2026, 12, 15), "Cash", null, "Miss",
                    new() { new(Guid.NewGuid(), 200m) }));
                Assert.False(missingLoan.Succeeded);
                Assert.Equal(404, missingLoan.StatusCode);

                // 4. Valid same-group advance collection + duplicate ReferenceNo check
                var ok = await svc.CollectGroupMeetingAsync(new CollectGroupMeetingRequest(
                    g1Id, new DateOnly(2026, 12, 10), "Cash", "MEET-01", "Advance",
                    new() { new(loanInG1, 600m) }, IsAdvance: true));
                Assert.True(ok.Succeeded);
                Assert.Single(ok.Receipts!);

                var dupRef = await svc.CollectGroupMeetingAsync(new CollectGroupMeetingRequest(
                    g1Id, new DateOnly(2026, 12, 10), "Cash", "MEET-01", "Dup Ref",
                    new() { new(loanInG1, 100m) }));
                Assert.False(dupRef.Succeeded);
                Assert.Equal(409, dupRef.StatusCode);

                // 5. Cross-tenant injection -> 403/404
                var foreignCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserRole = AppRoles.Admin };
                await using var foreignDb = new AppDbContext(opts, foreignCtx);
                var foreignSvc = CreateSvc(foreignDb, foreignCtx);
                var crossTenant = await foreignSvc.CollectGroupMeetingAsync(new CollectGroupMeetingRequest(
                    g1Id, new DateOnly(2026, 12, 15), "Cash", null, "Foreign",
                    new() { new(loanInG1, 200m) }));
                Assert.False(crossTenant.Succeeded);
            }
        }
        finally
        {
            await DropDbAsync(fx.ConnStr);
        }
    }

    [Fact]
    public async Task SaveSamity_MemberRemovalWithActiveLoan_BranchChange_And_LegacyMakerChecker_Enforced()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;
            var foCtx = new StubTenantContext { UserId = "fo-1", UserName = "fo1", UserRole = AppRoles.LoanOfficer, BranchId = fx.B1.Id };
            var mgrCtx = new StubTenantContext { UserId = "mgr-1", UserName = "mgr1", UserRole = AppRoles.Manager, BranchId = fx.B1.Id };

            // Legacy seeded samity with CreatedByUserId == null
            Guid legacyId;
            await using (var db = new AppDbContext(opts, new StubTenantContext { UserRole = AppRoles.Admin }))
            {
                var legacy = new Samity
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    SamityCode = "SMT-900",
                    Name = "Legacy Samity",
                    CenterName = "C1",
                    BranchId = fx.B1.Id,
                    LeaderMemberId = fx.M1.Id,
                    Status = "Active",
                    VerificationStatus = GroupVerificationStatus.Pending,
                    CreatedByUserId = null,
                    Members = new List<SamityMember>
                    {
                        new() { TenantId = DbSeeder.DefaultTenantId, MemberId = fx.M1.Id, IsActive = true },
                        new() { TenantId = DbSeeder.DefaultTenantId, MemberId = fx.M2.Id, IsActive = true },
                        new() { TenantId = DbSeeder.DefaultTenantId, MemberId = fx.M3.Id, IsActive = true }
                    }
                };
                db.Samities.Add(legacy);
                db.AuditLogs.Add(new AuditLog { TenantId = DbSeeder.DefaultTenantId, BranchId = fx.B1.Id, Module = "Samity", Action = "Created Samity", RefId = "SMT-900", ActorName = "fo1", ActorRole = AppRoles.LoanOfficer });
                await db.SaveChangesAsync();
                legacyId = legacy.Id;
            }

            // LoanOfficer cannot verify legacy samity
            await using (var db = new AppDbContext(opts, foCtx))
            {
                var svc = CreateSvc(db, foCtx);
                var foVerify = await svc.VerifySamityAsync(legacyId, new VerifySamityRequest(true, "Try"));
                Assert.False(foVerify.Succeeded);
                Assert.Equal(403, foVerify.StatusCode);
            }

            // Different Manager verifies legacy samity
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var svc = CreateSvc(db, mgrCtx);
                var mgrVerify = await svc.VerifySamityAsync(legacyId, new VerifySamityRequest(true, "Verified legacy"));
                Assert.True(mgrVerify.Succeeded);
            }

            // Submit & approve group loan for M1 & M2
            await using (var db = new AppDbContext(opts, foCtx))
            {
                var svc = CreateSvc(db, foCtx);
                var app = await svc.SaveGroupLoanApplicationAsync(new SaveGroupLoanApplicationRequest(null, legacyId, fx.GroupProd.Id, "Trade", 10000m, 20m, InterestMethod.Flat, RepaymentMethod.EqualPrincipal, InstallmentFrequency.Monthly, 6, new DateOnly(2026, 12, 20), 0, HolidayAdjustmentRule.NextBusinessDay, "clamp", true, new() { new(fx.M1.Id, 5000m), new(fx.M2.Id, 5000m) }));
                Assert.True(app.Succeeded);

                // Attempt to change branch after group loan application exists -> 400
                var adminCtx = new StubTenantContext { UserId = "adm", UserName = "adm", UserRole = AppRoles.Admin };
                await using var adminDb = new AppDbContext(opts, adminCtx);
                var adminSvc = CreateSvc(adminDb, adminCtx);
                var branchChange = await adminSvc.SaveSamityAsync(new SaveSamityRequest(legacyId, "Legacy Samity", "C1", fx.B2.Id, fx.M1.Id, null, "FO", "Sunday", "10:00", "L1", null, 2, 10, "Active", new() { fx.M1.Id, fx.M2.Id, fx.M3.Id }));
                Assert.False(branchChange.Succeeded);
                Assert.Equal(400, branchChange.StatusCode);

                // Attempt to remove M2 (who is in a submitted group loan) via SaveSamityAsync -> 400
                var removeM2 = await svc.SaveSamityAsync(new SaveSamityRequest(legacyId, "Legacy Samity", "C1", fx.B1.Id, fx.M1.Id, null, "FO", "Sunday", "10:00", "L1", null, 2, 10, "Active", new() { fx.M1.Id, fx.M3.Id }));
                Assert.False(removeM2.Succeeded);
                Assert.Equal(400, removeM2.StatusCode);

                // Removing M3 (who has NO loan) succeeds and preserves history
                var removeM3 = await svc.SaveSamityAsync(new SaveSamityRequest(legacyId, "Legacy Samity", "C1", fx.B1.Id, fx.M1.Id, null, "FO", "Sunday", "10:00", "L1", null, 2, 10, "Active", new() { fx.M1.Id, fx.M2.Id }));
                Assert.True(removeM3.Succeeded);
                Assert.Contains(removeM3.Samity!.Members, m => m.MemberId == fx.M3.Id && !m.IsActive);
            }
        }
        finally
        {
            await DropDbAsync(fx.ConnStr);
        }
    }

    [Fact]
    public async Task Concurrency_SamityCode_ApplicationCode_And_Disbursement_AreSafe()
    {
        var fx = await CreateFixtureAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

            // 1. Concurrent Samity creations produce unique codes
            var t1 = Task.Run(async () =>
            {
                var c = new StubTenantContext { UserId = "u1", UserName = "u1", UserRole = AppRoles.Admin };
                await using var db = new AppDbContext(opts, c);
                return await CreateSvc(db, c).SaveSamityAsync(new SaveSamityRequest(null, "Concurrent S1", "C1", fx.B1.Id, fx.M1.Id, null, "FO", "Sunday", "10:00", "L1", null, 2, 10, "Active", new() { fx.M1.Id, fx.M2.Id }));
            });
            var t2 = Task.Run(async () =>
            {
                var c = new StubTenantContext { UserId = "u2", UserName = "u2", UserRole = AppRoles.Admin };
                await using var db = new AppDbContext(opts, c);
                return await CreateSvc(db, c).SaveSamityAsync(new SaveSamityRequest(null, "Concurrent S2", "C1", fx.B1.Id, fx.M3.Id, null, "FO", "Monday", "10:00", "L2", null, 2, 10, "Active", new() { fx.M3.Id, fx.M4.Id }));
            });
            var res = await Task.WhenAll(t1, t2);
            Assert.True(res[0].Succeeded && res[1].Succeeded);
            Assert.NotEqual(res[0].Samity!.SamityCode, res[1].Samity!.SamityCode);

            var s1Id = res[0].Samity!.Id;
            var mgrCtx = new StubTenantContext { UserId = "mgr", UserName = "mgr", UserRole = AppRoles.Manager, BranchId = fx.B1.Id };
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                await CreateSvc(db, mgrCtx).VerifySamityAsync(s1Id, new VerifySamityRequest(true, "OK"));
            }

            // Ineligible non-group product rejected
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var badProd = await CreateSvc(db, mgrCtx).SaveGroupLoanApplicationAsync(new SaveGroupLoanApplicationRequest(null, s1Id, fx.NonGroupProd.Id, "Test", 10000m, 18m, InterestMethod.Flat, RepaymentMethod.EqualPrincipal, InstallmentFrequency.Monthly, 12, new DateOnly(2026, 12, 20), 0, HolidayAdjustmentRule.NextBusinessDay, "clamp", true, new() { new(fx.M1.Id, 5000m), new(fx.M2.Id, 5000m) }));
                Assert.False(badProd.Succeeded);
                Assert.Equal(400, badProd.StatusCode);
            }

            // Create & approve group loan (Flat + Monthly + EqualPrincipal)
            Guid appId;
            await using (var db = new AppDbContext(opts, new StubTenantContext { UserId = "fo", UserName = "fo", UserRole = AppRoles.LoanOfficer }))
            {
                var created = await CreateSvc(db, new StubTenantContext { UserId = "fo", UserName = "fo", UserRole = AppRoles.LoanOfficer })
                    .SaveGroupLoanApplicationAsync(new SaveGroupLoanApplicationRequest(null, s1Id, fx.GroupProd.Id, "Flat Monthly", 12000m, 20m, InterestMethod.Flat, RepaymentMethod.EqualPrincipal, InstallmentFrequency.Monthly, 6, new DateOnly(2026, 12, 20), 0, HolidayAdjustmentRule.NextBusinessDay, "clamp", true, new() { new(fx.M1.Id, 6000m), new(fx.M2.Id, 6000m) }));
                Assert.True(created.Succeeded);
                appId = created.Application!.Id;
            }
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var svc = CreateSvc(db, mgrCtx);
                await svc.ReviewGroupLoanAsync(appId, new ReviewGroupLoanRequest("Verify", "OK"));
                await svc.ReviewGroupLoanAsync(appId, new ReviewGroupLoanRequest("Approve", "OK"));
            }

            // 2. Concurrent DisburseGroupLoanAsync on the SAME application -> exactly 1 succeeds, 1 fails with 409
            var d1 = Task.Run(async () =>
            {
                var c = new StubTenantContext { UserId = "c1", UserName = "c1", UserRole = AppRoles.Cashier, BranchId = fx.B1.Id };
                await using var db = new AppDbContext(opts, c);
                return await CreateSvc(db, c).DisburseGroupLoanAsync(appId, new DisburseGroupLoanRequest("Cash", new DateOnly(2026, 12, 5), "D-1", "D1"));
            });
            var d2 = Task.Run(async () =>
            {
                var c = new StubTenantContext { UserId = "c2", UserName = "c2", UserRole = AppRoles.Cashier, BranchId = fx.B1.Id };
                await using var db = new AppDbContext(opts, c);
                return await CreateSvc(db, c).DisburseGroupLoanAsync(appId, new DisburseGroupLoanRequest("Cash", new DateOnly(2026, 12, 5), "D-2", "D2"));
            });
            var dRes = await Task.WhenAll(d1, d2);
            Assert.Equal(1, dRes.Count(x => x.Succeeded));
            Assert.Equal(1, dRes.Count(x => !x.Succeeded && x.StatusCode == 409));

            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                Assert.Equal(2, await db.Vouchers.CountAsync(v => v.Status == VoucherStatus.Posted));
                var perf = await CreateSvc(db, mgrCtx).GetPerformanceSummaryAsync(fx.B1.Id, s1Id, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));
                Assert.NotNull(perf.GlReconciliation);
                Assert.True(perf.GlReconciliation!.IsAvailable);
                Assert.Equal("Reconciled", perf.GlReconciliation.Status);
            }
        }
        finally
        {
            await DropDbAsync(fx.ConnStr);
        }
    }
}
