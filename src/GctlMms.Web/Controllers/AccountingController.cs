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
    public async Task<IActionResult> GetVouchers(
        [FromQuery] Guid? branchId,
        [FromQuery] VoucherType? type,
        [FromQuery] VoucherStatus? status,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _accounting.GetVouchersAsync(
            new VoucherFilterRequest(branchId, type, status, fromDate, toDate, search, page, pageSize), ct);

        if (!result.Success)
        {
            return result.StatusCode == 403
                ? StatusCode(403, new { message = result.Error })
                : BadRequest(new { message = result.Error });
        }

        return Ok(new
        {
            totalCount = result.TotalCount,
            page = result.Page,
            pageSize = result.PageSize,
            totalPages = result.TotalPages,
            items = result.Vouchers
        });
    }

    [HttpPost("vouchers")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> PostVoucher([FromBody] CreateVoucherRequest req, CancellationToken ct = default)
    {
        var result = await _accounting.PostVoucherAsync(req, ct);
        if (!result.Success)
        {
            return result.StatusCode switch
            {
                403 => StatusCode(403, new { message = result.Error }),
                409 => Conflict(new { message = result.Error }),
                _ => BadRequest(new { message = result.Error })
            };
        }

        return Ok(new
        {
            id = result.VoucherId,
            voucherNo = result.VoucherNo,
            totalDebit = result.TotalDebit,
            totalCredit = result.TotalCredit,
            status = result.Status
        });
    }

    [HttpPost("vouchers/draft")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> SaveDraftVoucher([FromBody] CreateVoucherRequest req, CancellationToken ct = default)
    {
        var result = await _accounting.SaveDraftVoucherAsync(req, ct);
        if (!result.Success)
        {
            return result.StatusCode switch
            {
                403 => StatusCode(403, new { message = result.Error }),
                409 => Conflict(new { message = result.Error }),
                _ => BadRequest(new { message = result.Error })
            };
        }

        return Ok(new
        {
            id = result.VoucherId,
            voucherNo = result.VoucherNo,
            totalDebit = result.TotalDebit,
            totalCredit = result.TotalCredit,
            status = result.Status
        });
    }

    [HttpPut("vouchers/{id:guid}/draft")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> UpdateDraftVoucher(Guid id, [FromBody] CreateVoucherRequest req, CancellationToken ct = default)
    {
        var result = await _accounting.UpdateDraftVoucherAsync(id, req, ct);
        if (!result.Success)
        {
            return result.StatusCode switch
            {
                403 => StatusCode(403, new { message = result.Error }),
                404 => NotFound(new { message = result.Error }),
                409 => Conflict(new { message = result.Error }),
                _ => BadRequest(new { message = result.Error })
            };
        }

        return Ok(new
        {
            id = result.VoucherId,
            voucherNo = result.VoucherNo,
            totalDebit = result.TotalDebit,
            totalCredit = result.TotalCredit,
            status = result.Status
        });
    }

    [HttpPost("vouchers/{id:guid}/post")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> PostDraftVoucher(Guid id, CancellationToken ct = default)
    {
        var result = await _accounting.PostDraftVoucherAsync(id, ct);
        if (!result.Success)
        {
            return result.StatusCode switch
            {
                403 => StatusCode(403, new { message = result.Error }),
                404 => NotFound(new { message = result.Error }),
                409 => Conflict(new { message = result.Error }),
                _ => BadRequest(new { message = result.Error })
            };
        }

        return Ok(new
        {
            id = result.VoucherId,
            voucherNo = result.VoucherNo,
            totalDebit = result.TotalDebit,
            totalCredit = result.TotalCredit,
            status = result.Status
        });
    }

    [HttpPost("vouchers/{id:guid}/reverse")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    public async Task<IActionResult> ReverseVoucher(Guid id, [FromBody] ReverseVoucherRequest req, CancellationToken ct = default)
    {
        var result = await _accounting.ReverseVoucherAsync(id, req, ct);
        if (!result.Success)
        {
            return result.StatusCode switch
            {
                403 => StatusCode(403, new { message = result.Error }),
                404 => NotFound(new { message = result.Error }),
                409 => Conflict(new { message = result.Error }),
                _ => BadRequest(new { message = result.Error })
            };
        }

        return Ok(new
        {
            originalVoucher = result.VoucherNo,
            reversingVoucher = result.ReversingVoucherNo,
            status = result.Status
        });
    }

    [HttpGet("income-expense")]
    public async Task<IActionResult> GetIncomeExpense(
        [FromQuery] Guid? branchId,
        [FromQuery] string? entryType,
        [FromQuery] Guid? categoryAccountId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        var result = await _accounting.GetIncomeExpenseAsync(
            new IncomeExpenseFilterRequest(branchId, entryType, categoryAccountId, fromDate, toDate, search, page, pageSize), ct);

        if (!result.Success)
        {
            return result.StatusCode == 403
                ? StatusCode(403, new { message = result.Error })
                : BadRequest(new { message = result.Error });
        }

        return Ok(result);
    }

    [HttpPost("income-expense")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> PostIncomeExpense([FromBody] PostIncomeExpenseRequest req, CancellationToken ct = default)
    {
        var result = await _accounting.PostIncomeExpenseAsync(req, ct);
        if (!result.Success)
        {
            return result.StatusCode switch
            {
                403 => StatusCode(403, new { message = result.Error }),
                409 => Conflict(new { message = result.Error }),
                _ => BadRequest(new { message = result.Error })
            };
        }

        return Ok(new
        {
            id = result.VoucherId,
            voucherNo = result.VoucherNo,
            totalDebit = result.TotalDebit,
            totalCredit = result.TotalCredit,
            status = result.Status
        });
    }

    [HttpGet("bank")]
    public async Task<IActionResult> GetBankTransactions(
        [FromQuery] Guid? branchId,
        [FromQuery] string? txType,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        var result = await _accounting.GetBankTransactionsAsync(
            new BankTransactionFilterRequest(branchId, txType, fromDate, toDate, search, page, pageSize), ct);

        if (!result.Success)
        {
            return result.StatusCode == 403
                ? StatusCode(403, new { message = result.Error })
                : BadRequest(new { message = result.Error });
        }

        return Ok(result);
    }

    [HttpPost("bank")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> PostBankTransaction([FromBody] PostBankTransactionRequest req, CancellationToken ct = default)
    {
        var result = await _accounting.PostBankTransactionAsync(req, ct);
        if (!result.Success)
        {
            return result.StatusCode switch
            {
                403 => StatusCode(403, new { message = result.Error }),
                409 => Conflict(new { message = result.Error }),
                _ => BadRequest(new { message = result.Error })
            };
        }

        return Ok(new
        {
            id = result.VoucherId,
            voucherNo = result.VoucherNo,
            totalDebit = result.TotalDebit,
            totalCredit = result.TotalCredit,
            status = result.Status
        });
    }

    [HttpPost("bank-accounts")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    public async Task<IActionResult> CreateBankAccount([FromBody] CreateBankAccountRequest req, CancellationToken ct = default)
    {
        var result = await _accounting.CreateBankAccountAsync(req, ct);
        if (!result.Success)
        {
            return result.StatusCode switch
            {
                403 => StatusCode(403, new { message = result.Error }),
                404 => NotFound(new { message = result.Error }),
                _ => BadRequest(new { message = result.Error })
            };
        }

        return Ok(new { id = result.BankAccountId, code = result.Code });
    }

    [HttpPost("bank-accounts/{id:guid}/verify")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    public async Task<IActionResult> VerifyBankAccount(Guid id, CancellationToken ct = default)
    {
        var result = await _accounting.VerifyBankAccountAsync(id, ct);
        if (!result.Success)
        {
            return result.StatusCode switch
            {
                403 => StatusCode(403, new { message = result.Error }),
                404 => NotFound(new { message = result.Error }),
                _ => BadRequest(new { message = result.Error })
            };
        }

        return Ok(new { id = result.BankAccountId, code = result.Code });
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
