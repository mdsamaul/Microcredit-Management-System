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
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.Cashier}")]
public class AccountingController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IAccountingService _accounting;

    public AccountingController(AppDbContext db, ITenantContext tenant, IAccountingService accounting)
    {
        _db = db;
        _tenant = tenant;
        _accounting = accounting;
    }

    [HttpGet("cashbook")]
    public async Task<IActionResult> GetCashBook(
        [FromQuery] Guid? branchId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _accounting.GetCashBookAsync(
            new CashBookFilterRequest(branchId, fromDate, toDate, search, page, pageSize), ct);

        if (!result.Success)
        {
            return result.StatusCode == 403
                ? StatusCode(403, new { message = result.Error })
                : BadRequest(new { message = result.Error });
        }

        return Ok(result);
    }

    [HttpGet("ledger")]
    public async Task<IActionResult> GetGeneralLedger(
        [FromQuery] string? code,
        [FromQuery] Guid? branchId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _accounting.GetGeneralLedgerAsync(
            new GeneralLedgerFilterRequest(code, branchId, fromDate, toDate, search, page, pageSize), ct);

        if (!result.Success)
        {
            return result.StatusCode == 403
                ? StatusCode(403, new { message = result.Error })
                : BadRequest(new { message = result.Error });
        }

        return Ok(result);
    }

    [HttpGet("coa")]
    public async Task<IActionResult> GetCoa()
    {
        var items = await _db.ChartOfAccounts.AsNoTracking()
            .OrderBy(c => c.AccountCode)
            .Select(c => new
            {
                c.Id, c.AccountCode, c.NameEn, c.NameBn,
                category = c.Category.ToString(), c.IsSystemAccount, c.IsActive
            })
            .ToListAsync();
        return Ok(items);
    }

    [HttpPost("coa")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    public async Task<IActionResult> CreateCoa([FromBody] CreateCoaRequest req, CancellationToken ct = default)
    {
        var result = await _accounting.CreateCoaAccountAsync(req, ct);
        if (!result.Success)
        {
            return result.StatusCode == 409
                ? Conflict(new { message = result.Error })
                : BadRequest(new { message = result.Error });
        }

        return Ok(new { id = result.Id, accountCode = result.AccountCode, nameEn = result.NameEn, category = result.Category });
    }

    [HttpGet("vouchers")]
    public async Task<IActionResult> GetVouchers([FromQuery] Guid? branchId, [FromQuery] VoucherType? type, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.Vouchers.AsNoTracking()
            .Include(v => v.Branch)
            .Include(v => v.Lines).ThenInclude(l => l.Account)
            .AsQueryable();

        if (branchId.HasValue) q = q.Where(v => v.BranchId == branchId.Value);
        if (type.HasValue) q = q.Where(v => v.VoucherType == type.Value);

        var totalCount = await q.CountAsync();
        var items = await q.OrderByDescending(v => v.PostingDate).ThenByDescending(v => v.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(v => new
            {
                v.Id, v.VoucherNo, voucherType = v.VoucherType.ToString(), v.PostingDate,
                branchName = v.Branch != null ? v.Branch.NameEn : "",
                v.Narration, v.TotalDebit, v.TotalCredit, status = v.Status.ToString(),
                v.PostedBy,
                lines = v.Lines.Select(l => new
                {
                    accountCode = l.Account != null ? l.Account.AccountCode : "",
                    accountName = l.Account != null ? l.Account.NameEn : "",
                    l.Debit, l.Credit, l.Memo
                })
            })
            .ToListAsync();

        return Ok(new { totalCount, page, pageSize, items });
    }

    [HttpPost("vouchers")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> PostVoucher([FromBody] CreateVoucherRequest req)
    {
        if (req.Lines is null || req.Lines.Count < 2)
            return BadRequest(new { message = "Double-entry voucher requires at least 2 lines." });

        var totalDr = Math.Round(req.Lines.Sum(l => l.Debit), 2, MidpointRounding.AwayFromZero);
        var totalCr = Math.Round(req.Lines.Sum(l => l.Credit), 2, MidpointRounding.AwayFromZero);
        if (totalDr <= 0m || totalDr != totalCr)
            return BadRequest(new { message = $"Debit ({totalDr:N2}) must equal Credit ({totalCr:N2}) and be positive." });

        var prefix = req.VoucherType.ToString();
        var seq = await _db.Vouchers.CountAsync(v => v.VoucherType == req.VoucherType) + 1;
        var voucherNo = $"{prefix}-{DateTime.UtcNow.Year}-{seq:D4}";
        while (await _db.Vouchers.AnyAsync(v => v.VoucherNo == voucherNo))
        {
            seq++;
            voucherNo = $"{prefix}-{DateTime.UtcNow.Year}-{seq:D4}";
        }

        var voucher = new Voucher
        {
            TenantId = _tenant.TenantId,
            BranchId = req.BranchId,
            VoucherNo = voucherNo,
            VoucherType = req.VoucherType,
            PostingDate = req.PostingDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
            Narration = req.Narration.Trim(),
            ReferenceNo = req.ReferenceNo?.Trim(),
            TotalDebit = totalDr,
            TotalCredit = totalCr,
            Status = VoucherStatus.Posted,
            PostedBy = _tenant.UserName ?? "system",
            Lines = req.Lines.Select(l => new VoucherLine
            {
                TenantId = _tenant.TenantId,
                AccountId = l.AccountId,
                Debit = Math.Round(l.Debit, 2, MidpointRounding.AwayFromZero),
                Credit = Math.Round(l.Credit, 2, MidpointRounding.AwayFromZero),
                Memo = l.Memo?.Trim()
            }).ToList()
        };

        _db.Vouchers.Add(voucher);
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = req.BranchId,
            Module = "Accounting",
            Action = $"Posted {prefix} Voucher",
            RefId = voucherNo,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Accountant,
            Details = $"{voucher.Narration} (Dr/Cr: {totalDr:N2})"
        });

        await _db.SaveChangesAsync();
        return Ok(new { voucher.Id, voucher.VoucherNo, voucher.TotalDebit, voucher.TotalCredit, status = voucher.Status.ToString() });
    }

    [HttpPost("vouchers/{id:guid}/reverse")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    public async Task<IActionResult> ReverseVoucher(Guid id, [FromBody] ReverseVoucherRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Reason))
            return BadRequest(new { message = "Reversal reason is required." });

        var orig = await _db.Vouchers.Include(v => v.Lines).FirstOrDefaultAsync(v => v.Id == id);
        if (orig is null) return NotFound();
        if (orig.Status == VoucherStatus.Reversed)
            return BadRequest(new { message = "Voucher is already reversed." });

        var seq = await _db.Vouchers.CountAsync(v => v.VoucherType == VoucherType.JV) + 1;
        var revNo = $"JV-{DateTime.UtcNow.Year}-{seq:D4}";
        while (await _db.Vouchers.AnyAsync(v => v.VoucherNo == revNo)) { seq++; revNo = $"JV-{DateTime.UtcNow.Year}-{seq:D4}"; }

        var reversing = new Voucher
        {
            TenantId = _tenant.TenantId,
            BranchId = orig.BranchId,
            VoucherNo = revNo,
            VoucherType = VoucherType.JV,
            PostingDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Narration = $"Reversal of {orig.VoucherNo}: {req.Reason.Trim()}",
            ReferenceNo = orig.VoucherNo,
            TotalDebit = orig.TotalCredit,
            TotalCredit = orig.TotalDebit,
            Status = VoucherStatus.Posted,
            PostedBy = _tenant.UserName ?? "system",
            ReversedVoucherId = orig.Id,
            Lines = orig.Lines.Select(l => new VoucherLine
            {
                TenantId = _tenant.TenantId,
                AccountId = l.AccountId,
                Debit = l.Credit,
                Credit = l.Debit,
                Memo = $"Reversal: {l.Memo}"
            }).ToList()
        };

        orig.Status = VoucherStatus.Reversed;
        orig.ReversalReason = req.Reason.Trim();
        orig.ReversedAtUtc = DateTime.UtcNow;

        _db.Vouchers.Add(reversing);
        await _db.SaveChangesAsync();

        return Ok(new { originalVoucher = orig.VoucherNo, reversingVoucher = revNo, status = "Reversed" });
    }

    [HttpGet("trial-balance")]
    public async Task<IActionResult> GetTrialBalance()
    {
        var accounts = await _db.ChartOfAccounts.AsNoTracking().OrderBy(a => a.AccountCode).ToListAsync();
        var sums = await _db.VoucherLines.AsNoTracking()
            .Where(l => l.Voucher != null && l.Voucher.Status == VoucherStatus.Posted)
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId);

        decimal totDr = 0m, totCr = 0m;
        var rows = new List<object>();

        foreach (var a in accounts)
        {
            sums.TryGetValue(a.Id, out var s);
            var rawDiff = (s?.Dr ?? 0m) - (s?.Cr ?? 0m);
            decimal tbDr = rawDiff > 0 ? rawDiff : 0m;
            decimal tbCr = rawDiff < 0 ? Math.Abs(rawDiff) : 0m;
            totDr += tbDr;
            totCr += tbCr;

            rows.Add(new
            {
                a.AccountCode, a.NameEn, a.NameBn, category = a.Category.ToString(),
                debitBalance = tbDr, creditBalance = tbCr
            });
        }

        return Ok(new { totalDebit = totDr, totalCredit = totCr, isBalanced = totDr == totCr, rows });
    }

    [HttpGet("balance-sheet")]
    public async Task<IActionResult> GetBalanceSheet()
    {
        var accounts = await _db.ChartOfAccounts.AsNoTracking().OrderBy(a => a.AccountCode).ToListAsync();
        var sums = await _db.VoucherLines.AsNoTracking()
            .Where(l => l.Voucher != null && l.Voucher.Status == VoucherStatus.Posted)
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId);

        decimal assets = 0m, liabilities = 0m, equity = 0m, income = 0m, expense = 0m;
        foreach (var a in accounts)
        {
            sums.TryGetValue(a.Id, out var s);
            var dr = s?.Dr ?? 0m;
            var cr = s?.Cr ?? 0m;
            switch (a.Category)
            {
                case AccountCategory.Asset: assets += (dr - cr); break;
                case AccountCategory.Liability: liabilities += (cr - dr); break;
                case AccountCategory.Equity: equity += (cr - dr); break;
                case AccountCategory.Income: income += (cr - dr); break;
                case AccountCategory.Expense: expense += (dr - cr); break;
            }
        }

        var netSurplus = income - expense;
        return Ok(new
        {
            totalAssets = assets,
            totalLiabilities = liabilities,
            totalEquity = equity,
            netSurplus,
            totalLiabilitiesAndEquity = liabilities + equity + netSurplus
        });
    }
}
