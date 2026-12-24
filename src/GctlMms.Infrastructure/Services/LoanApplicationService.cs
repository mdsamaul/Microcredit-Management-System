using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Domain.Services;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public sealed class LoanApplicationService : ILoanApplicationService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public LoanApplicationService(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    private bool IsHeadOfficeRole =>
        _tenant.UserRole is AppRoles.Admin or AppRoles.Accountant;

    private bool IsBranchLocked =>
        !IsHeadOfficeRole && _tenant.BranchId.HasValue && _tenant.BranchId.Value != Guid.Empty;

    private bool CanAccessBranch(Guid branchId) =>
        !IsBranchLocked || _tenant.BranchId == branchId;

    public async Task<LoanApplicationListResultDto> GetApplicationsAsync(LoanApplicationFilterRequest filter, CancellationToken ct = default)
    {
        if (filter.FromDate.HasValue && filter.ToDate.HasValue && filter.FromDate.Value > filter.ToDate.Value)
            throw new ArgumentException("From date cannot be later than To date.");

        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize <= 0 ? 15 : filter.PageSize, 1, 100);
        var isLocked = IsBranchLocked;
        var effectiveBranchId = isLocked ? _tenant.BranchId : filter.BranchId;

        var q = _db.Loans.AsNoTracking()
            .Include(l => l.Branch)
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .AsQueryable();

        if (effectiveBranchId.HasValue)
            q = q.Where(l => l.BranchId == effectiveBranchId.Value);

        if (filter.LoanProductId.HasValue)
            q = q.Where(l => l.LoanProductId == filter.LoanProductId.Value);

        if (filter.Status.HasValue)
            q = q.Where(l => l.Status == filter.Status.Value);

        if (filter.FromDate.HasValue)
            q = q.Where(l => l.ApplicationDate >= filter.FromDate.Value);

        if (filter.ToDate.HasValue)
            q = q.Where(l => l.ApplicationDate <= filter.ToDate.Value);

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim();
            q = q.Where(l =>
                l.LoanCode.Contains(s) ||
                l.Purpose.Contains(s) ||
                (l.Member != null && (
                    l.Member.MemberCode.Contains(s) ||
                    l.Member.FullName.Contains(s) ||
                    (l.Member.FullNameBn != null && l.Member.FullNameBn.Contains(s)))));
        }

        var totalCount = await q.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var items = await q
            .OrderByDescending(l => l.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new LoanApplicationListItemDto(
                l.Id,
                l.LoanCode,
                l.BranchId,
                l.Branch != null ? l.Branch.NameEn : string.Empty,
                l.MemberId,
                l.Member != null ? l.Member.MemberCode : string.Empty,
                l.Member != null ? l.Member.FullName : string.Empty,
                l.LoanProductId,
                l.LoanProduct != null ? l.LoanProduct.NameEn : string.Empty,
                l.RequestedAmount,
                l.RecommendedAmount,
                l.ApprovedAmount,
                l.AnnualInterestRate,
                l.InterestMethod.ToString(),
                l.RepaymentMethod.ToString(),
                l.Frequency.ToString(),
                l.InstallmentCount,
                l.Status.ToString(),
                l.ApplicationDate,
                l.VerifiedDate,
                l.ApprovedDate,
                l.CreatedBy))
            .ToListAsync(ct);

        var branchQuery = _db.Branches.AsNoTracking().Where(b => b.IsActive);
        if (isLocked && _tenant.BranchId.HasValue)
            branchQuery = branchQuery.Where(b => b.Id == _tenant.BranchId.Value);

        var branches = await branchQuery
            .OrderBy(b => b.BranchCode)
            .Select(b => new LoanOptionDto(b.Id, $"{b.NameEn} ({b.BranchCode})"))
            .ToListAsync(ct);

        var products = await _db.LoanProducts.AsNoTracking()
            .OrderBy(p => p.Code)
            .Select(p => new LoanOptionDto(p.Id, $"{p.NameEn} ({p.Code})"))
            .ToListAsync(ct);

        return new LoanApplicationListResultDto(
            items,
            totalCount,
            page,
            pageSize,
            totalPages,
            isLocked,
            effectiveBranchId,
            branches,
            products);
    }

    public async Task<LoanApplicationDetailDto?> GetDetailsAsync(Guid id, CancellationToken ct = default)
    {
        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Branch)
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .Include(l => l.ApprovalHistory)
            .FirstOrDefaultAsync(l => l.Id == id, ct);

        if (loan is null || !CanAccessBranch(loan.BranchId))
            return null;

        var previewPrincipal = loan.ApprovedAmount > 0 ? loan.ApprovedAmount : loan.RequestedAmount;
        var preview = LoanScheduleCalculator.Generate(
            previewPrincipal,
            loan.AnnualInterestRate,
            Math.Max(1, loan.InstallmentCount),
            loan.InterestMethod,
            loan.RepaymentMethod,
            loan.Frequency,
            loan.FirstInstallmentDate.AddDays(Math.Max(0, loan.GracePeriodDays)),
            loan.HolidayRule,
            loan.MonthEndRule);

        var history = loan.ApprovalHistory
            .OrderBy(h => h.TimestampUtc)
            .Select(h => new LoanApprovalHistoryDto(h.Stage, h.ActorName, h.ActorRole, h.Amount, h.Remarks, h.TimestampUtc))
            .ToList();

        return new LoanApplicationDetailDto(
            loan.Id,
            loan.LoanCode,
            loan.BranchId,
            loan.Branch?.NameEn ?? string.Empty,
            loan.MemberId,
            loan.Member?.MemberCode ?? string.Empty,
            loan.Member?.FullName ?? string.Empty,
            loan.Member?.Phone ?? string.Empty,
            loan.LoanProductId,
            loan.LoanProduct?.Code ?? string.Empty,
            loan.LoanProduct?.NameEn ?? string.Empty,
            loan.Purpose,
            loan.RequestedAmount,
            loan.RecommendedAmount,
            loan.ApprovedAmount,
            loan.AnnualInterestRate,
            loan.InterestMethod.ToString(),
            loan.RepaymentMethod.ToString(),
            loan.Frequency.ToString(),
            loan.InstallmentCount,
            loan.GracePeriodDays,
            loan.HolidayRule.ToString(),
            loan.MonthEndRule,
            loan.FirstInstallmentDate,
            loan.ApplicationDate,
            loan.VerifiedDate,
            loan.ApprovedDate,
            loan.GuarantorContact,
            loan.FieldRemarks,
            loan.ApprovalRemarks,
            loan.Status.ToString(),
            loan.CreatedBy,
            preview.TotalInterest,
            preview.TotalPayable,
            preview.FirstInstallment,
            preview.FinalInstallment,
            history);
    }

    public async Task<LoanApplicationFormContextDto> GetApplicationFormContextAsync(CancellationToken ct = default)
    {
        var memberQuery = _db.Members.AsNoTracking()
            .Include(m => m.Branch)
            .Where(m => m.Status == MemberStatus.Active && m.VerificationStatus == KycVerificationStatus.Verified);

        if (IsBranchLocked && _tenant.BranchId.HasValue)
            memberQuery = memberQuery.Where(m => m.BranchId == _tenant.BranchId.Value);

        var members = await memberQuery
            .OrderBy(m => m.MemberCode)
            .Select(m => new LoanMemberOptionDto(
                m.Id,
                m.MemberCode,
                m.FullName,
                m.Branch != null ? m.Branch.BranchCode : string.Empty))
            .ToListAsync(ct);

        var rawProducts = await _db.LoanProducts.AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Code)
            .ToListAsync(ct);

        var products = rawProducts.Select(p => new LoanProductDetailDto(
            p.Id, p.Code, p.NameEn, p.NameBn, p.MinAmount, p.MaxAmount,
            p.DefaultInterestRate, p.DefaultInterestMethod, p.DefaultRepaymentMethod,
            p.DefaultFrequency, p.DefaultInstallments, p.ProcessingFeePercent,
            p.InsurancePercent, p.IsActive, 0, 0m)).ToList();

        var nextNum = await _db.Loans.CountAsync(ct) + 1;
        var nextCode = $"LN-{DateTime.UtcNow.Year}-{nextNum:D4}";

        return new LoanApplicationFormContextDto(nextCode, IsBranchLocked, members, products);
    }

    public async Task<LoanOperationResult> SubmitApplicationAsync(ApplyLoanRequest request, string monthEndRule = "clamp", CancellationToken ct = default)
    {
        var purpose = (request.Purpose ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(purpose))
            return new LoanOperationResult(false, "Loan purpose is required.", 400);

        if (request.InstallmentCount < 1)
            return new LoanOperationResult(false, "Installment count must be at least 1.", 400);

        if (request.AnnualInterestRate < 0 || request.AnnualInterestRate > 100)
            return new LoanOperationResult(false, "Annual interest rate must be between 0% and 100%.", 400);

        if (request.Frequency is not (InstallmentFrequency.Weekly or InstallmentFrequency.Monthly))
            return new LoanOperationResult(false, "Only Weekly and Monthly installment frequencies are supported.", 400);

        var ownsTx = _db.Database.CurrentTransaction is null;
        async Task<LoanOperationResult> ExecuteSubmitAsync()
        {
            await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;
            try
            {
                await MemberRowLockHelper.AcquireMemberLockAsync(_db, _tenant.TenantId, request.MemberId, ct);

                var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == request.MemberId, ct);
                if (member is null)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new LoanOperationResult(false, "Member not found.", 404);
                }

                if (!CanAccessBranch(member.BranchId))
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new LoanOperationResult(false, "You are not authorized to submit a loan application for another branch.", 403);
                }

                if (member.Status != MemberStatus.Active || member.VerificationStatus != KycVerificationStatus.Verified)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new LoanOperationResult(false, "Only Verified & Active members can apply for a loan.", 400);
                }

                var product = await _db.LoanProducts.FirstOrDefaultAsync(p => p.Id == request.LoanProductId && p.IsActive, ct);
                if (product is null)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new LoanOperationResult(false, "Invalid or inactive loan product.", 400);
                }

                if (request.RequestedAmount < product.MinAmount || request.RequestedAmount > product.MaxAmount)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new LoanOperationResult(false, $"Requested amount must be between {product.MinAmount:N0} and {product.MaxAmount:N0}.", 400);
                }

                var hasDuplicatePending = await _db.Loans.AnyAsync(l =>
                    l.MemberId == member.Id &&
                    l.LoanProductId == product.Id &&
                    (l.Status == LoanStatus.Pending || l.Status == LoanStatus.Returned), ct);

                if (hasDuplicatePending)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new LoanOperationResult(false, $"Member {member.MemberCode} already has a pending application for {product.NameEn}.", 409);
                }

                var year = DateTime.UtcNow.Year;
                var count = await _db.Loans.CountAsync(ct) + 1;
                var loanCode = $"LN-{year}-{count:D4}";
                while (await _db.Loans.AnyAsync(l => l.LoanCode == loanCode, ct))
                {
                    count++;
                    loanCode = $"LN-{year}-{count:D4}";
                }

                var firstDate = request.FirstInstallmentDate == default
                    ? DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1))
                    : request.FirstInstallmentDate;

                for (var attempt = 0; attempt < 3; attempt++)
                {
                    var loan = new Loan
                    {
                        TenantId = _tenant.TenantId,
                        BranchId = member.BranchId,
                        MemberId = member.Id,
                        LoanProductId = product.Id,
                        LoanCode = loanCode,
                        Purpose = purpose,
                        RequestedAmount = request.RequestedAmount,
                        AnnualInterestRate = request.AnnualInterestRate,
                        InterestMethod = request.InterestMethod,
                        RepaymentMethod = request.RepaymentMethod,
                        Frequency = request.Frequency,
                        InstallmentCount = request.InstallmentCount,
                        FirstInstallmentDate = firstDate,
                        GracePeriodDays = Math.Max(0, request.GracePeriodDays),
                        HolidayRule = request.HolidayRule,
                        MonthEndRule = string.Equals(monthEndRule, "actual", StringComparison.OrdinalIgnoreCase) ? "actual" : "clamp",
                        GuarantorContact = string.IsNullOrWhiteSpace(request.GuarantorContact) ? null : request.GuarantorContact.Trim(),
                        Status = LoanStatus.Pending,
                        CreatedByUserId = _tenant.UserId
                    };

                    loan.ApprovalHistory.Add(new LoanApprovalHistory
                    {
                        TenantId = _tenant.TenantId,
                        Stage = "Applied",
                        ActorName = _tenant.UserName ?? "system",
                        ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
                        Amount = request.RequestedAmount,
                        Remarks = purpose
                    });

                    var audit = new AuditLog
                    {
                        TenantId = _tenant.TenantId,
                        BranchId = loan.BranchId,
                        Module = "Loan Management",
                        Action = "Submitted Loan Application",
                        RefId = loan.LoanCode,
                        ActorName = _tenant.UserName ?? "system",
                        ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
                        Details = $"Applied {loan.RequestedAmount:N2} for {member.MemberCode} ({product.Code})"
                    };

                    _db.Loans.Add(loan);
                    _db.AuditLogs.Add(audit);

                    try
                    {
                        await _db.SaveChangesAsync(ct);
                        if (tx is not null) await tx.CommitAsync(ct);
                        return new LoanOperationResult(true, null, 201, loan.Id, loan.LoanCode, loan.Status.ToString());
                    }
                    catch (DbUpdateException)
                    {
                        _db.Entry(loan).State = EntityState.Detached;
                        foreach (var h in loan.ApprovalHistory)
                            _db.Entry(h).State = EntityState.Detached;
                        _db.Entry(audit).State = EntityState.Detached;

                        var duplicateExists = await _db.Loans.AnyAsync(l =>
                            l.MemberId == member.Id &&
                            l.LoanProductId == product.Id &&
                            (l.Status == LoanStatus.Pending || l.Status == LoanStatus.Returned), ct);

                        if (duplicateExists)
                        {
                            if (tx is not null) await tx.RollbackAsync(ct);
                            return new LoanOperationResult(false, $"Member {member.MemberCode} already has a pending application for {product.NameEn}.", 409);
                        }

                        if (attempt == 2)
                        {
                            if (tx is not null) await tx.RollbackAsync(ct);
                            return new LoanOperationResult(false, "Unable to generate a unique loan application code. Please retry.", 409);
                        }

                        count++;
                        loanCode = $"LN-{year}-{count:D4}";
                        while (await _db.Loans.AnyAsync(l => l.LoanCode == loanCode, ct))
                        {
                            count++;
                            loanCode = $"LN-{year}-{count:D4}";
                        }
                    }
                }

                if (tx is not null) await tx.RollbackAsync(ct);
                return new LoanOperationResult(false, "Unable to submit loan application.", 409);
            }
            catch
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                throw;
            }
        }

        return ownsTx
            ? await _db.Database.CreateExecutionStrategy().ExecuteAsync(ExecuteSubmitAsync)
            : await ExecuteSubmitAsync();
    }

    public async Task<LoanOperationResult> VerifyAsync(Guid id, VerifyLoanRequest request, CancellationToken ct = default)
    {
        var loan = await _db.Loans.Include(l => l.LoanProduct).FirstOrDefaultAsync(l => l.Id == id, ct);
        if (loan is null)
            return new LoanOperationResult(false, "Loan application not found.", 404);

        if (!CanAccessBranch(loan.BranchId))
            return new LoanOperationResult(false, "You are not authorized to verify applications in another branch.", 403);

        if (loan.Status != LoanStatus.Pending && loan.Status != LoanStatus.Returned)
            return new LoanOperationResult(false, $"Loan in status '{loan.Status}' cannot be verified.", 400);

        if (request.RecommendedAmount <= 0)
            return new LoanOperationResult(false, "Recommended amount must be greater than zero.", 400);

        if (loan.LoanProduct is not null &&
            (request.RecommendedAmount < loan.LoanProduct.MinAmount || request.RecommendedAmount > loan.LoanProduct.MaxAmount))
        {
            return new LoanOperationResult(false, $"Recommended amount must be between {loan.LoanProduct.MinAmount:N0} and {loan.LoanProduct.MaxAmount:N0}.", 400);
        }

        var remarks = string.IsNullOrWhiteSpace(request.Remarks)
            ? $"Verified by {_tenant.UserName ?? "system"}"
            : request.Remarks.Trim();

        loan.RecommendedAmount = request.RecommendedAmount;
        loan.FieldRemarks = remarks;
        loan.VerifiedDate = DateOnly.FromDateTime(DateTime.UtcNow);
        loan.Status = LoanStatus.Verified;

        _db.LoanApprovalHistories.Add(new LoanApprovalHistory
        {
            TenantId = _tenant.TenantId,
            LoanId = loan.Id,
            Stage = "Verified",
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
            Amount = request.RecommendedAmount,
            Remarks = remarks
        });

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = loan.BranchId,
            Module = "Loan Management",
            Action = "Verified Loan Application",
            RefId = loan.LoanCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
            Details = $"Verified {loan.LoanCode}; Recommended={loan.RecommendedAmount:N2}"
        });

        try
        {
            await _db.SaveChangesAsync(ct);
            return new LoanOperationResult(true, null, 200, loan.Id, loan.LoanCode, loan.Status.ToString());
        }
        catch (DbUpdateConcurrencyException)
        {
            return new LoanOperationResult(false, "This loan application was modified concurrently. Please refresh and try again.", 409);
        }
    }

    public async Task<LoanOperationResult> ReviewAsync(Guid id, ApproveLoanRequest request, CancellationToken ct = default)
    {
        var decision = (request.Decision ?? string.Empty).Trim();
        if (!decision.Equals("Approved", StringComparison.OrdinalIgnoreCase) &&
            !decision.Equals("Returned", StringComparison.OrdinalIgnoreCase) &&
            !decision.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
        {
            return new LoanOperationResult(false, "Decision must be Approved, Returned, or Rejected.", 400);
        }

        if (decision.Equals("Approved", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(_tenant.UserId) && string.IsNullOrWhiteSpace(_tenant.UserName))
                return new LoanOperationResult(false, "User identity is required to approve a loan application.", 403);

            var loanTarget = await _db.Loans.AsNoTracking()
                .Where(l => l.Id == id)
                .Select(l => new { l.MemberId, l.BranchId })
                .FirstOrDefaultAsync(ct);
            if (loanTarget is null)
                return new LoanOperationResult(false, "Loan application not found.", 404);

            if (!CanAccessBranch(loanTarget.BranchId))
                return new LoanOperationResult(false, "You are not authorized to review applications in another branch.", 403);

            var ownsTx = _db.Database.CurrentTransaction is null;
            async Task<LoanOperationResult> ExecuteApproveAsync()
            {
                if (ownsTx) _db.ChangeTracker.Clear();
                await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;
                try
                {
                    await MemberRowLockHelper.AcquireMemberLockAsync(_db, _tenant.TenantId, loanTarget.MemberId, ct);

                    var loan = await _db.Loans.Include(l => l.LoanProduct).FirstOrDefaultAsync(l => l.Id == id, ct);
                    if (loan is null)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new LoanOperationResult(false, "Loan application not found.", 404);
                    }

                    if (!CanAccessBranch(loan.BranchId))
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new LoanOperationResult(false, "You are not authorized to review applications in another branch.", 403);
                    }

                    if (loan.Status != LoanStatus.Verified)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new LoanOperationResult(false, $"Loan in status '{loan.Status}' cannot be reviewed. Field verification is required first.", 400);
                    }

                    // Maker-Checker separation of duties: creator cannot approve their own application (including Admin)
                    var isSameCreator =
                        (!string.IsNullOrWhiteSpace(loan.CreatedByUserId) && !string.IsNullOrWhiteSpace(_tenant.UserId) &&
                         string.Equals(loan.CreatedByUserId, _tenant.UserId, StringComparison.OrdinalIgnoreCase))
                        || (string.IsNullOrWhiteSpace(loan.CreatedByUserId) && !string.IsNullOrWhiteSpace(loan.CreatedBy) &&
                            !string.IsNullOrWhiteSpace(_tenant.UserName) &&
                            string.Equals(loan.CreatedBy, _tenant.UserName, StringComparison.OrdinalIgnoreCase));

                    if (isSameCreator)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new LoanOperationResult(false, "Maker-checker policy prohibits approving your own loan application.", 403);
                    }

                    var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == loan.MemberId, ct);
                    if (member is null)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new LoanOperationResult(false, "Member not found.", 404);
                    }

                    if (!CanAccessBranch(member.BranchId))
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new LoanOperationResult(false, "You are not authorized to approve a loan for another branch member.", 403);
                    }

                    if (member.Status != MemberStatus.Active || member.VerificationStatus != KycVerificationStatus.Verified)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new LoanOperationResult(false, "Cannot approve loan: member must be Active and KYC Verified.", 400);
                    }

                    var effectiveApproved = request.ApprovedAmount > 0
                        ? request.ApprovedAmount
                        : (loan.RecommendedAmount ?? loan.RequestedAmount);

                    if (effectiveApproved <= 0)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new LoanOperationResult(false, "Approved amount must be greater than zero.", 400);
                    }

                    if (loan.LoanProduct is not null &&
                        (effectiveApproved < loan.LoanProduct.MinAmount || effectiveApproved > loan.LoanProduct.MaxAmount))
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new LoanOperationResult(false, $"Approved amount must be between {loan.LoanProduct.MinAmount:N0} and {loan.LoanProduct.MaxAmount:N0}.", 400);
                    }

                    loan.ApprovedAmount = effectiveApproved;
                    loan.Status = LoanStatus.Approved;
                    loan.ApprovedDate = DateOnly.FromDateTime(DateTime.UtcNow);

                    var approveRemarks = string.IsNullOrWhiteSpace(request.Remarks)
                        ? $"{loan.Status} by {_tenant.UserName ?? "system"}"
                        : request.Remarks.Trim();
                    loan.ApprovalRemarks = approveRemarks;

                    _db.LoanApprovalHistories.Add(new LoanApprovalHistory
                    {
                        TenantId = _tenant.TenantId,
                        LoanId = loan.Id,
                        Stage = loan.Status.ToString(),
                        ActorName = _tenant.UserName ?? "system",
                        ActorRole = _tenant.UserRole ?? AppRoles.Manager,
                        Amount = loan.ApprovedAmount,
                        Remarks = approveRemarks
                    });

                    _db.AuditLogs.Add(new AuditLog
                    {
                        TenantId = _tenant.TenantId,
                        BranchId = loan.BranchId,
                        Module = "Loan Management",
                        Action = $"{loan.Status} Loan Application",
                        RefId = loan.LoanCode,
                        ActorName = _tenant.UserName ?? "system",
                        ActorRole = _tenant.UserRole ?? AppRoles.Manager,
                        Details = $"{loan.LoanCode} -> {loan.Status}. {approveRemarks}"
                    });

                    await _db.SaveChangesAsync(ct);
                    if (tx is not null) await tx.CommitAsync(ct);
                    return new LoanOperationResult(true, null, 200, loan.Id, loan.LoanCode, loan.Status.ToString());
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    return new LoanOperationResult(false, "This loan application was modified concurrently. Please refresh and try again.", 409);
                }
                catch
                {
                    if (tx is not null) await tx.RollbackAsync(ct);
                    throw;
                }
            }

            return ownsTx
                ? await _db.Database.CreateExecutionStrategy().ExecuteAsync(ExecuteApproveAsync)
                : await ExecuteApproveAsync();
        }

        var nonApproveLoan = await _db.Loans.Include(l => l.LoanProduct).FirstOrDefaultAsync(l => l.Id == id, ct);
        if (nonApproveLoan is null)
            return new LoanOperationResult(false, "Loan application not found.", 404);

        if (!CanAccessBranch(nonApproveLoan.BranchId))
            return new LoanOperationResult(false, "You are not authorized to review applications in another branch.", 403);

        if (nonApproveLoan.Status != LoanStatus.Verified)
            return new LoanOperationResult(false, $"Loan in status '{nonApproveLoan.Status}' cannot be reviewed. Field verification is required first.", 400);

        nonApproveLoan.Status = decision.Equals("Returned", StringComparison.OrdinalIgnoreCase)
            ? LoanStatus.Returned
            : LoanStatus.Rejected;

        var remarks = string.IsNullOrWhiteSpace(request.Remarks)
            ? $"{nonApproveLoan.Status} by {_tenant.UserName ?? "system"}"
            : request.Remarks.Trim();

        nonApproveLoan.ApprovalRemarks = remarks;

        _db.LoanApprovalHistories.Add(new LoanApprovalHistory
        {
            TenantId = _tenant.TenantId,
            LoanId = nonApproveLoan.Id,
            Stage = nonApproveLoan.Status.ToString(),
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Amount = nonApproveLoan.RequestedAmount,
            Remarks = remarks
        });

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = nonApproveLoan.BranchId,
            Module = "Loan Management",
            Action = $"{nonApproveLoan.Status} Loan Application",
            RefId = nonApproveLoan.LoanCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Details = $"{nonApproveLoan.LoanCode} -> {nonApproveLoan.Status}. {remarks}"
        });

        try
        {
            await _db.SaveChangesAsync(ct);
            return new LoanOperationResult(true, null, 200, nonApproveLoan.Id, nonApproveLoan.LoanCode, nonApproveLoan.Status.ToString());
        }
        catch (DbUpdateConcurrencyException)
        {
            return new LoanOperationResult(false, "This loan application was modified concurrently. Please refresh and try again.", 409);
        }
    }
}
