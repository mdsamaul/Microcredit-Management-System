using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public sealed class GroupLendingService : IGroupLendingService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILoanDisbursementService _disbursementService;
    private readonly ICollectionService _collectionService;

    public GroupLendingService(
        AppDbContext db,
        ITenantContext tenant,
        ILoanDisbursementService disbursementService,
        ICollectionService collectionService)
    {
        _db = db;
        _tenant = tenant;
        _disbursementService = disbursementService;
        _collectionService = collectionService;
    }

    private bool IsHeadOfficeRole =>
        _tenant.UserRole is AppRoles.Admin or AppRoles.Accountant;

    private bool IsBranchLocked =>
        !IsHeadOfficeRole && _tenant.BranchId.HasValue && _tenant.BranchId.Value != Guid.Empty;

    private bool CanAccessBranch(Guid branchId) =>
        !IsBranchLocked || _tenant.BranchId == branchId;

    private static decimal R2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static readonly HashSet<string> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Active", "Inactive", "Suspended", "Closed"
    };

    private static bool IsUniqueKeyViolation(DbUpdateException ex, string indexName)
    {
        for (Exception? cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is SqlException sqlEx && (sqlEx.Number == 2601 || sqlEx.Number == 2627) &&
                sqlEx.Message.Contains(indexName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static int ParseTrailingInt(string code, string prefix)
    {
        if (!code.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return 0;
        return int.TryParse(code[prefix.Length..], out var n) ? n : 0;
    }

    private async Task<string> NextSamityCodeAsync(CancellationToken ct)
    {
        var codes = _db.Database.IsSqlServer() && _db.Database.CurrentTransaction is not null
            ? await _db.Database.SqlQueryRaw<string>(
                "SELECT SamityCode AS [Value] FROM dbo.Samities WITH (UPDLOCK, HOLDLOCK) WHERE TenantId = {0}",
                _tenant.TenantId).ToListAsync(ct)
            : await _db.Samities.AsNoTracking().Select(s => s.SamityCode).ToListAsync(ct);

        var next = codes.Select(c => ParseTrailingInt(c, "SMT-")).DefaultIfEmpty(0).Max() + 1;
        return $"SMT-{next:D3}";
    }

    private async Task<string> NextGroupLoanCodeAsync(int year, CancellationToken ct)
    {
        var prefix = $"GL-{year}-";
        var codes = _db.Database.IsSqlServer() && _db.Database.CurrentTransaction is not null
            ? await _db.Database.SqlQueryRaw<string>(
                "SELECT ApplicationCode AS [Value] FROM dbo.GroupLoanApplications WITH (UPDLOCK, HOLDLOCK) WHERE TenantId = {0} AND ApplicationCode LIKE {1}",
                _tenant.TenantId, prefix + "%").ToListAsync(ct)
            : await _db.GroupLoanApplications.AsNoTracking().Where(a => a.ApplicationCode.StartsWith(prefix)).Select(a => a.ApplicationCode).ToListAsync(ct);

        var next = codes.Select(c => ParseTrailingInt(c, prefix)).DefaultIfEmpty(0).Max() + 1;
        return $"{prefix}{next:D4}";
    }

    private async Task<string> NextLoanCodeAsync(int year, CancellationToken ct)
    {
        var prefix = $"LN-{year}-";
        var codes = _db.Database.IsSqlServer() && _db.Database.CurrentTransaction is not null
            ? await _db.Database.SqlQueryRaw<string>(
                "SELECT LoanCode AS [Value] FROM dbo.Loans WITH (UPDLOCK, HOLDLOCK) WHERE TenantId = {0} AND LoanCode LIKE {1}",
                _tenant.TenantId, prefix + "%").ToListAsync(ct)
            : await _db.Loans.AsNoTracking().Where(l => l.LoanCode.StartsWith(prefix)).Select(l => l.LoanCode).ToListAsync(ct);

        var next = codes.Select(c => ParseTrailingInt(c, prefix)).DefaultIfEmpty(0).Max() + 1;
        return $"{prefix}{next:D4}";
    }

    private async Task<string?> CheckMemberGroupLoanBlockAsync(Guid samityId, Guid memberId, CancellationToken ct)
    {
        var hasBlockingLoan = await _db.Loans.AsNoTracking()
            .AnyAsync(l => l.SamityId == samityId && l.MemberId == memberId &&
                           (l.Status == LoanStatus.Pending || l.Status == LoanStatus.Verified ||
                            l.Status == LoanStatus.Approved || l.Status == LoanStatus.Returned ||
                            l.Status == LoanStatus.Active ||
                            l.ScheduleItems.Any(i => i.TotalDue > i.TotalPaid)), ct);

        if (hasBlockingLoan)
            return "Member has an active, approved, or outstanding group loan in this samity and cannot be removed.";

        var hasOpenGroupApp = await _db.GroupLoanMemberAllocations.AsNoTracking()
            .Include(a => a.GroupLoanApplication)
            .AnyAsync(a => a.MemberId == memberId && a.GroupLoanApplication != null &&
                           a.GroupLoanApplication.SamityId == samityId &&
                           (a.GroupLoanApplication.Status == GroupLoanStatus.Submitted ||
                            a.GroupLoanApplication.Status == GroupLoanStatus.Verified ||
                            a.GroupLoanApplication.Status == GroupLoanStatus.Recommended ||
                            a.GroupLoanApplication.Status == GroupLoanStatus.Approved), ct);

        return hasOpenGroupApp
            ? "Member is part of a pending or approved group loan application in this samity and cannot be removed."
            : null;
    }

    private async Task<Dictionary<Guid, decimal>> GetMemberDuesAsOfAsync(DateOnly upTo, CancellationToken ct)
    {
        var rows = await _db.LoanScheduleItems.AsNoTracking()
            .Include(s => s.Loan)
            .Where(s => s.Loan != null && s.Loan.Status == LoanStatus.Active && s.DueDate <= upTo && s.TotalDue > s.TotalPaid)
            .Select(s => new { s.Loan!.MemberId, Outstanding = s.TotalDue - s.TotalPaid })
            .ToListAsync(ct);

        return rows.GroupBy(x => x.MemberId)
            .ToDictionary(g => g.Key, g => R2(g.Sum(x => x.Outstanding)));
    }

    private async Task<Dictionary<Guid, decimal>> GetMemberSavingsAsync(CancellationToken ct)
    {
        var rows = await _db.SavingsAccounts.AsNoTracking()
            .Where(a => a.IsActive)
            .Select(a => new { a.MemberId, a.Balance })
            .ToListAsync(ct);

        return rows.GroupBy(x => x.MemberId)
            .ToDictionary(g => g.Key, g => R2(g.Sum(x => x.Balance)));
    }

    private static GroupFormationChecklistDto BuildChecklist(
        Samity s,
        HashSet<Guid> duplicateActiveMembers)
    {
        var activeMembers = s.Members.Where(m => m.IsActive && m.Member != null).ToList();
        var hasMin = activeMembers.Count >= Math.Max(2, s.MinMembers);
        var withinMax = activeMembers.Count <= Math.Max(s.MinMembers, s.MaxMembers);
        var allActive = activeMembers.Count > 0 && activeMembers.All(m => m.Member!.Status == MemberStatus.Active);
        var allKyc = activeMembers.Count > 0 && activeMembers.All(m => m.Member!.VerificationStatus == KycVerificationStatus.Verified);
        var hasLeader = s.LeaderMemberId.HasValue && activeMembers.Any(m => m.MemberId == s.LeaderMemberId.Value);
        var noDup = activeMembers.All(m => !duplicateActiveMembers.Contains(m.MemberId));

        return new GroupFormationChecklistDto(
            hasMin,
            withinMax,
            allActive,
            allKyc,
            hasLeader,
            noDup,
            hasMin && withinMax && allActive && allKyc && hasLeader && noDup);
    }

    private static SamityListItemDto MapSamity(
        Samity s,
        Dictionary<Guid, decimal> dues,
        Dictionary<Guid, decimal> savings,
        HashSet<Guid> duplicateActiveMembers)
    {
        var activeMembers = s.Members.Where(m => m.IsActive).OrderBy(m => m.JoinedAtUtc).ToList();
        var memberDtos = s.Members
            .OrderByDescending(m => m.IsActive)
            .ThenBy(m => m.JoinedAtUtc)
            .Where(m => m.Member != null)
            .Select(m => new SamityMemberDto(
                m.MemberId,
                m.Member!.MemberCode,
                m.Member.FullName,
                m.Member.FullNameBn,
                m.Member.Phone,
                m.MemberId == s.LeaderMemberId,
                m.MemberId == s.AssistantLeaderMemberId,
                m.IsActive,
                m.JoinedAtUtc,
                m.WithdrawnAtUtc,
                m.WithdrawalReason,
                m.Member.VerificationStatus == KycVerificationStatus.Verified,
                m.Member.Status.ToString(),
                dues.GetValueOrDefault(m.MemberId, 0m),
                savings.GetValueOrDefault(m.MemberId, 0m)))
            .ToList();

        var totalDue = R2(activeMembers.Sum(m => dues.GetValueOrDefault(m.MemberId, 0m)));
        var checklist = BuildChecklist(s, duplicateActiveMembers);

        return new SamityListItemDto(
            s.Id,
            s.SamityCode,
            s.Name,
            s.CenterName,
            s.BranchId,
            s.Branch?.NameEn ?? "-",
            s.LeaderMemberId,
            s.LeaderMember?.FullName ?? "-",
            s.AssistantLeaderMemberId,
            s.AssistantLeaderMember?.FullName ?? "-",
            s.FieldOfficerName,
            s.MeetingDay,
            s.MeetingTime,
            s.MeetingLocation,
            s.FormationDate,
            s.MinMembers,
            s.MaxMembers,
            activeMembers.Count,
            totalDue,
            s.Status,
            s.VerificationStatus.ToString(),
            s.VerificationRemarks,
            s.CreatedByUserId,
            s.VerifiedByName,
            s.VerifiedAtUtc,
            checklist,
            memberDtos);
    }

    public async Task<List<SamityListItemDto>> GetSamitiesAsync(Guid? branchId = null, string? status = null, string? search = null, CancellationToken ct = default)
    {
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;
        var query = _db.Samities.AsNoTracking()
            .Include(s => s.Branch)
            .Include(s => s.LeaderMember)
            .Include(s => s.AssistantLeaderMember)
            .Include(s => s.Members).ThenInclude(sm => sm.Member)
            .AsQueryable();

        if (effectiveBranchId.HasValue)
            query = query.Where(s => s.BranchId == effectiveBranchId.Value);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(s => s.Status == status.Trim());
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(s => s.SamityCode.Contains(term) || s.Name.Contains(term) || s.CenterName.Contains(term));
        }

        var list = await query.OrderBy(s => s.SamityCode).ToListAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dues = await GetMemberDuesAsOfAsync(today, ct);
        var savings = await GetMemberSavingsAsync(ct);

        var dupMembers = await _db.SamityMembers.AsNoTracking()
            .Where(sm => sm.IsActive)
            .GroupBy(sm => sm.MemberId)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToListAsync(ct);
        var dupSet = dupMembers.ToHashSet();

        return list.Select(s => MapSamity(s, dues, savings, dupSet)).ToList();
    }

    public async Task<SamityListItemDto?> GetSamityByIdAsync(Guid id, CancellationToken ct = default)
    {
        var s = await _db.Samities.AsNoTracking()
            .Include(x => x.Branch)
            .Include(x => x.LeaderMember)
            .Include(x => x.AssistantLeaderMember)
            .Include(x => x.Members).ThenInclude(sm => sm.Member)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (s is null || !CanAccessBranch(s.BranchId))
            return null;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var dues = await GetMemberDuesAsOfAsync(today, ct);
        var savings = await GetMemberSavingsAsync(ct);
        return MapSamity(s, dues, savings, new HashSet<Guid>());
    }

    public async Task<SamityOperationResult> SaveSamityAsync(SaveSamityRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.CenterName))
            return new SamityOperationResult(false, "Samity name and center are required.", 400);

        if (!CanAccessBranch(request.BranchId))
            return new SamityOperationResult(false, "You are not authorized to manage groups for another branch.", 403);

        var branch = await _db.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.BranchId && b.IsActive, ct);
        if (branch is null)
            return new SamityOperationResult(false, "Selected branch is invalid or inactive.", 400);

        var minMembers = Math.Max(2, request.MinMembers <= 0 ? 2 : request.MinMembers);
        var maxMembers = Math.Max(minMembers, request.MaxMembers <= 0 ? 30 : request.MaxMembers);

        var normalizedStatus = AllowedStatuses.FirstOrDefault(s => s.Equals(request.Status?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "Active";

        var ids = (request.MemberIds ?? new List<Guid>()).Where(x => x != Guid.Empty).Distinct().ToList();
        if (request.LeaderMemberId == Guid.Empty)
            return new SamityOperationResult(false, "Select a group leader.", 400);

        if (!ids.Contains(request.LeaderMemberId))
            ids.Add(request.LeaderMemberId);

        if (request.AssistantLeaderMemberId.HasValue && request.AssistantLeaderMemberId.Value != Guid.Empty)
        {
            if (request.AssistantLeaderMemberId.Value == request.LeaderMemberId)
                return new SamityOperationResult(false, "Assistant leader must be different from the group leader.", 400);
            if (!ids.Contains(request.AssistantLeaderMemberId.Value))
                ids.Add(request.AssistantLeaderMemberId.Value);
        }

        if (ids.Count < minMembers)
            return new SamityOperationResult(false, $"A samity requires at least {minMembers} members.", 400);
        if (ids.Count > maxMembers)
            return new SamityOperationResult(false, $"A samity cannot exceed {maxMembers} members.", 400);

        // Verify all members exist, belong to branch, and are Active
        var members = await _db.Members.AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .ToListAsync(ct);

        if (members.Count != ids.Count)
            return new SamityOperationResult(false, "One or more selected members do not exist.", 400);

        if (members.Any(m => m.BranchId != request.BranchId))
            return new SamityOperationResult(false, "All group members must belong to the same branch as the samity.", 400);

        if (members.Any(m => m.Status != MemberStatus.Active))
            return new SamityOperationResult(false, "Only Active members can be enrolled in a samity.", 400);

        // Duplicate active membership check across other samities
        var samityId = request.Id ?? Guid.Empty;
        var conflicting = await _db.SamityMembers.AsNoTracking()
            .Include(sm => sm.Member)
            .Include(sm => sm.Samity)
            .Where(sm => sm.IsActive && sm.SamityId != samityId && ids.Contains(sm.MemberId))
            .Select(sm => new { MemberName = sm.Member!.FullName, SamityName = sm.Samity!.Name })
            .FirstOrDefaultAsync(ct);

        if (conflicting is not null)
            return new SamityOperationResult(false, $"Member '{conflicting.MemberName}' is already an active member of '{conflicting.SamityName}'.", 409);

        Samity samity;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            samity = await _db.Samities
                .Include(s => s.Members)
                .FirstOrDefaultAsync(s => s.Id == request.Id.Value, ct) ?? new Samity();

            if (samity.Id == Guid.Empty)
                return new SamityOperationResult(false, "Samity not found.", 404);

            if (!CanAccessBranch(samity.BranchId))
                return new SamityOperationResult(false, "You are not authorized to edit a samity in another branch.", 403);

            if (request.BranchId != samity.BranchId)
            {
                var hasFinancialActivity =
                    await _db.GroupLoanApplications.AsNoTracking().AnyAsync(g => g.SamityId == samity.Id, ct) ||
                    await _db.Loans.AsNoTracking().AnyAsync(l => l.SamityId == samity.Id, ct);
                if (hasFinancialActivity)
                    return new SamityOperationResult(false, "Cannot change branch of a samity that already has group loan applications or loans.", 400);
            }

            foreach (var sm in samity.Members)
            {
                if (!ids.Contains(sm.MemberId) && sm.IsActive)
                {
                    var blockReason = await CheckMemberGroupLoanBlockAsync(samity.Id, sm.MemberId, ct);
                    if (blockReason is not null)
                        return new SamityOperationResult(false, blockReason, 400);
                }
            }

            samity.Name = request.Name.Trim();
            samity.CenterName = request.CenterName.Trim();
            samity.BranchId = request.BranchId;
            samity.LeaderMemberId = request.LeaderMemberId;
            samity.AssistantLeaderMemberId = request.AssistantLeaderMemberId == Guid.Empty ? null : request.AssistantLeaderMemberId;
            samity.FieldOfficerName = (request.FieldOfficerName ?? string.Empty).Trim();
            samity.MeetingDay = string.IsNullOrWhiteSpace(request.MeetingDay) ? "Sunday" : request.MeetingDay.Trim();
            samity.MeetingTime = string.IsNullOrWhiteSpace(request.MeetingTime) ? "10:00" : request.MeetingTime.Trim();
            samity.MeetingLocation = (request.MeetingLocation ?? string.Empty).Trim();
            if (request.FormationDate.HasValue) samity.FormationDate = request.FormationDate.Value;
            samity.MinMembers = minMembers;
            samity.MaxMembers = maxMembers;
            samity.Status = normalizedStatus;

            var existingByMember = samity.Members.ToDictionary(m => m.MemberId);
            foreach (var sm in samity.Members)
            {
                if (!ids.Contains(sm.MemberId) && sm.IsActive)
                {
                    sm.IsActive = false;
                    sm.WithdrawnAtUtc = DateTime.UtcNow;
                    sm.WithdrawalReason = "Removed during samity update";
                }
            }
            foreach (var mid in ids)
            {
                if (existingByMember.TryGetValue(mid, out var existingSm))
                {
                    if (!existingSm.IsActive)
                    {
                        existingSm.IsActive = true;
                        existingSm.WithdrawnAtUtc = null;
                        existingSm.WithdrawalReason = null;
                        existingSm.JoinedAtUtc = DateTime.UtcNow;
                    }
                }
                else
                {
                    _db.SamityMembers.Add(new SamityMember
                    {
                        TenantId = _tenant.TenantId,
                        SamityId = samity.Id,
                        MemberId = mid,
                        IsActive = true,
                        JoinedAtUtc = DateTime.UtcNow
                    });
                }
            }
        }
        else
        {
            const int maxRetries = 5;
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                var code = await NextSamityCodeAsync(ct);
                samity = new Samity
                {
                    TenantId = _tenant.TenantId,
                    SamityCode = code,
                    Name = request.Name.Trim(),
                    CenterName = request.CenterName.Trim(),
                    BranchId = request.BranchId,
                    LeaderMemberId = request.LeaderMemberId,
                    AssistantLeaderMemberId = request.AssistantLeaderMemberId == Guid.Empty ? null : request.AssistantLeaderMemberId,
                    FieldOfficerName = (request.FieldOfficerName ?? string.Empty).Trim(),
                    MeetingDay = string.IsNullOrWhiteSpace(request.MeetingDay) ? "Sunday" : request.MeetingDay.Trim(),
                    MeetingTime = string.IsNullOrWhiteSpace(request.MeetingTime) ? "10:00" : request.MeetingTime.Trim(),
                    MeetingLocation = (request.MeetingLocation ?? string.Empty).Trim(),
                    FormationDate = request.FormationDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
                    MinMembers = minMembers,
                    MaxMembers = maxMembers,
                    Status = normalizedStatus,
                    VerificationStatus = GroupVerificationStatus.Pending,
                    CreatedByUserId = _tenant.UserId,
                    Members = ids.Select(mid => new SamityMember
                    {
                        TenantId = _tenant.TenantId,
                        MemberId = mid,
                        IsActive = true,
                        JoinedAtUtc = DateTime.UtcNow
                    }).ToList()
                };
                var audit = new AuditLog
                {
                    TenantId = _tenant.TenantId,
                    BranchId = samity.BranchId,
                    Module = "Samity",
                    Action = "Created Samity",
                    RefId = samity.SamityCode,
                    ActorName = _tenant.UserName ?? "system",
                    ActorRole = _tenant.UserRole ?? AppRoles.Manager,
                    Details = $"{samity.Name} ({ids.Count} active members)"
                };

                _db.Samities.Add(samity);
                _db.AuditLogs.Add(audit);

                var sp = $"smt_{attempt}";
                await tx.CreateSavepointAsync(sp, ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);
                    var created = await GetSamityByIdAsync(samity.Id, ct);
                    return new SamityOperationResult(true, null, 200, created);
                }
                catch (DbUpdateException ex) when (attempt < maxRetries - 1 && IsUniqueKeyViolation(ex, "IX_Samities_TenantId_SamityCode"))
                {
                    await tx.RollbackToSavepointAsync(sp, ct);
                    _db.ChangeTracker.Clear();
                }
            }

            await tx.RollbackAsync(ct);
            return new SamityOperationResult(false, "Unable to allocate a unique Samity code after concurrent retries.", 409);
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = samity.BranchId,
            Module = "Samity",
            Action = "Updated Samity",
            RefId = samity.SamityCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = $"{samity.Name} ({ids.Count} active members)"
        });

        await _db.SaveChangesAsync(ct);
        var saved = await GetSamityByIdAsync(samity.Id, ct);
        return new SamityOperationResult(true, null, 200, saved);
    }

    public async Task<SamityOperationResult> VerifySamityAsync(Guid id, VerifySamityRequest request, CancellationToken ct = default)
    {
        var samity = await _db.Samities
            .Include(s => s.Members).ThenInclude(m => m.Member)
            .FirstOrDefaultAsync(s => s.Id == id, ct);

        if (samity is null)
            return new SamityOperationResult(false, "Samity not found.", 404);

        if (!CanAccessBranch(samity.BranchId))
            return new SamityOperationResult(false, "You are not authorized to verify a samity in another branch.", 403);

        if (!string.IsNullOrWhiteSpace(samity.CreatedByUserId))
        {
            if (!string.IsNullOrWhiteSpace(_tenant.UserId) &&
                samity.CreatedByUserId.Equals(_tenant.UserId, StringComparison.OrdinalIgnoreCase))
            {
                return new SamityOperationResult(false, "Maker-checker violation: the creator of a group cannot verify their own group formation.", 403);
            }
        }
        else
        {
            if (_tenant.UserRole is not (AppRoles.Admin or AppRoles.Manager))
                return new SamityOperationResult(false, "Legacy group records without maker identity require Admin or Manager review.", 403);

            var lastCreatorActor = await _db.AuditLogs.AsNoTracking()
                .Where(a => a.Module == "Samity" && a.RefId == samity.SamityCode &&
                            (a.Action == "Created Samity" || a.Action == "Updated Samity"))
                .OrderByDescending(a => a.TimestampUtc)
                .Select(a => a.ActorName)
                .FirstOrDefaultAsync(ct);

            if (!string.IsNullOrWhiteSpace(lastCreatorActor) &&
                !string.IsNullOrWhiteSpace(_tenant.UserName) &&
                lastCreatorActor.Equals(_tenant.UserName, StringComparison.OrdinalIgnoreCase))
            {
                return new SamityOperationResult(false, "Maker-checker violation: the actor who created or modified this legacy group cannot verify it.", 403);
            }
        }

        if (request.Approve)
        {
            var checklist = BuildChecklist(samity, new HashSet<Guid>());
            if (!checklist.IsReadyForVerification)
                return new SamityOperationResult(false, "Group formation checklist failed: ensure minimum members, active status, KYC verification for all members, and an assigned group leader.", 400);

            samity.VerificationStatus = GroupVerificationStatus.Verified;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(request.Remarks))
                return new SamityOperationResult(false, "Rejection remarks are required.", 400);

            samity.VerificationStatus = GroupVerificationStatus.Rejected;
        }

        samity.VerificationRemarks = request.Remarks?.Trim();
        samity.VerifiedByUserId = _tenant.UserId;
        samity.VerifiedByName = _tenant.UserName ?? "system";
        samity.VerifiedAtUtc = DateTime.UtcNow;

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = samity.BranchId,
            Module = "Samity",
            Action = request.Approve ? "Verified Samity Formation" : "Rejected Samity Formation",
            RefId = samity.SamityCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = samity.VerificationRemarks ?? samity.Name
        });

        await _db.SaveChangesAsync(ct);
        var updated = await GetSamityByIdAsync(samity.Id, ct);
        return new SamityOperationResult(true, null, 200, updated);
    }

    public async Task<SamityOperationResult> EnrollMemberAsync(Guid samityId, EnrollSamityMemberRequest request, CancellationToken ct = default)
    {
        var samity = await _db.Samities
            .Include(s => s.Members)
            .FirstOrDefaultAsync(s => s.Id == samityId, ct);

        if (samity is null)
            return new SamityOperationResult(false, "Samity not found.", 404);
        if (!CanAccessBranch(samity.BranchId))
            return new SamityOperationResult(false, "Cross-branch access denied.", 403);

        var activeCount = samity.Members.Count(m => m.IsActive);
        if (activeCount >= samity.MaxMembers)
            return new SamityOperationResult(false, $"Samity has reached maximum member limit ({samity.MaxMembers}).", 400);

        var member = await _db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.Id == request.MemberId, ct);
        if (member is null)
            return new SamityOperationResult(false, "Member not found.", 404);
        if (member.BranchId != samity.BranchId)
            return new SamityOperationResult(false, "Member belongs to a different branch.", 400);
        if (member.Status != MemberStatus.Active)
            return new SamityOperationResult(false, "Only Active members can be enrolled.", 400);

        var alreadyActiveElsewhere = await _db.SamityMembers.AsNoTracking()
            .AnyAsync(sm => sm.IsActive && sm.MemberId == request.MemberId, ct);
        if (alreadyActiveElsewhere)
            return new SamityOperationResult(false, "Member is already enrolled in an active samity.", 409);

        var existing = samity.Members.FirstOrDefault(m => m.MemberId == request.MemberId);
        if (existing is not null)
        {
            existing.IsActive = true;
            existing.JoinedAtUtc = DateTime.UtcNow;
            existing.WithdrawnAtUtc = null;
            existing.WithdrawalReason = null;
        }
        else
        {
            _db.SamityMembers.Add(new SamityMember
            {
                TenantId = _tenant.TenantId,
                SamityId = samity.Id,
                MemberId = request.MemberId,
                IsActive = true,
                JoinedAtUtc = DateTime.UtcNow
            });
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = samity.BranchId,
            Module = "Samity",
            Action = "Enrolled Member",
            RefId = samity.SamityCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = $"Member {member.MemberCode} ({member.FullName}) enrolled in {samity.Name}"
        });

        await _db.SaveChangesAsync(ct);
        var updated = await GetSamityByIdAsync(samity.Id, ct);
        return new SamityOperationResult(true, null, 200, updated);
    }

    public async Task<SamityOperationResult> WithdrawMemberAsync(Guid samityId, WithdrawSamityMemberRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            return new SamityOperationResult(false, "Withdrawal reason is required.", 400);

        var samity = await _db.Samities
            .Include(s => s.Members)
            .FirstOrDefaultAsync(s => s.Id == samityId, ct);

        if (samity is null)
            return new SamityOperationResult(false, "Samity not found.", 404);
        if (!CanAccessBranch(samity.BranchId))
            return new SamityOperationResult(false, "Cross-branch access denied.", 403);

        var membership = samity.Members.FirstOrDefault(m => m.MemberId == request.MemberId && m.IsActive);
        if (membership is null)
            return new SamityOperationResult(false, "Active membership record not found.", 404);

        if (samity.LeaderMemberId == request.MemberId)
            return new SamityOperationResult(false, "Reassign group leader before withdrawing the current leader.", 400);

        var activeCount = samity.Members.Count(m => m.IsActive);
        if (activeCount - 1 < samity.MinMembers)
            return new SamityOperationResult(false, $"Cannot withdraw member: group would fall below minimum size ({samity.MinMembers}).", 400);

        var blockReason = await CheckMemberGroupLoanBlockAsync(samityId, request.MemberId, ct);
        if (blockReason is not null)
            return new SamityOperationResult(false, blockReason, 400);

        membership.IsActive = false;
        membership.WithdrawnAtUtc = DateTime.UtcNow;
        membership.WithdrawalReason = request.Reason.Trim();
        if (samity.AssistantLeaderMemberId == request.MemberId)
            samity.AssistantLeaderMemberId = null;

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = samity.BranchId,
            Module = "Samity",
            Action = "Withdrew Member",
            RefId = samity.SamityCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = $"MemberId={request.MemberId}; Reason={membership.WithdrawalReason}"
        });

        await _db.SaveChangesAsync(ct);
        var updated = await GetSamityByIdAsync(samity.Id, ct);
        return new SamityOperationResult(true, null, 200, updated);
    }

    public async Task<SamityOperationResult> DeleteSamityAsync(Guid id, CancellationToken ct = default)
    {
        var samity = await _db.Samities.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (samity is null)
            return new SamityOperationResult(false, "Samity not found.", 404);
        if (!CanAccessBranch(samity.BranchId))
            return new SamityOperationResult(false, "Cross-branch access denied.", 403);

        var hasGroupLoans = await _db.GroupLoanApplications.AsNoTracking()
            .AnyAsync(g => g.SamityId == id, ct);
        if (hasGroupLoans)
            return new SamityOperationResult(false, "Cannot delete a samity with existing group loan applications. Set status to Closed or Inactive instead.", 400);

        _db.Samities.Remove(samity);
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = samity.BranchId,
            Module = "Samity",
            Action = "Deleted Samity",
            RefId = samity.SamityCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = samity.Name
        });

        await _db.SaveChangesAsync(ct);
        return new SamityOperationResult(true, null, 200);
    }

    public async Task<List<GroupLoanAllocationDto>> EvaluateGroupMembersEligibilityAsync(Guid samityId, Guid loanProductId, CancellationToken ct = default)
    {
        var samity = await _db.Samities.AsNoTracking()
            .Include(s => s.Members).ThenInclude(sm => sm.Member)
            .FirstOrDefaultAsync(s => s.Id == samityId, ct);
        if (samity is null || !CanAccessBranch(samity.BranchId))
            return new List<GroupLoanAllocationDto>();

        var product = await _db.LoanProducts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == loanProductId, ct);
        var activeMembers = samity.Members.Where(m => m.IsActive && m.Member != null).Select(m => m.Member!).ToList();
        var memberIds = activeMembers.Select(m => m.Id).ToList();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var activeLoans = await _db.Loans.AsNoTracking()
            .Where(l => memberIds.Contains(l.MemberId) &&
                        (l.Status == LoanStatus.Active || l.Status == LoanStatus.Approved || l.Status == LoanStatus.Pending || l.Status == LoanStatus.Returned))
            .Select(l => new { l.MemberId, l.LoanProductId, l.Status, l.Id })
            .ToListAsync(ct);

        var activeLoanIds = activeLoans.Where(l => l.Status == LoanStatus.Active).Select(l => l.Id).ToList();
        var scheduleItems = await _db.LoanScheduleItems.AsNoTracking()
            .Where(s => activeLoanIds.Contains(s.LoanId) && s.TotalDue > s.TotalPaid)
            .Select(s => new { s.LoanId, s.DueDate, Outstanding = s.TotalDue - s.TotalPaid })
            .ToListAsync(ct);

        var loanMemberMap = activeLoans.ToDictionary(l => l.Id, l => l.MemberId);
        var outstandingByMember = new Dictionary<Guid, decimal>();
        var overdueByMember = new Dictionary<Guid, decimal>();
        foreach (var item in scheduleItems)
        {
            if (!loanMemberMap.TryGetValue(item.LoanId, out var mid)) continue;
            outstandingByMember[mid] = R2(outstandingByMember.GetValueOrDefault(mid) + item.Outstanding);
            if (item.DueDate < today)
                overdueByMember[mid] = R2(overdueByMember.GetValueOrDefault(mid) + item.Outstanding);
        }

        var savings = await GetMemberSavingsAsync(ct);
        var result = new List<GroupLoanAllocationDto>();
        foreach (var m in activeMembers.OrderBy(x => x.MemberCode))
        {
            var issues = new List<string>();
            if (m.Status != MemberStatus.Active) issues.Add("Member is not Active");
            if (m.VerificationStatus != KycVerificationStatus.Verified) issues.Add("KYC not verified");
            var overdue = overdueByMember.GetValueOrDefault(m.Id, 0m);
            if (overdue > 0m) issues.Add($"Has overdue ৳{overdue:N2}");
            if (activeLoans.Any(l => l.MemberId == m.Id && l.LoanProductId == loanProductId &&
                                     (l.Status == LoanStatus.Pending || l.Status == LoanStatus.Returned || l.Status == LoanStatus.Approved)))
                issues.Add("Has pending/approved loan on this product");

            var savBal = savings.GetValueOrDefault(m.Id, 0m);
            if (product is not null && product.MinSavingsPercent > 0m)
            {
                var minSav = R2(product.MinAmount * product.MinSavingsPercent / 100m);
                if (savBal < minSav)
                    issues.Add($"Savings ৳{savBal:N2} below minimum ৳{minSav:N2}");
            }

            var capacity = R2(m.MonthlyIncome * 0.40m);
            result.Add(new GroupLoanAllocationDto(
                Guid.Empty,
                m.Id,
                m.MemberCode,
                m.FullName,
                null,
                null,
                0m,
                0m,
                0m,
                capacity,
                outstandingByMember.GetValueOrDefault(m.Id, 0m),
                savBal,
                issues.Count == 0,
                issues.Count == 0 ? "Eligible" : string.Join("; ", issues),
                null,
                null,
                null));
        }

        return result;
    }

    private static GroupLoanApplicationListItemDto MapGroupLoanListItem(GroupLoanApplication a) =>
        new(
            a.Id,
            a.ApplicationCode,
            a.SamityId,
            a.Samity?.SamityCode ?? "-",
            a.Samity?.Name ?? "-",
            a.BranchId,
            a.Branch?.NameEn ?? "-",
            a.LoanProductId,
            a.LoanProduct?.NameEn ?? "-",
            a.Purpose,
            a.RequestedAmount,
            a.ApprovedAmount,
            a.Allocations.Count,
            a.Status.ToString(),
            a.ApplicationDate,
            a.DisbursedDate,
            a.CreatedByUserId,
            a.CreatedByName);

    private static GroupLoanApplicationDetailDto MapGroupLoanDetail(GroupLoanApplication a) =>
        new(
            a.Id,
            a.ApplicationCode,
            a.SamityId,
            a.Samity?.SamityCode ?? "-",
            a.Samity?.Name ?? "-",
            a.BranchId,
            a.Branch?.NameEn ?? "-",
            a.LoanProductId,
            a.LoanProduct?.NameEn ?? "-",
            a.Purpose,
            a.RequestedAmount,
            a.ApprovedAmount,
            a.AnnualInterestRate,
            a.InterestMethod.ToString(),
            a.RepaymentMethod.ToString(),
            a.Frequency.ToString(),
            a.InstallmentCount,
            a.GracePeriodDays,
            a.HolidayRule.ToString(),
            a.MonthEndRule,
            a.FirstInstallmentDate,
            a.DisbursementMethod,
            a.DisbursedDate,
            a.Status.ToString(),
            a.ApplicationDate,
            a.CreatedByUserId,
            a.CreatedByName,
            a.Remarks,
            a.Allocations.OrderBy(x => x.Member?.MemberCode).Select(x => new GroupLoanAllocationDto(
                x.Id,
                x.MemberId,
                x.Member?.MemberCode ?? "-",
                x.Member?.FullName ?? "-",
                x.LoanId,
                x.Loan?.LoanCode,
                x.RequestedAmount,
                x.ApprovedAmount,
                x.ProcessingFee,
                x.EstimatedMonthlyCapacity,
                x.ExistingOutstanding,
                x.SavingsBalance,
                x.IsEligible,
                x.EligibilityNotes,
                x.GuarantorMemberId,
                x.GuarantorMember?.FullName,
                x.GuarantorNotes)).ToList(),
            a.ApprovalHistory.OrderByDescending(h => h.TimestampUtc).Select(h => new GroupLoanApprovalHistoryDto(
                h.Stage,
                h.ActorName,
                h.ActorRole,
                h.Amount,
                h.Remarks,
                h.TimestampUtc)).ToList());

    public async Task<List<GroupLoanApplicationListItemDto>> GetGroupLoansAsync(Guid? branchId = null, Guid? samityId = null, string? status = null, CancellationToken ct = default)
    {
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;
        var query = _db.GroupLoanApplications.AsNoTracking()
            .Include(a => a.Samity)
            .Include(a => a.Branch)
            .Include(a => a.LoanProduct)
            .Include(a => a.Allocations)
            .AsQueryable();

        if (effectiveBranchId.HasValue)
            query = query.Where(a => a.BranchId == effectiveBranchId.Value);
        if (samityId.HasValue)
            query = query.Where(a => a.SamityId == samityId.Value);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<GroupLoanStatus>(status.Trim(), true, out var st))
            query = query.Where(a => a.Status == st);

        var items = await query.OrderByDescending(a => a.ApplicationDate).ThenByDescending(a => a.CreatedAtUtc).ToListAsync(ct);
        return items.Select(MapGroupLoanListItem).ToList();
    }

    public async Task<GroupLoanApplicationDetailDto?> GetGroupLoanByIdAsync(Guid id, CancellationToken ct = default)
    {
        var app = await _db.GroupLoanApplications.AsNoTracking()
            .Include(a => a.Samity)
            .Include(a => a.Branch)
            .Include(a => a.LoanProduct)
            .Include(a => a.Allocations).ThenInclude(x => x.Member)
            .Include(a => a.Allocations).ThenInclude(x => x.Loan)
            .Include(a => a.Allocations).ThenInclude(x => x.GuarantorMember)
            .Include(a => a.ApprovalHistory)
            .FirstOrDefaultAsync(a => a.Id == id, ct);

        if (app is null || !CanAccessBranch(app.BranchId))
            return null;

        return MapGroupLoanDetail(app);
    }

    public async Task<GroupLoanOperationResult> SaveGroupLoanApplicationAsync(SaveGroupLoanApplicationRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Purpose))
            return new GroupLoanOperationResult(false, "Loan purpose is required.", 400);

        if (request.MemberRequests is null || request.MemberRequests.Count == 0)
            return new GroupLoanOperationResult(false, "At least one group member loan allocation is required.", 400);

        var samity = await _db.Samities
            .Include(s => s.Members)
            .FirstOrDefaultAsync(s => s.Id == request.SamityId, ct);

        if (samity is null)
            return new GroupLoanOperationResult(false, "Samity not found.", 404);
        if (!CanAccessBranch(samity.BranchId))
            return new GroupLoanOperationResult(false, "You are not authorized to apply for a group loan in another branch.", 403);
        if (!samity.Status.Equals("Active", StringComparison.OrdinalIgnoreCase))
            return new GroupLoanOperationResult(false, "Only Active samities can apply for a group loan.", 400);
        if (samity.VerificationStatus != GroupVerificationStatus.Verified)
            return new GroupLoanOperationResult(false, "Samity formation must be Verified before applying for a group loan.", 400);

        var product = await _db.LoanProducts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.LoanProductId && p.IsActive, ct);
        if (product is null)
            return new GroupLoanOperationResult(false, "Selected loan product is invalid or inactive.", 400);
        if (!product.IsGroupLoanEligible)
            return new GroupLoanOperationResult(false, $"Loan product '{product.NameEn}' is not enabled for group lending.", 400);

        var activeMemberIds = samity.Members.Where(m => m.IsActive).Select(m => m.MemberId).ToHashSet();
        if (activeMemberIds.Count < product.MinGroupSize)
            return new GroupLoanOperationResult(false, $"Product '{product.NameEn}' requires at least {product.MinGroupSize} active group members.", 400);

        if (request.InstallmentCount < 1)
            return new GroupLoanOperationResult(false, "Installment count must be at least 1.", 400);
        if (request.AnnualInterestRate < 0m || request.AnnualInterestRate > 100m)
            return new GroupLoanOperationResult(false, "Interest rate must be between 0% and 100%.", 400);
        if (!Enum.IsDefined(request.InterestMethod) || !Enum.IsDefined(request.RepaymentMethod))
            return new GroupLoanOperationResult(false, "Invalid interest method or repayment method.", 400);
        if (request.Frequency is not (InstallmentFrequency.Weekly or InstallmentFrequency.Monthly))
            return new GroupLoanOperationResult(false, "Only Weekly and Monthly installment frequencies are supported for group loans.", 400);

        var distinctRequests = request.MemberRequests.Where(r => r.RequestedAmount > 0m).ToList();
        if (distinctRequests.Count == 0)
            return new GroupLoanOperationResult(false, "At least one member must have a positive requested amount.", 400);
        if (distinctRequests.Select(r => r.MemberId).Distinct().Count() != distinctRequests.Count)
            return new GroupLoanOperationResult(false, "Duplicate member entries are not allowed in a group loan application.", 400);

        var sumRequested = R2(distinctRequests.Sum(r => r.RequestedAmount));
        if (R2(request.RequestedAmount) != sumRequested)
            return new GroupLoanOperationResult(false, $"Total requested group amount (৳{request.RequestedAmount:N2}) must equal the sum of member requests (৳{sumRequested:N2}).", 400);

        if (product.GroupMaxAmount.HasValue && sumRequested > product.GroupMaxAmount.Value)
            return new GroupLoanOperationResult(false, $"Total group request exceeds product group limit (৳{product.GroupMaxAmount.Value:N2}).", 400);

        var eligibilityMap = (await EvaluateGroupMembersEligibilityAsync(samity.Id, product.Id, ct))
            .ToDictionary(e => e.MemberId);

        foreach (var mr in distinctRequests)
        {
            if (!activeMemberIds.Contains(mr.MemberId))
                return new GroupLoanOperationResult(false, "All borrowers must be active members of the selected samity.", 400);
            if (mr.RequestedAmount < product.MinAmount || mr.RequestedAmount > product.MaxAmount)
                return new GroupLoanOperationResult(false, $"Each member's loan amount must be between ৳{product.MinAmount:N2} and ৳{product.MaxAmount:N2}.", 400);

            if (!eligibilityMap.TryGetValue(mr.MemberId, out var elig) || !elig.IsEligible)
                return new GroupLoanOperationResult(false, $"Member {elig?.MemberName ?? mr.MemberId.ToString()} is ineligible: {elig?.EligibilityNotes}", 400);

            if (product.MinSavingsPercent > 0m)
            {
                var requiredSavings = R2(mr.RequestedAmount * product.MinSavingsPercent / 100m);
                if (elig.SavingsBalance < requiredSavings)
                    return new GroupLoanOperationResult(false, $"Member {elig.MemberName} needs at least ৳{requiredSavings:N2} savings ({product.MinSavingsPercent}%).", 400);
            }

            if (mr.GuarantorMemberId.HasValue)
            {
                if (mr.GuarantorMemberId.Value == mr.MemberId)
                    return new GroupLoanOperationResult(false, "A member cannot be their own guarantor.", 400);
                if (!activeMemberIds.Contains(mr.GuarantorMemberId.Value))
                    return new GroupLoanOperationResult(false, "Guarantor must be an active member of the same samity.", 400);
            }
        }

        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            var requestedMemberIds = distinctRequests.Select(r => r.MemberId).Distinct().ToList();
            var ownsTx = _db.Database.CurrentTransaction is null;

            async Task<GroupLoanOperationResult> ExecuteUpdateGroupLoanAsync()
            {
                await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;
                try
                {
                    var existingMemberIds = await _db.GroupLoanMemberAllocations
                        .AsNoTracking()
                        .Where(a => a.GroupLoanApplicationId == request.Id.Value)
                        .Select(a => a.MemberId)
                        .ToListAsync(ct);

                    var lockMemberIds = existingMemberIds
                        .Concat(requestedMemberIds)
                        .Distinct()
                        .ToList();

                    await MemberRowLockHelper.AcquireMemberLocksOrderedAsync(_db, _tenant.TenantId, lockMemberIds, ct);

                    var editApp = await _db.GroupLoanApplications
                        .Include(a => a.Allocations)
                        .FirstOrDefaultAsync(a => a.Id == request.Id.Value, ct);
                    if (editApp is null)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new GroupLoanOperationResult(false, "Group loan application not found.", 404);
                    }
                    if (!CanAccessBranch(editApp.BranchId))
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new GroupLoanOperationResult(false, "Cross-branch access denied.", 403);
                    }
                    if (editApp.Status != GroupLoanStatus.Draft && editApp.Status != GroupLoanStatus.Returned)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new GroupLoanOperationResult(false, "Only Draft or Returned group loan applications can be edited.", 400);
                    }

                    var inactiveMember = await _db.Members.AsNoTracking()
                        .Where(m => requestedMemberIds.Contains(m.Id) && (m.Status != MemberStatus.Active || m.VerificationStatus != KycVerificationStatus.Verified))
                        .Select(m => m.MemberCode)
                        .FirstOrDefaultAsync(ct);
                    if (inactiveMember is not null)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new GroupLoanOperationResult(false, $"Member {inactiveMember} is not Active & Verified for group loan update.", 400);
                    }

                    var lockedEligibilityMap = (await EvaluateGroupMembersEligibilityAsync(samity.Id, product.Id, ct))
                        .ToDictionary(e => e.MemberId);
                    foreach (var mr in distinctRequests)
                    {
                        if (!lockedEligibilityMap.TryGetValue(mr.MemberId, out var lockedElig) || !lockedElig.IsEligible)
                        {
                            if (tx is not null) await tx.RollbackAsync(ct);
                            return new GroupLoanOperationResult(false, $"Member {lockedElig?.MemberName ?? mr.MemberId.ToString()} is ineligible: {lockedElig?.EligibilityNotes}", 400);
                        }

                        if (product.MinSavingsPercent > 0m)
                        {
                            var requiredSavings = R2(mr.RequestedAmount * product.MinSavingsPercent / 100m);
                            if (lockedElig.SavingsBalance < requiredSavings)
                            {
                                if (tx is not null) await tx.RollbackAsync(ct);
                                return new GroupLoanOperationResult(false, $"Member {lockedElig.MemberName} needs at least ৳{requiredSavings:N2} savings ({product.MinSavingsPercent}%).", 400);
                            }
                        }
                    }

                    _db.GroupLoanMemberAllocations.RemoveRange(editApp.Allocations);

                    editApp.LoanProductId = product.Id;
                    editApp.Purpose = request.Purpose.Trim();
                    editApp.RequestedAmount = sumRequested;
                    editApp.ApprovedAmount = 0m;
                    editApp.AnnualInterestRate = request.AnnualInterestRate;
                    editApp.InterestMethod = request.InterestMethod;
                    editApp.RepaymentMethod = request.RepaymentMethod;
                    editApp.Frequency = request.Frequency;
                    editApp.InstallmentCount = request.InstallmentCount;
                    editApp.GracePeriodDays = Math.Max(0, request.GracePeriodDays);
                    editApp.HolidayRule = request.HolidayRule;
                    editApp.MonthEndRule = string.IsNullOrWhiteSpace(request.MonthEndRule) ? "clamp" : request.MonthEndRule.Trim();
                    editApp.FirstInstallmentDate = request.FirstInstallmentDate;
                    editApp.Status = request.SubmitImmediately ? GroupLoanStatus.Submitted : GroupLoanStatus.Draft;

                    foreach (var mr in distinctRequests)
                    {
                        var elig = lockedEligibilityMap[mr.MemberId];
                        var guarantorId = mr.GuarantorMemberId;
                        if (!guarantorId.HasValue && product.RequireGroupGuarantee)
                        {
                            guarantorId = samity.LeaderMemberId != mr.MemberId
                                ? samity.LeaderMemberId
                                : activeMemberIds.FirstOrDefault(x => x != mr.MemberId);
                        }

                        _db.GroupLoanMemberAllocations.Add(new GroupLoanMemberAllocation
                        {
                            TenantId = _tenant.TenantId,
                            GroupLoanApplicationId = editApp.Id,
                            MemberId = mr.MemberId,
                            RequestedAmount = R2(mr.RequestedAmount),
                            ApprovedAmount = 0m,
                            ProcessingFee = R2(mr.RequestedAmount * product.ProcessingFeePercent / 100m),
                            EstimatedMonthlyCapacity = elig.EstimatedMonthlyCapacity,
                            ExistingOutstanding = elig.ExistingOutstanding,
                            SavingsBalance = elig.SavingsBalance,
                            IsEligible = elig.IsEligible,
                            EligibilityNotes = elig.EligibilityNotes,
                            GuarantorMemberId = guarantorId,
                            GuarantorNotes = mr.GuarantorNotes?.Trim()
                        });
                    }

                    _db.GroupLoanApprovalHistories.Add(new GroupLoanApprovalHistory
                    {
                        TenantId = _tenant.TenantId,
                        GroupLoanApplicationId = editApp.Id,
                        Stage = request.SubmitImmediately ? "Submitted" : "Draft Saved",
                        ActorUserId = _tenant.UserId,
                        ActorName = _tenant.UserName ?? "system",
                        ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
                        Amount = sumRequested,
                        Remarks = editApp.Purpose,
                        TimestampUtc = DateTime.UtcNow
                    });

                    await _db.SaveChangesAsync(ct);
                    if (tx is not null) await tx.CommitAsync(ct);
                    var updatedDetail = await GetGroupLoanByIdAsync(editApp.Id, ct);
                    return new GroupLoanOperationResult(true, null, 200, updatedDetail);
                }
                catch
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    throw;
                }
            }

            return ownsTx
                ? await _db.Database.CreateExecutionStrategy().ExecuteAsync(ExecuteUpdateGroupLoanAsync)
                : await ExecuteUpdateGroupLoanAsync();
        }
        else
        {
            var year = DateTime.UtcNow.Year;
            const int maxRetries = 5;
            var requestedMemberIds = distinctRequests.Select(r => r.MemberId).Distinct().ToList();
            var ownsTx = _db.Database.CurrentTransaction is null;

            async Task<GroupLoanOperationResult> ExecuteCreateGroupLoanAsync()
            {
                await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;
                try
                {
                    await MemberRowLockHelper.AcquireMemberLocksOrderedAsync(_db, _tenant.TenantId, requestedMemberIds, ct);

                    var lockedSamity = await _db.Samities.AsNoTracking()
                        .Include(s => s.Members)
                        .FirstOrDefaultAsync(s => s.Id == samity.Id, ct);
                    if (lockedSamity is null ||
                        !lockedSamity.Status.Equals("Active", StringComparison.OrdinalIgnoreCase) ||
                        lockedSamity.VerificationStatus != GroupVerificationStatus.Verified)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new GroupLoanOperationResult(false, "Samity must be Active and Verified for group loan creation.", 400);
                    }

                    var lockedActiveMemberIds = lockedSamity.Members.Where(m => m.IsActive).Select(m => m.MemberId).ToHashSet();
                    if (lockedActiveMemberIds.Count < product.MinGroupSize)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new GroupLoanOperationResult(false, $"Product '{product.NameEn}' requires at least {product.MinGroupSize} active group members.", 400);
                    }

                    var inactiveMember = await _db.Members.AsNoTracking()
                        .Where(m => requestedMemberIds.Contains(m.Id) && (m.Status != MemberStatus.Active || m.VerificationStatus != KycVerificationStatus.Verified))
                        .Select(m => m.MemberCode)
                        .FirstOrDefaultAsync(ct);
                    if (inactiveMember is not null)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new GroupLoanOperationResult(false, $"Member {inactiveMember} is not Active & Verified for group loan creation.", 400);
                    }

                    var lockedEligibilityMap = (await EvaluateGroupMembersEligibilityAsync(samity.Id, product.Id, ct))
                        .ToDictionary(e => e.MemberId);
                    foreach (var mr in distinctRequests)
                    {
                        if (!lockedActiveMemberIds.Contains(mr.MemberId))
                        {
                            if (tx is not null) await tx.RollbackAsync(ct);
                            return new GroupLoanOperationResult(false, "All borrowers must be active members of the selected samity.", 400);
                        }

                        if (!lockedEligibilityMap.TryGetValue(mr.MemberId, out var lockedElig) || !lockedElig.IsEligible)
                        {
                            if (tx is not null) await tx.RollbackAsync(ct);
                            return new GroupLoanOperationResult(false, $"Member {lockedElig?.MemberName ?? mr.MemberId.ToString()} is ineligible: {lockedElig?.EligibilityNotes}", 400);
                        }

                        if (product.MinSavingsPercent > 0m)
                        {
                            var requiredSavings = R2(mr.RequestedAmount * product.MinSavingsPercent / 100m);
                            if (lockedElig.SavingsBalance < requiredSavings)
                            {
                                if (tx is not null) await tx.RollbackAsync(ct);
                                return new GroupLoanOperationResult(false, $"Member {lockedElig.MemberName} needs at least ৳{requiredSavings:N2} savings ({product.MinSavingsPercent}%).", 400);
                            }
                        }
                    }

                    for (var attempt = 0; attempt < maxRetries; attempt++)
                    {
                        var code = await NextGroupLoanCodeAsync(year, ct);
                        var app = new GroupLoanApplication
                        {
                            TenantId = _tenant.TenantId,
                            ApplicationCode = code,
                            SamityId = samity.Id,
                            BranchId = samity.BranchId,
                            CreatedByUserId = _tenant.UserId,
                            CreatedByName = _tenant.UserName ?? "system",
                            LoanProductId = product.Id,
                            Purpose = request.Purpose.Trim(),
                            RequestedAmount = sumRequested,
                            ApprovedAmount = 0m,
                            AnnualInterestRate = request.AnnualInterestRate,
                            InterestMethod = request.InterestMethod,
                            RepaymentMethod = request.RepaymentMethod,
                            Frequency = request.Frequency,
                            InstallmentCount = request.InstallmentCount,
                            GracePeriodDays = Math.Max(0, request.GracePeriodDays),
                            HolidayRule = request.HolidayRule,
                            MonthEndRule = string.IsNullOrWhiteSpace(request.MonthEndRule) ? "clamp" : request.MonthEndRule.Trim(),
                            FirstInstallmentDate = request.FirstInstallmentDate,
                            Status = request.SubmitImmediately ? GroupLoanStatus.Submitted : GroupLoanStatus.Draft
                        };
                        _db.GroupLoanApplications.Add(app);

                        foreach (var mr in distinctRequests)
                        {
                            var elig = lockedEligibilityMap[mr.MemberId];
                            var guarantorId = mr.GuarantorMemberId;
                            if (!guarantorId.HasValue && product.RequireGroupGuarantee)
                            {
                                guarantorId = lockedSamity.LeaderMemberId != mr.MemberId
                                    ? lockedSamity.LeaderMemberId
                                    : lockedActiveMemberIds.FirstOrDefault(x => x != mr.MemberId);
                            }

                            _db.GroupLoanMemberAllocations.Add(new GroupLoanMemberAllocation
                            {
                                TenantId = _tenant.TenantId,
                                GroupLoanApplicationId = app.Id,
                                MemberId = mr.MemberId,
                                RequestedAmount = R2(mr.RequestedAmount),
                                ApprovedAmount = 0m,
                                ProcessingFee = R2(mr.RequestedAmount * product.ProcessingFeePercent / 100m),
                                EstimatedMonthlyCapacity = elig.EstimatedMonthlyCapacity,
                                ExistingOutstanding = elig.ExistingOutstanding,
                                SavingsBalance = elig.SavingsBalance,
                                IsEligible = elig.IsEligible,
                                EligibilityNotes = elig.EligibilityNotes,
                                GuarantorMemberId = guarantorId,
                                GuarantorNotes = mr.GuarantorNotes?.Trim()
                            });
                        }

                        _db.GroupLoanApprovalHistories.Add(new GroupLoanApprovalHistory
                        {
                            TenantId = _tenant.TenantId,
                            GroupLoanApplicationId = app.Id,
                            Stage = request.SubmitImmediately ? "Submitted" : "Draft Saved",
                            ActorUserId = _tenant.UserId,
                            ActorName = _tenant.UserName ?? "system",
                            ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
                            Amount = sumRequested,
                            Remarks = app.Purpose,
                            TimestampUtc = DateTime.UtcNow
                        });

                        var sp = $"gl_{attempt}";
                        if (tx is not null) await tx.CreateSavepointAsync(sp, ct);
                        try
                        {
                            await _db.SaveChangesAsync(ct);
                            if (tx is not null) await tx.CommitAsync(ct);
                            var createdDetail = await GetGroupLoanByIdAsync(app.Id, ct);
                            return new GroupLoanOperationResult(true, null, 200, createdDetail);
                        }
                        catch (DbUpdateException ex) when (attempt < maxRetries - 1 && IsUniqueKeyViolation(ex, "IX_GroupLoanApplications_TenantId_ApplicationCode"))
                        {
                            if (tx is not null) await tx.RollbackToSavepointAsync(sp, ct);
                            _db.ChangeTracker.Clear();
                        }
                    }

                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new GroupLoanOperationResult(false, "Unable to allocate a unique Group Loan application code after concurrent retries.", 409);
                }
                catch
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    throw;
                }
            }

            return ownsTx
                ? await _db.Database.CreateExecutionStrategy().ExecuteAsync(ExecuteCreateGroupLoanAsync)
                : await ExecuteCreateGroupLoanAsync();
        }
    }

    public async Task<GroupLoanOperationResult> ReviewGroupLoanAsync(Guid id, ReviewGroupLoanRequest request, CancellationToken ct = default)
    {
        var app = await _db.GroupLoanApplications
            .Include(a => a.Samity).ThenInclude(s => s!.Members)
            .Include(a => a.LoanProduct)
            .Include(a => a.Allocations).ThenInclude(x => x.Member)
            .FirstOrDefaultAsync(a => a.Id == id, ct);

        if (app is null)
            return new GroupLoanOperationResult(false, "Group loan application not found.", 404);
        if (!CanAccessBranch(app.BranchId))
            return new GroupLoanOperationResult(false, "Cross-branch access denied.", 403);

        var action = (request.Action ?? string.Empty).Trim();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var currentUserId = _tenant.UserId;

        if (action.Equals("Submit", StringComparison.OrdinalIgnoreCase))
        {
            if (app.Status != GroupLoanStatus.Draft && app.Status != GroupLoanStatus.Returned)
                return new GroupLoanOperationResult(false, "Only Draft or Returned applications can be submitted.", 400);

            app.Status = GroupLoanStatus.Submitted;
            _db.GroupLoanApprovalHistories.Add(new GroupLoanApprovalHistory
            {
                TenantId = _tenant.TenantId,
                GroupLoanApplicationId = app.Id,
                Stage = "Submitted",
                ActorUserId = currentUserId,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
                Amount = app.RequestedAmount,
                Remarks = request.Remarks?.Trim()
            });
            await _db.SaveChangesAsync(ct);
            return new GroupLoanOperationResult(true, null, 200, await GetGroupLoanByIdAsync(app.Id, ct));
        }

        // Maker-checker check for Verify / Recommend / Approve
        if (action.Equals("Verify", StringComparison.OrdinalIgnoreCase) ||
            action.Equals("Recommend", StringComparison.OrdinalIgnoreCase) ||
            action.Equals("Approve", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(app.CreatedByUserId) &&
                !string.IsNullOrWhiteSpace(currentUserId) &&
                app.CreatedByUserId.Equals(currentUserId, StringComparison.OrdinalIgnoreCase))
            {
                return new GroupLoanOperationResult(false, "Maker-checker violation: applicant cannot verify, recommend, or approve their own group loan application.", 403);
            }
        }

        if (action.Equals("Return", StringComparison.OrdinalIgnoreCase) || action.Equals("Reject", StringComparison.OrdinalIgnoreCase))
        {
            if (app.Status == GroupLoanStatus.Disbursed || app.Status == GroupLoanStatus.Closed)
                return new GroupLoanOperationResult(false, "Disbursed or closed group loans cannot be returned or rejected.", 400);
            if (string.IsNullOrWhiteSpace(request.Remarks))
                return new GroupLoanOperationResult(false, "Remarks are required when returning or rejecting an application.", 400);

            app.Status = action.Equals("Return", StringComparison.OrdinalIgnoreCase)
                ? GroupLoanStatus.Returned
                : GroupLoanStatus.Rejected;
            app.Remarks = request.Remarks.Trim();

            _db.GroupLoanApprovalHistories.Add(new GroupLoanApprovalHistory
            {
                TenantId = _tenant.TenantId,
                GroupLoanApplicationId = app.Id,
                Stage = app.Status.ToString(),
                ActorUserId = currentUserId,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.Manager,
                Amount = app.RequestedAmount,
                Remarks = app.Remarks
            });
            await _db.SaveChangesAsync(ct);
            return new GroupLoanOperationResult(true, null, 200, await GetGroupLoanByIdAsync(app.Id, ct));
        }

        if (action.Equals("Verify", StringComparison.OrdinalIgnoreCase))
        {
            if (app.Status != GroupLoanStatus.Submitted)
                return new GroupLoanOperationResult(false, "Only Submitted applications can be verified.", 400);
            if (app.Samity?.VerificationStatus != GroupVerificationStatus.Verified)
                return new GroupLoanOperationResult(false, "Samity formation must be Verified.", 400);

            app.Status = GroupLoanStatus.Verified;
            app.VerifiedByUserId = currentUserId;
            app.VerifiedDate = today;
            app.Remarks = request.Remarks?.Trim();
            _db.GroupLoanApprovalHistories.Add(new GroupLoanApprovalHistory
            {
                TenantId = _tenant.TenantId,
                GroupLoanApplicationId = app.Id,
                Stage = "Verified",
                ActorUserId = currentUserId,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.Manager,
                Amount = app.RequestedAmount,
                Remarks = app.Remarks
            });
            await _db.SaveChangesAsync(ct);
            return new GroupLoanOperationResult(true, null, 200, await GetGroupLoanByIdAsync(app.Id, ct));
        }

        if (action.Equals("Recommend", StringComparison.OrdinalIgnoreCase))
        {
            if (_tenant.UserRole is not (AppRoles.Admin or AppRoles.Manager))
                return new GroupLoanOperationResult(false, "Only Admin or Manager can recommend a group loan.", 403);
            if (app.Status != GroupLoanStatus.Verified)
                return new GroupLoanOperationResult(false, "Only Verified applications can be recommended.", 400);

            app.Status = GroupLoanStatus.Recommended;
            app.RecommendedByUserId = currentUserId;
            app.RecommendedDate = today;
            app.Remarks = request.Remarks?.Trim();
            _db.GroupLoanApprovalHistories.Add(new GroupLoanApprovalHistory
            {
                TenantId = _tenant.TenantId,
                GroupLoanApplicationId = app.Id,
                Stage = "Recommended",
                ActorUserId = currentUserId,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.Manager,
                Amount = app.RequestedAmount,
                Remarks = app.Remarks
            });
            await _db.SaveChangesAsync(ct);
            return new GroupLoanOperationResult(true, null, 200, await GetGroupLoanByIdAsync(app.Id, ct));
        }

        if (action.Equals("Approve", StringComparison.OrdinalIgnoreCase))
        {
            if (_tenant.UserRole is not (AppRoles.Admin or AppRoles.Manager))
                return new GroupLoanOperationResult(false, "Only Admin or Manager can approve a group loan.", 403);
            if (app.Status != GroupLoanStatus.Verified && app.Status != GroupLoanStatus.Recommended)
                return new GroupLoanOperationResult(false, "Only Verified or Recommended applications can be approved.", 400);

            var product = app.LoanProduct!;
            var approvalMap = (request.MemberApprovals ?? new List<GroupMemberApprovalInput>())
                .ToDictionary(x => x.MemberId, x => R2(x.ApprovedAmount));
            var memberIds = app.Allocations.Select(a => a.MemberId).Distinct().ToList();
            var ownsTx = _db.Database.CurrentTransaction is null;

            async Task<GroupLoanOperationResult> ExecuteApproveGroupLoanAsync()
            {
                await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;
                try
                {
                    await MemberRowLockHelper.AcquireMemberLocksOrderedAsync(_db, _tenant.TenantId, memberIds, ct);

                    var currentStatus = await _db.GroupLoanApplications
                        .AsNoTracking()
                        .Where(a => a.Id == id)
                        .Select(a => a.Status)
                        .FirstOrDefaultAsync(ct);
                    if (currentStatus != GroupLoanStatus.Verified && currentStatus != GroupLoanStatus.Recommended)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new GroupLoanOperationResult(false, "Only Verified or Recommended applications can be approved.", 400);
                    }

                    var lockedMembers = await _db.Members
                        .AsNoTracking()
                        .Where(m => memberIds.Contains(m.Id))
                        .ToDictionaryAsync(m => m.Id, ct);

                    foreach (var alloc in app.Allocations)
                    {
                        if (!lockedMembers.TryGetValue(alloc.MemberId, out var member) ||
                            member.Status != MemberStatus.Active ||
                            member.VerificationStatus != KycVerificationStatus.Verified)
                        {
                            if (tx is not null) await tx.RollbackAsync(ct);
                            var label = member is not null ? $"{member.FullName} ({member.MemberCode})" : alloc.MemberId.ToString();
                            return new GroupLoanOperationResult(false, $"Cannot approve: member {label} is not Active & Verified.", 400);
                        }
                    }

                    var eligibilityMap = (await EvaluateGroupMembersEligibilityAsync(app.SamityId, app.LoanProductId, ct))
                        .ToDictionary(e => e.MemberId);

                    decimal totalApproved = 0m;
                    foreach (var alloc in app.Allocations)
                    {
                        var approvedAmt = approvalMap.TryGetValue(alloc.MemberId, out var specified)
                            ? specified
                            : alloc.RequestedAmount;

                        if (approvedAmt <= 0m)
                        {
                            if (tx is not null) await tx.RollbackAsync(ct);
                            return new GroupLoanOperationResult(false, $"Approved amount for {alloc.Member?.FullName ?? alloc.MemberId.ToString()} must be positive.", 400);
                        }
                        if (approvedAmt < product.MinAmount || approvedAmt > product.MaxAmount)
                        {
                            if (tx is not null) await tx.RollbackAsync(ct);
                            return new GroupLoanOperationResult(false, $"Approved amount for {alloc.Member?.FullName} must be between ৳{product.MinAmount:N2} and ৳{product.MaxAmount:N2}.", 400);
                        }

                        if (!eligibilityMap.TryGetValue(alloc.MemberId, out var elig) || !elig.IsEligible)
                        {
                            if (tx is not null) await tx.RollbackAsync(ct);
                            return new GroupLoanOperationResult(false, $"Cannot approve: member {alloc.Member?.FullName} is ineligible ({elig?.EligibilityNotes}).", 400);
                        }

                        alloc.ApprovedAmount = approvedAmt;
                        alloc.ProcessingFee = R2(approvedAmt * product.ProcessingFeePercent / 100m);
                        alloc.IsEligible = true;
                        alloc.EligibilityNotes = "Verified & Approved";
                        totalApproved = R2(totalApproved + approvedAmt);
                    }

                    if (product.GroupMaxAmount.HasValue && totalApproved > product.GroupMaxAmount.Value)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new GroupLoanOperationResult(false, $"Total approved group amount (৳{totalApproved:N2}) exceeds product group limit (৳{product.GroupMaxAmount.Value:N2}).", 400);
                    }

                    var year = DateTime.UtcNow.Year;
                    const int maxRetries = 5;
                    for (var attempt = 0; attempt < maxRetries; attempt++)
                    {
                        var sp = $"ln_app_{attempt}";
                        if (tx is not null) await tx.CreateSavepointAsync(sp, ct);

                        var nextCode = await NextLoanCodeAsync(year, ct);
                        var prefix = $"LN-{year}-";
                        var loanSeq = ParseTrailingInt(nextCode, prefix);

                        foreach (var alloc in app.Allocations)
                        {
                            var loanCode = $"{prefix}{loanSeq:D4}";
                            loanSeq++;

                            var individualLoan = new Loan
                            {
                                TenantId = _tenant.TenantId,
                                BranchId = app.BranchId,
                                MemberId = alloc.MemberId,
                                LoanProductId = app.LoanProductId,
                                SamityId = app.SamityId,
                                GroupLoanApplicationId = app.Id,
                                LoanCode = loanCode,
                                Purpose = $"{app.Purpose} (Group {app.ApplicationCode})",
                                RequestedAmount = alloc.RequestedAmount,
                                RecommendedAmount = alloc.RequestedAmount,
                                ApprovedAmount = alloc.ApprovedAmount,
                                AnnualInterestRate = app.AnnualInterestRate,
                                InterestMethod = app.InterestMethod,
                                RepaymentMethod = app.RepaymentMethod,
                                Frequency = app.Frequency,
                                InstallmentCount = app.InstallmentCount,
                                GracePeriodDays = app.GracePeriodDays,
                                HolidayRule = app.HolidayRule,
                                MonthEndRule = app.MonthEndRule,
                                FirstInstallmentDate = app.FirstInstallmentDate,
                                GuarantorContact = alloc.GuarantorMember?.FullName,
                                ApprovalRemarks = request.Remarks?.Trim(),
                                Status = LoanStatus.Approved,
                                ApplicationDate = app.ApplicationDate,
                                VerifiedDate = app.VerifiedDate ?? today,
                                ApprovedDate = today,
                                CreatedByUserId = app.CreatedByUserId
                            };

                            _db.Loans.Add(individualLoan);
                            _db.LoanApprovalHistories.Add(new LoanApprovalHistory
                            {
                                TenantId = _tenant.TenantId,
                                LoanId = individualLoan.Id,
                                Stage = "Approved",
                                ActorName = _tenant.UserName ?? "system",
                                ActorRole = _tenant.UserRole ?? AppRoles.Manager,
                                Amount = alloc.ApprovedAmount,
                                Remarks = $"Approved via Group Loan {app.ApplicationCode}"
                            });

                            alloc.LoanId = individualLoan.Id;
                        }

                        app.ApprovedAmount = totalApproved;
                        app.Status = GroupLoanStatus.Approved;
                        app.ApprovedByUserId = currentUserId;
                        app.ApprovedDate = today;
                        app.Remarks = request.Remarks?.Trim();

                        _db.GroupLoanApprovalHistories.Add(new GroupLoanApprovalHistory
                        {
                            TenantId = _tenant.TenantId,
                            GroupLoanApplicationId = app.Id,
                            Stage = "Approved",
                            ActorUserId = currentUserId,
                            ActorName = _tenant.UserName ?? "system",
                            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
                            Amount = totalApproved,
                            Remarks = app.Remarks
                        });

                        try
                        {
                            await _db.SaveChangesAsync(ct);
                            if (tx is not null) await tx.CommitAsync(ct);
                            break;
                        }
                        catch (DbUpdateException ex) when (attempt < maxRetries - 1 && IsUniqueKeyViolation(ex, "IX_Loans_TenantId_LoanCode"))
                        {
                            if (tx is not null) await tx.RollbackToSavepointAsync(sp, ct);
                            foreach (var entry in _db.ChangeTracker.Entries<Loan>().Where(e => e.State == EntityState.Added).ToList())
                                entry.State = EntityState.Detached;
                            foreach (var entry in _db.ChangeTracker.Entries<LoanApprovalHistory>().Where(e => e.State == EntityState.Added).ToList())
                                entry.State = EntityState.Detached;
                            foreach (var entry in _db.ChangeTracker.Entries<GroupLoanApprovalHistory>().Where(e => e.State == EntityState.Added).ToList())
                                entry.State = EntityState.Detached;
                            foreach (var alloc in app.Allocations)
                                alloc.LoanId = null;
                            if (attempt == maxRetries - 1) throw;
                        }
                    }

                    return new GroupLoanOperationResult(true, null, 200, await GetGroupLoanByIdAsync(app.Id, ct));
                }
                catch
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    throw;
                }
            }

            return ownsTx
                ? await _db.Database.CreateExecutionStrategy().ExecuteAsync(ExecuteApproveGroupLoanAsync)
                : await ExecuteApproveGroupLoanAsync();
        }

        return new GroupLoanOperationResult(false, "Invalid review action.", 400);
    }

    public async Task<GroupLoanOperationResult> DisburseGroupLoanAsync(Guid id, DisburseGroupLoanRequest request, CancellationToken ct = default)
    {
        var disbursedDate = request.DisbursedDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        try
        {
            if (_db.Database.IsSqlServer())
            {
                await _db.Database.ExecuteSqlRawAsync(
                    "SELECT Id FROM dbo.GroupLoanApplications WITH (UPDLOCK, ROWLOCK) WHERE Id = {0} AND TenantId = {1}",
                    id, _tenant.TenantId);
            }

            var app = await _db.GroupLoanApplications
                .Include(a => a.Allocations).ThenInclude(x => x.Member)
                .Include(a => a.Allocations).ThenInclude(x => x.Loan)
                .FirstOrDefaultAsync(a => a.Id == id, ct);

            if (app is null)
            {
                await tx.RollbackAsync(ct);
                return new GroupLoanOperationResult(false, "Group loan application not found.", 404);
            }
            if (!CanAccessBranch(app.BranchId))
            {
                await tx.RollbackAsync(ct);
                return new GroupLoanOperationResult(false, "Cross-branch access denied.", 403);
            }
            if (app.Status == GroupLoanStatus.Disbursed || app.Status == GroupLoanStatus.Closed)
            {
                await tx.RollbackAsync(ct);
                return new GroupLoanOperationResult(false, $"Group loan {app.ApplicationCode} has already been disbursed.", 409);
            }
            if (app.Status != GroupLoanStatus.Approved)
            {
                await tx.RollbackAsync(ct);
                return new GroupLoanOperationResult(false, "Only Approved group loans can be disbursed.", 400);
            }

            if (app.Allocations.Count == 0 || app.Allocations.Any(x => !x.LoanId.HasValue))
            {
                await tx.RollbackAsync(ct);
                return new GroupLoanOperationResult(false, "Individual member loan accounts are missing for this group loan.", 400);
            }

            var allocationTotal = R2(app.Allocations.Sum(x => x.ApprovedAmount));
            if (allocationTotal != R2(app.ApprovedAmount))
            {
                await tx.RollbackAsync(ct);
                return new GroupLoanOperationResult(false, "Member allocations do not reconcile with approved group amount.", 400);
            }

            foreach (var alloc in app.Allocations.OrderBy(a => a.Member?.MemberCode))
            {
                var disbResult = await _disbursementService.DisburseAsync(
                    alloc.LoanId!.Value,
                    new DisburseLoanRequest(
                        request.DisbursementMethod,
                        alloc.ProcessingFee,
                        0m,
                        disbursedDate,
                        request.ReferenceNo,
                        $"Group {app.ApplicationCode}: {request.Remarks}".Trim()),
                    ct);

                if (!disbResult.Succeeded)
                {
                    await tx.RollbackAsync(ct);
                    return new GroupLoanOperationResult(false, disbResult.ErrorMessage ?? "Group disbursement failed.", disbResult.StatusCode);
                }
            }

            app.DisbursementMethod = string.IsNullOrWhiteSpace(request.DisbursementMethod) ? "Cash" : request.DisbursementMethod.Trim();
            app.DisbursedDate = disbursedDate;
            app.Status = GroupLoanStatus.Disbursed;

            _db.GroupLoanApprovalHistories.Add(new GroupLoanApprovalHistory
            {
                TenantId = _tenant.TenantId,
                GroupLoanApplicationId = app.Id,
                Stage = "Disbursed",
                ActorUserId = _tenant.UserId,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
                Amount = app.ApprovedAmount,
                Remarks = $"Disbursed {app.Allocations.Count} member loans via {app.DisbursementMethod}"
            });

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }

        return new GroupLoanOperationResult(true, null, 200, await GetGroupLoanByIdAsync(id, ct));
    }

    public async Task<GroupCollectionSheetDto?> GetGroupCollectionSheetAsync(Guid samityId, DateOnly? asOfDate = null, CancellationToken ct = default)
    {
        var samity = await _db.Samities.AsNoTracking()
            .Include(s => s.Branch)
            .Include(s => s.Members)
            .FirstOrDefaultAsync(s => s.Id == samityId, ct);

        if (samity is null || !CanAccessBranch(samity.BranchId))
            return null;

        var targetDate = asOfDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var activeMemberIds = samity.Members.Where(m => m.IsActive).Select(m => m.MemberId).ToHashSet();

        var activeLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active &&
                        (l.SamityId == samityId || (l.SamityId == null && activeMemberIds.Contains(l.MemberId))))
            .OrderBy(l => l.Member!.MemberCode)
            .ToListAsync(ct);

        var rows = new List<GroupMemberCollectionRowDto>();
        foreach (var loan in activeLoans)
        {
            var unpaid = loan.ScheduleItems.Where(s => s.TotalDue > s.TotalPaid).OrderBy(s => s.InstallmentNo).ToList();
            if (unpaid.Count == 0) continue;

            var dueUpTo = R2(unpaid.Where(s => s.DueDate <= targetDate).Sum(s => s.TotalDue - s.TotalPaid));
            var overdue = R2(unpaid.Where(s => s.DueDate < targetDate).Sum(s => s.TotalDue - s.TotalPaid));
            var totalOut = R2(unpaid.Sum(s => s.TotalDue - s.TotalPaid));
            var lastPaid = R2(loan.ScheduleItems.Sum(s => s.TotalPaid));
            var nextDue = unpaid.First().DueDate;

            rows.Add(new GroupMemberCollectionRowDto(
                loan.Id,
                loan.LoanCode,
                loan.MemberId,
                loan.Member?.MemberCode ?? "-",
                loan.Member?.FullName ?? "-",
                loan.Member?.Phone ?? "-",
                dueUpTo,
                overdue,
                totalOut,
                lastPaid,
                nextDue,
                overdue > 0m));
        }

        var activeLoanIds = activeLoans.Select(l => l.Id).ToList();
        var recentReceipts = activeLoanIds.Count == 0
            ? new List<GroupCollectionReceiptSummaryDto>()
            : await _db.LoanCollections.AsNoTracking()
                .Include(c => c.Loan).ThenInclude(l => l!.Member)
                .Where(c => activeLoanIds.Contains(c.LoanId) && c.Status == CollectionStatus.Posted)
                .OrderByDescending(c => c.CollectionDate)
                .ThenByDescending(c => c.CreatedAtUtc)
                .Take(20)
                .Select(c => new GroupCollectionReceiptSummaryDto(
                    c.Id,
                    c.ReceiptNo,
                    c.LoanId,
                    c.Loan != null ? c.Loan.LoanCode : "-",
                    c.Loan != null && c.Loan.Member != null ? c.Loan.Member.FullName : "-",
                    c.TotalPaid,
                    c.PrincipalPaid,
                    c.InterestPaid,
                    c.PenaltyPaid))
                .ToListAsync(ct);

        return new GroupCollectionSheetDto(
            samity.Id,
            samity.SamityCode,
            samity.Name,
            samity.CenterName,
            samity.Branch?.NameEn ?? "-",
            samity.MeetingDay,
            targetDate,
            R2(rows.Sum(r => r.ScheduledDue)),
            R2(rows.Sum(r => r.OverdueAmount)),
            rows.Count(r => r.ScheduledDue > 0m),
            rows,
            recentReceipts);
    }

    public async Task<GroupCollectionOperationResult> CollectGroupMeetingAsync(CollectGroupMeetingRequest request, CancellationToken ct = default)
    {
        if (request.SamityId == Guid.Empty)
            return new GroupCollectionOperationResult(false, "SamityId is required.", 400);

        var positiveItems = (request.Items ?? new List<GroupMemberCollectionInput>())
            .Where(i => i.Amount > 0m)
            .ToList();

        if (positiveItems.Count == 0)
            return new GroupCollectionOperationResult(false, "Enter at least one positive collection amount.", 400);

        if (positiveItems.Select(i => i.LoanId).Distinct().Count() != positiveItems.Count)
            return new GroupCollectionOperationResult(false, "Duplicate loan entries in the same group collection submission are not allowed.", 400);

        var samity = await _db.Samities.AsNoTracking()
            .Include(s => s.Members)
            .FirstOrDefaultAsync(s => s.Id == request.SamityId, ct);

        if (samity is null)
            return new GroupCollectionOperationResult(false, "Samity not found.", 404);
        if (samity.TenantId != _tenant.TenantId)
            return new GroupCollectionOperationResult(false, "Cross-tenant access denied.", 403);
        if (!CanAccessBranch(samity.BranchId))
            return new GroupCollectionOperationResult(false, "Cross-branch access denied.", 403);

        var activeMemberIds = samity.Members.Where(m => m.IsActive).Select(m => m.MemberId).ToHashSet();
        var loanIds = positiveItems.Select(i => i.LoanId).ToList();
        var loansById = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Where(l => loanIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, ct);

        // Strict pre-commit validation for every submitted loan item
        foreach (var item in positiveItems)
        {
            if (!loansById.TryGetValue(item.LoanId, out var loan))
            {
                _db.AuditLogs.Add(new AuditLog
                {
                    TenantId = _tenant.TenantId,
                    BranchId = samity.BranchId,
                    Module = "Samity",
                    Action = "Blocked Invalid Group Collection",
                    RefId = samity.SamityCode,
                    ActorName = _tenant.UserName ?? "system",
                    ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
                    Details = $"Missing/unauthorized LoanId {item.LoanId}"
                });
                await _db.SaveChangesAsync(ct);
                return new GroupCollectionOperationResult(false, $"Loan {item.LoanId} was not found or belongs to another tenant.", 404);
            }

            if (loan.TenantId != samity.TenantId)
            {
                return new GroupCollectionOperationResult(false, $"Loan {loan.LoanCode} belongs to a different tenant.", 403);
            }

            if (loan.BranchId != samity.BranchId || !CanAccessBranch(loan.BranchId))
            {
                _db.AuditLogs.Add(new AuditLog
                {
                    TenantId = _tenant.TenantId,
                    BranchId = samity.BranchId,
                    Module = "Samity",
                    Action = "Blocked Cross-Branch Group Collection",
                    RefId = loan.LoanCode,
                    ActorName = _tenant.UserName ?? "system",
                    ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
                    Details = $"Attempted to collect {loan.LoanCode} (Branch {loan.BranchId}) under Samity {samity.SamityCode}"
                });
                await _db.SaveChangesAsync(ct);
                return new GroupCollectionOperationResult(false, $"Loan {loan.LoanCode} belongs to a different branch.", 403);
            }

            if (loan.Status != LoanStatus.Active)
                return new GroupCollectionOperationResult(false, $"Loan {loan.LoanCode} is not Active (Status={loan.Status}).", 400);

            if (loan.SamityId.HasValue)
            {
                if (loan.SamityId.Value != samity.Id)
                {
                    _db.AuditLogs.Add(new AuditLog
                    {
                        TenantId = _tenant.TenantId,
                        BranchId = samity.BranchId,
                        Module = "Samity",
                        Action = "Blocked Cross-Group Collection",
                        RefId = loan.LoanCode,
                        ActorName = _tenant.UserName ?? "system",
                        ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
                        Details = $"Loan {loan.LoanCode} belongs to Samity {loan.SamityId}, not {samity.SamityCode}"
                    });
                    await _db.SaveChangesAsync(ct);
                    return new GroupCollectionOperationResult(false, $"Loan {loan.LoanCode} does not belong to samity {samity.Name}.", 403);
                }
            }
            else if (!activeMemberIds.Contains(loan.MemberId))
            {
                return new GroupCollectionOperationResult(false, $"Loan {loan.LoanCode} member is not an active member of samity {samity.Name}.", 403);
            }

            if (!activeMemberIds.Contains(loan.MemberId))
                return new GroupCollectionOperationResult(false, $"Member {loan.Member?.FullName ?? loan.MemberId.ToString()} is not an active member of {samity.Name}.", 400);
        }

        if (!string.IsNullOrWhiteSpace(request.ReferenceNo))
        {
            var baseRef = request.ReferenceNo.Trim();
            var dupRefExists = await _db.LoanCollections.AsNoTracking()
                .AnyAsync(c => c.BranchId == samity.BranchId &&
                               c.Status == CollectionStatus.Posted &&
                               c.ReferenceNo != null &&
                               (c.ReferenceNo == baseRef || c.ReferenceNo.StartsWith(baseRef + "-")), ct);
            if (dupRefExists)
                return new GroupCollectionOperationResult(false, $"Reference number '{baseRef}' has already been used for a posted collection.", 409);
        }

        var receipts = new List<GroupCollectionReceiptSummaryDto>();
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        try
        {
            var idx = 0;
            foreach (var item in positiveItems)
            {
                idx++;
                var loan = loansById[item.LoanId];
                var refNo = string.IsNullOrWhiteSpace(request.ReferenceNo)
                    ? null
                    : $"{request.ReferenceNo.Trim()}-{idx:D2}";
                var isAdvance = item.IsAdvance ?? request.IsAdvance;

                var colRes = await _collectionService.CollectAsync(
                    new RecordCollectionRequest(
                        item.LoanId,
                        R2(item.Amount),
                        0m,
                        string.IsNullOrWhiteSpace(request.PaymentMode) ? "Cash" : request.PaymentMode.Trim(),
                        request.CollectionDate,
                        isAdvance,
                        $"Samity {samity.SamityCode} meeting collection. {request.Remarks}".Trim(),
                        refNo),
                    ct);

                if (!colRes.Succeeded || !colRes.CollectionId.HasValue)
                {
                    await tx.RollbackAsync(ct);
                    return new GroupCollectionOperationResult(false, colRes.ErrorMessage ?? "Collection failed.", colRes.StatusCode);
                }

                receipts.Add(new GroupCollectionReceiptSummaryDto(
                    colRes.CollectionId.Value,
                    colRes.ReceiptNo ?? "-",
                    item.LoanId,
                    colRes.LoanCode ?? loan.LoanCode,
                    loan.Member?.FullName ?? "-",
                    R2(item.Amount),
                    colRes.PrincipalPaid,
                    colRes.InterestPaid,
                    colRes.PenaltyPaid));
            }

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }

        return new GroupCollectionOperationResult(
            true,
            null,
            200,
            R2(receipts.Sum(r => r.AmountCollected)),
            receipts);
    }

    public async Task<GroupPerformanceSummaryDto> GetPerformanceSummaryAsync(Guid? branchId = null, Guid? samityId = null, DateOnly? fromDate = null, DateOnly? toDate = null, CancellationToken ct = default)
    {
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var parCutoff = today.AddDays(-30);

        var samitiesQuery = _db.Samities.AsNoTracking()
            .Include(s => s.Branch)
            .Include(s => s.Members)
            .AsQueryable();

        if (effectiveBranchId.HasValue)
            samitiesQuery = samitiesQuery.Where(s => s.BranchId == effectiveBranchId.Value);
        if (samityId.HasValue)
            samitiesQuery = samitiesQuery.Where(s => s.Id == samityId.Value);

        var samities = await samitiesQuery.OrderBy(s => s.SamityCode).ToListAsync(ct);
        var samityIds = samities.Select(s => s.Id).ToHashSet();

        var loansQuery = _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.ScheduleItems)
            .Where(l => (l.Status == LoanStatus.Active || l.Status == LoanStatus.Closed) &&
                        l.SamityId.HasValue && samityIds.Contains(l.SamityId.Value));

        if (fromDate.HasValue)
            loansQuery = loansQuery.Where(l => (l.DisbursedDate ?? l.ApplicationDate) >= fromDate.Value);
        if (toDate.HasValue)
            loansQuery = loansQuery.Where(l => (l.DisbursedDate ?? l.ApplicationDate) <= toDate.Value);

        var allLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.ScheduleItems)
            .Where(l => (l.Status == LoanStatus.Active || l.Status == LoanStatus.Closed) &&
                        l.SamityId.HasValue && samityIds.Contains(l.SamityId.Value))
            .ToListAsync(ct);

        var periodLoans = allLoans.Where(l =>
            (!fromDate.HasValue || (l.DisbursedDate ?? l.ApplicationDate) >= fromDate.Value) &&
            (!toDate.HasValue || (l.DisbursedDate ?? l.ApplicationDate) <= toDate.Value)).ToList();

        var allLoanIds = allLoans.Select(l => l.Id).ToList();
        var allScopedCollections = await _db.LoanCollections.AsNoTracking()
            .Where(c => allLoanIds.Contains(c.LoanId))
            .ToListAsync(ct);

        var postedCollections = allScopedCollections.Where(c =>
            c.Status == CollectionStatus.Posted &&
            (!fromDate.HasValue || c.CollectionDate >= fromDate.Value) &&
            (!toDate.HasValue || c.CollectionDate <= toDate.Value)).ToList();

        var totalCollected = R2(postedCollections.Sum(c => c.TotalPaid));
        var totalPrincipalCollected = R2(postedCollections.Sum(c => c.PrincipalPaid));
        var totalInterestCollected = R2(postedCollections.Sum(c => c.InterestPaid));

        var groupRows = new List<GroupPerformanceRowDto>();
        var atRisk = new List<GroupAtRiskMemberDto>();

        decimal grandDisbursed = 0m, grandOutPrin = 0m, grandOverdue = 0m, grandPar30 = 0m;
        decimal grandDueUpToToday = 0m, grandPaidUpToToday = 0m;

        foreach (var s in samities)
        {
            var sLoans = allLoans.Where(l => l.SamityId == s.Id).ToList();
            var sPeriodLoans = periodLoans.Where(l => l.SamityId == s.Id).ToList();
            var disbursed = R2(sPeriodLoans.Sum(l => l.ApprovedAmount));
            decimal outPrin = 0m, overdue = 0m, par30 = 0m, dueToDate = 0m, paidToDate = 0m;

            foreach (var l in sLoans)
            {
                if (l.Status == LoanStatus.Active)
                {
                    outPrin = R2(outPrin + l.ScheduleItems.Sum(i => Math.Max(0m, i.PrincipalDue - i.PrincipalPaid)));
                    var loanOverdue = R2(l.ScheduleItems.Where(i => i.DueDate < today && i.TotalDue > i.TotalPaid).Sum(i => i.TotalDue - i.TotalPaid));
                    overdue = R2(overdue + loanOverdue);

                    var hasPar30 = l.ScheduleItems.Any(i => i.DueDate <= parCutoff && i.TotalDue > i.TotalPaid);
                    if (hasPar30)
                    {
                        var loanOutPrin = R2(l.ScheduleItems.Sum(i => Math.Max(0m, i.PrincipalDue - i.PrincipalPaid)));
                        par30 = R2(par30 + loanOutPrin);
                    }

                    if (loanOverdue > 0m)
                    {
                        var minOverdueDate = l.ScheduleItems.Where(i => i.DueDate < today && i.TotalDue > i.TotalPaid).Min(i => i.DueDate);
                        var dpd = today.DayNumber - minOverdueDate.DayNumber;
                        atRisk.Add(new GroupAtRiskMemberDto(
                            s.Id,
                            s.Name,
                            l.MemberId,
                            l.Member?.MemberCode ?? "-",
                            l.Member?.FullName ?? "-",
                            l.Member?.Phone ?? "-",
                            l.LoanCode,
                            loanOverdue,
                            dpd));
                    }
                }

                dueToDate = R2(dueToDate + l.ScheduleItems.Where(i => i.DueDate <= today).Sum(i => i.TotalDue));
                paidToDate = R2(paidToDate + l.ScheduleItems.Where(i => i.DueDate <= today).Sum(i => Math.Min(i.TotalDue, i.TotalPaid)));
            }

            var eff = dueToDate > 0m ? R2(paidToDate / dueToDate * 100m) : 100m;
            groupRows.Add(new GroupPerformanceRowDto(
                s.Id,
                s.SamityCode,
                s.Name,
                s.Branch?.NameEn ?? "-",
                s.Status,
                s.VerificationStatus.ToString(),
                s.Members.Count(m => m.IsActive),
                sLoans.Count(l => l.Status == LoanStatus.Active),
                disbursed,
                outPrin,
                overdue,
                par30,
                eff));

            grandDisbursed = R2(grandDisbursed + disbursed);
            grandOutPrin = R2(grandOutPrin + outPrin);
            grandOverdue = R2(grandOverdue + overdue);
            grandPar30 = R2(grandPar30 + par30);
            grandDueUpToToday = R2(grandDueUpToToday + dueToDate);
            grandPaidUpToToday = R2(grandPaidUpToToday + paidToDate);
        }

        var par30Pct = grandOutPrin > 0m ? R2(grandPar30 / grandOutPrin * 100m) : 0m;
        var grandEff = grandDueUpToToday > 0m ? R2(grandPaidUpToToday / grandDueUpToToday * 100m) : 100m;
        var businessPortfolioMeasure = R2(grandDisbursed - totalPrincipalCollected);

        // GL Reconciliation against configured Loan Portfolio (1030) & Interest Income (4010)
        // Scoped strictly to source documents (PV -> LoanCode, RV -> ReceiptNo, and reversing JV -> OrigVoucherNo)
        var coaAccounts = await _db.ChartOfAccounts.AsNoTracking()
            .Where(a => a.IsActive && (a.AccountCode == "1030" || a.AccountCode == "4010"))
            .ToDictionaryAsync(a => a.AccountCode, a => a.Id, ct);

        GroupGlReconciliationDto glRecon;
        if (!coaAccounts.TryGetValue("1030", out var portfolioAccId) || !coaAccounts.TryGetValue("4010", out var interestAccId))
        {
            glRecon = new GroupGlReconciliationDto(
                false,
                "Reconciliation unavailable",
                totalCollected,
                totalPrincipalCollected,
                totalInterestCollected,
                businessPortfolioMeasure,
                0m,
                0m,
                0m,
                0m,
                "Required active GL accounts (1030 Loan Portfolio / 4010 Interest Income) are not configured.");
        }
        else
        {
            var scopedLoanCodes = allLoans.Select(l => l.LoanCode).Where(x => !string.IsNullOrEmpty(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var scopedReceiptNos = allScopedCollections.Select(c => c.ReceiptNo).Where(x => !string.IsNullOrEmpty(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var scopedRefNos = scopedLoanCodes.Concat(scopedReceiptNos).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var origVouchersQuery = _db.Vouchers.AsNoTracking()
                .Where(v => (v.Status == VoucherStatus.Posted || v.Status == VoucherStatus.Reversed) &&
                            (v.VoucherType == VoucherType.PV || v.VoucherType == VoucherType.RV) &&
                            v.ReferenceNo != null && scopedRefNos.Contains(v.ReferenceNo));

            if (effectiveBranchId.HasValue)
                origVouchersQuery = origVouchersQuery.Where(v => v.BranchId == effectiveBranchId.Value);

            var origVouchers = await origVouchersQuery
                .Select(v => new { v.Id, v.VoucherNo, v.PostingDate })
                .ToListAsync(ct);

            var origVoucherNos = origVouchers.Select(v => v.VoucherNo).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var reversingVouchersQuery = _db.Vouchers.AsNoTracking()
                .Where(v => v.Status == VoucherStatus.Posted &&
                            v.VoucherType == VoucherType.JV &&
                            v.ReferenceNo != null && origVoucherNos.Contains(v.ReferenceNo));

            if (effectiveBranchId.HasValue)
                reversingVouchersQuery = reversingVouchersQuery.Where(v => v.BranchId == effectiveBranchId.Value);

            var reversingVouchers = await reversingVouchersQuery
                .Select(v => new { v.Id, v.VoucherNo, v.PostingDate })
                .ToListAsync(ct);

            var scopedVoucherIds = origVouchers
                .Concat(reversingVouchers)
                .Where(v => (!fromDate.HasValue || v.PostingDate >= fromDate.Value) &&
                            (!toDate.HasValue || v.PostingDate <= toDate.Value))
                .Select(v => v.Id)
                .ToHashSet();

            var glLines = scopedVoucherIds.Count == 0
                ? new List<(Guid AccountId, decimal Debit, decimal Credit)>()
                : (await _db.VoucherLines.AsNoTracking()
                    .Where(vl => scopedVoucherIds.Contains(vl.VoucherId) &&
                                 (vl.AccountId == portfolioAccId || vl.AccountId == interestAccId))
                    .Select(vl => new { vl.AccountId, vl.Debit, vl.Credit })
                    .ToListAsync(ct))
                    .Select(x => (x.AccountId, x.Debit, x.Credit))
                    .ToList();

            var glPortfolio = R2(glLines.Where(x => x.AccountId == portfolioAccId).Sum(x => x.Debit - x.Credit));
            var glInterest = R2(glLines.Where(x => x.AccountId == interestAccId).Sum(x => x.Credit - x.Debit));

            var portDiff = R2(glPortfolio - businessPortfolioMeasure);
            var intDiff = R2(glInterest - totalInterestCollected);
            var status = Math.Abs(portDiff) < 0.01m && Math.Abs(intDiff) < 0.01m
                ? "Reconciled"
                : "Variance Detected";

            var scopeDesc = fromDate.HasValue || toDate.HasValue
                ? "Period net portfolio movement (Disbursed - Principal Collected) and Interest Income reconciled against source-linked GL 1030/4010 vouchers."
                : "Cumulative group loan outstanding principal and interest income reconciled against source-linked GL 1030/4010 vouchers.";

            glRecon = new GroupGlReconciliationDto(
                true,
                status,
                totalCollected,
                totalPrincipalCollected,
                totalInterestCollected,
                businessPortfolioMeasure,
                glPortfolio,
                glInterest,
                portDiff,
                intDiff,
                scopeDesc);
        }

        return new GroupPerformanceSummaryDto(
            samities.Count,
            samities.Count(s => s.Status == "Active"),
            samities.Count(s => s.Status != "Active"),
            samities.Sum(s => s.Members.Count(m => m.IsActive)),
            grandDisbursed,
            totalCollected,
            grandOutPrin,
            grandOverdue,
            grandPar30,
            par30Pct,
            grandEff,
            groupRows,
            atRisk.OrderByDescending(a => a.OverdueAmount).ToList(),
            glRecon);
    }
}
