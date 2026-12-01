param([Parameter(Mandatory=$true)][ValidateSet('Check','New','Read','History')][string]$Mode,
      [ValidateSet('COD','MOMO')][string]$Method='COD',
      [ValidateSet('None','One','Two')][string]$Owner='None',
      [ValidatePattern('^[A-Za-z0-9_-]{1,40}$')][string]$Scenario='fixture', [int]$OrderId=0)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
if (!$env:UC3_SQL_INSTANCE -or !$env:UC3_E2E_RUN) { throw 'Run via Run-UC3E2E.ps1.' }
$cs=New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$cs['Data Source']=$env:UC3_SQL_INSTANCE
$cs['Initial Catalog']='SaigonBiteUC3Dev'
$cs['Integrated Security']=$true
$cs['TrustServerCertificate']=$true
$cs['Connect Timeout']=10
$conn=New-Object System.Data.SqlClient.SqlConnection $cs.ConnectionString
$common=@'
SET NOCOUNT ON;
IF DB_NAME() <> 'SaigonBiteUC3Dev' THROW 53000,'Wrong database.',1;
DECLARE @a int=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.admin' AND IsActive=1 AND UserRole='ADMIN'),
 @s1 int=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.shipper1' AND IsActive=1 AND UserRole='SHIPPER'),
 @s2 int=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.shipper2' AND IsActive=1 AND UserRole='SHIPPER'),
 @k int=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.kitchen' AND IsActive=1 AND UserRole='KITCHEN'),
 @c int=(SELECT UserId FROM dbo.Users WHERE LoginName='uc3.local' AND IsActive=1 AND UserRole='LOCAL');
IF @a IS NULL OR @s1 IS NULL OR @s2 IS NULL OR @k IS NULL OR @c IS NULL THROW 53001,'Missing demo users.',1;
IF (SELECT COUNT(*) FROM dbo.ShipperProfiles WHERE UserId IN (@s1,@s2) AND IsAvailable=1)<>2 THROW 53002,'Both demo shippers must be available.',1;
'@
$create=@'
DECLARE @items dbo.OrderItemType, @id int, @address nvarchar(200)=@Tag;
INSERT @items VALUES(1,2);
EXEC dbo.usp_PlaceOrder @CustomerId=@c,@HubId=1,@DistanceKm=2,@DeliveryAddr=@address,@PaymentMethod=@Method,@Items=@items,@OrderId=@id OUTPUT;
EXEC dbo.usp_ChangeOrderStatus @id,'CONFIRMED',@k;
EXEC dbo.usp_ChangeOrderStatus @id,'PREPARING',@k;
EXEC dbo.usp_ChangeOrderStatus @id,'READY',@k;
IF @Owner='One' EXEC dbo.usp_AssignShipper @id,@s1,@a;
IF @Owner='Two' EXEC dbo.usp_AssignShipper @id,@s2,@a;
SET @OrderId=@id;
'@
$read=@'
IF NOT EXISTS(SELECT 1 FROM dbo.Orders WHERE OrderId=@OrderId AND LEFT(DeliveryAddress,LEN(@Prefix)+1)=@Prefix) THROW 53003,'Only current run fixtures may be read by this helper.',1;
SELECT o.OrderId,o.OrderCode,o.Status,o.ShipperId,o.RoundedTotal,o.PaymentMethod,p.Status AS PaymentStatus,p.RefundedAt,p.PaidAt,
 (SELECT COUNT(*) FROM dbo.CashCollectionRecords c WHERE c.OrderId=o.OrderId) AS CashCount,
 (SELECT COUNT(*) FROM dbo.CashCollectionRecords c WHERE c.OrderId=o.OrderId AND c.IsConfirmed=1 AND c.Amount=o.RoundedTotal AND c.ShipperId=o.ShipperId) AS CashConfirmed,
 JSON_QUERY((SELECT n.NoteId,n.ShipperId,n.Content,n.NoteStatus FROM dbo.DeliveryNotes n WHERE n.OrderId=o.OrderId ORDER BY n.NoteId FOR JSON PATH)) AS Notes,
 JSON_QUERY((SELECT h.FromStatus,h.ToStatus,h.ChangedBy,h.Reason FROM dbo.OrderStatusHistory h WHERE h.OrderId=o.OrderId ORDER BY h.HistoryId FOR JSON PATH, INCLUDE_NULL_VALUES)) AS History,
 @s1 AS Shipper1,@s2 AS Shipper2
