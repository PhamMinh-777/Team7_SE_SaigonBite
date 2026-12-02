# Thanh toán VNPAY Sandbox

SaigonBite dùng giao thức VNPAY PAY 2.1.0 trực tiếp từ ASP.NET Core. Cổng thanh toán xuất hiện trong checkout của khách nội địa. Đơn được định giá bởi SQL Server và được ghi nhận ở trạng thái thanh toán PENDING trước khi trình duyệt chuyển đến VNPAY.

## Cấu hình môi trường thử nghiệm

1. Sau khi cài schema của ứng dụng, chạy migration bổ sung trên đúng database mà ứng dụng đang kết nối. Với instance mặc định trong appsettings.json, chạy lệnh sau từ thư mục gốc dự án.

   ~~~powershell
   sqlcmd -S '.\MSSQLSERVER02' -d SaigonBiteDB -E -C -b -i SaigonBite/Data/Migrations/VnPay.sql
   ~~~

2. Khai báo ba biến môi trường cho tiến trình chạy ứng dụng. Dùng thông tin merchant Sandbox do VNPAY cấp. Có thể dùng kho secret của môi trường triển khai để lưu khóa.

   | Biến | Giá trị |
   | --- | --- |
   | VnPay__TmnCode | Mã website Sandbox |
   | VnPay__HashSecret | Khóa ký của website Sandbox |
   | VnPay__ReturnUrl | URL tuyệt đối của ứng dụng, ví dụ https://ten-mien-cua-ban.vn/payments/vnpay/return |

3. Đăng ký URL IPN với VNPAY cho cùng mã website, ví dụ https://ten-mien-cua-ban.vn/payments/vnpay/ipn. VNPAY cần truy cập được URL HTTPS này từ Internet. Khi chạy tại máy cá nhân, có thể cấu hình một địa chỉ HTTPS công khai chuyển tiếp về máy. Khởi động lại ứng dụng sau khi thay đổi cấu hình.

4. Chọn khách nội địa, thêm món vào giỏ, chọn VNPAY và đặt đơn. Sau khi thanh toán trên Sandbox, mở chi tiết đơn hàng để kiểm tra trạng thái. IPN có thể đến trước hoặc sau khi trình duyệt quay lại.

## Trạng thái giao dịch

- Return URL xác minh chữ ký và đưa khách về danh sách đơn. IPN xác minh chữ ký, mã website, mã tham chiếu và số tiền trước khi cập nhật dữ liệu.
- IPN thành công chuyển thanh toán sang PAID. VNPAY gửi lại cùng kết quả sẽ nhận mã 02 khi giao dịch đã được xử lý.
- IPN thất bại hủy đơn còn ở trạng thái PLACED và lưu mã phản hồi để đối soát. Khi thiếu IPN, thanh toán vẫn PENDING. Có thể đối chiếu TxnRef trong dbo.VnPayAttempts với cổng merchant.
- Hủy đơn đã thu tiền qua VNPAY chuyển thanh toán sang REVIEW. Merchant thực hiện hoàn tiền và đối soát trên cổng VNPAY. Tích hợp này bao gồm thanh toán PAY và IPN, hoàn tiền được xử lý thủ công.

Tham khảo [VNPAY PAY 2.1.0](https://sandbox.vnpayment.vn/apis/docs/thanh-toan-pay/pay.html) và [tài liệu xác thực IPN](https://vnpay.js.org/ipn/verify-ipn-call).
