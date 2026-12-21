using System.Text;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Application.DTOs.AccountsFinance;
using GctlMms.Domain.Enums;
using GctlMms.Web.Filters;
using GctlMms.Web.Models.AccountsFinance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers.AccountsFinance;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.Cashier}")]
public class GeneralLedgerController : Controller
{
    private readonly IGeneralLedgerService _glService;
    private readonly IAccountingService _accounting;
    private readonly IPermissionService _permissions;

    public GeneralLedgerController(
        IGeneralLedgerService glService,
        IAccountingService accounting,
        IPermissionService permissions)
    {
        _glService = glService;
        _accounting = accounting;
        _permissions = permissions;
    }

    [HttpGet("/GeneralLedger")]
    [HttpGet("/GeneralLedger/Index")]
    [RequirePermission("accounting.ledger", PermissionOperation.View)]
    public async Task<IActionResult> Index(
        string? code = "1010",
        Guid? branchId = null,
        string? fiscalYear = null,
        int? accountingMonth = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        VoucherType? voucherType = null,
        string? voucherNo = null,
        string? referenceNo = null,
        string? search = null,
        string? accountSearch = null,
        int page = 1,
        int pageSize = 100,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "General Ledger";
        var result = await _glService.GetModuleLedgerAsync(
            new GeneralLedgerQueryRequest(
                code, branchId, fiscalYear, accountingMonth, fromDate, toDate,
                voucherType, voucherNo, referenceNo, search, accountSearch, page, pageSize),
            ct);

        if (!result.Core.Success && result.Core.StatusCode == 403)
            return Forbid();

        var canManageCoa = (User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Accountant))
            && await _permissions.HasPermissionAsync("accounting.ledger", PermissionOperation.Add, ct);
        var canDrilldown = (User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Manager) || User.IsInRole(AppRoles.Accountant))
            && await _permissions.HasPermissionAsync("accounting.vouchers", PermissionOperation.View, ct);

        var vm = new GeneralLedgerStandaloneViewModel
        {
            Ledger = result,
            CanManageCoa = canManageCoa,
            CanDrilldownVoucher = canDrilldown
        };

        return View("~/Views/GeneralLedger/Index.cshtml", vm);
    }

    [HttpGet("/GeneralLedger/VoucherDetails")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.View)]
    public async Task<IActionResult> VoucherDetails(Guid id, CancellationToken ct = default)
    {
        var voucher = await _glService.GetVoucherDrilldownAsync(id, ct);
        if (voucher is null)
            return NotFound(new { message = "Voucher not found or access denied." });

        return Json(voucher);
    }

    [HttpGet("/GeneralLedger/ExportCsv")]
    [RequirePermission("accounting.ledger", PermissionOperation.View)]
    public async Task<IActionResult> ExportCsv(
        string? code = "1010",
        Guid? branchId = null,
        string? fiscalYear = null,
        int? accountingMonth = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        VoucherType? voucherType = null,
        string? voucherNo = null,
        string? referenceNo = null,
        string? search = null,
        CancellationToken ct = default)
    {
        var result = await _glService.GetModuleLedgerAsync(
            new GeneralLedgerQueryRequest(
                code, branchId, fiscalYear, accountingMonth, fromDate, toDate,
                voucherType, voucherNo, referenceNo, search, null, 1, 200),
            ct);

        if (!result.Core.Success)
        {
            if (result.Core.StatusCode == 403) return Forbid();
            return BadRequest(new { message = result.Core.Error });
        }

        var core = result.Core;
        var acc = core.SelectedAccount;
        var sb = new StringBuilder();
        sb.AppendLine("Date,VoucherNo,VoucherType,ReferenceNo,Status,Branch,Narration,Debit,Credit,RunningBalance");
        sb.AppendLine($",,,,Opening Balance,,,,{core.OpeningBalance:F2}");

        foreach (var e in core.Entries)
        {
            sb.AppendLine(string.Join(",",
                e.Date.ToString("yyyy-MM-dd"),
                CsvEscape(e.VoucherNo),
                CsvEscape(e.VoucherType),
                CsvEscape(e.ReferenceNo ?? string.Empty),
                CsvEscape(e.Status),
                CsvEscape(e.BranchName),
                CsvEscape(e.Narration),
                e.Debit.ToString("F2"),
                e.Credit.ToString("F2"),
                e.RunningBalance.ToString("F2")));
        }

        sb.AppendLine($",,,,Closing Balance,,,{core.TotalDebit:F2},{core.TotalCredit:F2},{core.ClosingBalance:F2}");

        var fileName = $"general-ledger-{acc?.AccountCode ?? "all"}-{DateTime.UtcNow:yyyyMMdd}.csv";
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv; charset=utf-8", fileName);
    }

    [HttpPost("/GeneralLedger/CreateAccount")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    [RequirePermission("accounting.ledger", PermissionOperation.Add)]
    public async Task<IActionResult> CreateAccount(
        string accountCode,
        string nameEn,
        string? nameBn,
        AccountCategory category,
        CancellationToken ct = default)
    {
        var result = await _accounting.CreateCoaAccountAsync(
            new CreateCoaRequest(accountCode, nameEn, string.IsNullOrWhiteSpace(nameBn) ? nameEn : nameBn, category),
            ct);

        if (!result.Success)
        {
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index), new { code = result.AccountCode ?? accountCode });
        }

        TempData["Success"] = $"Ledger account {result.AccountCode} ({result.NameEn}) created.";
        return RedirectToAction(nameof(Index), new { code = result.AccountCode });
    }

    private static string CsvEscape(string? value)
    {
        var v = value ?? string.Empty;
        if (v.Length > 0 && (v[0] == '=' || v[0] == '+' || v[0] == '-' || v[0] == '@'))
            v = "'" + v;
        if (v.Contains(',') || v.Contains('"') || v.Contains('\n') || v.Contains('\r'))
            return $"\"{v.Replace("\"", "\"\"")}\"";
        return v;
    }
}
