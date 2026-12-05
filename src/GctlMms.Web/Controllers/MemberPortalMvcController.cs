using System.Security.Claims;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[Authorize(Roles = AppRoles.Member)]
public class MemberPortalMvcController : Controller
{
    private readonly AppDbContext _db;

    public MemberPortalMvcController(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        ViewData["Title"] = "My Member Portal";
        var memberIdClaim = User.FindFirstValue("member_id");
        if (!Guid.TryParse(memberIdClaim, out var memberId))
            return RedirectToAction("Login", "Account");

        var member = await _db.Members.AsNoTracking()
            .Include(m => m.Branch)
            .Include(m => m.Nominee)
            .FirstOrDefaultAsync(m => m.Id == memberId);

        if (member is null) return NotFound();

        ViewBag.Loans = await _db.Loans.AsNoTracking()
            .Include(l => l.LoanProduct)
            .Include(l => l.ScheduleItems)
            .Where(l => l.MemberId == memberId)
            .OrderByDescending(l => l.CreatedAtUtc)
            .ToListAsync();

        return View("~/Views/MemberPortal/Index.cshtml", member);
    }
}
