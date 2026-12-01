using Microsoft.AspNetCore.Mvc;
using SaigonBite.Models;
using SaigonBite.Services;

namespace SaigonBite.Controllers;

public class CustomerController : Controller
{
    private void SetContext(string activePage, string lang)
    {
        ViewBag.Role = UserRole.Customer;
        ViewBag.ActivePage = activePage;
        ViewBag.Lang = lang;
    }

    public IActionResult Home(int hubId = 1, string category = "All", string q = "", string lang = "EN")
    {
        SetContext("Home", lang);
        var vm = BuildMenuVm(hubId, category, q);
        return View(vm);
    }

    public IActionResult Menu(int hubId = 1, string category = "All", string q = "", string lang = "EN")
    {
        SetContext("Menu", lang);
        var vm = BuildMenuVm(hubId, category, q);
        return View(vm);
    }

    public IActionResult Checkout(string customerType = "Local", string voucher = "", string payment = "MoMo", string lang = "EN")
    {
        SetContext("Checkout", lang);
        var hub = UiSampleData.GetHubs().First();
        var cart = new List<OrderItemVm>
        {
            new() { FoodId = 1, Name = "Phở bò tái", UnitPrice = 65000, Quantity = 2, ImageUrl = "/images/pho.jpg" },
            new() { FoodId = 2, Name = "Cơm tấm sườn nướng", UnitPrice = 59000, Quantity = 1, ImageUrl = "/images/rice.jpg" },
            new() { FoodId = 4, Name = "Trà đào cam sả", UnitPrice = 35000, Quantity = 1, ImageUrl = "/images/tea.jpg" }
        };
        decimal subtotal = cart.Sum(x => x.LineTotal); // 224,000
        decimal quietQ = hub.IsQuietKitchen ? subtotal * 0.10m : 0m;
        decimal voucherV = voucher.Equals("SAIGON20", StringComparison.OrdinalIgnoreCase) ? Math.Min((subtotal - quietQ) * 0.10m, 30000m)
                         : voucher.Equals("HELLO10", StringComparison.OrdinalIgnoreCase) ? 15000m : 0m;
        decimal deliveryD = subtotal >= 300000m ? 0m : 25000m;
        decimal rushR = subtotal >= 300000m ? 0m : deliveryD * 0.20m;
        decimal rainR2 = hub.RainFlag ? 10000m : 0m;
        decimal raw = (subtotal - quietQ - voucherV) + deliveryD + rushR + rainR2;
        decimal rounded = Math.Round(raw / 1000m, MidpointRounding.AwayFromZero) * 1000m;

        var vm = new CheckoutVm
        {
            SelectedHub = hub,
            CartItems = cart,
            CustomerType = customerType,
            VoucherCode = voucher,
            SelectedPayment = customerType == "Tourist" && (payment == "MoMo" || payment == "VNPay") ? "PayPal" : payment,
            AvailableVouchers = UiSampleData.GetVouchers().Where(v => v.IsActive).ToList(),
            Pricing = new PriceBreakdownVm
            {
                SubtotalS = subtotal,
                QuietDiscountQ = quietQ,
                VoucherDiscountV = voucherV,
                DeliveryFeeD = deliveryD,
                RushHourR = rushR,
                RainSurchargeR2 = rainR2,
                RoundedTotal = rounded,
                FreeDeliveryApplied = subtotal >= 300000m
            }
        };
        return View(vm);
    }

    public IActionResult Orders(string lang = "EN")
    {
        SetContext("Orders", lang);
        return View(UiSampleData.GetOrders());
    }

    public IActionResult Tracking(string id = "#SB-10842", string lang = "EN")
    {
        SetContext("Tracking", lang);
        var orders = UiSampleData.GetOrders();
        var order = orders.FirstOrDefault(o => o.Id == id) ?? orders.First();
        return View(order);
    }

    public IActionResult Profile(string lang = "EN")
    {
        SetContext("Profile", lang);
        return View();
    }

    private static CustomerHomeVm BuildMenuVm(int hubId, string category, string q)
    {
        var hubs = UiSampleData.GetHubs();
        var brands = UiSampleData.GetBrands().Where(b => b.HubIds.Contains(hubId)).ToList();
        var brandIds = brands.Select(b => b.Id).ToHashSet();
        var foods = UiSampleData.GetFoods().Where(f => brandIds.Contains(f.BrandId)).ToList();
        if (!string.IsNullOrWhiteSpace(category) && category != "All")
            foods = foods.Where(f => f.Category.Equals(category, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(q))
            foods = foods.Where(f => f.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || f.BrandName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        return new CustomerHomeVm
        {
            Hubs = hubs,
            Brands = brands,
            Foods = foods,
            SelectedHubId = hubId,
            SelectedCategory = category,
            SearchQuery = q
        };
    }
}
