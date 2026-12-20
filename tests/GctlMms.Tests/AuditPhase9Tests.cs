using System.Text;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using GctlMms.Web.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GctlMms.Tests;

public class AuditPhase9Tests
{
    private sealed class StubTenantContext : ITenantContext
    {
        public Guid TenantId { get; set; } = DbSeeder.DefaultTenantId;
        public Guid? BranchId { get; set; }
        public string? UserId { get; set; } = "au-user";
        public string? UserName { get; set; } = "auuser";
        public string? UserRole { get; set; } = AppRoles.Admin;
        public bool HasTenant => TenantId != Guid.Empty;
    }

    private static async Task<(string ConnStr, Branch B1, Branch B2, ChartOfAccount Cash1010, ChartOfAccount Cap3010)> CreateIsolatedLocalDbAsync()
    {
        var dbName = $"GctlMmsDb_AuTest_{Guid.NewGuid():N}";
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
            IsActive = true
        });

        var b1 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-01", ShortCode = "DHK", NameEn = "Dhaka Branch", NameBn = "ঢাকা", IsActive = true };
        var b2 = new Branch { TenantId = DbSeeder.DefaultTenantId, BranchCode = "BR-02", ShortCode = "CTG", NameEn = "Chattogram Branch", NameBn = "চট্টগ্রাম", IsActive = true };
        db.Branches.AddRange(b1, b2);

        var cash = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "1010", NameEn = "Cash in Hand", NameBn = "নগদ", Category = AccountCategory.Asset, IsSystemAccount = true, IsActive = true };
        var cap = new ChartOfAccount { TenantId = DbSeeder.DefaultTenantId, AccountCode = "3010", NameEn = "Institutional Capital", NameBn = "মূলধন", Category = AccountCategory.Equity, IsSystemAccount = true, IsActive = true };
        db.ChartOfAccounts.AddRange(cash, cap);
        await db.SaveChangesAsync();

        return (isoConn, b1, b2, cash, cap);
    }

    private static async Task DropLocalDbAsync(string isoConn)
    {
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            await using var db = new AppDbContext(opts, new StubTenantContext());
            await db.Database.EnsureDeletedAsync();
        }
        catch { /* ignore cleanup failure */ }
    }

    [Fact]
    public async Task AuditControl_ExceptionDetection_Redaction_CsvSafety_And_ReviewWorkflow()
    {
        var (isoConn, b1, _, cash1010, cap3010) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var makerCtx = new StubTenantContext { UserName = "maker1", UserRole = AppRoles.Accountant };

            await using (var db = new AppDbContext(opts, makerCtx))
            {
                var accSvc = new AccountingService(db, makerCtx);

                // Two vouchers reversed on same day -> triggers Repeated Reversal
                var v1 = await accSvc.PostVoucherAsync(new CreateVoucherRequest(
                    b1.Id, VoucherType.JV, new DateOnly(2026, 12, 10), "Entry 1", "REF-101",
                    new List<VoucherLineInput> { new(cash1010.Id, 1000m, 0m, "Dr"), new(cap3010.Id, 0m, 1000m, "Cr") }));
                var v2 = await accSvc.PostVoucherAsync(new CreateVoucherRequest(
                    b1.Id, VoucherType.JV, new DateOnly(2026, 12, 10), "Entry 2", "REF-102",
                    new List<VoucherLineInput> { new(cash1010.Id, 2000m, 0m, "Dr"), new(cap3010.Id, 0m, 2000m, "Cr") }));
                Assert.True(v1.Success && v2.Success);

                var revCtx = new StubTenantContext { UserName = "checker1", UserRole = AppRoles.Admin };
                await using var revDb = new AppDbContext(opts, revCtx);
                var revSvc = new AccountingService(revDb, revCtx);
                Assert.True((await revSvc.ReverseVoucherAsync(v1.VoucherId!.Value, new ReverseVoucherRequest("Rev 1"))).Success);
                Assert.True((await revSvc.ReverseVoucherAsync(v2.VoucherId!.Value, new ReverseVoucherRequest("Rev 2"))).Success);

                // Incompatible RolePermissions (Cashier with accounting.vouchers + admin.access)
                db.RolePermissions.AddRange(
                    new RolePermission { TenantId = DbSeeder.DefaultTenantId, RoleName = AppRoles.Cashier, ModuleKey = "accounting.vouchers", ModuleTitle = "Vouchers", CanView = true },
                    new RolePermission { TenantId = DbSeeder.DefaultTenantId, RoleName = AppRoles.Cashier, ModuleKey = "admin.access", ModuleTitle = "Access Control", CanView = true }
                );

                // AuditLog with sensitive credential pattern + CSV formula prefix
                db.AuditLogs.Add(new AuditLog
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    BranchId = b1.Id,
                    Module = "Security",
                    Action = "=CMD|Denied Access",
                    RefId = "SEC-1",
                    ActorName = "maker1",
                    ActorRole = AppRoles.Accountant,
                    Details = "Failed login with password=MySecret123! and Bearer abc.def.ghi"
                });

                await db.SaveChangesAsync();
            }

            var auditorCtx = new StubTenantContext { UserName = "auditor1", UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, auditorCtx))
            {
                var svc = new AuditControlService(db, auditorCtx);
                var dash = await svc.GetDashboardAsync(new AuditTrailFilterRequest());
                Assert.True(dash.Success);
                Assert.Contains(dash.Exceptions, e => e.ExceptionType == "Repeated Reversal");
                Assert.Contains(dash.Exceptions, e => e.ExceptionType == "Incompatible Permissions");
                Assert.Contains(dash.Exceptions, e => e.ExceptionType == "Access / Control Alert");
                Assert.Equal(2, dash.ReversalReport.Count(r => r.Status == "Reversed"));

                // Sensitive-data redaction verified in TrailRows and CSV export
                var secRow = dash.TrailRows.First(r => r.RefId == "SEC-1");
                Assert.DoesNotContain("MySecret123!", secRow.Details);
                Assert.DoesNotContain("abc.def.ghi", secRow.Details);
                Assert.Contains("[REDACTED]", secRow.Details);

                var csv = Encoding.UTF8.GetString(await svc.ExportTrailCsvAsync(new AuditTrailFilterRequest()));
                Assert.DoesNotContain("MySecret123!", csv);
                Assert.Contains("'=CMD|Denied Access", csv); // formula injection neutralized

                // Maker-checker on exception review: maker1 cannot review exception flagged on maker1
                var flagged = dash.Exceptions.First(e => string.Equals(e.FlaggedActor, "maker1", StringComparison.OrdinalIgnoreCase));
                await using (var selfDb = new AppDbContext(opts, makerCtx))
                {
                    var selfSvc = new AuditControlService(selfDb, makerCtx);
                    var selfRev = await selfSvc.ReviewExceptionAsync(new ReviewAuditExceptionRequest(
                        flagged.ExceptionKey, flagged.ExceptionType, flagged.Severity, flagged.BranchId, flagged.RefId, flagged.FlaggedActor, flagged.Summary, "Resolved", "Self resolve"));
                    Assert.False(selfRev.Success);
                    Assert.Equal(403, selfRev.StatusCode);
                }

                // Invalid review status & blank notes rejected (400)
                Assert.Equal(400, (await svc.ReviewExceptionAsync(new ReviewAuditExceptionRequest(
                    flagged.ExceptionKey, flagged.ExceptionType, flagged.Severity, flagged.BranchId, flagged.RefId, flagged.FlaggedActor, flagged.Summary, "BadStatus", "Note"))).StatusCode);
                Assert.Equal(400, (await svc.ReviewExceptionAsync(new ReviewAuditExceptionRequest(
                    flagged.ExceptionKey, flagged.ExceptionType, flagged.Severity, flagged.BranchId, flagged.RefId, flagged.FlaggedActor, flagged.Summary, "Resolved", "   "))).StatusCode);

                // Valid UnderReview -> Resolved workflow preserves original vouchers & appends AuditLog
                var logCountBefore = await db.AuditLogs.CountAsync();
                var r1 = await svc.ReviewExceptionAsync(new ReviewAuditExceptionRequest(
                    flagged.ExceptionKey, flagged.ExceptionType, flagged.Severity, flagged.BranchId, flagged.RefId, flagged.FlaggedActor, flagged.Summary, "UnderReview", "Investigating"));
                var r2 = await svc.ReviewExceptionAsync(new ReviewAuditExceptionRequest(
                    flagged.ExceptionKey, flagged.ExceptionType, flagged.Severity, flagged.BranchId, flagged.RefId, flagged.FlaggedActor, flagged.Summary, "Resolved", "Verified legitimate"));
                Assert.True(r1.Success && r2.Success);
                Assert.Equal("Resolved", r2.Status);
                Assert.Equal(logCountBefore + 2, await db.AuditLogs.CountAsync());

                var afterDash = await svc.GetDashboardAsync(new AuditTrailFilterRequest(ExceptionStatus: "Resolved"));
                var resolvedRow = Assert.Single(afterDash.Exceptions, e => e.ExceptionKey == flagged.ExceptionKey);
                Assert.Equal("auditor1", resolvedRow.ReviewedBy);
                Assert.Contains("Investigating", resolvedRow.ResolutionHistory);
                Assert.Contains("Verified legitimate", resolvedRow.ResolutionHistory);
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task AuditControl_Authorization_BranchIsolation_TenantIsolation_And_Immutability()
    {
        var (isoConn, b1, b2, _, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var adminCtx = new StubTenantContext { UserName = "au-admin", UserRole = AppRoles.Admin };

            await using (var db = new AppDbContext(opts, adminCtx))
            {
                db.AuditLogs.AddRange(
                    new AuditLog { TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, Module = "Loans", Action = "Disbursed", RefId = "LN-1", ActorName = "u1", ActorRole = AppRoles.Manager },
                    new AuditLog { TenantId = DbSeeder.DefaultTenantId, BranchId = b2.Id, Module = "Loans", Action = "Disbursed", RefId = "LN-2", ActorName = "u2", ActorRole = AppRoles.Manager }
                );
                await db.SaveChangesAsync();
            }

            // Cashier is unauthorized (403)
            var cashierCtx = new StubTenantContext { UserName = "c1", UserRole = AppRoles.Cashier, BranchId = b1.Id };
            await using (var db = new AppDbContext(opts, cashierCtx))
            {
                var svc = new AuditControlService(db, cashierCtx);
                Assert.Equal(403, (await svc.GetDashboardAsync(new AuditTrailFilterRequest())).StatusCode);
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.ExportTrailCsvAsync(new AuditTrailFilterRequest()));
            }

            // Branch-locked Manager (BR-01) cannot view BR-02
            var mgrCtx = new StubTenantContext { UserName = "m1", UserRole = AppRoles.Manager, BranchId = b1.Id };
            await using (var db = new AppDbContext(opts, mgrCtx))
            {
                var svc = new AuditControlService(db, mgrCtx);
                Assert.Equal(403, (await svc.GetDashboardAsync(new AuditTrailFilterRequest(BranchId: b2.Id))).StatusCode);

                var own = await svc.GetDashboardAsync(new AuditTrailFilterRequest());
                Assert.True(own.Success);
                Assert.Single(own.TrailRows);
                Assert.Equal("LN-1", own.TrailRows[0].RefId);

                var mvc = new AuditMvcController(svc);
                Assert.IsType<ForbidResult>(await mvc.Index(branchId: b2.Id));

                var api = new AuditController(svc);
                var apiRes = Assert.IsType<ObjectResult>(await api.GetDashboard(b2.Id, null, null, null, null, null));
                Assert.Equal(403, apiRes.StatusCode);
            }

            // Tenant isolation -> other tenant sees 0 rows
            var otherTenantCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserName = "other", UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, otherTenantCtx))
            {
                var svc = new AuditControlService(db, otherTenantCtx);
                var otherDash = await svc.GetDashboardAsync(new AuditTrailFilterRequest());
                Assert.True(otherDash.Success);
                Assert.Empty(otherDash.TrailRows);
            }

            // Verify controller-level [Authorize(Roles)] & no Delete/Edit endpoints on AuditController / AuditMvcController
            var apiAuth = typeof(AuditController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>().Single();
            var mvcAuth = typeof(AuditMvcController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>().Single();
            foreach (var attr in new[] { apiAuth, mvcAuth })
            {
                Assert.DoesNotContain(AppRoles.Cashier, attr.Roles!, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(AppRoles.Member, attr.Roles!, StringComparison.OrdinalIgnoreCase);
                Assert.Contains(AppRoles.Admin, attr.Roles!, StringComparison.OrdinalIgnoreCase);
                Assert.Contains(AppRoles.Manager, attr.Roles!, StringComparison.OrdinalIgnoreCase);
                Assert.Contains(AppRoles.Accountant, attr.Roles!, StringComparison.OrdinalIgnoreCase);
            }

            var declaredMethods = typeof(AuditController).GetMethods(System.Reflection.BindingFlags.DeclaredOnly | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            Assert.DoesNotContain(declaredMethods, m => m.Name.Contains("Delete", StringComparison.OrdinalIgnoreCase) || m.Name.Contains("Update", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }
}
