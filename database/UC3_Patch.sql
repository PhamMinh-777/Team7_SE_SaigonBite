-- Run only on the repository schema, not the Part 2 RAR schema.
IF COL_LENGTH('dbo.Orders','Status') IS NULL OR COL_LENGTH('dbo.DeliveryNotes','NoteId') IS NULL
    THROW 50090, 'Wrong database schema for UC3 patch.', 1;
GO
CREATE OR ALTER PROCEDURE dbo.usp_ChangeOrderStatus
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

        IF @NewStatus='FAILED' AND (NULLIF(LTRIM(RTRIM(@Reason)),N'') IS NULL OR @Reason NOT LIKE N'Customer unreachable%')
            THROW 50039, 'Failed delivery requires customer unreachable reason.', 1;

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

CREATE OR ALTER PROCEDURE dbo.usp_AssignShipper @OrderId INT, @ShipperId INT, @AdminId INT
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
  BEGIN TRAN;
  IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserId=@AdminId AND UserRole='ADMIN' AND IsActive=1)
    THROW 50040, 'Only an admin can assign shippers.', 1;
  IF NOT EXISTS (SELECT 1 FROM dbo.ShipperProfiles sp JOIN dbo.Users u ON u.UserId=sp.UserId
    WHERE sp.UserId=@ShipperId AND sp.IsAvailable=1 AND u.IsActive=1 AND u.UserRole='SHIPPER')
    THROW 50041, 'Shipper not available.', 1;
  DECLARE @old INT, @status VARCHAR(20);
  SELECT @old=ShipperId,@status=Status FROM dbo.Orders WITH (UPDLOCK,HOLDLOCK) WHERE OrderId=@OrderId;
  IF @status IS NULL OR @status<>'READY' THROW 50042, 'Order must be in Ready state.', 1;
  IF @old IS NOT NULL AND @old<>@ShipperId AND EXISTS(SELECT 1 FROM dbo.DeliveryNotes WHERE OrderId=@OrderId AND NoteStatus='DRAFT')
    THROW 50043, 'Discard existing draft notes before reassignment.', 1;
  UPDATE dbo.Orders SET ShipperId=@ShipperId, UpdatedAt=SYSUTCDATETIME() WHERE OrderId=@OrderId;
  COMMIT;
 END TRY BEGIN CATCH IF @@TRANCOUNT>0 ROLLBACK; THROW; END CATCH
END;
GO
