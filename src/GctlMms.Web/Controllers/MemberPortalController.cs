using System.Security.Claims;
using GctlMms.Application.DTOs;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

[ApiController]
[Route("api/member-portal")]
[Authorize(Roles = AppRoles.Member)]
public class MemberPortalController : ControllerBase
{
    private readonly AppDbContext _db;

    public MemberPortalController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("me")]
    public async Task<ActionResult<MemberDetailDto>> GetMyProfile()
    {
        var memberIdClaim = User.FindFirstValue("member_id");
        if (!Guid.TryParse(memberIdClaim, out var memberId))
            return Unauthorized(new { message = "Member identity claim missing." });

        var m = await _db.Members.AsNoTracking()
            .Include(x => x.Branch)
            .Include(x => x.Nominee)
            .FirstOrDefaultAsync(x => x.Id == memberId);

        if (m is null) return NotFound();

        return Ok(new MemberDetailDto(
            m.Id,
            m.MemberCode,
            m.BranchId,
            m.Branch?.BranchCode ?? "",
            m.Branch?.NameEn ?? "",
            m.FullName,
            m.FullNameBn,
            m.FatherOrSpouseName,
            m.DateOfBirth,
            m.Gender,
            m.Occupation,
            m.MonthlyIncome,
            m.Phone,
            m.Email,
            m.PresentAddress,
            m.PermanentAddress,
            m.NidNumber,
            m.NidVerified,
            m.NidDocName,
            m.PhotoBase64,
            m.RegistrationDate,
            m.VerificationStatus.ToString(),
            m.VerificationRemarks,
            m.Status.ToString(),
            m.PortalUsername,
            m.Nominee is null
                ? null
                : new NomineeDto(
                    m.Nominee.FullName,
                    m.Nominee.Relation,
                    m.Nominee.NidNumber,
                    m.Nominee.Phone,
                    m.Nominee.SharePercent,
                    m.Nominee.Address)
        ));
    }
}
