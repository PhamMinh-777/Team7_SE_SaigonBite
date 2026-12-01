using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using System.ComponentModel.DataAnnotations;
using SaigonBite.Models;
using SaigonBite.Services;

namespace SaigonBite.Controllers;

public class AdminController(BrandService brands, MenuService menu, ReportService reports) : Controller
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

    public IActionResult Shippers(string lang = "EN")
    {
        SetContext("Shippers", lang);
        ViewBag.Shippers = UiSampleData.GetShippers();
        var orders = UiSampleData.GetOrders().Where(o => o.Status == OrderStatus.Ready || o.Status == OrderStatus.OutForDelivery).ToList();
        return View(orders);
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
