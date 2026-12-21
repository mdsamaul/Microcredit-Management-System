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
public class BalanceSheetController : Controller
{
    private readonly IBalanceSheetService _balanceSheetService;
    private readonly IPermissionService _permissions;

    public BalanceSheetController(IBalanceSheetService balanceSheetService, IPermissionService permissions)
    {
        _balanceSheetService = balanceSheetService;
        _permissions = permissions;
    }

    [HttpGet("/BalanceSheet")]
    [HttpGet("/BalanceSheet/Index")]
    [RequirePermission("accounting.balance-sheet", PermissionOperation.View)]
    public async Task<IActionResult> Index(
        Guid? branchId = null,
        string? fiscalYear = null,
        int? accountingMonth = null,
        DateOnly? asOfDate = null,
        bool comparePrev = false,
        DateOnly? compareAsOfDate = null,
        string? accountCode = null,
        string? accountName = null,
        AccountCategory? category = null,
        bool includeZero = false,
        string? search = null,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Balance Sheet";
        var result = await _balanceSheetService.GetModuleBalanceSheetAsync(
            new BalanceSheetQueryRequest(
                branchId, fiscalYear, accountingMonth, asOfDate,
                comparePrev, compareAsOfDate, accountCode, accountName, category, includeZero, search),
            ct);

        if (!result.Core.Success && result.Core.StatusCode == 403)
            return Forbid();

        var canDrilldownLedger = await _permissions.HasPermissionAsync("accounting.ledger", PermissionOperation.View, ct);

        var vm = new BalanceSheetStandaloneViewModel
        {
            BalanceSheet = result,
            CanDrilldownLedger = canDrilldownLedger
        };

        return View("~/Views/BalanceSheet/Index.cshtml", vm);
    }

