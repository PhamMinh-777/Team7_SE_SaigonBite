using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;
using Microsoft.Data.SqlClient;
using SaigonBite.Models;
using SaigonBite.Models.Entities;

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

    [HttpGet]
    public IActionResult Register(string? type, string? returnUrl, string lang = "EN")
    {
        ViewBag.Lang = lang;
        ViewBag.ReturnUrl = returnUrl;
        return View(new RegisterCustomerForm { CustomerType = type == "TOURIST" ? "TOURIST" : "LOCAL" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterCustomerForm form, string? returnUrl, string lang = "EN")
    {
        ViewBag.Lang = lang;
        ViewBag.ReturnUrl = returnUrl;
        if (!ModelState.IsValid) return View(form);

        var salt = RandomNumberGenerator.GetBytes(16);
        var customer = new SaigonBite.Models.Entities.User
        {
            LoginName = form.LoginName.Trim(), DisplayName = form.DisplayName.Trim(), IsActive = true,
            PasswordSalt = salt, PasswordHash = Rfc2898DeriveBytes.Pbkdf2(form.Password, salt, 600000, HashAlgorithmName.SHA256, 32),
            UserRole = form.CustomerType == "TOURIST" ? "TOURIST" : "LOCAL"
        };
        if (customer.UserRole == "LOCAL")
            customer.LocalCustomerProfile = new LocalCustomerProfile { Phone = form.Phone! };
        else
            customer.TouristProfile = new TouristProfile
            {
                PassportNo = form.Passport!.ToUpperInvariant(), Nationality = form.Nationality!.Trim(), Email = form.Email!.Trim()
            };
        db.Users.Add(customer);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError("", lang == "VI" ? "Tên đăng nhập, số điện thoại hoặc hộ chiếu đã được sử dụng."
                : "That login name, phone number or passport is already registered.");
            return View(form);
        }

        TempData["Registered"] = true;
        return RedirectToAction(nameof(Login), new { returnUrl, lang });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout(string lang = "EN")
    { await HttpContext.SignOutAsync(); return RedirectToAction(nameof(Login), new { lang }); }
}
