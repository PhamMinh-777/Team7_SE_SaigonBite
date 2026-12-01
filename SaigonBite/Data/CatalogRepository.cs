using Microsoft.EntityFrameworkCore;
using SaigonBite.Models.Entities;

namespace SaigonBite.Data;

public interface IBrandRepository
{
    IQueryable<Brand> Brands { get; }
}
public interface IMenuItemRepository
{
    IQueryable<MenuItem> MenuItems { get; }
    IQueryable<Category> Categories { get; }
}
public interface IHubRepository
{
    IQueryable<Hub> Hubs { get; }
}

public sealed class CatalogRepository(SaigonBiteDbContext db) : IBrandRepository, IMenuItemRepository, IHubRepository
{
    public IQueryable<Brand> Brands => db.Brands;
    public IQueryable<MenuItem> MenuItems => db.MenuItems;
    public IQueryable<Category> Categories => db.Categories;
    public IQueryable<Hub> Hubs => db.Hubs;
}
