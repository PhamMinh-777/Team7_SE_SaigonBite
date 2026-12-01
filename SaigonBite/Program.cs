using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<SaigonBiteDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}
app.UseRouting();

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
