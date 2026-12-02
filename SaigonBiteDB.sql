/* =====================================================================
   SaigonBite – Cloud-Kitchen Food Delivery Management System
   Database: SaigonBiteDB (Microsoft SQL Server 2019+)
   Design source: Team F7 – SE Report Part 2 (sections 2.2, 2.4, 2.5)

   Revised to align with report FR9, FR18, FR28, NFR4–NFR6.
   Fresh installation only. Existing databases require a separate migration.
   Online payment is SIMULATED: successful online checkout is assumed;
   edit adjusts simulated amount. Real gateway settlement requires application integration.
   Existing items retain original names/prices; newly added items use current prices.
   Quantity increases require current availability. Roles are immutable.
   Application must authenticate actor IDs, verify registration and trusted distance,
   enforce repository access, and execute payment strategies; SQL does not replace MVC.
   File structure:
     0. Create database
     1. Reference / configuration tables (enums, config, bands, transitions)
     2. Users & profiles (Users, LocalCustomerProfiles, TouristProfiles, ...)
     3. Hubs, Brands, Categories, MenuItems, HubBrands, Vouchers
     4. Orders, OrderLines, Payments, OrderStatusHistory, Delivery
     5. Indexes
     6. Functions / Views
     7. Stored procedures (usp_PlaceOrder, usp_EditPlacedOrder, usp_CancelOrder,
        usp_ChangeOrderStatus, usp_AssignShipper, reports R1 and R2)
     8. Seed data

   ===================================================================== */

IF DB_ID(N'SaigonBiteDB') IS NULL CREATE DATABASE SaigonBiteDB;
GO
USE SaigonBiteDB;
GO
-- FRESH INSTALL ONLY: execute in an empty database. Not an in-place migration.

/* =====================================================================
   1. REFERENCE / CONFIGURATION TABLES
   ===================================================================== */

-- Order statuses (state diagram 2.3.4)
CREATE TABLE dbo.OrderStatuses (
    StatusCode   VARCHAR(20)  NOT NULL PRIMARY KEY,
    Description  NVARCHAR(100) NOT NULL,
    IsTerminal   BIT NOT NULL DEFAULT 0
);

-- Valid state-transition matrix (BR15) – enforced at the DB level, not only in the UI
CREATE TABLE dbo.OrderTransitions (
    FromStatus VARCHAR(20) NOT NULL REFERENCES dbo.OrderStatuses(StatusCode),
    ToStatus   VARCHAR(20) NOT NULL REFERENCES dbo.OrderStatuses(StatusCode),
    ActorRole  VARCHAR(10) NOT NULL
        CHECK (ActorRole IN ('CUSTOMER','KITCHEN','SHIPPER','ADMIN')),
    CONSTRAINT PK_OrderTransitions PRIMARY KEY (FromStatus, ToStatus, ActorRole)
);

-- Payment methods and which customer types may use them (FR7, BR13)
CREATE TABLE dbo.PaymentMethods (
    MethodCode     VARCHAR(20)  NOT NULL PRIMARY KEY,   -- COD, MOMO, VNPAY, APPLEPAY, PAYPAL
    DisplayName    NVARCHAR(50) NOT NULL,
    IsOnline       BIT NOT NULL,
    AllowLocal     BIT NOT NULL,
    AllowTourist   BIT NOT NULL,
    IsActive       BIT NOT NULL DEFAULT 1
);

-- Tunable business parameters (BR1, BR2, BR5, BR6, BR7, BR8, BR11, BR12, BR14)
CREATE TABLE dbo.PricingConfig (
    ConfigKey   VARCHAR(50)    NOT NULL PRIMARY KEY,
    ConfigValue DECIMAL(14,4)  NOT NULL,
    Note        NVARCHAR(200)  NULL
);

-- BR3: delivery fee bands by distance
CREATE TABLE dbo.DeliveryFeeBands (
    BandId  INT IDENTITY(1,1) PRIMARY KEY,
    MinKm   DECIMAL(5,2) NOT NULL,      -- exclusive lower bound : MinKm <  d
    MaxKm   DECIMAL(5,2) NOT NULL,      -- inclusive upper bound : d <= MaxKm
    Fee     DECIMAL(12,0) NOT NULL CHECK (Fee >= 0),
    CONSTRAINT CK_FeeBand CHECK (MaxKm > MinKm)
);

-- BR4: rush-hour windows
CREATE TABLE dbo.RushHourWindows (
    WindowId  INT IDENTITY(1,1) PRIMARY KEY,
    StartTime TIME NOT NULL,
    EndTime   TIME NOT NULL,
    Surcharge DECIMAL(12,0) NOT NULL CHECK (Surcharge BETWEEN 0 AND 100), -- percentage of delivery fee
    IsActive  BIT NOT NULL DEFAULT 1,
    CONSTRAINT CK_Rush CHECK (EndTime > StartTime)
);
GO

/* =====================================================================
   2. USERS & PROFILES  (section 2.4.3.1)
   ===================================================================== */
CREATE TABLE dbo.Users (
    UserId        INT IDENTITY(1,1) PRIMARY KEY,
    LoginName     NVARCHAR(100) NOT NULL,
    PasswordHash  VARBINARY(256) NOT NULL,          -- salted hash (NFR4), never plain text
    PasswordSalt  VARBINARY(64)  NOT NULL,
    DisplayName   NVARCHAR(100) NOT NULL,
    UserRole      VARCHAR(10)   NOT NULL
        CHECK (UserRole IN ('LOCAL','TOURIST','ADMIN','KITCHEN','SHIPPER')),
    IsActive      BIT NOT NULL DEFAULT 1,
    CreatedAt     DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_Users_LoginName UNIQUE (LoginName)
);

CREATE TABLE dbo.LocalCustomerProfiles (
    UserId         INT PRIMARY KEY REFERENCES dbo.Users(UserId),
    Phone          VARCHAR(15) NOT NULL,
    PhoneVerified  BIT NOT NULL DEFAULT 0,
    DefaultAddress NVARCHAR(250) NULL,
    CONSTRAINT CK_LocalPhone CHECK (DATALENGTH(Phone)=10 AND Phone COLLATE Latin1_General_100_BIN2
        LIKE '0[35789][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]'),
    CONSTRAINT UQ_LocalPhone UNIQUE (Phone)
);

