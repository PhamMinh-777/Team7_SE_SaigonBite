using Microsoft.AspNetCore.Mvc;
using SaigonBite.Models;
using SaigonBite.Services;

namespace SaigonBite.Controllers;

public class AccountController : Controller
{
    public IActionResult Login(string lang = "EN", string mode = "login")
    {
        ViewBag.Lang = lang;
        ViewBag.Mode = mode;
        return View();
    }

    [HttpPost]
    [ActionName("Login")]
    public IActionResult LoginPost(string workspace, string lang = "EN")
    {
        return workspace switch
        {
            "Admin" => RedirectToAction("Dashboard", "Admin", new { lang }),
            "Kitchen" => RedirectToAction("Dashboard", "Kitchen", new { lang }),
            "Shipper" => RedirectToAction("Deliveries", "Shipper", new { lang }),
            _ => RedirectToAction("Home", "Customer", new { lang })
        };
    }
}
