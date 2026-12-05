using GctlMms.Application.Common.Interfaces;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Domain.Services;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class LoansMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public LoansMvcController(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IActionResult> Index(LoanStatus? status = null)
    {
        ViewData["Title"] = status switch
        {
            LoanStatus.Pending => "Loan Verification",
            LoanStatus.Verified => "Loan Approval",
            LoanStatus.Approved => "Loan Disbursement",
            LoanStatus.Active => "Loan Settlement & Closure",
            _ => "Loan Management"
        };
        ViewBag.FilterStatus = status;
        ViewBag.Members = await _db.Members.AsNoTracking()
            .Where(m => m.Status == MemberStatus.Active && m.VerificationStatus == KycVerificationStatus.Verified)
            .OrderBy(m => m.MemberCode)
            .ToListAsync();
        ViewBag.Products = await _db.LoanProducts.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Code).ToListAsync();

        var q = _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .AsQueryable();

        if (status.HasValue) q = q.Where(l => l.Status == status.Value);

        var loans = await q.OrderByDescending(l => l.CreatedAtUtc).ToListAsync();
        return View("~/Views/Loans/Index.cshtml", loans);
    }

    [HttpGet]
    public async Task<IActionResult> Application()
    {
        ViewData["Title"] = "Loan Application";
        ViewBag.Members = await _db.Members.AsNoTracking()
            .Include(m => m.Branch)
            .Where(m => m.Status == MemberStatus.Active && m.VerificationStatus == KycVerificationStatus.Verified)
            .OrderBy(m => m.MemberCode)
            .ToListAsync();
        ViewBag.Products = await _db.LoanProducts.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Code).ToListAsync();

        var nextNum = await _db.Loans.CountAsync() + 1;
        ViewBag.NextLoanCode = $"LN-{DateTime.UtcNow.Year}-{nextNum:D4}";
        return View("~/Views/Loans/Application.cshtml");
    }

    public async Task<IActionResult> Schedule(Guid? id = null)
    {
        var allLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .Where(l => l.Status == LoanStatus.Active || l.Status == LoanStatus.Closed)
            .OrderByDescending(l => l.DisbursedDate)
            .ToListAsync();

        var targetId = id ?? allLoans.FirstOrDefault()?.Id;
        if (!targetId.HasValue)
            return RedirectToAction(nameof(Simulator));

        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == targetId.Value);
        if (loan is null) return RedirectToAction(nameof(Simulator));

        ViewData["Title"] = $"Loan Schedule & Interest Engine — {loan.LoanCode}";
        ViewBag.AllLoans = allLoans;
        return View("~/Views/Loans/Schedule.cshtml", loan);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> Apply(Guid memberId, Guid loanProductId, string purpose, decimal requestedAmount, decimal annualInterestRate, InterestMethod interestMethod, RepaymentMethod repaymentMethod, InstallmentFrequency frequency, int installmentCount, DateOnly firstInstallmentDate)
    {
        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == memberId && m.Status == MemberStatus.Active);
        var product = await _db.LoanProducts.FirstOrDefaultAsync(p => p.Id == loanProductId && p.IsActive);
        if (member is null || product is null)
        {
            TempData["Error"] = "Select a valid active member and loan product.";
            return RedirectToAction(nameof(Index));
        }

        var count = await _db.Loans.CountAsync() + 1;
        var loanCode = $"LN-{DateTime.UtcNow.Year}-{count:D4}";
        while (await _db.Loans.AnyAsync(l => l.LoanCode == loanCode))
        {
            count++;
            loanCode = $"LN-{DateTime.UtcNow.Year}-{count:D4}";
        }

        _db.Loans.Add(new Loan
        {
            TenantId = _tenant.TenantId,
            BranchId = member.BranchId,
            MemberId = member.Id,
            LoanProductId = product.Id,
            LoanCode = loanCode,
            Purpose = purpose.Trim(),
            RequestedAmount = requestedAmount,
            AnnualInterestRate = annualInterestRate,
            InterestMethod = interestMethod,
            RepaymentMethod = repaymentMethod,
            Frequency = frequency,
            InstallmentCount = Math.Max(1, installmentCount),
            FirstInstallmentDate = firstInstallmentDate == default ? DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)) : firstInstallmentDate,
            Status = LoanStatus.Pending
        });

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Loan {loanCode} submitted successfully.";
        return RedirectToAction(nameof(Verification));
    }

    [HttpGet]
    public async Task<IActionResult> Approval()
    {
        ViewData["Title"] = "Loan Approval";
        var loans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.Branch)
            .Include(l => l.LoanProduct)
            .Include(l => l.ApprovalHistory)
            .OrderBy(l => l.Status)
            .ThenByDescending(l => l.CreatedAtUtc)
            .ToListAsync();
        return View("~/Views/Loans/Approval.cshtml", loans);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> Approve(Guid id, string decision = "Approved", decimal approvedAmount = 0m, string? remarks = null)
    {
        var loan = await _db.Loans.FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();

        if (decision == "Approved")
        {
            loan.ApprovedAmount = approvedAmount > 0 ? approvedAmount : (loan.RecommendedAmount ?? loan.RequestedAmount);
            loan.Status = LoanStatus.Approved;
            loan.ApprovedDate = DateOnly.FromDateTime(DateTime.UtcNow);
        }
        else if (decision == "Returned")
        {
            loan.Status = LoanStatus.Returned;
        }
        else if (decision == "Rejected")
        {
            loan.Status = LoanStatus.Rejected;
        }

        loan.ApprovalRemarks = string.IsNullOrWhiteSpace(remarks) ? $"{decision} by {_tenant.UserName}" : remarks.Trim();
        _db.LoanApprovalHistories.Add(new LoanApprovalHistory
        {
            TenantId = _tenant.TenantId,
            LoanId = loan.Id,
            Stage = loan.Status.ToString(),
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Manager,
            Amount = loan.Status == LoanStatus.Approved ? loan.ApprovedAmount : loan.RequestedAmount,
            Remarks = loan.ApprovalRemarks
        });

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Loan {loan.LoanCode} marked as {loan.Status}.";
        return RedirectToAction(nameof(Approval));
    }

    [HttpGet]
    public async Task<IActionResult> Disbursement()
    {
        ViewData["Title"] = "Loan Disbursement";
        var loans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.Branch)
            .Include(l => l.LoanProduct)
            .OrderByDescending(l => l.CreatedAtUtc)
            .ToListAsync();
        return View("~/Views/Loans/Disbursement.cshtml", loans);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    public async Task<IActionResult> Disburse(Guid id, string disbursementMethod = "Cash", decimal processingFee = 0m, decimal otherDeductions = 0m, DateOnly? disbursedDate = null)
    {
        var loan = await _db.Loans.FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null || loan.Status != LoanStatus.Approved)
        {
            TempData["Error"] = "Only Approved loans can be disbursed.";
            return RedirectToAction(nameof(Disbursement));
        }

        var net = loan.ApprovedAmount - processingFee - otherDeductions;
        if (net <= 0m)
        {
            TempData["Error"] = "Net disbursement must be positive.";
            return RedirectToAction(nameof(Disbursement));
        }

        var sched = LoanScheduleCalculator.Generate(
            loan.ApprovedAmount, loan.AnnualInterestRate, loan.InstallmentCount,
            loan.InterestMethod, loan.RepaymentMethod, loan.Frequency, loan.FirstInstallmentDate, loan.HolidayRule);

        loan.DisbursementMethod = string.IsNullOrWhiteSpace(disbursementMethod) ? "Cash" : disbursementMethod.Trim();
        loan.ProcessingFee = Math.Round(Math.Max(0m, processingFee), 2, MidpointRounding.AwayFromZero);
        loan.OtherDeductions = Math.Round(Math.Max(0m, otherDeductions), 2, MidpointRounding.AwayFromZero);
        loan.NetDisbursedAmount = Math.Round(net, 2, MidpointRounding.AwayFromZero);
        loan.DisbursedDate = disbursedDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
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
            Amount = loan.NetDisbursedAmount,
            Remarks = $"Disbursed via {loan.DisbursementMethod}; Fee={loan.ProcessingFee:N2}; {sched.Rows.Count} installments."
        });

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Loan {loan.LoanCode} Disbursed (Net: ৳ {loan.NetDisbursedAmount:N2}) with {sched.Rows.Count} installments.";
        return RedirectToAction(nameof(Disbursement));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> Verify(Guid id, decimal recommendedAmount, string? remarks)
    {
        var loan = await _db.Loans.FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();

        loan.RecommendedAmount = recommendedAmount > 0 ? recommendedAmount : loan.RequestedAmount;
        loan.FieldRemarks = string.IsNullOrWhiteSpace(remarks) ? "Field & credit appraisal verified." : remarks.Trim();
        loan.VerifiedDate = DateOnly.FromDateTime(DateTime.UtcNow);
        loan.Status = LoanStatus.Verified;
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Loan {loan.LoanCode} verified & forwarded for Manager approval.";
        return RedirectToAction(nameof(Verification));
    }

    [HttpGet]
    public async Task<IActionResult> Verification()
    {
        ViewData["Title"] = "Loan Verification";
        var loans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.Branch)
            .Include(l => l.LoanProduct)
            .OrderBy(l => l.Status)
            .ThenByDescending(l => l.CreatedAtUtc)
            .ToListAsync();
        return View("~/Views/Loans/Verification.cshtml", loans);
    }

    [HttpGet]
    public async Task<IActionResult> Simulator(
        decimal principal = 100000m,
        decimal rate = 20m,
        int installments = 12,
        InterestMethod interestMethod = InterestMethod.Declining,
        RepaymentMethod repaymentMethod = RepaymentMethod.Emi,
        InstallmentFrequency frequency = InstallmentFrequency.Monthly,
        DateOnly? firstInstallmentDate = null,
        HolidayAdjustmentRule holidayRule = HolidayAdjustmentRule.NextBusinessDay)
    {
        ViewData["Title"] = "Loan Schedule & Interest Engine";
        var firstDate = firstInstallmentDate ?? DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1));
        var result = LoanScheduleCalculator.Generate(
            Math.Max(100m, principal), Math.Max(0m, rate), Math.Max(1, installments),
            interestMethod, repaymentMethod, frequency, firstDate, holidayRule);

        ViewBag.AllLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Where(l => l.Status == LoanStatus.Active || l.Status == LoanStatus.Closed)
            .OrderByDescending(l => l.DisbursedDate)
            .ToListAsync();
        ViewBag.Principal = principal;
        ViewBag.Rate = rate;
        ViewBag.Installments = installments;
        ViewBag.InterestMethod = interestMethod;
        ViewBag.RepaymentMethod = repaymentMethod;
        ViewBag.Frequency = frequency;
        ViewBag.FirstInstallmentDate = firstDate.ToString("yyyy-MM-dd");
        ViewBag.HolidayRule = holidayRule;
        return View("~/Views/Loans/Simulator.cshtml", result);
    }

    [HttpGet]
    public async Task<IActionResult> Renewal()
    {
        ViewData["Title"] = "Loan Renewal";
        var activeLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active)
            .OrderBy(l => l.LoanCode)
            .ToListAsync();

        var renewals = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Where(l => l.Purpose.StartsWith("Renewal of "))
            .OrderByDescending(l => l.CreatedAtUtc)
            .ToListAsync();

        ViewBag.Renewals = renewals;
        return View("~/Views/Loans/Renewal.cshtml", activeLoans);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> SubmitRenewal(
        Guid previousLoanId, decimal newAmount, decimal annualInterestRate,
        InterestMethod interestMethod, RepaymentMethod repaymentMethod,
        int installmentCount, InstallmentFrequency frequency)
    {
        var prev = await _db.Loans.Include(l => l.ScheduleItems).FirstOrDefaultAsync(l => l.Id == previousLoanId && l.Status == LoanStatus.Active);
        if (prev is null)
        {
            TempData["Error"] = "Select a valid active loan to renew.";
            return RedirectToAction(nameof(Renewal));
        }

        var remPrin = prev.ScheduleItems.Where(s => s.Status != ScheduleItemStatus.Paid).Sum(s => s.PrincipalDue - s.PrincipalPaid);
        var remInt = prev.ScheduleItems.Where(s => s.Status != ScheduleItemStatus.Paid).Sum(s => s.InterestDue - s.InterestPaid);
        var payoff = remPrin + remInt;

        if (newAmount <= payoff)
        {
            TempData["Error"] = $"New renewal amount must exceed existing payoff amount (৳ {payoff:N2}).";
            return RedirectToAction(nameof(Renewal));
        }

        var count = await _db.Loans.CountAsync() + 1;
        var loanCode = $"RN-{DateTime.UtcNow.Year}-{count:D4}";
        while (await _db.Loans.AnyAsync(l => l.LoanCode == loanCode)) { count++; loanCode = $"RN-{DateTime.UtcNow.Year}-{count:D4}"; }

        var renewalLoan = new Loan
        {
            TenantId = _tenant.TenantId,
            BranchId = prev.BranchId,
            MemberId = prev.MemberId,
            LoanProductId = prev.LoanProductId,
            LoanCode = loanCode,
            Purpose = $"Renewal of {prev.LoanCode} (Payoff: ৳ {payoff:N2})",
            RequestedAmount = newAmount,
            RecommendedAmount = newAmount,
            AnnualInterestRate = annualInterestRate,
            InterestMethod = interestMethod,
            RepaymentMethod = repaymentMethod,
            Frequency = frequency,
            InstallmentCount = Math.Max(1, installmentCount),
            FirstInstallmentDate = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(1)),
            Status = LoanStatus.Verified
        };

        // Close previous loan as settled by renewal
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        foreach (var row in prev.ScheduleItems.Where(s => s.Status != ScheduleItemStatus.Paid))
        {
            row.PrincipalPaid = row.PrincipalDue;
            row.InterestPaid = row.InterestDue;
            row.TotalPaid = row.TotalDue;
            row.PaidDate = today;
            row.Status = ScheduleItemStatus.Paid;
        }
        prev.Status = LoanStatus.Closed;
        prev.ClosedDate = today;

        _db.Loans.Add(renewalLoan);
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Renewal application {loanCode} submitted & previous loan {prev.LoanCode} settled!";
        return RedirectToAction(nameof(Renewal));
    }

    [HttpGet]
    public async Task<IActionResult> Closing(Guid? id = null)
    {
        ViewData["Title"] = "Loan Settlement & Closure";
        var activeLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .Where(l => l.Status == LoanStatus.Active)
            .OrderBy(l => l.LoanCode)
            .ToListAsync();

        var closedLoans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Where(l => l.Status == LoanStatus.Closed)
            .OrderByDescending(l => l.ClosedDate)
            .ToListAsync();

        ViewBag.SelectedLoanId = id;
        ViewBag.ClosedLoans = closedLoans;
        return View("~/Views/Loans/Closing.cshtml", activeLoans);
    }

    [HttpGet]
    public async Task<IActionResult> Certificate(Guid id)
    {
        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();
        ViewData["Title"] = $"Loan Clearance Certificate — {loan.LoanCode}";
        return View("~/Views/Loans/Certificate.cshtml", loan);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    public async Task<IActionResult> CloseLoan(Guid id, bool isEarlyClosure, decimal rebatePercent, decimal otherCharges)
    {
        var loan = await _db.Loans.Include(l => l.ScheduleItems).FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null || loan.Status != LoanStatus.Active)
        {
            TempData["Error"] = "Only Active loans can be closed.";
            return RedirectToAction(nameof(Index));
        }

        var unpaid = loan.ScheduleItems.Where(s => s.Status != ScheduleItemStatus.Paid).ToList();
        var remInt = unpaid.Sum(s => s.InterestDue - s.InterestPaid);
        var rebate = isEarlyClosure ? Math.Round(remInt * Math.Clamp(rebatePercent, 0m, 100m) / 100m, 2, MidpointRounding.AwayFromZero) : 0m;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        foreach (var row in unpaid)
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
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Loan {loan.LoanCode} settled & closed (Rebate: ৳ {rebate:N2}).";
        return RedirectToAction(nameof(Closing));
    }
}