CREATE TABLE dbo.TouristProfiles (
    UserId         INT PRIMARY KEY REFERENCES dbo.Users(UserId),
    PassportNo     VARCHAR(20)   NOT NULL,
    Nationality    NVARCHAR(60)  NOT NULL,
    Email          NVARCHAR(150) NOT NULL,
    EmailVerified  BIT NOT NULL DEFAULT 0,
    DefaultAddress NVARCHAR(250) NULL,
    CONSTRAINT CK_TouristEmail CHECK (Email LIKE '%_@_%._%'),
    CONSTRAINT CK_TouristPassport CHECK (DATALENGTH(PassportNo) BETWEEN 6 AND 9
        AND PassportNo COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^A-Za-z0-9]%'
        AND DATALENGTH(RTRIM(PassportNo))=DATALENGTH(PassportNo)),
    CONSTRAINT UQ_TouristPassport UNIQUE (PassportNo)
);

CREATE TABLE dbo.ShipperProfiles (
    UserId      INT PRIMARY KEY REFERENCES dbo.Users(UserId),
    Phone       VARCHAR(15) NOT NULL,
    IsAvailable BIT NOT NULL DEFAULT 1
);

CREATE TABLE dbo.KitchenStaffProfiles (
    UserId INT PRIMARY KEY REFERENCES dbo.Users(UserId),
    HubId  INT NOT NULL,           -- FK added after the Hubs table is created
    Phone  VARCHAR(15) NULL
);
GO

/* =====================================================================
   3. HUBS, BRANDS, MENU, VOUCHERS
   ===================================================================== */
CREATE TABLE dbo.Hubs (
    HubId           INT IDENTITY(1,1) PRIMARY KEY,
    Name            NVARCHAR(100) NOT NULL,
    Address         NVARCHAR(250) NOT NULL,
    Latitude        DECIMAL(9,6) NULL,
    Longitude       DECIMAL(9,6) NULL,
    KitchenCapacity INT NOT NULL CHECK (KitchenCapacity > 0),   -- E1: capacity <= 0 -> reject
    HeavyRainFlag   BIT NOT NULL DEFAULT 0,                     -- FR31 / BR5
    IsActive        BIT NOT NULL DEFAULT 1,                     -- soft-delete (NFR6)
    CONSTRAINT UQ_Hubs_Name UNIQUE (Name)
);
ALTER TABLE dbo.KitchenStaffProfiles
    ADD CONSTRAINT FK_KitchenStaff_Hub FOREIGN KEY (HubId) REFERENCES dbo.Hubs(HubId);

CREATE TABLE dbo.Brands (
    BrandId     INT IDENTITY(1,1) PRIMARY KEY,
    Name        NVARCHAR(100) NOT NULL,
    Description NVARCHAR(500) NOT NULL,
    LogoUrl     NVARCHAR(300) NULL,
    IsAvailable BIT NOT NULL DEFAULT 1,
    UpdatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    IsActive    BIT NOT NULL DEFAULT 1,
    CreatedAt   DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_Brands_Name UNIQUE (Name)
);

CREATE TABLE dbo.HubBrands (              -- which brands a hub operates (Assign Brand to Hubs)
    HubId      INT NOT NULL REFERENCES dbo.Hubs(HubId),
    BrandId    INT NOT NULL REFERENCES dbo.Brands(BrandId),
    AssignedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    IsActive   BIT NOT NULL DEFAULT 1,
    CONSTRAINT PK_HubBrands PRIMARY KEY (HubId, BrandId)
);

CREATE TABLE dbo.Categories (
    CategoryId INT IDENTITY(1,1) PRIMARY KEY,
    Name       NVARCHAR(80) NOT NULL,
    IsActive   BIT NOT NULL DEFAULT 1,
    CONSTRAINT UQ_Categories_Name UNIQUE (Name)
);

CREATE TABLE dbo.MenuItems (
    MenuItemId  INT IDENTITY(1,1) PRIMARY KEY,
    BrandId     INT NOT NULL REFERENCES dbo.Brands(BrandId),
    CategoryId  INT NOT NULL REFERENCES dbo.Categories(CategoryId),
    Name        NVARCHAR(150) NOT NULL,
    Description NVARCHAR(500) NULL,
    ImageUrl    NVARCHAR(300) NULL,
    CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    Price       DECIMAL(12,0) NOT NULL CHECK (Price > 0),
    IsAvailable BIT NOT NULL DEFAULT 1,   -- currently offered or temporarily sold out (Toggle Item Availability)
    IsActive    BIT NOT NULL DEFAULT 1,   -- record still in use, or soft-deleted
    UpdatedAt   DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_MenuItem_Brand_Name UNIQUE (BrandId, Name)
);

CREATE TABLE dbo.Vouchers (
    VoucherId   INT IDENTITY(1,1) PRIMARY KEY,
    Code        VARCHAR(30) NOT NULL,
    VoucherType VARCHAR(10) NOT NULL CHECK (VoucherType IN ('PERCENT','FIXED')),
    Value       DECIMAL(12,2) NOT NULL CHECK (Value > 0),
    MaxDiscount DECIMAL(12,0) NULL,                -- cap (BR9) – applies to PERCENT vouchers
    MinSubtotal DECIMAL(12,0) NOT NULL DEFAULT 0,
    ValidFrom   DATETIME2(0) NULL,
    ValidTo     DATETIME2(0) NULL,
    IsActive    BIT NOT NULL DEFAULT 1,
    CONSTRAINT UQ_Vouchers_Code UNIQUE (Code),
    CONSTRAINT CK_Voucher_Dates CHECK (ValidTo IS NULL OR ValidFrom IS NULL OR ValidTo >= ValidFrom),
    CONSTRAINT CK_Voucher_Amounts CHECK (MinSubtotal >= 0 AND (MaxDiscount IS NULL OR MaxDiscount >= 0)),
    CONSTRAINT CK_Voucher_Percent CHECK (VoucherType <> 'PERCENT' OR Value <= 100)
);
GO

/* =====================================================================
   4. ORDERS, PAYMENTS, HISTORY, DELIVERY
   ===================================================================== */
