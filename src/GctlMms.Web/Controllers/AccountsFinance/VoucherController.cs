using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Web.Filters;
using GctlMms.Web.Models.AccountsFinance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers.AccountsFinance;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
public class VoucherController : Controller
{
    private readonly IVoucherService _voucherService;
    private readonly ITenantContext _tenant;
    private readonly IPermissionService _permissions;

    public VoucherController(IVoucherService voucherService, ITenantContext tenant, IPermissionService permissions)
    {
        _voucherService = voucherService;
        _tenant = tenant;
        _permissions = permissions;
    }

    [HttpGet("/Voucher")]
    [HttpGet("/Voucher/Index")]
    [RequirePermission("accounting.vouchers", PermissionOperation.View)]
    public async Task<IActionResult> Index(
        Guid? branchId = null,
        VoucherType? voucherType = null,
        VoucherStatus? status = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        string? search = null,
        int page = 1,
        int pageSize = 100,
        CancellationToken ct = default)
    {
        ViewData["Title"] = "Voucher Management";
        var register = await _voucherService.GetVouchersAsync(
            new VoucherFilterRequest(branchId, voucherType, status, fromDate, toDate, search, page, pageSize), ct);

        if (!register.Success && register.StatusCode == 403)
            return Forbid();

        var hasMutationRole = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Accountant);
        var canAdd = hasMutationRole && await _permissions.HasPermissionAsync("accounting.vouchers", PermissionOperation.Add, ct);
        var canEdit = hasMutationRole && await _permissions.HasPermissionAsync("accounting.vouchers", PermissionOperation.Edit, ct);

        var vm = new VoucherPageViewModel
        {
            List = new VoucherListViewModel
            {
                Register = register,
                Filter = new VoucherFilterViewModel
                {
                    BranchId = register.SelectedBranchId,
                    VoucherType = voucherType,
                    Status = status,
                    FromDate = fromDate,
                    ToDate = toDate,
                    Search = search,
                    Page = register.Page,
                    PageSize = register.PageSize
                },
                CanCreateDraft = canAdd,
                CanEditDraft = canEdit,
                CanPost = canAdd || canEdit,
                CanReverse = canEdit,
                CurrentActor = _tenant.UserName ?? string.Empty
            },
            Form = new VoucherFormViewModel
            {
                Accounts = register.Accounts,
                Branches = register.Branches,
                SelectedBranchId = register.SelectedBranchId
            },
            Details = new VoucherDetailsViewModel
            {
                OrgName = register.OrgName
            }
        };

        return View("~/Views/Voucher/Index.cshtml", vm);
    }

    [HttpGet]
    [RequirePermission("accounting.vouchers", PermissionOperation.View)]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct = default)
    {
        var item = await _voucherService.GetVoucherByIdAsync(id, ct);
        if (item is null)
            return NotFound(new { message = "Voucher not found or access denied." });

        return Json(item);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    public async Task<IActionResult> SaveDraft(
        Guid? draftId,
        Guid branchId,
        VoucherType voucherType,
        DateOnly? postingDate,
        string narration,
        string? referenceNo,
        List<Guid> accountIds,
        List<decimal> debits,
        List<decimal> credits,
        List<string?>? memos,
        CancellationToken ct = default)
    {
        var isUpdate = draftId.HasValue && draftId.Value != Guid.Empty;
        var requiredOp = isUpdate ? PermissionOperation.Edit : PermissionOperation.Add;
        if (!await _permissions.HasPermissionAsync("accounting.vouchers", requiredOp, ct))
            return Forbid();

        var lines = BuildLines(accountIds, debits, credits, memos);
        var req = new CreateVoucherRequest(branchId, voucherType, postingDate, narration, referenceNo, lines);
        var result = isUpdate
            ? await _voucherService.UpdateDraftVoucherAsync(draftId!.Value, req, ct)
            : await _voucherService.SaveDraftVoucherAsync(req, ct);

        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = $"Draft voucher {result.VoucherNo} saved (৳ {result.TotalDebit:N2}).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.Add)]
    public async Task<IActionResult> Post(
        Guid branchId,
        VoucherType voucherType,
        DateOnly? postingDate,
        string narration,
        string? referenceNo,
        List<Guid> accountIds,
        List<decimal> debits,
        List<decimal> credits,
        List<string?>? memos,
        CancellationToken ct = default)
    {
        var lines = BuildLines(accountIds, debits, credits, memos);
        var result = await _voucherService.PostVoucherAsync(
            new CreateVoucherRequest(branchId, voucherType, postingDate, narration, referenceNo, lines), ct);

        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = $"Voucher {result.VoucherNo} posted successfully (৳ {result.TotalDebit:N2})!";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.Edit)]
    public async Task<IActionResult> PostDraft(Guid id, CancellationToken ct = default)
    {
        var result = await _voucherService.PostDraftVoucherAsync(id, ct);
        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = $"Draft voucher posted as {result.VoucherNo} (৳ {result.TotalDebit:N2})!";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.Add)]
    public async Task<IActionResult> PostSimple(
        Guid branchId,
        VoucherType voucherType,
        Guid debitAccountId,
        Guid creditAccountId,
        decimal amount,
        string narration,
        CancellationToken ct = default)
    {
        if (debitAccountId == creditAccountId)
        {
            TempData["Error"] = "Select distinct Debit & Credit accounts.";
            return RedirectToAction(nameof(Index));
        }

        var lines = new List<VoucherLineInput>
        {
            new(debitAccountId, amount, 0m, narration),
            new(creditAccountId, 0m, amount, narration)
        };

        var result = await _voucherService.PostVoucherAsync(
            new CreateVoucherRequest(branchId, voucherType, null, narration, null, lines), ct);

        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = $"Voucher {result.VoucherNo} posted (৳ {result.TotalDebit:N2}).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Accountant}")]
    [RequirePermission("accounting.vouchers", PermissionOperation.Edit)]
    public async Task<IActionResult> Reverse(Guid id, string reason, CancellationToken ct = default)
    {
        var result = await _voucherService.ReverseVoucherAsync(id, new ReverseVoucherRequest(reason), ct);
        if (!result.Success)
        {
            if (result.StatusCode == 403) return Forbid();
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = $"Voucher {result.VoucherNo} reversed via {result.ReversingVoucherNo}.";
        return RedirectToAction(nameof(Index));
    }

    private static List<VoucherLineInput> BuildLines(
        List<Guid>? accountIds,
        List<decimal>? debits,
        List<decimal>? credits,
        List<string?>? memos)
    {
        var lines = new List<VoucherLineInput>();
        if (accountIds is null)
            return lines;

        for (var i = 0; i < accountIds.Count; i++)
        {
            var dr = debits is not null && i < debits.Count ? debits[i] : 0m;
            var cr = credits is not null && i < credits.Count ? credits[i] : 0m;
            var memo = memos is not null && i < memos.Count ? memos[i] : null;
            lines.Add(new VoucherLineInput(accountIds[i], dr, cr, memo));
        }

        return lines;
    }
}
