using System.Data;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Data;
using SaigonBite.Services.Payments;

namespace SaigonBite.Controllers;

[Route("payments/vnpay")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VnPayController(VnPayGateway gateway, SaigonBiteDbContext db, ILogger<VnPayController> log) : Controller
{
    [HttpGet("return")]
    public IActionResult Return()
    {
        var query = Request.Query;
        if (!gateway.Verify(query)) return BadRequest("Invalid VNPAY signature.");
        var success = query["vnp_ResponseCode"] == "00" && query["vnp_TransactionStatus"] == "00";
        TempData["Flash"] = success
            ? "VNPAY đã tiếp nhận thanh toán. Xem trạng thái xác nhận trong chi tiết đơn hàng."
            : "Thanh toán VNPAY chưa thành công. Vui lòng kiểm tra đơn hàng.";
        TempData["FlashType"] = success ? "info" : "warning";
        return RedirectToAction("Orders", "Customer", new { lang = "VI" });
    }

    [HttpGet("ipn")]
    public async Task<IActionResult> Ipn()
    {
        var query = Request.Query;
        if (!gateway.Verify(query)) return Reply("97", "Invalid signature");
        var reference = query["vnp_TxnRef"].ToString();
        if (!Guid.TryParseExact(reference, "N", out _)) return Reply("01", "Order not found");
        if (!long.TryParse(query["vnp_Amount"], NumberStyles.None, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
            return Reply("04", "Invalid amount");
        var response = query["vnp_ResponseCode"].ToString();
        var status = query["vnp_TransactionStatus"].ToString();
        var number = query["vnp_TransactionNo"].ToString();
        if (!IsCode(response) || !IsCode(status) || number.Length > 20 ||
            (response == "00" && status == "00" && string.IsNullOrWhiteSpace(number)))
            return Reply("99", "Invalid transaction data");

        try
        {
            await db.Database.OpenConnectionAsync();
            await using var cmd = db.Database.GetDbConnection().CreateCommand();
            cmd.CommandText = "dbo.usp_ConfirmVnPay";
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.Add(new SqlParameter("@TxnRef", SqlDbType.Char, 32) { Value = reference });
            cmd.Parameters.Add(new SqlParameter("@Amount", SqlDbType.BigInt) { Value = amount });
            cmd.Parameters.Add(new SqlParameter("@ResponseCode", SqlDbType.Char, 2) { Value = response });
            cmd.Parameters.Add(new SqlParameter("@TransactionStatus", SqlDbType.Char, 2) { Value = status });
            cmd.Parameters.Add(new SqlParameter("@TransactionNo", SqlDbType.VarChar, 20) { Value = number });
            return (await cmd.ExecuteScalarAsync()) switch
            {
                "00" => Reply("00", "Confirm success"),
                "01" => Reply("01", "Order not found"),
                "02" => Reply("02", "Order already confirmed"),
                "04" => Reply("04", "Invalid amount"),
                _ => Reply("99", "Unable to confirm")
            };
        }
        catch (SqlException ex)
        {
            log.LogError(ex, "VNPAY confirmation failed for {Reference}", reference);
            return Reply("99", "Unable to confirm");
        }
    }

    private static bool IsCode(string value) => value.Length == 2 && value.All(char.IsAsciiDigit);

    private static JsonResult Reply(string code, string message) =>
        new(new Dictionary<string, string> { ["RspCode"] = code, ["Message"] = message });
}
