using System.Reflection;
using System.Security.Claims;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services.AccountsFinance;
using GctlMms.Web.Controllers;
using GctlMms.Web.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace GctlMms.Tests;

public class ReportsAuthorizationTests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "u1";
        public string? UserName { get; set; } = "u1";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private sealed class NoopUserStore : IUserStore<ApplicationUser>
    {
        public void Dispose() { }
        public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.Id.ToString());
        public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.UserName);
        public Task SetUserNameAsync(ApplicationUser user, string? userName, CancellationToken ct) => Task.CompletedTask;
        public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.NormalizedUserName);
        public Task SetNormalizedUserNameAsync(ApplicationUser user, string? normalizedName, CancellationToken ct) => Task.CompletedTask;
        public Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(IdentityResult.Success);
        public Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(IdentityResult.Success);
        public Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(IdentityResult.Success);
        public Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken ct) => Task.FromResult<ApplicationUser?>(null);
        public Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken ct) => Task.FromResult<ApplicationUser?>(null);
    }

    private static UserManager<ApplicationUser> CreateStubUserManager() =>
        new(
            new NoopUserStore(),
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            new DummyServiceProvider(),
            new LoggerFactory().CreateLogger<UserManager<ApplicationUser>>());

    private sealed class DummyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }

    private sealed record Fixture(
        string ConnStr,
        Guid TenantA,
        Guid TenantB,
        Branch B1,
        Branch B2,
        Branch BOtherTenant);

    private static async Task<Fixture> CreateFixtureAsync()
    {
        var dbName = $"GctlMmsDb_RptAuth_{Guid.NewGuid():N}";
        var conn = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;";
        var tenantA = DbSeeder.DefaultTenantId;
        var tenantB = Guid.NewGuid();
        var ctx = new StubTenantContext { TenantId = tenantA, UserRole = AppRoles.Admin, UserName = "admin" };
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(conn).Options;
        await using var db = new AppDbContext(opts, ctx);
        await db.Database.EnsureCreatedAsync();

        db.Tenants.AddRange(
            new Tenant { Id = tenantA, Code = "T1", NameEn = "Tenant One", NameBn = "T1", ShortName = "T1", IsActive = true },
            new Tenant { Id = tenantB, Code = "T2", NameEn = "Tenant Two", NameBn = "T2", ShortName = "T2", IsActive = true });

        var b1 = new Branch { TenantId = tenantA, BranchCode = "BR-01", ShortCode = "DHK", NameEn = "Dhaka Branch", NameBn = "ঢাকা", IsActive = true };
        var b2 = new Branch { TenantId = tenantA, BranchCode = "BR-02", ShortCode = "CTG", NameEn = "Chattogram Branch", NameBn = "চট্টগ্রাম", IsActive = true };
        var bOther = new Branch { TenantId = tenantB, BranchCode = "OBR-01", ShortCode = "OTH", NameEn = "Other Tenant Branch", NameBn = "অন্য", IsActive = true };
        db.Branches.AddRange(b1, b2, bOther);

        var lp1 = new LoanProduct { TenantId = tenantA, Code = "LP-1", NameEn = "General", NameBn = "সাধারণ", DefaultInterestRate = 12m, MinAmount = 1000m, MaxAmount = 50000m, IsActive = true };
        var lpOther = new LoanProduct { TenantId = tenantB, Code = "LP-O", NameEn = "Other", NameBn = "অন্য", DefaultInterestRate = 12m, MinAmount = 1000m, MaxAmount = 50000m, IsActive = true };
        db.LoanProducts.AddRange(lp1, lpOther);

        var m1 = new Member { TenantId = tenantA, BranchId = b1.Id, MemberCode = "M-1", FullName = "Member B1", Phone = "01711111111", NidNumber = "1111111111", Status = MemberStatus.Active };
        var m2 = new Member { TenantId = tenantA, BranchId = b2.Id, MemberCode = "M-2", FullName = "Member B2", Phone = "01722222222", NidNumber = "2222222222", Status = MemberStatus.Active };
        var mOther = new Member { TenantId = tenantB, BranchId = bOther.Id, MemberCode = "M-O", FullName = "Member Other", Phone = "01733333333", NidNumber = "3333333333", Status = MemberStatus.Active };
        db.Members.AddRange(m1, m2, mOther);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var l1 = new Loan
        {
            TenantId = tenantA, BranchId = b1.Id, MemberId = m1.Id, LoanProductId = lp1.Id,
            LoanCode = "LN-B1", RequestedAmount = 1000m, ApprovedAmount = 1000m,
            AnnualInterestRate = 12m, InstallmentCount = 2, Status = LoanStatus.Active,
            ScheduleItems = new List<LoanScheduleItem>
            {
                new() { TenantId = tenantA, InstallmentNo = 1, DueDate = today.AddDays(-5), PrincipalDue = 500m, PrincipalPaid = 100m, InterestDue = 60m, InterestPaid = 0m, TotalDue = 560m, Status = ScheduleItemStatus.Due },
                new() { TenantId = tenantA, InstallmentNo = 2, DueDate = today.AddDays(25), PrincipalDue = 500m, PrincipalPaid = 0m, InterestDue = 60m, InterestPaid = 0m, TotalDue = 560m, Status = ScheduleItemStatus.Due }
            }
        };
        var l2 = new Loan
        {
            TenantId = tenantA, BranchId = b2.Id, MemberId = m2.Id, LoanProductId = lp1.Id,
            LoanCode = "LN-B2", RequestedAmount = 2000m, ApprovedAmount = 2000m,
            AnnualInterestRate = 12m, InstallmentCount = 1, Status = LoanStatus.Active,
            ScheduleItems = new List<LoanScheduleItem>
            {
                new() { TenantId = tenantA, InstallmentNo = 1, DueDate = today.AddDays(10), PrincipalDue = 2000m, PrincipalPaid = 0m, InterestDue = 240m, InterestPaid = 0m, TotalDue = 2240m, Status = ScheduleItemStatus.Due }
            }
        };
        var lOther = new Loan
        {
            TenantId = tenantB, BranchId = bOther.Id, MemberId = mOther.Id, LoanProductId = lpOther.Id,
            LoanCode = "LN-OTH", RequestedAmount = 9000m, ApprovedAmount = 9000m,
            AnnualInterestRate = 12m, InstallmentCount = 1, Status = LoanStatus.Active,
            ScheduleItems = new List<LoanScheduleItem>
            {
                new() { TenantId = tenantB, InstallmentNo = 1, DueDate = today.AddDays(10), PrincipalDue = 9000m, PrincipalPaid = 0m, InterestDue = 900m, InterestPaid = 0m, TotalDue = 9900m, Status = ScheduleItemStatus.Due }
            }
        };
        db.Loans.AddRange(l1, l2, lOther);

        db.SavingsAccounts.AddRange(
            new SavingsAccount { TenantId = tenantA, BranchId = b1.Id, MemberId = m1.Id, AccountNo = "SAV-B1", Balance = 300m, IsActive = true },
            new SavingsAccount { TenantId = tenantA, BranchId = b2.Id, MemberId = m2.Id, AccountNo = "SAV-B2", Balance = 700m, IsActive = true },
            new SavingsAccount { TenantId = tenantB, BranchId = bOther.Id, MemberId = mOther.Id, AccountNo = "SAV-OTH", Balance = 8888m, IsActive = true });

        db.LoanCollections.AddRange(
            new LoanCollection { TenantId = tenantA, BranchId = b1.Id, LoanId = l1.Id, MemberId = m1.Id, ReceiptNo = "RC-B1", CollectionDate = today, PrincipalPaid = 100m, InterestPaid = 0m, TotalPaid = 100m, Status = CollectionStatus.Posted, CollectorName = "off1" },
            new LoanCollection { TenantId = tenantA, BranchId = b2.Id, LoanId = l2.Id, MemberId = m2.Id, ReceiptNo = "RC-B2", CollectionDate = today, PrincipalPaid = 250m, InterestPaid = 0m, TotalPaid = 250m, Status = CollectionStatus.Posted, CollectorName = "off2" },
            new LoanCollection { TenantId = tenantB, BranchId = bOther.Id, LoanId = lOther.Id, MemberId = mOther.Id, ReceiptNo = "RC-OTH", CollectionDate = today, PrincipalPaid = 999m, InterestPaid = 0m, TotalPaid = 999m, Status = CollectionStatus.Posted, CollectorName = "off3" });

        db.AuditLogs.AddRange(
            new AuditLog { TenantId = tenantA, BranchId = b1.Id, Module = "Loans", Action = "B1 Action", RefId = "REF-B1", ActorName = "m1", ActorRole = AppRoles.Manager, Details = "Branch 1 log" },
            new AuditLog { TenantId = tenantA, BranchId = b2.Id, Module = "Loans", Action = "B2 Action", RefId = "REF-B2", ActorName = "m2", ActorRole = AppRoles.Manager, Details = "Branch 2 log" },
            new AuditLog { TenantId = tenantB, BranchId = bOther.Id, Module = "Loans", Action = "Other Tenant Action", RefId = "REF-OTH", ActorName = "mo", ActorRole = AppRoles.Manager, Details = "Other tenant log" });

        foreach (var role in new[] { AppRoles.Admin, AppRoles.Accountant, AppRoles.Manager, AppRoles.LoanOfficer })
        {
            db.RolePermissions.Add(new RolePermission
            {
                TenantId = tenantA,
                RoleName = role,
                ModuleKey = "reports",
                CanView = true,
                CanPrint = true
            });
        }
        db.RolePermissions.Add(new RolePermission
        {
            TenantId = tenantA,
            RoleName = AppRoles.Cashier,
            ModuleKey = "reports",
            CanView = false
        });

        await db.SaveChangesAsync();
        return new Fixture(conn, tenantA, tenantB, b1, b2, bOther);
    }

    private static async Task<IActionResult> InvokeReportsWithFilterPipelineAsync(
        AppDbContext db,
        ITenantContext ctx,
        string? queryString = null)
    {
        var user = ctx.UserName is null
            ? new ClaimsPrincipal(new ClaimsIdentity())
            : new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Name, ctx.UserName),
                new Claim(ClaimTypes.Role, ctx.UserRole ?? string.Empty),
                new Claim("tenant_id", ctx.TenantId.ToString())
            }, "Test"));

        var http = new DefaultHttpContext { User = user };
        if (!string.IsNullOrEmpty(queryString))
            http.Request.QueryString = new QueryString(queryString);

        var ctrlAttr = typeof(AdminMvcController).GetCustomAttribute<AuthorizeAttribute>()!;
        var allowedRoles = ctrlAttr.Roles!.Split(',', StringSplitOptions.TrimEntries);
        if (!user.Identity!.IsAuthenticated || !allowedRoles.Any(r => user.IsInRole(r)))
            return new ForbidResult();

        var permService = new PermissionService(db, ctx);
        if (!await permService.HasPermissionAsync("reports", PermissionOperation.View))
            return new ForbidResult();

        var ctrl = new AdminMvcController(db, ctx, CreateStubUserManager())
        {
            ControllerContext = new ControllerContext { HttpContext = http }
        };
        return await ctrl.Reports();
    }

    [Fact]
    public async Task Reports_Enforces_Permissions_TenantIsolation_BranchIsolation_And_PreservesCalculations()
    {
        var fx = await CreateFixtureAsync();
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(fx.ConnStr).Options;

        try
        {
            // 0. Attribute verification
            var method = typeof(AdminMvcController).GetMethod(nameof(AdminMvcController.Reports))!;
            var permAttr = method.GetCustomAttributes<RequirePermissionAttribute>().Single();
            Assert.Equal("reports", permAttr.Arguments![0]);
            Assert.Equal(PermissionOperation.View, permAttr.Arguments[1]);

            // 1. Admin: sees both B1 and B2 within TenantA, zero TenantB data, exact formulas
            var adminCtx = new StubTenantContext { TenantId = fx.TenantA, UserName = "admin1", UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, adminCtx))
            {
                var res = Assert.IsType<ViewResult>(await InvokeReportsWithFilterPipelineAsync(db, adminCtx));
                var rows = Assert.IsAssignableFrom<List<BranchMisRow>>(res.Model);
                Assert.Equal(2, rows.Count);
                Assert.DoesNotContain(rows, r => r.BranchCode == "OBR-01");

                var r1 = rows.Single(r => r.BranchCode == "BR-01");
                Assert.Equal(1, r1.Members);
                Assert.Equal(1, r1.ActiveLoans);
                Assert.Equal(900m, r1.OutstandingPrincipal);
                Assert.Equal(300m, r1.SavingsLiability);
                Assert.Equal(100m, r1.TotalCollected);
                Assert.Equal(100.00m, r1.Par1Percent);

                var r2 = rows.Single(r => r.BranchCode == "BR-02");
                Assert.Equal(2000m, r2.OutstandingPrincipal);
                Assert.Equal(700m, r2.SavingsLiability);
                Assert.Equal(250m, r2.TotalCollected);
                Assert.Equal(0m, r2.Par1Percent);
            }

            // 2. Accountant: head-office within TenantA only
            var accCtx = new StubTenantContext { TenantId = fx.TenantA, UserName = "acc1", UserRole = AppRoles.Accountant };
            await using (var db = new AppDbContext(opts, accCtx))
            {
                var res = Assert.IsType<ViewResult>(await InvokeReportsWithFilterPipelineAsync(db, accCtx));
                var rows = Assert.IsAssignableFrom<List<BranchMisRow>>(res.Model);
                Assert.Equal(2, rows.Count);
                Assert.DoesNotContain(rows, r => r.BranchCode == "OBR-01");
            }

            // 3. Manager & LoanOfficer: scoped strictly to assigned Branch B1 (rows & audit logs), even with manipulated ?branchId=
            foreach (var role in new[] { AppRoles.Manager, AppRoles.LoanOfficer })
            {
                var branchCtx = new StubTenantContext { TenantId = fx.TenantA, BranchId = fx.B1.Id, UserName = $"user_{role}", UserRole = role };
                await using var db = new AppDbContext(opts, branchCtx);
                var res = Assert.IsType<ViewResult>(await InvokeReportsWithFilterPipelineAsync(db, branchCtx, $"?branchId={fx.B2.Id}"));
                var rows = Assert.IsAssignableFrom<List<BranchMisRow>>(res.Model);
                var onlyRow = Assert.Single(rows);
                Assert.Equal("BR-01", onlyRow.BranchCode);
                Assert.Equal(900m, onlyRow.OutstandingPrincipal);

                var ctrl = new AdminMvcController(db, branchCtx, CreateStubUserManager());
                var directRes = Assert.IsType<ViewResult>(await ctrl.Reports());
                var logs = Assert.IsAssignableFrom<List<AuditLog>>(directRes.ViewData["AuditLogs"]);
                var onlyLog = Assert.Single(logs);
                Assert.Equal(fx.B1.Id, onlyLog.BranchId);
                Assert.DoesNotContain(logs, l => l.BranchId == fx.B2.Id || l.TenantId == fx.TenantB);
            }

            // 4. Manager & LoanOfficer with null or empty BranchId -> Forbid
            foreach (var role in new[] { AppRoles.Manager, AppRoles.LoanOfficer })
            {
                foreach (var badBranch in new Guid?[] { null, Guid.Empty })
                {
                    var badCtx = new StubTenantContext { TenantId = fx.TenantA, BranchId = badBranch, UserName = $"bad_{role}", UserRole = role };
                    await using var db = new AppDbContext(opts, badCtx);
                    Assert.IsType<ForbidResult>(await InvokeReportsWithFilterPipelineAsync(db, badCtx));
                }
            }

            // 5. Missing/empty TenantId -> Forbid
            var noTenantCtx = new StubTenantContext { TenantId = Guid.Empty, UserName = "admin1", UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, noTenantCtx))
            {
                var ctrl = new AdminMvcController(db, noTenantCtx, CreateStubUserManager());
                Assert.IsType<ForbidResult>(await ctrl.Reports());
            }

            // 6. Cashier role rejected
            var cashierCtx = new StubTenantContext { TenantId = fx.TenantA, BranchId = fx.B1.Id, UserName = "cash1", UserRole = AppRoles.Cashier };
            await using (var db = new AppDbContext(opts, cashierCtx))
            {
                Assert.IsType<ForbidResult>(await InvokeReportsWithFilterPipelineAsync(db, cashierCtx));
            }

            // 7. User:{username} override revoked -> rejected; Role-level permission revoked -> rejected
            var overrideCtx = new StubTenantContext { TenantId = fx.TenantA, BranchId = fx.B1.Id, UserName = "mgr_revoked", UserRole = AppRoles.Manager };
            await using (var db = new AppDbContext(opts, overrideCtx))
            {
                db.RolePermissions.Add(new RolePermission
                {
                    TenantId = fx.TenantA,
                    RoleName = "User:mgr_revoked",
                    ModuleKey = "reports",
                    CanView = false
                });
                await db.SaveChangesAsync();
                Assert.IsType<ForbidResult>(await InvokeReportsWithFilterPipelineAsync(db, overrideCtx));
            }

            var roleRevokedCtx = new StubTenantContext { TenantId = fx.TenantA, BranchId = fx.B1.Id, UserName = "off_revoked", UserRole = AppRoles.LoanOfficer };
            await using (var db = new AppDbContext(opts, roleRevokedCtx))
            {
                var rp = await db.RolePermissions.FirstAsync(r => r.TenantId == fx.TenantA && r.RoleName == AppRoles.LoanOfficer && r.ModuleKey == "reports");
                rp.CanView = false;
                await db.SaveChangesAsync();
                Assert.IsType<ForbidResult>(await InvokeReportsWithFilterPipelineAsync(db, roleRevokedCtx));
            }
        }
        finally
        {
            await using var cleanup = new AppDbContext(opts, new StubTenantContext { TenantId = fx.TenantA });
            await cleanup.Database.EnsureDeletedAsync();
        }
    }
}
