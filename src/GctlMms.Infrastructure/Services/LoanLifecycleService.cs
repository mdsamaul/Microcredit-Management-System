using System.Data;
using System.Text.Json;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Domain.Services;
using GctlMms.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public sealed class LoanLifecycleService : ILoanLifecycleService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILoanApplicationService _applicationService;

    public LoanLifecycleService(
        AppDbContext db,
        ITenantContext tenant,
        ILoanApplicationService? applicationService = null)
    {
        _db = db;
        _tenant = tenant;
        _applicationService = applicationService ?? new LoanApplicationService(db, tenant);
    }

    private bool IsHeadOfficeRole =>
        _tenant.UserRole is AppRoles.Admin or AppRoles.Accountant;

    private bool IsBranchLocked =>
        !IsHeadOfficeRole && _tenant.BranchId.HasValue && _tenant.BranchId.Value != Guid.Empty;

    private bool CanAccessBranch(Guid branchId) =>
        !IsBranchLocked || _tenant.BranchId == branchId;

    private static decimal R2(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private bool IsSameUser(string? creatorUserId, string? creatorUserName)
    {
        if (!string.IsNullOrWhiteSpace(creatorUserId) && !string.IsNullOrWhiteSpace(_tenant.UserId))
            return string.Equals(creatorUserId.Trim(), _tenant.UserId.Trim(), StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(creatorUserName) && !string.IsNullOrWhiteSpace(_tenant.UserName))
            return string.Equals(creatorUserName.Trim(), _tenant.UserName.Trim(), StringComparison.OrdinalIgnoreCase);

        return true; // fail-closed if actor identity is ambiguous
    }

    public async Task<List<LoanLifecycleLoanSummaryDto>> SearchEligibleLoansAsync(
        string? search = null,
        Guid? branchId = null,
        CancellationToken ct = default)
    {
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var q = _db.Loans.AsNoTracking()
            .Include(l => l.Branch)
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active);

        if (effectiveBranchId.HasValue)
            q = q.Where(l => l.BranchId == effectiveBranchId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(l =>
                l.LoanCode.Contains(s) ||
                (l.Member != null && (
                    l.Member.MemberCode.Contains(s) ||
                    l.Member.FullName.Contains(s) ||
                    (l.Member.FullNameBn != null && l.Member.FullNameBn.Contains(s)) ||
                    l.Member.NidNumber.Contains(s))));
        }

        var loans = await q.OrderBy(l => l.LoanCode).Take(100).ToListAsync(ct);
        return loans.Select(l => MapLoanSummary(l, today)).ToList();
    }

    public async Task<LoanLifecycleLoanSummaryDto?> GetLoanSummaryAsync(Guid loanId, CancellationToken ct = default)
    {
        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Branch)
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == loanId, ct);

        if (loan is null || !CanAccessBranch(loan.BranchId))
            return null;

        return MapLoanSummary(loan, DateOnly.FromDateTime(DateTime.UtcNow));
    }

    public async Task<ReschedulePreviewResult> PreviewRescheduleAsync(
        ReschedulePreviewRequest request,
        CancellationToken ct = default)
    {
        if (request.ProposedFrequency is not (InstallmentFrequency.Weekly or InstallmentFrequency.Monthly))
            return new ReschedulePreviewResult(false, "Rescheduling supports Weekly and Monthly frequencies only.", 400);

        if (request.ProposedInstallmentCount < 1 || request.ProposedInstallmentCount > 120)
            return new ReschedulePreviewResult(false, "Proposed installment count must be between 1 and 120.", 400);

        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Branch)
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == request.LoanId, ct);

        if (loan is null)
            return new ReschedulePreviewResult(false, "Loan not found.", 404);

        if (!CanAccessBranch(loan.BranchId))
            return new ReschedulePreviewResult(false, "You are not authorized to access loans in another branch.", 403);

        if (loan.Status != LoanStatus.Active)
            return new ReschedulePreviewResult(false, "Only Active loans can be rescheduled.", 400);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var summary = MapLoanSummary(loan, today);
        if (summary.OutstandingPrincipal <= 0m)
            return new ReschedulePreviewResult(false, "Loan has no outstanding principal to reschedule.", 400);

        var sched = LoanScheduleCalculator.Generate(
            summary.OutstandingPrincipal,
            loan.AnnualInterestRate,
            request.ProposedInstallmentCount,
            loan.InterestMethod,
            loan.RepaymentMethod,
            request.ProposedFrequency,
            request.ProposedFirstInstallmentDate.AddDays(Math.Max(0, loan.GracePeriodDays)),
            loan.HolidayRule,
            loan.MonthEndRule);

        var proposedRows = sched.Rows.Select(g => new LoanLifecycleScheduleRowDto(
            g.InstallmentNo,
            g.DueDate,
            g.OpeningBalance,
            g.PrincipalDue,
            g.InterestDue,
            g.TotalDue,
            g.ClosingBalance,
            0m,
            0m,
            0m,
            ScheduleItemStatus.Due.ToString())).ToList();

        var pTotal = R2(proposedRows.Sum(r => r.PrincipalDue));
        var iTotal = R2(proposedRows.Sum(r => r.InterestDue));
        return new ReschedulePreviewResult(
            true,
            null,
            200,
            summary,
            proposedRows,
            pTotal,
            iTotal,
            R2(pTotal + iTotal));
    }

    public async Task<List<RescheduleRequestDto>> GetRescheduleRequestsAsync(Guid? branchId = null, CancellationToken ct = default)
    {
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;
        var q = _db.LoanRescheduleRequests.AsNoTracking()
            .Include(r => r.Branch)
            .Include(r => r.Loan)
            .Include(r => r.Member)
            .AsQueryable();

        if (effectiveBranchId.HasValue)
            q = q.Where(r => r.BranchId == effectiveBranchId.Value);

        var items = await q.OrderByDescending(r => r.RequestedAtUtc).Take(200).ToListAsync(ct);
        return items.Select(r => new RescheduleRequestDto(
            r.Id,
            r.RequestCode,
            r.LoanId,
            r.Loan?.LoanCode ?? string.Empty,
            r.Member?.MemberCode ?? string.Empty,
            r.Member?.FullName ?? string.Empty,
            r.Branch?.NameEn ?? string.Empty,
            r.PreviousFrequency.ToString(),
            r.PreviousInstallmentCount,
            r.PreviousOutstandingPrincipal,
            r.PreviousOutstandingInterest,
            r.ProposedFrequency.ToString(),
            r.ProposedInstallmentCount,
            r.ProposedFirstInstallmentDate,
            r.ProposedPrincipalTotal,
            r.ProposedInterestTotal,
            r.Reason,
            r.Status.ToString(),
            r.RequestedByName,
            r.RequestedAtUtc,
            r.ReviewedByName,
            r.ReviewedAtUtc,
            r.ReviewRemarks,
            DeserializeSchedule(r.ProposedScheduleJson))).ToList();
    }

    public async Task<RescheduleOperationResult> SubmitRescheduleAsync(
        SubmitRescheduleRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            return new RescheduleOperationResult(false, "Rescheduling reason is required.", 400);

        if (request.ProposedFrequency is not (InstallmentFrequency.Weekly or InstallmentFrequency.Monthly))
            return new RescheduleOperationResult(false, "Rescheduling supports Weekly and Monthly frequencies only.", 400);

        if (request.ProposedInstallmentCount < 1 || request.ProposedInstallmentCount > 120)
            return new RescheduleOperationResult(false, "Proposed installment count must be between 1 and 120.", 400);

        var loan = await _db.Loans
            .Include(l => l.Branch)
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == request.LoanId, ct);

        if (loan is null)
            return new RescheduleOperationResult(false, "Loan not found.", 404);

        if (!CanAccessBranch(loan.BranchId))
            return new RescheduleOperationResult(false, "You are not authorized to reschedule loans in another branch.", 403);

        if (loan.Status != LoanStatus.Active)
            return new RescheduleOperationResult(false, "Only Active loans can be rescheduled.", 400);

        if (loan.Branch is not { IsActive: true })
            return new RescheduleOperationResult(false, "Loan branch is inactive.", 400);

        if (await HasConflictingPendingRequestAsync(loan.Id, ct))
            return new RescheduleOperationResult(false, "A pending rescheduling or write-off request already exists for this loan.", 409);

        var unpaid = GetUnpaidItems(loan);
        var outPrincipal = R2(unpaid.Sum(s => Math.Max(0m, s.PrincipalDue - s.PrincipalPaid)));
        var outInterest = R2(unpaid.Sum(s => Math.Max(0m, s.InterestDue - s.InterestPaid)));
        if (outPrincipal <= 0m)
            return new RescheduleOperationResult(false, "Loan has no outstanding principal to reschedule.", 400);

        var sched = LoanScheduleCalculator.Generate(
            outPrincipal,
            loan.AnnualInterestRate,
            request.ProposedInstallmentCount,
            loan.InterestMethod,
            loan.RepaymentMethod,
            request.ProposedFrequency,
            request.ProposedFirstInstallmentDate.AddDays(Math.Max(0, loan.GracePeriodDays)),
            loan.HolidayRule,
            loan.MonthEndRule);

        var proposedPrincipal = R2(sched.Rows.Sum(g => g.PrincipalDue));
        if (Math.Abs(proposedPrincipal - outPrincipal) > 0.01m)
            return new RescheduleOperationResult(false, "Proposed schedule principal does not match outstanding principal.", 400);

        var proposedInterest = R2(sched.Rows.Sum(g => g.InterestDue));
        var proposedDtos = sched.Rows.Select(g => new LoanLifecycleScheduleRowDto(
            g.InstallmentNo,
            g.DueDate,
            g.OpeningBalance,
            g.PrincipalDue,
            g.InterestDue,
            g.TotalDue,
            g.ClosingBalance,
            0m,
            0m,
            0m,
            ScheduleItemStatus.Due.ToString())).ToList();

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var code = await NextCodeAsync("RS", _db.LoanRescheduleRequests.Select(x => x.RequestCode), ct, 0);
            var entity = new LoanRescheduleRequest
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                LoanId = loan.Id,
                MemberId = loan.MemberId,
                RequestCode = code,
                Reason = request.Reason.Trim(),
                PreviousFrequency = loan.Frequency,
                PreviousInstallmentCount = loan.InstallmentCount,
                PreviousOutstandingPrincipal = outPrincipal,
                PreviousOutstandingInterest = outInterest,
                ProposedFrequency = request.ProposedFrequency,
                ProposedInstallmentCount = request.ProposedInstallmentCount,
                ProposedFirstInstallmentDate = request.ProposedFirstInstallmentDate,
                ProposedPrincipalTotal = proposedPrincipal,
                ProposedInterestTotal = proposedInterest,
                ProposedScheduleJson = JsonSerializer.Serialize(proposedDtos),
                Status = LoanLifecycleRequestStatus.Pending,
                RequestedByUserId = _tenant.UserId,
                RequestedByName = _tenant.UserName ?? "system",
                RequestedAtUtc = DateTime.UtcNow
            };

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                Module = "Loan Management",
                Action = "Submitted Loan Reschedule Request",
                RefId = code,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
                Details = $"Requested rescheduling of {loan.LoanCode} ({outPrincipal:N2}) to {request.ProposedFrequency} x {request.ProposedInstallmentCount}: {entity.Reason}"
            };

            _db.LoanRescheduleRequests.Add(entity);
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("RescheduleSubmitSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("RescheduleSubmitSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsPendingLoanConflict(ex, "IX_LoanRescheduleRequests_TenantId_LoanId_Pending"))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("RescheduleSubmitSave", ct);
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new RescheduleOperationResult(false, "A pending rescheduling request already exists for this loan.", 409);
                }
                catch (DbUpdateException ex) when (IsUniqueCodeConflict(ex, "RequestCode"))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("RescheduleSubmitSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new RescheduleOperationResult(false, "Unable to allocate unique reschedule request code. Please retry.", 409);
                    }
                    code = await NextCodeAsync("RS", _db.LoanRescheduleRequests.Select(x => x.RequestCode), ct, attempt + 1);
                    entity.RequestCode = code;
                    audit.RefId = code;
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);
            return new RescheduleOperationResult(true, null, 200, entity.Id, entity.RequestCode, entity.Status.ToString());
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new RescheduleOperationResult(false, "Concurrent rescheduling conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<RescheduleOperationResult> ReviewRescheduleAsync(
        Guid requestId,
        ReviewLifecycleRequest request,
        CancellationToken ct = default)
    {
        var req = await _db.LoanRescheduleRequests.FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (req is null)
            return new RescheduleOperationResult(false, "Reschedule request not found.", 404);

        if (!CanAccessBranch(req.BranchId))
            return new RescheduleOperationResult(false, "You are not authorized to review requests in another branch.", 403);

        if (req.Status != LoanLifecycleRequestStatus.Pending)
            return new RescheduleOperationResult(false, $"Reschedule request is already {req.Status}.", 409);

        if (IsSameUser(req.RequestedByUserId, req.RequestedByName))
            return new RescheduleOperationResult(false, "Maker-checker violation: requester cannot approve or reject their own rescheduling request.", 403);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var actor = _tenant.UserName ?? "system";
            var role = _tenant.UserRole ?? AppRoles.Manager;

            if (!request.Approve)
            {
                req.Status = LoanLifecycleRequestStatus.Rejected;
                req.ReviewedByUserId = _tenant.UserId;
                req.ReviewedByName = actor;
                req.ReviewedAtUtc = DateTime.UtcNow;
                req.ReviewRemarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();

                _db.AuditLogs.Add(new AuditLog
                {
                    TenantId = _tenant.TenantId,
                    BranchId = req.BranchId,
                    Module = "Loan Management",
                    Action = "Rejected Loan Reschedule Request",
                    RefId = req.RequestCode,
                    ActorName = actor,
                    ActorRole = role,
                    Details = $"Rejected rescheduling {req.RequestCode}: {req.ReviewRemarks ?? "No remarks"}"
                });

                await _db.SaveChangesAsync(ct);
                if (tx is not null) await tx.CommitAsync(ct);
                return new RescheduleOperationResult(true, null, 200, req.Id, req.RequestCode, req.Status.ToString());
            }

            var loan = await _db.Loans
                .Include(l => l.ScheduleItems)
                .FirstOrDefaultAsync(l => l.Id == req.LoanId, ct);
            if (loan is null || loan.Status != LoanStatus.Active)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new RescheduleOperationResult(false, "Only Active loans can be rescheduled.", 400);
            }

            var hasPendingWriteOff = await _db.LoanWriteOffRequests.AsNoTracking()
                .AnyAsync(w => w.LoanId == loan.Id && w.Status == LoanLifecycleRequestStatus.Pending, ct);
            if (hasPendingWriteOff)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new RescheduleOperationResult(false, "Cannot approve rescheduling while a pending write-off request exists.", 409);
            }

            var unpaid = GetUnpaidItems(loan);
            var currentOutPrincipal = R2(unpaid.Sum(s => Math.Max(0m, s.PrincipalDue - s.PrincipalPaid)));
            if (currentOutPrincipal <= 0m)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new RescheduleOperationResult(false, "Loan has no outstanding principal to reschedule.", 400);
            }

            var sched = LoanScheduleCalculator.Generate(
                currentOutPrincipal,
                loan.AnnualInterestRate,
                req.ProposedInstallmentCount,
                loan.InterestMethod,
                loan.RepaymentMethod,
                req.ProposedFrequency,
                req.ProposedFirstInstallmentDate.AddDays(Math.Max(0, loan.GracePeriodDays)),
                loan.HolidayRule,
                loan.MonthEndRule);

            // Preserve all historical installments that have any recorded payment (Paid, Partial, Advance).
            // Only untouched unpaid schedule rows (TotalPaid == 0) are replaced.
            var untouchedUnpaid = loan.ScheduleItems.Where(s => s.TotalPaid <= 0m).ToList();
            var preservedItems = loan.ScheduleItems.Where(s => s.TotalPaid > 0m).ToList();

            foreach (var p in preservedItems.Where(s => s.Status == ScheduleItemStatus.Partial))
            {
                // Cap partial item's due amounts to what was already paid so remaining principal is cleanly carried into the new schedule without double-counting.
                p.PrincipalDue = p.PrincipalPaid;
                p.InterestDue = p.InterestPaid;
                p.TotalDue = p.TotalPaid;
                p.Status = ScheduleItemStatus.Paid;
            }

            if (untouchedUnpaid.Count > 0)
                _db.LoanScheduleItems.RemoveRange(untouchedUnpaid);

            var nextInstNo = preservedItems.Count > 0 ? preservedItems.Max(s => s.InstallmentNo) + 1 : 1;
            var newRows = sched.Rows.Select((g, idx) => new LoanScheduleItem
            {
                TenantId = _tenant.TenantId,
                LoanId = loan.Id,
                InstallmentNo = nextInstNo + idx,
                DueDate = g.DueDate,
                OpeningBalance = g.OpeningBalance,
                PrincipalDue = g.PrincipalDue,
                InterestDue = g.InterestDue,
                TotalDue = g.TotalDue,
                ClosingBalance = g.ClosingBalance,
                Status = ScheduleItemStatus.Due
            }).ToList();

            _db.LoanScheduleItems.AddRange(newRows);

            loan.Frequency = req.ProposedFrequency;
            loan.InstallmentCount = preservedItems.Count + newRows.Count;
            loan.FirstInstallmentDate = req.ProposedFirstInstallmentDate;

            req.Status = LoanLifecycleRequestStatus.Approved;
            req.ReviewedByUserId = _tenant.UserId;
            req.ReviewedByName = actor;
            req.ReviewedAtUtc = DateTime.UtcNow;
            req.ReviewRemarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();
            req.ProposedPrincipalTotal = R2(sched.Rows.Sum(g => g.PrincipalDue));
            req.ProposedInterestTotal = R2(sched.Rows.Sum(g => g.InterestDue));

            _db.LoanApprovalHistories.Add(new LoanApprovalHistory
            {
                TenantId = _tenant.TenantId,
                LoanId = loan.Id,
                Stage = "Rescheduled",
                ActorName = actor,
                ActorRole = role,
                Amount = currentOutPrincipal,
                Remarks = $"Approved {req.RequestCode}: {req.ProposedFrequency} x {req.ProposedInstallmentCount} from {req.ProposedFirstInstallmentDate:yyyy-MM-dd}"
            });

            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = req.BranchId,
                Module = "Loan Management",
                Action = "Approved Loan Reschedule Request",
                RefId = req.RequestCode,
                ActorName = actor,
                ActorRole = role,
                Details = $"Rescheduled {loan.LoanCode} ({currentOutPrincipal:N2}) to {req.ProposedFrequency} x {req.ProposedInstallmentCount}"
            });

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            return new RescheduleOperationResult(true, null, 200, req.Id, req.RequestCode, req.Status.ToString());
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new RescheduleOperationResult(false, "Concurrent modification detected while reviewing reschedule request. Please refresh.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new RescheduleOperationResult(false, "Concurrent rescheduling conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<List<WriteOffRequestDto>> GetWriteOffRequestsAsync(Guid? branchId = null, CancellationToken ct = default)
    {
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;
        var q = _db.LoanWriteOffRequests.AsNoTracking()
            .Include(w => w.Branch)
            .Include(w => w.Loan)
            .Include(w => w.Member)
            .AsQueryable();

        if (effectiveBranchId.HasValue)
            q = q.Where(w => w.BranchId == effectiveBranchId.Value);

        var items = await q.OrderByDescending(w => w.RequestedAtUtc).Take(200).ToListAsync(ct);
        return items.Select(w => new WriteOffRequestDto(
            w.Id,
            w.RequestCode,
            w.LoanId,
            w.Loan?.LoanCode ?? string.Empty,
            w.Member?.MemberCode ?? string.Empty,
            w.Member?.FullName ?? string.Empty,
            w.Branch?.NameEn ?? string.Empty,
            w.OutstandingPrincipal,
            w.OutstandingInterest,
            w.OverduePenalty,
            w.TotalOutstanding,
            w.Reason,
            w.Remarks,
            w.WriteOffDate,
            w.Status.ToString(),
            w.RequestedByName,
            w.RequestedAtUtc,
            w.ApprovedByName,
            w.ApprovedAtUtc,
            w.ApprovalRemarks,
            w.VoucherNo)).ToList();
    }

    public async Task<WriteOffOperationResult> SubmitWriteOffAsync(
        SubmitWriteOffRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            return new WriteOffOperationResult(false, "Write-off reason is required.", 400);

        if (request.OverduePenalty < 0m)
            return new WriteOffOperationResult(false, "Overdue penalty cannot be negative.", 400);

        var loan = await _db.Loans
            .Include(l => l.Branch)
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == request.LoanId, ct);

        if (loan is null)
            return new WriteOffOperationResult(false, "Loan not found.", 404);

        if (!CanAccessBranch(loan.BranchId))
            return new WriteOffOperationResult(false, "You are not authorized to request write-off for another branch.", 403);

        if (loan.Status != LoanStatus.Active)
            return new WriteOffOperationResult(false, "Only Active loans are eligible for write-off.", 400);

        if (loan.Branch is not { IsActive: true })
            return new WriteOffOperationResult(false, "Loan branch is inactive.", 400);

        if (await HasConflictingPendingRequestAsync(loan.Id, ct))
            return new WriteOffOperationResult(false, "A pending write-off or rescheduling request already exists for this loan.", 409);

        var unpaid = GetUnpaidItems(loan);
        var outPrincipal = R2(unpaid.Sum(s => Math.Max(0m, s.PrincipalDue - s.PrincipalPaid)));
        var outInterest = R2(unpaid.Sum(s => Math.Max(0m, s.InterestDue - s.InterestPaid)));
        var penalty = R2(request.OverduePenalty);
        var totalOut = R2(outPrincipal + outInterest + penalty);

        if (outPrincipal <= 0m)
            return new WriteOffOperationResult(false, "Loan has no outstanding principal to write off.", 400);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var code = await NextCodeAsync("WO", _db.LoanWriteOffRequests.Select(x => x.RequestCode), ct, 0);
            var woDate = request.WriteOffDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var entity = new LoanWriteOffRequest
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                LoanId = loan.Id,
                MemberId = loan.MemberId,
                RequestCode = code,
                OutstandingPrincipal = outPrincipal,
                OutstandingInterest = outInterest,
                OverduePenalty = penalty,
                TotalOutstanding = totalOut,
                Reason = request.Reason.Trim(),
                Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim(),
                WriteOffDate = woDate,
                Status = LoanLifecycleRequestStatus.Pending,
                RequestedByUserId = _tenant.UserId,
                RequestedByName = _tenant.UserName ?? "system",
                RequestedAtUtc = DateTime.UtcNow
            };

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                Module = "Loan Management",
                Action = "Submitted Loan Write-off Request",
                RefId = code,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
                Details = $"Requested write-off of {loan.LoanCode} (Principal: {outPrincipal:N2}, Total: {totalOut:N2}): {entity.Reason}"
            };

            _db.LoanWriteOffRequests.Add(entity);
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("WriteOffSubmitSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("WriteOffSubmitSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsPendingLoanConflict(ex, "IX_LoanWriteOffRequests_TenantId_LoanId_Pending"))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("WriteOffSubmitSave", ct);
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new WriteOffOperationResult(false, "A pending write-off request already exists for this loan.", 409);
                }
                catch (DbUpdateException ex) when (IsUniqueCodeConflict(ex, "RequestCode"))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("WriteOffSubmitSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new WriteOffOperationResult(false, "Unable to allocate unique write-off request code. Please retry.", 409);
                    }
                    code = await NextCodeAsync("WO", _db.LoanWriteOffRequests.Select(x => x.RequestCode), ct, attempt + 1);
                    entity.RequestCode = code;
                    audit.RefId = code;
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);
            return new WriteOffOperationResult(true, null, 200, entity.Id, entity.RequestCode, entity.Status.ToString());
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new WriteOffOperationResult(false, "Concurrent write-off conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<WriteOffOperationResult> ReviewWriteOffAsync(
        Guid requestId,
        ReviewLifecycleRequest request,
        CancellationToken ct = default)
    {
        var req = await _db.LoanWriteOffRequests.FirstOrDefaultAsync(w => w.Id == requestId, ct);
        if (req is null)
            return new WriteOffOperationResult(false, "Write-off request not found.", 404);

        if (!CanAccessBranch(req.BranchId))
            return new WriteOffOperationResult(false, "You are not authorized to review write-off requests in another branch.", 403);

        if (req.Status != LoanLifecycleRequestStatus.Pending)
            return new WriteOffOperationResult(false, $"Write-off request is already {req.Status}.", 409);

        if (IsSameUser(req.RequestedByUserId, req.RequestedByName))
            return new WriteOffOperationResult(false, "Maker-checker violation: requester cannot approve or reject their own write-off request.", 403);

        var actor = _tenant.UserName ?? "system";
        var role = _tenant.UserRole ?? AppRoles.Manager;

        if (!request.Approve)
        {
            req.Status = LoanLifecycleRequestStatus.Rejected;
            req.ApprovedByUserId = _tenant.UserId;
            req.ApprovedByName = actor;
            req.ApprovedAtUtc = DateTime.UtcNow;
            req.ApprovalRemarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();

            _db.AuditLogs.Add(new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = req.BranchId,
                Module = "Loan Management",
                Action = "Rejected Loan Write-off Request",
                RefId = req.RequestCode,
                ActorName = actor,
                ActorRole = role,
                Details = $"Rejected write-off {req.RequestCode}: {req.ApprovalRemarks ?? "No remarks"}"
            });

            await _db.SaveChangesAsync(ct);
            return new WriteOffOperationResult(true, null, 200, req.Id, req.RequestCode, req.Status.ToString());
        }

        // Strict Fail-Closed Accounting Check (Option A):
        // Do NOT assume or hardcode a write-off expense GL account.
        // Require an active configured Expense account specifically for Loan Write-off / Loan Loss / Bad Debt,
        // plus active 1030 Loan Portfolio Receivable.
        var activeCoa = await _db.ChartOfAccounts.AsNoTracking()
            .Where(a => a.IsActive)
            .ToListAsync(ct);

        var receivableAcc = activeCoa.FirstOrDefault(a => a.AccountCode == "1030");
        if (receivableAcc is null)
            return new WriteOffOperationResult(false, "Accounting configuration incomplete: active GL account 1030 (Loan Portfolio Receivable) is required.", 400);

        var writeOffMatches = activeCoa
            .Where(a =>
                a.Category == AccountCategory.Expense &&
                (a.NameEn.Contains("Loan Write-off", StringComparison.OrdinalIgnoreCase) ||
                 a.NameEn.Contains("Loan Write Off", StringComparison.OrdinalIgnoreCase) ||
                 a.NameEn.Contains("Loan Loss", StringComparison.OrdinalIgnoreCase) ||
                 a.NameEn.Contains("Bad Debt", StringComparison.OrdinalIgnoreCase)))
            .OrderBy(a => a.AccountCode)
            .ToList();

        if (writeOffMatches.Count == 0)
        {
            return new WriteOffOperationResult(
                false,
                "Accounting configuration incomplete: an active Loan Write-off Expense / Loan Loss GL account is required in Chart of Accounts before approving write-off.",
                400);
        }

        if (writeOffMatches.Count > 1)
        {
            return new WriteOffOperationResult(
                false,
                "Accounting configuration ambiguous: multiple active Loan Write-off Expense / Loan Loss GL accounts found. Configure a single unique active account.",
                400);
        }

        var writeOffExpenseAcc = writeOffMatches[0];

        var loan = await _db.Loans
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == req.LoanId, ct);

        if (loan is null || loan.Status != LoanStatus.Active)
            return new WriteOffOperationResult(false, "Only Active loans can be written off.", 400);

        var hasPendingReschedule = await _db.LoanRescheduleRequests.AsNoTracking()
            .AnyAsync(r => r.LoanId == loan.Id && r.Status == LoanLifecycleRequestStatus.Pending, ct);
        if (hasPendingReschedule)
            return new WriteOffOperationResult(false, "Cannot approve write-off while a pending rescheduling request exists.", 409);

        var unpaid = GetUnpaidItems(loan);
        var writeOffPrincipal = R2(unpaid.Sum(s => Math.Max(0m, s.PrincipalDue - s.PrincipalPaid)));
        var writeOffInterest = R2(unpaid.Sum(s => Math.Max(0m, s.InterestDue - s.InterestPaid)));
        if (writeOffPrincipal <= 0m)
            return new WriteOffOperationResult(false, "Loan has no outstanding principal to write off.", 400);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(
                _db, _tenant.TenantId, loan.BranchId, req.WriteOffDate, ct);
            if (!dateLock.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new WriteOffOperationResult(false, dateLock.ErrorMessage!, dateLock.StatusCode);
            }

            var voucherNo = await NextVoucherNoAsync(VoucherType.JV, ct, 0);
            var lines = new List<VoucherLine>
            {
                new()
                {
                    TenantId = _tenant.TenantId,
                    AccountId = writeOffExpenseAcc.Id,
                    Debit = writeOffPrincipal,
                    Credit = 0m,
                    Memo = $"Loan principal write-off ({loan.LoanCode})"
                },
                new()
                {
                    TenantId = _tenant.TenantId,
                    AccountId = receivableAcc.Id,
                    Debit = 0m,
                    Credit = writeOffPrincipal,
                    Memo = $"Loan portfolio write-off ({loan.LoanCode})"
                }
            };

            var voucher = new Voucher
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                VoucherNo = voucherNo,
                VoucherType = VoucherType.JV,
                PostingDate = req.WriteOffDate,
                Narration = $"Loan Write-off — {loan.LoanCode} ({req.RequestCode})",
                ReferenceNo = req.RequestCode,
                TotalDebit = writeOffPrincipal,
                TotalCredit = writeOffPrincipal,
                Status = VoucherStatus.Posted,
                PostedBy = actor,
                Lines = lines
            };

            loan.Status = LoanStatus.WrittenOff;
            loan.ClosedDate = req.WriteOffDate;

            req.Status = LoanLifecycleRequestStatus.Approved;
            req.OutstandingPrincipal = writeOffPrincipal;
            req.OutstandingInterest = writeOffInterest;
            req.TotalOutstanding = R2(writeOffPrincipal + writeOffInterest + req.OverduePenalty);
            req.ApprovedByUserId = _tenant.UserId;
            req.ApprovedByName = actor;
            req.ApprovedAtUtc = DateTime.UtcNow;
            req.ApprovalRemarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();
            req.VoucherNo = voucherNo;

            _db.Vouchers.Add(voucher);
            _db.LoanApprovalHistories.Add(new LoanApprovalHistory
            {
                TenantId = _tenant.TenantId,
                LoanId = loan.Id,
                Stage = "WrittenOff",
                ActorName = actor,
                ActorRole = role,
                Amount = writeOffPrincipal,
                Remarks = $"Approved {req.RequestCode}: {req.Reason} (Voucher: {voucherNo})"
            });

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = req.BranchId,
                Module = "Loan Management",
                Action = "Approved Loan Write-off",
                RefId = req.RequestCode,
                ActorName = actor,
                ActorRole = role,
                Details = $"Written off {loan.LoanCode}: Principal={writeOffPrincipal:N2}, Voucher={voucherNo}"
            };
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("WriteOffApproveSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("WriteOffApproveSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsUniqueCodeConflict(ex, "VoucherNo"))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("WriteOffApproveSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new WriteOffOperationResult(false, "Unable to allocate unique voucher number. Please retry.", 409);
                    }
                    voucherNo = await NextVoucherNoAsync(VoucherType.JV, ct, attempt + 1);
                    voucher.VoucherNo = voucherNo;
                    req.VoucherNo = voucherNo;
                    audit.Details = $"Written off {loan.LoanCode}: Principal={writeOffPrincipal:N2}, Voucher={voucherNo}";
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);
            return new WriteOffOperationResult(true, null, 200, req.Id, req.RequestCode, req.Status.ToString(), voucherNo);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new WriteOffOperationResult(false, "Loan or write-off request was modified concurrently. Please refresh.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new WriteOffOperationResult(false, "Concurrent write-off conflict. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<SettlementQuoteResult> CalculateSettlementQuoteAsync(
        SettlementQuoteRequest request,
        CancellationToken ct = default)
    {
        if (request.Charges < 0m || request.OverduePenalty < 0m)
            return new SettlementQuoteResult(false, "Charges and overdue penalty cannot be negative.", 400);

        if (request.RebatePercent < 0m || request.RebatePercent > 100m)
            return new SettlementQuoteResult(false, "Rebate percentage must be between 0 and 100.", 400);

        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Branch)
            .Include(l => l.Member)
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == request.LoanId, ct);

        if (loan is null)
            return new SettlementQuoteResult(false, "Loan not found.", 404);

        if (!CanAccessBranch(loan.BranchId))
            return new SettlementQuoteResult(false, "You are not authorized to access loans in another branch.", 403);

        if (loan.Status != LoanStatus.Active)
            return new SettlementQuoteResult(false, "Only Active loans are eligible for settlement.", 400);

        var unpaid = GetUnpaidItems(loan);
        var remPrincipal = R2(unpaid.Sum(s => Math.Max(0m, s.PrincipalDue - s.PrincipalPaid)));
        var remInterest = R2(unpaid.Sum(s => Math.Max(0m, s.InterestDue - s.InterestPaid)));
        var rebate = request.IsEarlyClosure
            ? R2(remInterest * Math.Clamp(request.RebatePercent, 0m, 100m) / 100m)
            : 0m;
        var charges = R2(request.Charges);
        var penalty = R2(request.OverduePenalty);
        var netPayable = R2(Math.Max(0m, remPrincipal + Math.Max(0m, remInterest - rebate) + charges + penalty));

        return new SettlementQuoteResult(
            true,
            null,
            200,
            loan.Id,
            loan.LoanCode,
            loan.Member?.FullName ?? string.Empty,
            loan.Member?.MemberCode ?? string.Empty,
            loan.Branch?.NameEn ?? string.Empty,
            remPrincipal,
            remInterest,
            penalty,
            charges,
            rebate,
            netPayable);
    }

    public async Task<List<LoanSettlementDto>> GetSettlementsAsync(Guid? branchId = null, CancellationToken ct = default)
    {
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;
        var q = _db.LoanSettlements.AsNoTracking()
            .Include(s => s.Branch)
            .Include(s => s.Loan)
            .Include(s => s.Member)
            .AsQueryable();

        if (effectiveBranchId.HasValue)
            q = q.Where(s => s.BranchId == effectiveBranchId.Value);

        var items = await q.OrderByDescending(s => s.CreatedAtUtc).Take(200).ToListAsync(ct);
        return items.Select(MapSettlementDto).ToList();
    }

    public async Task<List<ClosedLoanItemDto>> GetClosedLoansAsync(Guid? branchId = null, CancellationToken ct = default)
    {
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;
        var q = _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Where(l => l.Status == LoanStatus.Closed);

        if (effectiveBranchId.HasValue)
            q = q.Where(l => l.BranchId == effectiveBranchId.Value);

        return await q
            .OrderByDescending(l => l.ClosedDate)
            .Take(100)
            .Select(l => new ClosedLoanItemDto(
                l.Id,
                l.LoanCode,
                l.Member != null ? l.Member.FullName : string.Empty,
                l.ApprovedAmount,
                l.ClosedDate))
            .ToListAsync(ct);
    }

    public async Task<LoanSettlementDto?> GetSettlementReceiptAsync(Guid settlementId, CancellationToken ct = default)
    {
        var s = await _db.LoanSettlements.AsNoTracking()
            .Include(x => x.Branch)
            .Include(x => x.Loan)
            .Include(x => x.Member)
            .FirstOrDefaultAsync(x => x.Id == settlementId, ct);

        if (s is null || !CanAccessBranch(s.BranchId))
            return null;

        return MapSettlementDto(s);
    }

    public async Task<LoanSettlementReceiptDetailDto?> GetSettlementReceiptDetailAsync(Guid settlementId, CancellationToken ct = default)
    {
        var dto = await GetSettlementReceiptAsync(settlementId, ct);
        if (dto is null) return null;

        var tenant = await _db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == _tenant.TenantId, ct);

        return new LoanSettlementReceiptDetailDto(
            dto,
            tenant?.NameEn ?? "GCTL Microcredit",
            tenant?.MraLicenseNumber);
    }

    public async Task<SettlementOperationResult> SettleLoanAsync(
        PostSettlementRequest request,
        CancellationToken ct = default)
    {
        if (request.Charges < 0m || request.OverduePenalty < 0m)
            return new SettlementOperationResult(false, "Charges and overdue penalty cannot be negative.", 400);

        if (request.RebatePercent < 0m || request.RebatePercent > 100m)
            return new SettlementOperationResult(false, "Rebate percentage must be between 0 and 100.", 400);

        if (request.IsPartial && request.IsEarlyClosure)
            return new SettlementOperationResult(false, "Early closure rebate is only applicable to full settlement.", 400);

        var method = string.IsNullOrWhiteSpace(request.PaymentMethod) ? "Cash" : request.PaymentMethod.Trim();
        if (!method.Equals("Cash", StringComparison.OrdinalIgnoreCase) &&
            !method.Equals("Bank", StringComparison.OrdinalIgnoreCase) &&
            !method.Equals("Cheque", StringComparison.OrdinalIgnoreCase))
        {
            return new SettlementOperationResult(false, "Payment method must be Cash, Bank, or Cheque.", 400);
        }

        var normalizedMethod = method.Equals("Bank", StringComparison.OrdinalIgnoreCase)
            ? "Bank"
            : (method.Equals("Cheque", StringComparison.OrdinalIgnoreCase) ? "Cheque" : "Cash");

        var loan = await _db.Loans
            .Include(l => l.Branch)
            .Include(l => l.Member)
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == request.LoanId, ct);

        if (loan is null)
            return new SettlementOperationResult(false, "Loan not found.", 404);

        if (!CanAccessBranch(loan.BranchId))
            return new SettlementOperationResult(false, "You are not authorized to settle loans in another branch.", 403);

        if (loan.Status != LoanStatus.Active)
            return new SettlementOperationResult(false, "Only Active loans can be settled.", 400);

        if (loan.Branch is not { IsActive: true })
            return new SettlementOperationResult(false, "Loan branch is inactive.", 400);

        if (await HasConflictingPendingRequestAsync(loan.Id, ct))
            return new SettlementOperationResult(false, "Cannot settle loan while a pending rescheduling or write-off request exists.", 409);

        var unpaid = GetUnpaidItems(loan).OrderBy(s => s.InstallmentNo).ToList();
        var remPrincipal = R2(unpaid.Sum(s => Math.Max(0m, s.PrincipalDue - s.PrincipalPaid)));
        var remInterest = R2(unpaid.Sum(s => Math.Max(0m, s.InterestDue - s.InterestPaid)));
        var charges = R2(request.Charges);
        var penalty = R2(request.OverduePenalty);
        var rebate = (!request.IsPartial && request.IsEarlyClosure)
            ? R2(remInterest * Math.Clamp(request.RebatePercent, 0m, 100m) / 100m)
            : 0m;
        var netInterestDue = R2(Math.Max(0m, remInterest - rebate));
        var fullNetPayable = R2(remPrincipal + netInterestDue + penalty + charges);

        if (fullNetPayable <= 0m)
            return new SettlementOperationResult(false, "Loan has no outstanding balance to settle.", 400);

        decimal principalPaid = 0m;
        decimal interestPaid = 0m;
        decimal penaltyPaid = 0m;
        decimal chargesPaid = 0m;
        decimal totalPaid = 0m;
        bool closesLoan;
        var setDate = request.SettlementDate ?? DateOnly.FromDateTime(DateTime.UtcNow);

        if (!request.IsPartial)
        {
            closesLoan = true;
            principalPaid = remPrincipal;
            interestPaid = netInterestDue;
            penaltyPaid = penalty;
            chargesPaid = charges;
            totalPaid = fullNetPayable;

            foreach (var row in unpaid)
            {
                row.PrincipalPaid = row.PrincipalDue;
                row.InterestPaid = row.InterestDue;
                row.TotalPaid = row.TotalDue;
                row.PaidDate = setDate;
                row.Status = ScheduleItemStatus.Paid;
            }

            loan.EarlyClosureRebate = rebate;
            loan.ClosedDate = setDate;
            loan.Status = LoanStatus.Closed;
        }
        else
        {
            var reqAmt = R2(request.PartialAmount ?? 0m);
            if (reqAmt <= 0m)
                return new SettlementOperationResult(false, "Partial settlement amount must be greater than zero.", 400);

            if (reqAmt > fullNetPayable)
                return new SettlementOperationResult(false, $"Settlement amount ({reqAmt:N2}) exceeds total payable balance ({fullNetPayable:N2}).", 400);

            decimal rem = reqAmt;
            penaltyPaid = Math.Min(rem, penalty);
            rem = R2(rem - penaltyPaid);

            chargesPaid = Math.Min(rem, charges);
            rem = R2(rem - chargesPaid);

            foreach (var row in unpaid)
            {
                if (rem <= 0m) break;

                var intRem = Math.Max(0m, R2(row.InterestDue - row.InterestPaid));
                var intPay = Math.Min(rem, intRem);
                row.InterestPaid = R2(row.InterestPaid + intPay);
                rem = R2(rem - intPay);
                interestPaid = R2(interestPaid + intPay);

                var prinRem = Math.Max(0m, R2(row.PrincipalDue - row.PrincipalPaid));
                var prinPay = Math.Min(rem, prinRem);
                row.PrincipalPaid = R2(row.PrincipalPaid + prinPay);
                rem = R2(rem - prinPay);
                principalPaid = R2(principalPaid + prinPay);

                row.TotalPaid = R2(row.PrincipalPaid + row.InterestPaid);
                row.PaidDate = setDate;
                row.Status = (row.PrincipalPaid >= row.PrincipalDue && row.InterestPaid >= row.InterestDue)
                    ? ScheduleItemStatus.Paid
                    : (row.TotalPaid > 0m ? ScheduleItemStatus.Partial : row.Status);
            }

            totalPaid = R2(principalPaid + interestPaid + penaltyPaid + chargesPaid);
            closesLoan = loan.ScheduleItems.All(s => s.Status == ScheduleItemStatus.Paid || s.Status == ScheduleItemStatus.Advance)
                         && penaltyPaid >= penalty && chargesPaid >= charges;
            if (closesLoan)
            {
                loan.ClosedDate = setDate;
                loan.Status = LoanStatus.Closed;
            }
        }

        if (totalPaid <= 0m)
            return new SettlementOperationResult(false, "Unable to allocate settlement payment.", 400);

        // Accounting readiness check (fail-closed)
        var payCode = normalizedMethod is "Bank" or "Cheque" ? "1020" : "1010";
        var feeIncomePaid = R2(penaltyPaid + chargesPaid);
        var coa = await _db.ChartOfAccounts.AsNoTracking()
            .Where(a => a.IsActive && (a.AccountCode == payCode || a.AccountCode == "1030" || a.AccountCode == "4010" || a.AccountCode == "4030"))
            .ToDictionaryAsync(a => a.AccountCode, a => a.Id, ct);

        if (!coa.TryGetValue(payCode, out var cashBankAccId))
            return new SettlementOperationResult(false, $"Accounting configuration incomplete: active GL account {payCode} is required.", 400);

        if (principalPaid > 0m && !coa.ContainsKey("1030"))
            return new SettlementOperationResult(false, "Accounting configuration incomplete: active GL account 1030 (Loan Portfolio Receivable) is required.", 400);

        if (interestPaid > 0m && !coa.ContainsKey("4010"))
            return new SettlementOperationResult(false, "Accounting configuration incomplete: active GL account 4010 (Loan Interest Income) is required.", 400);

        if (feeIncomePaid > 0m && !coa.ContainsKey("4030"))
            return new SettlementOperationResult(false, "Accounting configuration incomplete: active GL account 4030 (Overdue Penalty Income) is required.", 400);

        var lines = new List<VoucherLine>
        {
            new()
            {
                TenantId = _tenant.TenantId,
                AccountId = cashBankAccId,
                Debit = totalPaid,
                Credit = 0m,
                Memo = $"Loan settlement via {normalizedMethod} ({loan.LoanCode})"
            }
        };

        if (principalPaid > 0m)
        {
            lines.Add(new VoucherLine
            {
                TenantId = _tenant.TenantId,
                AccountId = coa["1030"],
                Debit = 0m,
                Credit = principalPaid,
                Memo = $"Principal settled ({loan.LoanCode})"
            });
        }

        if (interestPaid > 0m)
        {
            lines.Add(new VoucherLine
            {
                TenantId = _tenant.TenantId,
                AccountId = coa["4010"],
                Debit = 0m,
                Credit = interestPaid,
                Memo = $"Interest settled ({loan.LoanCode})"
            });
        }

        if (feeIncomePaid > 0m)
        {
            lines.Add(new VoucherLine
            {
                TenantId = _tenant.TenantId,
                AccountId = coa["4030"],
                Debit = 0m,
                Credit = feeIncomePaid,
                Memo = $"Settlement penalty/charges ({loan.LoanCode})"
            });
        }

        var totalDr = R2(lines.Sum(l => l.Debit));
        var totalCr = R2(lines.Sum(l => l.Credit));
        if (totalDr != totalCr || totalDr != totalPaid)
            return new SettlementOperationResult(false, "Double-entry settlement journal is not balanced.", 500);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(
                _db, _tenant.TenantId, loan.BranchId, setDate, ct);
            if (!dateLock.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new SettlementOperationResult(false, dateLock.ErrorMessage!, dateLock.StatusCode);
            }

            var actor = _tenant.UserName ?? "system";
            var role = _tenant.UserRole ?? AppRoles.Cashier;
            var settlementCode = await NextCodeAsync("ST", _db.LoanSettlements.Select(x => x.SettlementCode), ct, 0);
            var receiptNo = await NextReceiptNoAsync(ct, 0);
            var voucherNo = await NextVoucherNoAsync(VoucherType.RV, ct, 0);

            var settlement = new LoanSettlement
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                LoanId = loan.Id,
                MemberId = loan.MemberId,
                SettlementCode = settlementCode,
                SettlementType = closesLoan ? "Full" : "Partial",
                SettlementDate = setDate,
                OutstandingPrincipal = remPrincipal,
                OutstandingInterest = remInterest,
                OverduePenalty = penalty,
                Charges = charges,
                RebateAmount = rebate,
                PrincipalPaid = principalPaid,
                InterestPaid = interestPaid,
                PenaltyPaid = penaltyPaid,
                ChargesPaid = chargesPaid,
                TotalPaid = totalPaid,
                PaymentMethod = normalizedMethod,
                ReferenceNo = string.IsNullOrWhiteSpace(request.ReferenceNo) ? null : request.ReferenceNo.Trim(),
                Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(),
                VoucherNo = voucherNo,
                ReceiptNo = receiptNo,
                CreatedByName = actor
            };

            var collection = new LoanCollection
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                LoanId = loan.Id,
                MemberId = loan.MemberId,
                ReceiptNo = receiptNo,
                CollectionDate = setDate,
                PrincipalPaid = principalPaid,
                InterestPaid = interestPaid,
                PenaltyPaid = feeIncomePaid,
                TotalPaid = totalPaid,
                PaymentMethod = normalizedMethod,
                PaymentType = closesLoan ? CollectionPaymentType.Settlement : CollectionPaymentType.Partial,
                Status = CollectionStatus.Posted,
                CollectorName = actor,
                CashierVerified = role is AppRoles.Cashier or AppRoles.Admin or AppRoles.Manager,
                VerifiedBy = role is AppRoles.Cashier or AppRoles.Admin or AppRoles.Manager ? actor : null,
                VerifiedAtUtc = role is AppRoles.Cashier or AppRoles.Admin or AppRoles.Manager ? DateTime.UtcNow : null,
                Remarks = $"{settlement.SettlementType} Settlement ({settlementCode})",
                ReferenceNo = settlement.ReferenceNo
            };

            var voucher = new Voucher
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                VoucherNo = voucherNo,
                VoucherType = VoucherType.RV,
                PostingDate = setDate,
                Narration = $"Loan {settlement.SettlementType} Settlement — {loan.LoanCode} ({settlementCode})",
                ReferenceNo = receiptNo,
                TotalDebit = totalDr,
                TotalCredit = totalCr,
                Status = VoucherStatus.Posted,
                PostedBy = actor,
                Lines = lines
            };

            if (closesLoan)
            {
                _db.LoanApprovalHistories.Add(new LoanApprovalHistory
                {
                    TenantId = _tenant.TenantId,
                    LoanId = loan.Id,
                    Stage = "Closed",
                    ActorName = actor,
                    ActorRole = role,
                    Amount = totalPaid,
                    Remarks = $"Settled ({settlementCode}, Rebate: {rebate:N2})"
                });
            }

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                Module = "Loan Management",
                Action = closesLoan ? "Full Loan Settlement & Closure" : "Partial Loan Settlement",
                RefId = settlementCode,
                ActorName = actor,
                ActorRole = role,
                Details = $"Settled {loan.LoanCode} ({settlement.SettlementType}): Total={totalPaid:N2}, P={principalPaid:N2}, I={interestPaid:N2}, Rebate={rebate:N2}, Voucher={voucherNo}"
            };

            _db.LoanSettlements.Add(settlement);
            _db.LoanCollections.Add(collection);
            _db.Vouchers.Add(voucher);
            _db.AuditLogs.Add(audit);

            var activeTx = tx ?? _db.Database.CurrentTransaction;
            const int maxRetries = 5;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("SettlementSave", ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("SettlementSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsUniqueCodeConflict(ex, "SettlementCode") || IsUniqueCodeConflict(ex, "ReceiptNo") || IsUniqueCodeConflict(ex, "VoucherNo"))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("SettlementSave", ct);
                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new SettlementOperationResult(false, "Unable to allocate unique settlement/receipt/voucher number. Please retry.", 409);
                    }
                    settlementCode = await NextCodeAsync("ST", _db.LoanSettlements.Select(x => x.SettlementCode), ct, attempt + 1);
                    receiptNo = await NextReceiptNoAsync(ct, attempt + 1);
                    voucherNo = await NextVoucherNoAsync(VoucherType.RV, ct, attempt + 1);
                    settlement.SettlementCode = settlementCode;
                    settlement.ReceiptNo = receiptNo;
                    settlement.VoucherNo = voucherNo;
                    collection.ReceiptNo = receiptNo;
                    voucher.VoucherNo = voucherNo;
                    voucher.ReferenceNo = receiptNo;
                    audit.RefId = settlementCode;
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);
            return new SettlementOperationResult(
                true,
                null,
                200,
                settlement.Id,
                settlement.SettlementCode,
                loan.LoanCode,
                loan.Status.ToString(),
                principalPaid,
                interestPaid,
                penaltyPaid,
                chargesPaid,
                rebate,
                totalPaid,
                voucherNo,
                receiptNo);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new SettlementOperationResult(false, "Loan schedule was modified concurrently. Please refresh and try again.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new SettlementOperationResult(false, "Concurrent settlement conflict occurred. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    private async Task<bool> HasConflictingPendingRequestAsync(Guid loanId, CancellationToken ct)
    {
        var pendingReschedule = await _db.LoanRescheduleRequests.AsNoTracking()
            .AnyAsync(r => r.LoanId == loanId && r.Status == LoanLifecycleRequestStatus.Pending, ct);
        if (pendingReschedule) return true;

        return await _db.LoanWriteOffRequests.AsNoTracking()
            .AnyAsync(w => w.LoanId == loanId && w.Status == LoanLifecycleRequestStatus.Pending, ct);
    }

    private static List<LoanScheduleItem> GetUnpaidItems(Loan loan) =>
        loan.ScheduleItems
            .Where(s => s.Status != ScheduleItemStatus.Paid && s.Status != ScheduleItemStatus.Advance)
            .ToList();

    private static LoanLifecycleLoanSummaryDto MapLoanSummary(Loan loan, DateOnly today)
    {
        var unpaid = GetUnpaidItems(loan);
        var outPrin = R2(unpaid.Sum(s => Math.Max(0m, s.PrincipalDue - s.PrincipalPaid)));
        var outInt = R2(unpaid.Sum(s => Math.Max(0m, s.InterestDue - s.InterestPaid)));
        var overdue = R2(unpaid.Where(s => s.DueDate < today).Sum(s => Math.Max(0m, s.TotalDue - s.TotalPaid)));
        var schedule = loan.ScheduleItems
            .OrderBy(s => s.InstallmentNo)
            .Select(s => new LoanLifecycleScheduleRowDto(
                s.InstallmentNo,
                s.DueDate,
                s.OpeningBalance,
                s.PrincipalDue,
                s.InterestDue,
                s.TotalDue,
                s.ClosingBalance,
                s.PrincipalPaid,
                s.InterestPaid,
                s.TotalPaid,
                s.Status.ToString()))
            .ToList();

        return new LoanLifecycleLoanSummaryDto(
            loan.Id,
            loan.LoanCode,
            loan.BranchId,
            loan.Branch?.NameEn ?? string.Empty,
            loan.MemberId,
            loan.Member?.MemberCode ?? string.Empty,
            loan.Member?.FullName ?? string.Empty,
            loan.Member?.FullNameBn,
            loan.LoanProduct?.NameEn ?? string.Empty,
            loan.Status.ToString(),
            loan.Frequency.ToString(),
            loan.AnnualInterestRate,
            loan.InterestMethod.ToString(),
            loan.RepaymentMethod.ToString(),
            loan.InstallmentCount,
            unpaid.Count,
            loan.ApprovedAmount,
            outPrin,
            outInt,
            overdue,
            0m,
            R2(outPrin + outInt),
            schedule);
    }

    private static LoanSettlementDto MapSettlementDto(LoanSettlement s) => new(
        s.Id,
        s.SettlementCode,
        s.LoanId,
        s.Loan?.LoanCode ?? string.Empty,
        s.Member?.MemberCode ?? string.Empty,
        s.Member?.FullName ?? string.Empty,
        s.Branch?.NameEn ?? string.Empty,
        s.SettlementType,
        s.SettlementDate,
        s.OutstandingPrincipal,
        s.OutstandingInterest,
        s.OverduePenalty,
        s.Charges,
        s.RebateAmount,
        s.PrincipalPaid,
        s.InterestPaid,
        s.PenaltyPaid,
        s.ChargesPaid,
        s.TotalPaid,
        s.PaymentMethod,
        s.ReferenceNo,
        s.Reason,
        s.VoucherNo,
        s.ReceiptNo,
        s.CreatedByName);

    private static List<LoanLifecycleScheduleRowDto> DeserializeSchedule(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try
        {
            return JsonSerializer.Deserialize<List<LoanLifecycleScheduleRowDto>>(json) ?? new();
        }
        catch
        {
            return new();
        }
    }

    private static bool IsPendingLoanConflict(Exception ex, string indexName)
    {
        for (var cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is SqlException sqlEx &&
                (sqlEx.Number == 2601 || sqlEx.Number == 2627) &&
                sqlEx.Message.Contains(indexName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsUniqueCodeConflict(Exception ex, string columnOrIndexToken)
    {
        for (var cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is SqlException sqlEx &&
                (sqlEx.Number == 2601 || sqlEx.Number == 2627) &&
                sqlEx.Message.Contains(columnOrIndexToken, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsDeadlockException(Exception ex)
    {
        for (var cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is SqlException sqlEx && sqlEx.Number == 1205)
                return true;
        }
        return false;
    }

    private async Task<string> NextCodeAsync(string prefixTag, IQueryable<string> existingCodes, CancellationToken ct, int offset)
    {
        var prefix = $"{prefixTag}-{DateTime.UtcNow.Year}-";
        var seq = await existingCodes.CountAsync(c => c.StartsWith(prefix), ct) + 1 + offset;
        var code = $"{prefix}{seq:D4}";
        while (await existingCodes.AnyAsync(c => c == code, ct))
        {
            seq++;
            code = $"{prefix}{seq:D4}";
        }
        return code;
    }

    private async Task<string> NextReceiptNoAsync(CancellationToken ct, int offset)
    {
        var prefix = $"RC-{DateTime.UtcNow.Year}-";
        var seq = await _db.LoanCollections.CountAsync(c => c.ReceiptNo.StartsWith(prefix), ct) + 1 + offset;
        var rcNo = $"{prefix}{seq:D4}";
        while (await _db.LoanCollections.AnyAsync(c => c.ReceiptNo == rcNo, ct))
        {
            seq++;
            rcNo = $"{prefix}{seq:D4}";
        }
        return rcNo;
    }

    private async Task<string> NextVoucherNoAsync(VoucherType type, CancellationToken ct, int offset)
    {
        var prefix = $"{type}-{DateTime.UtcNow:yyyyMMdd}-";
        var seq = await _db.Vouchers.CountAsync(v => v.VoucherNo.StartsWith(prefix), ct) + 1 + offset;
        var vNo = $"{prefix}{seq:D3}";
        while (await _db.Vouchers.AnyAsync(v => v.VoucherNo == vNo, ct))
        {
            seq++;
            vNo = $"{prefix}{seq:D3}";
        }
        return vNo;
    }

    public async Task<RenewalOperationResult> SubmitRenewalAsync(
        SubmitRenewalRequest request,
        CancellationToken ct = default)
    {
        if (!_tenant.HasTenant || _tenant.TenantId == Guid.Empty)
            return new RenewalOperationResult(false, "Invalid tenant context.", 403);

        if (request.PreviousLoanId == Guid.Empty)
            return new RenewalOperationResult(false, "Select a valid active loan to renew.", 400);

        if (request.InstallmentCount < 1)
            return new RenewalOperationResult(false, "Installment count must be at least 1.", 400);

        if (request.AnnualInterestRate < 0m || request.AnnualInterestRate > 100m)
            return new RenewalOperationResult(false, "Annual interest rate must be between 0% and 100%.", 400);

        if (request.Frequency is not (InstallmentFrequency.Weekly or InstallmentFrequency.Monthly))
            return new RenewalOperationResult(false, "Only Weekly and Monthly installment frequencies are supported.", 400);

        var ownsTx = _db.Database.CurrentTransaction is null;

        async Task<RenewalOperationResult> ExecuteRenewalAsync()
        {
            if (ownsTx)
                _db.ChangeTracker.Clear();

            await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;
            try
            {
                if (_db.Database.IsSqlServer())
                {
                    var lockResource = $"MMS_LOAN_RENEW_{_tenant.TenantId:N}_{request.PreviousLoanId:N}";
                    var rcParam = new SqlParameter("@rc", SqlDbType.Int) { Direction = ParameterDirection.Output };
                    var resParam = new SqlParameter("@res", SqlDbType.NVarChar, 255) { Value = lockResource };
                    await _db.Database.ExecuteSqlRawAsync(
                        "EXEC @rc = sp_getapplock @Resource = @res, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 30000;",
                        new object[] { rcParam, resParam },
                        ct);

                    var rc = rcParam.Value is int v ? v : -999;
                    if (rc < 0)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new RenewalOperationResult(false, "Could not acquire loan renewal lock. Please retry.", 409);
                    }
                }

                var prev = await _db.Loans
                    .Include(l => l.ScheduleItems)
                    .FirstOrDefaultAsync(l => l.Id == request.PreviousLoanId, ct);

                if (prev is null)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new RenewalOperationResult(false, "Select a valid active loan to renew.", 404);
                }

                if (!CanAccessBranch(prev.BranchId))
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new RenewalOperationResult(false, "You are not authorized to renew loans in another branch.", 403);
                }

                if (prev.Status != LoanStatus.Active)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new RenewalOperationResult(false, "Only Active loans can be renewed.", 400);
                }

                var unpaid = GetUnpaidItems(prev);
                var remPrin = R2(unpaid.Sum(s => Math.Max(0m, s.PrincipalDue - s.PrincipalPaid)));
                var remInt = R2(unpaid.Sum(s => Math.Max(0m, s.InterestDue - s.InterestPaid)));
                var payoff = R2(remPrin + remInt);

                if (payoff <= 0m)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new RenewalOperationResult(false, "Previous loan has no outstanding balance to settle.", 400);
                }

                if (request.NewAmount <= payoff)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new RenewalOperationResult(false, $"New renewal amount must exceed existing payoff amount (৳ {payoff:N2}).", 400);
                }

                var setDate = request.SettlementDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
                var settlementRes = await SettleLoanAsync(new PostSettlementRequest(
                    LoanId: prev.Id,
                    IsPartial: false,
                    PartialAmount: null,
                    IsEarlyClosure: false,
                    RebatePercent: 0m,
                    Charges: 0m,
                    OverduePenalty: 0m,
                    PaymentMethod: "Cash",
                    SettlementDate: setDate,
                    ReferenceNo: $"RN-{prev.LoanCode}",
                    Reason: $"Loan renewal payoff for {prev.LoanCode}"), ct);

                if (!settlementRes.Succeeded)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new RenewalOperationResult(false, settlementRes.ErrorMessage, settlementRes.StatusCode);
                }

                var applyRes = await _applicationService.SubmitApplicationAsync(new ApplyLoanRequest(
                    MemberId: prev.MemberId,
                    LoanProductId: prev.LoanProductId,
                    Purpose: $"Renewal of {prev.LoanCode} (Settlement: {settlementRes.SettlementCode}, Payoff: ৳ {payoff:N2})",
                    RequestedAmount: request.NewAmount,
                    AnnualInterestRate: request.AnnualInterestRate,
                    InterestMethod: request.InterestMethod,
                    RepaymentMethod: request.RepaymentMethod,
                    Frequency: request.Frequency,
                    InstallmentCount: request.InstallmentCount,
                    FirstInstallmentDate: setDate.AddMonths(1),
                    GracePeriodDays: prev.GracePeriodDays,
                    HolidayRule: prev.HolidayRule,
                    GuarantorContact: prev.GuarantorContact),
                    monthEndRule: prev.MonthEndRule,
                    ct: ct);

                if (!applyRes.Succeeded)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new RenewalOperationResult(false, applyRes.ErrorMessage, applyRes.StatusCode);
                }

                if (tx is not null)
                    await tx.CommitAsync(ct);

                return new RenewalOperationResult(
                    true,
                    null,
                    201,
                    NewLoanId: applyRes.LoanId,
                    NewLoanCode: applyRes.LoanCode,
                    NewLoanStatus: applyRes.Status,
                    PreviousLoanId: prev.Id,
                    PreviousLoanCode: prev.LoanCode,
                    SettlementId: settlementRes.SettlementId,
                    SettlementCode: settlementRes.SettlementCode,
                    VoucherNo: settlementRes.VoucherNo,
                    PayoffAmount: payoff);
            }
            catch
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                throw;
            }
        }

        if (!ownsTx)
            return await ExecuteRenewalAsync();

        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(ExecuteRenewalAsync);
    }
}
