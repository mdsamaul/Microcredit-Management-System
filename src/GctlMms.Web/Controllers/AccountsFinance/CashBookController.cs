using System.Text;
using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs.AccountsFinance;
using GctlMms.Domain.Enums;
using GctlMms.Web.Filters;
using GctlMms.Web.Models.AccountsFinance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers.AccountsFinance;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.Cashier}")]
public class CashBookController : Controller
{
    private readonly ICashBookService _cashBookService;
    private readonly IPermissionService _permissions;

    public CashBookController(ICashBookService cashBookService, IPermissionService permissions)
    {
        _cashBookService = cashBookService;
        _permissions = permissions;
    }

    [HttpGet("/CashBook")]
    [HttpGet("/CashBook/Index")]
    [RequirePermission("accounting.cashbook", PermissionOperation.View)]
    public async Task<IActionResult> Index(
        string? code = null,
        string? scope = "CASH",
        Guid? branchId = null,
        string? fiscalYear = null,
        int? accountingMonth = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CashBookDirectionFilter direction = CashBookDirectionFilter.All,
        VoucherType? voucherType = null,
        string? voucherNo = null,
        string? referenceNo = null,
        string? search = null,
        int page = 1,
        int pageSize = 100,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Cash Book";
        var result = await _cashBookService.GetModuleCashBookAsync(
            new CashBookQueryRequest(
                code, scope, branchId, fiscalYear, accountingMonth, fromDate, toDate,
                direction, voucherType, voucherNo, referenceNo, search, page, pageSize),
            ct);

        if (!result.Success && result.StatusCode == 403)
            return Forbid();

        var canDrilldown = (User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Manager) || User.IsInRole(AppRoles.Accountant))
            && await _permissions.HasPermissionAsync("accounting.vouchers", PermissionOperation.View, ct);

        var vm = new CashBookStandaloneViewModel
        {
            CashBook = result,
            CanDrilldownVoucher = canDrilldown
        };

        return View("~/Views/CashBook/Index.cshtml", vm);
    }

    [HttpGet("/CashBook/VoucherDetails")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.View)]
    public async Task<IActionResult> VoucherDetails(Guid id, CancellationToken ct = default)
    {
        var voucher = await _cashBookService.GetVoucherDrilldownAsync(id, ct);
        if (voucher is null)
            return NotFound(new { message = "Voucher not found or access denied." });

        return Json(voucher);
    }

    [HttpGet("/CashBook/ExportCsv")]
    [RequirePermission("accounting.cashbook", PermissionOperation.View)]
    public async Task<IActionResult> ExportCsv(
        string? code = null,
        string? scope = "CASH",
        Guid? branchId = null,
        string? fiscalYear = null,
        int? accountingMonth = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CashBookDirectionFilter direction = CashBookDirectionFilter.All,
        VoucherType? voucherType = null,
        string? voucherNo = null,
        string? referenceNo = null,
        string? search = null,
        CancellationToken ct = default)
    {
        var result = await _cashBookService.GetModuleCashBookExportAsync(
            new CashBookQueryRequest(
                code, scope, branchId, fiscalYear, accountingMonth, fromDate, toDate,
                direction, voucherType, voucherNo, referenceNo, search, 1, 100),
            ct);

        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            return BadRequest(new { message = result.Error });
        }

        var sum = result.SelectedSummary;
        var sb = new StringBuilder();
        sb.AppendLine("Date,VoucherNo,VoucherType,ReferenceNo,Status,Branch,AccountCode,AccountName,AccountKind,Narration,Receipt,Payment,RunningBalance");
        sb.AppendLine($",,,,,,,,,Opening Balance,,,{sum.OpeningBalance:F2}");

        foreach (var e in result.Entries)
        {
            sb.AppendLine(string.Join(",",
                e.Date.ToString("yyyy-MM-dd"),
                CsvEscape(e.VoucherNo),
                CsvEscape(e.VoucherType),
                CsvEscape(e.ReferenceNo ?? string.Empty),
                CsvEscape(e.Status),
                CsvEscape(e.BranchName),
                CsvEscape(e.AccountCode),
                CsvEscape(e.AccountName),
                CsvEscape(e.AccountKind.ToString()),
                CsvEscape(e.Narration),
                e.Receipt.ToString("F2"),
                e.Payment.ToString("F2"),
                e.RunningBalance.ToString("F2")));
        }

        sb.AppendLine($",,,,,,,,,Closing Balance,{sum.TotalReceipts:F2},{sum.TotalPayments:F2},{sum.ClosingBalance:F2}");

        var slug = result.SelectedAccount?.AccountCode ?? result.SelectedScope.ToLowerInvariant();
        var fileName = $"cash-book-{slug}-{DateTime.UtcNow:yyyyMMdd}.csv";
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv; charset=utf-8", fileName);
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
