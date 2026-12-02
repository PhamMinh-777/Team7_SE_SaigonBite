param(
    [string]$ServerInstance = '.\MSSQLSERVER02',
    [string]$Database = 'SaigonBiteDB'
)

$ErrorActionPreference = 'Stop'
$loginPassword = Read-Host 'Password for all 8 accounts (hidden; requested value: 1234567890)' -AsSecureString
if ($loginPassword.Length -lt 8) { throw 'Password must be at least 8 characters.' }
$ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($loginPassword)
try { $plainPassword = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }

$staff = @(
    [pscustomobject]@{ Login='chef1';    Role='KITCHEN'; HubPattern='%district 1 hub' },
    [pscustomobject]@{ Login='shipper1'; Role='SHIPPER'; HubPattern='%district 1 hub' },
    [pscustomobject]@{ Login='chef7';    Role='KITCHEN'; HubPattern='%district 7 hub' },
    [pscustomobject]@{ Login='shipper7'; Role='SHIPPER'; HubPattern='%district 7 hub' },
    [pscustomobject]@{ Login='cheftd';   Role='KITCHEN'; HubPattern='%thu duc hub' },
    [pscustomobject]@{ Login='shippertd';Role='SHIPPER'; HubPattern='%thu duc hub' },
    [pscustomobject]@{ Login='chefbt';   Role='KITCHEN'; HubPattern='%binh thanh hub' },
    [pscustomobject]@{ Login='shipperbt';Role='SHIPPER'; HubPattern='%binh thanh hub' }
)

$cs = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$cs['Data Source'] = $ServerInstance
$cs['Initial Catalog'] = $Database
$cs['Integrated Security'] = $true
$cs['TrustServerCertificate'] = $true
$cs['Connect Timeout'] = 10
$conn = New-Object System.Data.SqlClient.SqlConnection $cs.ConnectionString

function Add-Param($Command, [string]$Name, [System.Data.SqlDbType]$Type, [int]$Size, $Value) {
    $parameter = $Command.Parameters.Add($Name, $Type, $Size)
    $parameter.Value = $Value
}

try {
    $conn.Open()
    $tx = $conn.BeginTransaction()
    try {
        $schema = $conn.CreateCommand()
        $schema.Transaction = $tx
        $schema.CommandText = "IF OBJECT_ID(N'dbo.KitchenStaffProfiles', N'U') IS NULL THROW 50080, 'KitchenStaffProfiles table is missing.', 1; IF COL_LENGTH('dbo.KitchenStaffProfiles','Phone') IS NULL ALTER TABLE dbo.KitchenStaffProfiles ADD Phone VARCHAR(15) NULL;"
        [void]$schema.ExecuteNonQuery()
        $schema.Dispose()

        $hubByPattern = @{}
        foreach ($pattern in @('%district 1 hub', '%district 7 hub', '%thu duc hub', '%binh thanh hub')) {
            $cmd = $conn.CreateCommand()
            $cmd.Transaction = $tx
            $cmd.CommandText = 'SELECT HubId FROM dbo.Hubs WHERE IsActive=1 AND Name COLLATE Latin1_General_100_CI_AI LIKE @Pattern'
            Add-Param $cmd '@Pattern' ([System.Data.SqlDbType]::NVarChar) 100 $pattern
            $reader = $cmd.ExecuteReader()
            $ids = @()
            while ($reader.Read()) { $ids += [int]$reader['HubId'] }
            $reader.Dispose()
            $cmd.Dispose()
            if ($ids.Count -ne 1) { throw "Expected one active hub matching '$pattern'; found $($ids.Count). No accounts were created." }
            $hubByPattern[$pattern] = $ids[0]
        }

        $existing = @()
        foreach ($account in $staff) {
            $cmd = $conn.CreateCommand()
            $cmd.Transaction = $tx
            $cmd.CommandText = 'SELECT COUNT(*) FROM dbo.Users WHERE LoginName=@Login'
            Add-Param $cmd '@Login' ([System.Data.SqlDbType]::NVarChar) 100 $account.Login
            if ([int]$cmd.ExecuteScalar() -gt 0) { $existing += $account.Login }
            $cmd.Dispose()
        }
        if ($existing.Count) { throw "These accounts already exist; no changes were made: $($existing -join ', ')" }

        foreach ($account in $staff) {
            $salt = New-Object byte[] 16
            $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
            try { $rng.GetBytes($salt) } finally { $rng.Dispose() }
            $derive = [Security.Cryptography.Rfc2898DeriveBytes]::new(
                $plainPassword, $salt, 600000, [Security.Cryptography.HashAlgorithmName]::SHA256)
            try { $hash = $derive.GetBytes(32) } finally { $derive.Dispose() }

            $insert = $conn.CreateCommand()
            $insert.Transaction = $tx
            $insert.CommandText = @'
INSERT dbo.Users(LoginName, PasswordHash, PasswordSalt, DisplayName, UserRole)
VALUES(@Login, @Hash, @Salt, @Display, @Role);
SELECT CAST(SCOPE_IDENTITY() AS INT);
'@
            Add-Param $insert '@Login' ([System.Data.SqlDbType]::NVarChar) 100 $account.Login
            Add-Param $insert '@Hash' ([System.Data.SqlDbType]::VarBinary) 32 $hash
            Add-Param $insert '@Salt' ([System.Data.SqlDbType]::VarBinary) 16 $salt
            Add-Param $insert '@Display' ([System.Data.SqlDbType]::NVarChar) 100 $account.Login
            Add-Param $insert '@Role' ([System.Data.SqlDbType]::VarChar) 10 $account.Role
            $userId = [int]$insert.ExecuteScalar()
            $insert.Dispose()

            $profile = $conn.CreateCommand()
            $profile.Transaction = $tx
            if ($account.Role -eq 'KITCHEN') {
                $profile.CommandText = 'INSERT dbo.KitchenStaffProfiles(UserId, HubId, Phone) VALUES(@UserId, @HubId, @Phone)'
                [void]$profile.Parameters.Add('@HubId', [System.Data.SqlDbType]::Int)
                $profile.Parameters['@HubId'].Value = $hubByPattern[$account.HubPattern]
                Add-Param $profile '@Phone' ([System.Data.SqlDbType]::VarChar) 15 '0912345678'
            } else {
                $profile.CommandText = 'INSERT dbo.ShipperProfiles(UserId, Phone, IsAvailable) VALUES(@UserId, @Phone, 1)'
                Add-Param $profile '@Phone' ([System.Data.SqlDbType]::VarChar) 15 '0912345678'
            }
            [void]$profile.Parameters.Add('@UserId', [System.Data.SqlDbType]::Int)
            $profile.Parameters['@UserId'].Value = $userId
            [void]$profile.ExecuteNonQuery()
            $profile.Dispose()
        }

        $tx.Commit()
        Write-Host "Created 8 accounts in ${Database}:" -ForegroundColor Green
        $staff | ForEach-Object { Write-Host "  $($_.Login) [$($_.Role)]" }
    } catch {
        $tx.Rollback()
        throw
    } finally { $tx.Dispose() }
} finally {
    $conn.Dispose()
    $plainPassword = $null
}
