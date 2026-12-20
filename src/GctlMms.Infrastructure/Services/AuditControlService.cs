using System.Text;
using System.Text.RegularExpressions;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public partial class AuditControlService : IAuditControlService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    private static readonly Regex SensitiveActionRegex = new(
        "revers|approv|reject|write|delet|restor|reopen|discrepan|denied|unauthor|maker-checker|role|permission|verify|disburs",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SensitiveDataRegex = new(
        @"(password|pwd|passcode|pin|secret|token|apikey|api_key|connectionstring)\s*[:=]\s*[^\s,;]+|Bearer\s+[A-Za-z0-9\-._~+/]+=*",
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

        return SensitiveDataRegex.Replace(input, m =>
        {
            var idx = m.Value.IndexOfAny([':', '=']);
            if (idx > 0)
                return $"{m.Value[..(idx + 1)]}[REDACTED]";
            return "Bearer [REDACTED]";
        });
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

        var allLogsQuery = _db.AuditLogs.AsNoTracking()
            .Where(a => a.TenantId == _tenant.TenantId);

        if (effectiveBranchId.HasValue)
            allLogsQuery = allLogsQuery.Where(a => a.BranchId == effectiveBranchId.Value || (!IsBranchLocked && a.BranchId == null));

        var allLogs = await allLogsQuery
            .OrderByDescending(a => a.TimestampUtc)
            .Take(2000)
            .ToListAsync(ct);

        var moduleOptions = allLogs.Select(a => a.Module).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct().OrderBy(m => m).ToList();
        var actorOptions = allLogs.Select(a => a.ActorName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().OrderBy(n => n).ToList();

        IEnumerable<AuditLog> filtered = allLogs;
        if (moduleFilter is not null)
            filtered = filtered.Where(a => string.Equals(a.Module, moduleFilter, StringComparison.OrdinalIgnoreCase));
        if (actorFilter is not null)
            filtered = filtered.Where(a => string.Equals(a.ActorName, actorFilter, StringComparison.OrdinalIgnoreCase));
        if (filter.FromDate.HasValue)
            filtered = filtered.Where(a => DateOnly.FromDateTime(a.TimestampUtc) >= filter.FromDate.Value);
        if (filter.ToDate.HasValue)
            filtered = filtered.Where(a => DateOnly.FromDateTime(a.TimestampUtc) <= filter.ToDate.Value);
        if (filter.SensitiveOnly)
            filtered = filtered.Where(a => SensitiveActionRegex.IsMatch(a.Action) || SensitiveActionRegex.IsMatch(a.Details ?? string.Empty));
        if (search is not null)
        {
            filtered = filtered.Where(a =>
                a.Action.Contains(search, StringComparison.OrdinalIgnoreCase)
                || a.Module.Contains(search, StringComparison.OrdinalIgnoreCase)
                || a.ActorName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (a.RefId != null && a.RefId.Contains(search, StringComparison.OrdinalIgnoreCase))
                || (a.Details != null && a.Details.Contains(search, StringComparison.OrdinalIgnoreCase)));
        }

        var matchedLogs = filtered.ToList();
        var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        var totalEvents = matchedLogs.Count;
        var todayEvents = matchedLogs.Count(a => DateOnly.FromDateTime(a.TimestampUtc) == todayUtc);
        var distinctActors = matchedLogs.Select(a => a.ActorName).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var sensitiveEvents = matchedLogs.Count(a => SensitiveActionRegex.IsMatch(a.Action) || SensitiveActionRegex.IsMatch(a.Details ?? string.Empty));

        var totalPages = totalEvents == 0 ? 0 : (int)Math.Ceiling(totalEvents / (double)pageSize);
        if (totalPages > 0 && page > totalPages)
            page = totalPages;

        var trailRows = matchedLogs
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a =>
            {
                var isSens = SensitiveActionRegex.IsMatch(a.Action) || SensitiveActionRegex.IsMatch(a.Details ?? string.Empty);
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
            })
            .ToList();

        var userActivity = matchedLogs
            .GroupBy(a => new { a.ActorName, a.ActorRole })
            .Select(g => new UserActivityReportRowDto(
                g.Key.ActorName,
                g.Key.ActorRole,
                g.Count(),
                g.Count(x => SensitiveActionRegex.IsMatch(x.Action) || SensitiveActionRegex.IsMatch(x.Details ?? string.Empty)),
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

        // Incompatible Permission Combinations (Segregation of Duties)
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
                incompatiblePerms.Add(new IncompatiblePermissionRowDto(
                    grp.Key,
                    "SOD-001",
                    $"Role '{grp.Key}' holds both transaction-maker permissions and admin/approval privileges."));
            }
        }

        // Build real Internal Control Exceptions from persisted data
        var rawExceptions = new List<(string Key, string Type, string Severity, Guid? BranchId, string? RefId, string? Actor, string Summary)>();

        // 1. Repeated Reversals by same actor on same posting date
        foreach (var g in revVouchers.Where(v => v.Status == VoucherStatus.Reversed)
                     .GroupBy(v => new { v.PostedBy, v.PostingDate, v.BranchId })
                     .Where(g => g.Count() >= 2))
        {
            rawExceptions.Add((
                $"REV-REPEAT-{g.Key.BranchId:N}-{g.Key.PostingDate:yyyyMMdd}-{g.Key.PostedBy}",
                "Repeated Reversal",
                "High",
                g.Key.BranchId,
                string.Join(", ", g.Select(x => x.VoucherNo).Take(3)),
                g.Key.PostedBy,
                $"{g.Count()} voucher reversals linked to actor '{g.Key.PostedBy}' on {g.Key.PostingDate:yyyy-MM-dd}."));
        }

        // 2. Duplicate financial ReferenceNo across Vouchers
        var dupRefsQuery = _db.Vouchers.AsNoTracking()
            .Where(v => v.TenantId == _tenant.TenantId && v.ReferenceNo != null && v.ReferenceNo != "" && v.Status != VoucherStatus.Reversed);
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
            rawExceptions.Add((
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
            rawExceptions.Add((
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
            rawExceptions.Add((
                $"SOD-WRITEOFF-{r.Id:N}",
                "Self-Approval Anomaly",
                "High",
                r.BranchId,
                r.RequestCode,
                r.RequestedByName,
                $"Loan write-off request {r.RequestCode} was both requested and approved by '{r.RequestedByName}'."));
        }

        // 4. Incompatible permissions
        foreach (var ip in incompatiblePerms)
        {
            rawExceptions.Add((
                $"SOD-PERM-{ip.RoleName}",
                "Incompatible Permissions",
                "Medium",
                null,
                ip.RoleName,
                null,
                ip.Description));
        }

        // 5. Denied / Failed / Unauthorized audit events
        foreach (var a in allLogs.Where(l =>
                     l.Action.Contains("Denied", StringComparison.OrdinalIgnoreCase)
                     || l.Action.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase)
                     || (l.Details != null && l.Details.Contains("Maker-checker", StringComparison.OrdinalIgnoreCase)))
                 .Take(30))
        {
            rawExceptions.Add((
                $"SEC-LOG-{a.Id:N}",
                "Access / Control Alert",
                "Medium",
                a.BranchId,
                a.RefId,
                a.ActorName,
                $"{a.Action}: {RedactSensitive(a.Details)}"));
        }

        var reviewMap = await _db.AuditExceptionReviews.AsNoTracking()
            .Where(r => r.TenantId == _tenant.TenantId)
            .ToDictionaryAsync(r => r.ExceptionKey, ct);

        var exceptions = rawExceptions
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
            true,
            null,
            200,
            orgName,
            effectiveBranchId,
            moduleFilter,
            actorFilter,
            search,
            filter.FromDate,
            filter.ToDate,
            filter.SensitiveOnly,
            excStatusFilter,
            IsBranchLocked,
            totalEvents,
            todayEvents,
            distinctActors,
            sensitiveEvents,
            openExceptionsCount,
            page,
            pageSize,
            totalPages,
            trailRows,
            exceptions,
            userActivity,
            reversalReport,
            incompatiblePerms,
            moduleOptions,
            actorOptions,
            branches);
    }

    public async Task<byte[]> ExportTrailCsvAsync(AuditTrailFilterRequest filter, CancellationToken ct = default)
    {
        var fullFilter = filter with { Page = 1, PageSize = 100 };
        var dash = await GetDashboardAsync(fullFilter, ct);
        if (!dash.Success)
            throw new UnauthorizedAccessException(dash.Error ?? "Unauthorized audit export.");

        var sb = new StringBuilder();
        sb.AppendLine("TimestampUtc,Module,Action,Reference,Details,Branch,Actor,Role,Sensitive");
        foreach (var r in dash.TrailRows)
        {
            sb.AppendLine(string.Join(",",
                CsvCell(r.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss")),
                CsvCell(r.Module),
                CsvCell(r.Action),
                CsvCell(r.RefId ?? string.Empty),
                CsvCell(r.Details),
                CsvCell(r.BranchCode),
                CsvCell(r.ActorName),
                CsvCell(r.ActorRole),
                CsvCell(r.IsSensitive ? "Yes" : "No")));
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

        if (!CanAccessBranch(request.BranchId))
            return new AuditReviewOperationResultDto(false, "You are not authorized to review exceptions for another branch.", 403);

        var actor = _tenant.UserName ?? "system";
        if (!string.IsNullOrWhiteSpace(request.FlaggedActor) &&
            string.Equals(request.FlaggedActor.Trim(), actor, StringComparison.OrdinalIgnoreCase))
        {
            return new AuditReviewOperationResultDto(false, "Maker-checker violation: you cannot review an exception flagged on your own activity.", 403);
        }

        var existing = await _db.AuditExceptionReviews
            .FirstOrDefaultAsync(r => r.TenantId == _tenant.TenantId && r.ExceptionKey == key, ct);

        if (existing is not null && !CanAccessBranch(existing.BranchId))
            return new AuditReviewOperationResultDto(false, "You are not authorized to review exceptions for another branch.", 403);

        if (existing is not null && !string.IsNullOrWhiteSpace(existing.FlaggedActor) &&
            string.Equals(existing.FlaggedActor, actor, StringComparison.OrdinalIgnoreCase))
        {
            return new AuditReviewOperationResultDto(false, "Maker-checker violation: you cannot review an exception flagged on your own activity.", 403);
        }

        var now = DateTime.UtcNow;
        var cleanNotes = RedactSensitive(notes);
        var historyLine = $"[{now:yyyy-MM-dd HH:mm} UTC] {actor} -> {targetStatus}: {cleanNotes}";

        if (existing is null)
        {
            existing = new AuditExceptionReview
            {
                TenantId = _tenant.TenantId,
                ExceptionKey = key,
                ExceptionType = (request.ExceptionType ?? "Control Exception").Trim(),
                Severity = (request.Severity ?? "Medium").Trim(),
                BranchId = request.BranchId,
                RefId = request.RefId,
                FlaggedActor = request.FlaggedActor,
                Summary = (request.Summary ?? key).Trim(),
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
            BranchId = existing.BranchId,
            Module = "Internal Control & Audit",
            Action = $"Reviewed Audit Exception ({targetStatus})",
            RefId = existing.RefId ?? existing.ExceptionKey,
            ActorName = actor,
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Exception {existing.ExceptionKey} set to {targetStatus}: {cleanNotes}"
        });

        await _db.SaveChangesAsync(ct);
        return new AuditReviewOperationResultDto(true, null, 200, targetStatus.ToString());
    }

    private static string CsvCell(string value)
    {
        var clean = value ?? string.Empty;
        if (clean.Length > 0 && clean[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            clean = "'" + clean;
        return $"\"{clean.Replace("\"", "\"\"")}\"";
    }
}
