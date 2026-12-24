using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Web.Filters;
using GctlMms.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class SavingsMvcController : Controller
{
    private readonly ISavingsService _savingsService;

    public SavingsMvcController(ISavingsService savingsService)
    {
        _savingsService = savingsService;
    }

    [HttpGet]
    [RequirePermission("savings.accounts", PermissionOperation.View)]
    public async Task<IActionResult> Index(string? tab = "accounts", Guid? accountId = null, string? search = null, CancellationToken ct = default)
    {
        ViewData["Title"] = "Savings Management";
        var dto = await _savingsService.GetWorkspaceAsync(tab, accountId, search, ct);
        var vm = SavingsWorkspaceViewModel.FromDto(dto, search);
        return View("~/Views/Savings/Index.cshtml", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("savings.accounts", PermissionOperation.Add)]
    public async Task<IActionResult> OpenAccount(
        Guid memberId,
        SavingsAccountType accountType,
        string collectionFrequency = "Weekly",
        decimal initialDeposit = 0m,
        DateOnly? openedDate = null,
        string paymentMethod = "Cash",
        CancellationToken ct = default)
    {
        var result = await _savingsService.OpenAccountAsync(
            new OpenSavingsAccountRequest(memberId, accountType, initialDeposit, paymentMethod),
            collectionFrequency,
            openedDate,
            ct);

        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.ErrorMessage ?? "Unable to open savings account.";
        }
        else
        {
            TempData["Success"] = $"Savings account {result.AccountNo} opened.";
        }
        return RedirectToAction(nameof(Index), new { tab = "accounts" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("savings.deposit", PermissionOperation.Add)]
    public async Task<IActionResult> Deposit(
        Guid savingsAccountId,
        decimal amount,
        string paymentMethod = "Cash",
        DateOnly? depositDate = null,
        string? collector = null,
        string? remarks = null,
        CancellationToken ct = default)
    {
        var result = await _savingsService.DepositAsync(
            new SavingsDepositRequest(savingsAccountId, amount, paymentMethod, depositDate, remarks),
            collector,
            ct);

        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.ErrorMessage ?? "Unable to post savings deposit.";
            return RedirectToAction(nameof(Index), new { tab = "deposit" });
        }

        TempData["Success"] = $"Savings deposit {result.RefNo} (৳ {result.Amount:N2}) posted to Liability 2010!";
        return RedirectToAction(nameof(Index), new { tab = "deposit", accountId = result.AccountId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("savings.periodic", PermissionOperation.Add)]
    public async Task<IActionResult> PostBatchPeriodicDeposit(
        DateOnly depositDate,
        Guid[] selectedAccountIds,
        Guid[] accountIds,
        decimal[] amounts,
        CancellationToken ct = default)
    {
        var selectedSet = (selectedAccountIds ?? Array.Empty<Guid>()).ToHashSet();
        var items = new List<BatchPeriodicDepositItem>();
        if (accountIds is not null && amounts is not null)
        {
            for (int i = 0; i < accountIds.Length && i < amounts.Length; i++)
            {
                if (selectedSet.Contains(accountIds[i]) && amounts[i] > 0m)
                    items.Add(new BatchPeriodicDepositItem(accountIds[i], amounts[i]));
            }
        }

        var result = await _savingsService.PostBatchPeriodicDepositAsync(
            new BatchPeriodicDepositRequest(depositDate, items),
            ct);

        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.ErrorMessage ?? "Unable to post periodic deposits.";
        }
        else
        {
            TempData["Success"] = $"Posted {result.AccountsCredited} periodic savings deposits totaling ৳ {result.Amount:N2}!";
        }
        return RedirectToAction(nameof(Index), new { tab = "periodic" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("savings.withdraw", PermissionOperation.Add)]
    public async Task<IActionResult> RequestWithdrawal(Guid savingsAccountId, decimal amount, string reason, CancellationToken ct = default)
    {
        var result = await _savingsService.RequestWithdrawalAsync(
            new RequestWithdrawalDto(savingsAccountId, amount, reason),
            ct);

        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.ErrorMessage ?? "Unable to submit withdrawal request.";
        }
        else
        {
            TempData["Success"] = $"Withdrawal {result.RequestCode} submitted for Manager approval.";
        }
        return RedirectToAction(nameof(Index), new { tab = "withdraw" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("savings.withdraw", PermissionOperation.Edit)]
    public async Task<IActionResult> ApproveWithdrawal(Guid id, bool approve, string? remarks = null, CancellationToken ct = default)
    {
        var result = await _savingsService.ReviewWithdrawalAsync(id, new ReviewWithdrawalDto(approve, remarks), ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 403 && result.ErrorMessage?.Contains("another branch", StringComparison.OrdinalIgnoreCase) == true)
                return Forbid();
            TempData["Error"] = result.ErrorMessage ?? "Unable to review withdrawal request.";
        }
        else
        {
            TempData["Success"] = $"Withdrawal {result.RequestCode} {result.Status}.";
        }
        return RedirectToAction(nameof(Index), new { tab = "withdraw" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    [RequirePermission("savings.withdraw", PermissionOperation.Add)]
    public async Task<IActionResult> DisburseWithdrawal(Guid id, string paymentMethod = "Cash", CancellationToken ct = default)
    {
        var result = await _savingsService.DisburseWithdrawalAsync(id, paymentMethod, ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.ErrorMessage ?? "Cannot disburse withdrawal.";
        }
        else
        {
            TempData["Success"] = $"Withdrawal paid! Receipt {result.RefNo} (৳ {result.Amount:N2}).";
        }
        return RedirectToAction(nameof(Index), new { tab = "withdraw" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    [RequirePermission("savings.interest", PermissionOperation.Add)]
    public async Task<IActionResult> PostBatchInterest(decimal ratePercent, int periodMonths, decimal minBalance, DateOnly? postingDate = null, CancellationToken ct = default)
    {
        var result = await _savingsService.PostBatchInterestAsync(
            new PostSavingsInterestRequest(ratePercent, periodMonths, minBalance),
            postingDate,
            ct);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Unable to post batch interest.";
        }
        else
        {
            TempData["Success"] = $"Credited ৳ {result.Amount:N2} across {result.AccountsCredited} accounts ({result.RefNo})!";
        }
        return RedirectToAction(nameof(Index), new { tab = "interest" });
    }

    [HttpGet]
    [RequirePermission("savings.statement", PermissionOperation.View)]
    public async Task<IActionResult> Statement(Guid id, CancellationToken ct = default)
    {
        var dto = await _savingsService.GetStatementAsync(id, ct);
        if (dto is null) return NotFound();

        ViewData["Title"] = $"Passbook Statement — {dto.AccountNo}";
        return View("~/Views/Savings/Statement.cshtml", new SavingsStatementViewModel { Statement = dto });
    }

    [HttpGet]
    [RequirePermission("savings.deposit", PermissionOperation.View)]
    public async Task<IActionResult> DepositReceipt(Guid id, CancellationToken ct = default)
    {
        var dto = await _savingsService.GetDepositReceiptAsync(id, ct);
        if (dto is null) return NotFound();

        ViewData["Title"] = $"Savings Deposit Receipt — {dto.RefNo}";
        return View("~/Views/Savings/DepositReceipt.cshtml", new SavingsDepositReceiptViewModel { Receipt = dto });
    }
}
