param(
    [string]$ServerInstance = '.\MSSQLSERVER02',
    [string]$Database = 'SaigonBiteDB'
)

$ErrorActionPreference = 'Stop'

function Read-Required([string]$Prompt) {
    do { $value = (Read-Host $Prompt).Trim() } while ([string]::IsNullOrWhiteSpace($value))
    return $value
}

function Read-StaffAccount([string]$Role) {
    $login = Read-Required "$Role login name"
    $display = Read-Required "$Role display name"
    $phone = Read-Required "$Role phone number"
    $securePassword = Read-Host "$Role password (input hidden)" -AsSecureString
    if ($securePassword.Length -lt 8) { throw 'Password must be at least 8 characters.' }
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
    try { $password = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }

    $salt = New-Object byte[] 16
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($salt) }
    finally { $rng.Dispose() }
    $derive = [Security.Cryptography.Rfc2898DeriveBytes]::new(
        $password, $salt, 600000, [Security.Cryptography.HashAlgorithmName]::SHA256)
    try { $hash = $derive.GetBytes(32) }
    finally { $derive.Dispose() }
    $password = $null

    return [pscustomobject]@{ Login = $login; Display = $display; Phone = $phone; Salt = $salt; Hash = $hash; Role = $Role }
}

$kitchen = Read-StaffAccount 'KITCHEN'
$shipper = Read-StaffAccount 'SHIPPER'
$hubId = 0
while ($hubId -le 0) {
    $hubText = Read-Required 'Kitchen hub ID (see dbo.Hubs in SaigonBiteDB)'
    if (-not [int]::TryParse($hubText, [ref]$hubId) -or $hubId -le 0) {
        Write-Host 'Enter a positive numeric hub ID.' -ForegroundColor Yellow
        $hubId = 0
    }
}

$cs = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$cs['Data Source'] = $ServerInstance
$cs['Initial Catalog'] = $Database
$cs['Integrated Security'] = $true
$cs['TrustServerCertificate'] = $true
$cs['Connect Timeout'] = 10
$conn = New-Object System.Data.SqlClient.SqlConnection $cs.ConnectionString

try {
    $conn.Open()
    $tx = $conn.BeginTransaction()
    try {
        $hubCmd = $conn.CreateCommand()
        $hubCmd.Transaction = $tx
        $hubCmd.CommandText = 'SELECT COUNT(*) FROM dbo.Hubs WHERE HubId=@HubId AND IsActive=1'
        [void]$hubCmd.Parameters.Add('@HubId', [System.Data.SqlDbType]::Int)
        $hubCmd.Parameters['@HubId'].Value = $hubId
        if ([int]$hubCmd.ExecuteScalar() -ne 1) { throw "Active hub $hubId was not found." }
        $hubCmd.Dispose()

        foreach ($account in @($kitchen, $shipper)) {
            $insert = $conn.CreateCommand()
            $insert.Transaction = $tx
            $insert.CommandText = @'
INSERT dbo.Users(LoginName, PasswordHash, PasswordSalt, DisplayName, UserRole)
VALUES(@Login, @Hash, @Salt, @Display, @Role);
SELECT CAST(SCOPE_IDENTITY() AS INT);
'@
            [void]$insert.Parameters.Add('@Login', [System.Data.SqlDbType]::NVarChar, 100)
            [void]$insert.Parameters.Add('@Hash', [System.Data.SqlDbType]::VarBinary, 32)
            [void]$insert.Parameters.Add('@Salt', [System.Data.SqlDbType]::VarBinary, 16)
            [void]$insert.Parameters.Add('@Display', [System.Data.SqlDbType]::NVarChar, 100)
            [void]$insert.Parameters.Add('@Role', [System.Data.SqlDbType]::VarChar, 10)
            $insert.Parameters['@Login'].Value = $account.Login
            $insert.Parameters['@Hash'].Value = $account.Hash
            $insert.Parameters['@Salt'].Value = $account.Salt
            $insert.Parameters['@Display'].Value = $account.Display
            $insert.Parameters['@Role'].Value = $account.Role
            $userId = [int]$insert.ExecuteScalar()
            $insert.Dispose()

            $profile = $conn.CreateCommand()
            $profile.Transaction = $tx
            if ($account.Role -eq 'KITCHEN') {
                $profile.CommandText = 'INSERT dbo.KitchenStaffProfiles(UserId, HubId) VALUES(@UserId, @HubId)'
                [void]$profile.Parameters.Add('@HubId', [System.Data.SqlDbType]::Int)
                $profile.Parameters['@HubId'].Value = $hubId
            } else {
                $profile.CommandText = 'INSERT dbo.ShipperProfiles(UserId, Phone, IsAvailable) VALUES(@UserId, @Phone, 1)'
                [void]$profile.Parameters.Add('@Phone', [System.Data.SqlDbType]::VarChar, 15)
                $profile.Parameters['@Phone'].Value = $account.Phone
            }
            [void]$profile.Parameters.Add('@UserId', [System.Data.SqlDbType]::Int)
            $profile.Parameters['@UserId'].Value = $userId
            [void]$profile.ExecuteNonQuery()
            $profile.Dispose()
            Write-Host "Created $($account.Role): $($account.Login) (UserId $userId)" -ForegroundColor Green
        }
        $tx.Commit()
        Write-Host "Accounts created in $Database. Sign in at /Account/Login." -ForegroundColor Green
    } catch {
        $tx.Rollback()
        throw
    } finally { $tx.Dispose() }
} finally {
    $conn.Dispose()
    $kitchen = $null
    $shipper = $null
}
