using System.ComponentModel.DataAnnotations;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;

namespace SaigonBite.Services;

public class CheckoutInput
{
    public int HubId { get; set; }
    public Dictionary<int, int> Quantities { get; set; } = new();
    [Required, StringLength(250)] public string Address { get; set; } = "";
    [Range(typeof(decimal), "0.01", "8")] public decimal DistanceKm { get; set; }
    [Required, StringLength(20)] public string Payment { get; set; } = "COD";
    [StringLength(30)] public string? Voucher { get; set; }
}

public class CheckoutTotals
{
    public decimal SubtotalAmount { get; set; }
    public decimal QuietDiscount { get; set; }
    public decimal VoucherDiscount { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal RushSurcharge { get; set; }
    public decimal RainSurcharge { get; set; }
    public decimal RoundedTotal { get; set; }
}

public class CheckoutService(SaigonBiteDbContext db)
{
    private static SqlParameter Lines(CheckoutInput input)
    {
        var table = new DataTable();
        table.Columns.Add("MenuItemId", typeof(int));
        table.Columns.Add("Quantity", typeof(int));
        foreach (var (id, quantity) in input.Quantities.Where(q => q.Value != 0))
            table.Rows.Add(id, quantity);
        return new SqlParameter("@lines", SqlDbType.Structured) { TypeName = "dbo.OrderItemType", Value = table };
    }

    public async Task<CheckoutTotals> Preview(int customer, CheckoutInput input)
    {
        var rows = await db.Database.SqlQuery<CheckoutTotals>(
            $"EXEC dbo.usp_PreviewOrderPrice {customer}, {input.HubId}, {input.DistanceKm}, {input.Address}, {input.Payment}, {input.Voucher}, {Lines(input)}").ToListAsync();
        return rows.Single();
    }

    public async Task<int> Place(int customer, CheckoutInput input)
    {
        var id = new SqlParameter("@orderId", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"EXEC dbo.usp_PlaceOrder {customer}, {input.HubId}, {input.DistanceKm}, {input.Address}, {input.Payment}, {input.Voucher}, {Lines(input)}, {id} OUTPUT");
        return (int)id.Value;
    }
}
