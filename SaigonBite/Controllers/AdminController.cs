using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Models;
using SaigonBite.Services;

namespace SaigonBite.Controllers;

[Authorize(Roles = "ADMIN")]
public class AdminController(DeliveryService deliveries) : Controller
{
    private void SetContext(string activePage, string lang)
    {
        ViewBag.Role = UserRole.Admin;
        ViewBag.ActivePage = activePage;
        ViewBag.Lang = lang;
    }

    public IActionResult Dashboard(string lang = "EN")
    {
        SetContext("Dashboard", lang);
        var hubs = UiSampleData.GetHubs();
        var orders = UiSampleData.GetOrders();
        var vm = new AdminDashboardVm
        {
            TotalRevenue = 8_850_000m,
            TotalOrders = 57,
            ActiveDeliveries = orders.Count(o => o.Status == OrderStatus.OutForDelivery),
            ActiveHubs = hubs.Count(h => h.IsActive),
            TotalHubs = hubs.Count,
            Hubs = hubs,
            RecentOrders = orders
        };
        return View(vm);
    }

    public IActionResult Brands(string lang = "EN")
    {
        SetContext("Brands", lang);
        ViewBag.Hubs = UiSampleData.GetHubs();
        return View(UiSampleData.GetBrands());
    }

    public IActionResult MenuItems(string lang = "EN")
    {
        SetContext("MenuItems", lang);
        ViewBag.Brands = UiSampleData.GetBrands();
        return View(UiSampleData.GetFoods());
    }

    public IActionResult Hubs(string lang = "EN")
    {
        SetContext("Hubs", lang);
        return View(UiSampleData.GetHubs());
    }

    public IActionResult Vouchers(string lang = "EN")
    {
        SetContext("Vouchers", lang);
        return View(UiSampleData.GetVouchers());
    }

    [HttpGet]
    public async Task<IActionResult> Shippers(string lang = "EN")
    {
        SetContext("Shippers", lang);
        ViewBag.Shippers = await deliveries.AvailableShippersAsync();
        ViewBag.FailedHistory = await deliveries.FailedHistoryAsync();
        return View(await deliveries.AssignmentQueueAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignShipper(int orderId, int shipperId, string lang = "EN")
    {
        if (!ModelState.IsValid || orderId <= 0 || shipperId <= 0)
        {
            TempData["Error"] = "Select a valid order and shipper.";
            return RedirectToAction(nameof(Shippers), new { lang });
        }
        try
        {
            int adminId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            await deliveries.AssignAsync(orderId, shipperId, adminId);
            TempData["Success"] = "Shipper assigned.";
        }
        catch (SqlException ex) when (ex.Number is >= 50000 and <= 51999) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Shippers), new { lang });
    }

    public IActionResult RevenueReport(string lang = "EN")
    {
        SetContext("RevenueReport", lang);
        var vm = new ReportsVm
        {
            TotalRevenue = 8_850_000m,
            ValidOrdersCount = 57,
            AverageOrderValue = 155_263m,
            RevenueByCategory = new()
            {
                ["Noodles"] = 4_250_000m,
                ["Rice"] = 2_480_000m,
                ["Bánh mì"] = 1_190_000m,
                ["Drinks"] = 930_000m
            },
            RevenueByPayment = new()
            {
                ["MoMo"] = 3_600_000m,
                ["VNPay"] = 1_870_000m,
                ["PayPal"] = 1_450_000m,
                ["Apple Pay"] = 780_000m,
                ["COD"] = 1_150_000m
            }
        };
        return View(vm);
    }

    public IActionResult HubUtilization(string lang = "EN")
    {
        SetContext("HubUtilization", lang);
        var vm = new ReportsVm
        {
            HubRows = new()
            {
                new HubUtilizationRowVm { HubName = "District 1 Hub", OrdersHandled = 24, AvgPrepMinutes = 18, CurrentLoadPercent = 68, QuietDiscountsGranted = 1 },
                new HubUtilizationRowVm { HubName = "Bình Thạnh Hub", OrdersHandled = 16, AvgPrepMinutes = 20, CurrentLoadPercent = 67, QuietDiscountsGranted = 2 },
                new HubUtilizationRowVm { HubName = "Thủ Đức Hub", OrdersHandled = 9, AvgPrepMinutes = 15, CurrentLoadPercent = 20, QuietDiscountsGranted = 4 },
                new HubUtilizationRowVm { HubName = "District 7 Hub", OrdersHandled = 8, AvgPrepMinutes = 24, CurrentLoadPercent = 95, QuietDiscountsGranted = 0 }
            }
        };
        return View(vm);
    }
}
