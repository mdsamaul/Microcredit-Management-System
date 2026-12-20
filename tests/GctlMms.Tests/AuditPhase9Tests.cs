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
    public async Task AuditControl_ExceptionDetection_ReversalAttribution_JsonRedaction_And_AuthoritativeReview()
    {
        var (isoConn, b1, b2, cash1010, cap3010) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var makerCtx = new StubTenantContext { UserName = "maker1", UserRole = AppRoles.Accountant };
            var checkerCtx = new StubTenantContext { UserName = "checker1", UserRole = AppRoles.Admin };

            await using (var db = new AppDbContext(opts, makerCtx))
            {
                var accSvc = new AccountingService(db, makerCtx);

                // Two vouchers posted on different dates by maker1, both reversed on today's date by checker1
                var v1 = await accSvc.PostVoucherAsync(new CreateVoucherRequest(
                    b1.Id, VoucherType.JV, new DateOnly(2026, 12, 1), "Entry 1", "REF-101",
                    new List<VoucherLineInput> { new(cash1010.Id, 1000m, 0m, "Dr"), new(cap3010.Id, 0m, 1000m, "Cr") }));
                var v2 = await accSvc.PostVoucherAsync(new CreateVoucherRequest(
                    b1.Id, VoucherType.JV, new DateOnly(2026, 12, 5), "Entry 2", "REF-102",
                    new List<VoucherLineInput> { new(cash1010.Id, 2000m, 0m, "Dr"), new(cap3010.Id, 0m, 2000m, "Cr") }));
                Assert.True(v1.Success && v2.Success);

                await using var revDb = new AppDbContext(opts, checkerCtx);
                var revSvc = new AccountingService(revDb, checkerCtx);
                Assert.True((await revSvc.ReverseVoucherAsync(v1.VoucherId!.Value, new ReverseVoucherRequest("Rev 1"))).Success);
                Assert.True((await revSvc.ReverseVoucherAsync(v2.VoucherId!.Value, new ReverseVoucherRequest("Rev 2"))).Success);

                // Seed legacy duplicate ReferenceNo in BR-02
                db.Vouchers.AddRange(
                    new Voucher { TenantId = DbSeeder.DefaultTenantId, BranchId = b2.Id, VoucherNo = "JV-2026-8001", VoucherType = VoucherType.JV, PostingDate = new DateOnly(2026, 12, 2), Narration = "Dup 1", ReferenceNo = "DUP-LEGACY", TotalDebit = 100m, TotalCredit = 100m, Status = VoucherStatus.Posted, PostedBy = "legacy-u" },
                    new Voucher { TenantId = DbSeeder.DefaultTenantId, BranchId = b2.Id, VoucherNo = "JV-2026-8002", VoucherType = VoucherType.JV, PostingDate = new DateOnly(2026, 12, 3), Narration = "Dup 2", ReferenceNo = "DUP-LEGACY", TotalDebit = 100m, TotalCredit = 100m, Status = VoucherStatus.Posted, PostedBy = "legacy-u" }
                );

                // Seed LoanRescheduleRequest & LoanWriteOffRequest self-approval anomalies
                var mId = Guid.NewGuid();
                var lId = Guid.NewGuid();
                db.Members.Add(new Member { Id = mId, TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, MemberCode = "M-1", FullName = "Test", FullNameBn = "টেস্ট", Phone = "01700000000" });
                db.LoanProducts.Add(new LoanProduct { TenantId = DbSeeder.DefaultTenantId, Code = "LP-1", NameEn = "Prod", NameBn = "প্রোড" });
                await db.SaveChangesAsync();
                var lpId = await db.LoanProducts.Select(p => p.Id).FirstAsync();
                db.Loans.Add(new Loan { Id = lId, TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, MemberId = mId, LoanProductId = lpId, LoanCode = "LN-9001" });
                db.LoanRescheduleRequests.Add(new LoanRescheduleRequest { TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, LoanId = lId, MemberId = mId, RequestCode = "RS-001", Reason = "Test", RequestedByName = "selfmgr", ReviewedByName = "selfmgr" });
                db.LoanWriteOffRequests.Add(new LoanWriteOffRequest { TenantId = DbSeeder.DefaultTenantId, BranchId = b1.Id, LoanId = lId, MemberId = mId, RequestCode = "WO-001", Reason = "Test", RequestedByName = "selfmgr", ApprovedByName = "selfmgr" });

                // Incompatible RolePermissions (Cashier with accounting.vouchers + admin.access)
                db.RolePermissions.AddRange(
                    new RolePermission { TenantId = DbSeeder.DefaultTenantId, RoleName = AppRoles.Cashier, ModuleKey = "accounting.vouchers", ModuleTitle = "Vouchers", CanView = true },
                    new RolePermission { TenantId = DbSeeder.DefaultTenantId, RoleName = AppRoles.Cashier, ModuleKey = "admin.access", ModuleTitle = "Access Control", CanView = true }
                );

                // AuditLog with JSON-nested secrets, plain key=val secrets, and CSV formula prefix
                db.AuditLogs.Add(new AuditLog
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    BranchId = b2.Id,
                    Module = "Security",
                    Action = "=CMD|Denied Access",
                    RefId = "SEC-1",
                    ActorName = "maker1",
                    ActorRole = AppRoles.Accountant,
                    Details = "{\"user\":\"maker1\",\"auth\":{\"password\":\"MySecret123!\",\"access_token\":\"tok_xyz_999\",\"pin\":\"4321\"}} Bearer abc.def.ghi"
                });

                await db.SaveChangesAsync();
            }

            var auditorCtx = new StubTenantContext { UserName = "auditor1", UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, auditorCtx))
            {
                var svc = new AuditControlService(db, auditorCtx);
                var dash = await svc.GetDashboardAsync(new AuditTrailFilterRequest());
                Assert.True(dash.Success);

                // Repeated Reversal attributed to actual reversing actor 'checker1', NOT 'maker1'!
                var repRevEx = Assert.Single(dash.Exceptions, e => e.ExceptionType == "Repeated Reversal");
                Assert.Equal("checker1", repRevEx.FlaggedActor);

                Assert.Contains(dash.Exceptions, e => e.ExceptionType == "Duplicate Reference" && e.RefId == "DUP-LEGACY");
                Assert.Contains(dash.Exceptions, e => e.ExceptionType == "Self-Approval Anomaly" && e.RefId == "RS-001");
                Assert.Contains(dash.Exceptions, e => e.ExceptionType == "Self-Approval Anomaly" && e.RefId == "WO-001");
                Assert.Contains(dash.Exceptions, e => e.ExceptionType == "Incompatible Permissions");
                Assert.Contains(dash.Exceptions, e => e.ExceptionType == "Access / Control Alert" && e.RefId == "SEC-1");

                // JSON & Bearer secret redaction verified
                var secRow = dash.TrailRows.First(r => r.RefId == "SEC-1");
                Assert.DoesNotContain("MySecret123!", secRow.Details);
                Assert.DoesNotContain("tok_xyz_999", secRow.Details);
                Assert.DoesNotContain("4321", secRow.Details);
                Assert.DoesNotContain("abc.def.ghi", secRow.Details);
                Assert.Contains("\"user\":\"maker1\"", secRow.Details);
                Assert.Contains("[REDACTED]", secRow.Details);

                // Forged / nonexistent ExceptionKey returns 404
                var forged = await svc.ReviewExceptionAsync(new ReviewAuditExceptionRequest("FORGED-KEY-999", "Resolved", "Fake"));
                Assert.False(forged.Success);
                Assert.Equal(404, forged.StatusCode);

                // Authoritative self-review prevention: checker1 cannot review Repeated Reversal flagged on checker1
                await using (var chkDb = new AppDbContext(opts, checkerCtx))
                {
                    var chkSvc = new AuditControlService(chkDb, checkerCtx);
                    var selfRev = await chkSvc.ReviewExceptionAsync(new ReviewAuditExceptionRequest(repRevEx.ExceptionKey, "Resolved", "Self resolve"));
                    Assert.False(selfRev.Success);
                    Assert.Equal(403, selfRev.StatusCode);
                }

                // Cross-branch review prevention: Manager locked to BR-01 cannot review SEC-1 in BR-02
                var secEx = dash.Exceptions.First(e => e.RefId == "SEC-1");
                var br1MgrCtx = new StubTenantContext { UserName = "mgr-br1", UserRole = AppRoles.Manager, BranchId = b1.Id };
                await using (var mgrDb = new AppDbContext(opts, br1MgrCtx))
                {
                    var mgrSvc = new AuditControlService(mgrDb, br1MgrCtx);
                    var crossRev = await mgrSvc.ReviewExceptionAsync(new ReviewAuditExceptionRequest(secEx.ExceptionKey, "Resolved", "Cross branch"));
                    Assert.False(crossRev.Success);
                    Assert.Equal(403, crossRev.StatusCode);
                }

                // Valid UnderReview -> Resolved workflow
                var logCountBefore = await db.AuditLogs.CountAsync();
                var r1 = await svc.ReviewExceptionAsync(new ReviewAuditExceptionRequest(secEx.ExceptionKey, "UnderReview", "Investigating"));
                var r2 = await svc.ReviewExceptionAsync(new ReviewAuditExceptionRequest(secEx.ExceptionKey, "Resolved", "Verified legitimate"));
                Assert.True(r1.Success && r2.Success);
                Assert.Equal("Resolved", r2.Status);
                Assert.Equal(logCountBefore + 2, await db.AuditLogs.CountAsync());
            }
        }
        finally
        {
            await DropLocalDbAsync(isoConn);
        }
    }

    [Fact]
    public async Task AuditControl_LargeCsvExportOver100Rows_And_ConcurrentFirstTimeReviewSafety()
    {
        var (isoConn, b1, _, _, _) = await CreateIsolatedLocalDbAsync();
        try
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(isoConn).Options;
            var adminCtx = new StubTenantContext { UserName = "au-admin", UserRole = AppRoles.Admin };

            await using (var db = new AppDbContext(opts, adminCtx))
            {
                for (var i = 1; i <= 135; i++)
                {
                    db.AuditLogs.Add(new AuditLog
                    {
                        TenantId = DbSeeder.DefaultTenantId,
                        BranchId = b1.Id,
                        Module = "Collections",
                        Action = i == 1 ? "=1+1Formula" : "Posted Receipt",
                        RefId = $"RC-{i:D4}",
                        ActorName = "collector1",
                        ActorRole = AppRoles.Cashier,
                        Details = $"Collected installment #{i}",
                        TimestampUtc = DateTime.UtcNow.AddMinutes(-i)
                    });
                }

                // Seed a Denied security alert for concurrent review test
                db.AuditLogs.Add(new AuditLog
                {
                    TenantId = DbSeeder.DefaultTenantId,
                    BranchId = b1.Id,
                    Module = "Security",
                    Action = "Denied Access",
                    RefId = "CONC-1",
                    ActorName = "baduser",
                    ActorRole = AppRoles.Cashier,
                    Details = "Unauthorized attempt"
                });
                await db.SaveChangesAsync();

                var svc = new AuditControlService(db, adminCtx);
                var csvBytes = await svc.ExportTrailCsvAsync(new AuditTrailFilterRequest());
                var csvLines = Encoding.UTF8.GetString(csvBytes)
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries);

                // Header + 136 data rows (proves >100 rows are NOT truncated!)
                Assert.Equal(137, csvLines.Length);
                Assert.Contains("'=1+1Formula", string.Join("\n", csvLines));

                var dash = await svc.GetDashboardAsync(new AuditTrailFilterRequest());
                var targetEx = Assert.Single(dash.Exceptions, e => e.RefId == "CONC-1");

                // Concurrent first-time reviews on the same ExceptionKey: 1 succeeds, any unique conflict returns 409 (never 500)
                async Task<AuditReviewOperationResultDto> ConcurrentReview(int idx)
                {
                    var ctx = new StubTenantContext { UserName = $"aud-{idx}", UserRole = AppRoles.Admin };
                    await using var cdb = new AppDbContext(opts, ctx);
                    var csvc = new AuditControlService(cdb, ctx);
                    return await csvc.ReviewExceptionAsync(new ReviewAuditExceptionRequest(targetEx.ExceptionKey, "UnderReview", $"Concurrent review {idx}"));
                }

                var results = await Task.WhenAll(ConcurrentReview(1), ConcurrentReview(2));
                Assert.All(results, r => Assert.True(r.Success || r.StatusCode == 409));
                Assert.Contains(results, r => r.Success);
                Assert.Equal(1, await db.AuditExceptionReviews.CountAsync(r => r.ExceptionKey == targetEx.ExceptionKey));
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

            var cashierCtx = new StubTenantContext { UserName = "c1", UserRole = AppRoles.Cashier, BranchId = b1.Id };
            await using (var db = new AppDbContext(opts, cashierCtx))
            {
                var svc = new AuditControlService(db, cashierCtx);
                Assert.Equal(403, (await svc.GetDashboardAsync(new AuditTrailFilterRequest())).StatusCode);
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.ExportTrailCsvAsync(new AuditTrailFilterRequest()));
            }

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

            var otherTenantCtx = new StubTenantContext { TenantId = Guid.NewGuid(), UserName = "other", UserRole = AppRoles.Admin };
            await using (var db = new AppDbContext(opts, otherTenantCtx))
            {
                var svc = new AuditControlService(db, otherTenantCtx);
                var otherDash = await svc.GetDashboardAsync(new AuditTrailFilterRequest());
                Assert.True(otherDash.Success);
                Assert.Empty(otherDash.TrailRows);
            }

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
