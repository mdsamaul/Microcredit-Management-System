using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Domain.Services;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class LoansMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILoanApplicationService _loanAppService;

    public LoansMvcController(AppDbContext db, ITenantContext tenant, ILoanApplicationService loanAppService)
    {
        _db = db;
        _tenant = tenant;
        _loanAppService = loanAppService;
    }

    private bool IsHeadOfficeRole =>
        _tenant.UserRole is AppRoles.Admin or AppRoles.Accountant;

    private bool IsBranchLocked =>
        !IsHeadOfficeRole && _tenant.BranchId.HasValue && _tenant.BranchId.Value != Guid.Empty;

    private bool CanAccessBranch(Guid branchId) =>
        !IsBranchLocked || _tenant.BranchId == branchId;

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        Guid? branchId = null,
        Guid? loanProductId = null,
        LoanStatus? status = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        var title = status switch
        {
            LoanStatus.Pending => "Loan Verification",
            LoanStatus.Verified => "Loan Approval",
            LoanStatus.Approved => "Loan Disbursement",
            LoanStatus.Active => "Loan Settlement & Closure",
            _ => "Loan Applications"
        };
        ViewData["Title"] = title;

        var filter = new LoanApplicationFilterRequest(search, fromDate, toDate, branchId, loanProductId, status, page, pageSize);
        try
        {
            var dto = await _loanAppService.GetApplicationsAsync(filter, ct);
            return View("~/Views/Loans/Index.cshtml", LoanApplicationViewModel.FromDto(dto, filter, title));
        }
        catch (ArgumentException ex)
        {
            TempData["Error"] = ex.Message;
            var fallbackFilter = new LoanApplicationFilterRequest(search, null, null, branchId, loanProductId, status, page, pageSize);
            var dto = await _loanAppService.GetApplicationsAsync(fallbackFilter, ct);
            return View("~/Views/Loans/Index.cshtml", LoanApplicationViewModel.FromDto(dto, filter, title));
        }
    }

    [HttpGet]
    public async Task<IActionResult> ListJson(
        string? search = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        Guid? branchId = null,
        Guid? loanProductId = null,
        LoanStatus? status = null,
        int page = 1,
        int pageSize = 15,
        CancellationToken ct = default)
    {
        try
        {
            var dto = await _loanAppService.GetApplicationsAsync(
                new LoanApplicationFilterRequest(search, fromDate, toDate, branchId, loanProductId, status, page, pageSize), ct);
            return Json(dto);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct = default)
    {
        var details = await _loanAppService.GetDetailsAsync(id, ct);
        if (details is null)
            return NotFound(new { message = "Loan application not found or access denied." });

        return Json(details);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SimulateSchedule([FromBody] SimulateScheduleRequest req)
    {
        if (req.Frequency is not (InstallmentFrequency.Weekly or InstallmentFrequency.Monthly))
            return BadRequest(new { message = "Only Weekly and Monthly frequencies are supported." });

        try
        {
            var result = LoanScheduleCalculator.Generate(
                req.Principal, req.AnnualInterestRate, req.Installments,
                req.InterestMethod, req.RepaymentMethod, req.Frequency,
                req.FirstInstallmentDate, req.HolidayRule, req.MonthEndRule);
            return Json(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> Application(CancellationToken ct = default)
    {
        ViewData["Title"] = "Loan Application";
        var ctx = await _loanAppService.GetApplicationFormContextAsync(ct);
        ViewBag.MemberOptions = ctx.Members;
        ViewBag.ProductOptions = ctx.Products;
        ViewBag.NextLoanCode = ctx.NextLoanCode;
        return View("~/Views/Loans/Application.cshtml");
    }

    public async Task<IActionResult> Schedule(Guid? id = null)
    {
        var query = _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.LoanProduct)
            .Where(l => l.Status == LoanStatus.Active || l.Status == LoanStatus.Closed);

        if (IsBranchLocked)
            query = query.Where(l => l.BranchId == _tenant.BranchId!.Value);

        var allLoans = await query
            .OrderByDescending(l => l.DisbursedDate)
            .ToListAsync();

        var targetId = id ?? allLoans.FirstOrDefault()?.Id;
        if (!targetId.HasValue)
            return RedirectToAction(nameof(Simulator));

        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Member!).ThenInclude(m => m.Nominee)
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == targetId.Value);
        if (loan is null) return RedirectToAction(nameof(Simulator));
        if (!CanAccessBranch(loan.BranchId)) return Forbid();

        ViewData["Title"] = $"Loan Schedule & Interest Engine — {loan.LoanCode}";
        ViewBag.AllLoans = allLoans;
        await LoadLoanSignaturesAsync(loan.BranchId);
        return View("~/Views/Loans/Schedule.cshtml", loan);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> Apply(
        Guid memberId,
        Guid loanProductId,
        string purpose,
        decimal requestedAmount,
        decimal annualInterestRate,
        InterestMethod interestMethod,
        RepaymentMethod repaymentMethod,
        InstallmentFrequency frequency,
        int installmentCount,
        DateOnly firstInstallmentDate,
        int gracePeriodDays = 0,
        HolidayAdjustmentRule holidayRule = HolidayAdjustmentRule.NextBusinessDay,
        string monthEndRule = "clamp",
        string? guarantorContact = null,
        CancellationToken ct = default)
    {
        var req = new ApplyLoanRequest(
            memberId, loanProductId, purpose ?? string.Empty,
            requestedAmount, annualInterestRate,
            interestMethod, repaymentMethod, frequency,
            installmentCount, firstInstallmentDate,
            gracePeriodDays, holidayRule, guarantorContact);

        var result = await _loanAppService.SubmitApplicationAsync(req, monthEndRule, ct);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Unable to submit loan application.";
            return RedirectToAction(nameof(Application));
        }

        TempData["Success"] = $"Loan {result.LoanCode} submitted successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Approval()
    {
        ViewData["Title"] = "Loan Approval";
        var query = _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.Branch)
            .Include(l => l.LoanProduct)
            .Include(l => l.ApprovalHistory)
            .AsQueryable();

        if (IsBranchLocked)
            query = query.Where(l => l.BranchId == _tenant.BranchId!.Value);

        var loans = await query
            .OrderBy(l => l.Status)
            .ThenByDescending(l => l.CreatedAtUtc)
            .ToListAsync();
        return View("~/Views/Loans/Approval.cshtml", loans);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> Approve(Guid id, string decision = "Approved", decimal approvedAmount = 0m, string? remarks = null, CancellationToken ct = default)
    {
        var result = await _loanAppService.ReviewAsync(id, new ApproveLoanRequest(decision, approvedAmount, remarks ?? string.Empty), ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 404) return NotFound();
            TempData["Error"] = result.ErrorMessage ?? "Failed to review loan application.";
            return RedirectToAction(nameof(Approval));
        }

        TempData["Success"] = $"Loan {result.LoanCode} marked as {result.Status}.";
        return RedirectToAction(nameof(Approval));
    }

    [HttpGet]
    public async Task<IActionResult> Disbursement()
    {
        ViewData["Title"] = "Loan Disbursement";
        var query = _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.Branch)
            .Include(l => l.LoanProduct)
            .AsQueryable();

        if (IsBranchLocked)
            query = query.Where(l => l.BranchId == _tenant.BranchId!.Value);

        var loans = await query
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
        if (loan is null)
        {
            TempData["Error"] = "Loan not found.";
            return RedirectToAction(nameof(Disbursement));
        }

        if (!CanAccessBranch(loan.BranchId))
            return Forbid();

        if (loan.Status != LoanStatus.Approved)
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
            loan.InterestMethod, loan.RepaymentMethod, loan.Frequency,
            loan.FirstInstallmentDate.AddDays(Math.Max(0, loan.GracePeriodDays)),
            loan.HolidayRule, loan.MonthEndRule);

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

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = loan.BranchId,
            Module = "Loan Management",
            Action = "Disbursed Loan",
            RefId = loan.LoanCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
            Details = $"Disbursed {loan.LoanCode}: Approved={loan.ApprovedAmount:N2}, Net={loan.NetDisbursedAmount:N2}, Method={loan.DisbursementMethod}"
        });

        // Post balanced Double-Entry Disbursement Voucher (PV)
        var payCode = loan.DisbursementMethod.Equals("Bank", StringComparison.OrdinalIgnoreCase)
                   || loan.DisbursementMethod.Equals("Cheque", StringComparison.OrdinalIgnoreCase)
            ? "1020"
            : "1010";
        var coa = await _db.ChartOfAccounts.AsNoTracking()
            .Where(a => a.AccountCode == payCode || a.AccountCode == "1030" || a.AccountCode == "4020")
            .ToDictionaryAsync(a => a.AccountCode, a => a.Id);

        if (coa.TryGetValue("1030", out var portfolioAccId) && coa.TryGetValue(payCode, out var cashBankAccId))
        {
            var feeTotal = loan.ProcessingFee + loan.OtherDeductions;
            var hasFeeAcc = feeTotal > 0m && coa.TryGetValue("4020", out var feeAccId);
            var lines = new List<VoucherLine>
            {
                new() { TenantId = _tenant.TenantId, AccountId = portfolioAccId, Debit = loan.ApprovedAmount, Credit = 0m, Memo = $"Loan disbursement {loan.LoanCode}" },
                new() { TenantId = _tenant.TenantId, AccountId = cashBankAccId, Debit = 0m, Credit = hasFeeAcc ? loan.NetDisbursedAmount : loan.ApprovedAmount, Memo = $"Disbursed via {loan.DisbursementMethod} ({loan.LoanCode})" }
            };
            if (hasFeeAcc)
            {
                lines.Add(new() { TenantId = _tenant.TenantId, AccountId = coa["4020"], Debit = 0m, Credit = feeTotal, Memo = $"Processing/other fees ({loan.LoanCode})" });
            }

            _db.Vouchers.Add(new Voucher
            {
                TenantId = _tenant.TenantId,
                BranchId = loan.BranchId,
                VoucherNo = await NextVoucherNoAsync(VoucherType.PV),
                VoucherType = VoucherType.PV,
                PostingDate = loan.DisbursedDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
                Narration = $"Loan Disbursement — {loan.LoanCode}",
                TotalDebit = loan.ApprovedAmount,
                TotalCredit = loan.ApprovedAmount,
                Status = VoucherStatus.Posted,
                PostedBy = _tenant.UserName ?? "system",
                Lines = lines
            });
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Loan {loan.LoanCode} Disbursed (Net: ৳ {loan.NetDisbursedAmount:N2}) with {sched.Rows.Count} installments.";
        return RedirectToAction(nameof(Disbursement));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> Verify(Guid id, decimal recommendedAmount, string? remarks, CancellationToken ct = default)
    {
        var result = await _loanAppService.VerifyAsync(id, new VerifyLoanRequest(recommendedAmount, remarks ?? string.Empty), ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 404) return NotFound();
            TempData["Error"] = result.ErrorMessage ?? "Failed to verify loan application.";
            return RedirectToAction(nameof(Verification));
        }

        TempData["Success"] = $"Loan {result.LoanCode} verified & forwarded for Manager approval.";
        return RedirectToAction(nameof(Verification));
    }

    [HttpGet]
    public async Task<IActionResult> Verification()
    {
        ViewData["Title"] = "Loan Verification";
        var query = _db.Loans.AsNoTracking()
            .Include(l => l.Member)
            .Include(l => l.Branch)
            .Include(l => l.LoanProduct)
            .AsQueryable();

        if (IsBranchLocked)
            query = query.Where(l => l.BranchId == _tenant.BranchId!.Value);

        var loans = await query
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
            .Include(l => l.Member!).ThenInclude(m => m.Nominee)
            .Include(l => l.LoanProduct)
            .FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();
        ViewData["Title"] = $"Loan Clearance Certificate — {loan.LoanCode}";
        await LoadLoanSignaturesAsync(loan.BranchId);
        return View("~/Views/Loans/Certificate.cshtml", loan);
    }

    [HttpGet]
    public async Task<IActionResult> Agreement(Guid id)
    {
        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Member!).ThenInclude(m => m.Nominee)
            .Include(l => l.Branch)
            .Include(l => l.LoanProduct)
            .FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();

        ViewData["Title"] = $"Loan Agreement & Application Form — {loan.LoanCode}";
        ViewBag.Tenant = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == _tenant.TenantId);
        await LoadLoanSignaturesAsync(loan.BranchId);
        return View("~/Views/Loans/Agreement.cshtml", loan);
    }

    [HttpGet]
    public async Task<IActionResult> DisbursementReceipt(Guid id)
    {
        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.Member!).ThenInclude(m => m.Nominee)
            .Include(l => l.Branch)
            .Include(l => l.LoanProduct)
            .FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();

        ViewData["Title"] = $"Loan Disbursement Receipt — {loan.LoanCode}";
        ViewBag.Tenant = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == _tenant.TenantId);
        await LoadLoanSignaturesAsync(loan.BranchId);
        return View("~/Views/Loans/DisbursementReceipt.cshtml", loan);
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
        var remPrincipal = Math.Round(unpaid.Sum(s => Math.Max(0m, s.PrincipalDue - s.PrincipalPaid)), 2, MidpointRounding.AwayFromZero);
        var remInt = unpaid.Sum(s => Math.Max(0m, s.InterestDue - s.InterestPaid));
        var rebate = isEarlyClosure ? Math.Round(remInt * Math.Clamp(rebatePercent, 0m, 100m) / 100m, 2, MidpointRounding.AwayFromZero) : 0m;
        var netInterest = Math.Round(Math.Max(0m, remInt - rebate), 2, MidpointRounding.AwayFromZero);
        var charges = Math.Round(Math.Max(0m, otherCharges), 2, MidpointRounding.AwayFromZero);
        var totalCollected = Math.Round(remPrincipal + netInterest + charges, 2, MidpointRounding.AwayFromZero);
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

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = loan.BranchId,
            Module = "Loan Management",
            Action = isEarlyClosure ? "Early Loan Settlement & Closure" : "Closed Loan",
            RefId = loan.LoanCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Cashier,
            Details = $"Closed {loan.LoanCode}: Principal={remPrincipal:N2}, NetInterest={netInterest:N2}, Rebate={rebate:N2}, Charges={charges:N2}"
        });

        if (totalCollected > 0m)
        {
            var coa = await _db.ChartOfAccounts.AsNoTracking()
                .Where(a => a.AccountCode == "1010" || a.AccountCode == "1030" || a.AccountCode == "4010" || a.AccountCode == "4030")
                .ToDictionaryAsync(a => a.AccountCode, a => a.Id);

            if (coa.TryGetValue("1010", out var cashAccId) && coa.TryGetValue("1030", out var portfolioAccId))
            {
                var lines = new List<VoucherLine>
                {
                    new() { TenantId = _tenant.TenantId, AccountId = cashAccId, Debit = totalCollected, Credit = 0m, Memo = $"Loan settlement {loan.LoanCode}" }
                };
                if (remPrincipal > 0m)
                    lines.Add(new() { TenantId = _tenant.TenantId, AccountId = portfolioAccId, Debit = 0m, Credit = remPrincipal, Memo = $"Principal settled ({loan.LoanCode})" });

                var interestCredit = netInterest + (charges > 0m && !coa.ContainsKey("4030") ? charges : 0m);
                if (interestCredit > 0m && coa.TryGetValue("4010", out var intAccId))
                    lines.Add(new() { TenantId = _tenant.TenantId, AccountId = intAccId, Debit = 0m, Credit = interestCredit, Memo = $"Interest settled ({loan.LoanCode})" });

                if (charges > 0m && coa.TryGetValue("4030", out var penAccId))
                    lines.Add(new() { TenantId = _tenant.TenantId, AccountId = penAccId, Debit = 0m, Credit = charges, Memo = $"Closure charges ({loan.LoanCode})" });

                var totalCr = lines.Sum(l => l.Credit);
                if (Math.Abs(totalCollected - totalCr) < 0.01m)
                {
                    _db.Vouchers.Add(new Voucher
                    {
                        TenantId = _tenant.TenantId,
                        BranchId = loan.BranchId,
                        VoucherNo = await NextVoucherNoAsync(VoucherType.RV),
                        VoucherType = VoucherType.RV,
                        PostingDate = today,
                        Narration = $"Loan Settlement & Closure — {loan.LoanCode}",
                        TotalDebit = totalCollected,
                        TotalCredit = totalCr,
                        Status = VoucherStatus.Posted,
                        PostedBy = _tenant.UserName ?? "system",
                        Lines = lines
                    });
                }
            }
        }

        await _db.SaveChangesAsync();

        TempData["Success"] = $"Loan {loan.LoanCode} settled & closed (Rebate: ৳ {rebate:N2}).";
        return RedirectToAction(nameof(Closing));
    }

    private async Task<string> NextVoucherNoAsync(VoucherType type)
    {
        var prefix = $"{type}-{DateTime.UtcNow:yyyyMMdd}-";
        var seq = await _db.Vouchers.CountAsync(v => v.VoucherNo.StartsWith(prefix)) + 1;
        var vNo = $"{prefix}{seq:D3}";
        while (await _db.Vouchers.AnyAsync(v => v.VoucherNo == vNo))
        {
            seq++;
            vNo = $"{prefix}{seq:D3}";
        }
        return vNo;
    }

    private async Task LoadLoanSignaturesAsync(Guid branchId)
    {
        var staffWithRoles = await (
            from u in _db.Users.AsNoTracking()
            join ur in _db.UserRoles.AsNoTracking() on u.Id equals ur.UserId
            join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where u.TenantId == _tenant.TenantId && u.IsActive && u.MemberId == null
            select new { u.FullName, u.BranchId, u.SignatureBase64, Role = r.Name }
        ).ToListAsync();

        var officer = staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.LoanOfficer && x.BranchId == branchId && !string.IsNullOrEmpty(x.SignatureBase64))
                   ?? staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.LoanOfficer && !string.IsNullOrEmpty(x.SignatureBase64))
                   ?? staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.LoanOfficer);

        var manager = staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.Manager && x.BranchId == branchId && !string.IsNullOrEmpty(x.SignatureBase64))
                   ?? staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.Manager && !string.IsNullOrEmpty(x.SignatureBase64))
                   ?? staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.Manager);

        var cashier = staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.Cashier && x.BranchId == branchId && !string.IsNullOrEmpty(x.SignatureBase64))
                   ?? staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.Cashier && !string.IsNullOrEmpty(x.SignatureBase64))
                   ?? staffWithRoles.FirstOrDefault(x => x.Role == AppRoles.Cashier);

        ViewBag.OfficerName = officer?.FullName ?? "";
        ViewBag.OfficerSig = officer?.SignatureBase64;
        ViewBag.ManagerName = manager?.FullName ?? "";
        ViewBag.ManagerSig = manager?.SignatureBase64;
        ViewBag.CashierName = cashier?.FullName ?? "";
        ViewBag.CashierSig = cashier?.SignatureBase64;
    }
}
