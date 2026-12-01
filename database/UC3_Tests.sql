SET NOCOUNT ON;
IF DB_NAME()<>'SaigonBiteUC3Dev' THROW 53000,'Only run on isolated UC3 development database.',1;
DECLARE @a INT=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.admin'),
 @s INT=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.shipper1'),
 @other INT=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.shipper2'),
 @k INT=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.kitchen'),
 @c INT=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.local'), @cod INT, @online INT, @note INT, @discard INT;
IF @a IS NULL OR @s IS NULL OR @other IS NULL OR @k IS NULL OR @c IS NULL THROW 53001,'Run seed first.',1;
DECLARE @items dbo.OrderItemType; INSERT @items VALUES(1,2);
EXEC dbo.usp_PlaceOrder @CustomerId=@c,@HubId=1,@DistanceKm=2,@DeliveryAddr=N'UC3 automated COD test',@PaymentMethod='COD',@Items=@items,@OrderId=@cod OUTPUT;

-- UC3-T01 assign PLACED
BEGIN TRY
 EXEC dbo.usp_AssignShipper @cod,@s,@a;
 THROW 53099,'UC3-T01 assign PLACED: unexpectedly accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50042 THROW; END CATCH;
EXEC dbo.usp_ChangeOrderStatus @cod,'CONFIRMED',@k;
EXEC dbo.usp_ChangeOrderStatus @cod,'PREPARING',@k;
EXEC dbo.usp_ChangeOrderStatus @cod,'READY',@k;

-- UC3-T02 shipper not assigned
BEGIN TRY
 EXEC dbo.usp_ChangeOrderStatus @cod,'OUT_FOR_DELIVERY',@s;
 THROW 53099,'UC3-T02 shipper not assigned: unexpectedly accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50033 THROW; END CATCH;

-- UC3-T03 non-admin assignment
BEGIN TRY
 EXEC dbo.usp_AssignShipper @cod,@s,@other;
 THROW 53099,'UC3-T03 non-admin assignment: unexpectedly accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50040 THROW; END CATCH;
EXEC dbo.usp_AssignShipper @cod,@s,@a;

-- UC3-T04 READY directly DELIVERED
BEGIN TRY
 EXEC dbo.usp_ChangeOrderStatus @cod,'DELIVERED',@s,@CodCollected=1;
 THROW 53099,'UC3-T04 READY directly DELIVERED: unexpectedly accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50034 THROW; END CATCH;

-- UC3-T05 other shipper pickup
BEGIN TRY
 EXEC dbo.usp_ChangeOrderStatus @cod,'OUT_FOR_DELIVERY',@other;
 THROW 53099,'UC3-T05 other shipper pickup: unexpectedly accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50033 THROW; END CATCH;
EXEC dbo.usp_SaveDeliveryNote @cod,@s,N'Original draft',@note OUTPUT;
EXEC dbo.usp_SaveDeliveryNote @cod,@s,N'Edited draft',@note OUTPUT;
IF NOT EXISTS(SELECT 1 FROM dbo.DeliveryNotes WHERE NoteId=@note AND Content=N'Edited draft' AND NoteStatus='DRAFT') THROW 53002,'Note edit failed',1;
EXEC dbo.usp_SaveDeliveryNote @cod,@s,N'To discard',@discard OUTPUT;
EXEC dbo.usp_DiscardDeliveryNote @discard,@s;
IF NOT EXISTS(SELECT 1 FROM dbo.DeliveryNotes WHERE NoteId=@discard AND NoteStatus='DISCARDED') THROW 53003,'Note discard failed',1;

-- UC3-T06 reassign with active draft
BEGIN TRY
 EXEC dbo.usp_AssignShipper @cod,@other,@a;
 THROW 53099,'UC3-T06 reassign with active draft: unexpectedly accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50043 THROW; END CATCH;
EXEC dbo.usp_ChangeOrderStatus @cod,'OUT_FOR_DELIVERY',@s;

-- UC3-T07 duplicate pickup
BEGIN TRY
 EXEC dbo.usp_ChangeOrderStatus @cod,'OUT_FOR_DELIVERY',@s;
 THROW 53099,'UC3-T07 duplicate pickup: unexpectedly accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50034 THROW; END CATCH;

