using GctlMms.Application.Common.Interfaces;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Entities;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BranchesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public BranchesController(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    [HttpGet]
    public async Task<ActionResult<List<BranchDto>>> GetAll()
    {
        var items = await _db.Branches
            .AsNoTracking()
            .OrderBy(b => b.BranchCode)
            .Select(b => new BranchDto(
                b.Id, b.BranchCode, b.ShortCode, b.NameEn, b.NameBn,
                b.Address, b.Phone, b.ManagerName, b.OpenedDate, b.IsActive))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<ActionResult<BranchDto>> Create([FromBody] CreateBranchRequest req)
    {
        var exists = await _db.Branches.AnyAsync(b => b.BranchCode == req.BranchCode);
        if (exists) return Conflict(new { message = $"Branch code '{req.BranchCode}' already exists." });

        var branch = new Branch
        {
            TenantId = _tenant.TenantId,
            BranchCode = req.BranchCode.Trim().ToUpperInvariant(),
            ShortCode = req.ShortCode.Trim().ToUpperInvariant(),
            NameEn = req.NameEn.Trim(),
            NameBn = string.IsNullOrWhiteSpace(req.NameBn) ? req.NameEn.Trim() : req.NameBn.Trim(),
            Address = req.Address.Trim(),
            Phone = req.Phone.Trim(),
            ManagerName = req.ManagerName.Trim(),
            OpenedDate = req.OpenedDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
            IsActive = true
        };

        _db.Branches.Add(branch);
        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = _tenant.TenantId,
            BranchId = branch.Id,
            Module = "Branch Management",
            Action = "Created Branch",
            RefId = branch.BranchCode,
            ActorName = _tenant.UserName ?? "system",
            ActorRole = _tenant.UserRole ?? AppRoles.Admin,
            Details = $"Created branch {branch.NameEn} ({branch.BranchCode})"
        });

        await _db.SaveChangesAsync();

        var dto = new BranchDto(
            branch.Id, branch.BranchCode, branch.ShortCode, branch.NameEn, branch.NameBn,
            branch.Address, branch.Phone, branch.ManagerName, branch.OpenedDate, branch.IsActive);

        return CreatedAtAction(nameof(GetAll), new { id = branch.Id }, dto);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Manager}")]
    public async Task<ActionResult<BranchDto>> Update(Guid id, [FromBody] UpdateBranchRequest req)
    {
        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == id);
        if (branch is null) return NotFound();

        branch.NameEn = req.NameEn.Trim();
        branch.NameBn = string.IsNullOrWhiteSpace(req.NameBn) ? req.NameEn.Trim() : req.NameBn.Trim();
        branch.Address = req.Address.Trim();
        branch.Phone = req.Phone.Trim();
        branch.ManagerName = req.ManagerName.Trim();
        branch.IsActive = req.IsActive;

        await _db.SaveChangesAsync();

        return Ok(new BranchDto(
            branch.Id, branch.BranchCode, branch.ShortCode, branch.NameEn, branch.NameBn,
            branch.Address, branch.Phone, branch.ManagerName, branch.OpenedDate, branch.IsActive));
    }
}
