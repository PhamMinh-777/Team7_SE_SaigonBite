-- DEMO ONLY. Never execute on production or the shared database.
SET NOCOUNT ON;
IF DB_NAME() <> 'SaigonBiteUC3Dev' THROW 50091, 'Expected SaigonBiteUC3Dev.', 1;
IF EXISTS(SELECT 1 FROM dbo.Users WHERE LoginName LIKE 'uc3.%') THROW 50092, 'UC3 demo users already exist; skip seed.', 1;
SET XACT_ABORT ON;
BEGIN TRAN;
INSERT dbo.Users(LoginName,PasswordHash,PasswordSalt,DisplayName,UserRole) VALUES(N'uc3.admin',0x5cc4bf745dd5218d3be0a876b599c84690d3d7248905dc427e0ffa3185df6a71,0x1fbba9df7c12dfbc68202641a57e99e6,N'UC3 admin','ADMIN');
INSERT dbo.Users(LoginName,PasswordHash,PasswordSalt,DisplayName,UserRole) VALUES(N'uc3.shipper1',0xf0cb12290ecc102150235d03d272ab676f8679843392dbe92e400067af1299d3,0x3a82bb295da3399fe6538d0c7e3ac993,N'UC3 shipper1','SHIPPER');
INSERT dbo.Users(LoginName,PasswordHash,PasswordSalt,DisplayName,UserRole) VALUES(N'uc3.shipper2',0xb45aac1d1154900126daf548ea7181be83c9c62aee88aa592b092551fa6b0259,0xb4e696d614ea975e7c8bac4f6cec6c5a,N'UC3 shipper2','SHIPPER');
INSERT dbo.Users(LoginName,PasswordHash,PasswordSalt,DisplayName,UserRole) VALUES(N'uc3.kitchen',0x9dc1b571937f9b3e774c0423628732b7ab098116e2c1745d481b23788d3fd497,0x998cba25af0a9679d0de61805eff24f9,N'UC3 kitchen','KITCHEN');
INSERT dbo.Users(LoginName,PasswordHash,PasswordSalt,DisplayName,UserRole) VALUES(N'uc3.local',0x288e0cc2d1bc77cc840a1fd48b4bd6d3d0a888ff3fe27f1921cf96f2cdadd44d,0xea659c3b818f89b352c3f50476080e51,N'UC3 local','LOCAL');
DECLARE @admin INT=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.admin'),
 @s1 INT=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.shipper1'),
 @s2 INT=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.shipper2'),
 @k INT=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.kitchen'),
 @c INT=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.local');
INSERT dbo.ShipperProfiles(UserId,Phone) VALUES(@s1,'0900000301'),(@s2,'0900000302');
INSERT dbo.KitchenStaffProfiles(UserId,HubId) VALUES(@k,1);
INSERT dbo.LocalCustomerProfiles(UserId,Phone,PhoneVerified) VALUES(@c,'0900000303',1);
DECLARE @items dbo.OrderItemType, @id INT, @i INT=1, @method VARCHAR(20);
INSERT @items VALUES(1,2);
WHILE @i<=3
BEGIN
 SET @method=CASE WHEN @i=2 THEN 'MOMO' ELSE 'COD' END;
 EXEC dbo.usp_PlaceOrder @CustomerId=@c,@HubId=1,@DistanceKm=2,@DeliveryAddr=N'UC3 Demo address',@PaymentMethod=@method,@Items=@items,@OrderId=@id OUTPUT;
 EXEC dbo.usp_ChangeOrderStatus @id,'CONFIRMED',@k;
 EXEC dbo.usp_ChangeOrderStatus @id,'PREPARING',@k;
 EXEC dbo.usp_ChangeOrderStatus @id,'READY',@k;
 SET @i+=1;
END;
COMMIT;
SELECT OrderId,OrderCode,Status,PaymentMethod,RoundedTotal FROM dbo.Orders WHERE CustomerId=@c;
