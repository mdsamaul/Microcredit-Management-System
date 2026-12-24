using System.Security.Claims;
using GctlMms.Domain.Enums;
using GctlMms.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GctlMms.Web.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;

    public AccountController(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return User.IsInRole(AppRoles.Member)
                ? RedirectToAction("Index", "MemberPortalMvc")
                : RedirectToAction("Index", "Dashboard");
        }

        ViewBag.ReturnUrl = !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? returnUrl
            : null;
        return View();
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string username, string password, string? returnUrl = null)
    {
        var safeReturnUrl = !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? returnUrl
            : null;
        ViewBag.ReturnUrl = safeReturnUrl;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            ViewBag.Error = "Username and password are required.";
            return View();
        }

        var user = await _userManager.Users
            .FirstOrDefaultAsync(u => u.UserName == username.Trim() && u.IsActive);

        if (user is null || !await _userManager.CheckPasswordAsync(user, password))
        {
            ViewBag.Error = "Invalid username or password. Try admin / Mms@1234 or mem-dh-1001 / Member@123.";
            return View();
        }

        var roles = await _userManager.GetRolesAsync(user);
        var role = roles.FirstOrDefault() ?? AppRoles.Member;

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.UserName!),
            new("full_name", user.FullName),
            new(ClaimTypes.Role, role),
            new("tenant_id", user.TenantId.ToString())
        };
        if (user.BranchId.HasValue) claims.Add(new Claim("branch_id", user.BranchId.Value.ToString()));
        if (user.MemberId.HasValue) claims.Add(new Claim("member_id", user.MemberId.Value.ToString()));

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true });

        if (!string.IsNullOrWhiteSpace(safeReturnUrl))
            return LocalRedirect(safeReturnUrl);

        return role == AppRoles.Member
            ? RedirectToAction("Index", "MemberPortalMvc")
            : RedirectToAction("Index", "Dashboard");
    }

    [HttpGet]
    [Authorize]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        ViewData["Title"] = "Access Denied";
        ViewBag.HomeUrl = User.IsInRole(AppRoles.Member)
            ? Url.Action("Index", "MemberPortalMvc")
            : Url.Action("Index", "Dashboard");
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Login", "Account");
    }
}
