using System.Text;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs.AccountsFinance;
using GctlMms.Domain.Enums;
using GctlMms.Web.Filters;
using GctlMms.Web.Models.AccountsFinance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers.AccountsFinance;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.Cashier}")]
public class IncomeExpenseController : Controller
{
    private readonly IIncomeExpenseService _incomeExpenseService;
    private readonly IPermissionService _permissions;

    public IncomeExpenseController(IIncomeExpenseService incomeExpenseService, IPermissionService permissions)
    {
        _incomeExpenseService = incomeExpenseService;
        _permissions = permissions;
    }

    [HttpGet("/IncomeExpense")]
    [HttpGet("/IncomeExpense/Index")]
    [RequirePermission("accounting.income-expense", PermissionOperation.View)]
    public async Task<IActionResult> Index(
        Guid? branchId = null,
        string? fiscalYear = null,
        int? accountingMonth = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        string? entryType = null,
        Guid? categoryAccountId = null,
        string? search = null,
        bool includeZero = false,
        bool comparePrev = false,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Income & Expense";
        var result = await _incomeExpenseService.GetModuleIncomeExpenseAsync(
            new IncomeExpenseQueryRequest(
                branchId, fiscalYear, accountingMonth, fromDate, toDate,
                entryType, categoryAccountId, search, includeZero, comparePrev, page, pageSize),
            ct);

        if (!result.Core.Success && result.Core.StatusCode == 403)
            return Forbid();

        var canAdd = await _permissions.HasPermissionAsync("accounting.income-expense", PermissionOperation.Add, ct)
            && (User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Accountant) || User.IsInRole(AppRoles.Cashier));
        var canReverseVoucher = await _permissions.HasPermissionAsync("accounting.vouchers", PermissionOperation.Delete, ct)
            && (User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Accountant));
        var canDrilldownLedger = await _permissions.HasPermissionAsync("accounting.ledger", PermissionOperation.View, ct);

        var vm = new IncomeExpenseStandaloneViewModel
        {
            IncomeExpense = result,
            CanAdd = canAdd,
            CanReverseVoucher = canReverseVoucher,
            CanDrilldownLedger = canDrilldownLedger
        };

        return View("~/Views/IncomeExpense/Index.cshtml", vm);
    }

    [HttpPost("/IncomeExpense/RecordEntry")]
    [ValidateAntiForgeryToken]
    [RequirePermission("accounting.income-expense", PermissionOperation.Add)]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant},{AppRoles.Cashier}")]
    public async Task<IActionResult> RecordEntry(
        string entryType,
        Guid branchId,
        Guid categoryAccountId,
        string paymentSource,
        Guid? bankAccountId,
        decimal amount,
        string description,
        DateOnly? postingDate = null,
        string? referenceNo = null,
        bool saveAsDraft = false,
        CancellationToken ct = default)
    {
        var result = await _incomeExpenseService.RecordModuleEntryAsync(
            new RecordIncomeExpenseRequest(
                entryType, branchId, categoryAccountId, paymentSource, bankAccountId,
                amount, description, postingDate, referenceNo, saveAsDraft),
            ct);

        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index));
        }

        var isIncome = string.Equals(entryType, "Income", StringComparison.OrdinalIgnoreCase);
        TempData["Success"] = saveAsDraft
            ? $"{(isIncome ? "Income" : "Expense")} draft saved ({result.VoucherNo}: ৳ {result.TotalDebit:N2})."
            : $"{(isIncome ? "Income" : "Expense")} recorded ({result.VoucherNo}: ৳ {result.TotalDebit:N2}).";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("/IncomeExpense/ExportCsv")]
    [RequirePermission("accounting.income-expense", PermissionOperation.View)]
    public async Task<IActionResult> ExportCsv(
        Guid? branchId = null,
        string? fiscalYear = null,
        int? accountingMonth = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        string? entryType = null,
        Guid? categoryAccountId = null,
        string? search = null,
        bool includeZero = false,
        bool comparePrev = false,
        CancellationToken ct = default)
    {
        var result = await _incomeExpenseService.GetModuleIncomeExpenseExportAsync(
            new IncomeExpenseQueryRequest(
                branchId, fiscalYear, accountingMonth, fromDate, toDate,
                entryType, categoryAccountId, search, includeZero, comparePrev, 1, int.MaxValue),
            ct);

        if (!result.Core.Success)
        {
            if (result.Core.StatusCode == 403) return Forbid();
            return BadRequest(new { message = result.Core.Error });
        }

        var ie = result.Core;
        var branchLabel = ie.SelectedBranchId.HasValue
            ? (ie.Branches.FirstOrDefault(b => b.Id == ie.SelectedBranchId.Value)?.NameEn ?? "Selected Branch")
            : (ie.IsBranchLocked ? (ie.Branches.FirstOrDefault()?.NameEn ?? "Assigned Branch") : "All Branches");

        var sb = new StringBuilder();
        sb.AppendLine($"Organization,{CsvEscape(ie.OrgName)},Branch,{CsvEscape(branchLabel)},FiscalYear,{CsvEscape(result.SelectedFiscalYear)},FromDate,{ie.FromDate?.ToString("yyyy-MM-dd") ?? "All"},ToDate,{ie.ToDate?.ToString("yyyy-MM-dd") ?? "All"},ClosingJVsExcluded,True");
        sb.AppendLine("SummarySection,AccountCode,AccountName,Category,Amount,TransactionCount");
        foreach (var inc in result.IncomeBreakdown)
            sb.AppendLine($"Income,{CsvEscape(inc.AccountCode)},{CsvEscape(inc.NameEn)},Income,{inc.Amount:F2},{inc.TransactionCount}");
        sb.AppendLine($"Total Income,,,,{ie.TotalIncome:F2},");
        foreach (var exp in result.ExpenseBreakdown)
            sb.AppendLine($"Expense,{CsvEscape(exp.AccountCode)},{CsvEscape(exp.NameEn)},Expense,{exp.Amount:F2},{exp.TransactionCount}");
        sb.AppendLine($"Total Expense,,,,{ie.TotalExpense:F2},");
        sb.AppendLine($"Net Surplus / Deficit,,,,{ie.NetSurplus:F2},");
        sb.AppendLine();
        sb.AppendLine("VoucherNo,PostingDate,VoucherType,EntryType,Branch,CategoryAccounts,CounterAccounts,Description,ReferenceNo,TotalDebit,TotalCredit,NetAmount,Status,PostedBy");
        foreach (var tx in result.Register)
        {
            sb.AppendLine(string.Join(",",
                CsvEscape(tx.VoucherNo),
                tx.PostingDate.ToString("yyyy-MM-dd"),
                CsvEscape(tx.VoucherType),
                CsvEscape(tx.EntryType),
                CsvEscape(tx.BranchName),
                CsvEscape(tx.CategorySummary),
                CsvEscape(tx.SourceSummary),
                CsvEscape(tx.Description),
                CsvEscape(tx.ReferenceNo),
                tx.TotalDebit.ToString("F2"),
                tx.TotalCredit.ToString("F2"),
                tx.NetAmount.ToString("F2"),
                CsvEscape(tx.Status),
                CsvEscape(tx.PostedBy)));
        }

        var fileName = $"income-expense-{DateTime.UtcNow:yyyyMMdd}.csv";
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv; charset=utf-8", fileName);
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
