using System.Security.Claims;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/member-portal")]
[Authorize(Roles = AppRoles.Member)]
public class MemberPortalController : ControllerBase
{
    private readonly AppDbContext _db;

    public MemberPortalController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("me")]
    public async Task<ActionResult<MemberDetailDto>> GetMyProfile()
    {
        var memberIdClaim = User.FindFirstValue("member_id");
        if (!Guid.TryParse(memberIdClaim, out var memberId))
            return Unauthorized(new { message = "Member identity claim missing." });

        var m = await _db.Members.AsNoTracking()
            .Include(x => x.Branch)
            .Include(x => x.Nominee)
            .FirstOrDefaultAsync(x => x.Id == memberId);

        if (m is null) return NotFound();

        return Ok(new MemberDetailDto(
            m.Id,
            m.MemberCode,
            m.BranchId,
            m.Branch?.BranchCode ?? "",
            m.Branch?.NameEn ?? "",
            m.FullName,
            m.FullNameBn,
            m.FatherOrSpouseName,
            m.DateOfBirth,
            m.Gender,
            m.Occupation,
            m.MonthlyIncome,
            m.Phone,
            m.Email,
            m.PresentAddress,
            m.PermanentAddress,
            m.NidNumber,
            m.NidVerified,
            m.NidDocName,
            m.PhotoBase64,
            m.RegistrationDate,
            m.VerificationStatus.ToString(),
            m.VerificationRemarks,
            m.Status.ToString(),
            m.PortalUsername,
            m.Nominee is null
                ? null
                : new NomineeDto(
                    m.Nominee.FullName,
                    m.Nominee.Relation,
                    m.Nominee.NidNumber,
                    m.Nominee.Phone,
                    m.Nominee.SharePercent,
                    m.Nominee.Address)
        ));
    }

    [HttpGet("loans")]
    public async Task<IActionResult> GetMyLoans()
    {
        var memberIdClaim = User.FindFirstValue("member_id");
        if (!Guid.TryParse(memberIdClaim, out var memberId))
            return Unauthorized();

        var loans = await _db.Loans.AsNoTracking()
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .Where(l => l.MemberId == memberId)
            .OrderByDescending(l => l.CreatedAtUtc)
            .Select(l => new
            {
                l.Id,
                l.LoanCode,
                product = l.LoanProduct != null ? l.LoanProduct.NameEn : "",
                l.RequestedAmount,
                l.ApprovedAmount,
                l.AnnualInterestRate,
                interestMethod = l.InterestMethod.ToString(),
                repaymentMethod = l.RepaymentMethod.ToString(),
                frequency = l.Frequency.ToString(),
                l.InstallmentCount,
                status = l.Status.ToString(),
                l.DisbursedDate,
                outstandingPrincipal = l.ScheduleItems.Sum(s => s.PrincipalDue - s.PrincipalPaid)
            })
            .ToListAsync();

        return Ok(loans);
    }

    [HttpGet("loans/{loanId:guid}/schedule")]
    public async Task<IActionResult> GetMyLoanSchedule(Guid loanId)
    {
        var memberIdClaim = User.FindFirstValue("member_id");
        if (!Guid.TryParse(memberIdClaim, out var memberId))
            return Unauthorized();

        var loan = await _db.Loans.AsNoTracking()
            .Include(l => l.ScheduleItems)
            .FirstOrDefaultAsync(l => l.Id == loanId && l.MemberId == memberId);

        if (loan is null) return NotFound();

        var rows = loan.ScheduleItems.OrderBy(s => s.InstallmentNo)
            .Select(s => new LoanScheduleRowDto(
                s.InstallmentNo, s.DueDate, s.OpeningBalance, s.PrincipalDue,
                s.InterestDue, s.TotalDue, s.PrincipalPaid, s.InterestPaid,
                s.TotalPaid, s.ClosingBalance, s.Status.ToString(), s.PaidDate))
            .ToList();

        return Ok(new { loan.Id, loan.LoanCode, status = loan.Status.ToString(), schedule = rows });
    }

    [HttpGet("receipts")]
    public async Task<IActionResult> GetMyReceipts()
    {
        var memberIdClaim = User.FindFirstValue("member_id");
        if (!Guid.TryParse(memberIdClaim, out var memberId))
            return Unauthorized();

        var receipts = await _db.LoanCollections.AsNoTracking()
            .Include(c => c.Loan)
            .Where(c => c.MemberId == memberId)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Select(c => new
            {
                c.Id, c.ReceiptNo, c.CollectionDate,
                loanCode = c.Loan != null ? c.Loan.LoanCode : "",
                c.PrincipalPaid, c.InterestPaid, c.PenaltyPaid, c.TotalPaid,
                status = c.Status.ToString()
            })
            .ToListAsync();

        return Ok(receipts);
    }

    [HttpGet("savings")]
    public async Task<IActionResult> GetMySavings()
    {
        var memberIdClaim = User.FindFirstValue("member_id");
        if (!Guid.TryParse(memberIdClaim, out var memberId))
            return Unauthorized();

        var accounts = await _db.SavingsAccounts.AsNoTracking()
            .Include(a => a.Transactions)
            .Where(a => a.MemberId == memberId)
            .Select(a => new
            {
                a.Id, a.AccountNo, accountType = a.AccountType.ToString(), a.Balance, a.OpenedDate,
                recentTransactions = a.Transactions.OrderByDescending(t => t.CreatedAtUtc).Take(10).Select(t => new
                {
                    t.RefNo, t.TransactionDate, type = t.Type.ToString(), t.Amount, t.BalanceAfter
                })
            })
            .ToListAsync();

        return Ok(new { totalBalance = accounts.Sum(x => x.Balance), accounts });
    }
}