    [HttpGet("/BalanceSheet/ExportCsv")]
    [RequirePermission("accounting.balance-sheet", PermissionOperation.View)]
    public async Task<IActionResult> ExportCsv(
        Guid? branchId = null,
        string? fiscalYear = null,
        int? accountingMonth = null,
        DateOnly? asOfDate = null,
        bool comparePrev = false,
        DateOnly? compareAsOfDate = null,
        string? accountCode = null,
        string? accountName = null,
        AccountCategory? category = null,
        bool includeZero = false,
        string? search = null,
        CancellationToken ct = default)
    {
        var result = await _balanceSheetService.GetModuleBalanceSheetExportAsync(
            new BalanceSheetQueryRequest(
                branchId, fiscalYear, accountingMonth, asOfDate,
                comparePrev, compareAsOfDate, accountCode, accountName, category, includeZero, search),
            ct);

        if (!result.Core.Success)
        {
            if (result.Core.StatusCode == 403) return Forbid();
            return BadRequest(new { message = result.Core.Error });
        }

        var bs = result.Core;
        var branchLabel = bs.SelectedBranchId.HasValue
            ? (bs.Branches.FirstOrDefault(b => b.Id == bs.SelectedBranchId.Value)?.NameEn ?? "Selected Branch")
            : (bs.IsBranchLocked ? (bs.Branches.FirstOrDefault()?.NameEn ?? "Assigned Branch") : "All Branches");

        var isSubFiltered = !string.IsNullOrWhiteSpace(result.AccountCode)
            || !string.IsNullOrWhiteSpace(result.AccountName)
            || result.SelectedCategory.HasValue
            || !string.IsNullOrWhiteSpace(result.Search);

        var scopeParts = new List<string>();
        if (result.SelectedCategory.HasValue) scopeParts.Add($"Category={result.SelectedCategory.Value}");
        if (!string.IsNullOrWhiteSpace(result.AccountCode)) scopeParts.Add($"AccountCode={result.AccountCode}");
        if (!string.IsNullOrWhiteSpace(result.AccountName)) scopeParts.Add($"AccountName={result.AccountName}");
        if (!string.IsNullOrWhiteSpace(result.Search)) scopeParts.Add($"Search={result.Search}");
        var scopeLabel = isSubFiltered ? $"Filtered ({string.Join("; ", scopeParts)})" : "Full Ledger";

        var sb = new StringBuilder();
        sb.AppendLine($"Organization,{CsvEscape(bs.OrgName)},Branch,{CsvEscape(branchLabel)},FiscalYear,{CsvEscape(bs.SelectedFiscalYear)},AsOfDate,{bs.AsOfDate?.ToString("yyyy-MM-dd") ?? "Cumulative"},Scope,{CsvEscape(scopeLabel)}");

        if (result.ComparePreviousYear && result.ComparativeTotals is not null)
        {
            var ctots = result.ComparativeTotals;
            sb.AppendLine($"Section,AccountCode,AccountName,Category,CurrentBalance,PreviousBalance ({ctots.CompareAsOfDate:yyyy-MM-dd}),Change,ChangePercent");
            AppendCompSection(sb, "Assets", result.ComparativeAssets);
            sb.AppendLine($"Assets Subtotal,,,Assets,{bs.TotalAssets:F2},{ctots.PrevTotalAssets:F2},{(bs.TotalAssets - ctots.PrevTotalAssets):F2},");
            AppendCompSection(sb, "Liabilities", result.ComparativeLiabilities);
            sb.AppendLine($"Liabilities Subtotal,,,Liabilities,{bs.TotalLiabilities:F2},{ctots.PrevTotalLiabilities:F2},{(bs.TotalLiabilities - ctots.PrevTotalLiabilities):F2},");
            AppendCompSection(sb, "Equity", result.ComparativeEquity);
            sb.AppendLine($"Equity,SURP,Current Year Net Surplus (Income - Expense),Equity,{bs.NetSurplus:F2},{ctots.PrevNetSurplus:F2},{(bs.NetSurplus - ctots.PrevNetSurplus):F2},");
            sb.AppendLine($"Equity Subtotal,,,Equity,{bs.TotalEquity:F2},{ctots.PrevTotalEquity:F2},{(bs.TotalEquity - ctots.PrevTotalEquity):F2},");
            sb.AppendLine($"TOTAL LIABILITIES & EQUITY,,,,{bs.TotalLiabilitiesAndEquity:F2},{ctots.PrevTotalLiabilitiesAndEquity:F2},{(bs.TotalLiabilitiesAndEquity - ctots.PrevTotalLiabilitiesAndEquity):F2},");
        }
        else
        {
            sb.AppendLine("Section,AccountCode,AccountName,Category,Balance");
            AppendSection(sb, "Assets", bs.Assets);
            sb.AppendLine($"Assets Subtotal,,,Assets,{bs.TotalAssets:F2}");
            AppendSection(sb, "Liabilities", bs.Liabilities);
            sb.AppendLine($"Liabilities Subtotal,,,Liabilities,{bs.TotalLiabilities:F2}");
            AppendSection(sb, "Equity", bs.Equity);
            sb.AppendLine($"Equity,SURP,Current Year Net Surplus (Income - Expense),Equity,{bs.NetSurplus:F2}");
            sb.AppendLine($"Equity Subtotal,,,Equity,{bs.TotalEquity:F2}");
            sb.AppendLine($"TOTAL LIABILITIES & EQUITY,,,,{bs.TotalLiabilitiesAndEquity:F2}");
        }

        var statusLabel = isSubFiltered
            ? (result.FullLedgerIsBalanced ? "Full Ledger Balanced (Filtered Export)" : "Full Ledger Out of Balance (Filtered Export)")
            : (result.FullLedgerIsBalanced ? "Balanced" : "Out of Balance");
        sb.AppendLine($"Balance Status,{CsvEscape(statusLabel)},Difference,,{result.FullLedgerImbalanceAmount:F2}");

        var fileName = $"balance-sheet-{DateTime.UtcNow:yyyyMMdd}.csv";
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv; charset=utf-8", fileName);
    }

    private static void AppendSection(StringBuilder sb, string section, IEnumerable<GctlMms.Application.DTOs.BalanceSheetAccountRowDto> rows)
    {
        foreach (var r in rows)
            sb.AppendLine($"{section},{CsvEscape(r.AccountCode)},{CsvEscape(r.NameEn)},{CsvEscape(r.Category)},{r.Balance:F2}");
    }

    private static void AppendCompSection(StringBuilder sb, string section, IEnumerable<BalanceSheetComparativeRowDto> rows)
    {
        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",",
                section,
                CsvEscape(r.AccountCode),
                CsvEscape(r.NameEn),
                CsvEscape(r.Category),
                r.CurrentBalance.ToString("F2"),
                r.PreviousBalance?.ToString("F2") ?? string.Empty,
                r.AbsoluteChange?.ToString("F2") ?? string.Empty,
                r.PercentageChange?.ToString("F2") ?? string.Empty));
        }
    }

    private static string CsvEscape(string? value)
    {
        var v = value ?? string.Empty;
        var trimmed = v.TrimStart(' ', '\t', '\r', '\n');
        if (trimmed.Length > 0 && (trimmed[0] == '=' || trimmed[0] == '+' || trimmed[0] == '-' || trimmed[0] == '@'))
            v = "'" + v;
        if (v.Contains(',') || v.Contains('"') || v.Contains('\n') || v.Contains('\r'))
            return $"\"{v.Replace("\"", "\"\"")}\"";
        return v;
    }
}