FROM dbo.Orders o LEFT JOIN dbo.Payments p ON p.OrderId=o.OrderId WHERE o.OrderId=@OrderId FOR JSON PATH, INCLUDE_NULL_VALUES, WITHOUT_ARRAY_WRAPPER;
'@
# PlaceOrder returns a pricing result set. Read the LAST result set, which is our JSON.
try {
 $conn.Open(); $cmd=$conn.CreateCommand(); $cmd.CommandTimeout=120
 switch ($Mode) {
  'Check' {$sql=$common+"`nSELECT N'{`"ready`":true}';"}
  'New' {$sql=$common+"`n"+$create+"`n"+$read}
  'Read' {$sql=$common+"`n"+$read}
  'History' {$sql=$common+@'

DECLARE @remaining int=7-(SELECT COUNT(*) FROM dbo.Orders WHERE ShipperId=@s1 AND Status IN ('DELIVERED','FAILED'));
DECLARE @items dbo.OrderItemType, @id int;
INSERT @items VALUES(1,2);
WHILE @remaining>0
BEGIN
 EXEC dbo.usp_PlaceOrder @CustomerId=@c,@HubId=1,@DistanceKm=2,@DeliveryAddr=@Tag,@PaymentMethod='COD',@Items=@items,@OrderId=@id OUTPUT;
 EXEC dbo.usp_ChangeOrderStatus @id,'CONFIRMED',@k;
 EXEC dbo.usp_ChangeOrderStatus @id,'PREPARING',@k;
 EXEC dbo.usp_ChangeOrderStatus @id,'READY',@k;
 EXEC dbo.usp_AssignShipper @id,@s1,@a;
 EXEC dbo.usp_ChangeOrderStatus @id,'OUT_FOR_DELIVERY',@s1;
 EXEC dbo.usp_ChangeOrderStatus @id,'DELIVERED',@s1,@CodCollected=1;
 SET @remaining-=1;
END;
SELECT N'{"ready":true}';
'@
  }
 }
 $cmd.CommandText=$sql
 $prefix='UC3 E2E '+$env:UC3_E2E_RUN+' '
 [void]$cmd.Parameters.Add('@Prefix',[System.Data.SqlDbType]::NVarChar,100); $cmd.Parameters['@Prefix'].Value=$prefix
 [void]$cmd.Parameters.Add('@Tag',[System.Data.SqlDbType]::NVarChar,200); $cmd.Parameters['@Tag'].Value=$prefix+$Scenario
 [void]$cmd.Parameters.Add('@Method',[System.Data.SqlDbType]::VarChar,20); $cmd.Parameters['@Method'].Value=$Method
 [void]$cmd.Parameters.Add('@Owner',[System.Data.SqlDbType]::VarChar,10); $cmd.Parameters['@Owner'].Value=$Owner
 [void]$cmd.Parameters.Add('@OrderId',[System.Data.SqlDbType]::Int); $cmd.Parameters['@OrderId'].Value=$OrderId
 $reader=$cmd.ExecuteReader()
 try {
  $last=''
  do { $sb=New-Object System.Text.StringBuilder; while($reader.Read()){ if($reader.FieldCount -eq 1 -and !$reader.IsDBNull(0)){[void]$sb.Append($reader.GetString(0))} }; if($sb.Length -gt 0){$last=$sb.ToString()} } while($reader.NextResult())
  if (!$last) {throw 'No JSON returned.'}
  Write-Output $last
 } finally {$reader.Dispose();$cmd.Dispose()}
} finally {$conn.Dispose()}
