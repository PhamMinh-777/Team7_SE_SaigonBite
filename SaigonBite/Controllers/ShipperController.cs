using Microsoft.AspNetCore.Mvc;
using SaigonBite.Models;
using SaigonBite.Services;

namespace SaigonBite.Controllers;

public class ShipperController : Controller
{
    private void SetContext(string activePage, string lang)
    {
        ViewBag.Role = UserRole.Shipper;
        ViewBag.ActivePage = activePage;
        ViewBag.Lang = lang;
    }

    public IActionResult Deliveries(string lang = "EN")
    {
        SetContext("Deliveries", lang);
        var orders = UiSampleData.GetOrders()
            .Where(o => o.Status == OrderStatus.Ready || o.Status == OrderStatus.OutForDelivery)
            .ToList();
        return View(orders);
    }

    public IActionResult Notes(string lang = "EN")
    {
        SetContext("Notes", lang);
        return View(UiSampleData.GetDeliveryNotes());
    }

    public IActionResult History(string lang = "EN")
    {
        SetContext("History", lang);
        var orders = UiSampleData.GetOrders()
            .Where(o => o.Status == OrderStatus.Delivered || o.Status == OrderStatus.Failed)
            .ToList();
        return View(orders);
    }
}
