-- Run with Test-SaigonBiteDatabase.ps1 on a fresh isolated database.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE 'SaigonBiteTest[_]%' THROW 52000,'Expected a disposable test database.',1;

IF EXISTS (SELECT 1 FROM (VALUES (0.01,15000),(2,15000),(2.01,20000),(3,20000),
 (3.2,25000),(4.01,30000),(5,30000),(5.01,37000),(6.01,44000),(7.01,51000),(8,51000)) v(km,fee)
 OUTER APPLY (SELECT COUNT(*) n,MAX(Fee) fee FROM dbo.DeliveryFeeBands
              WHERE v.km>MinKm AND v.km<=MaxKm) b WHERE b.n<>1 OR b.fee<>v.fee)
 THROW 52001,'BR3 distance bands',1;
IF EXISTS (SELECT 1 FROM (VALUES ('10:59',0),('11:00',0.2),('12:59',0.2),('13:00',0),
 ('17:29',0),('17:30',0.2),('19:29',0.2),('19:30',0)) t(atTime,rate)
 WHERE dbo.fn_RushRate(t.atTime)<>t.rate) THROW 52002,'BR4 rush windows',1;
IF NOT EXISTS (SELECT 1 FROM dbo.fn_OrderPrice(200000,.10,NULL,NULL,NULL,25000,300000,0,0)
 WHERE RawTotal=205000 AND RoundedTotal=205000) THROW 52003,'Official worked example',1;
IF NOT EXISTS (SELECT 1 FROM dbo.fn_OrderPrice(300000,0,NULL,NULL,NULL,51000,300000,.2,10000)
 WHERE Fee=0 AND Rush=0 AND RawTotal=310000) THROW 52004,'BR5/6 free delivery in rain',1;
IF NOT EXISTS (SELECT 1 FROM dbo.fn_OrderPrice(299999,.10,'PERCENT',10,30000,25000,300000,.2,0)
 WHERE Quiet=29999.9 AND Discount=26999.91 AND Rush=5000 AND RawTotal=272999.19 AND RoundedTotal=273000)
 THROW 52005,'BR9-11 exact intermediate values',1;
IF NOT EXISTS (SELECT 1 FROM dbo.fn_OrderPrice(50500,0,NULL,NULL,NULL,15000,300000,0,0)
 WHERE RoundedTotal=66000) THROW 52006,'BR11 half up',1;

INSERT dbo.Users(LoginName,PasswordHash,PasswordSalt,DisplayName,UserRole)
 SELECT roleName,0x01,0x02,roleName,roleName FROM (VALUES ('LOCAL'),('TOURIST'),('KITCHEN'),('SHIPPER'),('ADMIN')) roles(roleName);
DECLARE @local int=(SELECT UserId FROM dbo.Users WHERE UserRole='LOCAL'),
 @tourist int=(SELECT UserId FROM dbo.Users WHERE UserRole='TOURIST'),
 @kitchen int=(SELECT UserId FROM dbo.Users WHERE UserRole='KITCHEN'),
 @shipper int=(SELECT UserId FROM dbo.Users WHERE UserRole='SHIPPER'),
 @admin int=(SELECT UserId FROM dbo.Users WHERE UserRole='ADMIN'),@id int,@other int;
BEGIN TRY
 INSERT dbo.LocalCustomerProfiles(UserId,Phone) VALUES(@local,'0112345678');
 THROW 52007,'BR18 invalid phone accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>547 THROW; END CATCH;
BEGIN TRY
 INSERT dbo.TouristProfiles(UserId,PassportNo,Nationality,Email) VALUES(@tourist,'AB-123','JP','t@example.com');
 THROW 52008,'BR18 invalid passport accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>547 THROW; END CATCH;
INSERT dbo.LocalCustomerProfiles(UserId,Phone) VALUES(@local,'0912345678');
INSERT dbo.TouristProfiles(UserId,PassportNo,Nationality,Email) VALUES(@tourist,'AB1234','JP','t@example.com');
INSERT dbo.KitchenStaffProfiles(UserId,HubId) VALUES(@kitchen,1);
INSERT dbo.ShipperProfiles(UserId,Phone) VALUES(@shipper,'0912345679');

DECLARE @items dbo.OrderItemType;
INSERT @items VALUES(1,1);
UPDATE dbo.MenuItems SET Price=49999 WHERE MenuItemId=1;
BEGIN TRY
 EXEC dbo.usp_PlaceOrder @local,1,2,'Address','COD',NULL,@items,@id OUTPUT;
 THROW 52009,'BR1 subtotal accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50007 THROW; END CATCH;
UPDATE dbo.MenuItems SET Price=50000 WHERE MenuItemId=1;
BEGIN TRY
 EXEC dbo.usp_PlaceOrder @local,1,8.01,'Address','COD',NULL,@items,@id OUTPUT;
 THROW 52010,'BR2 outside coverage',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50008 THROW; END CATCH;