CREATE TABLE dbo.Orders (
    OrderId          INT IDENTITY(10001,1) PRIMARY KEY,
    OrderCode        AS (CONCAT('KSB-', OrderId)) PERSISTED,
    CustomerId       INT NOT NULL REFERENCES dbo.Users(UserId),
    HubId            INT NOT NULL REFERENCES dbo.Hubs(HubId),
    ShipperId        INT NULL REFERENCES dbo.Users(UserId),
    Status           VARCHAR(20) NOT NULL DEFAULT 'PLACED' REFERENCES dbo.OrderStatuses(StatusCode),
    -- Address and distance snapshot
    DeliveryAddress  NVARCHAR(250) NOT NULL,
    DistanceKm       DECIMAL(5,2) NOT NULL CHECK (DistanceKm > 0 AND DistanceKm <= 8),  -- BR2
    -- Pricing snapshot (PriceSnapshot in the class diagram)
    SubtotalAmount   DECIMAL(12,0) NOT NULL CHECK (SubtotalAmount >= 50000),            -- BR1
    DeliveryFee      DECIMAL(12,0) NOT NULL DEFAULT 0,
    RushSurcharge    DECIMAL(24,8) NOT NULL DEFAULT 0,
    RainSurcharge    DECIMAL(12,0) NOT NULL DEFAULT 0,
    QuietDiscount    DECIMAL(24,8) NOT NULL DEFAULT 0,
    QuietRate        DECIMAL(5,4)  NOT NULL DEFAULT 0,   -- rate applied at order time (reused when editing)
    VoucherId        INT NULL REFERENCES dbo.Vouchers(VoucherId),
    VoucherDiscount  DECIMAL(24,8) NOT NULL DEFAULT 0,
    RawTotal         DECIMAL(24,8) NOT NULL,
    RoundedTotal     DECIMAL(12,0) NOT NULL CHECK (RoundedTotal >= 0 AND RoundedTotal % 1000 = 0), -- BR11
    HeavyRainSnapshot BIT NOT NULL,
    RushRateSnapshot DECIMAL(5,4) NOT NULL CHECK (RushRateSnapshot BETWEEN 0 AND 1),
    BaseDeliveryFeeSnapshot DECIMAL(12,0) NOT NULL,
    FreeDeliveryThresholdSnapshot DECIMAL(14,4) NOT NULL,
    MinSubtotalSnapshot DECIMAL(14,4) NOT NULL,
    MaxLinesSnapshot INT NOT NULL,
    CodLimitSnapshot DECIMAL(14,4) NOT NULL,
    VoucherTypeSnapshot VARCHAR(10) NULL,
    VoucherValueSnapshot DECIMAL(12,2) NULL,
    VoucherMaxDiscountSnapshot DECIMAL(12,0) NULL,
    VoucherMinSubtotalSnapshot DECIMAL(12,0) NULL,
    HubLoadAtOrder   DECIMAL(12,2) NULL,                  -- hub load (%) when the order was accepted
    PaymentMethod    VARCHAR(20) NOT NULL REFERENCES dbo.PaymentMethods(MethodCode),
    CreatedAt        DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt        DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    RowVer           ROWVERSION
);

CREATE TABLE dbo.OrderLines (
    OrderLineId  INT IDENTITY(1,1) PRIMARY KEY,
    OrderId      INT NOT NULL REFERENCES dbo.Orders(OrderId),
    MenuItemId   INT NOT NULL REFERENCES dbo.MenuItems(MenuItemId),
    -- Snapshot (section 2.4.3.2): old orders stay readable after menu changes or soft-deletes
    ItemName     NVARCHAR(150) NOT NULL,
    BrandName    NVARCHAR(100) NOT NULL,
    CategoryName NVARCHAR(80)  NOT NULL,
    UnitPrice    DECIMAL(12,0) NOT NULL CHECK (UnitPrice > 0),
    Quantity     INT NOT NULL CHECK (Quantity BETWEEN 1 AND 20),    -- BR12 (max 20 per line)
    LineTotal    AS (UnitPrice * Quantity) PERSISTED,
    CONSTRAINT UQ_OrderLine UNIQUE (OrderId, MenuItemId)
);

CREATE TABLE dbo.Payments (
    PaymentId   INT IDENTITY(1,1) PRIMARY KEY,
    OrderId     INT NOT NULL UNIQUE REFERENCES dbo.Orders(OrderId),
    Method      VARCHAR(20) NOT NULL REFERENCES dbo.PaymentMethods(MethodCode),
    Amount      DECIMAL(12,0) NOT NULL CHECK (Amount >= 0),
    Status      VARCHAR(15) NOT NULL
        CHECK (Status IN ('PENDING','PAID','REFUNDED','REVIEW')),  -- REVIEW: Failed order awaiting admin review (A-02)
    GatewayRef  VARCHAR(100) NULL,
    PaidAt      DATETIME2(0) NULL,
    RefundedAt  DATETIME2(0) NULL
);

CREATE TABLE dbo.OrderStatusHistory (
    HistoryId  BIGINT IDENTITY(1,1) PRIMARY KEY,
    OrderId    INT NOT NULL REFERENCES dbo.Orders(OrderId),
    FromStatus VARCHAR(20) NULL REFERENCES dbo.OrderStatuses(StatusCode),
    ToStatus   VARCHAR(20) NOT NULL REFERENCES dbo.OrderStatuses(StatusCode),
    ChangedBy  INT NOT NULL REFERENCES dbo.Users(UserId),
    Reason     NVARCHAR(300) NULL,
    ChangedAt  DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME()
);

-- UC3: draft delivery notes (CRUD – A-03): DRAFT can be edited/discarded, FINALIZED is preserved
CREATE TABLE dbo.DeliveryNotes (
    NoteId      INT IDENTITY(1,1) PRIMARY KEY,
    OrderId     INT NOT NULL REFERENCES dbo.Orders(OrderId),
    ShipperId   INT NOT NULL REFERENCES dbo.Users(UserId),
    Content     NVARCHAR(1000) NOT NULL,
    NoteStatus  VARCHAR(10) NOT NULL DEFAULT 'DRAFT'
        CHECK (NoteStatus IN ('DRAFT','FINALIZED','DISCARDED')),
    CreatedAt   DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt   DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME()
);

