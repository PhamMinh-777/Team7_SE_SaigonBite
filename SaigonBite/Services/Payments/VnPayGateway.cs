using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace SaigonBite.Services.Payments;

public sealed class VnPayGateway(IConfiguration configuration)
{
    private string Terminal => configuration["VnPay:TmnCode"] ?? "";
    private string Secret => configuration["VnPay:HashSecret"] ?? "";
    private string ReturnUrl => configuration["VnPay:ReturnUrl"] ?? "";
    private string Endpoint => configuration["VnPay:PaymentUrl"] ?? "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Terminal) && !string.IsNullOrWhiteSpace(Secret)
        && Uri.TryCreate(ReturnUrl, UriKind.Absolute, out var callback)
        && (callback.Scheme == "https" || callback.Scheme == "http" && callback.IsLoopback)
        && Uri.TryCreate(Endpoint, UriKind.Absolute, out var endpoint) && endpoint.Scheme == "https";

    public string PaymentUrl(string reference, decimal amount, string ip, string lang)
    {
        var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));
        var values = new Dictionary<string, string>
        {
            ["vnp_Version"] = "2.1.0", ["vnp_Command"] = "pay", ["vnp_TmnCode"] = Terminal,
            ["vnp_Amount"] = (amount * 100).ToString("0", CultureInfo.InvariantCulture),
            ["vnp_CreateDate"] = now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
            ["vnp_ExpireDate"] = now.AddMinutes(15).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
            ["vnp_CurrCode"] = "VND", ["vnp_IpAddr"] = ip, ["vnp_Locale"] = lang == "VI" ? "vn" : "en",
            ["vnp_OrderInfo"] = $"Thanh toan don hang {reference}", ["vnp_OrderType"] = "other",
            ["vnp_ReturnUrl"] = ReturnUrl, ["vnp_TxnRef"] = reference
        };
        var query = Encode(values);
        return $"{Endpoint}?{query}&vnp_SecureHash={Convert.ToHexString(Sign(query))}";
    }

    public bool Verify(IQueryCollection query)
    {
        if (!IsConfigured || query["vnp_TmnCode"] != Terminal || query["vnp_SecureHash"].Count != 1)
            return false;
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, values) in query)
        {
            if (!key.StartsWith("vnp_", StringComparison.OrdinalIgnoreCase)) continue;
            if (!key.StartsWith("vnp_", StringComparison.Ordinal)) return false;
            if (values.Count != 1) return false;
            if (key is not ("vnp_SecureHash" or "vnp_SecureHashType") && !string.IsNullOrEmpty(values[0]))
                fields.Add(key, values[0]!);
        }
        var hash = query["vnp_SecureHash"].ToString();
        return hash.Length == 128 && hash.All(Uri.IsHexDigit)
            && CryptographicOperations.FixedTimeEquals(Convert.FromHexString(hash), Sign(Encode(fields)));
    }

    private byte[] Sign(string value) =>
        HMACSHA512.HashData(Encoding.UTF8.GetBytes(Secret), Encoding.UTF8.GetBytes(value));

    private static string Encode(Dictionary<string, string> values) => string.Join("&",
        values.OrderBy(pair => pair.Key, StringComparer.Ordinal)
              .Select(pair => $"{WebUtility.UrlEncode(pair.Key)}={WebUtility.UrlEncode(pair.Value)}"));
}
