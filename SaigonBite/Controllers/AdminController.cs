using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using SaigonBite.Models;
using SaigonBite.Services;
using SaigonBite.Services.Orders;

namespace SaigonBite.Controllers;

[Authorize(Roles = "ADMIN")]
public class AdminController(DeliveryService deliveries, OrderRepository orders, BrandService brands,
    MenuService menu, ReportService reports) : Controller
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

    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Brands(string lang = "EN")
    {
        SetContext("Brands", lang);
        ViewBag.Hubs = await brands.ActiveHubs();
        return View(await brands.List());
    }

    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> MenuItems(string lang = "EN")
    {
        SetContext("MenuItems", lang);
        ViewBag.Brands = (await brands.List()).Where(b => b.IsActive).ToList();
        ViewBag.Categories = await menu.Categories();
        return View(await menu.List());
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "ADMIN")]
    public Task<IActionResult> SaveBrand(int? id, BrandInput input) => Change(nameof(Brands),
        () => id.HasValue ? brands.UpdateBrand(id.Value, input) : brands.CreateBrand(input));

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "ADMIN")]
    public Task<IActionResult> DeactivateBrand(int id) => Change(nameof(Brands), () => brands.SoftDeleteBrand(id));

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "ADMIN")]
    public Task<IActionResult> SaveMenuItem(int? id, MenuInput input) => Change(nameof(MenuItems),
        () => id.HasValue ? menu.UpdateMenuItem(id.Value, input) : menu.CreateMenuItem(input));

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "ADMIN")]
    public Task<IActionResult> DeactivateMenuItem(int id) => Change(nameof(MenuItems), () => menu.SoftDelete(id));

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> SetAvailability(int id, bool? available)
    {
        if (!ModelState.IsValid || available is null) return BadRequest("Choose an availability state.");
        try { await menu.SetAvailability(id, available.Value); }
        catch (ValidationException ex) { return Conflict(ex.Message); }
        return Ok(new { available });
    }

    private async Task<IActionResult> Change(string page, Func<Task> save)
    {
        try
        {
            if (!ModelState.IsValid) throw new ValidationException("Check the submitted fields and try again.");
            await save();
        }
        catch (ValidationException ex) { TempData["CatalogError"] = ex.Message; }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        { TempData["CatalogError"] = "This name is already in use."; }
        return RedirectToAction(page);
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

    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> HubUtilization(DateOnly? from, DateOnly? to, string lang = "EN")
    {
        SetContext("HubUtilization", lang);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        from ??= today.AddDays(-29);
        to ??= today;
        ViewBag.From = from.Value.ToString("yyyy-MM-dd");
        ViewBag.To = to.Value.ToString("yyyy-MM-dd");
        if (ModelState.IsValid)
        {
            try { return View(await reports.GenerateReportR2(from.Value, to.Value)); }
            catch (ValidationException ex) { ModelState.AddModelError("", ex.Message); }
        }
        return View(new List<HubReportRow>());
    }
}
