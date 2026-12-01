using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;
using SaigonBite.Models.Entities;

namespace SaigonBite.Services;

public sealed class DeliveryService(SaigonBiteDbContext db)
{
    // FR21, FR27: never return another shipper's orders.
    public Task<List<Order>> OrdersAsync(int shipperId, bool history) => db.Orders.AsNoTracking()
        .Include(o => o.Hub).Include(o => o.Customer).Include(o => o.Payment)
        .Where(o => o.ShipperId == shipperId && (history
            ? o.Status == "DELIVERED" || o.Status == "FAILED"
            : o.Status == "READY" || o.Status == "OUT_FOR_DELIVERY"))
        .OrderByDescending(o => o.UpdatedAt).ToListAsync();

    public Task<List<OrderStatusHistory>> HistoryAsync(int shipperId) => db.OrderStatusHistories.AsNoTracking()
        .Include(h => h.Order).Include(h => h.ChangedByNavigation)
        .Where(h => h.Order.ShipperId == shipperId &&
            (h.Order.Status == "DELIVERED" || h.Order.Status == "FAILED"))
        .OrderByDescending(h => h.HistoryId).ToListAsync();

    public Task<List<DeliveryNote>> NotesAsync(int shipperId) => db.DeliveryNotes.AsNoTracking()
        .Include(n => n.Order)
        .Where(n => n.ShipperId == shipperId && n.Order.ShipperId == shipperId && n.NoteStatus != "DISCARDED")
        .OrderByDescending(n => n.UpdatedAt).ToListAsync();

    public Task<List<Order>> AssignmentQueueAsync() => db.Orders.AsNoTracking()
        .Include(o => o.Hub).Include(o => o.Shipper).Include(o => o.Customer).Include(o => o.Payment)
        .Where(o => o.Status == "READY" || o.Status == "OUT_FOR_DELIVERY" || o.Status == "FAILED")
        .OrderByDescending(o => o.UpdatedAt).ToListAsync();

    public Task<List<User>> AvailableShippersAsync() => db.Users.AsNoTracking()
        .Where(u => u.IsActive && u.UserRole == "SHIPPER" && u.ShipperProfile != null && u.ShipperProfile.IsAvailable)
        .OrderBy(u => u.DisplayName).ToListAsync();

    public Task<List<OrderStatusHistory>> FailedHistoryAsync() => db.OrderStatusHistories.AsNoTracking()
        .Where(h => h.ToStatus == "FAILED" && h.Order.Status == "FAILED").ToListAsync();

    // FR20, A-01: SQL procedure validates active admin, shipper and READY.
    public Task AssignAsync(int orderId, int shipperId, int adminId) => db.Database.ExecuteSqlInterpolatedAsync(
        $"EXEC dbo.usp_AssignShipper @OrderId={orderId}, @ShipperId={shipperId}, @AdminId={adminId}");

    // FR22-FR26, BR14-BR15: one transactional database operation.
    public Task TransitionAsync(int orderId, int shipperId, string status, bool cash = false, string? reason = null)
    {
        if (status is not ("OUT_FOR_DELIVERY" or "DELIVERED" or "FAILED"))
            throw new ArgumentException("Invalid delivery action.");
        if (status == "FAILED")
        {
            reason = "Customer unreachable" + (string.IsNullOrWhiteSpace(reason) ? "" : ": " + reason.Trim());
            if (reason.Length > 300) throw new ArgumentException("Failure reason is too long.");
        }
        else reason = null;
        return db.Database.ExecuteSqlInterpolatedAsync($"EXEC dbo.usp_ChangeOrderStatus @OrderId={orderId}, @NewStatus={status}, @ActorId={shipperId}, @Reason={reason}, @CodCollected={cash}");
    }

    // FR28, A-03: output parameter is used for both insert and update.
    public async Task SaveNoteAsync(int orderId, int shipperId, int? noteId, string? content)
    {
        content = content?.Trim();
        if (string.IsNullOrEmpty(content) || content.Length > 1000)
            throw new ArgumentException("Note must contain 1-1000 characters.");
        var id = new SqlParameter("@NoteId", SqlDbType.Int) { Direction = ParameterDirection.InputOutput, Value = (object?)noteId ?? DBNull.Value };
        await db.Database.ExecuteSqlRawAsync("EXEC dbo.usp_SaveDeliveryNote @OrderId, @ShipperId, @Content, @NoteId OUTPUT",
            new SqlParameter("@OrderId", orderId), new SqlParameter("@ShipperId", shipperId),
            new SqlParameter("@Content", SqlDbType.NVarChar, 1000) { Value = content }, id);
    }

    public Task DiscardNoteAsync(int noteId, int shipperId) => db.Database.ExecuteSqlInterpolatedAsync(
        $"EXEC dbo.usp_DiscardDeliveryNote @NoteId={noteId}, @ShipperId={shipperId}");
}
