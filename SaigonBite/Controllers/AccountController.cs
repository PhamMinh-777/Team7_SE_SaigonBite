using Microsoft.AspNetCore.Mvc;
using SaigonBite.Models;
using SaigonBite.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using System.Security.Cryptography;

namespace SaigonBite.Controllers;

public class AccountController(SaigonBiteDbContext db) : Controller
{
    public IActionResult Login(string lang = "EN", string mode = "login")
    {
        ViewBag.Lang = lang;
        ViewBag.Mode = mode;
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [HttpPost, ValidateAntiForgeryToken, ActionName("Login")]
    public async Task<IActionResult> LoginPost(string loginName, string password, string? returnUrl, string lang = "EN")
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.IsActive && u.LoginName == loginName);
        if (user is null || string.IsNullOrEmpty(password) || user.PasswordHash.Length != 32 ||
            !CryptographicOperations.FixedTimeEquals(user.PasswordHash,
                Rfc2898DeriveBytes.Pbkdf2(password, user.PasswordSalt, 600000, HashAlgorithmName.SHA256, 32)))
        {
            ModelState.AddModelError("", "Check your login name and password.");
            ViewBag.Lang = lang;
            return View("Login");
        }
        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new Claim(ClaimTypes.Name, user.DisplayName),
            new Claim(ClaimTypes.Role, user.UserRole)
        }, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
        if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl!);
        return user.UserRole switch
        {
            "ADMIN" => RedirectToAction("Dashboard", "Admin", new { lang }),
            "KITCHEN" => RedirectToAction("Dashboard", "Kitchen", new { lang }),
            "SHIPPER" => RedirectToAction("Deliveries", "Shipper", new { lang }),
            _ => RedirectToAction("Home", "Customer", new { lang })
        };
    }
}
