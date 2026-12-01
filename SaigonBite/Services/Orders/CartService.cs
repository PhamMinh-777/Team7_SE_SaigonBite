using System.Text.Json;

namespace SaigonBite.Services.Orders;

public class CartLine
{
    public int MenuItemId { get; set; }
    public int Quantity { get; set; }
}

public class Cart
{
    /// <summary>A cart belongs to one kitchen hub, because prices and availability are per hub (FR1).</summary>
    public int? HubId { get; set; }
    public List<CartLine> Lines { get; set; } = new();
    public int ItemCount => Lines.Sum(l => l.Quantity);
}

/// <summary>Shopping cart kept in the session until the order is placed.</summary>
public class CartService
{
    private const string SessionKey = "SB_Cart";
    public const int MaxQuantityPerLine = 20;   // BR12 (final check is in usp_PlaceOrder)

    private readonly IHttpContextAccessor _http;

    public CartService(IHttpContextAccessor http)
    {
        _http = http;
    }

    private ISession? Session => _http.HttpContext?.Session;

    public Cart Get()
    {
        var json = Session?.GetString(SessionKey);
        if (string.IsNullOrEmpty(json)) return new Cart();
        try
        {
            return JsonSerializer.Deserialize<Cart>(json) ?? new Cart();
        }
        catch (JsonException)
        {
            return new Cart();
        }
    }

    private void Save(Cart cart) => Session?.SetString(SessionKey, JsonSerializer.Serialize(cart));

    /// <summary>Adds an item. Returns true when the cart was emptied because the hub changed.</summary>
    public bool Add(int hubId, int menuItemId, int quantity = 1)
    {
        var cart = Get();
        var hubChanged = cart.HubId.HasValue && cart.HubId != hubId && cart.Lines.Count > 0;
        if (cart.HubId != hubId)
        {
            cart = new Cart { HubId = hubId };
        }

        var line = cart.Lines.FirstOrDefault(l => l.MenuItemId == menuItemId);
        if (line == null)
            cart.Lines.Add(new CartLine { MenuItemId = menuItemId, Quantity = Math.Clamp(quantity, 1, MaxQuantityPerLine) });
        else
            line.Quantity = Math.Clamp(line.Quantity + quantity, 1, MaxQuantityPerLine);

        Save(cart);
        return hubChanged;
    }

    public void SetQuantity(int menuItemId, int quantity)
    {
        var cart = Get();
        var line = cart.Lines.FirstOrDefault(l => l.MenuItemId == menuItemId);
        if (line == null) return;
        if (quantity <= 0) cart.Lines.Remove(line);
        else line.Quantity = Math.Min(quantity, MaxQuantityPerLine);
        Save(cart);
    }

    public void Remove(int menuItemId) => SetQuantity(menuItemId, 0);

    public void Clear() => Session?.Remove(SessionKey);
}
