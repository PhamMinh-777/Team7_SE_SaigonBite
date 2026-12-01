using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Models;
using SaigonBite.Services;
using SaigonBite.Services.Orders;

namespace SaigonBite.Controllers;

[Authorize(Roles = "ADMIN")]
public class AdminController(DeliveryService deliveries, OrderRepository orders) : Controller
{
    // UC1 / R1 revenue report
    private readonly OrderRepository _orders = orders;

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

    /// <summary>R1 – Revenue by brand category and payment method (FR32, owner: 524K0014).</summary>
    public async Task<IActionResult> RevenueReport(DateTime? from, DateTime? to, int? hubId, string lang = "EN")
    {
        SetContext("RevenueReport", lang);
        var toDate = (to ?? DateTime.Today).Date;
        var fromDate = (from ?? toDate.AddDays(-6)).Date;

        ReportsVm vm;
        if (fromDate > toDate)
        {
            vm = new ReportsVm { FromDate = fromDate, ToDate = toDate, Error = "The start date must be on or before the end date." };
        }
        else
        {
            vm = await _orders.GetRevenueReportAsync(fromDate, toDate, hubId);
        }
        vm.HubId = hubId;
        vm.Hubs = await _orders.GetHubsAsync();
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