UPDATE @items SET Quantity=21;
BEGIN TRY
 EXEC dbo.usp_PlaceOrder @local,1,2,'Address','COD',NULL,@items,@id OUTPUT;
 THROW 52011,'BR12 quantity accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50005 THROW; END CATCH;
UPDATE @items SET Quantity=1;
BEGIN TRY
 EXEC dbo.usp_PlaceOrder @local,1,2,'Address','APPLEPAY',NULL,@items,@id OUTPUT;
 THROW 52012,'BR13 local Apple Pay',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50012 THROW; END CATCH;

-- Make rush conditions independent of the test clock.
DELETE dbo.RushHourWindows;
INSERT dbo.RushHourWindows(StartTime,EndTime,Surcharge) VALUES('00:00','23:59:59.9999999',20);
UPDATE dbo.Hubs SET HeavyRainFlag=1,KitchenCapacity=1 WHERE HubId=1;
EXEC dbo.usp_PlaceOrder @tourist,1,8,'Address','COD',NULL,@items,@id OUTPUT;
IF NOT EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND QuietDiscount=5000 AND RushSurcharge=10200
 AND DeliveryFee=51000 AND RoundedTotal=116000) THROW 52013,'BR1-8 placement snapshot',1;
UPDATE dbo.Hubs SET HeavyRainFlag=0 WHERE HubId=1;
UPDATE dbo.RushHourWindows SET IsActive=0;
UPDATE @items SET Quantity=6;
EXEC dbo.usp_EditPlacedOrder @id,@tourist,@items;
IF NOT EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND DeliveryFee=0 AND RushSurcharge=0
 AND RainSurcharge=10000 AND RoundedTotal=280000) THROW 52014,'BR17 edit crosses free threshold',1;
UPDATE @items SET Quantity=1;
EXEC dbo.usp_EditPlacedOrder @id,@tourist,@items;
IF NOT EXISTS (SELECT 1 FROM dbo.Orders WHERE OrderId=@id AND RoundedTotal=116000 AND RushSurcharge=10200)
 THROW 52015,'BR17 original conditions restored',1;
BEGIN TRY
 EXEC dbo.usp_ChangeOrderStatus @id,'CANCELLED',@kitchen;
 THROW 52016,'BR16 missing kitchen reason',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50038 THROW; END CATCH;
EXEC dbo.usp_ChangeOrderStatus @id,'CONFIRMED',@kitchen;
BEGIN TRY
 EXEC dbo.usp_PlaceOrder @local,1,2,'Address','COD',NULL,@items,@other OUTPUT;
 THROW 52017,'BR8 overloaded hub',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50009 THROW; END CATCH;
BEGIN TRY
 EXEC dbo.usp_ChangeOrderStatus @id,'CANCELLED',@kitchen;
 THROW 52018,'BR15 kitchen cancelled confirmed',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50034 THROW; END CATCH;
EXEC dbo.usp_ChangeOrderStatus @id,'PREPARING',@kitchen;
EXEC dbo.usp_ChangeOrderStatus @id,'READY',@kitchen;
EXEC dbo.usp_AssignShipper @id,@shipper,@admin;
EXEC dbo.usp_ChangeOrderStatus @id,'OUT_FOR_DELIVERY',@shipper;
BEGIN TRY
 EXEC dbo.usp_ChangeOrderStatus @id,'DELIVERED',@shipper;
 THROW 52019,'BR14 delivered without collection',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50036 THROW; END CATCH;
EXEC dbo.usp_ChangeOrderStatus @id,'DELIVERED',@shipper,@CodCollected=1;
IF NOT EXISTS (SELECT 1 FROM dbo.CashCollectionRecords WHERE OrderId=@id AND Amount=116000)
 THROW 52020,'COD cash record',1;
EXEC dbo.usp_PlaceOrder @local,1,2,'Address','MOMO',NULL,@items,@other OUTPUT;
EXEC dbo.usp_ChangeOrderStatus @other,'CONFIRMED',@kitchen;
EXEC dbo.usp_CancelOrder @other,@admin;
IF NOT EXISTS (SELECT 1 FROM dbo.Payments WHERE OrderId=@other AND Status='REFUNDED')
 THROW 52021,'BR16 admin cancellation refund',1;
UPDATE dbo.MenuItems SET Price=1200000 WHERE MenuItemId=1;
BEGIN TRY
 EXEC dbo.usp_PlaceOrder @local,1,2,'Address','COD',NULL,@items,@other OUTPUT;
 THROW 52022,'BR14 excessive COD',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50013 THROW; END CATCH;
IF (SELECT COUNT(*) FROM dbo.Orders)<>2 THROW 52023,'Rejected calls persisted orders',1;
