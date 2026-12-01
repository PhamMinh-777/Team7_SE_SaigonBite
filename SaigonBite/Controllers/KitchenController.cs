using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Models;
using SaigonBite.Services;

namespace SaigonBite.Controllers;

[Authorize(Roles = "KITCHEN")]
public class KitchenController : Controller
{
    private void SetContext(string activePage, string lang)
    {
        ViewBag.Role = UserRole.Kitchen;
        ViewBag.ActivePage = activePage;
        ViewBag.Lang = lang;
    }

    public IActionResult Dashboard(string lang = "EN")
    {
        SetContext("KitchenDashboard", lang);
        ViewBag.Hub = UiSampleData.GetHubs().First();
        return View(UiSampleData.GetOrders());
    }

    public IActionResult Queue(string status = "Placed", string lang = "EN")
    {
        var page = status switch
        {
            "Preparing" => "Preparing",
            "Ready" => "Ready",
            _ => "Pending"
        };
        SetContext(page, lang);
        ViewBag.FilterStatus = status;
        var orders = UiSampleData.GetOrders();
        var filtered = status switch
        {
            "Preparing" => orders.Where(o => o.Status == OrderStatus.Confirmed || o.Status == OrderStatus.Preparing).ToList(),
            "Ready" => orders.Where(o => o.Status == OrderStatus.Ready).ToList(),
            _ => orders.Where(o => o.Status == OrderStatus.Placed).ToList()
        };
        return View(filtered);
    }
}
