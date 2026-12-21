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
public class TrialBalanceController : Controller
{
    private readonly ITrialBalanceService _trialBalanceService;
    private readonly IPermissionService _permissions;

    public TrialBalanceController(ITrialBalanceService trialBalanceService, IPermissionService permissions)
    {
        _trialBalanceService = trialBalanceService;
        _permissions = permissions;
    }

    [HttpGet("/TrialBalance")]
    [HttpGet("/TrialBalance/Index")]
    [RequirePermission("accounting.trial-balance", PermissionOperation.View)]
    public async Task<IActionResult> Index(
        Guid? branchId = null,
        string? fiscalYear = null,
        int? accountingMonth = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        string? accountCode = null,
        string? accountName = null,
        AccountCategory? category = null,
        bool includeZero = false,
        string? search = null,
        int page = 1,
        int pageSize = 100,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Trial Balance";
        var result = await _trialBalanceService.GetModuleTrialBalanceAsync(
            new TrialBalanceQueryRequest(
                branchId, fiscalYear, accountingMonth, fromDate, toDate,
                accountCode, accountName, category, includeZero, search, page, pageSize),
            ct);

        if (!result.Core.Success && result.Core.StatusCode == 403)
            return Forbid();

        var canDrilldownLedger = await _permissions.HasPermissionAsync("accounting.ledger", PermissionOperation.View, ct);

        var vm = new TrialBalanceStandaloneViewModel
        {
            TrialBalance = result,
            CanDrilldownLedger = canDrilldownLedger
        };

        return View("~/Views/TrialBalance/Index.cshtml", vm);
    }

    [HttpGet("/TrialBalance/ExportCsv")]
    [RequirePermission("accounting.trial-balance", PermissionOperation.View)]
    public async Task<IActionResult> ExportCsv(
        Guid? branchId = null,
        string? fiscalYear = null,
        int? accountingMonth = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        string? accountCode = null,
        string? accountName = null,
        AccountCategory? category = null,
        bool includeZero = false,
        string? search = null,
        CancellationToken ct = default)
    {
        var result = await _trialBalanceService.GetModuleTrialBalanceExportAsync(
            new TrialBalanceQueryRequest(
                branchId, fiscalYear, accountingMonth, fromDate, toDate,
                accountCode, accountName, category, includeZero, search, 1, 100),
            ct);

        if (!result.Core.Success)
        {
            if (result.Core.StatusCode == 403) return Forbid();
            return BadRequest(new { message = result.Core.Error });
        }

        var tb = result.Core;
        var branchLabel = tb.SelectedBranchId.HasValue
            ? (tb.Branches.FirstOrDefault(b => b.Id == tb.SelectedBranchId.Value)?.NameEn ?? "Selected Branch")
            : (tb.IsBranchLocked ? (tb.Branches.FirstOrDefault()?.NameEn ?? "Assigned Branch") : "All Branches");

        var sb = new StringBuilder();
        sb.AppendLine($"Organization,{CsvEscape(tb.OrgName)},Branch,{CsvEscape(branchLabel)},FiscalYear,{CsvEscape(tb.SelectedFiscalYear)},Period,{tb.FromDate?.ToString("yyyy-MM-dd") ?? "Start"} to {tb.ToDate?.ToString("yyyy-MM-dd") ?? "End"}");
        sb.AppendLine("AccountCode,AccountName,Category,OpeningDebit,OpeningCredit,PeriodDebit,PeriodCredit,ClosingDebit,ClosingCredit");

        foreach (var r in tb.Rows)
        {
            sb.AppendLine(string.Join(",",
                CsvEscape(r.AccountCode),
                CsvEscape(r.NameEn),
                CsvEscape(r.Category),
                r.OpeningDebit.ToString("F2"),
                r.OpeningCredit.ToString("F2"),
                r.PeriodDebit.ToString("F2"),
                r.PeriodCredit.ToString("F2"),
                r.ClosingDebit.ToString("F2"),
                r.ClosingCredit.ToString("F2")));
        }

        sb.AppendLine(string.Join(",",
            "TOTAL",
            CsvEscape(tb.IsBalanced ? "Balanced" : $"Imbalance: {tb.ImbalanceAmount:F2}"),
            string.Empty,
            tb.TotalOpeningDebit.ToString("F2"),
            tb.TotalOpeningCredit.ToString("F2"),
            tb.TotalPeriodDebit.ToString("F2"),
            tb.TotalPeriodCredit.ToString("F2"),
            tb.TotalClosingDebit.ToString("F2"),
            tb.TotalClosingCredit.ToString("F2")));

        var fileName = $"trial-balance-{DateTime.UtcNow:yyyyMMdd}.csv";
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
