-- Run against the existing SaigonBiteDB with sqlcmd -b.
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF COL_LENGTH('dbo.Brands','IsAvailable') IS NULL
    ALTER TABLE dbo.Brands ADD IsAvailable BIT NOT NULL DEFAULT 1;
IF COL_LENGTH('dbo.Brands','UpdatedAt') IS NULL
BEGIN
    ALTER TABLE dbo.Brands ADD UpdatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME();
    -- Use the earliest audit information available in the original schema.
    EXEC(N'UPDATE dbo.Brands SET UpdatedAt=CreatedAt');
END;
IF COL_LENGTH('dbo.MenuItems','CreatedAt') IS NULL
BEGIN
    ALTER TABLE dbo.MenuItems ADD CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME();
    -- Use the earliest audit information available in the original schema.
    EXEC(N'UPDATE dbo.MenuItems SET CreatedAt=UpdatedAt');
END;
IF COL_LENGTH('dbo.KitchenStaffProfiles','Phone') IS NULL
    ALTER TABLE dbo.KitchenStaffProfiles ADD Phone VARCHAR(15) NULL;
GO
CREATE OR ALTER PROCEDURE dbo.usp_PlaceOrder
    @CustomerId    INT,
    @HubId         INT,
    @DistanceKm    DECIMAL(5,2),
    @DeliveryAddr  NVARCHAR(250),
    @PaymentMethod VARCHAR(20),
    @VoucherCode   VARCHAR(30) = NULL,
    @Items         dbo.OrderItemType READONLY,
    @OrderId       INT OUTPUT,
    @PreviewOnly   BIT = 0
