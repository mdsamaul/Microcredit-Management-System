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

    public async Task<IActionResult> Index()
    {
        ViewData["Title"] = "Loan Management";
        ViewBag.Members = await _db.Members.AsNoTracking()
            .Where(m => m.Status == MemberStatus.Active && m.VerificationStatus == KycVerificationStatus.Verified)
            .OrderBy(m => m.MemberCode)
            .ToListAsync();
        ViewBag.Products = await _db.LoanProducts.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Code).ToListAsync();

        var loans = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .OrderByDescending(l => l.CreatedAtUtc)
            .ToListAsync();

        return View("~/Views/Loans/Index.cshtml", loans);
    }

    public async Task<IActionResult> Schedule(Guid id)
    {
        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();

        ViewData["Title"] = $"Repayment Schedule — {loan.LoanCode}";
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
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> Approve(Guid id)
    {
        var loan = await _db.Loans.FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();
        loan.ApprovedAmount = loan.RecommendedAmount ?? loan.RequestedAmount;
        loan.Status = LoanStatus.Approved;
        loan.ApprovedDate = DateOnly.FromDateTime(DateTime.UtcNow);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Loan {loan.LoanCode} Approved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    public async Task<IActionResult> Disburse(Guid id)
    {
        var loan = await _db.Loans.FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null || loan.Status != LoanStatus.Approved)
        {
            TempData["Error"] = "Only Approved loans can be disbursed.";
            return RedirectToAction(nameof(Index));
        }

        var sched = LoanScheduleCalculator.Generate(
            loan.ApprovedAmount, loan.AnnualInterestRate, loan.InstallmentCount,
            loan.InterestMethod, loan.RepaymentMethod, loan.Frequency, loan.FirstInstallmentDate, loan.HolidayRule);

        loan.DisbursementMethod = "Cash";
        loan.NetDisbursedAmount = loan.ApprovedAmount;
        loan.DisbursedDate = DateOnly.FromDateTime(DateTime.UtcNow);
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

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Loan {loan.LoanCode} Disbursed with {sched.Rows.Count} installments.";
        return RedirectToAction(nameof(Schedule), new { id = loan.Id });
    }
}
