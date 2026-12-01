using SaigonBite.Models;

namespace SaigonBite.Services;

public static class UiSampleData
{
    public static List<HubVm> GetHubs() => new()
    {
        new HubVm { Id = 1, Name = "District 1 Hub", Address = "24 Nguyễn Thị Minh Khai, Đa Kao, District 1", Capacity = 40, ActiveOrders = 27, IsActive = true, RainFlag = false },
        new HubVm { Id = 2, Name = "Bình Thạnh Hub", Address = "188 Điện Biên Phủ, Ward 17, Bình Thạnh", Capacity = 30, ActiveOrders = 20, IsActive = true, RainFlag = false },
        new HubVm { Id = 3, Name = "Thủ Đức Hub", Address = "52 Võ Văn Ngân, Linh Chiểu, Thủ Đức", Capacity = 25, ActiveOrders = 5, IsActive = true, RainFlag = false },
        new HubVm { Id = 4, Name = "District 7 Hub", Address = "105 Nguyễn Thị Thập, Tân Phú, District 7", Capacity = 20, ActiveOrders = 19, IsActive = true, RainFlag = true }
    };

    public static List<BrandVm> GetBrands() => new()
    {
        new BrandVm { Id = 1, Name = "Saigon Noodles", Description = "Authentic Vietnamese noodles, slow-simmered broth.", HubIds = new() { 1, 2, 3 }, IsActive = true, Color = "#f97316" },
        new BrandVm { Id = 2, Name = "Rice Bowl", Description = "Comforting broken rice bowls with bold grilled flavors.", HubIds = new() { 1, 2 }, IsActive = true, Color = "#eab308" },
        new BrandVm { Id = 3, Name = "Fresh Drinks", Description = "Freshly brewed teas and Vietnamese iced coffee.", HubIds = new() { 1, 2, 3, 4 }, IsActive = true, Color = "#0ea5e9" },
        new BrandVm { Id = 4, Name = "Bánh Mì & Co.", Description = "Crisp baguettes with house-made pâté and herbs.", HubIds = new() { 1, 4 }, IsActive = true, Color = "#10b981" }
    };

    public static List<FoodVm> GetFoods() => new()
    {
        new FoodVm { Id = 1, Name = "Phở bò tái", Description = "Rare beef, slow-simmered broth, rice noodles & fresh herbs", Price = 65000, Category = "Noodles", BrandId = 1, BrandName = "Saigon Noodles", IsAvailable = true, IsActive = true, ImageUrl = "/images/pho.jpg" },
        new FoodVm { Id = 2, Name = "Cơm tấm sườn nướng", Description = "Grilled pork chop, broken rice, pickles & fish sauce", Price = 59000, Category = "Rice", BrandId = 2, BrandName = "Rice Bowl", IsAvailable = true, IsActive = true, ImageUrl = "/images/rice.jpg" },
        new FoodVm { Id = 3, Name = "Bún bò Huế", Description = "Spicy lemongrass beef broth with thick rice noodles", Price = 68000, Category = "Noodles", BrandId = 1, BrandName = "Saigon Noodles", IsAvailable = true, IsActive = true, ImageUrl = "/images/noodles.jpg" },
        new FoodVm { Id = 4, Name = "Trà đào cam sả", Description = "Peach tea with fresh orange and fragrant lemongrass", Price = 35000, Category = "Drinks", BrandId = 3, BrandName = "Fresh Drinks", IsAvailable = true, IsActive = true, ImageUrl = "/images/tea.jpg" },
        new FoodVm { Id = 5, Name = "Bánh mì thịt nướng", Description = "Grilled pork baguette with pickled vegetables & herbs", Price = 39000, Category = "Bánh mì", BrandId = 4, BrandName = "Bánh Mì & Co.", IsAvailable = true, IsActive = true, ImageUrl = "/images/banhmi.jpg" },
        new FoodVm { Id = 6, Name = "Cà phê sữa đá", Description = "Traditional Vietnamese iced coffee with condensed milk", Price = 29000, Category = "Drinks", BrandId = 3, BrandName = "Fresh Drinks", IsAvailable = false, IsActive = true, ImageUrl = "/images/coffee.jpg" }
    };

