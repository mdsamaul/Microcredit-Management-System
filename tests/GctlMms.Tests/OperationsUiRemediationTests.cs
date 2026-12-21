using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Web.Controllers;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GctlMms.Tests;

public class OperationsUiRemediationTests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; }
        public string? UserName { get; set; }
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    [Fact]
    public async Task OfficerPerformance_ResolvesByUserId_HandlesDuplicateNames_ZeroCollections_AndTenantBranchIsolation()
    {
        var dbName = $"GctlMmsDb_OffPerf_{Guid.NewGuid():N}";
        var conn = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;";
        var adminCtx = new StubTenantContext { UserRole = AppRoles.Admin, UserName = "admin" };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(conn).Options;

        try
        {
            await using (var db = new AppDbContext(opts, adminCtx))
            {
                await db.Database.EnsureCreatedAsync();

                var otherTenantId = Guid.NewGuid();
                db.Tenants.AddRange(
                    new Tenant { Id = DbSeeder.DefaultTenantId, Code = "GCTL", NameEn = "GCTL", NameBn = "GCTL", ShortName = "GCTL", IsActive = true },
                    new Tenant { Id = otherTenantId, Code = "OTHER", NameEn = "Other", NameBn = "Other", ShortName = "OTH", IsActive = true });

                var b1 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-01", ShortCode = "DHK", NameEn = "Dhaka", NameBn = "ঢাকা", IsActive = true };
                var b2 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-02", ShortCode = "CTG", NameEn = "Chattogram", NameBn = "চট্টগ্রাম", IsActive = true };
                var bOther = new Branch { TenantId = otherTenantId, BranchCode = "BR-99", ShortCode = "OTH", NameEn = "Other", NameBn = "Other", IsActive = true };
                db.Branches.AddRange(b1, b2, bOther);

                var roleId = Guid.NewGuid();
                db.Roles.Add(new ApplicationRole { Id = roleId, Name = AppRoles.LoanOfficer, NormalizedName = AppRoles.LoanOfficer.ToUpperInvariant() });

                var off1Id = Guid.NewGuid();
                var off2Id = Guid.NewGuid();
                var off3Id = Guid.NewGuid();
                var offOtherTenantId = Guid.NewGuid();

                db.Users.AddRange(
                    new ApplicationUser { Id = off1Id, TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, UserName = "officer1", NormalizedUserName = "OFFICER1", FullName = "Rahim Uddin", IsActive = true },
                    new ApplicationUser { Id = off2Id, TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, UserName = "officer2", NormalizedUserName = "OFFICER2", FullName = "Rahim Uddin", IsActive = true },
                    new ApplicationUser { Id = off3Id, TenantId = DbSeeder.DefaultTenantId, BranchId = b2.Id, UserName = "officer3", NormalizedUserName = "OFFICER3", FullName = "Karim Mia", IsActive = true },
                    new ApplicationUser { Id = offOtherTenantId, TenantId = otherTenantId, BranchId = bOther.Id, UserName = "other1", NormalizedUserName = "OTHER1", FullName = "Other Officer", IsActive = true });

                db.UserRoles.AddRange(
                    new IdentityUserRole<Guid> { UserId = off1Id, RoleId = roleId },
                    new IdentityUserRole<Guid> { UserId = off2Id, RoleId = roleId },
                    new IdentityUserRole<Guid> { UserId = off3Id, RoleId = roleId },
                    new IdentityUserRole<Guid> { UserId = offOtherTenantId, RoleId = roleId });

                var prod = new LoanProduct { TenantId = DbSeeder.DefaultTenantId, Code = "LP-1", NameEn = "General", NameBn = "সাধারণ", DefaultInterestRate = 12m, IsActive = true };
                var prodOther = new LoanProduct { TenantId = otherTenantId, Code = "LP-9", NameEn = "Other", NameBn = "Other", DefaultInterestRate = 12m, IsActive = true };
                db.LoanProducts.AddRange(prod, prodOther);

                var m1 = new Member { TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, MemberCode = "M-1", FullName = "Member 1", FullNameBn = "সদস্য ১", FatherOrSpouseName = "F1", Phone = "01711000001", NidNumber = "1111111111", PresentAddress = "A", PermanentAddress = "A", Status = MemberStatus.Active };
                var m2 = new Member { TenantId = DbSeeder.DefaultTenantId, BranchId = b2.Id, MemberCode = "M-2", FullName = "Member 2", FullNameBn = "সদস্য ২", FatherOrSpouseName = "F2", Phone = "01711000002", NidNumber = "2222222222", PresentAddress = "B", PermanentAddress = "B", Status = MemberStatus.Active };
                var mOther = new Member { TenantId = otherTenantId, BranchId = bOther.Id, MemberCode = "M-9", FullName = "Member 9", FullNameBn = "Member 9", FatherOrSpouseName = "F9", Phone = "01711000009", NidNumber = "9999999999", PresentAddress = "C", PermanentAddress = "C", Status = MemberStatus.Active };
                db.Members.AddRange(m1, m2, mOther);

                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                var l1 = new Loan { TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, MemberId = m1.Id, LoanProductId = prod.Id, LoanCode = "LN-1", Purpose = "Trade", RequestedAmount = 25000m, ApprovedAmount = 25000m, AnnualInterestRate = 12m, InstallmentCount = 12, FirstInstallmentDate = today, ApplicationDate = today, Status = LoanStatus.Active, CreatedByUserId = off1Id.ToString() };
                var l2 = new Loan { TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, MemberId = m1.Id, LoanProductId = prod.Id, LoanCode = "LN-2", Purpose = "Trade", RequestedAmount = 15000m, ApprovedAmount = 15000m, AnnualInterestRate = 12m, InstallmentCount = 12, FirstInstallmentDate = today, ApplicationDate = today, Status = LoanStatus.Approved, CreatedByUserId = off1Id.ToString() };
                var l3 = new Loan { TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, MemberId = m1.Id, LoanProductId = prod.Id, LoanCode = "LN-3", Purpose = "Agri", RequestedAmount = 50000m, ApprovedAmount = 50000m, AnnualInterestRate = 12m, InstallmentCount = 12, FirstInstallmentDate = today, ApplicationDate = today, Status = LoanStatus.Pending, CreatedByUserId = off2Id.ToString() };
                var l4 = new Loan { TenantId = DbSeeder.DefaultTenantId, BranchId = b2.Id, MemberId = m2.Id, LoanProductId = prod.Id, LoanCode = "LN-4", Purpose = "Agri", RequestedAmount = 30000m, ApprovedAmount = 30000m, AnnualInterestRate = 12m, InstallmentCount = 12, FirstInstallmentDate = today, ApplicationDate = today, Status = LoanStatus.Active, CreatedByUserId = off3Id.ToString() };
                var lOther = new Loan { TenantId = otherTenantId, BranchId = bOther.Id, MemberId = mOther.Id, LoanProductId = prodOther.Id, LoanCode = "LN-9", Purpose = "Other", RequestedAmount = 99000m, ApprovedAmount = 99000m, AnnualInterestRate = 12m, InstallmentCount = 12, FirstInstallmentDate = today, ApplicationDate = today, Status = LoanStatus.Active, CreatedByUserId = offOtherTenantId.ToString() };
                db.Loans.AddRange(l1, l2, l3, l4, lOther);

                db.LoanCollections.AddRange(
                    new LoanCollection { TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, LoanId = l1.Id, MemberId = m1.Id, ReceiptNo = "RC-1", CollectionDate = today, PrincipalPaid = 1000m, InterestPaid = 200m, TotalPaid = 1200m, PaymentMethod = "Cash", CashierVerified = true, CollectorName = "officer1", Status = CollectionStatus.Posted },
                    new LoanCollection { TenantId = DbSeeder.DefaultTenantId, BranchId = b2.Id, LoanId = l4.Id, MemberId = m2.Id, ReceiptNo = "RC-2", CollectionDate = today, PrincipalPaid = 2000m, InterestPaid = 300m, TotalPaid = 2300m, PaymentMethod = "Cash", CashierVerified = false, CollectorName = "officer3", Status = CollectionStatus.Posted },
                    new LoanCollection { TenantId = otherTenantId, BranchId = bOther.Id, LoanId = lOther.Id, MemberId = mOther.Id, ReceiptNo = "RC-9", CollectionDate = today, PrincipalPaid = 9000m, InterestPaid = 0m, TotalPaid = 9000m, PaymentMethod = "Cash", CashierVerified = true, CollectorName = "other1", Status = CollectionStatus.Posted });

                await db.SaveChangesAsync();

                // 1. Manager viewing Branch 1 (duplicate FullName disambiguated, officer2 has 0 collections & 1 application, branch 2 + other tenant excluded)
                var mgrCtx = new StubTenantContext { UserRole = AppRoles.Manager, BranchId = b1.Id, UserId = Guid.NewGuid().ToString(), UserName = "manager1" };
                await using var mgrDb = new AppDbContext(opts, mgrCtx);
                var mgrCtrl = new OpsMvcController(null!, new BranchService(mgrDb, mgrCtx), mgrCtx, null!, mgrDb);
                var mgrRes = Assert.IsType<ViewResult>(await mgrCtrl.OfficerPerformance("month", null));
                var mgrVm = Assert.IsType<OfficerPerformancePageViewModel>(mgrRes.Model);

                Assert.Equal(2, mgrVm.Rows.Count);
                var row1 = Assert.Single(mgrVm.Rows, r => r.OfficerName == "Rahim Uddin (officer1)");
                Assert.Equal(1, row1.ReceiptsCount);
                Assert.Equal(1200m, row1.TotalCollected);
                Assert.Equal(2, row1.ApplicationsSubmitted);
                Assert.Equal(40000m, row1.ApplicationsAmount);

                var row2 = Assert.Single(mgrVm.Rows, r => r.OfficerName == "Rahim Uddin (officer2)");
                Assert.Equal(0, row2.ReceiptsCount);
                Assert.Equal(0m, row2.TotalCollected);
                Assert.Equal(1, row2.ApplicationsSubmitted);
                Assert.Equal(50000m, row2.ApplicationsAmount);

                // 2. LoanOfficer (officer2) viewing their own performance by UserId even when UserName != FullName
                var off2Ctx = new StubTenantContext { UserRole = AppRoles.LoanOfficer, BranchId = b1.Id, UserId = off2Id.ToString(), UserName = "officer2" };
                await using var off2Db = new AppDbContext(opts, off2Ctx);
                var off2Ctrl = new OpsMvcController(null!, new BranchService(off2Db, off2Ctx), off2Ctx, null!, off2Db);
                var off2Res = Assert.IsType<ViewResult>(await off2Ctrl.OfficerPerformance("month", null));
                var off2Vm = Assert.IsType<OfficerPerformancePageViewModel>(off2Res.Model);

                var selfRow = Assert.Single(off2Vm.Rows);
                Assert.Equal(1, selfRow.ApplicationsSubmitted);
                Assert.Equal(50000m, selfRow.ApplicationsAmount);
                Assert.Equal(0m, selfRow.TotalCollected);

                // 3. Admin viewing all branches (includes officer3 from Branch 2, excludes other tenant)
                var adminCtrl = new OpsMvcController(null!, new BranchService(db, adminCtx), adminCtx, null!, db);
                var adminRes = Assert.IsType<ViewResult>(await adminCtrl.OfficerPerformance("month", null));
                var adminVm = Assert.IsType<OfficerPerformancePageViewModel>(adminRes.Model);
                Assert.Equal(3, adminVm.Rows.Count);
                Assert.DoesNotContain(adminVm.Rows, r => r.OfficerName.Contains("Other", StringComparison.OrdinalIgnoreCase));
            }
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, adminCtx);
            await cleanup.Database.EnsureDeletedAsync();
        }
    }
}
