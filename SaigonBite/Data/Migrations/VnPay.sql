-- Apply to the application database after its UC1 schema, using sqlcmd -b.
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID('dbo.VnPayAttempts', 'U') IS NULL
    CREATE TABLE dbo.VnPayAttempts (
        TxnRef char(32) PRIMARY KEY,
        OrderId int NOT NULL UNIQUE REFERENCES dbo.Orders(OrderId),
        ResponseCode char(2) NULL,
        TransactionStatus char(2) NULL,
        TransactionNo varchar(20) NULL
    );
GO
CREATE OR ALTER PROCEDURE dbo.usp_PlaceVnPayOrder
    @CustomerId int, @HubId int, @DistanceKm decimal(5,2), @DeliveryAddr nvarchar(250),
    @PaymentMethod varchar(20), @VoucherCode varchar(30), @Items dbo.OrderItemType READONLY,
    @OrderId int OUTPUT, @TxnRef char(32)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    IF @PaymentMethod <> 'VNPAY' THROW 50110, 'Expected VNPAY payment.', 1;
    EXEC dbo.usp_PlaceOrder @CustomerId, @HubId, @DistanceKm, @DeliveryAddr,
        @PaymentMethod, @VoucherCode, @Items, @OrderId OUTPUT;
    UPDATE dbo.Payments SET Status='PENDING', PaidAt=NULL WHERE OrderId=@OrderId;
    INSERT dbo.VnPayAttempts (TxnRef, OrderId) VALUES (@TxnRef, @OrderId);
    COMMIT;
END;
GO
CREATE OR ALTER TRIGGER dbo.tr_Orders_VnPay ON dbo.Orders AFTER UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN deleted d ON d.OrderId=i.OrderId
        JOIN dbo.VnPayAttempts a ON a.OrderId=i.OrderId JOIN dbo.Payments p ON p.OrderId=i.OrderId
        WHERE i.RoundedTotal<>d.RoundedTotal OR
            (i.Status<>d.Status AND i.Status NOT IN ('CANCELLED','FAILED') AND p.Status<>'PAID'))
        THROW 50111, 'VNPAY total is fixed and fulfillment requires confirmed payment.', 1;
END;
GO
-- A cancellation from any existing procedure needs real merchant refund processing.
CREATE OR ALTER TRIGGER dbo.tr_Payments_VnPayRefund ON dbo.Payments AFTER UPDATE AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted WHERE Status='REFUNDED')
        UPDATE p SET Status='REVIEW', RefundedAt=NULL FROM dbo.Payments p
        JOIN inserted i ON i.PaymentId=p.PaymentId JOIN dbo.VnPayAttempts a ON a.OrderId=i.OrderId
        JOIN deleted d ON d.PaymentId=i.PaymentId
        WHERE i.Status='REFUNDED' AND d.Status='PAID';
END;
GO
CREATE OR ALTER PROCEDURE dbo.usp_ConfirmVnPay
    @TxnRef char(32), @Amount bigint, @ResponseCode char(2), @TransactionStatus char(2),
    @TransactionNo varchar(20)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    DECLARE @id int, @total decimal(12,0), @processed char(2), @customer int, @status varchar(20);
    SELECT @id=OrderId FROM dbo.VnPayAttempts WHERE TxnRef=@TxnRef;
    SELECT @status=Status, @customer=CustomerId FROM dbo.Orders WITH (UPDLOCK) WHERE OrderId=@id;
    SELECT @total=Amount FROM dbo.Payments WITH (UPDLOCK) WHERE OrderId=@id AND Method='VNPAY';
    SELECT @processed=ResponseCode FROM dbo.VnPayAttempts WITH (UPDLOCK) WHERE OrderId=@id;
    DECLARE @result char(2)='00';
    IF @total IS NULL SET @result='01';
    ELSE IF @Amount<>@total*100 SET @result='04';
    ELSE IF @processed IS NOT NULL SET @result='02';
    ELSE
    BEGIN
        UPDATE dbo.VnPayAttempts SET ResponseCode=@ResponseCode, TransactionStatus=@TransactionStatus,
            TransactionNo=@TransactionNo WHERE OrderId=@id;
        IF @ResponseCode='00' AND @TransactionStatus='00'
            UPDATE dbo.Payments SET Status=CASE WHEN @status='CANCELLED' THEN 'REVIEW' ELSE 'PAID' END,
                GatewayRef=@TransactionNo, PaidAt=SYSUTCDATETIME() WHERE OrderId=@id;
        ELSE
        BEGIN
            IF @status='PLACED'
            BEGIN
                UPDATE dbo.Orders SET Status='CANCELLED', UpdatedAt=SYSUTCDATETIME() WHERE OrderId=@id;
                INSERT dbo.OrderStatusHistory (OrderId, FromStatus, ToStatus, ChangedBy, Reason)
                VALUES (@id, 'PLACED', 'CANCELLED', @customer, N'VNPAY payment unsuccessful');
            END
            UPDATE dbo.Payments SET Status='REVIEW', GatewayRef=@TransactionNo WHERE OrderId=@id;
        END
    END
    COMMIT;
    SELECT @result;
END;
GO
COMMIT;
GO