    public static List<VoucherVm> GetVouchers() => new()
    {
        new VoucherVm { Code = "SAIGON20", Type = "PERCENT", Value = 10, MaxDiscount = 30000, MinSubtotal = 100000, ValidFrom = DateTime.Today.AddDays(-10), ValidTo = DateTime.Today.AddDays(30), IsActive = true },
        new VoucherVm { Code = "HELLO10", Type = "FIXED", Value = 15000, MaxDiscount = null, MinSubtotal = 80000, ValidFrom = DateTime.Today.AddDays(-5), ValidTo = DateTime.Today.AddDays(20), IsActive = true },
        new VoucherVm { Code = "RAINYFREE", Type = "FIXED", Value = 10000, MaxDiscount = null, MinSubtotal = 120000, ValidFrom = DateTime.Today.AddDays(-20), ValidTo = DateTime.Today.AddDays(-1), IsActive = false }
    };

    public static List<string> GetShippers() => new() { "Lê Văn Hùng", "Trần Quốc Bảo", "Nguyễn Hoàng Long", "Phạm Minh Tuấn" };

    public static List<OrderVm> GetOrders() => new()
    {
        new OrderVm
        {
            Id = "#SB-10842",
            CustomerName = "Nguyễn Minh Anh",
            CustomerType = "Local",
            EmailOrPhone = "0903 123 456",
            Address = "227 Nguyễn Văn Cừ, District 5",
            DistanceKm = 3.2,
            HubId = 1,
            HubName = "District 1 Hub",
            Status = OrderStatus.Preparing,
            PaymentMethod = "MoMo",
            PlacedTime = "12:48",
            PlacedDate = DateTime.Today.ToString("yyyy-MM-dd"),
            ShipperName = "Lê Văn Hùng",
            Notes = "Ít hành, giao tại cổng chính.",
            Items = new()
            {
                new OrderItemVm { FoodId = 1, Name = "Phở bò tái", UnitPrice = 65000, Quantity = 2, ImageUrl = "/images/pho.jpg" },
                new OrderItemVm { FoodId = 4, Name = "Trà đào cam sả", UnitPrice = 35000, Quantity = 1, ImageUrl = "/images/tea.jpg" }
            },
            Pricing = new PriceBreakdownVm
            {
                SubtotalS = 165000,
                QuietDiscountQ = 0,
                VoucherDiscountV = 15000,
                DeliveryFeeD = 25000,
                RushHourR = 5000,
                RainSurchargeR2 = 0,
                RoundedTotal = 180000
            },
            History = new()
            {
                new OrderStatusHistoryVm { Status = OrderStatus.Placed, Time = "12:40", Actor = "Customer" },
                new OrderStatusHistoryVm { Status = OrderStatus.Confirmed, Time = "12:42", Actor = "Kitchen Staff" },
                new OrderStatusHistoryVm { Status = OrderStatus.Preparing, Time = "12:48", Actor = "Kitchen Staff" }
            }
        },
        new OrderVm
        {
            Id = "#SB-10841",
            CustomerName = "Trần Hoàng Nam",
            CustomerType = "Local",
            EmailOrPhone = "0988 456 789",
            Address = "45 Xô Viết Nghệ Tĩnh, Bình Thạnh",
            DistanceKm = 1.8,
            HubId = 2,
            HubName = "Bình Thạnh Hub",
            Status = OrderStatus.Ready,
            PaymentMethod = "COD",
            CashConfirmed = false,
            PlacedTime = "12:45",
            PlacedDate = DateTime.Today.ToString("yyyy-MM-dd"),
            ShipperName = "Lê Văn Hùng",
            Items = new()
            {
                new OrderItemVm { FoodId = 2, Name = "Cơm tấm sườn nướng", UnitPrice = 59000, Quantity = 2, ImageUrl = "/images/rice.jpg" }
            },
            Pricing = new PriceBreakdownVm { SubtotalS = 118000, DeliveryFeeD = 15000, RushHourR = 3000, RoundedTotal = 136000 },
            History = new()
            {
                new OrderStatusHistoryVm { Status = OrderStatus.Placed, Time = "12:30", Actor = "Customer" },
                new OrderStatusHistoryVm { Status = OrderStatus.Confirmed, Time = "12:32", Actor = "Kitchen Staff" },
                new OrderStatusHistoryVm { Status = OrderStatus.Preparing, Time = "12:36", Actor = "Kitchen Staff" },
                new OrderStatusHistoryVm { Status = OrderStatus.Ready, Time = "12:45", Actor = "Kitchen Staff" }
            }
        },
        new OrderVm
        {
            Id = "#SB-10840",
            CustomerName = "Emily Carter",
            CustomerType = "Tourist",
            EmailOrPhone = "emily.carter@mail.com",
            Address = "Lotte Hotel Saigon, Room 804, District 1",
            DistanceKm = 2.4,
            HubId = 1,
            HubName = "District 1 Hub",
            Status = OrderStatus.OutForDelivery,
            PaymentMethod = "PayPal",
            PlacedTime = "12:42",
            PlacedDate = DateTime.Today.ToString("yyyy-MM-dd"),
            ShipperName = "Lê Văn Hùng",
            Items = new()
            {
                new OrderItemVm { FoodId = 3, Name = "Bún bò Huế", UnitPrice = 68000, Quantity = 2, ImageUrl = "/images/noodles.jpg" },
                new OrderItemVm { FoodId = 5, Name = "Bánh mì thịt nướng", UnitPrice = 39000, Quantity = 1, ImageUrl = "/images/banhmi.jpg" }
            },
            Pricing = new PriceBreakdownVm { SubtotalS = 175000, DeliveryFeeD = 20000, RushHourR = 4000, RoundedTotal = 199000 },
            History = new()
            {
                new OrderStatusHistoryVm { Status = OrderStatus.Placed, Time = "12:20", Actor = "Tourist" },
                new OrderStatusHistoryVm { Status = OrderStatus.Confirmed, Time = "12:22", Actor = "Kitchen Staff" },
                new OrderStatusHistoryVm { Status = OrderStatus.Preparing, Time = "12:26", Actor = "Kitchen Staff" },
                new OrderStatusHistoryVm { Status = OrderStatus.Ready, Time = "12:38", Actor = "Kitchen Staff" },
                new OrderStatusHistoryVm { Status = OrderStatus.OutForDelivery, Time = "12:42", Actor = "Shipper" }
            }
        },
        new OrderVm
        {
            Id = "#SB-10839",
            CustomerName = "Phạm Đức Huy",
            CustomerType = "Local",
            EmailOrPhone = "0912 789 321",
            Address = "120 Võ Văn Ngân, Thủ Đức",
            DistanceKm = 1.5,
            HubId = 3,
            HubName = "Thủ Đức Hub",
            Status = OrderStatus.Placed,
            PaymentMethod = "VNPay",
            PlacedTime = "12:38",
            PlacedDate = DateTime.Today.ToString("yyyy-MM-dd"),
            Items = new()
            {
                new OrderItemVm { FoodId = 1, Name = "Phở bò tái", UnitPrice = 65000, Quantity = 3, ImageUrl = "/images/pho.jpg" }
            },
            Pricing = new PriceBreakdownVm { SubtotalS = 195000, QuietDiscountQ = 19500, DeliveryFeeD = 15000, RushHourR = 3000, RoundedTotal = 194000 },
            History = new()
            {
                new OrderStatusHistoryVm { Status = OrderStatus.Placed, Time = "12:38", Actor = "Customer" }
            }
        },
        new OrderVm
        {
            Id = "#SB-10838",
            CustomerName = "Vũ Ngọc Linh",
            CustomerType = "Local",
            EmailOrPhone = "0933 654 987",
            Address = "88 Nguyễn Gia Trí, Bình Thạnh",
            DistanceKm = 2.0,
            HubId = 2,
            HubName = "Bình Thạnh Hub",
            Status = OrderStatus.Delivered,
            PaymentMethod = "COD",
            CashConfirmed = true,
            PlacedTime = "11:55",
            PlacedDate = DateTime.Today.ToString("yyyy-MM-dd"),
            ShipperName = "Trần Quốc Bảo",
            Items = new()
            {
                new OrderItemVm { FoodId = 2, Name = "Cơm tấm sườn nướng", UnitPrice = 59000, Quantity = 3, ImageUrl = "/images/rice.jpg" }
            },
            Pricing = new PriceBreakdownVm { SubtotalS = 177000, DeliveryFeeD = 15000, RoundedTotal = 192000 },
            History = new()
            {
                new OrderStatusHistoryVm { Status = OrderStatus.Placed, Time = "11:20", Actor = "Customer" },
                new OrderStatusHistoryVm { Status = OrderStatus.Confirmed, Time = "11:22", Actor = "Kitchen Staff" },
                new OrderStatusHistoryVm { Status = OrderStatus.Preparing, Time = "11:27", Actor = "Kitchen Staff" },
                new OrderStatusHistoryVm { Status = OrderStatus.Ready, Time = "11:39", Actor = "Kitchen Staff" },
                new OrderStatusHistoryVm { Status = OrderStatus.OutForDelivery, Time = "11:42", Actor = "Shipper" },
                new OrderStatusHistoryVm { Status = OrderStatus.Delivered, Time = "11:55", Actor = "Shipper" }
            }
        }
    };

