using System.Text.Json;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public class OperationsControlService : IOperationsControlService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public OperationsControlService(AppDbContext db, ITenantContext tenant)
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
    // CLOSED-DATE GUARD
    // ═══════════════════════════════════════════════════════════════

    public async Task<ClosedDateGuardResult> EnsureBranchBusinessDateOpenAsync(
        Guid branchId, DateOnly businessDate, CancellationToken ct = default)
    {
        var isClosed = await _db.BranchDayEndCloses.AsNoTracking()
            .AnyAsync(d => d.TenantId == _tenant.TenantId &&
                           d.BranchId == branchId &&
                           d.BusinessDate == businessDate &&
                           d.Status == DayEndCloseStatus.Closed, ct);

        if (isClosed)
        {
            return new ClosedDateGuardResult(
                false,
                $"Business date {businessDate:yyyy-MM-dd} is closed for this branch. Reopen the Day-End Close with an authorized reason before posting or reversing transactions.");
        }

        return new ClosedDateGuardResult(true, null);
    }

    // ═══════════════════════════════════════════════════════════════
    // CASH HANDOVER (Officer -> Cashier -> Manager)
    // ═══════════════════════════════════════════════════════════════

    public async Task<CashHandoverExpectedBreakdownDto?> GetExpectedHandoverBreakdownAsync(
        Guid branchId, DateOnly date, string? officerUserName = null, CancellationToken ct = default)
    {
        if (!CanAccessBranch(branchId))
            return null;

        var branch = await _db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId && b.Id == branchId, ct);
        if (branch is null)
            return null;

        var currentActor = _tenant.UserName ?? "system";
        var targetOfficer = string.IsNullOrWhiteSpace(officerUserName) ? currentActor : officerUserName.Trim();

        if (_tenant.UserRole == AppRoles.LoanOfficer &&
            !string.Equals(targetOfficer, currentActor, StringComparison.OrdinalIgnoreCase))
        {
            targetOfficer = currentActor;
        }

        var colRows = await _db.LoanCollections.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId &&
                        c.BranchId == branchId &&
                        c.CollectionDate == date &&
                        c.Status == CollectionStatus.Posted &&
                        c.PaymentMethod == "Cash" &&
                        c.CollectorName == targetOfficer)
            .Select(c => c.TotalPaid)
            .ToListAsync(ct);

        var savRows = await _db.SavingsTransactions.AsNoTracking()
            .Where(s => s.TenantId == _tenant.TenantId &&
                        s.BranchId == branchId &&
                        s.TransactionDate == date &&
                        s.Type == SavingsTransactionType.Deposit &&
                        s.PaymentMethod == "Cash" &&
                        s.PerformedBy == targetOfficer)
            .Select(s => s.Amount)
            .ToListAsync(ct);

        var wdrRows = await _db.SavingsTransactions.AsNoTracking()
            .Where(s => s.TenantId == _tenant.TenantId &&
                        s.BranchId == branchId &&
                        s.TransactionDate == date &&
                        s.Type == SavingsTransactionType.Withdrawal &&
                        s.PaymentMethod == "Cash" &&
                        s.PerformedBy == targetOfficer)
            .Select(s => s.Amount)
            .ToListAsync(ct);

        var colTotal = R2(colRows.Sum());
        var savTotal = R2(savRows.Sum());
        var wdrTotal = R2(wdrRows.Sum());
        var expected = R2(colTotal + savTotal - wdrTotal);

        var userDisplay = await _db.Users.AsNoTracking()
            .Where(u => u.TenantId == _tenant.TenantId && u.UserName == targetOfficer)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync(ct) ?? targetOfficer;

        var existingActive = await _db.CashHandovers.AsNoTracking()
            .Where(h => h.TenantId == _tenant.TenantId &&
                        h.BranchId == branchId &&
                        h.HandoverDate == date &&
                        h.OfficerUserName == targetOfficer &&
                        h.Stage != CashHandoverStage.Rejected)
            .Select(h => h.HandoverNo)
            .FirstOrDefaultAsync(ct);

        return new CashHandoverExpectedBreakdownDto(
            branch.Id,
            branch.NameEn,
            date,
            targetOfficer,
            userDisplay,
            colTotal,
            savTotal,
            wdrTotal,
            expected,
            colRows.Count,
            savRows.Count,
            wdrRows.Count,
            existingActive is not null,
            existingActive,
            "Custodian expected cash = Cash Loan Collections + Cash Savings Deposits - Custodian Cash Savings Withdrawals. Branch disbursements and expenses are reconciled at Day-End.");
    }

    public async Task<CashHandoverListResultDto> GetHandoversAsync(
        Guid? branchId = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CashHandoverStage? stage = null,
        string? officerUserName = null,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.CashHandovers.AsNoTracking()
            .Include(h => h.Branch)
            .Include(h => h.History)
            .Where(h => h.TenantId == _tenant.TenantId);

        if (IsBranchLocked)
            q = q.Where(h => h.BranchId == _tenant.BranchId!.Value);
        else if (branchId.HasValue)
            q = q.Where(h => h.BranchId == branchId.Value);

        if (_tenant.UserRole == AppRoles.LoanOfficer && !string.IsNullOrWhiteSpace(_tenant.UserName))
        {
            var actor = _tenant.UserName;
            q = q.Where(h => h.OfficerUserName == actor || h.SubmittedBy == actor);
        }
        else if (!string.IsNullOrWhiteSpace(officerUserName))
        {
            var off = officerUserName.Trim();
            q = q.Where(h => h.OfficerUserName == off);
        }

        if (fromDate.HasValue)
            q = q.Where(h => h.HandoverDate >= fromDate.Value);
        if (toDate.HasValue)
            q = q.Where(h => h.HandoverDate <= toDate.Value);
        if (stage.HasValue)
            q = q.Where(h => h.Stage == stage.Value);

        var allStats = await q.Select(h => new
        {
            h.Stage,
            h.ExpectedCashAmount,
            h.PhysicalCashAmount,
            h.VarianceAmount
        }).ToListAsync(ct);

        var summary = new CashHandoverSummaryDto(
            allStats.Count,
            allStats.Count(x => x.Stage == CashHandoverStage.Submitted),
            allStats.Count(x => x.Stage == CashHandoverStage.CashierReceived),
            allStats.Count(x => x.Stage == CashHandoverStage.ManagerApproved),
            allStats.Count(x => x.Stage == CashHandoverStage.Rejected),
            allStats.Count(x => x.Stage != CashHandoverStage.Rejected && x.VarianceAmount != 0m),
            R2(allStats.Where(x => x.Stage != CashHandoverStage.Rejected).Sum(x => x.ExpectedCashAmount)),
            R2(allStats.Where(x => x.Stage != CashHandoverStage.Rejected).Sum(x => x.PhysicalCashAmount)),
            R2(allStats.Where(x => x.Stage != CashHandoverStage.Rejected).Sum(x => x.VarianceAmount)));

        var totalCount = allStats.Count;
        var rows = await q
            .OrderByDescending(h => h.HandoverDate)
            .ThenByDescending(h => h.SubmittedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new CashHandoverListResultDto(
            rows.Select(MapHandoverDto).ToList(),
            summary,
            totalCount,
            page,
            pageSize);
    }

    public async Task<CashHandoverDto?> GetHandoverByIdAsync(Guid id, CancellationToken ct = default)
    {
        var h = await _db.CashHandovers.AsNoTracking()
            .Include(x => x.Branch)
            .Include(x => x.History)
            .FirstOrDefaultAsync(x => x.TenantId == _tenant.TenantId && x.Id == id, ct);

        if (h is null || !CanAccessBranch(h.BranchId))
            return null;

        if (_tenant.UserRole == AppRoles.LoanOfficer &&
            !string.Equals(h.OfficerUserName, _tenant.UserName, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(h.SubmittedBy, _tenant.UserName, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return MapHandoverDto(h);
    }

    public async Task<CashHandoverOperationResult> SubmitHandoverAsync(
        SubmitCashHandoverRequest request, CancellationToken ct = default)
    {
        if (request.BranchId == Guid.Empty)
            return new CashHandoverOperationResult(false, "Branch is required.", 400);

        if (!CanAccessBranch(request.BranchId))
            return new CashHandoverOperationResult(false, "You are not authorized to submit cash handovers for another branch.", 403);

        var physical = R2(request.PhysicalCashAmount);
        if (physical < 0m)
            return new CashHandoverOperationResult(false, "Physical cash amount cannot be negative.", 400);

        var branch = await _db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId && b.Id == request.BranchId, ct);
        if (branch is null || !branch.IsActive)
            return new CashHandoverOperationResult(false, "Selected branch was not found or is inactive.", 400);

        var dateGuard = await EnsureBranchBusinessDateOpenAsync(request.BranchId, request.HandoverDate, ct);
        if (!dateGuard.IsOpen)
            return new CashHandoverOperationResult(false, dateGuard.Message!, 400);

        var actor = _tenant.UserName ?? "system";
        var targetOfficer = string.IsNullOrWhiteSpace(request.OfficerUserName) ? actor : request.OfficerUserName.Trim();
        if (_tenant.UserRole == AppRoles.LoanOfficer &&
            !string.Equals(targetOfficer, actor, StringComparison.OrdinalIgnoreCase))
        {
            return new CashHandoverOperationResult(false, "Loan Officers can only submit cash handovers for their own collections.", 403);
        }

        var officerUser = await _db.Users.AsNoTracking()
            .Where(u => u.TenantId == _tenant.TenantId && u.UserName == targetOfficer)
            .Select(u => new { u.Id, u.FullName })
            .FirstOrDefaultAsync(ct);

        var breakdown = await GetExpectedHandoverBreakdownAsync(request.BranchId, request.HandoverDate, targetOfficer, ct);
        if (breakdown is null)
            return new CashHandoverOperationResult(false, "Unable to compute expected cash breakdown for this branch/officer.", 400);

        if (breakdown.ExpectedCashAmount <= 0m && physical <= 0m)
            return new CashHandoverOperationResult(false, "No cash collections or deposits found and physical cash is zero. Nothing to hand over.", 400);

        var remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();
        if (remarks is not null && remarks.Length > 500)
            return new CashHandoverOperationResult(false, "Remarks cannot exceed 500 characters.", 400);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(
                _db, _tenant.TenantId, request.BranchId, request.HandoverDate, ct);
            if (!dateLock.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, dateLock.ErrorMessage!, dateLock.StatusCode);
            }

            var dup = await _db.CashHandovers.AsNoTracking()
                .AnyAsync(h => h.TenantId == _tenant.TenantId &&
                               h.BranchId == request.BranchId &&
                               h.HandoverDate == request.HandoverDate &&
                               h.OfficerUserName == targetOfficer &&
                               h.Stage != CashHandoverStage.Rejected, ct);

            if (dup)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(
                    false,
                    $"An active cash handover already exists for {targetOfficer} on {request.HandoverDate:yyyy-MM-dd}.",
                    409);
            }

            var handoverNo = await NextHandoverNoAsync(ct);
            var variance = R2(physical - breakdown.ExpectedCashAmount);
            var now = DateTime.UtcNow;

            var entity = new CashHandover
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                HandoverNo = handoverNo,
                HandoverDate = request.HandoverDate,
                OfficerUserId = officerUser?.Id,
                OfficerUserName = targetOfficer,
                OfficerDisplayName = officerUser?.FullName ?? targetOfficer,
                CashCollectionsTotal = breakdown.CashCollectionsTotal,
                CashSavingsDepositsTotal = breakdown.CashSavingsDepositsTotal,
                ExpectedCashAmount = breakdown.ExpectedCashAmount,
                PhysicalCashAmount = physical,
                VarianceAmount = variance,
                Stage = CashHandoverStage.Submitted,
                DiscrepancyStatus = variance == 0m
                    ? DiscrepancyResolutionStatus.None
                    : DiscrepancyResolutionStatus.PendingReview,
                SubmittedBy = actor,
                SubmittedAtUtc = now,
                SubmissionRemarks = remarks
            };

            entity.History.Add(new CashHandoverHistory
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                Stage = CashHandoverStage.Submitted,
                Action = "Submitted",
                ActorUserName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
                Remarks = remarks ?? $"Expected {breakdown.ExpectedCashAmount:N2}, Physical {physical:N2}, Variance {variance:N2}",
                ActionAtUtc = now
            });

            _db.CashHandovers.Add(entity);
            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                Module = "Operations & Control",
                Action = "Cash Handover Submitted",
                RefId = handoverNo,
                ActorName = actor,
                ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
                Details = $"{handoverNo} for {targetOfficer} on {request.HandoverDate:yyyy-MM-dd}: Expected {breakdown.ExpectedCashAmount:N2}, Physical {physical:N2}, Variance {variance:N2}"
            });

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            var dto = await GetHandoverByIdAsync(entity.Id, ct);
            return new CashHandoverOperationResult(true, $"Cash handover {handoverNo} submitted to Cashier.", 201, dto);
        }
        catch (DbUpdateException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new CashHandoverOperationResult(false, "Duplicate or conflicting cash handover submission detected.", 409);
        }
    }

    public async Task<CashHandoverOperationResult> CashierReceiveHandoverAsync(
        Guid id, CashierReceiveHandoverRequest request, CancellationToken ct = default)
    {
        var actor = _tenant.UserName ?? "system";
        var role = _tenant.UserRole ?? AppRoles.Cashier;
        if (role is not (AppRoles.Cashier or AppRoles.Manager or AppRoles.Admin))
            return new CashHandoverOperationResult(false, "Only Cashier, Manager, or Admin can acknowledge receipt of a cash handover.", 403);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            if (_db.Database.IsSqlServer())
            {
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT TOP 1 Id FROM CashHandovers WITH (UPDLOCK, ROWLOCK) WHERE Id = {id} AND TenantId = {_tenant.TenantId}",
                    ct);
            }

            var h = await _db.CashHandovers.FirstOrDefaultAsync(x => x.TenantId == _tenant.TenantId && x.Id == id, ct);
            if (h is null)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, "Cash handover not found.", 404);
            }

            if (!CanAccessBranch(h.BranchId))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, "You are not authorized to receive handovers for another branch.", 403);
            }

            var dateGuard = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(_db, _tenant.TenantId, h.BranchId, h.HandoverDate, ct);
            if (!dateGuard.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, dateGuard.ErrorMessage!, dateGuard.StatusCode);
            }

            if (h.Stage != CashHandoverStage.Submitted)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, $"Handover {h.HandoverNo} is in stage '{h.Stage}' and cannot be received by Cashier.", 409);
            }

            if (string.Equals(h.SubmittedBy, actor, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(h.OfficerUserName, actor, StringComparison.OrdinalIgnoreCase))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, "Maker-checker violation: you cannot receive a cash handover you submitted or own.", 403);
            }

            if (request.VerifiedPhysicalAmount.HasValue)
            {
                var verified = R2(request.VerifiedPhysicalAmount.Value);
                if (verified < 0m)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new CashHandoverOperationResult(false, "Verified physical cash amount cannot be negative.", 400);
                }

                h.PhysicalCashAmount = verified;
                h.VarianceAmount = R2(verified - h.ExpectedCashAmount);
                h.DiscrepancyStatus = h.VarianceAmount == 0m
                    ? DiscrepancyResolutionStatus.None
                    : DiscrepancyResolutionStatus.PendingReview;
            }

            var remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();
            if (remarks is not null && remarks.Length > 500)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, "Remarks cannot exceed 500 characters.", 400);
            }

            var now = DateTime.UtcNow;
            h.Stage = CashHandoverStage.CashierReceived;
            h.CashierUserName = actor;
            h.CashierReceivedAtUtc = now;
            h.CashierRemarks = remarks;

            _db.CashHandoverHistories.Add(new CashHandoverHistory
            {
                TenantId = _tenant.TenantId,
                CashHandoverId = h.Id,
                BranchId = h.BranchId,
                Stage = CashHandoverStage.CashierReceived,
                Action = "Cashier Received",
                ActorUserName = actor,
                ActorRole = role,
                Remarks = remarks ?? $"Verified physical cash {h.PhysicalCashAmount:N2} (variance {h.VarianceAmount:N2})",
                ActionAtUtc = now
            });

            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = h.BranchId,
                Module = "Operations & Control",
                Action = "Cash Handover Received by Cashier",
                RefId = h.HandoverNo,
                ActorName = actor,
                ActorRole = role,
                Details = $"{h.HandoverNo}: Cashier verified physical cash {h.PhysicalCashAmount:N2}, variance {h.VarianceAmount:N2}"
            });

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            var dto = await GetHandoverByIdAsync(h.Id, ct);
            return new CashHandoverOperationResult(true, $"Cash handover {h.HandoverNo} received by Cashier. Pending Manager approval.", 200, dto);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new CashHandoverOperationResult(false, "Concurrent update conflict detected on cash handover.", 409);
        }
    }

    public async Task<CashHandoverOperationResult> ManagerApproveHandoverAsync(
        Guid id, ManagerApproveHandoverRequest request, CancellationToken ct = default)
    {
        var actor = _tenant.UserName ?? "system";
        var role = _tenant.UserRole ?? AppRoles.Manager;
        if (role is not (AppRoles.Manager or AppRoles.Admin))
            return new CashHandoverOperationResult(false, "Only Manager or Admin can approve or reject cash handovers.", 403);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            if (_db.Database.IsSqlServer())
            {
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT TOP 1 Id FROM CashHandovers WITH (UPDLOCK, ROWLOCK) WHERE Id = {id} AND TenantId = {_tenant.TenantId}",
                    ct);
            }

            var h = await _db.CashHandovers.FirstOrDefaultAsync(x => x.TenantId == _tenant.TenantId && x.Id == id, ct);
            if (h is null)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, "Cash handover not found.", 404);
            }

            if (!CanAccessBranch(h.BranchId))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, "You are not authorized to approve handovers for another branch.", 403);
            }

            var dateGuard = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(_db, _tenant.TenantId, h.BranchId, h.HandoverDate, ct);
            if (!dateGuard.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, dateGuard.ErrorMessage!, dateGuard.StatusCode);
            }

            if (string.Equals(h.SubmittedBy, actor, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(h.OfficerUserName, actor, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(h.CashierUserName, actor, StringComparison.OrdinalIgnoreCase))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, "Maker-checker violation: approver cannot be the Officer or Cashier involved in this handover.", 403);
            }

            var remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();
            if (remarks is not null && remarks.Length > 500)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, "Remarks cannot exceed 500 characters.", 400);
            }

            var now = DateTime.UtcNow;

            if (request.Approve)
            {
                if (h.Stage != CashHandoverStage.CashierReceived)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new CashHandoverOperationResult(false, $"Handover {h.HandoverNo} must be Cashier-Received before Manager approval (current: {h.Stage}).", 409);
                }

                if (h.VarianceAmount != 0m && string.IsNullOrWhiteSpace(remarks))
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new CashHandoverOperationResult(false, "Manager remarks are required when approving a cash handover with a variance.", 400);
                }

                h.Stage = CashHandoverStage.ManagerApproved;
                h.ManagerUserName = actor;
                h.ManagerApprovedAtUtc = now;
                h.ManagerRemarks = remarks;

                _db.CashHandoverHistories.Add(new CashHandoverHistory
                {
                    TenantId = _tenant.TenantId,
                    CashHandoverId = h.Id,
                    BranchId = h.BranchId,
                    Stage = CashHandoverStage.ManagerApproved,
                    Action = "Manager Approved",
                    ActorUserName = actor,
                    ActorRole = role,
                    Remarks = remarks ?? "Approved custody handover",
                    ActionAtUtc = now
                });

                _db.AuditLogs.Add(new AuditLog
                {
                    TenantId = _tenant.TenantId,
                    BranchId = h.BranchId,
                    Module = "Operations & Control",
                    Action = "Cash Handover Approved",
                    RefId = h.HandoverNo,
                    ActorName = actor,
                    ActorRole = role,
                    Details = $"{h.HandoverNo} approved by {actor}. Expected {h.ExpectedCashAmount:N2}, Physical {h.PhysicalCashAmount:N2}, Variance {h.VarianceAmount:N2}"
                });
            }
            else
            {
                if (h.Stage is not (CashHandoverStage.Submitted or CashHandoverStage.CashierReceived))
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new CashHandoverOperationResult(false, $"Handover {h.HandoverNo} in stage '{h.Stage}' cannot be rejected.", 409);
                }

                if (string.IsNullOrWhiteSpace(remarks))
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new CashHandoverOperationResult(false, "Rejection reason is required.", 400);
                }

                h.Stage = CashHandoverStage.Rejected;
                h.RejectedBy = actor;
                h.RejectedAtUtc = now;
                h.RejectionReason = remarks;

                _db.CashHandoverHistories.Add(new CashHandoverHistory
                {
                    TenantId = _tenant.TenantId,
                    CashHandoverId = h.Id,
                    BranchId = h.BranchId,
                    Stage = CashHandoverStage.Rejected,
                    Action = "Rejected",
                    ActorUserName = actor,
                    ActorRole = role,
                    Remarks = remarks,
                    ActionAtUtc = now
                });

                _db.AuditLogs.Add(new AuditLog
                {
                    TenantId = _tenant.TenantId,
                    BranchId = h.BranchId,
                    Module = "Operations & Control",
                    Action = "Cash Handover Rejected",
                    RefId = h.HandoverNo,
                    ActorName = actor,
                    ActorRole = role,
                    Details = $"{h.HandoverNo} rejected by {actor}: {remarks}"
                });
            }

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            var dto = await GetHandoverByIdAsync(h.Id, ct);
            var msg = request.Approve
                ? $"Cash handover {h.HandoverNo} approved by Manager."
                : $"Cash handover {h.HandoverNo} rejected.";
            return new CashHandoverOperationResult(true, msg, 200, dto);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new CashHandoverOperationResult(false, "Concurrent update conflict detected on cash handover.", 409);
        }
    }

    public async Task<CashHandoverOperationResult> ResolveDiscrepancyAsync(
        Guid id, ResolveHandoverDiscrepancyRequest request, CancellationToken ct = default)
    {
        var actor = _tenant.UserName ?? "system";
        var role = _tenant.UserRole ?? AppRoles.Manager;
        if (role is not (AppRoles.Manager or AppRoles.Accountant or AppRoles.Admin))
            return new CashHandoverOperationResult(false, "Only Manager, Accountant, or Admin can resolve cash handover discrepancies.", 403);

        var notes = (request.Notes ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(notes) || notes.Length > 500)
            return new CashHandoverOperationResult(false, "Discrepancy resolution notes are required (max 500 characters).", 400);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            if (_db.Database.IsSqlServer())
            {
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT TOP 1 Id FROM CashHandovers WITH (UPDLOCK, ROWLOCK) WHERE Id = {id} AND TenantId = {_tenant.TenantId}",
                    ct);
            }

            var h = await _db.CashHandovers.FirstOrDefaultAsync(x => x.TenantId == _tenant.TenantId && x.Id == id, ct);
            if (h is null)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, "Cash handover not found.", 404);
            }

            if (!CanAccessBranch(h.BranchId))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, "You are not authorized to resolve discrepancies for another branch.", 403);
            }

            var dateGuard = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(_db, _tenant.TenantId, h.BranchId, h.HandoverDate, ct);
            if (!dateGuard.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, dateGuard.ErrorMessage!, dateGuard.StatusCode);
            }

            if (h.Stage is not (CashHandoverStage.CashierReceived or CashHandoverStage.ManagerApproved))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, "Discrepancy can only be resolved after Cashier receipt.", 400);
            }

            if (h.VarianceAmount == 0m || h.DiscrepancyStatus != DiscrepancyResolutionStatus.PendingReview)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, "This handover has no pending discrepancy to resolve.", 400);
            }

            if (string.Equals(h.SubmittedBy, actor, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(h.OfficerUserName, actor, StringComparison.OrdinalIgnoreCase))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CashHandoverOperationResult(false, "Maker-checker violation: you cannot resolve your own cash handover discrepancy.", 403);
            }

            var now = DateTime.UtcNow;

            if (request.PostAdjustmentVoucher)
            {
                if (h.Stage != CashHandoverStage.ManagerApproved)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new CashHandoverOperationResult(
                        false,
                        "Maker-checker policy: Manager approval of the cash handover is required before posting a discrepancy adjustment voucher.",
                        400);
                }

                var tenantCfg = await _db.Tenants.AsNoTracking()
                    .FirstOrDefaultAsync(t => t.Id == _tenant.TenantId, ct);

                var cashCode = (tenantCfg?.CashGlAccountCode ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(cashCode))
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new CashHandoverOperationResult(
                        false,
                        "Accounting configuration incomplete: Admin must configure the Cash GL Account in Organization Settings before posting adjustments.",
                        400);
                }

                var isExcess = h.VarianceAmount > 0m;
                var configuredOffsetCode = isExcess
                    ? (tenantCfg?.CashExcessGlAccountCode ?? string.Empty).Trim()
                    : (tenantCfg?.CashShortageGlAccountCode ?? string.Empty).Trim();

                if (string.IsNullOrWhiteSpace(configuredOffsetCode))
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new CashHandoverOperationResult(
                        false,
                        $"Accounting configuration incomplete: Admin must configure the {(isExcess ? "Cash Excess Income" : "Cash Shortage Expense")} GL Account in Organization Settings.",
                        400);
                }

                if (!string.IsNullOrWhiteSpace(request.OffsetAccountCode) &&
                    !string.Equals(request.OffsetAccountCode.Trim(), configuredOffsetCode, StringComparison.OrdinalIgnoreCase))
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new CashHandoverOperationResult(
                        false,
                        $"Strict COA policy: arbitrary offset GL code '{request.OffsetAccountCode.Trim()}' is not permitted; configured {(isExcess ? "Cash Excess" : "Cash Shortage")} account is '{configuredOffsetCode}'.",
                        400);
                }

                var cashAcc = await _db.ChartOfAccounts.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.AccountCode == cashCode && c.IsActive, ct);
                var offsetAcc = await _db.ChartOfAccounts.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId && c.AccountCode == configuredOffsetCode && c.IsActive, ct);

                var expectedOffsetCat = isExcess ? AccountCategory.Income : AccountCategory.Expense;
                if (cashAcc is null || cashAcc.Category != AccountCategory.Asset ||
                    offsetAcc is null || offsetAcc.Category != expectedOffsetCat ||
                    cashAcc.Id == offsetAcc.Id)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new CashHandoverOperationResult(
                        false,
                        $"Accounting configuration incomplete: active Asset GL '{cashCode}' and distinct active {expectedOffsetCat} GL '{configuredOffsetCode}' are required.",
                        400);
                }

                var absVar = R2(Math.Abs(h.VarianceAmount));
                var voucherNo = await NextVoucherNoAsync(VoucherType.JV, ct);
                var narration = $"Cash Handover Discrepancy Adjustment ({h.HandoverNo}) - {(isExcess ? "Excess" : "Shortage")}";

                var voucher = new Voucher
                {
                    TenantId = _tenant.TenantId,
                    BranchId = h.BranchId,
                    VoucherNo = voucherNo,
                    VoucherType = VoucherType.JV,
                    PostingDate = h.HandoverDate,
                    Narration = narration,
                    ReferenceNo = h.HandoverNo,
                    TotalDebit = absVar,
                    TotalCredit = absVar,
                    Status = VoucherStatus.Posted,
                    PostedBy = actor,
                    Lines = new List<VoucherLine>
                    {
                        new()
                        {
                            TenantId = _tenant.TenantId,
                            AccountId = isExcess ? cashAcc.Id : offsetAcc.Id,
                            Debit = absVar,
                            Credit = 0m,
                            Memo = narration
                        },
                        new()
                        {
                            TenantId = _tenant.TenantId,
                            AccountId = isExcess ? offsetAcc.Id : cashAcc.Id,
                            Debit = 0m,
                            Credit = absVar,
                            Memo = narration
                        }
                    }
                };

                _db.Vouchers.Add(voucher);
                h.AdjustmentVoucherId = voucher.Id;
                h.DiscrepancyStatus = DiscrepancyResolutionStatus.AdjustedViaVoucher;
            }
            else
            {
                h.DiscrepancyStatus = DiscrepancyResolutionStatus.ResolvedWithoutAdjustment;
            }

            h.DiscrepancyResolutionNotes = notes;

            _db.CashHandoverHistories.Add(new CashHandoverHistory
            {
                TenantId = _tenant.TenantId,
                CashHandoverId = h.Id,
                BranchId = h.BranchId,
                Stage = h.Stage,
                Action = request.PostAdjustmentVoucher ? "Discrepancy Adjusted (JV)" : "Discrepancy Resolved",
                ActorUserName = actor,
                ActorRole = role,
                Remarks = notes,
                ActionAtUtc = now
            });

            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = h.BranchId,
                Module = "Operations & Control",
                Action = "Cash Handover Discrepancy Resolved",
                RefId = h.HandoverNo,
                ActorName = actor,
                ActorRole = role,
                Details = $"{h.HandoverNo}: {h.DiscrepancyStatus} — {notes}"
            });

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            var dto = await GetHandoverByIdAsync(h.Id, ct);
            return new CashHandoverOperationResult(true, $"Discrepancy for {h.HandoverNo} resolved.", 200, dto);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new CashHandoverOperationResult(false, "Concurrent update conflict detected while resolving discrepancy.", 409);
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // DAY-END CLOSE & CONTROLLED REOPENING
    // ═══════════════════════════════════════════════════════════════

    public async Task<DayEndPreviewDto?> GetDayEndPreviewAsync(
        Guid branchId, DateOnly businessDate, CancellationToken ct = default)
    {
        if (!CanAccessBranch(branchId))
            return null;

        var branch = await _db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId && b.Id == branchId, ct);
        if (branch is null)
            return null;

        var existing = await _db.BranchDayEndCloses.AsNoTracking()
            .Include(d => d.Branch)
            .Include(d => d.History)
            .FirstOrDefaultAsync(d => d.TenantId == _tenant.TenantId &&
                                      d.BranchId == branchId &&
                                      d.BusinessDate == businessDate, ct);

        var snap = await ComputeDayEndSnapshotAsync(branch, businessDate, ct);

        return new DayEndPreviewDto(
            branch.Id,
            branch.NameEn,
            businessDate,
            existing?.Status ?? DayEndCloseStatus.Open,
            existing?.CloseVersion ?? 1,
            snap.CashOpeningBalance,
            snap.CashCollectionsTotal,
            snap.CashSavingsDepositsTotal,
            snap.CashDisbursementsTotal,
            snap.CashWithdrawalsTotal,
            snap.CashClosingBalance,
            snap.TotalPostedVouchers,
            snap.TotalDraftVouchers,
            snap.TotalPendingHandovers,
            snap.TotalUnverifiedCollections,
            snap.Checklist.Where(c => c.IsBlocking).All(c => c.Passed),
            snap.Checklist,
            existing is null ? null : MapDayEndDto(existing));
    }

    public async Task<List<BranchDayEndCloseDto>> GetDayEndHistoryListAsync(
        Guid? branchId = null, DateOnly? fromDate = null, DateOnly? toDate = null, CancellationToken ct = default)
    {
        var q = _db.BranchDayEndCloses.AsNoTracking()
            .Include(d => d.Branch)
            .Include(d => d.History)
            .Where(d => d.TenantId == _tenant.TenantId);

        if (IsBranchLocked)
            q = q.Where(d => d.BranchId == _tenant.BranchId!.Value);
        else if (branchId.HasValue)
            q = q.Where(d => d.BranchId == branchId.Value);

        if (fromDate.HasValue)
            q = q.Where(d => d.BusinessDate >= fromDate.Value);
        if (toDate.HasValue)
            q = q.Where(d => d.BusinessDate <= toDate.Value);

        var rows = await q
            .OrderByDescending(d => d.BusinessDate)
            .ThenBy(d => d.Branch!.NameEn)
            .Take(100)
            .ToListAsync(ct);

        return rows.Select(MapDayEndDto).ToList();
    }

    public async Task<BranchDayEndCloseDto?> GetDayEndByIdAsync(Guid id, CancellationToken ct = default)
    {
        var d = await _db.BranchDayEndCloses.AsNoTracking()
            .Include(x => x.Branch)
            .Include(x => x.History)
            .FirstOrDefaultAsync(x => x.TenantId == _tenant.TenantId && x.Id == id, ct);

        if (d is null || !CanAccessBranch(d.BranchId))
            return null;

        return MapDayEndDto(d);
    }

    public async Task<DayEndOperationResult> RequestDayEndCloseAsync(
        RequestDayEndCloseRequest request, CancellationToken ct = default)
    {
        if (request.BranchId == Guid.Empty)
            return new DayEndOperationResult(false, "Branch is required.", 400);

        if (!CanAccessBranch(request.BranchId))
            return new DayEndOperationResult(false, "You are not authorized to initiate Day-End Close for another branch.", 403);

        var role = _tenant.UserRole ?? AppRoles.Cashier;
        if (role is not (AppRoles.Cashier or AppRoles.Accountant or AppRoles.Manager or AppRoles.Admin))
            return new DayEndOperationResult(false, "You do not have permission to initiate Day-End Close.", 403);

        var branch = await _db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.TenantId == _tenant.TenantId && b.Id == request.BranchId, ct);
        if (branch is null || !branch.IsActive)
            return new DayEndOperationResult(false, "Selected branch was not found or is inactive.", 400);

        var remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();
        if (remarks is not null && remarks.Length > 500)
            return new DayEndOperationResult(false, "Remarks cannot exceed 500 characters.", 400);

        var actor = _tenant.UserName ?? "system";
        var now = DateTime.UtcNow;

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            if (!await BusinessDateLockHelper.AcquireLockOnlyAsync(_db, _tenant.TenantId, request.BranchId, request.BusinessDate, ct))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new DayEndOperationResult(false, "Could not acquire business-date lock; please retry.", 409);
            }

            var snap = await ComputeDayEndSnapshotAsync(branch, request.BusinessDate, ct);
            var failedBlocking = snap.Checklist.Where(c => c.IsBlocking && !c.Passed).ToList();
            if (failedBlocking.Count > 0)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                var reasons = string.Join("; ", failedBlocking.Select(f => $"{f.Title}: {f.Details}"));
                return new DayEndOperationResult(false, $"Pre-close checklist failed: {reasons}", 400);
            }

            var entity = await _db.BranchDayEndCloses
                .FirstOrDefaultAsync(d => d.TenantId == _tenant.TenantId &&
                                          d.BranchId == request.BranchId &&
                                          d.BusinessDate == request.BusinessDate, ct);

            if (entity is not null)
            {
                if (entity.Status == DayEndCloseStatus.Closed)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new DayEndOperationResult(false, $"Business date {request.BusinessDate:yyyy-MM-dd} is already closed.", 409);
                }

                if (entity.Status == DayEndCloseStatus.PendingApproval)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new DayEndOperationResult(false, $"Day-End Close for {request.BusinessDate:yyyy-MM-dd} is already pending Manager approval.", 409);
                }
            }
            else
            {
                entity = new BranchDayEndClose
                {
                    TenantId = _tenant.TenantId,
                    BranchId = request.BranchId,
                    BusinessDate = request.BusinessDate,
                    CloseVersion = 1
                };
                _db.BranchDayEndCloses.Add(entity);
            }

            ApplySnapshot(entity, snap);
            entity.Status = DayEndCloseStatus.PendingApproval;
            entity.RequestedBy = actor;
            entity.RequestedAtUtc = now;
            entity.RequestRemarks = remarks;

            _db.BranchDayEndHistories.Add(new BranchDayEndHistory
            {
                TenantId = _tenant.TenantId,
                BranchDayEndClose = entity,
                BranchId = request.BranchId,
                BusinessDate = request.BusinessDate,
                CloseVersion = entity.CloseVersion,
                ResultingStatus = DayEndCloseStatus.PendingApproval,
                Action = "Close Requested",
                ActorUserName = actor,
                ActorRole = role,
                ReasonOrRemarks = remarks ?? "14-point checklist passed; submitted for approval",
                ActionAtUtc = now
            });

            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = request.BranchId,
                Module = "Operations & Control",
                Action = "Day-End Close Requested",
                RefId = $"{branch.ShortCode}-{request.BusinessDate:yyyyMMdd}-v{entity.CloseVersion}",
                ActorName = actor,
                ActorRole = role,
                Details = $"Day-End Close requested for {branch.NameEn} ({request.BusinessDate:yyyy-MM-dd}, v{entity.CloseVersion}). Closing cash: {snap.CashClosingBalance:N2}"
            });

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            var dto = await GetDayEndByIdAsync(entity.Id, ct);
            return new DayEndOperationResult(true, $"Day-End Close for {request.BusinessDate:yyyy-MM-dd} submitted for Manager approval.", 200, dto);
        }
        catch (DbUpdateException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new DayEndOperationResult(false, "Concurrent Day-End Close request conflict detected.", 409);
        }
    }

    public async Task<DayEndOperationResult> ApproveDayEndCloseAsync(
        Guid id, ApproveDayEndCloseRequest request, CancellationToken ct = default)
    {
        var actor = _tenant.UserName ?? "system";
        var role = _tenant.UserRole ?? AppRoles.Manager;
        if (role is not (AppRoles.Manager or AppRoles.Admin))
            return new DayEndOperationResult(false, "Only Manager or Admin can approve or reject Day-End Close.", 403);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var preMeta = await _db.BranchDayEndCloses.AsNoTracking()
                .Where(d => d.TenantId == _tenant.TenantId && d.Id == id)
                .Select(d => new { d.BranchId, d.BusinessDate })
                .FirstOrDefaultAsync(ct);

            if (preMeta is not null &&
                !await BusinessDateLockHelper.AcquireLockOnlyAsync(_db, _tenant.TenantId, preMeta.BranchId, preMeta.BusinessDate, ct))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new DayEndOperationResult(false, "Could not acquire business-date lock; please retry.", 409);
            }

            if (_db.Database.IsSqlServer())
            {
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT TOP 1 Id FROM BranchDayEndCloses WITH (UPDLOCK, ROWLOCK) WHERE Id = {id} AND TenantId = {_tenant.TenantId}",
                    ct);
            }

            var entity = await _db.BranchDayEndCloses
                .Include(d => d.Branch)
                .FirstOrDefaultAsync(d => d.TenantId == _tenant.TenantId && d.Id == id, ct);

            if (entity is null || entity.Branch is null)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new DayEndOperationResult(false, "Day-End Close record not found.", 404);
            }

            if (!CanAccessBranch(entity.BranchId))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new DayEndOperationResult(false, "You are not authorized to approve Day-End Close for another branch.", 403);
            }

            if (entity.Status != DayEndCloseStatus.PendingApproval)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new DayEndOperationResult(false, $"Day-End Close is in status '{entity.Status}' and cannot be approved/rejected.", 409);
            }

            if (string.Equals(entity.RequestedBy, actor, StringComparison.OrdinalIgnoreCase))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new DayEndOperationResult(false, "Maker-checker violation: you cannot approve or reject a Day-End Close you requested.", 403);
            }

            var remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();
            if (remarks is not null && remarks.Length > 500)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new DayEndOperationResult(false, "Remarks cannot exceed 500 characters.", 400);
            }

            var now = DateTime.UtcNow;

            if (request.Approve)
            {
                var snap = await ComputeDayEndSnapshotAsync(entity.Branch, entity.BusinessDate, ct);
                var failedBlocking = snap.Checklist.Where(c => c.IsBlocking && !c.Passed).ToList();
                if (failedBlocking.Count > 0)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    var reasons = string.Join("; ", failedBlocking.Select(f => $"{f.Title}: {f.Details}"));
                    return new DayEndOperationResult(false, $"Pre-close checklist no longer passes: {reasons}", 400);
                }

                ApplySnapshot(entity, snap);
                entity.Status = DayEndCloseStatus.Closed;
                entity.ApprovedBy = actor;
                entity.ApprovedAtUtc = now;
                entity.ApprovalRemarks = remarks;

                _db.BranchDayEndHistories.Add(new BranchDayEndHistory
                {
                    TenantId = _tenant.TenantId,
                    BranchDayEndCloseId = entity.Id,
                    BranchId = entity.BranchId,
                    BusinessDate = entity.BusinessDate,
                    CloseVersion = entity.CloseVersion,
                    ResultingStatus = DayEndCloseStatus.Closed,
                    Action = "Closed (Approved)",
                    ActorUserName = actor,
                    ActorRole = role,
                    ReasonOrRemarks = remarks ?? $"Approved closing cash {snap.CashClosingBalance:N2}",
                    ActionAtUtc = now
                });

                _db.AuditLogs.Add(new AuditLog
                {
                    TenantId = _tenant.TenantId,
                    BranchId = entity.BranchId,
                    Module = "Operations & Control",
                    Action = "Day-End Closed",
                    RefId = $"{entity.Branch.ShortCode}-{entity.BusinessDate:yyyyMMdd}-v{entity.CloseVersion}",
                    ActorName = actor,
                    ActorRole = role,
                    Details = $"Business date {entity.BusinessDate:yyyy-MM-dd} closed (v{entity.CloseVersion}). Closing cash: {snap.CashClosingBalance:N2}"
                });
            }
            else
            {
                if (string.IsNullOrWhiteSpace(remarks))
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new DayEndOperationResult(false, "Rejection reason is required.", 400);
                }

                entity.Status = DayEndCloseStatus.Open;
                entity.ApprovalRemarks = remarks;

                _db.BranchDayEndHistories.Add(new BranchDayEndHistory
                {
                    TenantId = _tenant.TenantId,
                    BranchDayEndCloseId = entity.Id,
                    BranchId = entity.BranchId,
                    BusinessDate = entity.BusinessDate,
                    CloseVersion = entity.CloseVersion,
                    ResultingStatus = DayEndCloseStatus.Open,
                    Action = "Close Rejected",
                    ActorUserName = actor,
                    ActorRole = role,
                    ReasonOrRemarks = remarks,
                    ActionAtUtc = now
                });

                _db.AuditLogs.Add(new AuditLog
                {
                    TenantId = _tenant.TenantId,
                    BranchId = entity.BranchId,
                    Module = "Operations & Control",
                    Action = "Day-End Close Rejected",
                    RefId = $"{entity.Branch.ShortCode}-{entity.BusinessDate:yyyyMMdd}-v{entity.CloseVersion}",
                    ActorName = actor,
                    ActorRole = role,
                    Details = $"Day-End Close request rejected for {entity.BusinessDate:yyyy-MM-dd}: {remarks}"
                });
            }

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            var dto = await GetDayEndByIdAsync(entity.Id, ct);
            var msg = request.Approve
                ? $"Day-End Close approved. Business date {entity.BusinessDate:yyyy-MM-dd} is now CLOSED."
                : $"Day-End Close request rejected and returned to Open.";
            return new DayEndOperationResult(true, msg, 200, dto);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new DayEndOperationResult(false, "Concurrent update conflict detected on Day-End Close.", 409);
        }
    }

    public async Task<DayEndOperationResult> ReopenDayEndCloseAsync(
        Guid id, ReopenDayEndCloseRequest request, CancellationToken ct = default)
    {
        var actor = _tenant.UserName ?? "system";
        var role = _tenant.UserRole ?? AppRoles.Manager;
        if (role is not (AppRoles.Manager or AppRoles.Admin))
            return new DayEndOperationResult(false, "Only Manager or Admin can reopen a closed business date.", 403);

        var reason = (request.Reason ?? string.Empty).Trim();
        if (reason.Length < 5 || reason.Length > 500)
            return new DayEndOperationResult(false, "A detailed reopen reason (5 to 500 characters) is required.", 400);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var preMeta = await _db.BranchDayEndCloses.AsNoTracking()
                .Where(d => d.TenantId == _tenant.TenantId && d.Id == id)
                .Select(d => new { d.BranchId, d.BusinessDate })
                .FirstOrDefaultAsync(ct);

            if (preMeta is not null &&
                !await BusinessDateLockHelper.AcquireLockOnlyAsync(_db, _tenant.TenantId, preMeta.BranchId, preMeta.BusinessDate, ct))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new DayEndOperationResult(false, "Could not acquire business-date lock; please retry.", 409);
            }

            if (_db.Database.IsSqlServer())
            {
                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT TOP 1 Id FROM BranchDayEndCloses WITH (UPDLOCK, ROWLOCK) WHERE Id = {id} AND TenantId = {_tenant.TenantId}",
                    ct);
            }

            var entity = await _db.BranchDayEndCloses
                .Include(d => d.Branch)
                .FirstOrDefaultAsync(d => d.TenantId == _tenant.TenantId && d.Id == id, ct);

            if (entity is null || entity.Branch is null)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new DayEndOperationResult(false, "Day-End Close record not found.", 404);
            }

            if (!CanAccessBranch(entity.BranchId))
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new DayEndOperationResult(false, "You are not authorized to reopen Day-End Close for another branch.", 403);
            }

            if (entity.Status != DayEndCloseStatus.Closed)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new DayEndOperationResult(false, $"Only Closed business dates can be reopened (current: {entity.Status}).", 409);
            }

            var now = DateTime.UtcNow;
            entity.CloseVersion += 1;
            entity.Status = DayEndCloseStatus.Reopened;
            entity.ReopenedBy = actor;
            entity.ReopenedAtUtc = now;
            entity.ReopenReason = reason;

            _db.BranchDayEndHistories.Add(new BranchDayEndHistory
            {
                TenantId = _tenant.TenantId,
                BranchDayEndCloseId = entity.Id,
                BranchId = entity.BranchId,
                BusinessDate = entity.BusinessDate,
                CloseVersion = entity.CloseVersion,
                ResultingStatus = DayEndCloseStatus.Reopened,
                Action = "Reopened",
                ActorUserName = actor,
                ActorRole = role,
                ReasonOrRemarks = reason,
                ActionAtUtc = now
            });

            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = entity.BranchId,
                Module = "Operations & Control",
                Action = "Day-End Reopened",
                RefId = $"{entity.Branch.ShortCode}-{entity.BusinessDate:yyyyMMdd}-v{entity.CloseVersion}",
                ActorName = actor,
                ActorRole = role,
                Details = $"Business date {entity.BusinessDate:yyyy-MM-dd} reopened (now v{entity.CloseVersion}) by {actor}: {reason}"
            });

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            var dto = await GetDayEndByIdAsync(entity.Id, ct);
            return new DayEndOperationResult(true, $"Business date {entity.BusinessDate:yyyy-MM-dd} reopened (version {entity.CloseVersion}).", 200, dto);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new DayEndOperationResult(false, "Concurrent update conflict detected while reopening Day-End Close.", 409);
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // SNAPSHOT & 14-POINT CHECKLIST ENGINE
    // ═══════════════════════════════════════════════════════════════

    private sealed record SnapshotData(
        decimal CashOpeningBalance,
        decimal CashCollectionsTotal,
        decimal CashSavingsDepositsTotal,
        decimal CashDisbursementsTotal,
        decimal CashWithdrawalsTotal,
        decimal CashClosingBalance,
        int TotalPostedVouchers,
        int TotalDraftVouchers,
        int TotalPendingHandovers,
        int TotalUnverifiedCollections,
        List<DayEndChecklistItemDto> Checklist);

    private async Task<SnapshotData> ComputeDayEndSnapshotAsync(
        Branch branch, DateOnly date, CancellationToken ct)
    {
        var branchId = branch.Id;
        var todayUtc = DateOnly.FromDateTime(DateTime.UtcNow);

        var tenantCfg = await _db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == _tenant.TenantId, ct);
        var cashGlCode = (tenantCfg?.CashGlAccountCode ?? string.Empty).Trim();

        ChartOfAccount? cashAcc = null;
        if (!string.IsNullOrWhiteSpace(cashGlCode))
        {
            cashAcc = await _db.ChartOfAccounts.AsNoTracking()
                .FirstOrDefaultAsync(c => c.TenantId == _tenant.TenantId &&
                                          c.AccountCode == cashGlCode &&
                                          c.IsActive &&
                                          c.Category == AccountCategory.Asset, ct);
        }

        decimal cashOpening = 0m;
        decimal cashDayNet = 0m;
        if (cashAcc is not null)
        {
            var priorLines = await _db.VoucherLines.AsNoTracking()
                .Where(l => l.TenantId == _tenant.TenantId &&
                            l.AccountId == cashAcc.Id &&
                            l.Voucher != null &&
                            l.Voucher.BranchId == branchId &&
                            l.Voucher.Status == VoucherStatus.Posted &&
                            l.Voucher.PostingDate < date)
                .Select(l => new { l.Debit, l.Credit })
                .ToListAsync(ct);

            cashOpening = R2(priorLines.Sum(x => x.Debit - x.Credit));

            var dayLines = await _db.VoucherLines.AsNoTracking()
                .Where(l => l.TenantId == _tenant.TenantId &&
                            l.AccountId == cashAcc.Id &&
                            l.Voucher != null &&
                            l.Voucher.BranchId == branchId &&
                            l.Voucher.Status == VoucherStatus.Posted &&
                            l.Voucher.PostingDate == date)
                .Select(l => new { l.Debit, l.Credit })
                .ToListAsync(ct);

            cashDayNet = R2(dayLines.Sum(x => x.Debit - x.Credit));
        }

        var cashClosing = R2(cashOpening + cashDayNet);

        // Full Trial Balance equality across all Posted vouchers in branch up to BusinessDate
        var tbTotals = await _db.VoucherLines.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId &&
                        l.Voucher != null &&
                        l.Voucher.BranchId == branchId &&
                        l.Voucher.Status == VoucherStatus.Posted &&
                        l.Voucher.PostingDate <= date)
            .GroupBy(_ => 1)
            .Select(g => new { Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .FirstOrDefaultAsync(ct);
        var tbDebit = R2(tbTotals?.Dr ?? 0m);
        var tbCredit = R2(tbTotals?.Cr ?? 0m);
        var trialBalanceOk = tbDebit == tbCredit;

        // Cash Book & Subledger-to-GL reconciliation: verify every posted Cash LoanCollection on date has a Posted RV in Vouchers
        var dayPostedCashReceipts = await _db.LoanCollections.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId &&
                        c.BranchId == branchId &&
                        c.CollectionDate == date &&
                        c.Status == CollectionStatus.Posted &&
                        c.PaymentMethod == "Cash")
            .Select(c => c.ReceiptNo)
            .ToListAsync(ct);

        var dayPostedRvRefs = await _db.Vouchers.AsNoTracking()
            .Where(v => v.TenantId == _tenant.TenantId &&
                        v.BranchId == branchId &&
                        v.PostingDate == date &&
                        v.VoucherType == VoucherType.RV &&
                        v.Status == VoucherStatus.Posted &&
                        v.ReferenceNo != null)
            .Select(v => v.ReferenceNo!)
            .ToListAsync(ct);
        var rvRefSet = dayPostedRvRefs.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unvoucheredCashCollections = dayPostedCashReceipts.Count(r => !rvRefSet.Contains(r));
        var cashGlReconciled = cashAcc is not null && unvoucheredCashCollections == 0 && (cashOpening + cashDayNet == cashClosing);

        var cashCollections = R2(await _db.LoanCollections.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId &&
                        c.BranchId == branchId &&
                        c.CollectionDate == date &&
                        c.Status == CollectionStatus.Posted &&
                        c.PaymentMethod == "Cash")
            .SumAsync(c => (decimal?)c.TotalPaid, ct) ?? 0m);

        var cashSavingsDeposits = R2(await _db.SavingsTransactions.AsNoTracking()
            .Where(s => s.TenantId == _tenant.TenantId &&
                        s.BranchId == branchId &&
                        s.TransactionDate == date &&
                        s.Type == SavingsTransactionType.Deposit &&
                        s.PaymentMethod == "Cash")
            .SumAsync(s => (decimal?)s.Amount, ct) ?? 0m);

        var cashDisbursements = R2(await _db.Loans.AsNoTracking()
            .Where(l => l.TenantId == _tenant.TenantId &&
                        l.BranchId == branchId &&
                        l.DisbursedDate == date &&
                        (l.Status == LoanStatus.Active || l.Status == LoanStatus.Closed) &&
                        l.DisbursementMethod == "Cash")
            .SumAsync(l => (decimal?)l.NetDisbursedAmount, ct) ?? 0m);

        var cashWithdrawals = R2(await _db.SavingsTransactions.AsNoTracking()
            .Where(s => s.TenantId == _tenant.TenantId &&
                        s.BranchId == branchId &&
                        s.TransactionDate == date &&
                        s.Type == SavingsTransactionType.Withdrawal &&
                        s.PaymentMethod == "Cash")
            .SumAsync(s => (decimal?)s.Amount, ct) ?? 0m);

        var dayVouchers = await _db.Vouchers.AsNoTracking()
            .Where(v => v.TenantId == _tenant.TenantId && v.BranchId == branchId && v.PostingDate == date)
            .Select(v => new { v.Status, v.TotalDebit, v.TotalCredit })
            .ToListAsync(ct);

        var postedCount = dayVouchers.Count(v => v.Status == VoucherStatus.Posted);
        var draftCount = dayVouchers.Count(v => v.Status == VoucherStatus.Draft);
        var unbalancedCount = dayVouchers.Count(v => v.Status == VoucherStatus.Posted && (v.TotalDebit != v.TotalCredit || v.TotalDebit <= 0m));

        var priorOpenCount = await _db.BranchDayEndCloses.AsNoTracking()
            .CountAsync(d => d.TenantId == _tenant.TenantId &&
                             d.BranchId == branchId &&
                             d.BusinessDate < date &&
                             d.Status != DayEndCloseStatus.Closed, ct);

        var closedPriorDates = await _db.BranchDayEndCloses.AsNoTracking()
            .Where(d => d.TenantId == _tenant.TenantId &&
                        d.BranchId == branchId &&
                        d.BusinessDate < date &&
                        d.Status == DayEndCloseStatus.Closed)
            .Select(d => d.BusinessDate)
            .ToListAsync(ct);
        var closedPriorSet = closedPriorDates.ToHashSet();

        var priorVoucherDates = await _db.Vouchers.AsNoTracking()
            .Where(v => v.TenantId == _tenant.TenantId && v.BranchId == branchId && v.PostingDate < date && v.Status == VoucherStatus.Posted)
            .Select(v => v.PostingDate)
            .Distinct()
            .ToListAsync(ct);
        var priorColDates = await _db.LoanCollections.AsNoTracking()
            .Where(c => c.TenantId == _tenant.TenantId && c.BranchId == branchId && c.CollectionDate < date && c.Status == CollectionStatus.Posted)
            .Select(c => c.CollectionDate)
            .Distinct()
            .ToListAsync(ct);
        var priorSavDates = await _db.SavingsTransactions.AsNoTracking()
            .Where(s => s.TenantId == _tenant.TenantId && s.BranchId == branchId && s.TransactionDate < date)
            .Select(s => s.TransactionDate)
            .Distinct()
            .ToListAsync(ct);

        var missingPriorActiveDays = priorVoucherDates
            .Concat(priorColDates)
            .Concat(priorSavDates)
            .Distinct()
            .Count(d => !closedPriorSet.Contains(d));

        var priorDayOk = priorOpenCount == 0 && missingPriorActiveDays == 0;

        var pendingHandovers = await _db.CashHandovers.AsNoTracking()
            .CountAsync(h => h.TenantId == _tenant.TenantId &&
                             h.BranchId == branchId &&
                             h.HandoverDate == date &&
                             (h.Stage == CashHandoverStage.Submitted || h.Stage == CashHandoverStage.CashierReceived), ct);

        var unresolvedVariances = await _db.CashHandovers.AsNoTracking()
            .CountAsync(h => h.TenantId == _tenant.TenantId &&
                             h.BranchId == branchId &&
                             h.HandoverDate == date &&
                             h.Stage != CashHandoverStage.Rejected &&
                             h.DiscrepancyStatus == DiscrepancyResolutionStatus.PendingReview, ct);

        var unverifiedCollections = await _db.LoanCollections.AsNoTracking()
            .CountAsync(c => c.TenantId == _tenant.TenantId &&
                             c.BranchId == branchId &&
                             c.CollectionDate == date &&
                             c.Status == CollectionStatus.Posted &&
                             !c.CashierVerified, ct);

        var pendingDisbursements = await _db.Loans.AsNoTracking()
            .CountAsync(l => l.TenantId == _tenant.TenantId && l.BranchId == branchId && l.Status == LoanStatus.Approved, ct);

        var pendingWithdrawals = await _db.SavingsWithdrawalRequests.AsNoTracking()
            .CountAsync(w => w.TenantId == _tenant.TenantId &&
                             w.BranchId == branchId &&
                             (w.Status == WithdrawalRequestStatus.Pending || w.Status == WithdrawalRequestStatus.Approved), ct);

        var pendingReschedules = await _db.LoanRescheduleRequests.AsNoTracking()
            .CountAsync(r => r.TenantId == _tenant.TenantId && r.BranchId == branchId && r.Status == LoanLifecycleRequestStatus.Pending, ct);

        var pendingWriteOffs = await _db.LoanWriteOffRequests.AsNoTracking()
            .CountAsync(w => w.TenantId == _tenant.TenantId && w.BranchId == branchId && w.Status == LoanLifecycleRequestStatus.Pending, ct);

        var checklist = new List<DayEndChecklistItemDto>
        {
            new(1, "BRANCH_ACTIVE", "Branch Active Status", branch.IsActive, true,
                branch.IsActive ? $"Branch {branch.NameEn} is active." : "Branch is inactive."),
            new(2, "DATE_NOT_FUTURE", "Business Date Not In Future", date <= todayUtc, true,
                date <= todayUtc ? $"Business date {date:yyyy-MM-dd} is valid." : $"Business date {date:yyyy-MM-dd} cannot be in the future."),
            new(3, "NO_PRIOR_OPEN_DAY", "Prior Active Business Dates Closed", priorDayOk, true,
                priorDayOk ? "All prior active business dates are closed." : $"{priorOpenCount} open Day-End record(s) and {missingPriorActiveDays} unclosed prior active date(s)."),
            new(4, "NO_DRAFT_VOUCHERS", "Zero Draft Vouchers For Date", draftCount == 0, true,
                draftCount == 0 ? "No unposted Draft vouchers." : $"{draftCount} Draft voucher(s) must be posted or deleted."),
            new(5, "ALL_VOUCHERS_BALANCED", "All Posted Vouchers Balanced", unbalancedCount == 0, true,
                unbalancedCount == 0 ? $"All {postedCount} posted voucher(s) balance." : $"{unbalancedCount} unbalanced posted voucher(s) detected."),
            new(6, "NO_PENDING_HANDOVERS", "All Cash Handovers Approved", pendingHandovers == 0, true,
                pendingHandovers == 0 ? "No pending cash handovers." : $"{pendingHandovers} cash handover(s) awaiting Cashier/Manager approval."),
            new(7, "NO_UNRESOLVED_VARIANCES", "No Unresolved Handover Variances", unresolvedVariances == 0, true,
                unresolvedVariances == 0 ? "No unresolved handover variances." : $"{unresolvedVariances} handover variance(s) pending resolution."),
            new(8, "COLLECTIONS_CASHIER_VERIFIED", "All Loan Collections Verified", unverifiedCollections == 0, true,
                unverifiedCollections == 0 ? "All posted loan collections verified." : $"{unverifiedCollections} posted loan collection(s) awaiting cashier verification."),
            new(9, "PENDING_LOAN_DISBURSEMENTS", "Approved Loans Awaiting Disbursement", true, false,
                $"{pendingDisbursements} approved loan(s) pending disbursement (advisory)."),
            new(10, "PENDING_WITHDRAWAL_REQUESTS", "Pending Savings Withdrawal Requests", true, false,
                $"{pendingWithdrawals} savings withdrawal request(s) pending/approved (advisory)."),
            new(11, "PENDING_RESCHEDULE_REQUESTS", "Pending Loan Reschedule Requests", true, false,
                $"{pendingReschedules} loan reschedule request(s) pending review (advisory)."),
            new(12, "PENDING_WRITEOFF_REQUESTS", "Pending Loan Write-Off Requests", true, false,
                $"{pendingWriteOffs} loan write-off request(s) pending review (advisory)."),
            new(13, "CASH_COA_ACTIVE", "Configured Cash GL Account Active", cashAcc is not null, true,
                cashAcc is not null ? $"Configured Cash GL '{cashGlCode}' ({cashAcc.NameEn}) is active." : "Admin must configure an active Asset Cash GL Account in Organization Settings."),
            new(14, "CASH_BALANCE_NON_NEGATIVE", "Non-Negative Closing Cash Balance", cashClosing >= 0m, true,
                cashClosing >= 0m ? $"Closing GL cash balance: {cashClosing:N2}." : $"Negative closing cash balance ({cashClosing:N2}) must be reconciled."),
            new(15, "TRIAL_BALANCE_BALANCED", "Full Branch Trial Balance Equality", trialBalanceOk, true,
                trialBalanceOk ? $"Cumulative Trial Balance balanced (Dr {tbDebit:N2} = Cr {tbCredit:N2})." : $"Trial Balance out of balance (Dr {tbDebit:N2} vs Cr {tbCredit:N2})."),
            new(16, "CASH_GL_RECONCILED", "Cash Subledger & GL Reconciliation", cashGlReconciled, true,
                cashGlReconciled ? $"All {dayPostedCashReceipts.Count} cash collection(s) reconcile to GL '{cashGlCode}'." : $"{unvoucheredCashCollections} cash collection(s) missing posted RV or Cash GL '{cashGlCode}' unconfigured."),
            new(17, "BANK_RECON_STATUS", "Bank Statement Reconciliation Status", true, false,
                "Automated bank statement import is not enabled in Phase 1; verify bank balances manually if bank transactions occurred.")
        };

        return new SnapshotData(
            cashOpening,
            cashCollections,
            cashSavingsDeposits,
            cashDisbursements,
            cashWithdrawals,
            cashClosing,
            postedCount,
            draftCount,
            pendingHandovers,
            unverifiedCollections,
            checklist);
    }

    private static void ApplySnapshot(BranchDayEndClose entity, SnapshotData snap)
    {
        entity.CashOpeningBalance = snap.CashOpeningBalance;
        entity.CashCollectionsTotal = snap.CashCollectionsTotal;
        entity.CashSavingsDepositsTotal = snap.CashSavingsDepositsTotal;
        entity.CashDisbursementsTotal = snap.CashDisbursementsTotal;
        entity.CashWithdrawalsTotal = snap.CashWithdrawalsTotal;
        entity.CashClosingBalance = snap.CashClosingBalance;
        entity.TotalPostedVouchers = snap.TotalPostedVouchers;
        entity.TotalDraftVouchers = snap.TotalDraftVouchers;
        entity.TotalPendingHandovers = snap.TotalPendingHandovers;
        entity.TotalUnverifiedCollections = snap.TotalUnverifiedCollections;
        entity.ChecklistJson = JsonSerializer.Serialize(snap.Checklist);
    }

    // ═══════════════════════════════════════════════════════════════
    // HELPERS & MAPPERS
    // ═══════════════════════════════════════════════════════════════

    private async Task<string> NextHandoverNoAsync(CancellationToken ct)
    {
        var year = DateTime.UtcNow.Year;
        var prefix = $"HND-{year}-";
        var existing = await _db.CashHandovers.AsNoTracking()
            .Where(h => h.TenantId == _tenant.TenantId && h.HandoverNo.StartsWith(prefix))
            .Select(h => h.HandoverNo)
            .ToListAsync(ct);

        int maxSeq = 0;
        foreach (var code in existing)
        {
            if (int.TryParse(code[prefix.Length..], out var seq) && seq > maxSeq)
                maxSeq = seq;
        }

        return $"{prefix}{(maxSeq + 1):D4}";
    }

    private async Task<string> NextVoucherNoAsync(VoucherType type, CancellationToken ct)
    {
        var year = DateTime.UtcNow.Year;
        var prefix = $"{type}-{year}-";
        var existing = await _db.Vouchers.AsNoTracking()
            .Where(v => v.TenantId == _tenant.TenantId && v.VoucherNo.StartsWith(prefix))
            .Select(v => v.VoucherNo)
            .ToListAsync(ct);

        int maxSeq = 0;
        foreach (var code in existing)
        {
            if (int.TryParse(code[prefix.Length..], out var seq) && seq > maxSeq)
                maxSeq = seq;
        }

        return $"{prefix}{(maxSeq + 1):D4}";
    }

    private static CashHandoverDto MapHandoverDto(CashHandover h) => new(
        h.Id,
        h.BranchId,
        h.Branch?.NameEn ?? string.Empty,
        h.HandoverNo,
        h.HandoverDate,
        h.OfficerUserName,
        h.OfficerDisplayName,
        h.CashCollectionsTotal,
        h.CashSavingsDepositsTotal,
        h.ExpectedCashAmount,
        h.PhysicalCashAmount,
        h.VarianceAmount,
        h.Stage,
        h.DiscrepancyStatus,
        h.SubmittedBy,
        h.SubmittedAtUtc,
        h.SubmissionRemarks,
        h.CashierUserName,
        h.CashierReceivedAtUtc,
        h.CashierRemarks,
        h.ManagerUserName,
        h.ManagerApprovedAtUtc,
        h.ManagerRemarks,
        h.RejectedBy,
        h.RejectedAtUtc,
        h.RejectionReason,
        h.DiscrepancyResolutionNotes,
        h.AdjustmentVoucherId,
        h.History
            .OrderBy(x => x.ActionAtUtc)
            .Select(x => new CashHandoverHistoryDto(
                x.Id, x.Stage, x.Action, x.ActorUserName, x.ActorRole, x.Remarks, x.ActionAtUtc))
            .ToList());

    private static BranchDayEndCloseDto MapDayEndDto(BranchDayEndClose d)
    {
        var checklist = new List<DayEndChecklistItemDto>();
        if (!string.IsNullOrWhiteSpace(d.ChecklistJson))
        {
            try
            {
                checklist = JsonSerializer.Deserialize<List<DayEndChecklistItemDto>>(d.ChecklistJson)
                    ?? new List<DayEndChecklistItemDto>();
            }
            catch
            {
                checklist = new List<DayEndChecklistItemDto>();
            }
        }

        return new BranchDayEndCloseDto(
            d.Id,
            d.BranchId,
            d.Branch?.NameEn ?? string.Empty,
            d.BusinessDate,
            d.Status,
            d.CloseVersion,
            d.CashOpeningBalance,
            d.CashCollectionsTotal,
            d.CashSavingsDepositsTotal,
            d.CashDisbursementsTotal,
            d.CashWithdrawalsTotal,
            d.CashClosingBalance,
            d.TotalPostedVouchers,
            d.TotalDraftVouchers,
            d.TotalPendingHandovers,
            d.TotalUnverifiedCollections,
            d.RequestedBy,
            d.RequestedAtUtc,
            d.RequestRemarks,
            d.ApprovedBy,
            d.ApprovedAtUtc,
            d.ApprovalRemarks,
            d.ReopenedBy,
            d.ReopenedAtUtc,
            d.ReopenReason,
            checklist,
            d.History
                .OrderBy(x => x.ActionAtUtc)
                .Select(x => new BranchDayEndHistoryDto(
                    x.Id, x.CloseVersion, x.ResultingStatus, x.Action, x.ActorUserName, x.ActorRole, x.ReasonOrRemarks, x.ActionAtUtc))
                .ToList());
    }
}
