using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services.AccountsFinance;
using GctlMms.Web.Filters;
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
    private readonly IVoucherService _voucherService;
    private readonly IGeneralLedgerService _generalLedgerService;
    private readonly ICashBookService _cashBookService;
    private readonly ITrialBalanceService _trialBalanceService;
    private readonly IBalanceSheetService _balanceSheetService;
    private readonly IIncomeExpenseService _incomeExpenseService;

    public AccountingController(AppDbContext db, ITenantContext tenant, IAccountingService accounting)
        : this(db, tenant, accounting, new VoucherService(db, tenant, new VoucherCoreService(db, tenant)))
    {
    }

    public AccountingController(AppDbContext db, ITenantContext tenant, IAccountingService accounting, IVoucherService voucherService)
        : this(db, tenant, accounting, voucherService, new GeneralLedgerService(db, tenant, voucherService), new CashBookService(db, tenant, voucherService), new TrialBalanceService(db, tenant), new BalanceSheetService(db, tenant), new IncomeExpenseService(db, tenant, voucherService))
    {
    }

    [Microsoft.Extensions.DependencyInjection.ActivatorUtilitiesConstructor]
    public AccountingController(
        AppDbContext db,
        ITenantContext tenant,
        IAccountingService accounting,
        IVoucherService voucherService,
        IGeneralLedgerService generalLedgerService,
        ICashBookService cashBookService,
        ITrialBalanceService trialBalanceService,
        IBalanceSheetService balanceSheetService,
        IIncomeExpenseService incomeExpenseService)
    {
        _db = db;
        _tenant = tenant;
        _accounting = accounting;
        _voucherService = voucherService;
        _generalLedgerService = generalLedgerService;
        _cashBookService = cashBookService;
        _trialBalanceService = trialBalanceService;
        _balanceSheetService = balanceSheetService;
        _incomeExpenseService = incomeExpenseService;
    }

    [HttpGet("cashbook")]
    [RequirePermission("accounting.cashbook", PermissionOperation.View)]
    public async Task<IActionResult> GetCashBook(
        [FromQuery] Guid? branchId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var result = await _cashBookService.GetCashBookAsync(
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
    [RequirePermission("accounting.ledger", PermissionOperation.View)]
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
        var result = await _generalLedgerService.GetGeneralLedgerAsync(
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
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.View)]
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
        var result = await _voucherService.GetVouchersAsync(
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
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.Add)]
    public async Task<IActionResult> PostVoucher([FromBody] CreateVoucherRequest req, CancellationToken ct = default)
    {
        var result = await _voucherService.PostVoucherAsync(req, ct);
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
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.Add)]
    public async Task<IActionResult> SaveDraftVoucher([FromBody] CreateVoucherRequest req, CancellationToken ct = default)
    {
        var result = await _voucherService.SaveDraftVoucherAsync(req, ct);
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
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.Edit)]
    public async Task<IActionResult> UpdateDraftVoucher(Guid id, [FromBody] CreateVoucherRequest req, CancellationToken ct = default)
    {
        var result = await _voucherService.UpdateDraftVoucherAsync(id, req, ct);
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
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.Edit)]
    public async Task<IActionResult> PostDraftVoucher(Guid id, CancellationToken ct = default)
    {
        var result = await _voucherService.PostDraftVoucherAsync(id, ct);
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
    [RequirePermission("accounting.vouchers", PermissionOperation.Edit)]
    public async Task<IActionResult> ReverseVoucher(Guid id, [FromBody] ReverseVoucherRequest req, CancellationToken ct = default)
    {
        var result = await _voucherService.ReverseVoucherAsync(id, req, ct);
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
    [RequirePermission("accounting.income-expense", PermissionOperation.View)]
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
        var result = await _incomeExpenseService.GetIncomeExpenseAsync(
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
    [RequirePermission("accounting.income-expense", PermissionOperation.Add)]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> PostIncomeExpense([FromBody] PostIncomeExpenseRequest req, CancellationToken ct = default)
    {
        var result = await _incomeExpenseService.PostIncomeExpenseAsync(req, ct);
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
    [RequirePermission("accounting.trial-balance", PermissionOperation.View)]
    public async Task<IActionResult> GetTrialBalance(
        [FromQuery] Guid? branchId,
        [FromQuery] string? fiscalYear,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] bool includeZero = false,
        CancellationToken ct = default)
    {
        var result = await _trialBalanceService.GetTrialBalanceAsync(
            new TrialBalanceFilterRequest(branchId, fiscalYear, fromDate, toDate, includeZero), ct);

        if (!result.Success)
        {
            return result.StatusCode == 403
                ? StatusCode(403, new { message = result.Error })
                : BadRequest(new { message = result.Error });
        }

        return Ok(result);
    }

    [HttpGet("balance-sheet")]
    [RequirePermission("accounting.balance-sheet", PermissionOperation.View)]
    public async Task<IActionResult> GetBalanceSheet(
        [FromQuery] Guid? branchId,
        [FromQuery] string? fiscalYear,
        [FromQuery] DateOnly? asOfDate,
        [FromQuery] bool includeZero = false,
        CancellationToken ct = default)
    {
        var result = await _balanceSheetService.GetBalanceSheetAsync(
            new BalanceSheetFilterRequest(branchId, fiscalYear, asOfDate, includeZero), ct);

        if (!result.Success)
        {
            return result.StatusCode == 403
                ? StatusCode(403, new { message = result.Error })
                : BadRequest(new { message = result.Error });
        }

        return Ok(result);
    }

    [HttpGet("cash-flow")]
    public async Task<IActionResult> GetCashFlow(
        [FromQuery] Guid? branchId,
        [FromQuery] string? fiscalYear,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] bool includeZero = false,
        CancellationToken ct = default)
    {
        var result = await _accounting.GetCashFlowAsync(
            new CashFlowFilterRequest(branchId, fiscalYear, fromDate, toDate, includeZero), ct);

        if (!result.Success)
        {
            return result.StatusCode == 403
                ? StatusCode(403, new { message = result.Error })
                : BadRequest(new { message = result.Error });
        }

        return Ok(result);
    }
}