-- FR24: COD cash collection must be confirmed before Delivered
CREATE TABLE dbo.CashCollectionRecords (
    CollectionId INT IDENTITY(1,1) PRIMARY KEY,
    OrderId      INT NOT NULL UNIQUE REFERENCES dbo.Orders(OrderId),
    ShipperId    INT NOT NULL REFERENCES dbo.Users(UserId),
    Amount       DECIMAL(12,0) NOT NULL CHECK (Amount >= 0),
    IsConfirmed  BIT NOT NULL DEFAULT 0,
    CollectedAt  DATETIME2(0) NOT NULL DEFAULT SYSUTCDATETIME()
);
GO

/* =====================================================================
   5. INDEXES (NFR1 – Performance)
   ===================================================================== */
CREATE INDEX IX_Orders_Customer      ON dbo.Orders(CustomerId, CreatedAt DESC);
CREATE INDEX IX_Orders_Hub_Status    ON dbo.Orders(HubId, Status) INCLUDE (CreatedAt);
CREATE INDEX IX_Orders_Shipper       ON dbo.Orders(ShipperId, Status) WHERE ShipperId IS NOT NULL;
CREATE INDEX IX_Orders_CreatedAt     ON dbo.Orders(CreatedAt) INCLUDE (Status, PaymentMethod, RoundedTotal);
CREATE INDEX IX_OrderLines_Order     ON dbo.OrderLines(OrderId);
CREATE INDEX IX_History_Order        ON dbo.OrderStatusHistory(OrderId, ChangedAt);
CREATE INDEX IX_MenuItems_Brand      ON dbo.MenuItems(BrandId, IsActive, IsAvailable);
CREATE INDEX IX_DeliveryNotes_Order  ON dbo.DeliveryNotes(OrderId, ShipperId);
GO

/* =====================================================================
   6. FUNCTIONS / VIEWS
   ===================================================================== */
-- Load = (Confirmed + Preparing) / capacity * 100   (UC-B step 6)
CREATE FUNCTION dbo.fn_HubLoadPercent (@HubId INT)
RETURNS DECIMAL(12,2)
AS
BEGIN
    DECLARE @active INT, @cap INT;
    SELECT @cap = KitchenCapacity FROM dbo.Hubs WHERE HubId = @HubId;
    SELECT @active = COUNT(*) FROM dbo.Orders
     WHERE HubId = @HubId AND Status IN ('CONFIRMED','PREPARING');
    RETURN CASE WHEN ISNULL(@cap,0) = 0 THEN 0
                ELSE CAST(@active * 100.0 / @cap AS DECIMAL(12,2)) END;
END;
GO

CREATE VIEW dbo.vw_HubLoad AS
SELECT h.HubId, h.Name, h.KitchenCapacity, h.HeavyRainFlag, h.IsActive,
       dbo.fn_HubLoadPercent(h.HubId) AS LoadPercent,
       CASE WHEN dbo.fn_HubLoadPercent(h.HubId) <  30 THEN 'QUIET'
            WHEN dbo.fn_HubLoadPercent(h.HubId) >= 90 THEN 'OVERLOADED'
            ELSE 'NORMAL' END AS LoadBand
FROM dbo.Hubs h;
GO

/* =====================================================================
   7. STORED PROCEDURES
   ===================================================================== */
CREATE TYPE dbo.OrderItemType AS TABLE (
    MenuItemId INT NOT NULL PRIMARY KEY,
    Quantity   INT NOT NULL
);
GO

/* ---------- usp_PlaceOrder: pricing BR1–BR14 (single source of truth) ---------- */
CREATE FUNCTION dbo.fn_RushRate(@LocalTime TIME)
RETURNS DECIMAL(5,4)
AS
BEGIN
    RETURN ISNULL((SELECT MAX(Surcharge)*0.01 FROM dbo.RushHourWindows
                   WHERE IsActive=1 AND @LocalTime >= StartTime AND @LocalTime < EndTime),0);
END;
GO

-- Placement and edits both use these rules. Edits pass the original rates and fees.
CREATE FUNCTION dbo.fn_OrderPrice(
    @subtotal DECIMAL(12,0), @quietRate DECIMAL(5,4), @voucherType VARCHAR(10),
    @voucherValue DECIMAL(12,2), @voucherCap DECIMAL(12,0), @baseFee DECIMAL(12,0),
    @freeThreshold DECIMAL(14,4), @rushRate DECIMAL(5,4), @rain DECIMAL(12,0))
RETURNS TABLE
AS RETURN (
    SELECT q.Quiet, v.Discount, q.Fee, r.Rush, t.RawTotal,
           CAST(ROUND(t.RawTotal,-3) AS DECIMAL(12,0)) AS RoundedTotal
    FROM (VALUES (@subtotal*@quietRate, CASE WHEN @subtotal>=@freeThreshold THEN 0 ELSE @baseFee END)) q(Quiet,Fee)
    CROSS APPLY (VALUES (@subtotal-q.Quiet, q.Fee*@rushRate)) r(Food,Rush)
    CROSS APPLY (VALUES (CASE @voucherType WHEN 'PERCENT' THEN r.Food*@voucherValue*0.01
                                           WHEN 'FIXED' THEN @voucherValue ELSE 0 END)) d(Discount)
    CROSS APPLY (SELECT CAST(MIN(val) AS DECIMAL(24,8)) AS Discount FROM (VALUES (r.Food),(d.Discount),
                 (CASE WHEN @voucherType='PERCENT' THEN @voucherCap END)) caps(val)) v
    CROSS APPLY (VALUES (CAST(r.Food-v.Discount+q.Fee+r.Rush+@rain AS DECIMAL(24,8)))) t(RawTotal)
);
GO

CREATE PROCEDURE dbo.usp_PlaceOrder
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

        -- BR3 + BR6: delivery fee
        DECLARE @baseFee DECIMAL(12,0), @fee DECIMAL(12,0);
        IF (SELECT COUNT(*) FROM dbo.DeliveryFeeBands WITH (HOLDLOCK)
            WHERE @DistanceKm > MinKm AND @DistanceKm <= MaxKm) <> 1
            THROW 50015, 'Missing or overlapping delivery fee bands.', 1;
        SELECT @baseFee=Fee FROM dbo.DeliveryFeeBands WITH (HOLDLOCK)
            WHERE @DistanceKm > MinKm AND @DistanceKm <= MaxKm;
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

/* ---------- usp_EditPlacedOrder: only in PLACED state, keeps original price snapshot (FR9) ---------- */
CREATE PROCEDURE dbo.usp_EditPlacedOrder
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

