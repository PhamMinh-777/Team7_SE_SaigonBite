using Microsoft.AspNetCore.Mvc;
using SaigonBite.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using System.Security.Claims;
using SaigonBite.Services;

namespace SaigonBite.Controllers;

public class CustomerController(MenuService menu, CheckoutService checkout, OrderHistoryService history) : Controller
{
    private void SetContext(string activePage, string lang)
    {
        ViewBag.Role = UserRole.Customer;
        ViewBag.ActivePage = activePage;
        ViewBag.Lang = lang;
    }

    public async Task<IActionResult> Home(int hubId = 1, string category = "All", string q = "", string lang = "EN")
    {
        SetContext("Home", lang);
        ViewBag.SelectedHubId = hubId;
        var vm = await menu.Browse(hubId, category, q);
        return View(vm);
    }

    public async Task<IActionResult> Menu(int hubId = 1, string category = "All", string q = "", string lang = "EN")
    {
        SetContext("Menu", lang);
        ViewBag.SelectedHubId = hubId;
        var vm = await menu.Browse(hubId, category, q);
        return View(vm);
    }

    [Authorize(Roles = "LOCAL,TOURIST")]
    public async Task<IActionResult> Checkout(int hubId = 1, int? itemId = null, string lang = "EN")
    {
        var input = new CheckoutInput { HubId = hubId };
        if (itemId.HasValue) input.Quantities[itemId.Value] = 1;
        return await CheckoutPage(input, lang);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "LOCAL,TOURIST")]
    public async Task<IActionResult> SubmitOrder(CheckoutInput input, bool place = false, string lang = "EN")
    {
        if (ModelState.IsValid)
        {
            int customer = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            try
            {
                if (place)
                {
                    int id = await checkout.Place(customer, input);
                    TempData["OrderPlaced"] = $"Order #{id} placed.";
                    return RedirectToAction(nameof(Menu), new { hubId = input.HubId, lang });
                }
                ViewBag.Totals = await checkout.Preview(customer, input);
            }
            catch (SqlException ex) when (ex.Number >= 50001 && ex.Number <= 50016)
            {
                ModelState.AddModelError("", ex.Message);
            }
        }
        return await CheckoutPage(input, lang);
    }

    private async Task<IActionResult> CheckoutPage(CheckoutInput input, string lang)
    {
        SetContext("Checkout", lang);
        ViewBag.SelectedHubId = input.HubId;
        ViewBag.Menu = await menu.Browse(input.HubId, "All", "");
        return View("Checkout", input);
    }

    [Authorize(Roles = "LOCAL,TOURIST")]
    public async Task<IActionResult> Orders(string lang = "EN")
    {
        SetContext("Orders", lang);
        return View(await history.Read(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!)));
    }

    [Authorize(Roles = "LOCAL,TOURIST")]
    public async Task<IActionResult> Tracking(string? id = null, string lang = "EN")
    {
        SetContext("Tracking", lang);
        var rows = await history.Read(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), id, latest: true);
        if (rows.Count == 0) return id == null ? RedirectToAction(nameof(Orders)) : NotFound();
        return View(rows[0]);
    }

    public IActionResult Profile(string lang = "EN")
    {
        SetContext("Profile", lang);
        return View();
    }

}
