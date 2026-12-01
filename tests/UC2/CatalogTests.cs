using System.ComponentModel.DataAnnotations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;
using SaigonBite.Models.Entities;
using SaigonBite.Services;
using Xunit;

namespace UC2.Tests;

public class CatalogTests
{
    private sealed class MenuRepository(MenuItem row) : IMenuItemRepository
    {
        public IQueryable<MenuItem> MenuItems => new[] { row }.AsQueryable();
        public IQueryable<Category> Categories => new[] { row.Category }.AsQueryable();
    }

    [Theory]
    [InlineData(true, true, true, true, true, true, true, 7, true)]
    [InlineData(false, true, true, true, true, true, true, 7, false)]
    [InlineData(true, false, true, true, true, true, true, 7, false)]
    [InlineData(true, true, false, true, true, true, true, 7, false)]
    [InlineData(true, true, true, false, true, true, true, 7, false)]
    [InlineData(true, true, true, true, false, true, true, 7, false)]
    [InlineData(true, true, true, true, true, false, true, 7, false)]
    [InlineData(true, true, true, true, true, true, false, 7, false)]
    [InlineData(true, true, true, true, true, true, true, 8, false)]
    public void BrowseRequiresAvailableDishAndOperatingHub(bool active, bool available, bool brandActive,
        bool brandAvailable, bool categoryActive, bool assigned, bool hubActive, int selectedHub, bool expected)
    {
        var mapping = new HubBrand { HubId = 7, IsActive = assigned, Hub = new Hub { IsActive = hubActive } };
        var dish = new MenuItem { IsActive = active, IsAvailable = available,
            Category = new Category { IsActive = categoryActive },
            Brand = new Brand { IsActive = brandActive, IsAvailable = brandAvailable, HubBrands = [mapping] } };
        var menu = new MenuService(null!, new MenuRepository(dish), null!, null!);
        Assert.Equal(expected, menu.GetAvailableItems(selectedHub).Any());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptyBrandNameIsRejected(string name)
    {
        var service = new BrandService(null!, null!, null!);
        await Assert.ThrowsAsync<ValidationException>(() => service.CreateBrand(new BrandInput { Name = name }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1.5)]
    public async Task InvalidDishPriceIsRejected(decimal price)
    {
        var service = new MenuService(null!, null!, null!, null!);
        await Assert.ThrowsAsync<ValidationException>(() => service.CreateMenuItem(new MenuInput { Name = "Rice", Price = price }));
    }
}

public class SqlCatalogTests : IClassFixture<SqlFixture>
{
    private readonly SqlFixture fixture;
    public SqlCatalogTests(SqlFixture fixture) => this.fixture = fixture;

    private async Task<(int hub, int item)> NewCatalog(SaigonBiteDbContext db, int capacity = 10)
    {
        var repo = new CatalogRepository(db);
        var brandService = new BrandService(db, repo, repo);
        var menu = new MenuService(db, repo, repo, repo);
        var name = Guid.NewGuid().ToString("N");
        var hub = db.Hubs.Add(new Hub { Name = name, Address = "Test", KitchenCapacity = capacity, IsActive = true }).Entity;
        await db.SaveChangesAsync();
        await brandService.CreateBrand(new BrandInput { Name = name, HubIds = [hub.HubId] });
        var brand = await db.Brands.SingleAsync(b => b.Name == name);
        await menu.CreateMenuItem(new MenuInput { BrandId = brand.BrandId, Name = "Original dish", Price = 60000, CategoryId = 1 });
        var item = await menu.GetAvailableItems(hub.HubId).SingleAsync();
        return (hub.HubId, item.MenuItemId);
    }

    private static CheckoutInput Cart(int hub, int item) => new() { HubId = hub, Address = "Test address",
        DistanceKm = 2, Payment = "COD", Quantities = new() { [item] = 1 } };

    [Fact]
    public async Task Test_SoftDelete_MenuItem_Preserves_Past_Orders()
    {
        using var db = fixture.Open();
        var (hub, item) = await NewCatalog(db);
        var repo = new CatalogRepository(db);
        var menu = new MenuService(db, repo, repo, repo);
        int id = await new CheckoutService(db).Place(fixture.Customer, Cart(hub, item));
        var brand = await db.MenuItems.Where(i => i.MenuItemId == item).Select(i => i.BrandId).SingleAsync();
        await menu.UpdateMenuItem(item, new MenuInput { BrandId = brand, CategoryId = 1, Name = "Renamed", Price = 90000 });
        await menu.SoftDelete(item);
        await new BrandService(db, repo, repo).SoftDeleteBrand(brand);
        var line = await db.OrderLines.AsNoTracking().SingleAsync(l => l.OrderId == id);
        Assert.Equal("Original dish", line.ItemName);
        Assert.Equal(60000m, line.UnitPrice);
        Assert.Equal(60000m, await db.Orders.Where(o => o.OrderId == id).Select(o => o.SubtotalAmount).SingleAsync());
        Assert.False(await db.MenuItems.Where(i => i.MenuItemId == item).Select(i => i.IsActive).SingleAsync());
        Assert.Empty(await menu.GetAvailableItems(hub).ToListAsync());
    }

    [Fact]
    public async Task Test_Toggle_Availability_Prevents_New_Orders()
    {
        using var db = fixture.Open();
        var (hub, item) = await NewCatalog(db);
        var repo = new CatalogRepository(db);
        var menu = new MenuService(db, repo, repo, repo);
        var checkout = new CheckoutService(db);
        await menu.SetAvailability(item, false);
        Assert.Empty(await menu.GetAvailableItems(hub).ToListAsync());
        var error = await Assert.ThrowsAsync<SqlException>(() => checkout.Place(fixture.Customer, Cart(hub, item)));
        Assert.Equal(50006, error.Number);
        Assert.False(await db.Orders.AnyAsync(o => o.HubId == hub));
        await menu.SetAvailability(item, true);
        var unsupported = await Assert.ThrowsAsync<SqlException>(() => checkout.Place(fixture.Customer, Cart(1, item)));
        Assert.Equal(50006, unsupported.Number);
        await checkout.Place(fixture.Customer, Cart(hub, item));
    }

    [Fact]
    public async Task Test_ReportR2_Calculates_Hub_Load_Correctly()
    {
        using var db = fixture.Open();
        var (hub, item) = await NewCatalog(db, capacity: 3);
        var checkout = new CheckoutService(db);
        int first = await checkout.Place(fixture.Customer, Cart(hub, item));
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.Orders SET Status='CONFIRMED' WHERE OrderId={first}");
        int second = await checkout.Place(fixture.Customer, Cart(hub, item));
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.Orders SET Status='PREPARING' WHERE OrderId={second}");
        int ready = await checkout.Place(fixture.Customer, Cart(hub, item));
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.Orders SET Status='READY' WHERE OrderId={ready}");
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT dbo.OrderStatusHistory(OrderId, ToStatus, ChangedBy, ChangedAt) VALUES ({ready}, 'CONFIRMED', {fixture.Customer}, '2025-01-02T10:00'), ({ready}, 'READY', {fixture.Customer}, '2025-01-02T10:15')");
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.Orders SET CreatedAt='2025-01-02' WHERE HubId={hub}");
        var date = new DateOnly(2025, 1, 2);
        var report = new ReportService(db);
        var row = (await report.GenerateReportR2(date, date)).Single(r => r.HubId == hub);
        Assert.Equal(3, row.OrderCount);
        Assert.Equal(15m, row.AvgPrepMinutes);
        Assert.Equal(66.67m, row.LoadPercent);
        Assert.Equal(1, row.QuietKitchenDiscountCount);
        var outside = (await report.GenerateReportR2(date.AddDays(1), date.AddDays(1))).Single(r => r.HubId == hub);
        Assert.Equal(0, outside.OrderCount);
        Assert.Equal(0, outside.QuietKitchenDiscountCount);
        Assert.Equal(row.LoadPercent, outside.LoadPercent);
    }
}