/* ---------- usp_ChangeOrderStatus: BR15 – validate transition + record history ---------- */
CREATE PROCEDURE dbo.usp_ChangeOrderStatus
    @OrderId INT, @NewStatus VARCHAR(20), @ActorId INT,
    @Reason NVARCHAR(300) = NULL, @CodCollected BIT = 0
AS
BEGIN
    SET NOCOUNT ON; SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRAN;
        DECLARE @lockHub INT, @lockedHub INT;
        SELECT @lockHub=HubId FROM dbo.Orders WHERE OrderId=@OrderId;
        SELECT @lockedHub=HubId FROM dbo.Hubs WITH (UPDLOCK,HOLDLOCK) WHERE HubId=@lockHub;
        DECLARE @from VARCHAR(20), @cust INT, @shipper INT, @pm VARCHAR(20), @total DECIMAL(12,0),
                @uRole VARCHAR(10), @actorRole VARCHAR(10);
        SELECT @from=Status, @cust=CustomerId, @shipper=ShipperId, @pm=PaymentMethod, @total=RoundedTotal
        FROM dbo.Orders WITH (UPDLOCK) WHERE OrderId=@OrderId;
        IF @from IS NULL THROW 50030, 'Order not found.', 1;

        SELECT @uRole = UserRole FROM dbo.Users WHERE UserId=@ActorId AND IsActive=1;
        SET @actorRole = CASE WHEN @uRole IN ('LOCAL','TOURIST') THEN 'CUSTOMER' ELSE @uRole END;
        IF @actorRole IS NULL THROW 50031, 'Actor not found.', 1;
        IF @actorRole='CUSTOMER' AND @cust<>@ActorId THROW 50032, 'Not your order.', 1;
        IF @actorRole='SHIPPER'  AND ISNULL(@shipper,0)<>@ActorId THROW 50033, 'Order not assigned to this shipper.', 1;
        IF @actorRole='KITCHEN' AND NOT EXISTS (
            SELECT 1 FROM dbo.KitchenStaffProfiles k JOIN dbo.Orders o ON o.HubId=k.HubId
            WHERE k.UserId=@ActorId AND o.OrderId=@OrderId)
            THROW 50037, 'Kitchen staff cannot access this hub order.', 1;

        IF NOT EXISTS (SELECT 1 FROM dbo.OrderTransitions
                       WHERE FromStatus=@from AND ToStatus=@NewStatus AND ActorRole=@actorRole)
            THROW 50034, 'Invalid order state transition (BR15).', 1;

        IF @actorRole='KITCHEN' AND @NewStatus='CANCELLED' AND NULLIF(LTRIM(RTRIM(@Reason)),N'') IS NULL
            THROW 50038, 'Kitchen rejection requires a reason.', 1;

        -- Ready -> Out for Delivery requires an assigned shipper (A-01)
        IF @NewStatus='OUT_FOR_DELIVERY' AND @shipper IS NULL
            THROW 50035, 'Assign a shipper first (A-01).', 1;

        -- FR24: COD cash collection must be confirmed before Delivered
        IF @NewStatus='DELIVERED' AND @pm='COD'
        BEGIN
            IF ISNULL(@CodCollected,0)=0 THROW 50036, 'COD cash collection must be confirmed (BR14).', 1;
            INSERT dbo.CashCollectionRecords (OrderId, ShipperId, Amount, IsConfirmed)
            VALUES (@OrderId, @ActorId, @total, 1);
            UPDATE dbo.Payments SET Status='PAID', PaidAt=SYSUTCDATETIME() WHERE OrderId=@OrderId;
        END

        -- Cancellation: simulated 100% refund for online-paid orders (FR10)
        IF @NewStatus='CANCELLED'
            UPDATE dbo.Payments SET Status='REFUNDED', RefundedAt=SYSUTCDATETIME()
            WHERE OrderId=@OrderId AND Status='PAID' AND Method IN
                  (SELECT MethodCode FROM dbo.PaymentMethods WHERE IsOnline=1);

        -- A-02: Failed order -> awaits admin review, no refund yet
        IF @NewStatus='FAILED'
            UPDATE dbo.Payments SET Status='REVIEW' WHERE OrderId=@OrderId AND Status='PAID';

        UPDATE dbo.Orders SET Status=@NewStatus, UpdatedAt=SYSUTCDATETIME() WHERE OrderId=@OrderId;
        INSERT dbo.OrderStatusHistory (OrderId, FromStatus, ToStatus, ChangedBy, Reason)
        VALUES (@OrderId, @from, @NewStatus, @ActorId, @Reason);

        -- Finalize draft notes when the order ends (A-03)
        IF @NewStatus IN ('DELIVERED','FAILED')
            UPDATE dbo.DeliveryNotes SET NoteStatus='FINALIZED', UpdatedAt=SYSUTCDATETIME()
            WHERE OrderId=@OrderId AND ShipperId=@ActorId AND NoteStatus='DRAFT';
        COMMIT;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT>0 ROLLBACK; THROW;
    END CATCH
END;
GO

/* ---------- usp_CancelOrder (FR10) – customers may cancel only from PLACED/CONFIRMED ---------- */
CREATE PROCEDURE dbo.usp_CancelOrder @OrderId INT, @ActorId INT, @Reason NVARCHAR(300) = NULL
AS
    EXEC dbo.usp_ChangeOrderStatus @OrderId=@OrderId, @NewStatus='CANCELLED',
                                   @ActorId=@ActorId, @Reason=@Reason;
GO

/* ---------- usp_AssignShipper (FR20, A-01): admin only, order must be READY ---------- */
CREATE PROCEDURE dbo.usp_AssignShipper @OrderId INT, @ShipperId INT, @AdminId INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserId=@AdminId AND UserRole='ADMIN' AND IsActive=1)
        THROW 50040, 'Only an admin can assign shippers.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.ShipperProfiles sp JOIN dbo.Users u ON u.UserId=sp.UserId
                   WHERE sp.UserId=@ShipperId AND sp.IsAvailable=1 AND u.IsActive=1 AND u.UserRole='SHIPPER')
        THROW 50041, 'Shipper not available.', 1;
    UPDATE dbo.Orders SET ShipperId=@ShipperId, UpdatedAt=SYSUTCDATETIME()
    WHERE OrderId=@OrderId AND Status='READY';
    IF @@ROWCOUNT=0 THROW 50042, 'Order must be in Ready state.', 1;
