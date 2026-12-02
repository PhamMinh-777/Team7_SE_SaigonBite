using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using SaigonBite.Services;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;
using SaigonBite.Services.Orders;
using SaigonBite.Services.Payments;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<DeliveryService>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(2);
        options.Events.OnValidatePrincipal = async context =>
        {
            var db = context.HttpContext.RequestServices.GetRequiredService<SaigonBiteDbContext>();
            if (!int.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out int id) ||
                !await db.Users.AsNoTracking().AnyAsync(u => u.UserId == id && u.IsActive && u.UserRole == context.Principal!.FindFirstValue(ClaimTypes.Role)))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync();
            }
        };
        options.Events.OnRedirectToAccessDenied = async context =>
        {
            // Preserve HTTP 403 and role enforcement; only render a friendly page for browser GETs.
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            if (HttpMethods.IsGet(context.Request.Method) &&
                context.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase))
            {
                var path = Path.Combine(builder.Environment.WebRootPath, "uc3", "access-denied.html");
                if (File.Exists(path))
                {
                    context.Response.ContentType = "text/html; charset=utf-8";
                    context.Response.Headers.CacheControl = "no-store";
                    await context.Response.SendFileAsync(path);
                }
            }
        };
    });
builder.Services.AddAuthorization();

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
builder.Services.AddSingleton<VnPayGateway>();
builder.Services.AddScoped<IPaymentStrategy, VnPayPaymentStrategy>();
builder.Services.AddSingleton<IPaymentStrategy, ApplePayPaymentStrategy>();
builder.Services.AddSingleton<IPaymentStrategy, PayPalPaymentStrategy>();
builder.Services.AddScoped<PaymentStrategyFactory>();

builder.Services.AddScoped<IBrandRepository, CatalogRepository>();
builder.Services.AddScoped<IMenuItemRepository, CatalogRepository>();
builder.Services.AddScoped<IHubRepository, CatalogRepository>();
builder.Services.AddScoped<BrandService>();
builder.Services.AddScoped<MenuService>();
builder.Services.AddScoped<ReportService>();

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

app.UseAuthentication();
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
