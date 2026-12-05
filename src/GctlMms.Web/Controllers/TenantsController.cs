using GctlMms.Application.Common.Interfaces;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TenantsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;

    public TenantsController(AppDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    [HttpGet("current")]
    [AllowAnonymous]
    public async Task<IActionResult> GetCurrent()
    {
        var t = await _db.Tenants.AsNoTracking().FirstOrDefaultAsync(x => x.Id == _tenant.TenantId);
        if (t is null) return NotFound();

        return Ok(new
        {
            t.Id,
            t.Code,
            t.NameEn,
            t.NameBn,
            t.ShortName,
            t.MraLicenseNumber,
            t.Address,
            t.Phone,
            t.CurrencyCode,
            t.CurrencySymbol,
            t.FiscalYear,
            t.IsActive
        });
    }
}
