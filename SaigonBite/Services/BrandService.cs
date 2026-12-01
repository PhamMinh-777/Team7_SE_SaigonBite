using System.ComponentModel.DataAnnotations;
using System.Data;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;
using SaigonBite.Models.Entities;

namespace SaigonBite.Services;

public class BrandInput
{
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [StringLength(500)] public string? Description { get; set; }
    public bool IsAvailable { get; set; } = true;
    public int[] HubIds { get; set; } = [];
}

public class BrandService(SaigonBiteDbContext db, IBrandRepository brands, IHubRepository hubs)
{
    public Task<List<Brand>> List() => brands.Brands.AsNoTracking().Include(b => b.HubBrands)
        .OrderBy(b => b.Name).ToListAsync();

    public Task<List<Hub>> ActiveHubs() => hubs.Hubs.AsNoTracking().Where(h => h.IsActive)
        .OrderBy(h => h.Name).ToListAsync();

    public Task CreateBrand(BrandInput input) => Save(null, input);
    public Task UpdateBrand(int id, BrandInput input) => Save(id, input);

    private async Task Save(int? id, BrandInput input)
    {
        Validator.ValidateObject(input, new ValidationContext(input), true);
        using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var brand = id.HasValue
            ? await brands.Brands.Include(b => b.HubBrands).SingleOrDefaultAsync(b => b.BrandId == id && b.IsActive)
                ?? throw new ValidationException("This brand is no longer active.")
            : db.Brands.Add(new Brand()).Entity;
        brand.Name = input.Name.Trim();
        brand.Description = input.Description?.Trim() ?? "";
        brand.IsAvailable = input.IsAvailable;
        brand.UpdatedAt = DateTime.UtcNow;
        await AssignToHubs(brand, input.HubIds.ToHashSet());
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private async Task AssignToHubs(Brand brand, HashSet<int> selected)
    {
        if (await hubs.Hubs.CountAsync(h => h.IsActive && selected.Contains(h.HubId)) != selected.Count)
            throw new ValidationException("Choose active kitchen hubs.");
        foreach (var mapping in brand.HubBrands)
            mapping.IsActive = selected.Remove(mapping.HubId);
        foreach (int hubId in selected)
            brand.HubBrands.Add(new HubBrand { HubId = hubId, IsActive = true });
    }

    public Task SoftDeleteBrand(int id) =>
        db.Database.ExecuteSqlInterpolatedAsync($"EXEC dbo.usp_DeactivateBrand {id}");
}
