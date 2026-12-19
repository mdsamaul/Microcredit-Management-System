using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using GctlMms.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
public class CollectionsController : ControllerBase
{
    private readonly ICollectionService _collectionService;

    public CollectionsController(AppDbContext db, ITenantContext tenant, ICollectionService? collectionService = null)
    {
        _collectionService = collectionService ?? new CollectionService(db, tenant);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? loanId,
        [FromQuery] string? search = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        [FromQuery] string? paymentMethod = null,
        [FromQuery] CollectionStatus? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        try
        {
            var result = await _collectionService.GetCollectionsAsync(
                new CollectionFilterRequest(search, fromDate, toDate, branchId, null, paymentMethod, status, loanId, page, pageSize),
                ct);
            return Ok(new { totalCount = result.TotalCount, page = result.Page, pageSize = result.PageSize, totalPages = result.TotalPages, items = result.Items });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("active-loans")]
    public async Task<IActionResult> SearchActiveLoans([FromQuery] string? search = null, [FromQuery] Guid? branchId = null, CancellationToken ct = default)
    {
        var items = await _collectionService.SearchActiveLoansAsync(search, branchId, ct);
        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetReceipt(Guid id, CancellationToken ct = default)
    {
        var dto = await _collectionService.GetReceiptAsync(id, ct);
        if (dto is null) return NotFound();
        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.LoanOfficer},{AppRoles.Cashier}")]
    public async Task<IActionResult> RecordCollection([FromBody] RecordCollectionRequest req, CancellationToken ct = default)
    {
        var result = await _collectionService.CollectAsync(req, ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        }

        return Ok(new
        {
            id = result.CollectionId,
            receiptNo = result.ReceiptNo,
            loanCode = result.LoanCode,
            loanStatus = result.LoanStatus,
            principalPaid = result.PrincipalPaid,
            interestPaid = result.InterestPaid,
            penaltyPaid = result.PenaltyPaid,
            totalPaid = result.TotalPaid,
            remainingLoanBalance = result.RemainingLoanBalance,
            paymentType = result.PaymentType,
            cashierVerified = result.CashierVerified,
            voucherNo = result.VoucherNo
        });
    }

    [HttpPost("{id:guid}/verify-cash")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Cashier},{AppRoles.Accountant}")]
    public async Task<IActionResult> VerifyCash(Guid id, CancellationToken ct = default)
    {
        var result = await _collectionService.VerifyCashAsync(id, ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        }

        return Ok(new { id = result.CollectionId, receiptNo = result.ReceiptNo, cashierVerified = result.CashierVerified, verifiedBy = result.VerifiedBy });
    }

    [HttpPost("{id:guid}/reverse")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager},{AppRoles.Accountant}")]
    public async Task<IActionResult> Reverse(Guid id, [FromBody] ReverseCollectionRequest req, CancellationToken ct = default)
    {
        var result = await _collectionService.ReverseAsync(id, req, ct);
        if (!result.Succeeded)
        {
            if (result.StatusCode == 403) return Forbid();
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        }

        return Ok(new { id = result.CollectionId, receiptNo = result.ReceiptNo, status = result.Status, reversalReason = result.ReversalReason, reversingVoucherNo = result.ReversingVoucherNo });
    }

    [HttpGet("par-report")]
    public async Task<IActionResult> GetParReport([FromQuery] Guid? branchId, CancellationToken ct = default)
    {
        var result = await _collectionService.GetParReportAsync(branchId, ct);
        return Ok(result);
    }
}
