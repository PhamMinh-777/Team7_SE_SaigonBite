using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using SaigonBite.Models;
using SaigonBite.Services;

namespace SaigonBite.Controllers;

[Authorize(Roles = "SHIPPER")]
public class ShipperController(DeliveryService deliveries) : Controller
{
    private int ActorId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private void SetContext(string activePage, string lang)
    {
        ViewBag.Role = UserRole.Shipper;
        ViewBag.ActivePage = activePage;
        ViewBag.Lang = lang;
    }

    [HttpGet]
    public async Task<IActionResult> Deliveries(string lang = "EN")
    {
        SetContext("Deliveries", lang);
        return View(await deliveries.OrdersAsync(ActorId, false));
    }

    [HttpGet]
    public async Task<IActionResult> Notes(string lang = "EN")
    {
        SetContext("Notes", lang);
        ViewBag.ActiveOrders = await deliveries.OrdersAsync(ActorId, false);
        return View(await deliveries.NotesAsync(ActorId));
    }

    [HttpGet]
    public async Task<IActionResult> History(string lang = "EN")
    {
        SetContext("History", lang);
        ViewBag.StatusHistory = await deliveries.HistoryAsync(ActorId);
        return View(await deliveries.OrdersAsync(ActorId, true));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> StartDelivery(int orderId, string lang = "EN") =>
        Run(() => deliveries.TransitionAsync(orderId, ActorId, "OUT_FOR_DELIVERY"), nameof(Deliveries), lang);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> ConfirmDelivered(int orderId, bool codCollected = false, string lang = "EN") =>
        Run(() => deliveries.TransitionAsync(orderId, ActorId, "DELIVERED", codCollected), nameof(Deliveries), lang);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> ReportFailed(int orderId, string? reason, string lang = "EN") =>
        Run(() => deliveries.TransitionAsync(orderId, ActorId, "FAILED", reason: reason), nameof(Deliveries), lang);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> SaveNote(int orderId, int? noteId, string? content, string lang = "EN") =>
        Run(() => deliveries.SaveNoteAsync(orderId, ActorId, noteId, content), nameof(Notes), lang);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> DiscardNote(int noteId, string lang = "EN") =>
        Run(() => deliveries.DiscardNoteAsync(noteId, ActorId), nameof(Notes), lang);

    private async Task<IActionResult> Run(Func<Task> operation, string action, string lang)
    {
        if (!ModelState.IsValid) { TempData["Error"] = "Invalid request."; return RedirectToAction(action, new { lang }); }
        try { await operation(); TempData["Success"] = "Saved successfully."; }
        catch (ArgumentException ex) { TempData["Error"] = ex.Message; }
        catch (SqlException ex) when (ex.Number is >= 50000 and <= 51999) { TempData["Error"] = ex.Message; }
        return RedirectToAction(action, new { lang });
    }
}
