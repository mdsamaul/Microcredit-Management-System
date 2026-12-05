using GctlMms.Application.Common.Interfaces;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.Cashier}")]
public class AccountingMvcController : Controller
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public AccountingMvcController(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IActionResult> Index()
    {
        ViewData["Title"] = "Accounting & Finance";
        var coa = await _db.ChartOfAccounts.AsNoTracking().OrderBy(c => c.AccountCode).ToListAsync();
        var sums = await _db.VoucherLines.AsNoTracking()
            .Where(l => l.Voucher != null && l.Voucher.Status == VoucherStatus.Posted)
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId);

        ViewBag.AccountBalances = sums;
        ViewBag.Branches = await _db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchCode).ToListAsync();
        ViewBag.Vouchers = await _db.Vouchers.AsNoTracking()
            .Include(v => v.Branch)
            .OrderByDescending(v => v.PostingDate).ThenByDescending(v => v.CreatedAtUtc)
            .Take(25)
            .ToListAsync();

        return View("~/Views/Accounting/Index.cshtml", coa);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> PostSimpleVoucher(Guid branchId, VoucherType voucherType, Guid debitAccountId, Guid creditAccountId, decimal amount, string narration)
    {
        if (amount <= 0 || debitAccountId == creditAccountId || string.IsNullOrWhiteSpace(narration))
        {
            TempData["Error"] = "Select distinct Debit & Credit accounts, positive amount, and narration.";
            return RedirectToAction(nameof(Index));
        }

        var amt = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        var prefix = voucherType.ToString();
        var seq = await _db.Vouchers.CountAsync(v => v.VoucherType == voucherType) + 1;
        var voucherNo = $"{prefix}-{DateTime.UtcNow.Year}-{seq:D4}";
        while (await _db.Vouchers.AnyAsync(v => v.VoucherNo == voucherNo)) { seq++; voucherNo = $"{prefix}-{DateTime.UtcNow.Year}-{seq:D4}"; }

        _db.Vouchers.Add(new Voucher
        {
            TenantId = _tenant.TenantId,
            BranchId = branchId,
            VoucherNo = voucherNo,
            VoucherType = voucherType,
            PostingDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Narration = narration.Trim(),
            TotalDebit = amt,
            TotalCredit = amt,
            Status = VoucherStatus.Posted,
            PostedBy = _tenant.UserName ?? "system",
            Lines = new List<VoucherLine>
            {
                new() { TenantId = _tenant.TenantId, AccountId = debitAccountId, Debit = amt, Credit = 0m, Memo = narration.Trim() },
                new() { TenantId = _tenant.TenantId, AccountId = creditAccountId, Debit = 0m, Credit = amt, Memo = narration.Trim() }
            }
        });

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Voucher {voucherNo} posted (৳ {amt:N2}).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    public async Task<IActionResult> ReverseVoucher(Guid id, string reason)
    {
        var orig = await _db.Vouchers.Include(v => v.Lines).FirstOrDefaultAsync(v => v.Id == id);
        if (orig is null || orig.Status == VoucherStatus.Reversed) return RedirectToAction(nameof(Index));

        var seq = await _db.Vouchers.CountAsync(v => v.VoucherType == VoucherType.JV) + 1;
        var revNo = $"JV-{DateTime.UtcNow.Year}-{seq:D4}";
        while (await _db.Vouchers.AnyAsync(v => v.VoucherNo == revNo)) { seq++; revNo = $"JV-{DateTime.UtcNow.Year}-{seq:D4}"; }

        _db.Vouchers.Add(new Voucher
        {
            TenantId = _tenant.TenantId,
            BranchId = orig.BranchId,
            VoucherNo = revNo,
            VoucherType = VoucherType.JV,
            PostingDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Narration = $"Reversal of {orig.VoucherNo}: {(string.IsNullOrWhiteSpace(reason) ? "Audit correction" : reason.Trim())}",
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
        });

        orig.Status = VoucherStatus.Reversed;
        orig.ReversalReason = string.IsNullOrWhiteSpace(reason) ? "Audit correction" : reason.Trim();
        orig.ReversedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Voucher {orig.VoucherNo} reversed via {revNo}.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Statements()
    {
        ViewData["Title"] = "Financial Statements (Trial Balance, Balance Sheet & Cash Book)";
        var accounts = await _db.ChartOfAccounts.AsNoTracking().OrderBy(a => a.AccountCode).ToListAsync();
        var sums = await _db.VoucherLines.AsNoTracking()
            .Where(l => l.Voucher != null && l.Voucher.Status == VoucherStatus.Posted)
            .GroupBy(l => l.AccountId)
            .Select(g => new { AccountId = g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) })
            .ToDictionaryAsync(x => x.AccountId);

        ViewBag.AccountSums = sums;
        var cashAcc = accounts.FirstOrDefault(a => a.AccountCode == "1010");
        ViewBag.CashLines = cashAcc is null
            ? new List<VoucherLine>()
            : await _db.VoucherLines.AsNoTracking()
                .Include(l => l.Voucher)
                .Where(l => l.AccountId == cashAcc.Id && l.Voucher != null && l.Voucher.Status == VoucherStatus.Posted)
                .OrderBy(l => l.Voucher!.PostingDate).ThenBy(l => l.CreatedAtUtc)
                .ToListAsync();

        return View("~/Views/Accounting/Statements.cshtml", accounts);
    }
}
