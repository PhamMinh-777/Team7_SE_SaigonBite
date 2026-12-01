using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;

namespace SaigonBite.Controllers;

public class AccountController(SaigonBiteDbContext db) : Controller
{
    [HttpGet]
    public IActionResult Login(string? returnUrl, string lang = "EN") { ViewBag.ReturnUrl = returnUrl; ViewBag.Lang = lang; return View(); }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string? loginName, string? password, string? returnUrl, string lang = "EN")
    {
        ViewBag.ReturnUrl = returnUrl;
        ViewBag.Lang = lang;
        if (string.IsNullOrWhiteSpace(loginName) || string.IsNullOrEmpty(password) || loginName.Length > 100 || password.Length > 256)
        { ModelState.AddModelError("", "Invalid login or password."); return View(); }
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.LoginName == loginName && u.IsActive);
        // This is the UC3 demo password format. Coordinate with the account owner before merging.
        if (user == null || user.PasswordSalt.Length != 16 || user.PasswordHash.Length != 32 ||
            !CryptographicOperations.FixedTimeEquals(user.PasswordHash,
                Rfc2898DeriveBytes.Pbkdf2(password, user.PasswordSalt, 600000, HashAlgorithmName.SHA256, 32)))
        { ModelState.AddModelError("", "Invalid login or password."); return View(); }
        var identity = new ClaimsIdentity(new[] {
            new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new Claim(ClaimTypes.Name, user.DisplayName),
            new Claim(ClaimTypes.Role, user.UserRole)
        }, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl!);
        return user.UserRole switch {
            "ADMIN" => RedirectToAction("Shippers", "Admin", new { lang }),
            "SHIPPER" => RedirectToAction("Deliveries", "Shipper", new { lang }),
            "KITCHEN" => RedirectToAction("Dashboard", "Kitchen", new { lang }),
            _ => RedirectToAction("Home", "Customer", new { lang })
        };
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout(string lang = "EN")
    { await HttpContext.SignOutAsync(); return RedirectToAction(nameof(Login), new { lang }); }
}
