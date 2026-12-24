using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.Common.Interfaces.AccountsFinance;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Web.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class SavingsController : ControllerBase
{
    private readonly ISavingsService _savingsService;

    public SavingsController(ISavingsService savingsService)
    {
        _savingsService = savingsService;
    }

    [HttpGet("accounts")]
    [RequirePermission("savings.accounts", PermissionOperation.View)]
    public async Task<IActionResult> GetAccounts([FromQuery] Guid? branchId, [FromQuery] Guid? memberId, [FromQuery] string? search = null, CancellationToken ct = default)
    {
        var result = await _savingsService.GetAccountsAsync(branchId, memberId, search, ct);
        return Ok(result);
    }

    [HttpPost("accounts")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer}")]
    [RequirePermission("savings.accounts", PermissionOperation.Add)]
    public async Task<IActionResult> OpenAccount([FromBody] OpenSavingsAccountRequest req, CancellationToken ct = default)
    {
        var result = await _savingsService.OpenAccountAsync(req, ct: ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        return Ok(result);
    }

    [HttpPost("deposit")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("savings.deposit", PermissionOperation.Add)]
    public async Task<IActionResult> Deposit([FromBody] SavingsDepositRequest req, CancellationToken ct = default)
    {
        var result = await _savingsService.DepositAsync(req, ct: ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        return Ok(result);
    }

    [HttpPost("withdrawals")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    [RequirePermission("savings.withdraw", PermissionOperation.Add)]
    public async Task<IActionResult> RequestWithdrawal([FromBody] RequestWithdrawalDto req, CancellationToken ct = default)
    {
        var result = await _savingsService.RequestWithdrawalAsync(req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        return Ok(result);
    }

    [HttpPost("withdrawals/{id:guid}/review")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    [RequirePermission("savings.withdraw", PermissionOperation.Edit)]
    public async Task<IActionResult> ReviewWithdrawal(Guid id, [FromBody] ReviewWithdrawalDto req, CancellationToken ct = default)
    {
        var result = await _savingsService.ReviewWithdrawalAsync(id, req, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        return Ok(result);
    }

    [HttpPost("withdrawals/{id:guid}/disburse")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier}")]
    [RequirePermission("savings.withdraw", PermissionOperation.Add)]
    public async Task<IActionResult> DisburseWithdrawal(Guid id, [FromQuery] string paymentMethod = "Cash", CancellationToken ct = default)
    {
        var result = await _savingsService.DisburseWithdrawalAsync(id, paymentMethod, ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        return Ok(result);
    }

    [HttpPost("interest-run")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    [RequirePermission("savings.interest", PermissionOperation.Add)]
    public async Task<IActionResult> PostBatchInterest([FromBody] PostSavingsInterestRequest req, CancellationToken ct = default)
    {
        var result = await _savingsService.PostBatchInterestAsync(req, ct: ct);
        if (!result.Succeeded)
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        return Ok(result);
    }

    [HttpGet("accounts/{id:guid}/statement")]
    [RequirePermission("savings.statement", PermissionOperation.View)]
    public async Task<IActionResult> GetStatement(Guid id, CancellationToken ct = default)
    {
        var dto = await _savingsService.GetStatementAsync(id, ct);
        if (dto is null) return NotFound();
        return Ok(dto);
    }
}