END;
GO

/* ---------- Soft-delete (A2 / NFR6) ---------- */
CREATE PROCEDURE dbo.usp_DeactivateMenuItem @MenuItemId INT
AS
    UPDATE dbo.MenuItems SET IsActive=0, IsAvailable=0, UpdatedAt=SYSUTCDATETIME()
    WHERE MenuItemId=@MenuItemId;      -- OrderLines keep their snapshot
GO
CREATE PROCEDURE dbo.usp_DeactivateBrand @BrandId INT
AS
BEGIN
    SET XACT_ABORT ON; BEGIN TRAN;
    UPDATE dbo.Brands     SET IsActive=0, UpdatedAt=SYSUTCDATETIME() WHERE BrandId=@BrandId;
    UPDATE dbo.MenuItems  SET IsActive=0, IsAvailable=0, UpdatedAt=SYSUTCDATETIME() WHERE BrandId=@BrandId;
    UPDATE dbo.HubBrands  SET IsActive=0 WHERE BrandId=@BrandId;
    COMMIT;
END;
GO

/* ---------- R1: Revenue by brand category & payment method (FR32) ---------- */
CREATE PROCEDURE dbo.usp_Report_Revenue @From DATE, @To DATE, @HubId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF @From IS NULL OR @To IS NULL OR @From>@To OR @To='99991231' THROW 50060, 'Invalid report date range.', 1;
    -- By payment method (excluding Cancelled and Failed)
    SELECT o.PaymentMethod, COUNT(*) AS Orders, SUM(o.RoundedTotal) AS Revenue
    FROM dbo.Orders o
    WHERE o.Status NOT IN ('CANCELLED','FAILED')
      AND o.CreatedAt >= @From AND o.CreatedAt < DATEADD(DAY,1,@To)
      AND (@HubId IS NULL OR o.HubId=@HubId)
    GROUP BY o.PaymentMethod;

    -- By brand / category (based on OrderLines snapshot)
    SELECT ol.BrandName, ol.CategoryName, SUM(ol.LineTotal) AS ItemRevenue
    FROM dbo.OrderLines ol JOIN dbo.Orders o ON o.OrderId=ol.OrderId
    WHERE o.Status NOT IN ('CANCELLED','FAILED')
      AND o.CreatedAt >= @From AND o.CreatedAt < DATEADD(DAY,1,@To)
      AND (@HubId IS NULL OR o.HubId=@HubId)
    GROUP BY ol.BrandName, ol.CategoryName ORDER BY ItemRevenue DESC;

    -- Daily revenue (chart)
    SELECT CAST(o.CreatedAt AS DATE) AS [Day], SUM(o.RoundedTotal) AS Revenue
    FROM dbo.Orders o
    WHERE o.Status NOT IN ('CANCELLED','FAILED')
      AND o.CreatedAt >= @From AND o.CreatedAt < DATEADD(DAY,1,@To)
      AND (@HubId IS NULL OR o.HubId=@HubId)
    GROUP BY CAST(o.CreatedAt AS DATE) ORDER BY [Day];
END;
GO

/* ---------- R2: Hub utilization (FR33) ---------- */
CREATE PROCEDURE dbo.usp_Report_HubUtilization @From DATE, @To DATE
AS
BEGIN
    SET NOCOUNT ON;
    IF @From IS NULL OR @To IS NULL OR @From>@To OR @To='99991231' THROW 50060, 'Invalid report date range.', 1;
    WITH prep AS (       -- preparation time = Confirmed -> Ready (minutes)
        SELECT o.HubId,
               AVG(CAST(DATEDIFF_BIG(SECOND, p.ChangedAt, r.ChangedAt) AS FLOAT)/60.0) AS AvgPrepMin
        FROM dbo.Orders o
        JOIN dbo.OrderStatusHistory p ON p.OrderId=o.OrderId AND p.ToStatus='CONFIRMED'
        JOIN dbo.OrderStatusHistory r ON r.OrderId=o.OrderId AND r.ToStatus='READY'
        WHERE o.CreatedAt >= @From AND o.CreatedAt < DATEADD(DAY,1,@To)
        GROUP BY o.HubId)
    SELECT h.HubId, h.Name,
           COUNT(o.OrderId)                                          AS OrderCount,
           CAST(ISNULL(pr.AvgPrepMin,0) AS DECIMAL(6,1))             AS AvgPrepMinutes,
           dbo.fn_HubLoadPercent(h.HubId)                            AS LoadPercent,
           SUM(CASE WHEN o.QuietDiscount > 0 THEN 1 ELSE 0 END)      AS QuietKitchenDiscountCount
    FROM dbo.Hubs h
    LEFT JOIN dbo.Orders o ON o.HubId=h.HubId
         AND o.CreatedAt >= @From AND o.CreatedAt < DATEADD(DAY,1,@To)
    LEFT JOIN prep pr ON pr.HubId=h.HubId
    GROUP BY h.HubId, h.Name, pr.AvgPrepMin;
END;
GO

/* =====================================================================
   8. SEED DATA
   ===================================================================== */
INSERT dbo.OrderStatuses VALUES
 ('PLACED',N'Placed',0),('CONFIRMED',N'Confirmed',0),('PREPARING',N'Preparing',0),
 ('READY',N'Ready',0),('OUT_FOR_DELIVERY',N'Out for Delivery',0),
 ('DELIVERED',N'Delivered',1),('CANCELLED',N'Cancelled',1),('FAILED',N'Failed',1);

INSERT dbo.OrderTransitions VALUES
 ('PLACED','CONFIRMED','KITCHEN'),
 ('PLACED','CANCELLED','KITCHEN'),         -- Kitchen rejects [permitted]
 ('CONFIRMED','CANCELLED','ADMIN'),
 ('PLACED','CANCELLED','CUSTOMER'),        -- Customer cancels [eligible]
 ('CONFIRMED','CANCELLED','CUSTOMER'),
 ('CONFIRMED','PREPARING','KITCHEN'),
 ('PREPARING','READY','KITCHEN'),
 ('READY','OUT_FOR_DELIVERY','SHIPPER'),
 ('OUT_FOR_DELIVERY','DELIVERED','SHIPPER'),
 ('OUT_FOR_DELIVERY','FAILED','SHIPPER');

