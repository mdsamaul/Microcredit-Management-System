using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Domain.Services;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class LoansController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public LoansController(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    [HttpGet("products")]
    public async Task<ActionResult<List<LoanProductDto>>> GetProducts()
    {
        var items = await _db.LoanProducts.AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Code)
            .Select(p => new LoanProductDto(
                p.Id, p.Code, p.NameEn, p.NameBn, p.MinAmount, p.MaxAmount,
                p.DefaultInterestRate, p.DefaultInterestMethod.ToString(),
                p.DefaultRepaymentMethod.ToString(), p.DefaultFrequency.ToString(),
                p.DefaultInstallments, p.ProcessingFeePercent, p.IsActive))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost("simulate")]
    public ActionResult<ScheduleSummaryResult> Simulate([FromBody] SimulateScheduleRequest req)
    {
        try
        {
            var result = LoanScheduleCalculator.Generate(
                req.Principal, req.AnnualInterestRate, req.Installments,
                req.InterestMethod, req.RepaymentMethod, req.Frequency,
                req.FirstInstallmentDate, req.HolidayRule);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? memberId,
        [FromQuery] LoanStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.Loans.AsNoTracking()
            .Include(l => l.Branch)
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .AsQueryable();

        if (branchId.HasValue) q = q.Where(l => l.BranchId == branchId.Value);
        if (memberId.HasValue) q = q.Where(l => l.MemberId == memberId.Value);
        if (status.HasValue) q = q.Where(l => l.Status == status.Value);

        var totalCount = await q.CountAsync();
        var items = await q.OrderByDescending(l => l.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new LoanListItemDto(
                l.Id, l.LoanCode, l.BranchId, l.Branch != null ? l.Branch.NameEn : "",
                l.MemberId, l.Member != null ? l.Member.MemberCode : "",
                l.Member != null ? l.Member.FullName : "",
                l.LoanProduct != null ? l.LoanProduct.NameEn : "",
                l.RequestedAmount, l.RecommendedAmount, l.ApprovedAmount,
                l.AnnualInterestRate, l.InterestMethod.ToString(), l.RepaymentMethod.ToString(),
                l.Frequency.ToString(), l.InstallmentCount, l.Status.ToString(),
                l.ApplicationDate, l.DisbursedDate))
            .ToListAsync();

        return Ok(new { totalCount, page, pageSize, items });
    }

    [HttpGet("{id:guid}/schedule")]
    public async Task<IActionResult> GetSchedule(Guid id)
    {
        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == id);

        if (loan is null) return NotFound();

        var rows = loan.ScheduleItems
            .OrderBy(s => s.InstallmentNo)
            .Select(s => new LoanScheduleRowDto(
                s.InstallmentNo, s.DueDate, s.OpeningBalance, s.PrincipalDue,
                s.InterestDue, s.TotalDue, s.PrincipalPaid, s.InterestPaid,
                s.TotalPaid, s.ClosingBalance, s.Status.ToString(), s.PaidDate))
            .ToList();

        return Ok(new
        {
            loan.Id,
            loan.LoanCode,
            memberCode = loan.Member?.MemberCode,
            memberName = loan.Member?.FullName,
            product = loan.LoanProduct?.NameEn,
            loan.ApprovedAmount,
            loan.AnnualInterestRate,
            interestMethod = loan.InterestMethod.ToString(),
            repaymentMethod = loan.RepaymentMethod.ToString(),
            frequency = loan.Frequency.ToString(),
            status = loan.Status.ToString(),
            schedule = rows
        });
    }

    [HttpPost("apply")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> Apply([FromBody] ApplyLoanRequest req)
    {
        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == req.MemberId);
        if (member is null) return BadRequest(new { message = "Member not found." });
        if (member.Status != MemberStatus.Active || member.VerificationStatus != KycVerificationStatus.Verified)
            return BadRequest(new { message = "Only Verified & Active members can apply for a loan." });

        var product = await _db.LoanProducts.FirstOrDefaultAsync(p => p.Id == req.LoanProductId && p.IsActive);
        if (product is null) return BadRequest(new { message = "Invalid or inactive loan product." });

        if (req.RequestedAmount < product.MinAmount || req.RequestedAmount > product.MaxAmount)
            return BadRequest(new { message = $"Requested amount must be between {product.MinAmount:N0} and {product.MaxAmount:N0}." });

        var year = DateTime.UtcNow.Year;
        var count = await _db.Loans.CountAsync() + 1;
        var loanCode = $"LN-{year}-{count:D4}";
        while (await _db.Loans.AnyAsync(l => l.LoanCode == loanCode))
        {
            count++;
            loanCode = $"LN-{year}-{count:D4}";
        }

        var loan = new Loan
        {
            TenantId = _tenant.TenantId,
            BranchId = member.BranchId,
            MemberId = member.Id,
            LoanProductId = product.Id,
            LoanCode = loanCode,
            Purpose = req.Purpose.Trim(),
            RequestedAmount = req.RequestedAmount,
            AnnualInterestRate = req.AnnualInterestRate,
            InterestMethod = req.InterestMethod,
            RepaymentMethod = req.RepaymentMethod,
            Frequency = req.Frequency,
            InstallmentCount = req.InstallmentCount,
            GracePeriodDays = req.GracePeriodDays,
            HolidayRule = req.HolidayRule,
            FirstInstallmentDate = req.FirstInstallmentDate,
            GuarantorContact = req.GuarantorContact?.Trim(),
            Status = LoanStatus.Pending
        };

        loan.ApprovalHistory.Add(new LoanApprovalHistory
        {
            TenantId = _tenant.TenantId,
            Stage = "Applied",
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
            Amount = req.RequestedAmount,
            Remarks = req.Purpose.Trim()
        });

        _db.Loans.Add(loan);
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = loan.BranchId,
            Module = "Loan Management",
            Action = "Submitted Loan Application",
            RefId = loan.LoanCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
            Details = $"Applied {loan.RequestedAmount:N2} for {member.MemberCode}"
        });

        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetSchedule), new { id = loan.Id }, new
        {
            loan.Id,
            loan.LoanCode,
            status = loan.Status.ToString(),
            loan.RequestedAmount
        });
    }

    [HttpPost("{id:guid}/verify")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> Verify(Guid id, [FromBody] VerifyLoanRequest req)
    {
        var loan = await _db.Loans.FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();
        if (loan.Status != LoanStatus.Pending && loan.Status != LoanStatus.Returned)
            return BadRequest(new { message = $"Loan in status '{loan.Status}' cannot be verified." });

        loan.RecommendedAmount = req.RecommendedAmount;
        loan.FieldRemarks = req.Remarks.Trim();
        loan.VerifiedDate = DateOnly.FromDateTime(DateTime.UtcNow);
        loan.Status = LoanStatus.Verified;

        _db.LoanApprovalHistories.Add(new LoanApprovalHistory
        {
            TenantId = _tenant.TenantId,
            LoanId = loan.Id,
            Stage = "Verified",
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.LoanOfficer,
            Amount = req.RecommendedAmount,
            Remarks = req.Remarks.Trim()
        });

        await _db.SaveChangesAsync();
        return Ok(new { loan.Id, loan.LoanCode, status = loan.Status.ToString(), loan.RecommendedAmount });
    }

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ApproveLoanRequest req)
    {
        var loan = await _db.Loans.FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();
        if (loan.Status != LoanStatus.Verified && loan.Status != LoanStatus.Pending)
            return BadRequest(new { message = $"Loan in status '{loan.Status}' cannot be reviewed." });

        var decision = req.Decision.Trim();
        if (decision.Equals("Approved", StringComparison.OrdinalIgnoreCase))
        {
            if (req.ApprovedAmount <= 0) return BadRequest(new { message = "Approved amount must be greater than zero." });
            loan.ApprovedAmount = req.ApprovedAmount;
            loan.Status = LoanStatus.Approved;
            loan.ApprovedDate = DateOnly.FromDateTime(DateTime.UtcNow);
        }
        else if (decision.Equals("Returned", StringComparison.OrdinalIgnoreCase))
        {
            loan.Status = LoanStatus.Returned;
        }
        else if (decision.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
        {
            loan.Status = LoanStatus.Rejected;
        }
        else
        {
            return BadRequest(new { message = "Decision must be Approved, Returned, or Rejected." });
        }

        loan.ApprovalRemarks = req.Remarks.Trim();
        _db.LoanApprovalHistories.Add(new LoanApprovalHistory
        {
            TenantId = _tenant.TenantId,
            LoanId = loan.Id,
            Stage = loan.Status.ToString(),
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Amount = loan.Status == LoanStatus.Approved ? loan.ApprovedAmount : loan.RequestedAmount,
            Remarks = req.Remarks.Trim()
        });

        await _db.SaveChangesAsync();
        return Ok(new { loan.Id, loan.LoanCode, status = loan.Status.ToString(), loan.ApprovedAmount });
    }

    [HttpPost("{id:guid}/disburse")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    public async Task<IActionResult> Disburse(Guid id, [FromBody] DisburseLoanRequest req)
    {
        var loan = await _db.Loans.Include(l => l.ScheduleItems).FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();
        if (loan.Status != LoanStatus.Approved)
            return BadRequest(new { message = "Only Approved loans can be disbursed." });

        var netDisbursed = loan.ApprovedAmount - req.ProcessingFee - req.OtherDeductions;
        if (netDisbursed <= 0)
            return BadRequest(new { message = "Net disbursement amount must be positive." });

        var schedule = LoanScheduleCalculator.Generate(
            loan.ApprovedAmount,
            loan.AnnualInterestRate,
            loan.InstallmentCount,
            loan.InterestMethod,
            loan.RepaymentMethod,
            loan.Frequency,
            loan.FirstInstallmentDate,
            loan.HolidayRule);

        loan.ProcessingFee = req.ProcessingFee;
        loan.OtherDeductions = req.OtherDeductions;
        loan.NetDisbursedAmount = netDisbursed;
        loan.DisbursementMethod = string.IsNullOrWhiteSpace(req.DisbursementMethod) ? "Cash" : req.DisbursementMethod.Trim();
        loan.DisbursedDate = req.DisbursedDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        loan.Status = LoanStatus.Active;

        foreach (var row in schedule.Rows)
        {
            _db.LoanScheduleItems.Add(new LoanScheduleItem
            {
                TenantId = _tenant.TenantId,
                LoanId = loan.Id,
                InstallmentNo = row.InstallmentNo,
                DueDate = row.DueDate,
                OpeningBalance = row.OpeningBalance,
                PrincipalDue = row.PrincipalDue,
                InterestDue = row.InterestDue,
                TotalDue = row.TotalDue,
                ClosingBalance = row.ClosingBalance,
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
            Remarks = $"Disbursed via {loan.DisbursementMethod}; Fee={loan.ProcessingFee:N2}; {schedule.Rows.Count} installments generated."
        });

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = loan.BranchId,
            Module = "Loan Management",
            Action = "Disbursed Loan",
            RefId = loan.LoanCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
            Details = $"Disbursed {loan.ApprovedAmount:N2} (Net: {netDisbursed:N2}) with {schedule.Rows.Count} installments."
        });

        await _db.SaveChangesAsync();

        return Ok(new
        {
            loan.Id,
            loan.LoanCode,
            status = loan.Status.ToString(),
            loan.ApprovedAmount,
            loan.NetDisbursedAmount,
            totalInterest = schedule.TotalInterest,
            totalPayable = schedule.TotalPayable,
            installmentsGenerated = schedule.Rows.Count
        });
    }

    [HttpPost("{id:guid}/close")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    public async Task<IActionResult> CloseLoan(Guid id, [FromBody] CloseLoanRequest req)
    {
        var loan = await _db.Loans.Include(l => l.ScheduleItems).FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();
        if (loan.Status != LoanStatus.Active)
            return BadRequest(new { message = "Only Active loans can be closed." });

        var unpaidRows = loan.ScheduleItems.Where(s => s.Status != ScheduleItemStatus.Paid).ToList();
        var remPrincipal = unpaidRows.Sum(s => s.PrincipalDue - s.PrincipalPaid);
        var remInterest = unpaidRows.Sum(s => s.InterestDue - s.InterestPaid);
        var rebate = req.IsEarlyClosure
            ? Math.Round(remInterest * Math.Clamp(req.EarlyClosureRebatePercent, 0m, 100m) / 100m, 2, MidpointRounding.AwayFromZero)
            : 0m;
        var netSettlement = Math.Max(0m, remPrincipal + remInterest - rebate + req.OtherCharges);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        foreach (var row in unpaidRows)
        {
            row.PrincipalPaid = row.PrincipalDue;
            row.InterestPaid = row.InterestDue;
            row.TotalPaid = row.TotalDue;
            row.PaidDate = today;
            row.Status = ScheduleItemStatus.Paid;
        }

        loan.EarlyClosureRebate = rebate;
        loan.ClosedDate = today;
        loan.Status = LoanStatus.Closed;

        _db.LoanApprovalHistories.Add(new LoanApprovalHistory
        {
            TenantId = _tenant.TenantId,
            LoanId = loan.Id,
            Stage = "Closed",
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Amount = netSettlement,
            Remarks = req.Remarks ?? "Final loan settlement and closure."
        });

        await _db.SaveChangesAsync();
        return Ok(new
        {
            loan.Id,
            loan.LoanCode,
            status = loan.Status.ToString(),
            remPrincipal,
            remInterest,
            rebate,
            netSettlement,
            loan.ClosedDate
        });
    }
}
