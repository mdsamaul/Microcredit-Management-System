using System.Text;
using System.Text.RegularExpressions;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public class AuditControlService : IAuditControlService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    private static readonly string[] SensitiveKeywords =
    [
        "revers", "approv", "reject", "write", "delet", "restor",
        "reopen", "discrepan", "denied", "unauthor", "maker-checker",
        "role", "permission", "verify", "disburs"
    ];

    private static readonly Regex SensitiveActionRegex = new(
        string.Join("|", SensitiveKeywords),
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex JsonSecretRegex = new(
        "\"(?<k>[^\"]*(?:password|pwd|passcode|pin|secret|token|apikey|api_key|connectionstring)[^\"]*)\"\\s*:\\s*\"(?<v>[^\"]*)\"",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex KeyValueSecretRegex = new(
        "(?<k>(?:password|pwd|passcode|pin|secret|token|apikey|api_key|connectionstring)\\s*[:=]\\s*)[^\\s,;\"\\}]+|Bearer\\s+[A-Za-z0-9\\-._~+/]+=*",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public AuditControlService(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    private bool IsAuthorizedRole =>
        string.Equals(_tenant.UserRole, AppRoles.Admin, StringComparison.OrdinalIgnoreCase)
        || string.Equals(_tenant.UserRole, AppRoles.Manager, StringComparison.OrdinalIgnoreCase)
        || string.Equals(_tenant.UserRole, AppRoles.Accountant, StringComparison.OrdinalIgnoreCase);

    private bool IsHeadOfficeRole =>
        string.Equals(_tenant.UserRole, AppRoles.Admin, StringComparison.OrdinalIgnoreCase)
        || string.Equals(_tenant.UserRole, AppRoles.Accountant, StringComparison.OrdinalIgnoreCase);

    private bool IsBranchLocked =>
        !IsHeadOfficeRole && _tenant.BranchId.HasValue && _tenant.BranchId.Value != Guid.Empty;

    private bool CanAccessBranch(Guid? branchId) =>
        !IsBranchLocked || !branchId.HasValue || _tenant.BranchId == branchId;

    public static string RedactSensitive(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var redacted = JsonSecretRegex.Replace(input, m => $"\"{m.Groups["k"].Value}\": \"[REDACTED]\"");
        redacted = KeyValueSecretRegex.Replace(redacted, m =>
            m.Groups["k"].Success ? $"{m.Groups["k"].Value}[REDACTED]" : "Bearer [REDACTED]");
        return redacted;
    }

    private static bool IsSensitiveEvent(string action, string? details) =>
        SensitiveActionRegex.IsMatch(action) || SensitiveActionRegex.IsMatch(details ?? string.Empty);

    private IQueryable<AuditLog> BuildFilteredLogsQuery(
        Guid? effectiveBranchId,
        string? moduleFilter,
        string? actorFilter,
        DateOnly? fromDate,
        DateOnly? toDate,
        bool sensitiveOnly,
        string? search)
    {
        var q = _db.AuditLogs.AsNoTracking()
            .Where(a => a.TenantId == _tenant.TenantId);

        if (effectiveBranchId.HasValue)
            q = q.Where(a => a.BranchId == effectiveBranchId.Value || (!IsBranchLocked && a.BranchId == null));

        if (moduleFilter is not null)
            q = q.Where(a => a.Module == moduleFilter);

        if (actorFilter is not null)
            q = q.Where(a => a.ActorName == actorFilter);

        if (fromDate.HasValue)
        {
            var fromUtc = fromDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            q = q.Where(a => a.TimestampUtc >= fromUtc);
        }

        if (toDate.HasValue)
        {
            var toExclusiveUtc = toDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            q = q.Where(a => a.TimestampUtc < toExclusiveUtc);
        }

        if (sensitiveOnly)
        {
            q = q.Where(a =>
                a.Action.Contains("revers") || a.Action.Contains("approv") || a.Action.Contains("reject")
                || a.Action.Contains("write") || a.Action.Contains("delet") || a.Action.Contains("restor")
                || a.Action.Contains("reopen") || a.Action.Contains("discrepan") || a.Action.Contains("denied")
                || a.Action.Contains("unauthor") || a.Action.Contains("maker-checker") || a.Action.Contains("role")
                || a.Action.Contains("permission") || a.Action.Contains("verify") || a.Action.Contains("disburs")
                || (a.Details != null && (a.Details.Contains("revers") || a.Details.Contains("denied")
                    || a.Details.Contains("unauthor") || a.Details.Contains("maker-checker"))));
        }

        if (search is not null)
        {
            q = q.Where(a =>
                a.Action.Contains(search)
                || a.Module.Contains(search)
                || a.ActorName.Contains(search)
                || (a.RefId != null && a.RefId.Contains(search))
                || (a.Details != null && a.Details.Contains(search)));
        }

        return q;
    }

    public async Task<AuditControlDashboardResultDto> GetDashboardAsync(AuditTrailFilterRequest filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim();
        var moduleFilter = string.IsNullOrWhiteSpace(filter.Module) ? null : filter.Module.Trim();
        var actorFilter = string.IsNullOrWhiteSpace(filter.ActorName) ? null : filter.ActorName.Trim();
        var excStatusFilter = string.IsNullOrWhiteSpace(filter.ExceptionStatus) ? null : filter.ExceptionStatus.Trim();

        var tenant = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == _tenant.TenantId, ct);
        var orgName = tenant?.NameEn ?? "Surma Microcredit Management System";

        var branchesQuery = _db.Branches.AsNoTracking().Where(b => b.TenantId == _tenant.TenantId && b.IsActive);
        if (IsBranchLocked)
            branchesQuery = branchesQuery.Where(b => b.Id == _tenant.BranchId!.Value);

        var branches = await branchesQuery
            .OrderBy(b => b.BranchCode)
            .Select(b => new CashBookBranchOptionDto(b.Id, b.BranchCode, b.NameEn))
            .ToListAsync(ct);

        AuditControlDashboardResultDto Fail(int code, string err, Guid? selBranch = null) => new(
            false, err, code, orgName, selBranch, moduleFilter, actorFilter, search,
            filter.FromDate, filter.ToDate, filter.SensitiveOnly, excStatusFilter, IsBranchLocked,
            0, 0, 0, 0, 0, page, pageSize, 0,
            new List<AuditTrailRowDto>(), new List<AuditExceptionRowDto>(), new List<UserActivityReportRowDto>(),
            new List<ReversalAuditRowDto>(), new List<IncompatiblePermissionRowDto>(),
            new List<string>(), new List<string>(), branches);

        if (!IsAuthorizedRole)
            return Fail(403, "You are not authorized to access Internal Control & Audit reports.");

        if (filter.FromDate.HasValue && filter.ToDate.HasValue && filter.FromDate > filter.ToDate)
            return Fail(400, "From date cannot be later than To date.", filter.BranchId);

        Guid? effectiveBranchId = filter.BranchId;
        if (IsBranchLocked)
        {
            if (filter.BranchId.HasValue && filter.BranchId.Value != _tenant.BranchId!.Value)
                return Fail(403, "You are not authorized to view audit logs for another branch.", filter.BranchId);
            effectiveBranchId = _tenant.BranchId!.Value;
        }
        else if (filter.BranchId.HasValue && !branches.Any(b => b.Id == filter.BranchId.Value))
        {
            return Fail(400, "Selected branch was not found or is inactive.", filter.BranchId);
        }

        var branchMap = await _db.Branches.AsNoTracking()
            .Where(b => b.TenantId == _tenant.TenantId)
            .ToDictionaryAsync(b => b.Id, b => b.BranchCode, ct);

        var baseBranchLogs = _db.AuditLogs.AsNoTracking().Where(a => a.TenantId == _tenant.TenantId);
        if (effectiveBranchId.HasValue)
            baseBranchLogs = baseBranchLogs.Where(a => a.BranchId == effectiveBranchId.Value || (!IsBranchLocked && a.BranchId == null));

        var moduleOptions = await baseBranchLogs.Select(a => a.Module).Where(m => m != "").Distinct().OrderBy(m => m).ToListAsync(ct);
        var actorOptions = await baseBranchLogs.Select(a => a.ActorName).Where(n => n != "").Distinct().OrderBy(n => n).ToListAsync(ct);

        var filteredQuery = BuildFilteredLogsQuery(effectiveBranchId, moduleFilter, actorFilter, filter.FromDate, filter.ToDate, filter.SensitiveOnly, search);

        var totalEvents = await filteredQuery.CountAsync(ct);
        var todayStartUtc = DateOnly.FromDateTime(DateTime.UtcNow).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var todayEndUtc = todayStartUtc.AddDays(1);
        var todayEvents = await filteredQuery.CountAsync(a => a.TimestampUtc >= todayStartUtc && a.TimestampUtc < todayEndUtc, ct);
        var distinctActors = await filteredQuery.Select(a => a.ActorName).Distinct().CountAsync(ct);

        var totalPages = totalEvents == 0 ? 0 : (int)Math.Ceiling(totalEvents / (double)pageSize);
        if (totalPages > 0 && page > totalPages)
            page = totalPages;

        var pagedLogs = await filteredQuery
            .OrderByDescending(a => a.TimestampUtc)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var trailRows = pagedLogs.Select(a =>
        {
            var isSens = IsSensitiveEvent(a.Action, a.Details);
            var brCode = a.BranchId.HasValue && branchMap.TryGetValue(a.BranchId.Value, out var bc) ? bc : "HQ";
            return new AuditTrailRowDto(
                a.Id,
                a.TimestampUtc,
                a.Module,
                a.Action,
                a.RefId,
                RedactSensitive(a.Details),
                a.BranchId,
                brCode,
                a.ActorName,
                a.ActorRole,
                isSens);
        }).ToList();

        var activitySample = await filteredQuery
            .OrderByDescending(a => a.TimestampUtc)
            .Take(5000)
            .Select(a => new { a.ActorName, a.ActorRole, a.Action, a.Details, a.TimestampUtc })
            .ToListAsync(ct);

        var sensitiveEvents = activitySample.Count(a => IsSensitiveEvent(a.Action, a.Details));
        var userActivity = activitySample
            .GroupBy(a => new { a.ActorName, a.ActorRole })
            .Select(g => new UserActivityReportRowDto(
                g.Key.ActorName,
                g.Key.ActorRole,
                g.Count(),
                g.Count(x => IsSensitiveEvent(x.Action, x.Details)),
                g.Max(x => x.TimestampUtc)))
            .OrderByDescending(u => u.TotalEvents)
            .ToList();

        // Reversal & Adjustment Report
        var revQuery = _db.Vouchers.AsNoTracking()
            .Where(v => v.TenantId == _tenant.TenantId && (v.Status == VoucherStatus.Reversed || v.ReversedVoucherId != null));
        if (effectiveBranchId.HasValue)
            revQuery = revQuery.Where(v => v.BranchId == effectiveBranchId.Value);
        if (filter.FromDate.HasValue)
            revQuery = revQuery.Where(v => v.PostingDate >= filter.FromDate.Value);
        if (filter.ToDate.HasValue)
            revQuery = revQuery.Where(v => v.PostingDate <= filter.ToDate.Value);

        var revVouchers = await revQuery
            .OrderByDescending(v => v.PostingDate)
            .ThenByDescending(v => v.CreatedAtUtc)
            .Take(200)
            .ToListAsync(ct);

        var reversalReport = revVouchers.Select(v => new ReversalAuditRowDto(
            v.Id,
            v.VoucherNo,
            v.PostingDate,
            branchMap.TryGetValue(v.BranchId, out var bc) ? bc : "-",
            v.TotalDebit,
            v.Status.ToString(),
            v.PostedBy,
            RedactSensitive(v.ReversalReason),
            RedactSensitive(v.Narration)))
            .ToList();

        var (authoritativeExceptions, incompatiblePerms) = await ComputeAuthoritativeExceptionsAsync(effectiveBranchId, branchMap, ct);

        var reviewMap = await _db.AuditExceptionReviews.AsNoTracking()
            .Where(r => r.TenantId == _tenant.TenantId)
            .ToDictionaryAsync(r => r.ExceptionKey, ct);

        var exceptions = authoritativeExceptions
            .Select(e =>
            {
                reviewMap.TryGetValue(e.Key, out var rev);
                var status = rev?.Status.ToString() ?? AuditReviewStatus.Open.ToString();
                var brCode = e.BranchId.HasValue && branchMap.TryGetValue(e.BranchId.Value, out var bc) ? bc : "HQ";
                return new AuditExceptionRowDto(
                    e.Key,
                    e.Type,
                    e.Severity,
                    e.BranchId,
                    brCode,
                    e.RefId,
                    e.Actor,
                    e.Summary,
                    status,
                    rev?.ReviewedBy,
                    rev?.ReviewedAtUtc,
                    RedactSensitive(rev?.ReviewNotes),
                    RedactSensitive(rev?.ResolutionHistory));
            })
            .Where(e => excStatusFilter is null || string.Equals(e.Status, excStatusFilter, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var openExceptionsCount = exceptions.Count(e => e.Status != nameof(AuditReviewStatus.Resolved));

        return new AuditControlDashboardResultDto(
            true, null, 200, orgName, effectiveBranchId, moduleFilter, actorFilter, search,
            filter.FromDate, filter.ToDate, filter.SensitiveOnly, excStatusFilter, IsBranchLocked,
            totalEvents, todayEvents, distinctActors, sensitiveEvents, openExceptionsCount,
            page, pageSize, totalPages,
            trailRows, exceptions, userActivity, reversalReport, incompatiblePerms,
            moduleOptions, actorOptions, branches);
    }

    private sealed record AuthoritativeException(
        string Key,
        string Type,
        string Severity,
        Guid? BranchId,
        string? RefId,
        string? Actor,
        string Summary);

    private async Task<(List<AuthoritativeException> Exceptions, List<IncompatiblePermissionRowDto> IncompatiblePerms)> ComputeAuthoritativeExceptionsAsync(
        Guid? effectiveBranchId,
        Dictionary<Guid, string> branchMap,
        CancellationToken ct)
    {
        var rawExceptions = new List<AuthoritativeException>();

        // 1. Repeated Reversals & Same-Actor Reversals: attribute to actual REVERSING JV (ReversedVoucherId != null)
        var reversingQuery = _db.Vouchers.AsNoTracking()
            .Where(v => v.TenantId == _tenant.TenantId && v.ReversedVoucherId != null && v.Status == VoucherStatus.Posted);
        if (effectiveBranchId.HasValue)
            reversingQuery = reversingQuery.Where(v => v.BranchId == effectiveBranchId.Value);

        var reversingVouchers = await reversingQuery
            .OrderByDescending(v => v.PostingDate)
            .ThenByDescending(v => v.CreatedAtUtc)
            .Take(500)
            .ToListAsync(ct);

        foreach (var g in reversingVouchers
                     .GroupBy(v => new { v.PostedBy, v.PostingDate, v.BranchId })
                     .Where(g => g.Count() >= 2))
        {
            rawExceptions.Add(new AuthoritativeException(
                $"REV-REPEAT-{g.Key.BranchId:N}-{g.Key.PostingDate:yyyyMMdd}-{g.Key.PostedBy}",
                "Repeated Reversal",
                "High",
                g.Key.BranchId,
                string.Join(", ", g.Select(x => x.VoucherNo).Take(3)),
                g.Key.PostedBy,
                $"{g.Count()} voucher reversals posted by '{g.Key.PostedBy}' on {g.Key.PostingDate:yyyy-MM-dd}."));
        }

        var origIds = reversingVouchers.Select(v => v.ReversedVoucherId!.Value).Distinct().ToList();
        if (origIds.Count > 0)
        {
            var origMap = await _db.Vouchers.AsNoTracking()
                .Where(v => v.TenantId == _tenant.TenantId && origIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id, v => v.PostedBy, ct);
            foreach (var rev in reversingVouchers)
            {
                if (origMap.TryGetValue(rev.ReversedVoucherId!.Value, out var origActor) &&
                    string.Equals(origActor, rev.PostedBy, StringComparison.OrdinalIgnoreCase))
                {
                    rawExceptions.Add(new AuthoritativeException(
                        $"SOD-VCH-REV-{rev.Id:N}",
                        "Self-Approval Anomaly",
                        "High",
                        rev.BranchId,
                        rev.VoucherNo,
                        rev.PostedBy,
                        $"Reversing voucher {rev.VoucherNo} was posted by original maker '{rev.PostedBy}'."));
                }
            }
        }

        // 2. Duplicate financial ReferenceNo across non-reversed, non-reversing Vouchers
        var dupRefsQuery = _db.Vouchers.AsNoTracking()
            .Where(v => v.TenantId == _tenant.TenantId
                && v.ReferenceNo != null
                && v.ReferenceNo != ""
                && v.Status != VoucherStatus.Reversed
                && v.ReversedVoucherId == null);
        if (effectiveBranchId.HasValue)
            dupRefsQuery = dupRefsQuery.Where(v => v.BranchId == effectiveBranchId.Value);

        var dupRefs = await dupRefsQuery
            .GroupBy(v => v.ReferenceNo!)
            .Where(g => g.Count() > 1)
            .Select(g => new { Ref = g.Key, Count = g.Count(), FirstBranch = g.Min(x => x.BranchId), FirstActor = g.Min(x => x.PostedBy) })
            .Take(50)
            .ToListAsync(ct);

        foreach (var d in dupRefs)
        {
            rawExceptions.Add(new AuthoritativeException(
                $"DUP-REF-{d.Ref}",
                "Duplicate Reference",
                "Medium",
                d.FirstBranch,
                d.Ref,
                d.FirstActor,
                $"Reference number '{d.Ref}' appears on {d.Count} vouchers."));
        }

        // 3. Same-actor maker-checker anomalies on Reschedules / WriteOffs
        var selfResched = await _db.LoanRescheduleRequests.AsNoTracking()
            .Where(r => r.TenantId == _tenant.TenantId && r.ReviewedByName != null && r.RequestedByName == r.ReviewedByName
                && (!effectiveBranchId.HasValue || r.BranchId == effectiveBranchId.Value))
            .Take(50)
            .ToListAsync(ct);
        foreach (var r in selfResched)
        {
            rawExceptions.Add(new AuthoritativeException(
                $"SOD-RESCHED-{r.Id:N}",
                "Self-Approval Anomaly",
                "High",
                r.BranchId,
                r.RequestCode,
                r.RequestedByName,
                $"Loan reschedule request {r.RequestCode} was both requested and reviewed by '{r.RequestedByName}'."));
        }

        var selfWriteOff = await _db.LoanWriteOffRequests.AsNoTracking()
            .Where(r => r.TenantId == _tenant.TenantId && r.ApprovedByName != null && r.RequestedByName == r.ApprovedByName
                && (!effectiveBranchId.HasValue || r.BranchId == effectiveBranchId.Value))
            .Take(50)
            .ToListAsync(ct);
        foreach (var r in selfWriteOff)
        {
            rawExceptions.Add(new AuthoritativeException(
                $"SOD-WRITEOFF-{r.Id:N}",
                "Self-Approval Anomaly",
                "High",
                r.BranchId,
                r.RequestCode,
                r.RequestedByName,
                $"Loan write-off request {r.RequestCode} was both requested and approved by '{r.RequestedByName}'."));
        }

        // 4. Incompatible Permission Combinations (Segregation of Duties)
        var rolePerms = await _db.RolePermissions.AsNoTracking()
            .Where(r => r.TenantId == _tenant.TenantId && r.CanView)
            .ToListAsync(ct);

        var incompatiblePerms = new List<IncompatiblePermissionRowDto>();
        foreach (var grp in rolePerms.GroupBy(r => r.RoleName))
        {
            if (string.Equals(grp.Key, AppRoles.Admin, StringComparison.OrdinalIgnoreCase))
                continue;

            var keys = grp.Select(x => x.ModuleKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var hasMakerOps = keys.Contains("accounting.vouchers") || keys.Contains("loans.disbursement") || keys.Contains("savings.withdrawal");
            var hasAdminOrApproval = keys.Contains("admin.access") || keys.Contains("admin.users") || keys.Contains("loans.approval");
            if (hasMakerOps && hasAdminOrApproval)
            {
                var desc = $"Role '{grp.Key}' holds both transaction-maker permissions and admin/approval privileges.";
                incompatiblePerms.Add(new IncompatiblePermissionRowDto(grp.Key, "SOD-001", desc));
                rawExceptions.Add(new AuthoritativeException(
                    $"SOD-PERM-{grp.Key}",
                    "Incompatible Permissions",
                    "Medium",
                    null,
                    grp.Key,
                    null,
                    desc));
            }
        }

        // 5. Denied / Failed / Unauthorized audit events
        var secLogsQuery = _db.AuditLogs.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId
                && (l.Action.Contains("Denied") || l.Action.Contains("Unauthorized")
                    || (l.Details != null && l.Details.Contains("Maker-checker"))));
        if (effectiveBranchId.HasValue)
            secLogsQuery = secLogsQuery.Where(l => l.BranchId == effectiveBranchId.Value || (!IsBranchLocked && l.BranchId == null));

        var secLogs = await secLogsQuery
            .OrderByDescending(l => l.TimestampUtc)
            .Take(50)
            .ToListAsync(ct);

        foreach (var a in secLogs)
        {
            rawExceptions.Add(new AuthoritativeException(
                $"SEC-LOG-{a.Id:N}",
                "Access / Control Alert",
                "Medium",
                a.BranchId,
                a.RefId,
                a.ActorName,
                $"{a.Action}: {RedactSensitive(a.Details)}"));
        }

        return (rawExceptions, incompatiblePerms);
    }

    public async Task<byte[]> ExportTrailCsvAsync(AuditTrailFilterRequest filter, CancellationToken ct = default)
    {
        if (!IsAuthorizedRole)
            throw new UnauthorizedAccessException("You are not authorized to export audit logs.");

        if (filter.FromDate.HasValue && filter.ToDate.HasValue && filter.FromDate > filter.ToDate)
            throw new ArgumentException("From date cannot be later than To date.");

        Guid? effectiveBranchId = filter.BranchId;
        if (IsBranchLocked)
        {
            if (filter.BranchId.HasValue && filter.BranchId.Value != _tenant.BranchId!.Value)
                throw new UnauthorizedAccessException("You are not authorized to export audit logs for another branch.");
            effectiveBranchId = _tenant.BranchId!.Value;
        }

        var branchMap = await _db.Branches.AsNoTracking()
            .Where(b => b.TenantId == _tenant.TenantId)
            .ToDictionaryAsync(b => b.Id, b => b.BranchCode, ct);

        var search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim();
        var moduleFilter = string.IsNullOrWhiteSpace(filter.Module) ? null : filter.Module.Trim();
        var actorFilter = string.IsNullOrWhiteSpace(filter.ActorName) ? null : filter.ActorName.Trim();

        var query = BuildFilteredLogsQuery(effectiveBranchId, moduleFilter, actorFilter, filter.FromDate, filter.ToDate, filter.SensitiveOnly, search)
            .OrderByDescending(a => a.TimestampUtc)
            .ThenByDescending(a => a.Id);

        var sb = new StringBuilder();
        sb.AppendLine("TimestampUtc,Module,Action,Reference,Details,Branch,Actor,Role,Sensitive");

        const int batchSize = 500;
        const int maxExportRows = 50_000;
        var offset = 0;

        while (offset < maxExportRows)
        {
            var batch = await query.Skip(offset).Take(batchSize).ToListAsync(ct);
            if (batch.Count == 0)
                break;

            foreach (var a in batch)
            {
                var isSens = IsSensitiveEvent(a.Action, a.Details);
                var brCode = a.BranchId.HasValue && branchMap.TryGetValue(a.BranchId.Value, out var bc) ? bc : "HQ";
                sb.AppendLine(string.Join(",",
                    CsvCell(a.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss")),
                    CsvCell(a.Module),
                    CsvCell(a.Action),
                    CsvCell(a.RefId ?? string.Empty),
                    CsvCell(RedactSensitive(a.Details)),
                    CsvCell(brCode),
                    CsvCell(a.ActorName),
                    CsvCell(a.ActorRole),
                    CsvCell(isSens ? "Yes" : "No")));
            }

            if (batch.Count < batchSize)
                break;
            offset += batchSize;
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    public async Task<AuditReviewOperationResultDto> ReviewExceptionAsync(ReviewAuditExceptionRequest request, CancellationToken ct = default)
    {
        if (!IsAuthorizedRole)
            return new AuditReviewOperationResultDto(false, "You are not authorized to review audit exceptions.", 403);

        var key = (request.ExceptionKey ?? string.Empty).Trim();
        var notes = (request.ReviewNotes ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(key) || key.Length > 120)
            return new AuditReviewOperationResultDto(false, "Exception key is required.", 400);

        if (string.IsNullOrWhiteSpace(notes) || notes.Length > 1000)
            return new AuditReviewOperationResultDto(false, "Review notes are required (max 1000 characters).", 400);

        if (!Enum.TryParse<AuditReviewStatus>(request.NewStatus?.Trim(), ignoreCase: true, out var targetStatus))
            return new AuditReviewOperationResultDto(false, "Review status must be Open, UnderReview, or Resolved.", 400);

        var branchMap = await _db.Branches.AsNoTracking()
            .Where(b => b.TenantId == _tenant.TenantId)
            .ToDictionaryAsync(b => b.Id, b => b.BranchCode, ct);

        // Always resolve exception metadata from authoritative server-side records (never trust client payload)
        var (allAuthExceptions, _) = await ComputeAuthoritativeExceptionsAsync(effectiveBranchId: null, branchMap, ct);
        var authEx = allAuthExceptions.FirstOrDefault(e => string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase));
        if (authEx is null)
            return new AuditReviewOperationResultDto(false, "Audit exception was not found or is no longer active.", 404);

        if (!CanAccessBranch(authEx.BranchId))
            return new AuditReviewOperationResultDto(false, "You are not authorized to review exceptions for another branch.", 403);

        var actor = _tenant.UserName ?? "system";
        if (!string.IsNullOrWhiteSpace(authEx.Actor) &&
            string.Equals(authEx.Actor.Trim(), actor, StringComparison.OrdinalIgnoreCase))
        {
            return new AuditReviewOperationResultDto(false, "Maker-checker violation: you cannot review an exception flagged on your own activity.", 403);
        }

        var existing = await _db.AuditExceptionReviews
            .FirstOrDefaultAsync(r => r.TenantId == _tenant.TenantId && r.ExceptionKey == authEx.Key, ct);

        var now = DateTime.UtcNow;
        var cleanNotes = RedactSensitive(notes);
        var historyLine = $"[{now:yyyy-MM-dd HH:mm} UTC] {actor} -> {targetStatus}: {cleanNotes}";

        if (existing is null)
        {
            existing = new AuditExceptionReview
            {
                TenantId = _tenant.TenantId,
                ExceptionKey = authEx.Key,
                ExceptionType = authEx.Type,
                Severity = authEx.Severity,
                BranchId = authEx.BranchId,
                RefId = authEx.RefId,
                FlaggedActor = authEx.Actor,
                Summary = authEx.Summary.Length > 500 ? authEx.Summary[..500] : authEx.Summary,
                Status = targetStatus,
                ReviewedBy = actor,
                ReviewedAtUtc = now,
                ReviewNotes = cleanNotes,
                ResolutionHistory = historyLine.Length > 4000 ? historyLine[..4000] : historyLine
            };
            _db.AuditExceptionReviews.Add(existing);
        }
        else
        {
            existing.Status = targetStatus;
            existing.ReviewedBy = actor;
            existing.ReviewedAtUtc = now;
            existing.ReviewNotes = cleanNotes;
            var combined = string.IsNullOrWhiteSpace(existing.ResolutionHistory)
                ? historyLine
                : $"{existing.ResolutionHistory}\n{historyLine}";
            existing.ResolutionHistory = combined.Length > 4000 ? combined[^4000..] : combined;
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = authEx.BranchId,
            Module = "Internal Control & Audit",
            Action = $"Reviewed Audit Exception ({targetStatus})",
            RefId = authEx.RefId ?? authEx.Key,
            ActorName = actor,
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Exception {authEx.Key} set to {targetStatus}: {cleanNotes}"
        });

        try
        {
            await _db.SaveChangesAsync(ct);
            return new AuditReviewOperationResultDto(true, null, 200, targetStatus.ToString());
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            return new AuditReviewOperationResultDto(false, "Concurrent review conflict on this exception. Please refresh and retry.", 409);
        }
    }

    private static bool IsUniqueConstraintViolation(Exception ex)
    {
        for (var cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is SqlException sqlEx && (sqlEx.Number == 2601 || sqlEx.Number == 2627))
                return true;
        }
        return false;
    }

    private static string CsvCell(string value)
    {
        var clean = value ?? string.Empty;
        if (clean.Length > 0 && clean[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            clean = "'" + clean;
        return $"\"{clean.Replace("\"", "\"\"")}\"";
    }
}
