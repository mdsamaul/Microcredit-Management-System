using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class CollectionsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public CollectionsController(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] Guid? branchId, [FromQuery] Guid? loanId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.LoanCollections.AsNoTracking()
            .Include(c => c.Loan)
            .Include(c => c.Member)
            .AsQueryable();

        if (branchId.HasValue) q = q.Where(c => c.BranchId == branchId.Value);
        if (loanId.HasValue) q = q.Where(c => c.LoanId == loanId.Value);

        var totalCount = await q.CountAsync();
        var items = await q.OrderByDescending(c => c.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new CollectionReceiptDto(
                c.Id, c.ReceiptNo, c.CollectionDate,
                c.Loan != null ? c.Loan.LoanCode : "",
                c.Member != null ? c.Member.MemberCode : "",
                c.Member != null ? c.Member.FullName : "",
                c.PrincipalPaid, c.InterestPaid, c.PenaltyPaid, c.TotalPaid,
                c.PaymentMethod, c.PaymentType.ToString(), c.Status.ToString(),
                c.CollectorName, c.CashierVerified, c.VerifiedBy, c.Remarks))
            .ToListAsync();

        return Ok(new { totalCount, page, pageSize, items });
    }

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    public async Task<IActionResult> RecordCollection([FromBody] RecordCollectionRequest req)
    {
        if (req.Amount <= 0) return BadRequest(new { message = "Collection amount must be greater than zero." });

        var loan = await _db.Loans
            .Include(l => l.ScheduleItems)
            .Include(l => l.Member)
            .FirstOrDefaultAsync(l => l.Id == req.LoanId);

        if (loan is null) return NotFound(new { message = "Loan not found." });
        if (loan.Status != LoanStatus.Active)
            return BadRequest(new { message = "Only Active loans can accept installment collections." });

        var payDate = req.CollectionDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        decimal remaining = Math.Round(req.Amount, 2, MidpointRounding.AwayFromZero);
        decimal penalty = Math.Round(Math.Max(0m, req.Penalty), 2, MidpointRounding.AwayFromZero);

        decimal totalInterestAlloc = 0m;
        decimal totalPrincipalAlloc = 0m;
        var orderedRows = loan.ScheduleItems
            .Where(s => s.Status != ScheduleItemStatus.Paid)
            .OrderBy(s => s.InstallmentNo)
            .ToList();

        if (orderedRows.Count == 0)
            return BadRequest(new { message = "All installments are already paid." });

        foreach (var row in orderedRows)
        {
            if (remaining <= 0m) break;

            var intRem = Math.Max(0m, row.InterestDue - row.InterestPaid);
            var intPay = Math.Min(remaining, intRem);
            row.InterestPaid += intPay;
            remaining -= intPay;
            totalInterestAlloc += intPay;

            var prinRem = Math.Max(0m, row.PrincipalDue - row.PrincipalPaid);
            var prinPay = Math.Min(remaining, prinRem);
            row.PrincipalPaid += prinPay;
            remaining -= prinPay;
            totalPrincipalAlloc += prinPay;

            row.TotalPaid = row.PrincipalPaid + row.InterestPaid;
            row.PaidDate = payDate;

            if (row.PrincipalPaid >= row.PrincipalDue && row.InterestPaid >= row.InterestDue)
            {
                row.Status = req.IsAdvance && row.DueDate > payDate
                    ? ScheduleItemStatus.Advance
                    : ScheduleItemStatus.Paid;
            }
            else if (row.TotalPaid > 0m)
            {
                row.Status = ScheduleItemStatus.Partial;
            }
        }

        var allocatedTotal = totalPrincipalAlloc + totalInterestAlloc + penalty;
        if (allocatedTotal <= 0m)
            return BadRequest(new { message = "Unable to allocate payment to schedule." });

        var count = await _db.LoanCollections.CountAsync() + 1;
        var receiptNo = $"RC-{DateTime.UtcNow.Year}-{count:D4}";
        while (await _db.LoanCollections.AnyAsync(c => c.ReceiptNo == receiptNo))
        {
            count++;
            receiptNo = $"RC-{DateTime.UtcNow.Year}-{count:D4}";
        }

        var allPaid = loan.ScheduleItems.All(s => s.Status == ScheduleItemStatus.Paid || s.Status == ScheduleItemStatus.Advance);
        var payType = allPaid
            ? CollectionPaymentType.Settlement
            : (req.IsAdvance ? CollectionPaymentType.Advance : (orderedRows.First().Status == ScheduleItemStatus.Partial ? CollectionPaymentType.Partial : CollectionPaymentType.Regular));

        if (allPaid)
        {
            loan.Status = LoanStatus.Closed;
            loan.ClosedDate = payDate;
        }

        var isCashier = _tenant.UserRole is AppRoles.Cashier or AppRoles.Admin or AppRoles.Manager;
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
            TotalPaid = allocatedTotal,
            PaymentMethod = string.IsNullOrWhiteSpace(req.PaymentMethod) ? "Cash" : req.PaymentMethod.Trim(),
            PaymentType = payType,
            Status = CollectionStatus.Posted,
            CollectorName = _tenant.UserName ?? "system",
            CashierVerified = isCashier,
            VerifiedBy = isCashier ? (_tenant.UserName ?? "system") : null,
            VerifiedAtUtc = isCashier ? DateTime.UtcNow : null,
            Remarks = req.Remarks?.Trim()
        };

        _db.LoanCollections.Add(collection);
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = loan.BranchId,
            Module = "Collection Management",
            Action = "Posted Installment Collection",
            RefId = receiptNo,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
            Details = $"Collected {allocatedTotal:N2} (P:{totalPrincipalAlloc:N2}, I:{totalInterestAlloc:N2}, Pen:{penalty:N2}) for {loan.LoanCode}"
        });

        await _db.SaveChangesAsync();

        return Ok(new
        {
            collection.Id,
            collection.ReceiptNo,
            loanCode = loan.LoanCode,
            loanStatus = loan.Status.ToString(),
            collection.PrincipalPaid,
            collection.InterestPaid,
            collection.PenaltyPaid,
            collection.TotalPaid,
            paymentType = collection.PaymentType.ToString(),
            collection.CashierVerified
        });
    }

    [HttpPost("{id:guid}/verify-cash")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.Accountant}")]
    public async Task<IActionResult> VerifyCash(Guid id)
    {
        var c = await _db.LoanCollections.FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();
        if (c.Status == CollectionStatus.Reversed)
            return BadRequest(new { message = "Reversed receipt cannot be verified." });

        c.CashierVerified = true;
        c.VerifiedBy = _tenant.UserName ?? "system";
        c.VerifiedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Ok(new { c.Id, c.ReceiptNo, c.CashierVerified, c.VerifiedBy });
    }

    [HttpPost("{id:guid}/reverse")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    public async Task<IActionResult> Reverse(Guid id, [FromBody] ReverseCollectionRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Reason))
            return BadRequest(new { message = "Reversal reason is required for audit trail." });

        var c = await _db.LoanCollections.FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();
        if (c.Status == CollectionStatus.Reversed)
            return BadRequest(new { message = "Receipt is already reversed." });

        var loan = await _db.Loans.Include(l => l.ScheduleItems).FirstOrDefaultAsync(l => l.Id == c.LoanId);
        if (loan is not null)
        {
            decimal pBack = c.PrincipalPaid;
            decimal iBack = c.InterestPaid;
            foreach (var row in loan.ScheduleItems.OrderByDescending(s => s.InstallmentNo))
            {
                if (pBack <= 0m && iBack <= 0m) break;
                var dp = Math.Min(pBack, row.PrincipalPaid);
                row.PrincipalPaid -= dp;
                pBack -= dp;

                var di = Math.Min(iBack, row.InterestPaid);
                row.InterestPaid -= di;
                iBack -= di;

                row.TotalPaid = row.PrincipalPaid + row.InterestPaid;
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

        c.Status = CollectionStatus.Reversed;
        c.ReversalReason = req.Reason.Trim();
        c.ReversedAtUtc = DateTime.UtcNow;

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = c.BranchId,
            Module = "Collection Management",
            Action = "Reversed Collection Receipt",
            RefId = c.ReceiptNo,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
            Details = $"Reversed {c.TotalPaid:N2}. Reason: {c.ReversalReason}"
        });

        await _db.SaveChangesAsync();
        return Ok(new { c.Id, c.ReceiptNo, status = c.Status.ToString(), c.ReversalReason });
    }

    [HttpGet("par-report")]
    public async Task<IActionResult> GetParReport([FromQuery] Guid? branchId)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var q = _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active);

        if (branchId.HasValue) q = q.Where(l => l.BranchId == branchId.Value);

        var activeLoans = await q.ToListAsync();
        decimal grossPortfolio = 0m, par1 = 0m, par30 = 0m, par60 = 0m, par90 = 0m;
        var overdueLoans = new List<object>();

        foreach (var l in activeLoans)
        {
            var outPrin = l.ScheduleItems.Sum(s => s.PrincipalDue - s.PrincipalPaid);
            grossPortfolio += outPrin;

            var oldestOverdue = l.ScheduleItems
                .Where(s => s.Status != ScheduleItemStatus.Paid && s.Status != ScheduleItemStatus.Advance && s.DueDate < today)
                .OrderBy(s => s.DueDate)
                .FirstOrDefault();

            if (oldestOverdue is not null)
            {
                var dpd = today.DayNumber - oldestOverdue.DueDate.DayNumber;
                if (dpd >= 1) par1 += outPrin;
                if (dpd > 30) par30 += outPrin;
                if (dpd > 60) par60 += outPrin;
                if (dpd > 90) par90 += outPrin;

                overdueLoans.Add(new
                {
                    l.Id,
                    l.LoanCode,
                    memberCode = l.Member?.MemberCode,
                    memberName = l.Member?.FullName,
                    dpd,
                    outstandingPrincipal = outPrin,
                    overdueAmount = l.ScheduleItems
                        .Where(s => s.Status != ScheduleItemStatus.Paid && s.DueDate < today)
                        .Sum(s => s.TotalDue - s.TotalPaid)
                });
            }
        }

        return Ok(new
        {
            asOfDate = today,
            grossPortfolio,
            par1Amount = par1,
            par1Percent = grossPortfolio > 0 ? Math.Round(par1 * 100m / grossPortfolio, 2) : 0m,
            par30Amount = par30,
            par30Percent = grossPortfolio > 0 ? Math.Round(par30 * 100m / grossPortfolio, 2) : 0m,
            par60Amount = par60,
            par90Amount = par90,
            overdueLoans
        });
    }

    [HttpGet("recovery")]
    public async Task<IActionResult> GetRecoveryCases([FromQuery] Guid? branchId)
    {
        var q = _db.RecoveryCases.AsNoTracking()
            .Include(r => r.Loan)
            .Include(r => r.Member)
            .AsQueryable();

        if (branchId.HasValue) q = q.Where(r => r.BranchId == branchId.Value);

        var items = await q.OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new
            {
                r.Id, r.CaseCode, r.FollowUpDate, r.PromiseToPayDate, r.PromisedAmount,
                stage = r.Stage.ToString(), r.IsRecovered, r.OfficerName, r.Notes,
                loanCode = r.Loan != null ? r.Loan.LoanCode : "",
                memberCode = r.Member != null ? r.Member.MemberCode : "",
                memberName = r.Member != null ? r.Member.FullName : ""
            })
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost("recovery")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> LogRecovery([FromBody] LogRecoveryCaseRequest req)
    {
        var loan = await _db.Loans.FirstOrDefaultAsync(l => l.Id == req.LoanId);
        if (loan is null) return NotFound(new { message = "Loan not found." });

        var count = await _db.RecoveryCases.CountAsync() + 1;
        var caseCode = $"REC-{DateTime.UtcNow.Year}-{count:D4}";

        var rec = new RecoveryCase
        {
            TenantId = _tenant.TenantId,
            BranchId = loan.BranchId,
            LoanId = loan.Id,
            MemberId = loan.MemberId,
            CaseCode = caseCode,
            Stage = req.Stage,
            PromiseToPayDate = req.PromiseToPayDate,
            PromisedAmount = req.PromisedAmount,
            OfficerName = _tenant.UserName ?? "system",
            Notes = req.Notes.Trim(),
            IsRecovered = req.Stage == RecoveryStage.Recovered
        };

        _db.RecoveryCases.Add(rec);
        await _db.SaveChangesAsync();

        return Ok(new { rec.Id, rec.CaseCode, stage = rec.Stage.ToString(), rec.PromisedAmount });
    }
}
