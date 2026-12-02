using Microsoft.Data.SqlClient;

namespace SaigonBite.Services;

/// <summary>A business-rule violation that should be shown to the customer (not a crash).</summary>
public class OrderRuleException : Exception
{
    public string MessageVi { get; }

    public OrderRuleException(string messageEn, string messageVi, Exception? inner = null)
        : base(messageEn, inner)
    {
        MessageVi = messageVi;
    }

    public string For(string lang) => lang == "VI" ? MessageVi : Message;

    /// <summary>
    /// Maps the THROW numbers raised by the stored procedures (usp_PlaceOrder, usp_EditPlacedOrder,
    /// usp_ChangeOrderStatus) to bilingual messages. Unknown SQL errors are rethrown by the caller.
    /// </summary>
    public static OrderRuleException? FromSql(SqlException ex) => ex.Number switch
    {
        50001 => new("Customer account not found or not allowed to order.", "Tài khoản khách hàng không tồn tại hoặc không được phép đặt hàng.", ex),
        50002 => new("This kitchen hub is not available.", "Bếp khu vực này hiện không hoạt động.", ex),
        50003 => new("Your order has no items.", "Đơn hàng chưa có món nào.", ex),
        50004 => new("Too many different dishes in one order (BR12).", "Đơn hàng có quá nhiều món khác nhau (BR12).", ex),
        50005 => new("Quantity per dish must be between 1 and 20 (BR12).", "Số lượng mỗi món phải từ 1 đến 20 (BR12).", ex),
        50006 => new("A dish is unavailable or not served by this hub (FR18).", "Có món đã hết hoặc không được bán ở bếp này (FR18).", ex),
        50007 => new("Subtotal must be at least 50,000 VND (BR1).", "Tạm tính phải từ 50.000 ₫ trở lên (BR1).", ex),
        50008 => new("Delivery distance must be greater than 0 and at most 8 km (BR2).", "Khoảng cách giao phải lớn hơn 0 và không quá 8 km (BR2).", ex),
        50009 => new("This hub is overloaded (≥ 90% load). Please choose another hub (BR8).", "Bếp đang quá tải (≥ 90%). Vui lòng chọn bếp khác (BR8).", ex),
        50010 => new("Voucher is invalid or expired (BR9).", "Mã giảm giá không hợp lệ hoặc đã hết hạn (BR9).", ex),
        50011 => new("Subtotal is below the voucher minimum (BR9).", "Tạm tính chưa đạt mức tối thiểu của mã giảm giá (BR9).", ex),
        50012 => new("This payment method is not allowed for your customer type (BR13).", "Phương thức thanh toán không áp dụng cho loại khách hàng của bạn (BR13).", ex),
        50013 => new("COD is limited to 1,000,000 VND. Please choose an online method (BR14).", "COD chỉ áp dụng cho đơn tối đa 1.000.000 ₫. Vui lòng chọn thanh toán online (BR14).", ex),
        50014 => new("Delivery address is required.", "Vui lòng nhập địa chỉ giao hàng.", ex),
        50015 => new("Delivery fee bands are misconfigured. Please contact the admin.", "Cấu hình phí giao hàng bị lỗi. Vui lòng liên hệ quản trị viên.", ex),
        50016 => new("Pricing configuration is invalid. Please contact the admin.", "Cấu hình giá bị lỗi. Vui lòng liên hệ quản trị viên.", ex),
        50020 or 50030 => new("Order not found.", "Không tìm thấy đơn hàng.", ex),
        50021 => new("Items can only be edited while the order is Placed (FR9).", "Chỉ sửa món được khi đơn còn ở trạng thái Đã đặt (FR9).", ex),
        50111 => new("VNPAY requires the original total and confirmed payment before fulfillment.", "VNPAY yêu cầu giữ nguyên tổng tiền và xác nhận thanh toán trước khi xử lý đơn.", ex),
        50031 => new("Account not found.", "Không tìm thấy tài khoản.", ex),
        50032 => new("This order does not belong to you.", "Đơn hàng này không thuộc về bạn.", ex),
        50034 => new("This order can no longer be cancelled (BR15/BR16).", "Đơn hàng này không thể hủy nữa (BR15/BR16).", ex),
        _ => null
    };
}
