using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using SaigonBite.Services;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;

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

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}
app.UseRouting();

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
