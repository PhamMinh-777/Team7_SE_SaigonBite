using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Security.Claims;
using SaigonBite.Models;
using SaigonBite.Services;
using SaigonBite.Services.Orders;

namespace SaigonBite.Controllers;

[Authorize(Roles = "KITCHEN")]
public class KitchenController(OrderRepository orders) : Controller
{
    private readonly OrderRepository _orders = orders;

    private void SetContext(string activePage, string lang)
    {
        ViewBag.Role = UserRole.Kitchen;
        ViewBag.ActivePage = activePage;
        ViewBag.Lang = lang;
    }

    public async Task<IActionResult> Dashboard(string lang = "EN")
    {
        SetContext("KitchenDashboard", lang);
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var kitchenId)) return Forbid();
        ViewBag.Hub = await _orders.GetKitchenHubAsync(kitchenId);
        return View(await _orders.GetKitchenOrdersAsync(kitchenId));
    }

    public async Task<IActionResult> Queue(string status = "Placed", string lang = "EN")
    {
        var page = status switch
        {
            "Preparing" => "Preparing",
            "Ready" => "Ready",
            _ => "Pending"
        };
        SetContext(page, lang);
        ViewBag.FilterStatus = status;
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var kitchenId)) return Forbid();
        var orders = await _orders.GetKitchenOrdersAsync(kitchenId);
        var filtered = status switch
        {
            "Preparing" => orders.Where(o => o.Status == OrderStatus.Confirmed || o.Status == OrderStatus.Preparing).ToList(),
            "Ready" => orders.Where(o => o.Status == OrderStatus.Ready).ToList(),
            _ => orders.Where(o => o.Status == OrderStatus.Placed).ToList()
        };
        return View(filtered);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Transition(int orderId, string status, string? reason, string lang = "EN", bool fromQueue = false)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var kitchenId)) return Forbid();
        if (status is not ("CONFIRMED" or "PREPARING" or "READY" or "CANCELLED")) return BadRequest();
        if (status == "CANCELLED" && string.IsNullOrWhiteSpace(reason))
        {
            TempData["Flash"] = lang == "VI" ? "Nhập lý do từ chối đơn." : "Enter a reason for rejecting the order.";
            TempData["FlashType"] = "warning";
            return RedirectToAction(fromQueue ? nameof(Queue) : nameof(Dashboard), new { lang });
        }

        try
        {
            await _orders.KitchenTransitionAsync(orderId, kitchenId, status, reason);
            TempData["Flash"] = lang == "VI" ? "Đã cập nhật trạng thái đơn." : "Order status updated.";
            TempData["FlashType"] = "success";
        }
        catch (SqlException ex)
        {
            TempData["Flash"] = OrderRuleException.FromSql(ex)?.For(lang) ??
                (lang == "VI" ? "Không thể cập nhật đơn hàng." : "Could not update the order.");
            TempData["FlashType"] = "danger";
        }

        return RedirectToAction(fromQueue ? nameof(Queue) : nameof(Dashboard), new { lang });
    }
}
