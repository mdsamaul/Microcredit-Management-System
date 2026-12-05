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
}