AS
BEGIN
    SET NOCOUNT ON; SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRAN;

        DECLARE @placedAt DATETIMEOFFSET = SYSDATETIMEOFFSET();
        DECLARE @role VARCHAR(10), @now DATETIME2 = @placedAt AT TIME ZONE 'SE Asia Standard Time';
        DECLARE @minSub DECIMAL(14,4), @maxKm DECIMAL(14,4), @maxLines DECIMAL(14,4),
                @freeThr DECIMAL(14,4), @rainFee DECIMAL(14,4), @quietPct DECIMAL(14,4),
                @quietLoad DECIMAL(14,4), @blockLoad DECIMAL(14,4), @codLimit DECIMAL(14,4);
        SELECT @minSub    = ConfigValue FROM dbo.PricingConfig WITH (HOLDLOCK) WHERE ConfigKey='MIN_SUBTOTAL';
        SELECT @maxKm     = ConfigValue FROM dbo.PricingConfig WITH (HOLDLOCK) WHERE ConfigKey='MAX_DISTANCE_KM';
        SELECT @maxLines  = ConfigValue FROM dbo.PricingConfig WITH (HOLDLOCK) WHERE ConfigKey='MAX_LINES_PER_ORDER';
        SELECT @freeThr   = ConfigValue FROM dbo.PricingConfig WITH (HOLDLOCK) WHERE ConfigKey='FREE_DELIVERY_THRESHOLD';
        SELECT @rainFee   = ConfigValue FROM dbo.PricingConfig WITH (HOLDLOCK) WHERE ConfigKey='HEAVY_RAIN_SURCHARGE';
        SELECT @quietPct  = ConfigValue FROM dbo.PricingConfig WITH (HOLDLOCK) WHERE ConfigKey='QUIET_DISCOUNT_RATE';
        SELECT @quietLoad = ConfigValue FROM dbo.PricingConfig WITH (HOLDLOCK) WHERE ConfigKey='QUIET_LOAD_BELOW';
        SELECT @blockLoad = ConfigValue FROM dbo.PricingConfig WITH (HOLDLOCK) WHERE ConfigKey='BLOCK_LOAD_AT';
        SELECT @codLimit  = ConfigValue FROM dbo.PricingConfig WITH (HOLDLOCK) WHERE ConfigKey='COD_LIMIT';

        IF @minSub IS NULL OR @maxKm IS NULL OR @maxLines IS NULL OR @freeThr IS NULL
           OR @rainFee IS NULL OR @quietPct IS NULL OR @quietLoad IS NULL OR @blockLoad IS NULL OR @codLimit IS NULL
           OR @minSub < 50000 OR @maxKm <= 0 OR @maxKm > 8 OR @maxLines < 1 OR @maxLines <> FLOOR(@maxLines)
           OR @freeThr < 0 OR @rainFee < 0 OR @quietPct NOT BETWEEN 0 AND 1
           OR @quietLoad < 0 OR @blockLoad <= @quietLoad OR @blockLoad > 100 OR @codLimit < 0
            THROW 50016, 'Invalid pricing configuration.', 1;
        SELECT @role = UserRole FROM dbo.Users WITH (HOLDLOCK) WHERE UserId=@CustomerId AND IsActive=1;
        IF @role IS NULL OR @role NOT IN ('LOCAL','TOURIST') THROW 50001, 'Customer not found or not allowed to order.', 1;

        -- Valid hub
        IF NOT EXISTS (SELECT 1 FROM dbo.Hubs WITH (UPDLOCK,HOLDLOCK) WHERE HubId=@HubId AND IsActive=1)
            THROW 50002, 'Hub is not available.', 1;

        -- BR12: number of lines and quantity per line
        IF NOT EXISTS (SELECT 1 FROM @Items) THROW 50003, 'Order has no items.', 1;
        IF (SELECT COUNT(*) FROM @Items) > @maxLines THROW 50004, 'Too many lines in order (BR12).', 1;
        IF EXISTS (SELECT 1 FROM @Items WHERE Quantity < 1 OR Quantity > 20)
            THROW 50005, 'Quantity per line must be 1..20 (BR12).', 1;

        IF NULLIF(LTRIM(RTRIM(@DeliveryAddr)), N'') IS NULL
            THROW 50014, 'Delivery address is required.', 1;
        IF @DistanceKm IS NULL THROW 50008, 'Distance is required.', 1;
        -- FR18 / A-04: items must be available and their brand must be served by the hub
        SELECT m.MenuItemId, m.Name AS ItemName, b.Name AS BrandName,
               c.Name AS CategoryName, m.Price AS UnitPrice, i.Quantity
        INTO #priced
        FROM @Items i
        JOIN dbo.MenuItems m WITH (HOLDLOCK) ON m.MenuItemId=i.MenuItemId
        JOIN dbo.Brands b WITH (HOLDLOCK) ON b.BrandId=m.BrandId AND b.IsActive=1 AND b.IsAvailable=1
        JOIN dbo.Categories c WITH (HOLDLOCK) ON c.CategoryId=m.CategoryId AND c.IsActive=1
        JOIN dbo.HubBrands hb WITH (HOLDLOCK) ON hb.BrandId=m.BrandId AND hb.HubId=@HubId AND hb.IsActive=1
        WHERE m.IsActive=1 AND m.IsAvailable=1;
        IF (SELECT COUNT(*) FROM #priced) <> (SELECT COUNT(*) FROM @Items)
            THROW 50006, 'An item is unavailable or not served by this hub.', 1;
        DECLARE @subtotal DECIMAL(12,0) = (SELECT SUM(UnitPrice * Quantity) FROM #priced);
        IF @subtotal < @minSub THROW 50007, 'Subtotal below minimum (BR1).', 1;
        IF @DistanceKm <= 0 OR @DistanceKm > @maxKm THROW 50008, 'Distance out of coverage (BR2).', 1;

        -- BR8: hub overload protection (lock the hub row to avoid races – E3)
        DECLARE @load DECIMAL(12,2);
        SELECT @HubId = HubId FROM dbo.Hubs WITH (UPDLOCK, HOLDLOCK) WHERE HubId=@HubId;
        SET @load = dbo.fn_HubLoadPercent(@HubId);
        IF @load >= @blockLoad THROW 50009, 'Hub is overloaded – choose another hub (BR8).', 1;

        -- BR3 + BR6: delivery fee (0 for first 2 km, 8,000/km for 2-4 km, 7,000/km for 4-8 km)
        DECLARE @baseFee DECIMAL(12,0), @fee DECIMAL(12,0);
        SET @baseFee = CASE
            WHEN @DistanceKm <= 2 THEN 0
            WHEN @DistanceKm <= 4 THEN CAST(ROUND((@DistanceKm - 2) * 8000, 0) AS DECIMAL(12,0))
            ELSE CAST(ROUND(2 * 8000 + (@DistanceKm - 4) * 7000, 0) AS DECIMAL(12,0))
        END;
        DECLARE @rushRate DECIMAL(5,4) = dbo.fn_RushRate(CAST(@now AS TIME));
        DECLARE @heavyRain BIT = (SELECT HeavyRainFlag FROM dbo.Hubs WHERE HubId=@HubId);
        DECLARE @rain DECIMAL(12,0) = CASE WHEN @heavyRain=1
                                           THEN @rainFee ELSE 0 END;

        -- BR7: Quiet Kitchen discount
        DECLARE @qRate DECIMAL(5,4) = CASE WHEN @load < @quietLoad THEN @quietPct ELSE 0 END;
        DECLARE @quiet DECIMAL(24,8), @rush DECIMAL(24,8);

        -- BR9/BR10: voucher
        DECLARE @vId INT = NULL, @vDisc DECIMAL(24,8);
        DECLARE @vType VARCHAR(10), @vVal DECIMAL(12,2), @vCap DECIMAL(12,0), @vMin DECIMAL(12,0);
        IF @VoucherCode IS NOT NULL
        BEGIN
            SELECT @vId=VoucherId, @vType=VoucherType, @vVal=Value, @vCap=MaxDiscount, @vMin=MinSubtotal
            FROM dbo.Vouchers WITH (HOLDLOCK)
            WHERE Code=@VoucherCode AND IsActive=1
              AND (ValidFrom IS NULL OR @now >= ValidFrom) AND (ValidTo IS NULL OR @now <= ValidTo);
            IF @vId IS NULL THROW 50010, 'Voucher invalid or expired.', 1;
            IF @subtotal < @vMin THROW 50011, 'Subtotal below voucher minimum (BR9).', 1;
        END
        DECLARE @raw DECIMAL(24,8), @rounded DECIMAL(12,0);
        SELECT @quiet=Quiet,@vDisc=Discount,@fee=Fee,@rush=Rush,@raw=RawTotal,@rounded=RoundedTotal
        FROM dbo.fn_OrderPrice(@subtotal,@qRate,@vType,@vVal,@vCap,@baseFee,@freeThr,@rushRate,@rain);

        -- BR13 / BR14: payment method by customer type + COD limit
        IF NOT EXISTS (SELECT 1 FROM dbo.PaymentMethods WITH (HOLDLOCK)
                       WHERE MethodCode=@PaymentMethod AND IsActive=1
                         AND ((@role='LOCAL' AND AllowLocal=1) OR (@role='TOURIST' AND AllowTourist=1)))
            THROW 50012, 'Payment method not allowed for this customer type (BR13).', 1;
        IF @PaymentMethod='COD' AND @rounded > @codLimit
            THROW 50013, 'COD limit exceeded (BR14).', 1;

        IF @PreviewOnly=1
        BEGIN
            SET @OrderId=NULL;
            COMMIT;
            SELECT @subtotal AS SubtotalAmount, @fee AS DeliveryFee, @rush AS RushSurcharge,
                   @rain AS RainSurcharge, @quiet AS QuietDiscount, @vDisc AS VoucherDiscount,
                   @raw AS RawTotal, @rounded AS RoundedTotal;
            RETURN;
        END;
        -- Save the order
        INSERT dbo.Orders (CustomerId, HubId, Status, DeliveryAddress, DistanceKm, SubtotalAmount,
                           DeliveryFee, RushSurcharge, RainSurcharge, QuietDiscount, QuietRate,
                           VoucherId, VoucherDiscount, RawTotal, RoundedTotal, HubLoadAtOrder, PaymentMethod,
                           CreatedAt, HeavyRainSnapshot, RushRateSnapshot, BaseDeliveryFeeSnapshot, FreeDeliveryThresholdSnapshot, MinSubtotalSnapshot, MaxLinesSnapshot, CodLimitSnapshot,
                           VoucherTypeSnapshot, VoucherValueSnapshot, VoucherMaxDiscountSnapshot, VoucherMinSubtotalSnapshot)
        VALUES (@CustomerId, @HubId, 'PLACED', @DeliveryAddr, @DistanceKm, @subtotal,
                @fee, @rush, @rain, @quiet, @qRate, @vId, @vDisc, @raw, @rounded, @load, @PaymentMethod,
                SWITCHOFFSET(@placedAt,'+00:00'), @heavyRain, @rushRate, @baseFee, @freeThr, @minSub, @maxLines, @codLimit, @vType, @vVal, @vCap, @vMin);
        SET @OrderId = SCOPE_IDENTITY();

        INSERT dbo.OrderLines (OrderId, MenuItemId, ItemName, BrandName, CategoryName, UnitPrice, Quantity)
        SELECT @OrderId, MenuItemId, ItemName, BrandName, CategoryName, UnitPrice, Quantity
        FROM #priced;

        INSERT dbo.Payments (OrderId, Method, Amount, Status, PaidAt)
        SELECT @OrderId, @PaymentMethod, @rounded,
               CASE WHEN pm.IsOnline=1 THEN 'PAID' ELSE 'PENDING' END,
               CASE WHEN pm.IsOnline=1 THEN SYSUTCDATETIME() END
        FROM dbo.PaymentMethods pm WHERE pm.MethodCode=@PaymentMethod;

        INSERT dbo.OrderStatusHistory (OrderId, FromStatus, ToStatus, ChangedBy, Reason)
        VALUES (@OrderId, NULL, 'PLACED', @CustomerId, N'Order placed');

        COMMIT;
        -- Return the price breakdown to the UI (the UI must not recalculate prices)
        SELECT OrderId, OrderCode, SubtotalAmount, DeliveryFee, RushSurcharge, RainSurcharge,
               QuietDiscount, VoucherDiscount, RawTotal, RoundedTotal
        FROM dbo.Orders WHERE OrderId=@OrderId;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;     -- NFR5: leave no partial orders behind
        THROW;
    END CATCH
END;
GO
CREATE OR ALTER PROCEDURE dbo.usp_EditPlacedOrder
    @OrderId INT, @CustomerId INT, @Items dbo.OrderItemType READONLY
AS
BEGIN
    SET NOCOUNT ON; SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRAN;
        DECLARE @lockHub INT, @lockedHub INT;
        SELECT @lockHub=HubId FROM dbo.Orders WHERE OrderId=@OrderId;
        SELECT @lockedHub=HubId FROM dbo.Hubs WITH (UPDLOCK,HOLDLOCK) WHERE HubId=@lockHub;
        DECLARE @st VARCHAR(20), @qRate DECIMAL(5,4), @vId INT, @fee DECIMAL(12,0),
                @rush DECIMAL(24,8), @rushRate DECIMAL(5,4), @rain DECIMAL(12,0), @pm VARCHAR(20), @hub INT;
        SELECT @st=Status, @qRate=QuietRate, @vId=VoucherId, @rushRate=RushRateSnapshot, @rain=RainSurcharge,
               @pm=PaymentMethod, @hub=HubId
        FROM dbo.Orders WITH (UPDLOCK) WHERE OrderId=@OrderId AND CustomerId=@CustomerId;
        IF NOT EXISTS (SELECT 1 FROM dbo.Users WITH (HOLDLOCK) WHERE UserId=@CustomerId AND IsActive=1 AND UserRole IN ('LOCAL','TOURIST'))
            THROW 50001, 'Customer not found or inactive.', 1;
        IF @st IS NULL THROW 50020, 'Order not found.', 1;
        IF @st <> 'PLACED' THROW 50021, 'Order can only be edited in Placed state (FR9).', 1;
        IF NOT EXISTS (SELECT 1 FROM @Items) THROW 50003, 'Order has no items.', 1;
        IF EXISTS (SELECT 1 FROM @Items WHERE Quantity<1 OR Quantity>20) THROW 50005,'Quantity per line must be 1..20.',1;

        IF (SELECT COUNT(*) FROM @Items) > (SELECT MaxLinesSnapshot FROM dbo.Orders WHERE OrderId=@OrderId)
            THROW 50004, 'Too many lines in order (BR12).', 1;
        -- Existing items keep their old price; new items use the current price; new items must be available and served by the hub
        IF EXISTS (SELECT 1 FROM @Items i
                   WHERE NOT EXISTS (SELECT 1 FROM dbo.OrderLines ol WHERE ol.OrderId=@OrderId AND ol.MenuItemId=i.MenuItemId AND ol.Quantity>=i.Quantity)
                     AND NOT EXISTS (SELECT 1 FROM dbo.MenuItems m WITH (HOLDLOCK)
                                     JOIN dbo.HubBrands hb WITH (HOLDLOCK) ON hb.BrandId=m.BrandId AND hb.HubId=@hub AND hb.IsActive=1
                                     JOIN dbo.Brands b WITH (HOLDLOCK) ON b.BrandId=m.BrandId AND b.IsActive=1 AND b.IsAvailable=1
                                     JOIN dbo.Categories c WITH (HOLDLOCK) ON c.CategoryId=m.CategoryId AND c.IsActive=1
                                     JOIN dbo.Hubs h WITH (HOLDLOCK) ON h.HubId=hb.HubId AND h.IsActive=1
                                     WHERE m.MenuItemId=i.MenuItemId AND m.IsActive=1 AND m.IsAvailable=1))
            THROW 50006, 'An added item is unavailable.', 1;

        SELECT MenuItemId, Quantity INTO #new FROM @Items;
        DECLARE @keep TABLE (MenuItemId INT PRIMARY KEY, UnitPrice DECIMAL(12,0), ItemName NVARCHAR(150), BrandName NVARCHAR(100), CategoryName NVARCHAR(80));
        INSERT @keep SELECT MenuItemId, UnitPrice, ItemName, BrandName, CategoryName FROM dbo.OrderLines WHERE OrderId=@OrderId;

        DELETE dbo.OrderLines WHERE OrderId=@OrderId;
        INSERT dbo.OrderLines (OrderId, MenuItemId, ItemName, BrandName, CategoryName, UnitPrice, Quantity)
        SELECT @OrderId, m.MenuItemId, COALESCE(k.ItemName,m.Name), COALESCE(k.BrandName,b.Name), COALESCE(k.CategoryName,c.Name), ISNULL(k.UnitPrice, m.Price), n.Quantity
        FROM #new n
        JOIN dbo.MenuItems m ON m.MenuItemId=n.MenuItemId
        JOIN dbo.Brands b ON b.BrandId=m.BrandId
        JOIN dbo.Categories c ON c.CategoryId=m.CategoryId
        LEFT JOIN @keep k ON k.MenuItemId=n.MenuItemId;

        DECLARE @sub DECIMAL(12,0) = (SELECT SUM(LineTotal) FROM dbo.OrderLines WHERE OrderId=@OrderId);
        DECLARE @minSub DECIMAL(14,4) = (SELECT MinSubtotalSnapshot FROM dbo.Orders WHERE OrderId=@OrderId);
        DECLARE @freeThr DECIMAL(14,4) = (SELECT FreeDeliveryThresholdSnapshot FROM dbo.Orders WHERE OrderId=@OrderId);
        DECLARE @codLimit DECIMAL(14,4) = (SELECT CodLimitSnapshot FROM dbo.Orders WHERE OrderId=@OrderId);
        IF @sub < @minSub THROW 50007, 'Subtotal below minimum (BR1).', 1;

        DECLARE @baseFee DECIMAL(12,0), @t VARCHAR(10), @v DECIMAL(12,2),
                @cap DECIMAL(12,0), @mn DECIMAL(12,0);
        SELECT @baseFee=BaseDeliveryFeeSnapshot, @t=VoucherTypeSnapshot, @v=VoucherValueSnapshot,
               @cap=VoucherMaxDiscountSnapshot, @mn=VoucherMinSubtotalSnapshot
        FROM dbo.Orders WHERE OrderId=@OrderId;
        IF @vId IS NOT NULL AND @sub<@mn THROW 50011, 'Subtotal below voucher minimum (BR9).', 1;
        DECLARE @quiet DECIMAL(24,8), @vDisc DECIMAL(24,8), @raw DECIMAL(24,8), @rounded DECIMAL(12,0);
        SELECT @quiet=Quiet,@vDisc=Discount,@fee=Fee,@rush=Rush,@raw=RawTotal,@rounded=RoundedTotal
        FROM dbo.fn_OrderPrice(@sub,@qRate,@t,@v,@cap,@baseFee,@freeThr,@rushRate,@rain);
        IF @pm='COD' AND @rounded > @codLimit THROW 50013, 'COD limit exceeded (BR14).', 1;

        UPDATE dbo.Orders SET SubtotalAmount=@sub, DeliveryFee=@fee, RushSurcharge=@rush, QuietDiscount=@quiet,
               VoucherDiscount=@vDisc, RawTotal=@raw, RoundedTotal=@rounded, UpdatedAt=SYSUTCDATETIME()
        WHERE OrderId=@OrderId;
        UPDATE dbo.Payments SET Amount=@rounded WHERE OrderId=@OrderId;
        COMMIT;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT>0 ROLLBACK; THROW;
    END CATCH
END;
GO
CREATE OR ALTER PROCEDURE dbo.usp_DeactivateBrand @BrandId INT
AS
BEGIN
    SET XACT_ABORT ON; BEGIN TRAN;
    UPDATE dbo.Brands     SET IsActive=0, UpdatedAt=SYSUTCDATETIME() WHERE BrandId=@BrandId;
    UPDATE dbo.MenuItems  SET IsActive=0, IsAvailable=0, UpdatedAt=SYSUTCDATETIME() WHERE BrandId=@BrandId;
    UPDATE dbo.HubBrands  SET IsActive=0 WHERE BrandId=@BrandId;
    COMMIT;
END;
GO
COMMIT;
