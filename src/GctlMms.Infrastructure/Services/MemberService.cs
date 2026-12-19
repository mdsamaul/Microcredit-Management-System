using System.Text;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Identity;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public sealed class MemberService : IMemberService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly UserManager<ApplicationUser> _userManager;

    public MemberService(AppDbContext db, ITenantContext tenant, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _tenant = tenant;
        _userManager = userManager;
    }

    private bool IsHeadOfficeRole =>
        _tenant.UserRole is AppRoles.Admin or AppRoles.Accountant;

    private bool IsBranchLocked =>
        !IsHeadOfficeRole && _tenant.BranchId.HasValue && _tenant.BranchId.Value != Guid.Empty;

    private bool CanAccessBranch(Guid branchId) =>
        !IsBranchLocked || _tenant.BranchId == branchId;

    public Task<(bool IsBranchLocked, Guid? AssignedBranchId)> GetBranchScopeAsync() =>
        Task.FromResult((IsBranchLocked, IsBranchLocked ? _tenant.BranchId : null));

    public async Task<List<MemberOptionDto>> GetAccessibleBranchesAsync(CancellationToken ct = default)
    {
        var query = _db.Branches.AsNoTracking().Where(b => b.IsActive);
        if (IsBranchLocked && _tenant.BranchId.HasValue)
        {
            query = query.Where(b => b.Id == _tenant.BranchId.Value);
        }

        return await query
            .OrderBy(b => b.BranchCode)
            .Select(b => new MemberOptionDto(b.Id, $"{b.NameEn} ({b.BranchCode})"))
            .ToListAsync(ct);
    }

    private IQueryable<Member> BuildFilteredQuery(MemberFilterRequest filter, bool includeBranch, bool includeNominee)
    {
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : filter.BranchId;

        IQueryable<Member> q = _db.Members.AsNoTracking();
        if (includeBranch) q = q.Include(m => m.Branch);
        if (includeNominee) q = q.Include(m => m.Nominee);

        if (effectiveBranchId.HasValue)
            q = q.Where(m => m.BranchId == effectiveBranchId.Value);

        if (filter.Status.HasValue)
            q = q.Where(m => m.Status == filter.Status.Value);

        if (filter.VerificationStatus.HasValue)
            q = q.Where(m => m.VerificationStatus == filter.VerificationStatus.Value);

        if (filter.SamityId.HasValue)
        {
            var samityMemberIds = _db.SamityMembers.AsNoTracking()
                .Where(sm => sm.SamityId == filter.SamityId.Value)
                .Select(sm => sm.MemberId);
            q = q.Where(m => samityMemberIds.Contains(m.Id));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim();
            q = q.Where(m =>
                m.MemberCode.Contains(s) ||
                m.FullName.Contains(s) ||
                (m.FullNameBn != null && m.FullNameBn.Contains(s)) ||
                m.Phone.Contains(s) ||
                m.NidNumber.Contains(s));
        }

        return q;
    }

    public async Task<MemberListResultDto> GetMembersAsync(MemberFilterRequest filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize <= 0 ? 15 : filter.PageSize, 1, 100);
        var isLocked = IsBranchLocked;
        var effectiveBranchId = isLocked ? _tenant.BranchId : filter.BranchId;

        var q = BuildFilteredQuery(filter, includeBranch: true, includeNominee: true);

        var totalCount = await q.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var pagedMembers = await q
            .OrderByDescending(m => m.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var memberIds = pagedMembers.Select(m => m.Id).ToList();

        var loanCounts = memberIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await _db.Loans.AsNoTracking()
                .Where(l => memberIds.Contains(l.MemberId) && l.Status == LoanStatus.Active)
                .GroupBy(l => l.MemberId)
                .Select(g => new { MemberId = g.Key, Cnt = g.Count() })
                .ToDictionaryAsync(x => x.MemberId, x => x.Cnt, ct);

        var savingsTotals = memberIds.Count == 0
            ? new Dictionary<Guid, decimal>()
            : await _db.SavingsAccounts.AsNoTracking()
                .Where(s => memberIds.Contains(s.MemberId))
                .GroupBy(s => s.MemberId)
                .Select(g => new { MemberId = g.Key, Bal = g.Sum(x => x.Balance) })
                .ToDictionaryAsync(x => x.MemberId, x => x.Bal, ct);

        var samityNames = memberIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _db.SamityMembers.AsNoTracking()
                .Include(sm => sm.Samity)
                .Where(sm => memberIds.Contains(sm.MemberId) && sm.Samity != null)
                .GroupBy(sm => sm.MemberId)
                .Select(g => new { MemberId = g.Key, Name = g.Select(x => x.Samity!.Name).FirstOrDefault() ?? "" })
                .ToDictionaryAsync(x => x.MemberId, x => x.Name, ct);

        var branches = await GetAccessibleBranchesAsync(ct);

        var samityQuery = _db.Samities.AsNoTracking().Where(s => s.Status == "Active");
        if (effectiveBranchId.HasValue)
            samityQuery = samityQuery.Where(s => s.BranchId == effectiveBranchId.Value);

        var samities = await samityQuery
            .OrderBy(s => s.SamityCode)
            .Select(s => new MemberOptionDto(s.Id, $"{s.Name} ({s.SamityCode})"))
            .ToListAsync(ct);

        var items = pagedMembers.Select(m => new MemberDirectoryItemDto(
            m.Id,
            m.MemberCode,
            m.FullName,
            m.FullNameBn,
            m.FatherOrSpouseName,
            m.DateOfBirth,
            m.Gender,
            m.Occupation,
            m.MonthlyIncome,
            m.BranchId,
            m.Branch?.NameEn ?? string.Empty,
            m.Phone,
            m.Email,
            m.PresentAddress,
            m.PermanentAddress,
            m.NidNumber,
            m.NidVerified,
            m.VerificationStatus.ToString(),
            m.Status.ToString(),
            m.RegistrationDate,
            m.PhotoBase64,
            m.PortalUsername,
            loanCounts.GetValueOrDefault(m.Id, 0),
            savingsTotals.GetValueOrDefault(m.Id, 0m),
            samityNames.GetValueOrDefault(m.Id),
            m.Nominee?.FullName,
            m.Nominee?.Relation,
            m.Nominee?.Phone
        )).ToList();

        return new MemberListResultDto(
            items,
            totalCount,
            page,
            pageSize,
            totalPages,
            isLocked,
            effectiveBranchId,
            branches,
            samities);
    }

    public async Task<MemberDetailDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var m = await _db.Members.AsNoTracking()
            .Include(x => x.Branch)
            .Include(x => x.Nominee)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (m is null || !CanAccessBranch(m.BranchId))
            return null;

        return MapDetail(m);
    }

    public async Task<List<MemberSamityDto>> GetMemberSamitiesAsync(Guid memberId, CancellationToken ct = default)
    {
        var member = await _db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.Id == memberId, ct);
        if (member is null || !CanAccessBranch(member.BranchId))
            return new List<MemberSamityDto>();

        return await _db.SamityMembers.AsNoTracking()
            .Include(sm => sm.Samity)
            .Where(sm => sm.MemberId == memberId && sm.Samity != null)
            .Select(sm => new MemberSamityDto(
                sm.SamityId,
                sm.Samity!.SamityCode,
                sm.Samity.Name,
                sm.Samity.CenterName))
            .ToListAsync(ct);
    }

    public async Task<Guid?> GetLatestMemberIdAsync(CancellationToken ct = default)
    {
        var q = _db.Members.AsNoTracking();
        if (IsBranchLocked && _tenant.BranchId.HasValue)
            q = q.Where(m => m.BranchId == _tenant.BranchId.Value);

        var first = await q.OrderByDescending(m => m.CreatedAtUtc).Select(m => (Guid?)m.Id).FirstOrDefaultAsync(ct);
        return first;
    }

    public async Task<MemberDetailsSnapshot?> GetDetailsSnapshotAsync(Guid id, CancellationToken ct = default)
    {
        var member = await _db.Members.AsNoTracking()
            .Include(m => m.Branch)
            .Include(m => m.Nominee)
            .FirstOrDefaultAsync(m => m.Id == id, ct);

        if (member is null || !CanAccessBranch(member.BranchId))
            return null;

        var membersQ = _db.Members.AsNoTracking();
        var branchesQ = _db.Branches.AsNoTracking().Where(b => b.IsActive);
        if (IsBranchLocked && _tenant.BranchId.HasValue)
        {
            membersQ = membersQ.Where(m => m.BranchId == _tenant.BranchId.Value);
            branchesQ = branchesQ.Where(b => b.Id == _tenant.BranchId.Value);
        }

        var allMembers = await membersQ.OrderBy(m => m.MemberCode).ToListAsync(ct);
        var branches = await branchesQ.OrderBy(b => b.BranchCode).ToListAsync(ct);
        var loans = await _db.Loans.AsNoTracking().Include(l => l.LoanProduct).Include(l => l.ScheduleItems)
            .Where(l => l.MemberId == id).OrderByDescending(l => l.CreatedAtUtc).ToListAsync(ct);
        var savings = await _db.SavingsAccounts.AsNoTracking().Where(s => s.MemberId == id).ToListAsync(ct);
        var savTx = await _db.SavingsTransactions.AsNoTracking().Include(t => t.SavingsAccount)
            .Where(t => t.MemberId == id).OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.CreatedAtUtc).Take(15).ToListAsync(ct);
        var audits = await _db.AuditLogs.AsNoTracking().Where(a => a.RefId == member.MemberCode)
            .OrderByDescending(a => a.TimestampUtc).Take(10).ToListAsync(ct);
        var samities = await GetMemberSamitiesAsync(id, ct);

        return new MemberDetailsSnapshot(member, allMembers, branches, loans, savings, savTx, audits, samities);
    }

    public async Task<MemberSubPageSnapshot> GetSubPageSnapshotAsync(bool orderByVerification = false, CancellationToken ct = default)
    {
        var q = _db.Members.AsNoTracking()
            .Include(m => m.Branch)
            .Include(m => m.Nominee)
            .AsQueryable();

        if (IsBranchLocked && _tenant.BranchId.HasValue)
            q = q.Where(m => m.BranchId == _tenant.BranchId.Value);

        var members = orderByVerification
            ? await q.OrderBy(m => m.VerificationStatus).ThenByDescending(m => m.CreatedAtUtc).ToListAsync(ct)
            : await q.OrderBy(m => m.MemberCode).ToListAsync(ct);

        var memberIds = members.Select(m => m.Id).ToList();
        var loanCounts = memberIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await _db.Loans.AsNoTracking()
                .Where(l => memberIds.Contains(l.MemberId) && l.Status == LoanStatus.Active)
                .GroupBy(l => l.MemberId)
                .Select(g => new { MemberId = g.Key, Cnt = g.Count() })
                .ToDictionaryAsync(x => x.MemberId, x => x.Cnt, ct);

        var savingsTotals = memberIds.Count == 0
            ? new Dictionary<Guid, decimal>()
            : await _db.SavingsAccounts.AsNoTracking()
                .Where(s => memberIds.Contains(s.MemberId))
                .GroupBy(s => s.MemberId)
                .Select(g => new { MemberId = g.Key, Bal = g.Sum(x => x.Balance) })
                .ToDictionaryAsync(x => x.MemberId, x => x.Bal, ct);

        return new MemberSubPageSnapshot(members, loanCounts, savingsTotals);
    }

    public async Task<string> ExportCsvAsync(MemberFilterRequest filter, CancellationToken ct = default)
    {
        var sb = new StringBuilder();
        sb.AppendLine("MemberID,Name,Branch,Phone,NID,Verification,Status");

        var rows = BuildFilteredQuery(filter, includeBranch: false, includeNominee: false)
            .OrderBy(m => m.MemberCode)
            .Select(m => new
            {
                m.MemberCode,
                m.FullName,
                BranchName = m.Branch != null ? m.Branch.NameEn : string.Empty,
                m.Phone,
                m.NidNumber,
                m.VerificationStatus,
                m.Status
            })
            .AsAsyncEnumerable()
            .WithCancellation(ct);

        await foreach (var m in rows)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsvCell(m.MemberCode),
                EscapeCsvCell(m.FullName),
                EscapeCsvCell(m.BranchName),
                EscapeCsvCell(m.Phone),
                EscapeCsvCell(m.NidNumber),
                EscapeCsvCell(m.VerificationStatus.ToString()),
                EscapeCsvCell(m.Status.ToString())));
        }

        return sb.ToString();
    }

    public static string EscapeCsvCell(string? value)
    {
        var s = value ?? string.Empty;
        if (s.Length > 0 && s[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            s = "'" + s;
        }

        s = s.Replace("\"", "\"\"");
        return $"\"{s}\"";
    }

    public async Task<MemberOperationResult> RegisterAsync(RegisterMemberRequest request, string? nomineeSignatureBase64 = null, CancellationToken ct = default)
    {
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId!.Value : request.BranchId;
        if (IsBranchLocked && request.BranchId != Guid.Empty && request.BranchId != effectiveBranchId)
        {
            return new MemberOperationResult(false, "You are not authorized to register members in another branch.", 403);
        }

        var fullName = (request.FullName ?? string.Empty).Trim();
        var fatherOrSpouse = (request.FatherOrSpouseName ?? string.Empty).Trim();
        var occupation = (request.Occupation ?? string.Empty).Trim();
        var phone = (request.Phone ?? string.Empty).Trim();
        var presentAddr = (request.PresentAddress ?? string.Empty).Trim();
        var nid = (request.NidNumber ?? string.Empty).Trim();
        var nomineeName = (request.Nominee?.FullName ?? string.Empty).Trim();
        var nomineeNid = (request.Nominee?.NidNumber ?? string.Empty).Trim();
        var nomineePhone = (request.Nominee?.Phone ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(phone) || string.IsNullOrWhiteSpace(nid) || string.IsNullOrWhiteSpace(presentAddr))
        {
            return new MemberOperationResult(false, "Full Name, Phone, NID Number, and Present Address are required.", 400);
        }

        if (string.IsNullOrWhiteSpace(nomineeName) || string.IsNullOrWhiteSpace(nomineeNid) || string.IsNullOrWhiteSpace(nomineePhone))
        {
            return new MemberOperationResult(false, "Nominee Name, NID, and Phone are required.", 400);
        }

        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == effectiveBranchId && b.IsActive, ct);
        if (branch is null)
        {
            return new MemberOperationResult(false, "Invalid or inactive branch.", 400);
        }

        var duplicateNid = await _db.Members.AnyAsync(m => m.NidNumber == nid, ct);
        if (duplicateNid)
        {
            return new MemberOperationResult(false, $"A member with NID '{nid}' already exists.", 409);
        }

        var seq = await _db.Members.CountAsync(m => m.BranchId == branch.Id, ct) + 1001;
        var memberCode = $"MEM-{branch.ShortCode}-{seq}";
        while (await _db.Members.AnyAsync(m => m.MemberCode == memberCode, ct))
        {
            seq++;
            memberCode = $"MEM-{branch.ShortCode}-{seq}";
        }

        const string defaultPortalPassword = "Member@123";

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var portalUsername = memberCode.ToLowerInvariant();
            var member = new Member
            {
                TenantId = _tenant.TenantId,
                BranchId = branch.Id,
                MemberCode = memberCode,
                FullName = fullName,
                FullNameBn = string.IsNullOrWhiteSpace(request.FullNameBn) ? null : request.FullNameBn.Trim(),
                FatherOrSpouseName = string.IsNullOrWhiteSpace(fatherOrSpouse) ? "-" : fatherOrSpouse,
                DateOfBirth = request.DateOfBirth == default ? new DateOnly(1990, 1, 1) : request.DateOfBirth,
                Gender = string.IsNullOrWhiteSpace(request.Gender) ? "Female" : request.Gender.Trim(),
                Occupation = string.IsNullOrWhiteSpace(occupation) ? "General" : occupation,
                MonthlyIncome = Math.Max(0m, request.MonthlyIncome),
                Phone = phone,
                Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
                PresentAddress = presentAddr,
                PermanentAddress = string.IsNullOrWhiteSpace(request.PermanentAddress) ? presentAddr : request.PermanentAddress.Trim(),
                NidNumber = nid,
                NidVerified = false,
                NidDocName = string.IsNullOrWhiteSpace(request.NidDocName) ? $"nid_{portalUsername}.jpg" : request.NidDocName.Trim(),
                PhotoBase64 = request.PhotoBase64,
                RegistrationDate = request.RegistrationDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
                VerificationStatus = KycVerificationStatus.Pending,
                VerificationRemarks = "Newly registered; pending KYC verification.",
                Status = MemberStatus.Inactive,
                PortalUsername = portalUsername,
                Nominee = new MemberNominee
                {
                    TenantId = _tenant.TenantId,
                    FullName = nomineeName,
                    Relation = string.IsNullOrWhiteSpace(request.Nominee?.Relation) ? "Spouse" : request.Nominee.Relation.Trim(),
                    NidNumber = nomineeNid,
                    Phone = nomineePhone,
                    SharePercent = (request.Nominee?.SharePercent ?? 100m) <= 0 ? 100m : request.Nominee!.SharePercent,
                    Address = request.Nominee?.Address?.Trim(),
                    SignatureBase64 = string.IsNullOrWhiteSpace(nomineeSignatureBase64) ? null : nomineeSignatureBase64.Trim()
                }
            };

            var ownsTx = _db.Database.CurrentTransaction is null;
            await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;
            _db.Members.Add(member);

            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                _db.Entry(member).State = EntityState.Detached;
                if (member.Nominee is not null)
                    _db.Entry(member.Nominee).State = EntityState.Detached;

                if (attempt == 2)
                {
                    return new MemberOperationResult(false, $"Member code '{memberCode}' conflict. Please try again.", 409);
                }

                seq++;
                memberCode = $"MEM-{branch.ShortCode}-{seq}";
                while (await _db.Members.AnyAsync(m => m.MemberCode == memberCode, ct))
                {
                    seq++;
                    memberCode = $"MEM-{branch.ShortCode}-{seq}";
                }
                continue;
            }

            var portalUser = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                TenantId = _tenant.TenantId,
                BranchId = branch.Id,
                MemberId = member.Id,
                UserName = portalUsername,
                FullName = member.FullName,
                FullNameBn = member.FullNameBn,
                PhoneNumber = member.Phone,
                Email = member.Email,
                EmailConfirmed = true,
                IsActive = true
            };

            var userRes = await _userManager.CreateAsync(portalUser, defaultPortalPassword);
            if (!userRes.Succeeded)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                var msg = string.Join("; ", userRes.Errors.Select(e => e.Description));
                return new MemberOperationResult(false, $"Failed to create member portal account: {msg}", 400);
            }

            var roleRes = await _userManager.AddToRoleAsync(portalUser, AppRoles.Member);
            if (!roleRes.Succeeded)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                throw new InvalidOperationException("Failed to assign member portal role.");
            }
            member.PortalUserId = portalUser.Id;

            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = branch.Id,
                Module = "Member Management",
                Action = "Registered New Member",
                RefId = member.MemberCode,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.Admin,
                Details = $"Registered {member.FullName} ({member.MemberCode}) with portal account '{portalUsername}'"
            });

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            member.Branch = branch;
            return new MemberOperationResult(true, null, 201, MapDetail(member), portalUsername, defaultPortalPassword);
        }

        return new MemberOperationResult(false, "Unable to register member due to code conflict.", 409);
    }

    public async Task<MemberOperationResult> UpdateProfileAsync(
        Guid id,
        UpdateMemberProfileRequest request,
        string? nidNumber = null,
        bool? nidVerified = null,
        string? nomineeName = null,
        string? nomineeRelation = null,
        string? nomineePhone = null,
        CancellationToken ct = default)
    {
        var member = await _db.Members.Include(m => m.Branch).Include(m => m.Nominee).FirstOrDefaultAsync(m => m.Id == id, ct);
        if (member is null)
            return new MemberOperationResult(false, "Member not found.", 404);

        if (!CanAccessBranch(member.BranchId))
            return new MemberOperationResult(false, "You are not authorized to modify this member.", 403);

        var targetBranchId = IsBranchLocked ? member.BranchId : request.BranchId;
        if (IsBranchLocked && request.BranchId != Guid.Empty && request.BranchId != member.BranchId)
            return new MemberOperationResult(false, "You cannot transfer a member to another branch.", 403);

        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == targetBranchId && b.IsActive, ct);
        if (branch is null)
            return new MemberOperationResult(false, "Invalid or inactive branch.", 400);

        var fullName = (request.FullName ?? string.Empty).Trim();
        var phone = (request.Phone ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(phone))
            return new MemberOperationResult(false, "Full Name and Phone are required.", 400);

        if (!string.IsNullOrWhiteSpace(nidNumber))
        {
            var trimmedNid = nidNumber.Trim();
            var dupNid = await _db.Members.AnyAsync(m => m.Id != id && m.NidNumber == trimmedNid, ct);
            if (dupNid)
                return new MemberOperationResult(false, $"NID '{trimmedNid}' is already assigned to another member.", 409);
            member.NidNumber = trimmedNid;
        }

        if (nidVerified.HasValue)
            member.NidVerified = nidVerified.Value;

        member.BranchId = branch.Id;
        member.FullName = fullName;
        member.FullNameBn = string.IsNullOrWhiteSpace(request.FullNameBn) ? null : request.FullNameBn.Trim();
        member.FatherOrSpouseName = (request.FatherOrSpouseName ?? string.Empty).Trim();
        member.DateOfBirth = request.DateOfBirth;
        member.Gender = string.IsNullOrWhiteSpace(request.Gender) ? member.Gender : request.Gender.Trim();
        member.Occupation = (request.Occupation ?? string.Empty).Trim();
        member.MonthlyIncome = Math.Max(0m, request.MonthlyIncome);
        member.Phone = phone;
        member.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        member.PresentAddress = (request.PresentAddress ?? string.Empty).Trim();
        member.PermanentAddress = (request.PermanentAddress ?? string.Empty).Trim();
        if (request.PhotoBase64 is not null)
            member.PhotoBase64 = request.PhotoBase64;

        if (member.Nominee is not null && !string.IsNullOrWhiteSpace(nomineeName))
        {
            member.Nominee.FullName = nomineeName.Trim();
            if (!string.IsNullOrWhiteSpace(nomineeRelation)) member.Nominee.Relation = nomineeRelation.Trim();
            if (!string.IsNullOrWhiteSpace(nomineePhone)) member.Nominee.Phone = nomineePhone.Trim();
        }

        if (member.PortalUserId.HasValue)
        {
            var portalUser = await _userManager.FindByIdAsync(member.PortalUserId.Value.ToString());
            if (portalUser is not null)
            {
                portalUser.FullName = member.FullName;
                portalUser.FullNameBn = member.FullNameBn;
                portalUser.PhoneNumber = member.Phone;
                portalUser.Email = member.Email;
                portalUser.BranchId = member.BranchId;
                await _userManager.UpdateAsync(portalUser);
            }
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = member.BranchId,
            Module = "Member Management",
            Action = "Updated Member Profile",
            RefId = member.MemberCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Updated profile for {member.FullName} ({member.MemberCode})"
        });

        await _db.SaveChangesAsync(ct);
        member.Branch = branch;
        return new MemberOperationResult(true, null, 200, MapDetail(member));
    }

    public async Task<MemberOperationResult> UpdateNidAsync(Guid id, UpdateMemberNidRequest request, CancellationToken ct = default)
    {
        var member = await _db.Members.Include(m => m.Branch).Include(m => m.Nominee).FirstOrDefaultAsync(m => m.Id == id, ct);
        if (member is null)
            return new MemberOperationResult(false, "Member not found.", 404);

        if (!CanAccessBranch(member.BranchId))
            return new MemberOperationResult(false, "You are not authorized to update NID for this member.", 403);

        var nid = (request.NidNumber ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(nid))
            return new MemberOperationResult(false, "NID Number is required.", 400);

        var dupNid = await _db.Members.AnyAsync(m => m.Id != id && m.NidNumber == nid, ct);
        if (dupNid)
            return new MemberOperationResult(false, $"NID '{nid}' is already assigned to another member.", 409);

        member.NidNumber = nid;
        member.NidVerified = request.NidVerified;
        if (!string.IsNullOrWhiteSpace(request.NidDocName))
            member.NidDocName = request.NidDocName.Trim();

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = member.BranchId,
            Module = "Member Management",
            Action = "Updated Member NID",
            RefId = member.MemberCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
            Details = $"Updated NID for {member.MemberCode}; Verified={member.NidVerified}"
        });

        await _db.SaveChangesAsync(ct);
        return new MemberOperationResult(true, null, 200, MapDetail(member));
    }

    public async Task<MemberOperationResult> UpdateNomineeAsync(Guid id, NomineeDto request, string? signatureBase64 = null, bool removeSignature = false, CancellationToken ct = default)
    {
        var member = await _db.Members.Include(m => m.Branch).Include(m => m.Nominee).FirstOrDefaultAsync(m => m.Id == id, ct);
        if (member is null)
            return new MemberOperationResult(false, "Member not found.", 404);

        if (!CanAccessBranch(member.BranchId))
            return new MemberOperationResult(false, "You are not authorized to update nominee for this member.", 403);

        var fullName = (request.FullName ?? string.Empty).Trim();
        var nid = (request.NidNumber ?? string.Empty).Trim();
        var phone = (request.Phone ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(nid) || string.IsNullOrWhiteSpace(phone))
            return new MemberOperationResult(false, "Nominee Name, NID, and Phone are required.", 400);

        if (member.Nominee is null)
        {
            member.Nominee = new MemberNominee { TenantId = _tenant.TenantId, MemberId = member.Id };
            _db.MemberNominees.Add(member.Nominee);
        }

        member.Nominee.FullName = fullName;
        member.Nominee.Relation = string.IsNullOrWhiteSpace(request.Relation) ? "Spouse" : request.Relation.Trim();
        member.Nominee.NidNumber = nid;
        member.Nominee.Phone = phone;
        member.Nominee.SharePercent = request.SharePercent <= 0 ? 100m : request.SharePercent;
        member.Nominee.Address = request.Address?.Trim();
        if (removeSignature)
            member.Nominee.SignatureBase64 = null;
        else if (!string.IsNullOrWhiteSpace(signatureBase64))
            member.Nominee.SignatureBase64 = signatureBase64.Trim();

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = member.BranchId,
            Module = "Member Management",
            Action = "Updated Member Nominee",
            RefId = member.MemberCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
            Details = $"Updated nominee for {member.MemberCode}"
        });

        await _db.SaveChangesAsync(ct);
        return new MemberOperationResult(true, null, 200, MapDetail(member));
    }

    public async Task<MemberOperationResult> VerifyKycAsync(Guid id, VerifyMemberKycRequest request, CancellationToken ct = default)
    {
        var member = await _db.Members.Include(m => m.Branch).Include(m => m.Nominee).FirstOrDefaultAsync(m => m.Id == id, ct);
        if (member is null)
            return new MemberOperationResult(false, "Member not found.", 404);

        if (!CanAccessBranch(member.BranchId))
            return new MemberOperationResult(false, "You are not authorized to verify members in another branch.", 403);

        member.VerificationStatus = request.Decision;
        member.VerificationRemarks = string.IsNullOrWhiteSpace(request.Remarks)
            ? $"{request.Decision} by {_tenant.UserName ?? "system"}"
            : request.Remarks.Trim();

        if (request.Decision == KycVerificationStatus.Verified)
        {
            member.Status = MemberStatus.Active;
            member.NidVerified = true;
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = member.BranchId,
            Module = "Member Management",
            Action = $"KYC {request.Decision}",
            RefId = member.MemberCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = member.VerificationRemarks
        });

        await _db.SaveChangesAsync(ct);
        return new MemberOperationResult(true, null, 200, MapDetail(member));
    }

    public async Task<MemberOperationResult> ChangeStatusAsync(Guid id, ChangeMemberStatusRequest request, CancellationToken ct = default)
    {
        var member = await _db.Members.Include(m => m.Branch).Include(m => m.Nominee).FirstOrDefaultAsync(m => m.Id == id, ct);
        if (member is null)
            return new MemberOperationResult(false, "Member not found.", 404);

        if (!CanAccessBranch(member.BranchId))
            return new MemberOperationResult(false, "You are not authorized to change status for members in another branch.", 403);

        var reason = (request.Reason ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(reason))
            return new MemberOperationResult(false, "A reason is required to change member status.", 400);

        if (request.NewStatus == MemberStatus.Closed &&
            await _db.Loans.AnyAsync(l => l.MemberId == id && l.Status == LoanStatus.Active, ct))
        {
            return new MemberOperationResult(false, "Cannot close member while active loans remain unpaid.", 400);
        }

        member.Status = request.NewStatus;

        if (member.PortalUserId.HasValue)
        {
            var portalUser = await _userManager.FindByIdAsync(member.PortalUserId.Value.ToString());
            if (portalUser is not null)
            {
                portalUser.IsActive = request.NewStatus != MemberStatus.Suspended && request.NewStatus != MemberStatus.Closed;
                await _userManager.UpdateAsync(portalUser);
            }
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = member.BranchId,
            Module = "Member Management",
            Action = "Changed Member Status",
            RefId = member.MemberCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = $"Status -> {request.NewStatus}. Reason: {reason}"
        });

        await _db.SaveChangesAsync(ct);
        return new MemberOperationResult(true, null, 200, MapDetail(member));
    }

    private static MemberDetailDto MapDetail(Member m) => new(
        m.Id, m.MemberCode, m.BranchId, m.Branch?.BranchCode ?? "", m.Branch?.NameEn ?? "",
        m.FullName, m.FullNameBn, m.FatherOrSpouseName, m.DateOfBirth, m.Gender,
        m.Occupation, m.MonthlyIncome, m.Phone, m.Email, m.PresentAddress, m.PermanentAddress,
        m.NidNumber, m.NidVerified, m.NidDocName, m.PhotoBase64, m.RegistrationDate,
        m.VerificationStatus.ToString(), m.VerificationRemarks, m.Status.ToString(), m.PortalUsername,
        m.Nominee is null ? null : new NomineeDto(
            m.Nominee.FullName, m.Nominee.Relation, m.Nominee.NidNumber,
            m.Nominee.Phone, m.Nominee.SharePercent, m.Nominee.Address));
}
