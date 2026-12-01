using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;
using SaigonBite.Services;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<SaigonBiteDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<IBrandRepository, CatalogRepository>();
builder.Services.AddScoped<IMenuItemRepository, CatalogRepository>();
builder.Services.AddScoped<IHubRepository, CatalogRepository>();
builder.Services.AddScoped<BrandService>();
builder.Services.AddScoped<MenuService>();
builder.Services.AddScoped<CheckoutService>();
builder.Services.AddScoped<OrderHistoryService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.Events.OnValidatePrincipal = async context =>
        {
            var principal = context.Principal;
            var id = principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var role = principal?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            var db = context.HttpContext.RequestServices.GetRequiredService<SaigonBiteDbContext>();
            if (!int.TryParse(id, out int userId) ||
                !await db.Users.AnyAsync(u => u.UserId == userId && u.IsActive && u.UserRole == role))
                context.RejectPrincipal();
        };
    });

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
