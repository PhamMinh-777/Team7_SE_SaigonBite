using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;
using SaigonBite.Services.Orders;
using SaigonBite.Services.Payments;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<SaigonBiteDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Session: shopping cart + demo customer switch (UC1)
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
builder.Services.AddHttpContextAccessor();

// UC1 – Place and Manage Orders
builder.Services.AddScoped<OrderRepository>();
builder.Services.AddScoped<CartService>();
builder.Services.AddScoped<CurrentCustomerProvider>();
builder.Services.AddScoped<OrderService>();

// Payment strategies (NFR2 / Strategy pattern). A new payment method = a new class + one line here.
builder.Services.AddSingleton<IPaymentStrategy, CodPaymentStrategy>();
builder.Services.AddSingleton<IPaymentStrategy, MomoPaymentStrategy>();
builder.Services.AddSingleton<IPaymentStrategy, VnPayPaymentStrategy>();
builder.Services.AddSingleton<IPaymentStrategy, ApplePayPaymentStrategy>();
builder.Services.AddSingleton<IPaymentStrategy, PayPalPaymentStrategy>();
builder.Services.AddSingleton<PaymentStrategyFactory>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

// Numbers in forms (e.g. distance "3.2") are always parsed with a dot, even on a Vietnamese Windows.
// Display formatting of VND is done explicitly with vi-VN in UiSampleData.FormatVnd.
var culture = new CultureInfo("en-US");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(culture),
    SupportedCultures = new[] { culture },
    SupportedUICultures = new[] { culture }
});

app.UseRouting();

app.UseSession();

app.UseAuthorization();

app.MapStaticAssets();

app.MapGet("/health/db", async (SaigonBiteDbContext db) =>
{
    try
    {
        var canConnect = await db.Database.CanConnectAsync();
        if (!canConnect) return Results.Problem("Cannot connect to SaigonBiteDB");

        return Results.Ok(new
        {
            Connected = true,
            Hubs = await db.Hubs.CountAsync(),
            Brands = await db.Brands.CountAsync(),
            MenuItems = await db.MenuItems.CountAsync(),
            Vouchers = await db.Vouchers.CountAsync(),
            Users = await db.Users.CountAsync(),
            Orders = await db.Orders.CountAsync()
        });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Customer}/{action=Home}/{id?}")
    .WithStaticAssets();

app.Run();