INSERT dbo.PaymentMethods (MethodCode, DisplayName, IsOnline, AllowLocal, AllowTourist) VALUES
 ('COD',      N'Cash on Delivery', 0, 1, 1),
 ('MOMO',     N'MoMo',             1, 1, 0),
 ('VNPAY',    N'VNPay',            1, 1, 0),
 ('APPLEPAY', N'Apple Pay',        1, 0, 1),
 ('PAYPAL',   N'PayPal',           1, 0, 1);

INSERT dbo.PricingConfig VALUES
 ('MIN_SUBTOTAL',           50000,   N'BR1 – minimum order subtotal (VND)'),
 ('MAX_DISTANCE_KM',        8,       N'BR2 – coverage distance (km)'),
 ('MAX_LINES_PER_ORDER',    30,      N'BR12 – max lines per order (from NFR1: 30 items)'),
 ('FREE_DELIVERY_THRESHOLD',300000,  N'BR6'),
 ('HEAVY_RAIN_SURCHARGE',   10000,   N'BR5'),
 ('QUIET_DISCOUNT_RATE',    0.1000,  N'BR7 10%'),
 ('QUIET_LOAD_BELOW',       30,      N'BR7 – load below 30% means Quiet Kitchen'),
 ('BLOCK_LOAD_AT',          90,      N'BR8 – load at or above 90% blocks new orders'),
 ('COD_LIMIT',              1000000, N'BR14 – from the COD Strategy class (LIMIT = 1,000,000)');

INSERT dbo.DeliveryFeeBands (MinKm, MaxKm, Fee) VALUES   -- BR3
 (0,2,15000),(2,3,20000),(3,4,25000),(4,5,30000),
 (5,6,37000),(6,7,44000),(7,8,51000);

INSERT dbo.RushHourWindows (StartTime, EndTime, Surcharge) VALUES  -- BR4
 ('11:00','13:00',20),('17:30','19:30',20);

INSERT dbo.Hubs (Name, Address, KitchenCapacity) VALUES
 (N'District 1 Hub',  N'24 Nguyễn Thị Minh Khai, Đa Kao, District 1', 40),
 (N'Bình Thạnh Hub',  N'196 Điện Biên Phủ, Ward 17, Bình Thạnh',      30),
 (N'Thủ Đức Hub',     N'Thủ Đức, Ho Chi Minh City',                   25),
 (N'District 7 Hub',  N'District 7, Ho Chi Minh City',                20);

INSERT dbo.Brands (Name, Description) VALUES
 (N'Saigon Noodles', N'A little soul in every bowl. Authentic Vietnamese noodles, made fresh.'),
 (N'Rice Bowl',      N'Comforting rice bowls with bold, locally inspired flavors.'),
 (N'Fresh Drinks',   N'Freshly brewed, blended, and squeezed. Your daily refresh.'),
 (N'Bánh Mì & Co.',  N'Crispy Vietnamese baguettes with classic fillings.');

INSERT dbo.HubBrands (HubId, BrandId)
SELECT h.HubId, b.BrandId FROM dbo.Hubs h CROSS JOIN dbo.Brands b;

INSERT dbo.Categories (Name) VALUES (N'Noodles'),(N'Rice bowls'),(N'Drinks'),(N'Bánh mì');

-- Dish names are kept as proper names (Vietnamese dishes)
INSERT dbo.MenuItems (BrandId, CategoryId, Name, Price) VALUES
 (1,1,N'Phở bò tái',          65000),
 (2,2,N'Cơm tấm sườn nướng',  55000),
 (1,1,N'Bún bò Huế',          60000),
 (3,3,N'Trà đào cam sả',      35000),
 (4,4,N'Bánh mì thịt nướng',  35000),
 (3,3,N'Cà phê sữa đá',       29000);

INSERT dbo.Vouchers (Code, VoucherType, Value, MinSubtotal) VALUES
 ('SAIGON20','FIXED',20000,0),
 ('HELLO10', 'FIXED',10000,0);
GO
/* Security note (NFR4): PasswordHash/PasswordSalt are generated by the application layer
   (e.g. ASP.NET Identity / PBKDF2); no users are seeded here. Database permissions: the
   application login should only EXECUTE the stored procedures and should not have direct
   INSERT/UPDATE/DELETE rights on tables such as Orders. */


/* 9. Additional integrity and application-facing operations. */
CREATE TRIGGER dbo.tr_LocalCustomerProfiles_Role ON dbo.LocalCustomerProfiles AFTER INSERT, UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.Users u WITH (UPDLOCK,HOLDLOCK) ON u.UserId=i.UserId WHERE u.UserRole<>'LOCAL')
        THROW 51001, 'Profile does not match user role.', 1;
END;
GO
CREATE TRIGGER dbo.tr_TouristProfiles_Role ON dbo.TouristProfiles AFTER INSERT, UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.Users u WITH (UPDLOCK,HOLDLOCK) ON u.UserId=i.UserId WHERE u.UserRole<>'TOURIST')
        THROW 51001, 'Profile does not match user role.', 1;
END;
GO
CREATE TRIGGER dbo.tr_ShipperProfiles_Role ON dbo.ShipperProfiles AFTER INSERT, UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.Users u WITH (UPDLOCK,HOLDLOCK) ON u.UserId=i.UserId WHERE u.UserRole<>'SHIPPER')
        THROW 51001, 'Profile does not match user role.', 1;
END;
GO
CREATE TRIGGER dbo.tr_KitchenStaffProfiles_Role ON dbo.KitchenStaffProfiles AFTER INSERT, UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.Users u WITH (UPDLOCK,HOLDLOCK) ON u.UserId=i.UserId WHERE u.UserRole<>'KITCHEN')
        THROW 51001, 'Profile does not match user role.', 1;
END;
GO
CREATE TRIGGER dbo.tr_Users_RoleImmutable ON dbo.Users AFTER UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN deleted d ON d.UserId=i.UserId WHERE i.UserRole<>d.UserRole)
        THROW 51002, 'Account role is immutable; provision a separate account.', 1;
