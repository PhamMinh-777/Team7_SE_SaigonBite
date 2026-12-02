using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SaigonBite.Models;
using SaigonBite.Services;
using SaigonBite.Services.Orders;
using SaigonBite.Services.Payments;

namespace SaigonBite.Controllers;

/// <summary>
/// UC1 – Place and Manage Orders (owner: Nguyễn Tùng Anh – 524K0014).
/// Presentation tier only: no pricing or payment logic here (NFR2); everything goes through OrderService.
/// </summary>
public class CustomerController : Controller
{
    private readonly OrderService _orders;

    public CustomerController(OrderService orders)
    {
        _orders = orders;
    }

    private void SetContext(string activePage, string lang)
    {
        ViewBag.Role = UserRole.Customer;
        ViewBag.ActivePage = activePage;
        ViewBag.Lang = lang;
    }

    /// <summary>
    /// A business-rule problem that escapes an action (e.g. no customer account yet) is shown
    /// as a friendly page instead of the generic error page.
    /// </summary>
    public override void OnActionExecuted(ActionExecutedContext context)
    {
        if (context.Exception is OrderRuleException ex && !context.ExceptionHandled)
        {
            var lang = context.HttpContext.Request.Query["lang"].ToString();
            lang = string.IsNullOrEmpty(lang) ? "EN" : lang;
            SetContext("", lang);
            ViewBag.Message = ex.For(lang);
            context.Result = View("Problem");
            context.ExceptionHandled = true;
        }
        base.OnActionExecuted(context);
    }

    private void Flash(string message, string type = "success")
    {
        TempData["Flash"] = message;
        TempData["FlashType"] = type;
    }

    // ------------------------------------------------------------------ FR1 browse menu

    public async Task<IActionResult> Home(int? hubId, string category = "All", string q = "", string lang = "EN")
    {
        SetContext("Home", lang);
        return View(await _orders.GetMenuAsync(hubId, category, q));
    }

    public async Task<IActionResult> Menu(int? hubId, string category = "All", string q = "", string lang = "EN")
    {
        SetContext("Menu", lang);
        return View(await _orders.GetMenuAsync(hubId, category, q));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult AddToCart(int hubId, int menuItemId, int quantity = 1, string? returnUrl = null, string lang = "EN")
    {
        var hubChanged = _orders.AddToCart(hubId, menuItemId, quantity);
        Flash(hubChanged
            ? UiSampleData.T("Your cart was for another hub, so it was emptied before adding this dish.",
                             "Giỏ hàng cũ thuộc bếp khác nên đã được làm trống trước khi thêm món này.", lang)
            : UiSampleData.T("Added to cart.", "Đã thêm vào giỏ hàng.", lang),
            hubChanged ? "warning" : "success");

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToAction(nameof(Menu), new { hubId, lang });
    }

    // ------------------------------------------------------------------ FR2–FR7 checkout

    public async Task<IActionResult> Checkout(CheckoutForm form, string lang = "EN")
    {
        SetContext("Checkout", lang);
        return View(await _orders.BuildCheckoutAsync(form));
    }

    /// <summary>Changes a cart quantity (0 removes the line) and keeps what the customer typed in the form.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult UpdateCart(int menuItemId, int quantity, CheckoutForm form, string lang = "EN")
    {
        _orders.UpdateCart(menuItemId, quantity);
        return RedirectToAction(nameof(Checkout), new
        {
            lang, form.DeliveryAddress, form.DistanceKm, form.VoucherCode, form.PaymentMethod
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PlaceOrder(CheckoutForm form, string lang = "EN")
    {
        try
        {
            var (order, payment) = await _orders.PlaceOrderAsync(form);
            if (payment.RedirectUrl != null) return Redirect(payment.RedirectUrl);
            Flash(UiSampleData.T($"Order {order.OrderCode} placed. {payment.Message}",
                                 $"Đã đặt đơn {order.OrderCode}. {payment.Message}", lang));
            return RedirectToAction(nameof(Tracking), new { id = order.OrderId, lang });
        }
        catch (OrderRuleException ex)
        {
            Flash(ex.For(lang), "danger");
            return RedirectToAction(nameof(Checkout), new
            {
                lang, form.DeliveryAddress, form.DistanceKm, form.VoucherCode, form.PaymentMethod
            });
        }
    }

    /// <summary>Demo only (until login is finished): switch between the Local and Tourist demo customers.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SwitchCustomer(CustomerType type, string lang = "EN")
    {
        _orders.UseDemoAccount(type);
        return RedirectToAction(nameof(Checkout), new { lang });
    }

    // ------------------------------------------------------------------ FR8 view orders

    public async Task<IActionResult> Orders(string lang = "EN")
    {
        SetContext("Orders", lang);
        return View(await _orders.GetMyOrdersAsync());
    }

    public async Task<IActionResult> Tracking(int? id, string lang = "EN")
    {
        SetContext("Tracking", lang);
        var order = await _orders.GetMyOrderAsync(id);
        if (order == null)
        {
            if (id != null) Flash(UiSampleData.T("Order not found.", "Không tìm thấy đơn hàng.", lang), "warning");
            return RedirectToAction(nameof(Orders), new { lang });
        }
        return View(order);
    }

    // ------------------------------------------------------------------ FR9 edit (Placed only)

    public async Task<IActionResult> EditOrder(int id, string lang = "EN")
    {
        SetContext("Orders", lang);
        var vm = await _orders.GetEditAsync(id);
        if (vm == null) return RedirectToAction(nameof(Orders), new { lang });
        if (!vm.Order.CanEdit)
        {
            Flash(UiSampleData.T("Items can only be edited while the order is Placed (FR9).",
                                 "Chỉ sửa món được khi đơn còn ở trạng thái Đã đặt (FR9).", lang), "warning");
            return RedirectToAction(nameof(Tracking), new { id, lang });
        }
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ActionName("EditOrder")]
    public async Task<IActionResult> EditOrderPost(int id, List<CartLine> items, string lang = "EN")
    {
        try
        {
            await _orders.EditOrderAsync(id, items);
            Flash(UiSampleData.T("Order updated. Existing dishes kept their original price.",
                                 "Đã cập nhật đơn. Các món cũ giữ nguyên giá lúc đặt.", lang));
            return RedirectToAction(nameof(Tracking), new { id, lang });
        }
        catch (OrderRuleException ex)
        {
            Flash(ex.For(lang), "danger");
            return RedirectToAction(nameof(EditOrder), new { id, lang });
        }
    }

    // ------------------------------------------------------------------ FR10 cancel

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelOrder(int id, string? reason, string lang = "EN")
    {
        try
        {
            var refund = await _orders.CancelOrderAsync(id, reason);
            Flash(UiSampleData.T("Order cancelled. ", "Đã hủy đơn. ", lang) + refund.Message);
        }
        catch (OrderRuleException ex)
        {
            Flash(ex.For(lang), "danger");
        }
        return RedirectToAction(nameof(Tracking), new { id, lang });
    }

    public IActionResult Profile(string lang = "EN")
    {
        SetContext("Profile", lang);
        return View();
    }
}
