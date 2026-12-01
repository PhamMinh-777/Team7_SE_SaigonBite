using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;
using SaigonBite.Models;

namespace SaigonBite.Services;

public class OrderHistoryService(SaigonBiteDbContext db)
{
    public async Task<List<OrderVm>> Read(int customerId, string? code = null, bool latest = false)
    {
        var query = db.Orders.AsNoTracking().Where(o => o.CustomerId == customerId);
        if (code != null) query = query.Where(o => o.OrderCode == code);
        query = query.OrderByDescending(o => o.OrderId);
        if (latest) query = query.Take(1);
        var orders = await query.Include(o => o.Hub).Include(o => o.OrderLines)
            .Include(o => o.OrderStatusHistories).ThenInclude(h => h.ChangedByNavigation)
            .AsSplitQuery().ToListAsync();
        return orders.Select(o => new OrderVm
        {
            Id = o.OrderCode, HubName = o.Hub.Name, Status = Status(o.Status),
            Address = o.DeliveryAddress, DistanceKm = (double)o.DistanceKm,
            PlacedDate = o.CreatedAt.ToString("yyyy-MM-dd"), PlacedTime = o.CreatedAt.ToString("HH:mm 'UTC'"),
            PaymentMethod = o.PaymentMethod, Pricing = new() { RoundedTotal = o.RoundedTotal },
            Items = o.OrderLines.OrderBy(l => l.OrderLineId).Select(l => new OrderItemVm
            {
                FoodId = l.MenuItemId, Name = l.ItemName, Quantity = l.Quantity, UnitPrice = l.UnitPrice
            }).ToList(),
            History = o.OrderStatusHistories.OrderBy(h => h.HistoryId).Select(h => new OrderStatusHistoryVm
            {
                Status = Status(h.ToStatus), Time = h.ChangedAt.ToString("yyyy-MM-dd HH:mm 'UTC'"),
                Actor = h.ChangedByNavigation.DisplayName
            }).ToList()
        }).ToList();
    }

    private static OrderStatus Status(string value) => Enum.Parse<OrderStatus>(value.Replace("_", ""), true);
}
