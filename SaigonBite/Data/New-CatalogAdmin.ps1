# Provisions the first management login in an initialized database.
param(
    [Parameter(Mandatory)][ValidateLength(1,100)][string]$LoginName,
    [string]$ConnectionString = 'Server=.\MSSQLSERVER02;Database=SaigonBiteDB;Integrated Security=true;TrustServerCertificate=true'
)
$ErrorActionPreference = 'Stop'
$password = Read-Host 'New administrator password' -AsSecureString
if ($password.Length -lt 8) { throw 'Use at least eight characters.' }
$credential = New-Object System.Management.Automation.PSCredential($LoginName, $password)
$salt = New-Object byte[] 16
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
try { $rng.GetBytes($salt) } finally { $rng.Dispose() }
$kdf = [Security.Cryptography.Rfc2898DeriveBytes]::new($credential.GetNetworkCredential().Password, $salt, 600000, [Security.Cryptography.HashAlgorithmName]::SHA256)
$conn = [Data.SqlClient.SqlConnection]::new($ConnectionString)
try {
    $conn.Open()
    $cmd = $conn.CreateCommand()
    $cmd.CommandText = "INSERT dbo.Users(LoginName,PasswordHash,PasswordSalt,DisplayName,UserRole) VALUES(@name,@hash,@salt,@name,'ADMIN')"
    $cmd.Parameters.Add('@name', [Data.SqlDbType]::NVarChar, 100).Value = $LoginName
    $cmd.Parameters.Add('@hash', [Data.SqlDbType]::VarBinary, 32).Value = $kdf.GetBytes(32)
    $cmd.Parameters.Add('@salt', [Data.SqlDbType]::VarBinary, 16).Value = $salt
    $null = $cmd.ExecuteNonQuery()
    Write-Output "Administrator login created for $LoginName."
} finally {
    $conn.Dispose()
    $kdf.Dispose()
    $password.Dispose()
}