    public static List<DeliveryNoteVm> GetDeliveryNotes() => new()
    {
        new DeliveryNoteVm { Id = 1, OrderId = "#SB-10840", Text = "Khách du lịch yêu cầu gọi qua lễ tân khách sạn Lotte khi đến.", UpdatedAt = "12:43", IsFinalized = false },
        new DeliveryNoteVm { Id = 2, OrderId = "#SB-10838", Text = "Đã thu đủ 192.000 đ tiền mặt tại sảnh A.", UpdatedAt = "11:56", IsFinalized = true }
    };

    public static string FormatVnd(decimal amount) => string.Format(new System.Globalization.CultureInfo("vi-VN"), "{0:N0} ₫", amount);

    public static string StatusBadgeClass(OrderStatus status) => status switch
    {
        OrderStatus.Placed => "sb-badge sb-badge-info",
        OrderStatus.Confirmed => "sb-badge sb-badge-primary",
        OrderStatus.Preparing => "sb-badge sb-badge-warning",
        OrderStatus.Ready => "sb-badge sb-badge-success",
        OrderStatus.OutForDelivery => "sb-badge sb-badge-indigo",
        OrderStatus.Delivered => "sb-badge sb-badge-success",
        OrderStatus.Cancelled => "sb-badge sb-badge-muted",
        OrderStatus.Failed => "sb-badge sb-badge-danger",
        _ => "sb-badge"
    };

    public static string StatusLabel(OrderStatus status, string lang)
    {
        if (lang != "VI") return status switch
        {
            OrderStatus.OutForDelivery => "Out for Delivery",
            _ => status.ToString()
        };
        return status switch
        {
            OrderStatus.Placed => "Đã đặt",
            OrderStatus.Confirmed => "Đã xác nhận",
            OrderStatus.Preparing => "Đang chuẩn bị",
            OrderStatus.Ready => "Sẵn sàng giao",
            OrderStatus.OutForDelivery => "Đang giao",
            OrderStatus.Delivered => "Đã giao",
            OrderStatus.Cancelled => "Đã hủy",
            OrderStatus.Failed => "Giao thất bại",
            _ => status.ToString()
        };
    }

    public static string T(string en, string vi, string lang) => lang == "VI" ? vi : en;
}
