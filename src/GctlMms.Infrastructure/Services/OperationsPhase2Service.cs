using System.Text.Json;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public class OperationsPhase2Service : IOperationsPhase2Service
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public OperationsPhase2Service(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    private bool IsBranchLocked =>
        _tenant.BranchId.HasValue &&
        _tenant.UserRole is not (AppRoles.Admin or AppRoles.Accountant);

    private bool CanAccessBranch(Guid branchId) =>
        !IsBranchLocked || _tenant.BranchId!.Value == branchId;

    private static decimal R2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    // ═══════════════════════════════════════════════════════════════
    // PROVISIONING CONFIG & RUNS
    // ═══════════════════════════════════════════════════════════════

    public async Task<List<LoanProvisionConfigDto>> GetProvisionConfigsAsync(CancellationToken ct = default)
    {
        return await _db.LoanProvisionConfigs.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId && c.IsActive)
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.MinDpd)
            .Select(c => new LoanProvisionConfigDto(
                c.Id, c.ClassificationKey, c.MinDpd, c.MaxDpd,
                c.ProvisionRatePercent, c.WriteOffEligibilityDpd,
                c.ProvisionExpenseGlAccountCode, c.ProvisionReserveGlAccountCode,
                c.DisplayOrder, c.IsActive))
            .ToListAsync(ct);
    }

    public async Task<(bool Success, string Message, int StatusCode)> SaveProvisionConfigsAsync(
        List<SaveProvisionConfigItemRequest> items, CancellationToken ct = default)
    {
        if (_tenant.UserRole is not (AppRoles.Admin or AppRoles.Manager or AppRoles.Accountant))
            return (false, "Only Admin, Manager, or Accountant can configure provisioning rates.", 403);

        if (items is null || items.Count == 0)
            return (false, "At least one provisioning classification band is required.", 400);

        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.ClassificationKey))
                return (false, "Classification key is required.", 400);
            if (item.MinDpd < 0 || item.MaxDpd < item.MinDpd)
                return (false, $"Invalid DPD range for '{item.ClassificationKey}'.", 400);
            if (item.ProvisionRatePercent < 0m || item.ProvisionRatePercent > 100m)
                return (false, $"Provision rate must be between 0 and 100 for '{item.ClassificationKey}'.", 400);
            if (item.WriteOffEligibilityDpd < 1)
                return (false, "Write-off eligibility DPD must be at least 1.", 400);

            if (!string.IsNullOrWhiteSpace(item.ProvisionExpenseGlAccountCode))
            {
                var expCode = item.ProvisionExpenseGlAccountCode.Trim();
                var validExp = await _db.ChartOfAccounts.AsNoTracking()
                    .AnyAsync(a => a.TenantId == _tenant.TenantId && a.AccountCode == expCode && a.IsActive && a.Category == AccountCategory.Expense, ct);
                if (!validExp)
                    return (false, $"Invalid Provision Expense GL '{expCode}': must be an active Expense account.", 400);
            }

            if (!string.IsNullOrWhiteSpace(item.ProvisionReserveGlAccountCode))
            {
                var resCode = item.ProvisionReserveGlAccountCode.Trim();
                var validRes = await _db.ChartOfAccounts.AsNoTracking()
                    .AnyAsync(a => a.TenantId == _tenant.TenantId && a.AccountCode == resCode && a.IsActive && (a.Category == AccountCategory.Asset || a.Category == AccountCategory.Liability), ct);
                if (!validRes)
                    return (false, $"Invalid Provision Reserve GL '{resCode}': must be an active Asset/Contra-Asset or Liability account.", 400);
            }
        }

        var existing = await _db.LoanProvisionConfigs
            .Where(c => c.TenantId == _tenant.TenantId)
            .ToListAsync(ct);

        foreach (var item in items)
        {
            var key = item.ClassificationKey.Trim();
            var match = existing.FirstOrDefault(e => e.ClassificationKey.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                _db.LoanProvisionConfigs.Add(new LoanProvisionConfig
                {
                    TenantId = _tenant.TenantId,
                    ClassificationKey = key,
                    MinDpd = item.MinDpd,
                    MaxDpd = item.MaxDpd,
                    ProvisionRatePercent = R2(item.ProvisionRatePercent),
                    WriteOffEligibilityDpd = item.WriteOffEligibilityDpd,
                    ProvisionExpenseGlAccountCode = item.ProvisionExpenseGlAccountCode?.Trim(),
                    ProvisionReserveGlAccountCode = item.ProvisionReserveGlAccountCode?.Trim(),
                    DisplayOrder = item.DisplayOrder,
                    IsActive = true
                });
            }
            else
            {
                match.MinDpd = item.MinDpd;
                match.MaxDpd = item.MaxDpd;
                match.ProvisionRatePercent = R2(item.ProvisionRatePercent);
                match.WriteOffEligibilityDpd = item.WriteOffEligibilityDpd;
                match.ProvisionExpenseGlAccountCode = item.ProvisionExpenseGlAccountCode?.Trim();
                match.ProvisionReserveGlAccountCode = item.ProvisionReserveGlAccountCode?.Trim();
                match.DisplayOrder = item.DisplayOrder;
                match.IsActive = true;
            }
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            Module = "Operations & Control",
            Action = "Updated Provisioning Config",
            RefId = "PROV-CFG",
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Updated {items.Count} provisioning classification band(s)."
        });

        await _db.SaveChangesAsync(ct);
        return (true, "Provisioning configuration saved.", 200);
    }

    public async Task<ProvisionOperationResult> CreateProvisionRunAsync(
        CreateProvisionRunRequest request, CancellationToken ct = default)
    {
        if (request.BranchId == Guid.Empty)
            return new ProvisionOperationResult(false, "Branch is required.", 400);
        if (!CanAccessBranch(request.BranchId))
            return new ProvisionOperationResult(false, "You are not authorized to run provisioning for another branch.", 403);

        var branch = await _db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId && b.Id == request.BranchId && b.IsActive, ct);
        if (branch is null)
            return new ProvisionOperationResult(false, "Selected branch was not found or is inactive.", 400);

        var configs = await _db.LoanProvisionConfigs.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId && c.IsActive)
            .OrderBy(c => c.MinDpd)
            .ToListAsync(ct);
        if (configs.Count == 0)
            return new ProvisionOperationResult(false, "Provisioning configuration incomplete: configure classification bands before running provisioning.", 400);

        var loans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.ScheduleItems)
            .Where(l => l.TenantId == _tenant.TenantId && l.BranchId == request.BranchId && l.Status == LoanStatus.Active)
            .ToListAsync(ct);

        decimal totalPrincipal = 0m;
        decimal totalRequired = 0m;
        var details = new List<LoanProvisionDetail>();

        foreach (var loan in loans)
        {
            var unpaid = loan.ScheduleItems
                .Where(s => s.Status != ScheduleItemStatus.Paid && s.Status != ScheduleItemStatus.Advance)
                .ToList();
            var prinOut = R2(unpaid.Sum(s => Math.Max(0m, s.PrincipalDue - s.PrincipalPaid)));
            if (prinOut <= 0m) continue;

            var overdueDates = unpaid.Where(s => s.DueDate < request.RunDate).Select(s => s.DueDate).ToList();
            var dpd = overdueDates.Count > 0 ? Math.Max(0, request.RunDate.DayNumber - overdueDates.Min().DayNumber) : 0;

            var band = configs.FirstOrDefault(c => dpd >= c.MinDpd && dpd <= c.MaxDpd) ?? configs[^1];
            var reqProv = R2(prinOut * band.ProvisionRatePercent / 100m);

            totalPrincipal = R2(totalPrincipal + prinOut);
            totalRequired = R2(totalRequired + reqProv);

            details.Add(new LoanProvisionDetail
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                LoanId = loan.Id,
                MemberId = loan.MemberId,
                DaysPastDue = dpd,
                ClassificationKey = band.ClassificationKey,
                ProvisionRatePercent = band.ProvisionRatePercent,
                OutstandingPrincipal = prinOut,
                RequiredProvisionAmount = reqProv
            });
        }

        // Compute existing reserve if a Reserve GL account is configured (never hardcoded)
        decimal existingReserve = 0m;
        var reserveCode = configs.Select(c => c.ProvisionReserveGlAccountCode).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
        if (!string.IsNullOrWhiteSpace(reserveCode))
        {
            var resAcc = await _db.ChartOfAccounts.AsNoTracking()
                .FirstOrDefaultAsync(a => a.TenantId == _tenant.TenantId && a.AccountCode == reserveCode && a.IsActive, ct);
            if (resAcc is not null)
            {
                var lines = await _db.VoucherLines.AsNoTracking()
                    .Where(l => l.TenantId == _tenant.TenantId &&
                                l.AccountId == resAcc.Id &&
                                l.Voucher != null &&
                                l.Voucher.BranchId == request.BranchId &&
                                l.Voucher.Status == VoucherStatus.Posted &&
                                l.Voucher.PostingDate <= request.RunDate)
                    .Select(l => new { l.Debit, l.Credit })
                    .ToListAsync(ct);
                existingReserve = R2(lines.Sum(x => x.Credit - x.Debit));
            }
        }

        var runCode = await NextCodeAsync("PRV", _db.LoanProvisionRuns.Select(r => r.RunCode), ct);
        var run = new LoanProvisionRun
        {
            TenantId = _tenant.TenantId,
            BranchId = request.BranchId,
            RunCode = runCode,
            RunDate = request.RunDate,
            TotalLoansEvaluated = details.Count,
            TotalOutstandingPrincipal = totalPrincipal,
            TotalRequiredProvision = totalRequired,
            TotalExistingReserve = existingReserve,
            NetAdjustmentAmount = R2(totalRequired - existingReserve),
            Status = ProvisionRunStatus.Draft,
            Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim(),
            Details = details
        };

        _db.LoanProvisionRuns.Add(run);
        await _db.SaveChangesAsync(ct);

        var loaded = await LoadProvisionRunDtoAsync(run.Id, ct);
        return new ProvisionOperationResult(true, $"Provision run {runCode} calculated ({details.Count} loans).", 201, loaded);
    }

    public async Task<ProvisionOperationResult> PostProvisionRunAsync(Guid runId, CancellationToken ct = default)
    {
        if (_tenant.UserRole is not (AppRoles.Admin or AppRoles.Manager or AppRoles.Accountant))
            return new ProvisionOperationResult(false, "Only Admin, Manager, or Accountant can post provision journals.", 403);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var run = await _db.LoanProvisionRuns
                .FirstOrDefaultAsync(r => r.TenantId == _tenant.TenantId && r.Id == runId, ct);
            if (run is null)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new ProvisionOperationResult(false, "Provision run not found.", 404);
            }

            if (!CanAccessBranch(run.BranchId))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new ProvisionOperationResult(false, "You are not authorized to post provision runs for another branch.", 403);
            }

            var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(_db, _tenant.TenantId, run.BranchId, run.RunDate, ct);
            if (!dateLock.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new ProvisionOperationResult(false, dateLock.ErrorMessage!, dateLock.StatusCode);
            }

            if (run.Status != ProvisionRunStatus.Draft)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new ProvisionOperationResult(false, $"Provision run {run.RunCode} is already {run.Status}.", 409);
            }

            // Strict Fail-Closed COA: require configured Expense & Reserve GL codes
            var configs = await _db.LoanProvisionConfigs.AsNoTracking()
                .Where(c => c.TenantId == _tenant.TenantId && c.IsActive)
                .ToListAsync(ct);
            var expCode = configs.Select(c => c.ProvisionExpenseGlAccountCode).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
            var resCode = configs.Select(c => c.ProvisionReserveGlAccountCode).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));

            if (string.IsNullOrWhiteSpace(expCode) || string.IsNullOrWhiteSpace(resCode))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new ProvisionOperationResult(false, "Strict COA policy: configure active Provision Expense and Provision Reserve GL account codes before posting.", 400);
            }

            var expAcc = await _db.ChartOfAccounts.AsNoTracking()
                .FirstOrDefaultAsync(a => a.TenantId == _tenant.TenantId && a.AccountCode == expCode && a.IsActive && a.Category == AccountCategory.Expense, ct);
            var resAcc = await _db.ChartOfAccounts.AsNoTracking()
                .FirstOrDefaultAsync(a => a.TenantId == _tenant.TenantId && a.AccountCode == resCode && a.IsActive && (a.Category == AccountCategory.Asset || a.Category == AccountCategory.Liability), ct);

            if (expAcc is null || resAcc is null || expAcc.Id == resAcc.Id)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new ProvisionOperationResult(false, $"Accounting configuration incomplete: active Expense GL '{expCode}' and distinct active Reserve GL '{resCode}' are required.", 400);
            }

            var absAdj = R2(Math.Abs(run.NetAdjustmentAmount));
            if (absAdj <= 0m)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new ProvisionOperationResult(false, "No provision adjustment amount to post (reserve already matches requirement).", 400);
            }

            var isTopUp = run.NetAdjustmentAmount > 0m;
            var voucherNo = await NextCodeAsync("JV", _db.Vouchers.Where(v => v.VoucherType == VoucherType.JV).Select(v => v.VoucherNo), ct);
            var actor = _tenant.UserName ?? "system";
            var narration = $"Loan Loss Provision {(isTopUp ? "Charge" : "Release")} ({run.RunCode})";

            var voucher = new Voucher
            {
                TenantId = _tenant.TenantId,
                BranchId = run.BranchId,
                VoucherNo = voucherNo,
                VoucherType = VoucherType.JV,
                PostingDate = run.RunDate,
                Narration = narration,
                ReferenceNo = run.RunCode,
                TotalDebit = absAdj,
                TotalCredit = absAdj,
                Status = VoucherStatus.Posted,
                PostedBy = actor,
                Lines = new List<VoucherLine>
                {
                    new() { TenantId = _tenant.TenantId, AccountId = isTopUp ? expAcc.Id : resAcc.Id, Debit = absAdj, Credit = 0m, Memo = narration },
                    new() { TenantId = _tenant.TenantId, AccountId = isTopUp ? resAcc.Id : expAcc.Id, Debit = 0m, Credit = absAdj, Memo = narration }
                }
            };

            _db.Vouchers.Add(voucher);
            run.Status = ProvisionRunStatus.Posted;
            run.VoucherId = voucher.Id;
            run.VoucherNo = voucherNo;
            run.PostedBy = actor;
            run.PostedAtUtc = DateTime.UtcNow;

            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = run.BranchId,
                Module = "Operations & Control",
                Action = "Posted Provision Run",
                RefId = run.RunCode,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
                Details = $"{run.RunCode} posted ({voucherNo}): adjustment {run.NetAdjustmentAmount:N2}"
            });

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            var loaded = await LoadProvisionRunDtoAsync(run.Id, ct);
            return new ProvisionOperationResult(true, $"Provision run {run.RunCode} posted ({voucherNo}).", 200, loaded);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new ProvisionOperationResult(false, "Concurrent update conflict on provision run.", 409);
        }
    }

    public async Task<List<LoanProvisionRunDto>> GetProvisionRunsAsync(Guid? branchId = null, CancellationToken ct = default)
    {
        var q = _db.LoanProvisionRuns.AsNoTracking()
            .Include(r => r.Branch)
            .Include(r => r.Details).ThenInclude(d => d.Loan)
            .Include(r => r.Details).ThenInclude(d => d.Member)
            .Where(r => r.TenantId == _tenant.TenantId);

        if (IsBranchLocked)
            q = q.Where(r => r.BranchId == _tenant.BranchId!.Value);
        else if (branchId.HasValue)
            q = q.Where(r => r.BranchId == branchId.Value);

        var rows = await q.OrderByDescending(r => r.RunDate).ThenByDescending(r => r.CreatedAtUtc).Take(50).ToListAsync(ct);
        return rows.Select(MapProvisionRunDto).ToList();
    }

    private async Task<LoanProvisionRunDto?> LoadProvisionRunDtoAsync(Guid id, CancellationToken ct)
    {
        var r = await _db.LoanProvisionRuns.AsNoTracking()
            .Include(x => x.Branch)
            .Include(x => x.Details).ThenInclude(d => d.Loan)
            .Include(x => x.Details).ThenInclude(d => d.Member)
            .FirstOrDefaultAsync(x => x.TenantId == _tenant.TenantId && x.Id == id, ct);
        return r is null ? null : MapProvisionRunDto(r);
    }

    private static LoanProvisionRunDto MapProvisionRunDto(LoanProvisionRun r) => new(
        r.Id, r.BranchId, r.Branch?.NameEn ?? string.Empty, r.RunCode, r.RunDate,
        r.TotalLoansEvaluated, r.TotalOutstandingPrincipal, r.TotalRequiredProvision,
        r.TotalExistingReserve, r.NetAdjustmentAmount, r.Status, r.VoucherId, r.VoucherNo,
        r.PostedBy, r.PostedAtUtc, r.Remarks,
        r.Details.OrderByDescending(d => d.DaysPastDue).Select(d => new LoanProvisionDetailDto(
            d.LoanId, d.Loan?.LoanCode ?? string.Empty, d.MemberId, d.Member?.FullName ?? string.Empty,
            d.DaysPastDue, d.ClassificationKey, d.ProvisionRatePercent, d.OutstandingPrincipal, d.RequiredProvisionAmount)).ToList());

    // ═══════════════════════════════════════════════════════════════
    // OFFICER PERFORMANCE TARGETS, HISTORY & SCORECARD
    // ═══════════════════════════════════════════════════════════════

    public async Task<OfficerPerformanceOperationResult> UpsertOfficerTargetAsync(
        UpsertOfficerTargetRequest request, CancellationToken ct = default)
    {
        if (_tenant.UserRole is not (AppRoles.Admin or AppRoles.Manager))
            return new OfficerPerformanceOperationResult(false, "Only Admin or Manager can set officer performance targets.", 403);

        if (request.BranchId == Guid.Empty)
            return new OfficerPerformanceOperationResult(false, "Branch is required.", 400);
        if (!CanAccessBranch(request.BranchId))
            return new OfficerPerformanceOperationResult(false, "You are not authorized to set targets for another branch.", 403);

        var officer = (request.OfficerUserName ?? string.Empty).Trim();
        var period = (request.PeriodMonth ?? string.Empty).Trim();
        var reason = (request.Reason ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(officer) || string.IsNullOrWhiteSpace(period) || period.Length != 7)
            return new OfficerPerformanceOperationResult(false, "Valid officer username and PeriodMonth (YYYY-MM) are required.", 400);
        if (request.CollectionTargetAmount < 0m || request.DisbursementTargetAmount < 0m || request.NewMemberTarget < 0)
            return new OfficerPerformanceOperationResult(false, "Targets cannot be negative.", 400);
        if (string.IsNullOrWhiteSpace(reason))
            return new OfficerPerformanceOperationResult(false, "Reason for target change is required.", 400);

        var colTarget = R2(request.CollectionTargetAmount);
        var disbTarget = R2(request.DisbursementTargetAmount);
        var actor = _tenant.UserName ?? "system";
        var now = DateTime.UtcNow;

        var existing = await _db.OfficerPerformanceTargets
            .Include(t => t.Branch)
            .Include(t => t.History)
            .FirstOrDefaultAsync(t => t.TenantId == _tenant.TenantId &&
                                      t.BranchId == request.BranchId &&
                                      t.OfficerUserName == officer &&
                                      t.PeriodMonth == period, ct);

        if (existing is null)
        {
            var userId = await _db.Users.AsNoTracking()
                .Where(u => u.TenantId == _tenant.TenantId && u.UserName == officer)
                .Select(u => (Guid?)u.Id)
                .FirstOrDefaultAsync(ct);

            existing = new OfficerPerformanceTarget
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                OfficerUserId = userId,
                OfficerUserName = officer,
                PeriodMonth = period,
                CollectionTargetAmount = colTarget,
                DisbursementTargetAmount = disbTarget,
                NewMemberTarget = request.NewMemberTarget,
                IsActive = true
            };
            existing.History.Add(new OfficerTargetHistory
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                OfficerUserName = officer,
                PeriodMonth = period,
                PreviousCollectionTarget = 0m,
                NewCollectionTarget = colTarget,
                PreviousDisbursementTarget = 0m,
                NewDisbursementTarget = disbTarget,
                Reason = reason,
                ChangedBy = actor,
                ChangedAtUtc = now
            });
            _db.OfficerPerformanceTargets.Add(existing);
        }
        else
        {
            _db.OfficerTargetHistories.Add(new OfficerTargetHistory
            {
                TenantId = _tenant.TenantId,
                OfficerPerformanceTargetId = existing.Id,
                BranchId = request.BranchId,
                OfficerUserName = officer,
                PeriodMonth = period,
                PreviousCollectionTarget = existing.CollectionTargetAmount,
                NewCollectionTarget = colTarget,
                PreviousDisbursementTarget = existing.DisbursementTargetAmount,
                NewDisbursementTarget = disbTarget,
                Reason = reason,
                ChangedBy = actor,
                ChangedAtUtc = now
            });
            existing.CollectionTargetAmount = colTarget;
            existing.DisbursementTargetAmount = disbTarget;
            existing.NewMemberTarget = request.NewMemberTarget;
        }

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = request.BranchId,
            Module = "Operations & Control",
            Action = "Updated Officer Target",
            RefId = $"{officer}/{period}",
            ActorName = actor,
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = $"Target for {officer} ({period}): Collection {colTarget:N2}, Disbursement {disbTarget:N2} — {reason}"
        });

        await _db.SaveChangesAsync(ct);

        var saved = await _db.OfficerPerformanceTargets.AsNoTracking()
            .Include(t => t.Branch)
            .Include(t => t.History)
            .FirstAsync(t => t.Id == existing.Id, ct);

        return new OfficerPerformanceOperationResult(true, $"Target saved for {officer} ({period}).", 200, MapTargetDto(saved));
    }

    public async Task<List<OfficerPerformanceTargetDto>> GetOfficerTargetsAsync(
        Guid? branchId = null, string? periodMonth = null, CancellationToken ct = default)
    {
        var q = _db.OfficerPerformanceTargets.AsNoTracking()
            .Include(t => t.Branch)
            .Include(t => t.History)
            .Where(t => t.TenantId == _tenant.TenantId && t.IsActive);

        if (IsBranchLocked)
            q = q.Where(t => t.BranchId == _tenant.BranchId!.Value);
        else if (branchId.HasValue)
            q = q.Where(t => t.BranchId == branchId.Value);

        if (!string.IsNullOrWhiteSpace(periodMonth))
            q = q.Where(t => t.PeriodMonth == periodMonth.Trim());

        var rows = await q.OrderByDescending(t => t.PeriodMonth).ThenBy(t => t.OfficerUserName).ToListAsync(ct);
        return rows.Select(MapTargetDto).ToList();
    }

    public async Task<List<OfficerScorecardRowDto>> GetOfficerScorecardAsync(
        Guid? branchId, DateOnly fromDate, DateOnly toDate, string? periodMonth = null, bool persistSnapshot = false, CancellationToken ct = default)
    {
        var colQ = _db.LoanCollections.AsNoTracking()
            .Include(c => c.Branch)
            .Where(c => c.TenantId == _tenant.TenantId &&
                        c.Status == CollectionStatus.Posted &&
                        c.CollectionDate >= fromDate &&
                        c.CollectionDate <= toDate);

        if (IsBranchLocked)
            colQ = colQ.Where(c => c.BranchId == _tenant.BranchId!.Value);
        else if (branchId.HasValue)
            colQ = colQ.Where(c => c.BranchId == branchId.Value);

        if (_tenant.UserRole == AppRoles.LoanOfficer && !string.IsNullOrWhiteSpace(_tenant.UserName))
            colQ = colQ.Where(c => c.CollectorName == _tenant.UserName);

        var cols = await colQ.ToListAsync(ct);
        var monthKey = string.IsNullOrWhiteSpace(periodMonth) ? toDate.ToString("yyyy-MM") : periodMonth.Trim();

        var targets = await _db.OfficerPerformanceTargets.AsNoTracking()
            .Where(t => t.TenantId == _tenant.TenantId && t.PeriodMonth == monthKey && t.IsActive)
            .ToListAsync(ct);

        var users = await _db.Users.AsNoTracking()
            .Where(u => u.TenantId == _tenant.TenantId)
            .ToDictionaryAsync(u => u.UserName ?? string.Empty, u => u.FullName, ct);

        var grouped = cols.GroupBy(c => new { c.BranchId, BranchName = c.Branch?.NameEn ?? string.Empty, c.CollectorName });
        var result = new List<OfficerScorecardRowDto>();

        foreach (var g in grouped)
        {
            var total = R2(g.Sum(x => x.TotalPaid));
            var prin = R2(g.Sum(x => x.PrincipalPaid));
            var intr = R2(g.Sum(x => x.InterestPaid));
            var pen = R2(g.Sum(x => x.PenaltyPaid));
            var cashRows = g.Where(x => x.PaymentMethod == "Cash").ToList();
            var verifiedPct = cashRows.Count == 0 ? 100m : R2(cashRows.Count(x => x.CashierVerified) * 100m / cashRows.Count);
            var targetAmt = targets.FirstOrDefault(t => t.BranchId == g.Key.BranchId && t.OfficerUserName == g.Key.CollectorName)?.CollectionTargetAmount ?? 0m;
            decimal? ach = targetAmt > 0m ? R2(total * 100m / targetAmt) : null;

            var appsQ = _db.Loans.AsNoTracking()
                .Where(l => l.TenantId == _tenant.TenantId &&
                            l.BranchId == g.Key.BranchId &&
                            l.ApplicationDate >= fromDate &&
                            l.ApplicationDate <= toDate &&
                            l.CreatedBy == g.Key.CollectorName);
            var apps = await appsQ.Select(l => l.RequestedAmount).ToListAsync(ct);

            var row = new OfficerScorecardRowDto(
                g.Key.BranchId,
                g.Key.BranchName,
                g.Key.CollectorName,
                users.GetValueOrDefault(g.Key.CollectorName, g.Key.CollectorName),
                g.Count(),
                g.Select(x => x.MemberId).Distinct().Count(),
                total, prin, intr, pen, targetAmt, ach, verifiedPct, apps.Count, R2(apps.Sum()));
            result.Add(row);

            if (persistSnapshot)
            {
                var pKey = $"{fromDate:yyyyMMdd}_{toDate:yyyyMMdd}";
                var existingSnap = await _db.OfficerPerformanceSnapshots
                    .FirstOrDefaultAsync(s => s.TenantId == _tenant.TenantId &&
                                              s.BranchId == row.BranchId &&
                                              s.OfficerUserName == row.OfficerUserName &&
                                              s.PeriodKey == pKey, ct);
                if (existingSnap is null)
                {
                    _db.OfficerPerformanceSnapshots.Add(new OfficerPerformanceSnapshot
                    {
                        TenantId = _tenant.TenantId,
                        BranchId = row.BranchId,
                        OfficerUserName = row.OfficerUserName,
                        PeriodKey = pKey,
                        FromDate = fromDate,
                        ToDate = toDate,
                        ReceiptCount = row.ReceiptCount,
                        UniqueMemberCount = row.UniqueMemberCount,
                        TotalCollected = row.TotalCollected,
                        PrincipalCollected = row.PrincipalCollected,
                        InterestCollected = row.InterestCollected,
                        PenaltyCollected = row.PenaltyCollected,
                        TargetAmount = row.TargetAmount,
                        AchievementPercent = row.AchievementPercent,
                        CashVerifiedPercent = row.CashVerifiedPercent,
                        ApplicationsSubmitted = row.ApplicationsSubmitted,
                        ApplicationsAmount = row.ApplicationsAmount
                    });
                }
                else
                {
                    existingSnap.ReceiptCount = row.ReceiptCount;
                    existingSnap.UniqueMemberCount = row.UniqueMemberCount;
                    existingSnap.TotalCollected = row.TotalCollected;
                    existingSnap.PrincipalCollected = row.PrincipalCollected;
                    existingSnap.InterestCollected = row.InterestCollected;
                    existingSnap.PenaltyCollected = row.PenaltyCollected;
                    existingSnap.TargetAmount = row.TargetAmount;
                    existingSnap.AchievementPercent = row.AchievementPercent;
                    existingSnap.CashVerifiedPercent = row.CashVerifiedPercent;
                    existingSnap.ApplicationsSubmitted = row.ApplicationsSubmitted;
                    existingSnap.ApplicationsAmount = row.ApplicationsAmount;
                    existingSnap.SnapshotAtUtc = DateTime.UtcNow;
                }
            }
        }

        if (persistSnapshot && result.Count > 0)
            await _db.SaveChangesAsync(ct);

        return result.OrderByDescending(r => r.TotalCollected).ToList();
    }

    private static OfficerPerformanceTargetDto MapTargetDto(OfficerPerformanceTarget t) => new(
        t.Id, t.BranchId, t.Branch?.NameEn ?? string.Empty, t.OfficerUserName, t.PeriodMonth,
        t.CollectionTargetAmount, t.DisbursementTargetAmount, t.NewMemberTarget,
        t.History.OrderByDescending(h => h.ChangedAtUtc).Select(h => new OfficerTargetHistoryDto(
            h.Id, h.PreviousCollectionTarget, h.NewCollectionTarget,
            h.PreviousDisbursementTarget, h.NewDisbursementTarget,
            h.Reason, h.ChangedBy, h.ChangedAtUtc)).ToList());

    // ═══════════════════════════════════════════════════════════════
    // BACKUP, RESTORE & DATA INTEGRITY PERSISTENCE
    // ═══════════════════════════════════════════════════════════════

    public async Task<SystemBackupLogDto> RecordBackupMetadataAsync(
        RecordBackupMetadataRequest request, CancellationToken ct = default)
    {
        var code = await NextCodeAsync("BKP", _db.SystemBackupLogs.Select(b => b.BackupCode), ct);
        var entity = new SystemBackupLog
        {
            TenantId = _tenant.TenantId,
            BackupCode = code,
            DatabaseName = request.DatabaseName.Trim(),
            BackupType = string.IsNullOrWhiteSpace(request.BackupType) ? "Full" : request.BackupType.Trim(),
            FileName = request.FileName.Trim(),
            StoragePath = request.StoragePath.Trim(),
            FileSizeBytes = Math.Max(0, request.FileSizeBytes),
            Sha256Checksum = request.Sha256Checksum.Trim(),
            Status = BackupOperationStatus.Created,
            IsVerified = false,
            ExecutedBy = _tenant.UserName ?? "system",
            ExecutedAtUtc = DateTime.UtcNow,
            Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim()
        };

        _db.SystemBackupLogs.Add(entity);
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            Module = "Operations & Control",
            Action = "Recorded Backup Metadata",
            RefId = code,
            ActorName = entity.ExecutedBy,
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Backup {code} for {entity.DatabaseName}: {entity.FileName} ({entity.FileSizeBytes} bytes)"
        });
        await _db.SaveChangesAsync(ct);

        return MapBackupDto(entity);
    }

    public async Task<(bool Success, string Message, int StatusCode, SystemBackupLogDto? Data)> VerifyBackupLogAsync(
        Guid backupLogId, string? remarks = null, CancellationToken ct = default)
    {
        if (_tenant.UserRole is not (AppRoles.Admin or AppRoles.Manager))
            return (false, "Only Admin or Manager can verify backups.", 403, null);

        var entity = await _db.SystemBackupLogs.FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId && b.Id == backupLogId, ct);
        if (entity is null)
            return (false, "Backup log not found.", 404, null);

        entity.IsVerified = true;
        entity.Status = BackupOperationStatus.Verified;
        entity.VerifiedBy = _tenant.UserName ?? "system";
        entity.VerifiedAtUtc = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(remarks))
            entity.Remarks = remarks.Trim();

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            Module = "Operations & Control",
            Action = "Verified Backup",
            RefId = entity.BackupCode,
            ActorName = entity.VerifiedBy,
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Backup {entity.BackupCode} verified (SHA-256: {entity.Sha256Checksum})"
        });

        await _db.SaveChangesAsync(ct);
        return (true, $"Backup {entity.BackupCode} verified.", 200, MapBackupDto(entity));
    }

    public async Task<List<SystemBackupLogDto>> GetBackupLogsAsync(CancellationToken ct = default)
    {
        var rows = await _db.SystemBackupLogs.AsNoTracking()
            .Where(b => b.TenantId == _tenant.TenantId)
            .OrderByDescending(b => b.ExecutedAtUtc)
            .Take(50)
            .ToListAsync(ct);
        return rows.Select(MapBackupDto).ToList();
    }

    public async Task<DataIntegrityCheckLogDto> RunAndPersistIntegrityCheckAsync(
        Guid? branchId = null, CancellationToken ct = default)
    {
        var issues = new List<string>();
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;

        var vQ = _db.Vouchers.AsNoTracking()
            .Include(v => v.Lines)
            .Where(v => v.TenantId == _tenant.TenantId && v.Status == VoucherStatus.Posted);
        if (effectiveBranchId.HasValue)
            vQ = vQ.Where(v => v.BranchId == effectiveBranchId.Value);

        var vouchers = await vQ.ToListAsync(ct);
        decimal totalDr = 0m, totalCr = 0m;
        foreach (var v in vouchers)
        {
            var dr = R2(v.Lines.Sum(l => l.Debit));
            var cr = R2(v.Lines.Sum(l => l.Credit));
            totalDr = R2(totalDr + dr);
            totalCr = R2(totalCr + cr);
            if (dr != cr)
                issues.Add($"Voucher {v.VoucherNo} is unbalanced (Dr {dr:N2} vs Cr {cr:N2}).");
        }

        var tbBalanced = totalDr == totalCr;
        if (!tbBalanced)
            issues.Add($"Trial Balance out of balance (Dr {totalDr:N2} vs Cr {totalCr:N2}).");

        var negativeSchedule = await _db.LoanScheduleItems.AsNoTracking()
            .Where(s => s.TenantId == _tenant.TenantId && (s.PrincipalDue < 0m || s.InterestDue < 0m))
            .CountAsync(ct);
        if (negativeSchedule > 0)
            issues.Add($"{negativeSchedule} loan schedule item(s) have negative due amounts.");

        var code = await NextCodeAsync("INT", _db.DataIntegrityCheckLogs.Select(x => x.CheckCode), ct);
        const int totalChecks = 3;
        var failedChecks = (tbBalanced ? 0 : 1) + (vouchers.Any(v => R2(v.Lines.Sum(l => l.Debit)) != R2(v.Lines.Sum(l => l.Credit))) ? 1 : 0) + (negativeSchedule > 0 ? 1 : 0);

        var log = new DataIntegrityCheckLog
        {
            TenantId = _tenant.TenantId,
            BranchId = effectiveBranchId,
            CheckCode = code,
            TotalChecks = totalChecks,
            PassedChecks = totalChecks - failedChecks,
            IssueCount = issues.Count,
            TrialBalanceBalanced = tbBalanced,
            BalanceSheetBalanced = tbBalanced,
            IssuesJson = JsonSerializer.Serialize(issues),
            ExecutedBy = _tenant.UserName ?? "system",
            ExecutedAtUtc = DateTime.UtcNow
        };

        _db.DataIntegrityCheckLogs.Add(log);
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = effectiveBranchId,
            Module = "Operations & Control",
            Action = "Ran Data Integrity Check",
            RefId = code,
            ActorName = log.ExecutedBy,
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Integrity check {code}: {log.PassedChecks}/{log.TotalChecks} passed, {log.IssueCount} issue(s)."
        });
        await _db.SaveChangesAsync(ct);

        return new DataIntegrityCheckLogDto(
            log.Id, log.BranchId, log.CheckCode, log.TotalChecks, log.PassedChecks,
            log.IssueCount, log.TrialBalanceBalanced, log.BalanceSheetBalanced,
            issues, log.ExecutedBy, log.ExecutedAtUtc);
    }

    public async Task<List<DataIntegrityCheckLogDto>> GetIntegrityCheckLogsAsync(CancellationToken ct = default)
    {
        var rows = await _db.DataIntegrityCheckLogs.AsNoTracking()
            .Where(x => x.TenantId == _tenant.TenantId)
            .OrderByDescending(x => x.ExecutedAtUtc)
            .Take(50)
            .ToListAsync(ct);

        return rows.Select(log =>
        {
            var issues = new List<string>();
            if (!string.IsNullOrWhiteSpace(log.IssuesJson))
            {
                try { issues = JsonSerializer.Deserialize<List<string>>(log.IssuesJson) ?? new List<string>(); } catch { }
            }
            return new DataIntegrityCheckLogDto(
                log.Id, log.BranchId, log.CheckCode, log.TotalChecks, log.PassedChecks,
                log.IssueCount, log.TrialBalanceBalanced, log.BalanceSheetBalanced,
                issues, log.ExecutedBy, log.ExecutedAtUtc);
        }).ToList();
    }

    private async Task<string> NextCodeAsync(string prefixRoot, IQueryable<string> source, CancellationToken ct)
    {
        var year = DateTime.UtcNow.Year;
        var prefix = $"{prefixRoot}-{year}-";
        var codes = await source.Where(c => c.StartsWith(prefix)).ToListAsync(ct);
        int maxSeq = 0;
        foreach (var c in codes)
        {
            if (int.TryParse(c[prefix.Length..], out var seq) && seq > maxSeq)
                maxSeq = seq;
        }
        return $"{prefix}{(maxSeq + 1):D4}";
    }

    private static SystemBackupLogDto MapBackupDto(SystemBackupLog b) => new(
        b.Id, b.BackupCode, b.DatabaseName, b.BackupType, b.FileName, b.StoragePath,
        b.FileSizeBytes, b.Sha256Checksum, b.Status, b.IsVerified, b.VerifiedAtUtc,
        b.VerifiedBy, b.ExecutedBy, b.ExecutedAtUtc, b.Remarks);
}
