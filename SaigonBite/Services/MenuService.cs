using System.ComponentModel.DataAnnotations;
using System.Data;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;
using SaigonBite.Models.Entities;
using SaigonBite.Models;

namespace SaigonBite.Services;

public class MenuInput
{
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [StringLength(500)] public string? Description { get; set; }
    public int BrandId { get; set; }
    public int CategoryId { get; set; }
    [Range(typeof(decimal), "1", "999999999999")] public decimal Price { get; set; }
}

public class MenuService(SaigonBiteDbContext db, IMenuItemRepository items, IBrandRepository brands, IHubRepository hubs)
{
    public IQueryable<MenuItem> GetAvailableItems(int hubId) => items.MenuItems.AsNoTracking()
        .Where(i => i.IsActive && i.IsAvailable && i.Category.IsActive && i.Brand.IsActive && i.Brand.IsAvailable
            && i.Brand.HubBrands.Any(m => m.HubId == hubId && m.IsActive && m.Hub.IsActive));

    public Task<List<MenuItem>> List() => items.MenuItems.AsNoTracking().Include(i => i.Brand)
        .Include(i => i.Category).OrderBy(i => i.Name).ToListAsync();
    public Task<List<Category>> Categories() => items.Categories.AsNoTracking().Where(c => c.IsActive)
        .OrderBy(c => c.Name).ToListAsync();
    public Task CreateMenuItem(MenuInput input) => Save(null, input);
    public Task UpdateMenuItem(int id, MenuInput input) => Save(id, input);

    private async Task Save(int? id, MenuInput input)
    {
        Validator.ValidateObject(input, new ValidationContext(input), true);
        if (decimal.Truncate(input.Price) != input.Price)
            throw new ValidationException("Enter a price in whole VND.");
        using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await items.Categories.AnyAsync(c => c.CategoryId == input.CategoryId && c.IsActive)
            || !await brands.Brands.AnyAsync(b => b.BrandId == input.BrandId && b.IsActive))
            throw new ValidationException("Choose an active brand and category.");
        var item = id.HasValue
            ? await items.MenuItems.SingleOrDefaultAsync(i => i.MenuItemId == id && i.IsActive)
                ?? throw new ValidationException("This dish is no longer active.")
            : db.MenuItems.Add(new MenuItem()).Entity;
        item.Name = input.Name.Trim();
        item.Description = input.Description?.Trim();
        item.BrandId = input.BrandId;
        item.CategoryId = input.CategoryId;
        item.Price = input.Price;
        item.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task SetAvailability(int id, bool available)
    {
        var updated = await items.MenuItems.Where(i => i.MenuItemId == id && i.IsActive)
            .ExecuteUpdateAsync(u => u.SetProperty(i => i.IsAvailable, available)
                .SetProperty(i => i.UpdatedAt, DateTime.UtcNow));
        if (updated == 0) throw new ValidationException("This dish is no longer active.");
    }

    public Task SoftDelete(int id) => db.Database.ExecuteSqlInterpolatedAsync($"EXEC dbo.usp_DeactivateMenuItem {id}");

    public async Task<CustomerHomeVm> Browse(int hubId, string category, string q)
    {
        var kitchens = await hubs.Hubs.Where(h => h.IsActive).OrderBy(h => h.HubId)
            .Select(h => new HubVm { Id = h.HubId, Name = h.Name, Address = h.Address,
                Capacity = h.KitchenCapacity, RainFlag = h.HeavyRainFlag,
                ActiveOrders = h.Orders.Count(o => o.Status == "CONFIRMED" || o.Status == "PREPARING") }).ToListAsync();
        var available = GetAvailableItems(hubId);
        var categories = await available.Select(i => i.Category.Name).Distinct().OrderBy(n => n).ToListAsync();
        if (!string.IsNullOrWhiteSpace(category) && category != "All") available = available.Where(i => i.Category.Name == category);
        if (!string.IsNullOrWhiteSpace(q)) available = available.Where(i => i.Name.Contains(q) || i.Brand.Name.Contains(q));
        return new CustomerHomeVm
        {
            Hubs = kitchens, SelectedHubId = hubId, SelectedCategory = category, SearchQuery = q,
            Categories = categories,
            Brands = await brands.Brands.Where(b => b.IsActive && b.IsAvailable &&
                b.HubBrands.Any(m => m.HubId == hubId && m.IsActive && m.Hub.IsActive))
                .Select(b => new BrandVm { Id = b.BrandId, Name = b.Name, Description = b.Description }).ToListAsync(),
            Foods = await available.OrderBy(i => i.Name).Select(i => new FoodVm {
                Id = i.MenuItemId, Name = i.Name, Category = i.Category.Name, BrandId = i.BrandId,
                BrandName = i.Brand.Name, Price = i.Price, Description = i.Description ?? "",
                ImageUrl = i.ImageUrl ?? "/images/pho.jpg" }).ToListAsync()
        };
    }
}
