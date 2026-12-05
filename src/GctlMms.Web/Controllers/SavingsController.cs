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
public class SavingsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public SavingsController(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    [HttpGet("accounts")]
    public async Task<IActionResult> GetAccounts([FromQuery] Guid? branchId, [FromQuery] Guid? memberId)
    {
        var q = _db.SavingsAccounts.AsNoTracking()
            .Include(a => a.Member)
            .Include(a => a.Branch)
            .AsQueryable();

        if (branchId.HasValue) q = q.Where(a => a.BranchId == branchId.Value);
        if (memberId.HasValue) q = q.Where(a => a.MemberId == memberId.Value);

        var items = await q.OrderByDescending(a => a.CreatedAtUtc)
            .Select(a => new
            {
                a.Id, a.AccountNo, accountType = a.AccountType.ToString(),
                a.Balance, a.OpenedDate, a.IsActive,
                branchName = a.Branch != null ? a.Branch.NameEn : "",
                memberCode = a.Member != null ? a.Member.MemberCode : "",
                memberName = a.Member != null ? a.Member.FullName : ""
            })
            .ToListAsync();

        var totalLiability = items.Sum(x => x.Balance);
        return Ok(new { totalSavingsLiability = totalLiability, count = items.Count, items });
    }

    [HttpPost("accounts")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    public async Task<IActionResult> OpenAccount([FromBody] OpenSavingsAccountRequest req)
    {
        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == req.MemberId && m.Status == MemberStatus.Active);
        if (member is null) return BadRequest(new { message = "Active member not found." });

        var count = await _db.SavingsAccounts.CountAsync() + 1;
        var accNo = $"SAV-{DateTime.UtcNow.Year}-{count:D4}";
        while (await _db.SavingsAccounts.AnyAsync(a => a.AccountNo == accNo))
        {
            count++;
            accNo = $"SAV-{DateTime.UtcNow.Year}-{count:D4}";
        }

        var initial = Math.Round(Math.Max(0m, req.InitialDeposit), 2, MidpointRounding.AwayFromZero);
        var account = new SavingsAccount
        {
            TenantId = _tenant.TenantId,
            BranchId = member.BranchId,
            MemberId = member.Id,
            AccountNo = accNo,
            AccountType = req.AccountType,
            Balance = initial,
            IsActive = true
        };

        _db.SavingsAccounts.Add(account);

        if (initial > 0m)
        {
            var txSeq = await _db.SavingsTransactions.CountAsync() + 1;
            _db.SavingsTransactions.Add(new SavingsTransaction
            {
                TenantId = _tenant.TenantId,
                BranchId = member.BranchId,
                SavingsAccount = account,
                MemberId = member.Id,
                RefNo = $"STX-{DateTime.UtcNow.Year}-{txSeq:D4}",
                Type = SavingsTransactionType.Deposit,
                Amount = initial,
                BalanceAfter = initial,
                PaymentMethod = req.PaymentMethod,
                PerformedBy = _tenant.UserName ?? "system",
                Remarks = "Initial opening deposit (Cr 2010 Member Savings Liability)"
            });
        }

        await _db.SaveChangesAsync();
        return Ok(new { account.Id, account.AccountNo, accountType = account.AccountType.ToString(), account.Balance });
    }

    [HttpPost("deposit")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    public async Task<IActionResult> Deposit([FromBody] SavingsDepositRequest req)
    {
        if (req.Amount <= 0) return BadRequest(new { message = "Deposit amount must be positive." });

        var acc = await _db.SavingsAccounts.FirstOrDefaultAsync(a => a.Id == req.SavingsAccountId && a.IsActive);
        if (acc is null) return NotFound(new { message = "Active savings account not found." });

        var amt = Math.Round(req.Amount, 2, MidpointRounding.AwayFromZero);
        acc.Balance += amt;

        var seq = await _db.SavingsTransactions.CountAsync() + 1;
        var refNo = $"STX-{DateTime.UtcNow.Year}-{seq:D4}";
        while (await _db.SavingsTransactions.AnyAsync(t => t.RefNo == refNo))
        {
            seq++;
            refNo = $"STX-{DateTime.UtcNow.Year}-{seq:D4}";
        }

        var tx = new SavingsTransaction
        {
            TenantId = _tenant.TenantId,
            BranchId = acc.BranchId,
            SavingsAccountId = acc.Id,
            MemberId = acc.MemberId,
            RefNo = refNo,
            TransactionDate = req.Date ?? DateOnly.FromDateTime(DateTime.UtcNow),
            Type = SavingsTransactionType.Deposit,
            Amount = amt,
            BalanceAfter = acc.Balance,
            PaymentMethod = string.IsNullOrWhiteSpace(req.PaymentMethod) ? "Cash" : req.PaymentMethod.Trim(),
            PerformedBy = _tenant.UserName ?? "system",
            Remarks = req.Remarks?.Trim() ?? "Member savings deposit"
        };

        _db.SavingsTransactions.Add(tx);
        await _db.SaveChangesAsync();

        return Ok(new { tx.Id, tx.RefNo, acc.AccountNo, tx.Amount, balanceAfter = acc.Balance });
    }

    [HttpPost("withdrawals")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    public async Task<IActionResult> RequestWithdrawal([FromBody] RequestWithdrawalDto req)
    {
        if (req.Amount <= 0) return BadRequest(new { message = "Withdrawal amount must be positive." });

        var acc = await _db.SavingsAccounts.FirstOrDefaultAsync(a => a.Id == req.SavingsAccountId && a.IsActive);
        if (acc is null) return NotFound(new { message = "Savings account not found." });
        if (req.Amount > acc.Balance)
            return BadRequest(new { message = "Current savings balance is lower than requested withdrawal." });

        var seq = await _db.SavingsWithdrawalRequests.CountAsync() + 1;
        var code = $"WDR-{DateTime.UtcNow.Year}-{seq:D4}";

        var wr = new SavingsWithdrawalRequest
        {
            TenantId = _tenant.TenantId,
            BranchId = acc.BranchId,
            SavingsAccountId = acc.Id,
            MemberId = acc.MemberId,
            RequestCode = code,
            Amount = Math.Round(req.Amount, 2, MidpointRounding.AwayFromZero),
            Reason = req.Reason.Trim(),
            Status = WithdrawalRequestStatus.Pending,
            RequestedBy = _tenant.UserName ?? "system"
        };

        _db.SavingsWithdrawalRequests.Add(wr);
        await _db.SaveChangesAsync();

        return Ok(new { wr.Id, wr.RequestCode, wr.Amount, status = wr.Status.ToString() });
    }

    [HttpPost("withdrawals/{id:guid}/review")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<IActionResult> ReviewWithdrawal(Guid id, [FromBody] ReviewWithdrawalDto req)
    {
        var wr = await _db.SavingsWithdrawalRequests.FirstOrDefaultAsync(w => w.Id == id);
        if (wr is null) return NotFound();
        if (wr.Status != WithdrawalRequestStatus.Pending)
            return BadRequest(new { message = "Only Pending withdrawal requests can be reviewed." });

        wr.Status = req.Approve ? WithdrawalRequestStatus.Approved : WithdrawalRequestStatus.Rejected;
        wr.ApprovedBy = _tenant.UserName ?? "system";
        wr.ApprovedAtUtc = DateTime.UtcNow;
        wr.Remarks = req.Remarks?.Trim();
        await _db.SaveChangesAsync();

        return Ok(new { wr.Id, wr.RequestCode, status = wr.Status.ToString(), wr.ApprovedBy });
    }

    [HttpPost("withdrawals/{id:guid}/disburse")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    public async Task<IActionResult> DisburseWithdrawal(Guid id)
    {
        var wr = await _db.SavingsWithdrawalRequests.Include(w => w.SavingsAccount).FirstOrDefaultAsync(w => w.Id == id);
        if (wr is null || wr.SavingsAccount is null) return NotFound();
        if (wr.Status != WithdrawalRequestStatus.Approved)
            return BadRequest(new { message = "Only Manager-Approved withdrawals can be disbursed." });
        if (wr.Amount > wr.SavingsAccount.Balance)
            return BadRequest(new { message = "Insufficient savings balance." });

        wr.SavingsAccount.Balance -= wr.Amount;
        wr.Status = WithdrawalRequestStatus.Disbursed;
        wr.DisbursedBy = _tenant.UserName ?? "system";
        wr.DisbursedAtUtc = DateTime.UtcNow;

        var seq = await _db.SavingsTransactions.CountAsync() + 1;
        var refNo = $"STX-{DateTime.UtcNow.Year}-{seq:D4}";
        while (await _db.SavingsTransactions.AnyAsync(t => t.RefNo == refNo))
        {
            seq++;
            refNo = $"STX-{DateTime.UtcNow.Year}-{seq:D4}";
        }

        _db.SavingsTransactions.Add(new SavingsTransaction
        {
            TenantId = _tenant.TenantId,
            BranchId = wr.BranchId,
            SavingsAccountId = wr.SavingsAccountId,
            MemberId = wr.MemberId,
            RefNo = refNo,
            Type = SavingsTransactionType.Withdrawal,
            Amount = wr.Amount,
            BalanceAfter = wr.SavingsAccount.Balance,
            PaymentMethod = "Cash",
            PerformedBy = _tenant.UserName ?? "system",
            Remarks = $"Approved withdrawal {wr.RequestCode} (Dr 2010 Savings Liability)"
        });

        await _db.SaveChangesAsync();
        return Ok(new { wr.Id, wr.RequestCode, status = wr.Status.ToString(), remainingBalance = wr.SavingsAccount.Balance });
    }

    [HttpPost("interest-run")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    public async Task<IActionResult> PostBatchInterest([FromBody] PostSavingsInterestRequest req)
    {
        if (req.AnnualRatePercent <= 0 || req.PeriodMonths <= 0)
            return BadRequest(new { message = "Rate and period months must be positive." });

        var eligible = await _db.SavingsAccounts
            .Where(a => a.IsActive && a.Balance >= req.MinEligibleBalance)
            .ToListAsync();

        if (eligible.Count == 0)
            return BadRequest(new { message = "No eligible savings accounts found." });

        var runSeq = await _db.SavingsInterestRuns.CountAsync() + 1;
        var runCode = $"INT-{DateTime.UtcNow.Year}-{runSeq:D4}";
        var txSeq = await _db.SavingsTransactions.CountAsync() + 1;
        decimal totalInt = 0m;

        foreach (var acc in eligible)
        {
            var interest = Math.Round(acc.Balance * (req.AnnualRatePercent / 100m) * (req.PeriodMonths / 12m), 2, MidpointRounding.AwayFromZero);
            if (interest <= 0m) continue;

            acc.Balance += interest;
            totalInt += interest;

            _db.SavingsTransactions.Add(new SavingsTransaction
            {
                TenantId = _tenant.TenantId,
                BranchId = acc.BranchId,
                SavingsAccountId = acc.Id,
                MemberId = acc.MemberId,
                RefNo = $"STX-{DateTime.UtcNow.Year}-{txSeq++:D4}",
                Type = SavingsTransactionType.InterestCredit,
                Amount = interest,
                BalanceAfter = acc.Balance,
                PaymentMethod = "Journal",
                PerformedBy = _tenant.UserName ?? "system",
                Remarks = $"Savings interest run {runCode} ({req.AnnualRatePercent}% p.a., {req.PeriodMonths} mo)"
            });
        }

        _db.SavingsInterestRuns.Add(new SavingsInterestRun
        {
            TenantId = _tenant.TenantId,
            RunCode = runCode,
            AnnualRatePercent = req.AnnualRatePercent,
            PeriodMonths = req.PeriodMonths,
            AccountsCredited = eligible.Count,
            TotalInterestPosted = totalInt,
            PostedBy = _tenant.UserName ?? "system"
        });

        await _db.SaveChangesAsync();
        return Ok(new { runCode, accountsCredited = eligible.Count, totalInterestPosted = totalInt });
    }

    [HttpGet("accounts/{id:guid}/statement")]
    public async Task<IActionResult> GetStatement(Guid id)
    {
        var acc = await _db.SavingsAccounts.AsNoTracking()
            .Include(a => a.Member)
            .Include(a => a.Transactions)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (acc is null) return NotFound();

        return Ok(new
        {
            acc.Id, acc.AccountNo, acc.Balance,
            memberCode = acc.Member?.MemberCode,
            memberName = acc.Member?.FullName,
            transactions = acc.Transactions.OrderByDescending(t => t.CreatedAtUtc).Select(t => new
            {
                t.RefNo, t.TransactionDate, type = t.Type.ToString(), t.Amount, t.BalanceAfter, t.Remarks
            })
        });
    }
}