-- UC3-T08 COD without cash
BEGIN TRY
 EXEC dbo.usp_ChangeOrderStatus @cod,'DELIVERED',@s;
 THROW 53099,'UC3-T08 COD without cash: unexpectedly accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50036 THROW; END CATCH;

-- UC3-T09 reassign after pickup
BEGIN TRY
 EXEC dbo.usp_AssignShipper @cod,@other,@a;
 THROW 53099,'UC3-T09 reassign after pickup: unexpectedly accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50042 THROW; END CATCH;
EXEC dbo.usp_ChangeOrderStatus @cod,'DELIVERED',@s,@CodCollected=1;
IF NOT EXISTS(SELECT 1 FROM dbo.Orders o JOIN dbo.CashCollectionRecords c ON c.OrderId=o.OrderId JOIN dbo.Payments p ON p.OrderId=o.OrderId WHERE o.OrderId=@cod AND o.Status='DELIVERED' AND c.Amount=o.RoundedTotal AND c.IsConfirmed=1 AND p.Status='PAID') THROW 53004,'COD completion failed',1;
IF NOT EXISTS(SELECT 1 FROM dbo.DeliveryNotes WHERE NoteId=@note AND NoteStatus='FINALIZED') THROW 53005,'Note finalize failed',1;

-- UC3-T10 terminal transition
BEGIN TRY
 EXEC dbo.usp_ChangeOrderStatus @cod,'FAILED',@s,@Reason=N'Customer unreachable';
 THROW 53099,'UC3-T10 terminal transition: unexpectedly accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50034 THROW; END CATCH;

-- UC3-T11 edit finalized note
BEGIN TRY
 EXEC dbo.usp_SaveDeliveryNote @cod,@s,N'Forbidden',@note OUTPUT;
 THROW 53099,'UC3-T11 edit finalized note: unexpectedly accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>51005 THROW; END CATCH;

-- UC3-T12 discard finalized note
BEGIN TRY
 EXEC dbo.usp_DiscardDeliveryNote @note,@s;
 THROW 53099,'UC3-T12 discard finalized note: unexpectedly accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>51007 THROW; END CATCH;
EXEC dbo.usp_PlaceOrder @CustomerId=@c,@HubId=1,@DistanceKm=2,@DeliveryAddr=N'UC3 automated online test',@PaymentMethod='MOMO',@Items=@items,@OrderId=@online OUTPUT;
EXEC dbo.usp_ChangeOrderStatus @online,'CONFIRMED',@k;
EXEC dbo.usp_ChangeOrderStatus @online,'PREPARING',@k;
EXEC dbo.usp_ChangeOrderStatus @online,'READY',@k;
EXEC dbo.usp_AssignShipper @online,@s,@a;
EXEC dbo.usp_ChangeOrderStatus @online,'OUT_FOR_DELIVERY',@s;

-- UC3-T13 failure without reason
BEGIN TRY
 EXEC dbo.usp_ChangeOrderStatus @online,'FAILED',@s;
 THROW 53099,'UC3-T13 failure without reason: unexpectedly accepted',1;
END TRY BEGIN CATCH IF ERROR_NUMBER()<>50039 THROW; END CATCH;
EXEC dbo.usp_ChangeOrderStatus @online,'FAILED',@s,@Reason=N'Customer unreachable: test';
IF NOT EXISTS(SELECT 1 FROM dbo.Orders o JOIN dbo.Payments p ON p.OrderId=o.OrderId JOIN dbo.OrderStatusHistory h ON h.OrderId=o.OrderId WHERE o.OrderId=@online AND o.Status='FAILED' AND p.Status='REVIEW' AND p.RefundedAt IS NULL AND h.ToStatus='FAILED' AND h.Reason=N'Customer unreachable: test') THROW 53006,'Failure review/history failed',1;
IF (SELECT COUNT(*) FROM dbo.OrderStatusHistory WHERE OrderId=@cod)<>6 THROW 53007,'Unexpected COD history count',1;
