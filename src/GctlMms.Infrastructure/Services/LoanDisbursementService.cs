using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Domain.Services;
using GctlMms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Infrastructure.Services;

public sealed class LoanDisbursementService : ILoanDisbursementService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public LoanDisbursementService(AppDbContext db, ITenantContext tenant)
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

    public async Task<LoanDisbursementPageResultDto> GetDisbursementPageAsync(LoanDisbursementFilterRequest filter, CancellationToken ct = default)
    {
        if (filter.FromDate.HasValue && filter.ToDate.HasValue && filter.FromDate.Value > filter.ToDate.Value)
            throw new ArgumentException("From date cannot be later than To date.");

        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize <= 0 ? 15 : filter.PageSize, 1, 100);
        var isLocked = IsBranchLocked;
        var effectiveBranchId = isLocked ? _tenant.BranchId : filter.BranchId;

        var baseQuery = _db.Loans.AsNoTracking()
            .Include(l => l.Branch)
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .AsQueryable();

        if (effectiveBranchId.HasValue)
            baseQuery = baseQuery.Where(l => l.BranchId == effectiveBranchId.Value);

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim();
            baseQuery = baseQuery.Where(l =>
                l.LoanCode.Contains(s) ||
                (l.Member != null && (l.Member.MemberCode.Contains(s) || l.Member.FullName.Contains(s))));
        }

        var blockedCount = await baseQuery.CountAsync(l =>
            l.Status == LoanStatus.Pending || l.Status == LoanStatus.Verified || l.Status == LoanStatus.Returned, ct);

        var readyQuery = baseQuery.Where(l => l.Status == LoanStatus.Approved);
        if (filter.FromDate.HasValue)
            readyQuery = readyQuery.Where(l => (l.ApprovedDate ?? l.ApplicationDate) >= filter.FromDate.Value);
        if (filter.ToDate.HasValue)
            readyQuery = readyQuery.Where(l => (l.ApprovedDate ?? l.ApplicationDate) <= filter.ToDate.Value);

        var readyLoans = await readyQuery
            .OrderByDescending(l => l.ApprovedDate ?? l.ApplicationDate)
            .ThenByDescending(l => l.CreatedAtUtc)
            .Select(l => new LoanDisbursementReadyItemDto(
                l.Id,
                l.LoanCode,
                l.BranchId,
                l.Branch != null ? l.Branch.NameEn : string.Empty,
                l.Member != null ? l.Member.MemberCode : string.Empty,
                l.Member != null ? l.Member.FullName : string.Empty,
                l.LoanProduct != null ? l.LoanProduct.NameEn : string.Empty,
                l.ApprovedAmount,
                Math.Round(l.ApprovedAmount * (l.LoanProduct != null ? l.LoanProduct.ProcessingFeePercent : 1m) / 100m, 2, MidpointRounding.AwayFromZero),
                l.ApprovedDate))
            .ToListAsync(ct);

        var historyQuery = baseQuery.Where(l => l.Status == LoanStatus.Active || l.Status == LoanStatus.Closed);
        if (!string.IsNullOrWhiteSpace(filter.Method))
        {
            var m = filter.Method.Trim();
            historyQuery = historyQuery.Where(l => l.DisbursementMethod == m);
        }
        if (filter.FromDate.HasValue)
            historyQuery = historyQuery.Where(l => l.DisbursedDate >= filter.FromDate.Value);
        if (filter.ToDate.HasValue)
            historyQuery = historyQuery.Where(l => l.DisbursedDate <= filter.ToDate.Value);

        var totalHistory = await historyQuery.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalHistory / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var historyLoans = await historyQuery
            .OrderByDescending(l => l.DisbursedDate)
            .ThenByDescending(l => l.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new LoanDisbursementHistoryItemDto(
                l.Id,
                l.LoanCode,
                l.BranchId,
                l.Branch != null ? l.Branch.NameEn : string.Empty,
                l.Member != null ? l.Member.MemberCode : string.Empty,
                l.Member != null ? l.Member.FullName : string.Empty,
                l.LoanProduct != null ? l.LoanProduct.NameEn : string.Empty,
                l.DisbursementMethod ?? "Cash",
                l.ApprovedAmount,
                l.ProcessingFee + l.OtherDeductions,
                l.NetDisbursedAmount,
                l.DisbursedDate,
                l.Status.ToString()))
            .ToListAsync(ct);

        var branchQuery = _db.Branches.AsNoTracking().Where(b => b.IsActive);
        if (isLocked && _tenant.BranchId.HasValue)
            branchQuery = branchQuery.Where(b => b.Id == _tenant.BranchId.Value);

        var branches = await branchQuery
            .OrderBy(b => b.BranchCode)
            .Select(b => new LoanOptionDto(b.Id, $"{b.NameEn} ({b.BranchCode})"))
            .ToListAsync(ct);

        return new LoanDisbursementPageResultDto(
            readyLoans,
            historyLoans,
            blockedCount,
            totalHistory,
            page,
            pageSize,
            totalPages,
            isLocked,
            effectiveBranchId,
            branches);
    }

    public async Task<LoanDisbursementResult> DisburseAsync(Guid loanId, DisburseLoanRequest request, CancellationToken ct = default)
    {
        if (request.ProcessingFee < 0m || request.OtherDeductions < 0m)
            return new LoanDisbursementResult(false, "Processing fee and deductions cannot be negative.", 400);

        var method = string.IsNullOrWhiteSpace(request.DisbursementMethod) ? "Cash" : request.DisbursementMethod.Trim();
        if (!method.Equals("Cash", StringComparison.OrdinalIgnoreCase) &&
            !method.Equals("Bank", StringComparison.OrdinalIgnoreCase) &&
            !method.Equals("Cheque", StringComparison.OrdinalIgnoreCase))
        {
            return new LoanDisbursementResult(false, "Disbursement method must be Cash, Bank, or Cheque.", 400);
        }

        var loan = await _db.Loans
            .Include(l => l.Branch)
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == loanId, ct);

        if (loan is null)
            return new LoanDisbursementResult(false, "Loan not found.", 404);

        if (!CanAccessBranch(loan.BranchId))
            return new LoanDisbursementResult(false, "You are not authorized to disburse loans for another branch.", 403);

        if (loan.Status == LoanStatus.Active || loan.Status == LoanStatus.Closed)
            return new LoanDisbursementResult(false, $"Loan {loan.LoanCode} has already been disbursed.", 409);

        if (loan.Status != LoanStatus.Approved)
            return new LoanDisbursementResult(false, "Only Approved loans can be disbursed.", 400);

        if (loan.ScheduleItems.Count > 0)
            return new LoanDisbursementResult(false, $"Repayment schedule already exists for loan {loan.LoanCode}.", 409);

        if (loan.ApprovedAmount <= 0m)
            return new LoanDisbursementResult(false, "Approved amount must be greater than zero.", 400);

        if (loan.Branch is not { IsActive: true })
            return new LoanDisbursementResult(false, "Loan branch is inactive.", 400);

        if (loan.Member is not { Status: MemberStatus.Active, VerificationStatus: KycVerificationStatus.Verified })
            return new LoanDisbursementResult(false, "Member must be Active and KYC Verified to disburse.", 400);

        if (loan.LoanProduct is not { IsActive: true })
            return new LoanDisbursementResult(false, "Loan product is inactive.", 400);

        var fee = R2(request.ProcessingFee);
        var otherDed = R2(request.OtherDeductions);
        if (otherDed > 0m)
        {
            return new LoanDisbursementResult(
                false,
                "Other deductions are not permitted: no deduction liability GL account is configured in Chart of Accounts.",
                400);
        }

        var netDisbursed = R2(loan.ApprovedAmount - fee);
        if (netDisbursed <= 0m)
            return new LoanDisbursementResult(false, "Net disbursement amount must be positive.", 400);

        // Accounting readiness check (fail-closed)
        var payCode = method.Equals("Bank", StringComparison.OrdinalIgnoreCase) ||
                      method.Equals("Cheque", StringComparison.OrdinalIgnoreCase)
            ? "1020"
            : "1010";

        var coa = await _db.ChartOfAccounts.AsNoTracking()
            .Where(a => a.IsActive && (a.AccountCode == payCode || a.AccountCode == "1030" || a.AccountCode == "4020"))
            .ToDictionaryAsync(a => a.AccountCode, a => a.Id, ct);

        if (!coa.TryGetValue("1030", out var portfolioAccId) || !coa.TryGetValue(payCode, out var cashBankAccId))
        {
            return new LoanDisbursementResult(
                false,
                $"Accounting configuration incomplete: active GL accounts 1030 and {payCode} are required for disbursement.",
                400);
        }

        Guid? feeAccId = null;
        if (fee > 0m)
        {
            if (!coa.TryGetValue("4020", out var resolvedFeeAccId))
            {
                return new LoanDisbursementResult(
                    false,
                    "Accounting configuration incomplete: active GL account 4020 is required for processing fee income.",
                    400);
            }
            feeAccId = resolvedFeeAccId;
        }

        // Prevent duplicate disbursement voucher
        var existingVoucher = await _db.Vouchers.AsNoTracking()
            .AnyAsync(v => v.BranchId == loan.BranchId &&
                           v.VoucherType == VoucherType.PV &&
                           v.Status == VoucherStatus.Posted &&
                           v.ReferenceNo == loan.LoanCode, ct);
        if (existingVoucher)
            return new LoanDisbursementResult(false, $"A posted disbursement voucher already exists for {loan.LoanCode}.", 409);

        var sched = LoanScheduleCalculator.Generate(
            loan.ApprovedAmount,
            loan.AnnualInterestRate,
            loan.InstallmentCount,
            loan.InterestMethod,
            loan.RepaymentMethod,
            loan.Frequency,
            loan.FirstInstallmentDate.AddDays(Math.Max(0, loan.GracePeriodDays)),
            loan.HolidayRule,
            loan.MonthEndRule);

        if (sched.Rows.Count != loan.InstallmentCount || sched.Rows.Last().ClosingBalance != 0m)
            return new LoanDisbursementResult(false, "Generated schedule failed financial integrity verification.", 500);

        var disbursedDate = request.DisbursedDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var isClosed = await _db.BranchDayEndCloses.AsNoTracking()
            .AnyAsync(d => d.TenantId == _tenant.TenantId && d.BranchId == loan.BranchId && d.BusinessDate == disbursedDate && d.Status == DayEndCloseStatus.Closed, ct);
        if (isClosed)
            return new LoanDisbursementResult(false, $"Business date {disbursedDate:yyyy-MM-dd} is closed for this branch. Reopen Day-End Close before disbursing.", 400);
        var normalizedMethod = method.Equals("Bank", StringComparison.OrdinalIgnoreCase)
            ? "Bank"
            : (method.Equals("Cheque", StringComparison.OrdinalIgnoreCase) ? "Cheque" : "Cash");

        var lines = new List<VoucherLine>
        {
            new()
            {
                TenantId = _tenant.TenantId,
                AccountId = portfolioAccId,
                Debit = loan.ApprovedAmount,
                Credit = 0m,
                Memo = $"Loan disbursement {loan.LoanCode}"
            },
            new()
            {
                TenantId = _tenant.TenantId,
                AccountId = cashBankAccId,
                Debit = 0m,
                Credit = netDisbursed,
                Memo = $"Disbursed via {normalizedMethod} ({loan.LoanCode})"
            }
        };

        if (fee > 0m && feeAccId.HasValue)
        {
            lines.Add(new VoucherLine
            {
                TenantId = _tenant.TenantId,
                AccountId = feeAccId.Value,
                Debit = 0m,
                Credit = fee,
                Memo = $"Processing fee ({loan.LoanCode})"
            });
        }

        var totalDr = R2(lines.Sum(l => l.Debit));
        var totalCr = R2(lines.Sum(l => l.Credit));
        if (totalDr != totalCr || totalDr != R2(loan.ApprovedAmount))
            return new LoanDisbursementResult(false, "Double-entry disbursement journal is not balanced.", 500);

        var ownsTx = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            var refNote = string.IsNullOrWhiteSpace(request.ReferenceNo) ? string.Empty : $" Ref: {request.ReferenceNo.Trim()}.";
            var remNote = string.IsNullOrWhiteSpace(request.Remarks) ? string.Empty : $" {request.Remarks.Trim()}";

            loan.DisbursementMethod = normalizedMethod;
            loan.ProcessingFee = fee;
            loan.OtherDeductions = 0m;
            loan.NetDisbursedAmount = netDisbursed;
            loan.DisbursedDate = disbursedDate;
            loan.Status = LoanStatus.Active;

            foreach (var r in sched.Rows)
            {
                _db.LoanScheduleItems.Add(new LoanScheduleItem
                {
                    TenantId = _tenant.TenantId,
                    LoanId = loan.Id,
                    InstallmentNo = r.InstallmentNo,
                    DueDate = r.DueDate,
                    OpeningBalance = r.OpeningBalance,
                    PrincipalDue = r.PrincipalDue,
                    InterestDue = r.InterestDue,
                    TotalDue = r.TotalDue,
                    ClosingBalance = r.ClosingBalance,
                    Status = ScheduleItemStatus.Due
                });
            }

            _db.LoanApprovalHistories.Add(new LoanApprovalHistory
            {
                TenantId = _tenant.TenantId,
                LoanId = loan.Id,
                Stage = "Disbursed",
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
                Amount = netDisbursed,
                Remarks = $"Disbursed via {normalizedMethod}; ProcessingFee={fee:N2}; {sched.Rows.Count} installments.{refNote}{remNote}"
            });

            var voucherNo = await NextVoucherNoAsync(VoucherType.PV, ct, 0);
            var auditLog = new AuditLog
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                Module = "Loan Management",
                Action = "Disbursed Loan",
                RefId = loan.LoanCode,
                ActorName = _tenant.UserName ?? "system",
                ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
                Details = $"Disbursed {loan.LoanCode}: Approved={loan.ApprovedAmount:N2}, Net={netDisbursed:N2}, Voucher={voucherNo}, Method={normalizedMethod}.{refNote}"
            };
            _db.AuditLogs.Add(auditLog);

            var voucher = new Voucher
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                VoucherNo = voucherNo,
                VoucherType = VoucherType.PV,
                PostingDate = disbursedDate,
                Narration = $"Loan Disbursement — {loan.LoanCode}{refNote}",
                ReferenceNo = loan.LoanCode,
                TotalDebit = totalDr,
                TotalCredit = totalCr,
                Status = VoucherStatus.Posted,
                PostedBy = _tenant.UserName ?? "system",
                Lines = lines
            };
            _db.Vouchers.Add(voucher);

            const int maxVoucherRetries = 5;
            var activeTx = tx ?? _db.Database.CurrentTransaction;
            for (var attempt = 0; attempt < maxVoucherRetries; attempt++)
            {
                if (activeTx is not null)
                    await activeTx.CreateSavepointAsync("DisburseSave", ct);

                try
                {
                    await _db.SaveChangesAsync(ct);
                    if (activeTx is not null)
                        await activeTx.ReleaseSavepointAsync("DisburseSave", ct);
                    break;
                }
                catch (DbUpdateException ex) when (IsVoucherNoUniqueConflict(ex))
                {
                    if (activeTx is not null)
                        await activeTx.RollbackToSavepointAsync("DisburseSave", ct);

                    if (attempt == maxVoucherRetries - 1)
                    {
                        if (tx is not null) await tx.RollbackAsync(ct);
                        return new LoanDisbursementResult(false, "Unable to allocate a unique voucher number due to concurrent disbursements. Please retry.", 409);
                    }

                    voucherNo = await NextVoucherNoAsync(VoucherType.PV, ct, attempt + 1);
                    voucher.VoucherNo = voucherNo;
                    auditLog.Details = $"Disbursed {loan.LoanCode}: Approved={loan.ApprovedAmount:N2}, Net={netDisbursed:N2}, Voucher={voucherNo}, Method={normalizedMethod}.{refNote}";
                }
            }

            if (tx is not null) await tx.CommitAsync(ct);

            return new LoanDisbursementResult(
                true,
                null,
                200,
                loan.Id,
                loan.LoanCode,
                loan.Status.ToString(),
                loan.ApprovedAmount,
                loan.NetDisbursedAmount,
                sched.TotalInterest,
                sched.TotalPayable,
                sched.Rows.Count,
                voucherNo);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new LoanDisbursementResult(false, "Loan was modified concurrently by another request. Please refresh.", 409);
        }
        catch (DbUpdateException)
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            var alreadyDisbursed = await _db.Loans.AsNoTracking()
                .AnyAsync(l => l.Id == loanId && (l.Status != LoanStatus.Approved || l.ScheduleItems.Any()), ct);
            if (alreadyDisbursed)
                return new LoanDisbursementResult(false, "Loan was already disbursed concurrently by another request.", 409);
            throw;
        }
        catch (Exception ex) when (IsDeadlockException(ex))
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            return new LoanDisbursementResult(false, "Loan was modified concurrently by another request. Please refresh.", 409);
        }
        catch
        {
            if (tx is not null) await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<LoanSchedulePageResultDto> GetScheduleAsync(Guid? loanId, CancellationToken ct = default)
    {
        var listQuery = _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Where(l => l.Status == LoanStatus.Active || l.Status == LoanStatus.Closed);

        if (IsBranchLocked)
            listQuery = listQuery.Where(l => l.BranchId == _tenant.BranchId!.Value);

        var allLoans = await listQuery
            .OrderByDescending(l => l.DisbursedDate)
            .Select(l => new LoanScheduleOptionDto(
                l.Id,
                l.LoanCode,
                l.Member != null ? l.Member.FullName : string.Empty,
                l.ApprovedAmount,
                l.Status.ToString()))
            .ToListAsync(ct);

        var targetId = loanId ?? allLoans.FirstOrDefault()?.Id;
        if (!targetId.HasValue)
        {
            return new LoanSchedulePageResultDto(
                false, false, null, string.Empty, Guid.Empty, string.Empty, string.Empty, null, string.Empty,
                0m, 0m, string.Empty, string.Empty, string.Empty, string.Empty,
                0m, 0m, 0m, 0m, 0m, 0m, new(), allLoans);
        }

        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Member!).ThenInclude(m => m.Nominee)
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == targetId.Value, ct);

        if (loan is null)
        {
            return new LoanSchedulePageResultDto(
                false, false, null, string.Empty, Guid.Empty, string.Empty, string.Empty, null, string.Empty,
                0m, 0m, string.Empty, string.Empty, string.Empty, string.Empty,
                0m, 0m, 0m, 0m, 0m, 0m, new(), allLoans);
        }

        if (!CanAccessBranch(loan.BranchId))
        {
            return new LoanSchedulePageResultDto(
                true, true, loan.Id, loan.LoanCode, loan.BranchId, string.Empty, string.Empty, null, string.Empty,
                0m, 0m, string.Empty, string.Empty, string.Empty, string.Empty,
                0m, 0m, 0m, 0m, 0m, 0m, new(), allLoans);
        }

        var rows = loan.ScheduleItems
            .OrderBy(s => s.InstallmentNo)
            .Select(s => new LoanScheduleRowDto(
                s.InstallmentNo, s.DueDate, s.OpeningBalance, s.PrincipalDue,
                s.InterestDue, s.TotalDue, s.PrincipalPaid, s.InterestPaid,
                s.TotalPaid, s.ClosingBalance, s.Status.ToString(), s.PaidDate))
            .ToList();

        var totalPrin = rows.Sum(r => r.PrincipalDue);
        var totalInt = rows.Sum(r => r.InterestDue);
        var totalPay = rows.Sum(r => r.TotalDue);
        var firstInst = rows.FirstOrDefault()?.TotalDue ?? 0m;
        var totalPaid = rows.Sum(r => r.TotalPaid);
        var totalOut = Math.Max(0m, totalPay - totalPaid);

        return new LoanSchedulePageResultDto(
            true,
            false,
            loan.Id,
            loan.LoanCode,
            loan.BranchId,
            loan.Member?.MemberCode ?? string.Empty,
            loan.Member?.FullName ?? string.Empty,
            loan.Member?.Nominee?.FullName,
            loan.LoanProduct?.NameEn ?? string.Empty,
            loan.ApprovedAmount,
            loan.AnnualInterestRate,
            loan.InterestMethod.ToString(),
            loan.RepaymentMethod.ToString(),
            loan.Frequency.ToString(),
            loan.Status.ToString(),
            totalPrin,
            totalInt,
            totalPay,
            firstInst,
            totalPaid,
            totalOut,
            rows,
            allLoans);
    }

    private static bool IsVoucherNoUniqueConflict(Exception ex)
    {
        for (var cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is Microsoft.Data.SqlClient.SqlException sqlEx &&
                (sqlEx.Number == 2601 || sqlEx.Number == 2627) &&
                sqlEx.Message.Contains("VoucherNo", StringComparison.OrdinalIgnoreCase))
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
            if (cur is Microsoft.Data.SqlClient.SqlException sqlEx && sqlEx.Number == 1205)
                return true;
        }
        return false;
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
