using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;
using SaigonBite.Services.Payments;

namespace SaigonBite.Services.Orders;

public sealed record CurrentCustomer(int UserId, string DisplayName, CustomerType Type, string? DefaultAddress);

/// <summary>
/// Resolves the customer who is placing / managing orders.
/// NFR4: the customer id always comes from the server side (claims or session), never from a form field.
///
/// Login / registration (FR29) is a shared module that is not finished yet, so until it is:
///   1. if the user is signed in, the "NameIdentifier" claim is used;
///   2. otherwise the demo account chosen on the checkout page (stored in session) is used;
///   3. otherwise the "DemoCustomers:Local" login from appsettings.json.
/// Remove steps 2–3 once the real login is in place.
/// </summary>
public class CurrentCustomerProvider
{
    public const string SessionKey = "SB_DemoCustomerLogin";

    private readonly IHttpContextAccessor _http;
    private readonly SaigonBiteDbContext _db;
    private readonly IConfiguration _config;
    private CurrentCustomer? _cached;

    public CurrentCustomerProvider(IHttpContextAccessor http, SaigonBiteDbContext db, IConfiguration config)
    {
        _http = http;
        _db = db;
        _config = config;
    }

    public async Task<CurrentCustomer> GetAsync()
    {
        if (_cached != null) return _cached;

        var ctx = _http.HttpContext;
        var query = _db.Users.AsNoTracking()
            .Where(u => u.IsActive && (u.UserRole == "LOCAL" || u.UserRole == "TOURIST"));

        var claimId = ctx?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (ctx?.User.Identity?.IsAuthenticated == true && int.TryParse(claimId, out var userId))
        {
            query = query.Where(u => u.UserId == userId);
        }
        else
        {
            var login = ctx?.Session.GetString(SessionKey) ?? _config["DemoCustomers:Local"] ?? "demo.local";
            query = query.Where(u => u.LoginName == login);
        }

        var user = await query
            .Select(u => new
            {
                u.UserId,
                u.DisplayName,
                u.UserRole,
                LocalAddress = u.LocalCustomerProfile != null ? u.LocalCustomerProfile.DefaultAddress : null,
                TouristAddress = u.TouristProfile != null ? u.TouristProfile.DefaultAddress : null
            })
            .FirstOrDefaultAsync();

        if (user == null)
            throw new OrderRuleException(
                "No customer account found. Run Database/UC1_DemoCustomers.sql or sign in.",
                "Chưa có tài khoản khách hàng. Hãy chạy Database/UC1_DemoCustomers.sql hoặc đăng nhập.");

        _cached = new CurrentCustomer(
            user.UserId,
            user.DisplayName,
            user.UserRole == "TOURIST" ? CustomerType.Tourist : CustomerType.Local,
            user.LocalAddress ?? user.TouristAddress);
        return _cached;
    }

    /// <summary>Demo only: switch between the Local and Tourist demo accounts.</summary>
    public void UseDemoAccount(CustomerType type)
    {
        var login = type == CustomerType.Tourist
            ? _config["DemoCustomers:Tourist"] ?? "demo.tourist"
            : _config["DemoCustomers:Local"] ?? "demo.local";
        _http.HttpContext?.Session.SetString(SessionKey, login);
        _cached = null;
    }
}
