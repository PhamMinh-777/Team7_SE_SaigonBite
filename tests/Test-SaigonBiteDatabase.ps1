param([string]$ServerInstance = 'localhost\MSSQLSERVER02')
$ErrorActionPreference = 'Stop'
$database = 'SaigonBiteTest_' + [Guid]::NewGuid().ToString('N')
$settings = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$settings['Data Source'] = $ServerInstance
$settings['Initial Catalog'] = 'master'
$settings['Integrated Security'] = $true
$settings['TrustServerCertificate'] = $true
$settings['Connect Timeout'] = 5
$connection = New-Object System.Data.SqlClient.SqlConnection $settings.ConnectionString
function Invoke-Batch([string]$Sql) {
    $command = $connection.CreateCommand()
    try {
        $command.CommandText = $Sql
        $null = $command.ExecuteNonQuery()
    } finally { $command.Dispose() }
}
$created = $false
try {
    # Skip only the installer's CREATE DATABASE and USE statements.
    $schema = Get-Content (Join-Path $PSScriptRoot '../SaigonBiteDB_Completed.sql') -Raw -Encoding UTF8
    $parts = [regex]::Split($schema, '(?im)^USE SaigonBiteDB;\s*\r?\nGO[ \t]*\r?$')
    if ($parts.Count -ne 2) { throw 'Unexpected database selection in installer.' }
    $connection.Open()
    Invoke-Batch "CREATE DATABASE [$database]"
    $created = $true
    $connection.ChangeDatabase($database)
    foreach ($batch in [regex]::Split($parts[1], '(?im)^GO[ \t]*\r?$')) {
        if ($batch.Trim()) { Invoke-Batch $batch }
    }
    Invoke-Batch (Get-Content (Join-Path $PSScriptRoot 'DatabaseRules.sql') -Raw -Encoding UTF8)
    Write-Output 'PASS: schema installation and database rule assertions'
} finally {
    try {
        if ($created) {
            $connection.ChangeDatabase('master')
            Invoke-Batch "DROP DATABASE [$database]"
        }
    } finally { $connection.Dispose() }
}