END;
GO
CREATE TRIGGER dbo.tr_DeliveryNotes_Protect ON dbo.DeliveryNotes AFTER INSERT, UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted WHERE NoteStatus<>'DRAFT')
        THROW 51003, 'Finalized or discarded notes are immutable.', 1;
    IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.Orders o ON o.OrderId=i.OrderId
        JOIN dbo.Users u ON u.UserId=i.ShipperId
        WHERE i.NoteStatus='DRAFT' AND (o.ShipperId IS NULL OR o.ShipperId<>i.ShipperId OR u.UserRole<>'SHIPPER' OR u.IsActive=0 OR o.Status NOT IN ('READY','OUT_FOR_DELIVERY')))
        THROW 51004, 'Only assigned active shippers may write draft notes.', 1;
END;
GO
CREATE PROCEDURE dbo.usp_PreviewOrderPrice
    @CustomerId INT, @HubId INT, @DistanceKm DECIMAL(5,2), @DeliveryAddr NVARCHAR(250),
    @PaymentMethod VARCHAR(20), @VoucherCode VARCHAR(30)=NULL, @Items dbo.OrderItemType READONLY
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @id INT;
    EXEC dbo.usp_PlaceOrder @CustomerId=@CustomerId,@HubId=@HubId,@DistanceKm=@DistanceKm,
        @DeliveryAddr=@DeliveryAddr,@PaymentMethod=@PaymentMethod,@VoucherCode=@VoucherCode,
        @Items=@Items,@OrderId=@id OUTPUT,@PreviewOnly=1;
END;
GO
CREATE PROCEDURE dbo.usp_SaveDeliveryNote
    @OrderId INT, @ShipperId INT, @Content NVARCHAR(1000), @NoteId INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON; SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRAN;
        IF NOT EXISTS (SELECT 1 FROM dbo.Orders WITH (UPDLOCK,HOLDLOCK) WHERE OrderId=@OrderId AND ShipperId=@ShipperId AND Status IN ('READY','OUT_FOR_DELIVERY'))
           OR NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserId=@ShipperId AND UserRole='SHIPPER' AND IsActive=1)
            THROW 51005, 'Not an assigned active shipper.', 1;
        IF NULLIF(LTRIM(RTRIM(@Content)),N'') IS NULL THROW 51006, 'Note content is required.', 1;
        IF @NoteId IS NULL
        BEGIN
            INSERT dbo.DeliveryNotes(OrderId,ShipperId,Content) VALUES(@OrderId,@ShipperId,@Content);
            SET @NoteId=SCOPE_IDENTITY();
        END
        ELSE
        BEGIN
            UPDATE dbo.DeliveryNotes SET Content=@Content,UpdatedAt=SYSUTCDATETIME()
            WHERE NoteId=@NoteId AND OrderId=@OrderId AND ShipperId=@ShipperId AND NoteStatus='DRAFT';
            IF @@ROWCOUNT=0 THROW 51007, 'Draft not found.', 1;
        END;
        COMMIT;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT>0 ROLLBACK; THROW;
    END CATCH
END;
GO
CREATE PROCEDURE dbo.usp_DiscardDeliveryNote @NoteId INT,@ShipperId INT
AS
BEGIN
    SET NOCOUNT ON; SET XACT_ABORT ON;
    UPDATE n SET NoteStatus='DISCARDED',UpdatedAt=SYSUTCDATETIME()
    FROM dbo.DeliveryNotes n JOIN dbo.Orders o ON o.OrderId=n.OrderId
    JOIN dbo.Users u ON u.UserId=n.ShipperId
    WHERE n.NoteId=@NoteId AND n.ShipperId=@ShipperId AND n.NoteStatus='DRAFT'
      AND o.ShipperId=@ShipperId AND o.Status IN ('READY','OUT_FOR_DELIVERY') AND u.IsActive=1 AND u.UserRole='SHIPPER';
    IF @@ROWCOUNT=0 THROW 51007, 'Draft not found or access denied.', 1;
END;
GO
CREATE PROCEDURE dbo.usp_GetDeliveryNotes @OrderId INT,@ShipperId INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Orders o JOIN dbo.Users u ON u.UserId=o.ShipperId
                   WHERE o.OrderId=@OrderId AND o.ShipperId=@ShipperId AND u.UserRole='SHIPPER' AND u.IsActive=1)
        THROW 51005, 'Not an assigned active shipper.', 1;
    SELECT * FROM dbo.DeliveryNotes WHERE OrderId=@OrderId AND ShipperId=@ShipperId AND NoteStatus<>'DISCARDED';
END;
GO
CREATE TRIGGER dbo.tr_Users_NoDelete ON dbo.Users INSTEAD OF DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted) THROW 51008, 'Physical deletion is not allowed for Users.', 1;
END;
GO
CREATE TRIGGER dbo.tr_Hubs_NoDelete ON dbo.Hubs INSTEAD OF DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted) THROW 51008, 'Physical deletion is not allowed for Hubs.', 1;
END;
GO
CREATE TRIGGER dbo.tr_Brands_NoDelete ON dbo.Brands INSTEAD OF DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted) THROW 51008, 'Physical deletion is not allowed for Brands.', 1;
END;
GO
CREATE TRIGGER dbo.tr_Categories_NoDelete ON dbo.Categories INSTEAD OF DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted) THROW 51008, 'Physical deletion is not allowed for Categories.', 1;
END;
GO
CREATE TRIGGER dbo.tr_MenuItems_NoDelete ON dbo.MenuItems INSTEAD OF DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted) THROW 51008, 'Physical deletion is not allowed for MenuItems.', 1;
END;
GO
CREATE TRIGGER dbo.tr_Vouchers_NoDelete ON dbo.Vouchers INSTEAD OF DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted) THROW 51008, 'Physical deletion is not allowed for Vouchers.', 1;
END;
GO
CREATE TRIGGER dbo.tr_Orders_NoDelete ON dbo.Orders INSTEAD OF DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted) THROW 51008, 'Physical deletion is not allowed for Orders.', 1;
END;
GO
CREATE TRIGGER dbo.tr_OrderStatusHistory_NoDelete ON dbo.OrderStatusHistory INSTEAD OF DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted) THROW 51008, 'Physical deletion is not allowed for OrderStatusHistory.', 1;
END;
GO
CREATE TRIGGER dbo.tr_OrderStatusHistory_NoUpdate ON dbo.OrderStatusHistory INSTEAD OF UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted) THROW 51009, 'Order history is append-only.', 1;
END;
GO

