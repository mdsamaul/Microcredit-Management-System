using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public sealed class CollectionService : ICollectionService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public CollectionService(AppDbContext db, ITenantContext tenant)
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

    private static decimal R2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public async Task<CollectionHistoryResultDto> GetCollectionsAsync(CollectionFilterRequest filter, CancellationToken ct = default)
    {
        if (filter.FromDate.HasValue && filter.ToDate.HasValue && filter.FromDate.Value > filter.ToDate.Value)
            throw new ArgumentException("From date cannot be later than To date.");

        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize <= 0 ? 15 : filter.PageSize, 1, 100);
        var isLocked = IsBranchLocked;
        var effectiveBranchId = isLocked ? _tenant.BranchId : filter.BranchId;

        var q = _db.LoanCollections.AsNoTracking()
            .Include(c => c.Branch)
            .Include(c => c.Loan)
            .Include(c => c.Member)
            .AsQueryable();

        if (effectiveBranchId.HasValue)
            q = q.Where(c => c.BranchId == effectiveBranchId.Value);

        if (filter.LoanId.HasValue)
            q = q.Where(c => c.LoanId == filter.LoanId.Value);

        if (filter.Status.HasValue)
            q = q.Where(c => c.Status == filter.Status.Value);

        if (!string.IsNullOrWhiteSpace(filter.Officer))
        {
            var off = filter.Officer.Trim();
            q = q.Where(c => c.CollectorName == off);
        }

        if (!string.IsNullOrWhiteSpace(filter.PaymentMethod))
        {
            var pm = filter.PaymentMethod.Trim();
            q = q.Where(c => c.PaymentMethod == pm);
        }

        if (filter.FromDate.HasValue)
            q = q.Where(c => c.CollectionDate >= filter.FromDate.Value);

        if (filter.ToDate.HasValue)
            q = q.Where(c => c.CollectionDate <= filter.ToDate.Value);

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim();
            q = q.Where(c =>
                c.ReceiptNo.Contains(s) ||
                (c.ReferenceNo != null && c.ReferenceNo.Contains(s)) ||
                (c.Loan != null && c.Loan.LoanCode.Contains(s)) ||
                (c.Member != null && (c.Member.MemberCode.Contains(s) || c.Member.FullName.Contains(s) || c.Member.NidNumber.Contains(s))));
        }

        var totalCount = await q.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var postedAgg = await q
            .Where(c => c.Status == CollectionStatus.Posted)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Prin = g.Sum(x => x.PrincipalPaid),
                Int = g.Sum(x => x.InterestPaid),
                Pen = g.Sum(x => x.PenaltyPaid),
                Tot = g.Sum(x => x.TotalPaid)
            })
            .FirstOrDefaultAsync(ct);

        var items = await q
            .OrderByDescending(c => c.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new CollectionReceiptDto(
                c.Id,
                c.ReceiptNo,
                c.CollectionDate,
                c.Loan != null ? c.Loan.LoanCode : string.Empty,
                c.Member != null ? c.Member.MemberCode : string.Empty,
                c.Member != null ? c.Member.FullName : string.Empty,
                c.PrincipalPaid,
                c.InterestPaid,
                c.PenaltyPaid,
                c.TotalPaid,
                c.PaymentMethod,
                c.PaymentType.ToString(),
                c.Status.ToString(),
                c.CollectorName,
                c.CashierVerified,
                c.VerifiedBy,
                c.Remarks,
                c.ReferenceNo,
                c.Branch != null ? c.Branch.NameEn : string.Empty,
                0m,
                c.ReversalReason))
            .ToListAsync(ct);

        var branchQuery = _db.Branches.AsNoTracking().Where(b => b.IsActive);
        if (isLocked && _tenant.BranchId.HasValue)
            branchQuery = branchQuery.Where(b => b.Id == _tenant.BranchId.Value);

        var branches = await branchQuery
            .OrderBy(b => b.BranchCode)
            .Select(b => new LoanOptionDto(b.Id, $"{b.NameEn} ({b.BranchCode})"))
            .ToListAsync(ct);

        var officersQuery = _db.LoanCollections.AsNoTracking().AsQueryable();
        if (effectiveBranchId.HasValue)
            officersQuery = officersQuery.Where(c => c.BranchId == effectiveBranchId.Value);

        var officers = await officersQuery
            .Select(c => c.CollectorName)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(ct);

        return new CollectionHistoryResultDto(
            items,
            totalCount,
            page,
            pageSize,
            totalPages,
            postedAgg?.Prin ?? 0m,
            postedAgg?.Int ?? 0m,
            postedAgg?.Pen ?? 0m,
            postedAgg?.Tot ?? 0m,
            isLocked,
            effectiveBranchId,
            branches,
            officers);
    }

    public async Task<List<CollectorSummaryItemDto>> GetCollectorSummaryAsync(
        Guid? branchId = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CancellationToken ct = default)
    {
        if (fromDate.HasValue && toDate.HasValue && fromDate.Value > toDate.Value)
            throw new ArgumentException("From date cannot be later than To date.");

        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;
        var q = _db.LoanCollections.AsNoTracking()
            .Where(c => c.Status == CollectionStatus.Posted);

        if (effectiveBranchId.HasValue)
            q = q.Where(c => c.BranchId == effectiveBranchId.Value);

        if (fromDate.HasValue)
            q = q.Where(c => c.CollectionDate >= fromDate.Value);

        if (toDate.HasValue)
            q = q.Where(c => c.CollectionDate <= toDate.Value);

        var rows = await q
            .GroupBy(c => c.CollectorName)
            .Select(g => new
            {
                CollectorName = g.Key,
                ReceiptCount = g.Count(),
                PrincipalCollected = g.Sum(x => x.PrincipalPaid),
                InterestCollected = g.Sum(x => x.InterestPaid),
                TotalCollected = g.Sum(x => x.TotalPaid)
            })
            .OrderByDescending(x => x.TotalCollected)
            .ToListAsync(ct);

        return rows.Select(x => new CollectorSummaryItemDto(
            x.CollectorName,
            x.ReceiptCount,
            x.PrincipalCollected,
            x.InterestCollected,
            x.TotalCollected)).ToList();
    }

    public async Task<List<CollectionLoanOptionDto>> SearchActiveLoansAsync(string? search = null, Guid? branchId = null, CancellationToken ct = default)
    {
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var q = _db.Loans.AsNoTracking()
            .Include(l => l.Branch)
            .Include(l => l.Member)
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
                    l.Member.NidNumber.Contains(s))));
        }

        var loans = await q.OrderBy(l => l.LoanCode).Take(100).ToListAsync(ct);

        return loans.Select(l =>
        {
            var unpaid = l.ScheduleItems
                .Where(s => s.Status != ScheduleItemStatus.Paid && s.Status != ScheduleItemStatus.Advance)
                .OrderBy(s => s.InstallmentNo)
                .Select(s =>
                {
                    var remP = Math.Max(0m, R2(s.PrincipalDue - s.PrincipalPaid));
                    var remI = Math.Max(0m, R2(s.InterestDue - s.InterestPaid));
                    var remT = R2(remP + remI);
                    return new CollectionScheduleItemDto(
                        s.InstallmentNo,
                        s.DueDate,
                        s.PrincipalDue,
                        s.InterestDue,
                        s.TotalDue,
                        s.PrincipalPaid,
                        s.InterestPaid,
                        s.TotalPaid,
                        remP,
                        remI,
                        remT,
                        s.Status.ToString(),
                        s.DueDate < today);
                })
                .ToList();

            var next = unpaid.FirstOrDefault();
            return new CollectionLoanOptionDto(
                l.Id,
                l.LoanCode,
                l.BranchId,
                l.Branch?.NameEn ?? string.Empty,
                l.Member?.MemberCode ?? string.Empty,
                l.Member?.FullName ?? string.Empty,
                l.Member?.NidNumber ?? string.Empty,
                l.Frequency.ToString(),
                R2(unpaid.Sum(x => x.RemainingTotal)),
                R2(unpaid.Where(x => x.IsOverdue).Sum(x => x.RemainingTotal)),
                next?.InstallmentNo,
                next?.DueDate,
                next?.RemainingTotal ?? 0m,
                unpaid);
        }).ToList();
    }

    public async Task<CollectionReceiptDto?> GetReceiptAsync(Guid id, CancellationToken ct = default)
    {
        var c = await _db.LoanCollections.AsNoTracking()
            .Include(x => x.Branch)
            .Include(x => x.Loan!).ThenInclude(l => l.ScheduleItems)
            .Include(x => x.Member)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (c is null || !CanAccessBranch(c.BranchId))
            return null;

        var remaining = c.Loan is null
            ? 0m
            : R2(c.Loan.ScheduleItems.Sum(s => Math.Max(0m, s.TotalDue - s.TotalPaid)));

        return new CollectionReceiptDto(
            c.Id,
            c.ReceiptNo,
            c.CollectionDate,
            c.Loan?.LoanCode ?? string.Empty,
            c.Member?.MemberCode ?? string.Empty,
            c.Member?.FullName ?? string.Empty,
            c.PrincipalPaid,
            c.InterestPaid,
            c.PenaltyPaid,
            c.TotalPaid,
            c.PaymentMethod,
            c.PaymentType.ToString(),
            c.Status.ToString(),
            c.CollectorName,
            c.CashierVerified,
            c.VerifiedBy,
            c.Remarks,
            c.ReferenceNo,
            c.Branch?.NameEn ?? string.Empty,
            remaining,
            c.ReversalReason);
    }

    public async Task<CollectionOperationResult> CollectAsync(RecordCollectionRequest request, CancellationToken ct = default)
    {
        var amount = R2(request.Amount);
        var penalty = R2(request.Penalty);
        if (amount <= 0m)
            return new CollectionOperationResult(false, "Collection amount must be greater than zero.", 400);

        if (penalty < 0m)
            return new CollectionOperationResult(false, "Penalty amount cannot be negative.", 400);

        var method = string.IsNullOrWhiteSpace(request.PaymentMethod) ? "Cash" : request.PaymentMethod.Trim();
        if (!method.Equals("Cash", StringComparison.OrdinalIgnoreCase) &&
            !method.Equals("Bank", StringComparison.OrdinalIgnoreCase) &&
            !method.Equals("Cheque", StringComparison.OrdinalIgnoreCase))
        {
            return new CollectionOperationResult(false, "Payment method must be Cash, Bank, or Cheque.", 400);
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
            return new CollectionOperationResult(false, "Loan not found.", 404);

        if (!CanAccessBranch(loan.BranchId))
            return new CollectionOperationResult(false, "You are not authorized to collect payments for another branch.", 403);

        if (loan.Status != LoanStatus.Active)
            return new CollectionOperationResult(false, "Only Active loans can accept installment collections.", 400);

        if (loan.Branch is not { IsActive: true })
            return new CollectionOperationResult(false, "Loan branch is inactive.", 400);

        var payDate = request.CollectionDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var eligibleQuery = loan.ScheduleItems
            .Where(s => s.Status != ScheduleItemStatus.Paid && s.Status != ScheduleItemStatus.Advance)
            .Where(s => !request.OnlyFuture || s.DueDate > payDate);

        if (request.SelectedInstallmentNos is { Count: > 0 })
        {
            var selectedSet = request.SelectedInstallmentNos.ToHashSet();
            eligibleQuery = eligibleQuery.Where(s => selectedSet.Contains(s.InstallmentNo));
        }

        var eligibleRows = eligibleQuery.OrderBy(s => s.InstallmentNo).ToList();
        if (eligibleRows.Count == 0)
        {
            return new CollectionOperationResult(
                false,
                request.OnlyFuture ? "No future unpaid installments found for advance payment." : "All eligible installments are already paid.",
                400);
        }

        var eligibleOutstanding = R2(eligibleRows.Sum(s =>
            Math.Max(0m, s.InterestDue - s.InterestPaid) + Math.Max(0m, s.PrincipalDue - s.PrincipalPaid)));

        if (amount > eligibleOutstanding)
        {
            return new CollectionOperationResult(
                false,
                $"Collection amount ({amount:N2}) exceeds eligible outstanding balance ({eligibleOutstanding:N2}).",
                400);
        }

        decimal remaining = amount;
        decimal totalInterestAlloc = 0m;
        decimal totalPrincipalAlloc = 0m;

        foreach (var row in eligibleRows)
        {
            if (remaining <= 0m) break;

            var intRem = Math.Max(0m, R2(row.InterestDue - row.InterestPaid));
            var intPay = Math.Min(remaining, intRem);
            row.InterestPaid = R2(row.InterestPaid + intPay);
            remaining = R2(remaining - intPay);
            totalInterestAlloc = R2(totalInterestAlloc + intPay);

            var prinRem = Math.Max(0m, R2(row.PrincipalDue - row.PrincipalPaid));
            var prinPay = Math.Min(remaining, prinRem);
            row.PrincipalPaid = R2(row.PrincipalPaid + prinPay);
            remaining = R2(remaining - prinPay);
            totalPrincipalAlloc = R2(totalPrincipalAlloc + prinPay);

            row.TotalPaid = R2(row.PrincipalPaid + row.InterestPaid);
            row.PaidDate = payDate;

            if (row.PrincipalPaid >= row.PrincipalDue && row.InterestPaid >= row.InterestDue)
            {
                row.Status = request.IsAdvance && row.DueDate > payDate
                    ? ScheduleItemStatus.Advance
                    : ScheduleItemStatus.Paid;
            }
            else if (row.TotalPaid > 0m)
            {
                row.Status = ScheduleItemStatus.Partial;
            }
        }

        var totalCollected = R2(totalPrincipalAlloc + totalInterestAlloc + penalty);
        if (totalPrincipalAlloc + totalInterestAlloc <= 0m || totalCollected <= 0m)
            return new CollectionOperationResult(false, "Unable to allocate payment to schedule.", 400);

        // Accounting readiness check (fail-closed)
        var payCode = normalizedMethod is "Bank" or "Cheque" ? "1020" : "1010";
        var coa = await _db.ChartOfAccounts.AsNoTracking()
            .Where(a => a.IsActive && (a.AccountCode == payCode || a.AccountCode == "1030" || a.AccountCode == "4010" || a.AccountCode == "4030"))
            .ToDictionaryAsync(a => a.AccountCode, a => a.Id, ct);

        if (!coa.TryGetValue(payCode, out var cashBankAccId))
            return new CollectionOperationResult(false, $"Accounting configuration incomplete: active GL account {payCode} is required.", 400);

        if (totalPrincipalAlloc > 0m && !coa.ContainsKey("1030"))
            return new CollectionOperationResult(false, "Accounting configuration incomplete: active GL account 1030 (Loan Portfolio Receivable) is required.", 400);

        if (totalInterestAlloc > 0m && !coa.ContainsKey("4010"))
            return new CollectionOperationResult(false, "Accounting configuration incomplete: active GL account 4010 (Loan Interest Income) is required.", 400);

        if (penalty > 0m && !coa.ContainsKey("4030"))
            return new CollectionOperationResult(false, "Accounting configuration incomplete: active GL account 4030 (Overdue Penalty Income) is required.", 400);

        var lines = new List<VoucherLine>
        {
            new()
            {
                TenantId = _tenant.TenantId,
                AccountId = cashBankAccId,
                Debit = totalCollected,
                Credit = 0m,
                Memo = $"Loan collection via {normalizedMethod} ({loan.LoanCode})"
            }
        };

        if (totalPrincipalAlloc > 0m)
        {
            lines.Add(new VoucherLine
            {
                TenantId = _tenant.TenantId,
                AccountId = coa["1030"],
                Debit = 0m,
                Credit = totalPrincipalAlloc,
                Memo = $"Principal recovery ({loan.LoanCode})"
            });
        }

        if (totalInterestAlloc > 0m)
        {
            lines.Add(new VoucherLine
            {
                TenantId = _tenant.TenantId,
                AccountId = coa["4010"],
                Debit = 0m,
                Credit = totalInterestAlloc,
                Memo = $"Interest collection ({loan.LoanCode})"
            });
        }

        if (penalty > 0m)
        {
            lines.Add(new VoucherLine
            {
                TenantId = _tenant.TenantId,
                AccountId = coa["4030"],
                Debit = 0m,
                Credit = penalty,
                Memo = $"Overdue penalty collection ({loan.LoanCode})"
            });
        }

        var totalDr = R2(lines.Sum(l => l.Debit));
        var totalCr = R2(lines.Sum(l => l.Credit));
        if (totalDr != totalCr || totalDr != totalCollected)
            return new CollectionOperationResult(false, "Double-entry collection journal is not balanced.", 500);

        var allPaid = loan.ScheduleItems.All(s => s.Status == ScheduleItemStatus.Paid || s.Status == ScheduleItemStatus.Advance);
        var payType = allPaid
            ? CollectionPaymentType.Settlement
            : (request.IsAdvance ? CollectionPaymentType.Advance : (eligibleRows.First().Status == ScheduleItemStatus.Partial ? CollectionPaymentType.Partial : CollectionPaymentType.Regular));

        if (allPaid)
        {
            loan.Status = LoanStatus.Closed;
            loan.ClosedDate = payDate;
        }

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(_db, _tenant.TenantId, loan.BranchId, payDate, ct);
            if (!dateLock.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CollectionOperationResult(false, dateLock.ErrorMessage!, dateLock.StatusCode);
            }

            var isCashier = _tenant.UserRole is AppRoles.Cashier or AppRoles.Admin or AppRoles.Manager;
            var receiptNo = await NextReceiptNoAsync(ct, 0);
            var voucherNo = await NextVoucherNoAsync(VoucherType.RV, ct, 0);
            var refNo = string.IsNullOrWhiteSpace(request.ReferenceNo) ? null : request.ReferenceNo.Trim();

            var collection = new LoanCollection
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                LoanId = loan.Id,
                MemberId = loan.MemberId,
                ReceiptNo = receiptNo,
                CollectionDate = payDate,
                PrincipalPaid = totalPrincipalAlloc,
                InterestPaid = totalInterestAlloc,
                PenaltyPaid = penalty,
                TotalPaid = totalCollected,
                PaymentMethod = normalizedMethod,
                PaymentType = payType,
                Status = CollectionStatus.Posted,
                CollectorName = _tenant.UserName ?? "system",
                CashierVerified = isCashier,
                VerifiedBy = isCashier ? (_tenant.UserName ?? "system") : null,
                VerifiedAtUtc = isCashier ? DateTime.UtcNow : null,
                Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim(),
                ReferenceNo = refNo
            };

            var voucher = new Voucher
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                VoucherNo = voucherNo,
                VoucherType = VoucherType.RV,
                PostingDate = payDate,
                Narration = $"Loan Collection — {loan.LoanCode} ({receiptNo})",
                ReferenceNo = receiptNo,
                TotalDebit = totalDr,
                TotalCredit = totalCr,
                Status = VoucherStatus.Posted,
                PostedBy = _tenant.UserName ?? "system",
                Lines = lines
            };

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                Module = "Collection Management",
                Action = "Posted Installment Collection",
                RefId = receiptNo,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
                Details = $"Collected {totalCollected:N2} (P:{totalPrincipalAlloc:N2}, I:{totalInterestAlloc:N2}, Pen:{penalty:N2}) for {loan.LoanCode}; Voucher={voucherNo}"
            };

            _db.LoanCollections.Add(collection);
            _db.Vouchers.Add(voucher);
            _db.AuditLogs.Add(audit);

            const int maxRetries = 5;
            var activeTx = tx ?? _db.Database.CurrentTransaction;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("CollectionSave", ct);

                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("CollectionSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsReceiptOrVoucherConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("CollectionSave", ct);

                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new CollectionOperationResult(false, "Unable to allocate unique receipt/voucher number under concurrent requests. Please retry.", 409);
                    }

                    receiptNo = await NextReceiptNoAsync(ct, attempt + 1);
                    voucherNo = await NextVoucherNoAsync(VoucherType.RV, ct, attempt + 1);
                    collection.ReceiptNo = receiptNo;
                    voucher.VoucherNo = voucherNo;
                    voucher.ReferenceNo = receiptNo;
                    voucher.Narration = $"Loan Collection — {loan.LoanCode} ({receiptNo})";
                    audit.RefId = receiptNo;
                    audit.Details = $"Collected {totalCollected:N2} (P:{totalPrincipalAlloc:N2}, I:{totalInterestAlloc:N2}, Pen:{penalty:N2}) for {loan.LoanCode}; Voucher={voucherNo}";
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);

            var remainingLoanBal = R2(loan.ScheduleItems.Sum(s => Math.Max(0m, s.TotalDue - s.TotalPaid)));
            return new CollectionOperationResult(
                true,
                null,
                200,
                collection.Id,
                collection.ReceiptNo,
                loan.LoanCode,
                loan.Status.ToString(),
                collection.PrincipalPaid,
                collection.InterestPaid,
                collection.PenaltyPaid,
                collection.TotalPaid,
                remainingLoanBal,
                collection.PaymentType.ToString(),
                collection.CashierVerified,
                voucherNo);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new CollectionOperationResult(false, "Loan schedule was modified concurrently by another request. Please refresh and try again.", 409);
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new CollectionOperationResult(false, "Concurrent collection conflict occurred. Please retry.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<CollectionVerifyResult> VerifyCashAsync(Guid id, CancellationToken ct = default)
    {
        var c = await _db.LoanCollections.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is null)
            return new CollectionVerifyResult(false, "Collection receipt not found.", 404);

        if (!CanAccessBranch(c.BranchId))
            return new CollectionVerifyResult(false, "You are not authorized to verify receipts in another branch.", 403);

        if (c.Status == CollectionStatus.Reversed)
            return new CollectionVerifyResult(false, "Reversed receipt cannot be verified.", 400);

        if (c.CashierVerified)
            return new CollectionVerifyResult(true, null, 200, c.Id, c.ReceiptNo, true, c.VerifiedBy);

        c.CashierVerified = true;
        c.VerifiedBy = _tenant.UserName ?? "system";
        c.VerifiedAtUtc = DateTime.UtcNow;

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = c.BranchId,
            Module = "Collection Management",
            Action = "Verified Collection Cash",
            RefId = c.ReceiptNo,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
            Details = $"Cashier verified receipt {c.ReceiptNo} ({c.TotalPaid:N2})"
        });

        await _db.SaveChangesAsync(ct);
        return new CollectionVerifyResult(true, null, 200, c.Id, c.ReceiptNo, c.CashierVerified, c.VerifiedBy);
    }

    public async Task<CollectionReversalResult> ReverseAsync(Guid id, ReverseCollectionRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            return new CollectionReversalResult(false, "Reversal reason is required for audit trail.", 400);

        var c = await _db.LoanCollections.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is null)
            return new CollectionReversalResult(false, "Collection receipt not found.", 404);

        if (!CanAccessBranch(c.BranchId))
            return new CollectionReversalResult(false, "You are not authorized to reverse receipts in another branch.", 403);

        if (c.Status == CollectionStatus.Reversed)
            return new CollectionReversalResult(false, "Receipt is already reversed.", 409);

        var isSettlementReceipt = await _db.LoanSettlements.AsNoTracking().AnyAsync(s => s.ReceiptNo == c.ReceiptNo, ct);
        if (isSettlementReceipt)
        {
            return new CollectionReversalResult(
                false,
                "Loan settlement receipts cannot be reversed through the ordinary installment collection reversal workflow.",
                400);
        }

        var hasLaterPosted = await _db.LoanCollections.AsNoTracking()
            .AnyAsync(x => x.LoanId == c.LoanId && x.Status == CollectionStatus.Posted && x.CreatedAtUtc > c.CreatedAtUtc, ct);
        if (hasLaterPosted)
        {
            return new CollectionReversalResult(
                false,
                "Cannot reverse an earlier receipt while later posted collections exist on this loan. Reverse newer receipts first.",
                409);
        }

        var loan = await _db.Loans.Include(l => l.ScheduleItems).FirstOrDefaultAsync(l => l.Id == c.LoanId, ct);
        var origVoucher = await _db.Vouchers
            .Include(v => v.Lines)
            .FirstOrDefaultAsync(v => v.BranchId == c.BranchId &&
                                      v.VoucherType == VoucherType.RV &&
                                      v.Status == VoucherStatus.Posted &&
                                      v.ReferenceNo == c.ReceiptNo, ct);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var todayDate = DateOnly.FromDateTime(DateTime.UtcNow);
            var dateLock = await BusinessDateLockHelper.AcquireAndEnsureOpenAsync(
                _db, _tenant.TenantId, c.BranchId, new[] { c.CollectionDate, todayDate }, ct);
            if (!dateLock.IsOpen)
            {
                if (tx is not null) await tx.RollbackAsync(ct);
                return new CollectionReversalResult(false, dateLock.ErrorMessage!, dateLock.StatusCode);
            }

            if (loan is not null)
            {
                decimal pBack = c.PrincipalPaid;
                decimal iBack = c.InterestPaid;
                foreach (var row in loan.ScheduleItems.OrderByDescending(s => s.InstallmentNo))
                {
                    if (pBack <= 0m && iBack <= 0m) break;

                    var dp = Math.Min(pBack, row.PrincipalPaid);
                    row.PrincipalPaid = R2(row.PrincipalPaid - dp);
                    pBack = R2(pBack - dp);

                    var di = Math.Min(iBack, row.InterestPaid);
                    row.InterestPaid = R2(row.InterestPaid - di);
                    iBack = R2(iBack - di);

                    row.TotalPaid = R2(row.PrincipalPaid + row.InterestPaid);
                    if (row.TotalPaid <= 0m)
                    {
                        row.Status = ScheduleItemStatus.Due;
                        row.PaidDate = null;
                    }
                    else if (row.TotalPaid < row.TotalDue)
                    {
                        row.Status = ScheduleItemStatus.Partial;
                    }
                }

                if (loan.Status == LoanStatus.Closed)
                {
                    loan.Status = LoanStatus.Active;
                    loan.ClosedDate = null;
                }
            }

            var reason = request.Reason.Trim();
            c.Status = CollectionStatus.Reversed;
            c.ReversalReason = reason;
            c.ReversedAtUtc = DateTime.UtcNow;

            string? revVoucherNo = null;
            Voucher? reversingVoucher = null;
            if (origVoucher is not null)
            {
                revVoucherNo = await NextVoucherNoAsync(VoucherType.JV, ct, 0);
                reversingVoucher = new Voucher
                {
                    TenantId = _tenant.TenantId,
                    BranchId = origVoucher.BranchId,
                    VoucherNo = revVoucherNo,
                    VoucherType = VoucherType.JV,
                    PostingDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    Narration = $"Reversal of {origVoucher.VoucherNo} ({c.ReceiptNo}): {reason}",
                    ReferenceNo = origVoucher.VoucherNo,
                    TotalDebit = origVoucher.TotalCredit,
                    TotalCredit = origVoucher.TotalDebit,
                    Status = VoucherStatus.Posted,
                    PostedBy = _tenant.UserName ?? "system",
                    ReversedVoucherId = origVoucher.Id,
                    Lines = origVoucher.Lines.Select(l => new VoucherLine
                    {
                        TenantId = _tenant.TenantId,
                        AccountId = l.AccountId,
                        Debit = l.Credit,
                        Credit = l.Debit,
                        Memo = $"Reversal: {l.Memo}"
                    }).ToList()
                };

                origVoucher.Status = VoucherStatus.Reversed;
                origVoucher.ReversalReason = reason;
                origVoucher.ReversedAtUtc = DateTime.UtcNow;
                _db.Vouchers.Add(reversingVoucher);
            }

            if (string.Equals(c.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase))
            {
                var affectedHandover = await _db.CashHandovers
                    .FirstOrDefaultAsync(h => h.TenantId == _tenant.TenantId &&
                                              h.BranchId == c.BranchId &&
                                              h.HandoverDate == c.CollectionDate &&
                                              h.OfficerUserName == c.CollectorName &&
                                              h.Stage != CashHandoverStage.Rejected, ct);
                if (affectedHandover is not null)
                {
                    affectedHandover.DiscrepancyStatus = DiscrepancyResolutionStatus.PendingReview;
                    _db.CashHandoverHistories.Add(new CashHandoverHistory
                    {
                        TenantId = _tenant.TenantId,
                        CashHandoverId = affectedHandover.Id,
                        BranchId = affectedHandover.BranchId,
                        Stage = affectedHandover.Stage,
                        Action = "Post-Handover Reversal Flagged",
                        ActorUserName = _tenant.UserName ?? "system",
                        ActorRole = _tenant.UserRole ?? AppRoles.Manager,
                        Remarks = $"Collection {c.ReceiptNo} ({c.TotalPaid:N2}) was reversed after handover submission: {reason}",
                        ActionAtUtc = DateTime.UtcNow
                    });
                }
            }

            var audit = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = c.BranchId,
                Module = "Collection Management",
                Action = "Reversed Collection Receipt",
                RefId = c.ReceiptNo,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
                Details = $"Reversed {c.TotalPaid:N2}. Reason: {reason}" + (revVoucherNo is null ? string.Empty : $"; ReversingVoucher={revVoucherNo}")
            };
            _db.AuditLogs.Add(audit);

            const int maxRetries = 5;
            var activeTx = tx ?? _db.Database.CurrentTransaction;
            for (var attempt = 0; attempt < maxRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("ReverseSave", ct);

                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("ReverseSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (reversingVoucher is not null && IsReceiptOrVoucherConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("ReverseSave", ct);

                    if (attempt == maxRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new CollectionReversalResult(false, "Unable to allocate reversing voucher number due to concurrency. Please retry.", 409);
                    }

                    revVoucherNo = await NextVoucherNoAsync(VoucherType.JV, ct, attempt + 1);
                    reversingVoucher.VoucherNo = revVoucherNo;
                    audit.Details = $"Reversed {c.TotalPaid:N2}. Reason: {reason}; ReversingVoucher={revVoucherNo}";
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);

            return new CollectionReversalResult(true, null, 200, c.Id, c.ReceiptNo, c.Status.ToString(), c.ReversalReason, revVoucherNo);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new CollectionReversalResult(false, "Receipt was modified concurrently. Please refresh and try again.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<ParReportResultDto> GetParReportAsync(Guid? branchId = null, CancellationToken ct = default)
    {
        var effectiveBranchId = IsBranchLocked ? _tenant.BranchId : branchId;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var q = _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active);

        if (effectiveBranchId.HasValue)
            q = q.Where(l => l.BranchId == effectiveBranchId.Value);

        var activeLoans = await q.ToListAsync(ct);
        decimal grossPortfolio = 0m, par1 = 0m, par30 = 0m, par60 = 0m, par90 = 0m;
        var overdueLoans = new List<ParLoanItemDto>();

        foreach (var l in activeLoans)
        {
            var outPrin = R2(l.ScheduleItems.Sum(s => Math.Max(0m, s.PrincipalDue - s.PrincipalPaid)));
            grossPortfolio = R2(grossPortfolio + outPrin);

            var oldestOverdue = l.ScheduleItems
                .Where(s => s.Status != ScheduleItemStatus.Paid && s.Status != ScheduleItemStatus.Advance && s.DueDate < today)
                .OrderBy(s => s.DueDate)
                .FirstOrDefault();

            if (oldestOverdue is not null)
            {
                var dpd = today.DayNumber - oldestOverdue.DueDate.DayNumber;
                if (dpd >= 1) par1 = R2(par1 + outPrin);
                if (dpd > 30) par30 = R2(par30 + outPrin);
                if (dpd > 60) par60 = R2(par60 + outPrin);
                if (dpd > 90) par90 = R2(par90 + outPrin);

                overdueLoans.Add(new ParLoanItemDto(
                    l.Id,
                    l.LoanCode,
                    l.Member?.FullName ?? string.Empty,
                    dpd,
                    outPrin,
                    oldestOverdue.DueDate));
            }
        }

        var par30Pct = grossPortfolio > 0m ? Math.Round(par30 * 100m / grossPortfolio, 2, MidpointRounding.AwayFromZero) : 0m;
        return new ParReportResultDto(today, grossPortfolio, par1, par30, par60, par90, par30Pct, overdueLoans);
    }

    private static bool IsReceiptOrVoucherConflict(Exception ex)
    {
        for (var cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is SqlException sqlEx &&
                (sqlEx.Number == 2601 || sqlEx.Number == 2627) &&
                (sqlEx.Message.Contains("ReceiptNo", StringComparison.OrdinalIgnoreCase) ||
                 sqlEx.Message.Contains("VoucherNo", StringComparison.OrdinalIgnoreCase)))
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

    private async Task<string> NextReceiptNoAsync(CancellationToken ct, int offset = 0)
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

    private async Task<string> NextVoucherNoAsync(VoucherType type, CancellationToken ct, int offset = 0)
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
}
