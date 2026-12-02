param(
    [string]$ServerInstance = '.\MSSQLSERVER02',
    [string]$TargetDatabase = 'SaigonBiteDB',
    [switch]$CreateIsolatedDemo,
    [switch]$TestsOnly
)
$ErrorActionPreference = 'Stop'
$cs = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$cs['Data Source'] = $ServerInstance
$cs['Initial Catalog'] = 'master'
$cs['Integrated Security'] = $true
$cs['TrustServerCertificate'] = $true
$cs['Connect Timeout'] = 10
$conn = New-Object System.Data.SqlClient.SqlConnection $cs.ConnectionString
function Run-SqlFile([string]$Name) {
    $path = Join-Path $PSScriptRoot $Name
    $sql = Get-Content -LiteralPath $path -Raw -Encoding UTF8
    foreach ($batch in [regex]::Split($sql, '(?im)^GO[ \t]*\r?$')) {
        if ([string]::IsNullOrWhiteSpace($batch)) { continue }
        $cmd = $conn.CreateCommand()
        try { $cmd.CommandText = $batch; $cmd.CommandTimeout = 120; [void]$cmd.ExecuteNonQuery() }
        finally { $cmd.Dispose() }
    }
    Write-Host "Executed: $Name" -ForegroundColor Green
}
try {
    $conn.Open()
    if ($CreateIsolatedDemo) {
        if ($TestsOnly) { throw '-TestsOnly cannot be combined with -CreateIsolatedDemo.' }
        Run-SqlFile 'UC3_CreateDevDB.sql'
        $conn.ChangeDatabase('SaigonBiteUC3Dev')
        Run-SqlFile 'UC3_Patch.sql'
        Run-SqlFile '../SaigonBite/Data/Migrations/UC2.sql'
        Run-SqlFile 'UC3_SeedDemo.sql'
        Write-Host 'PASS: isolated UC3 demo database, procedures and demo data' -ForegroundColor Green
    } elseif ($TestsOnly) {
        if ($TargetDatabase -ne 'SaigonBiteUC3Dev') {
            throw "-TestsOnly is restricted to SaigonBiteUC3Dev; refusing to add test orders to '$TargetDatabase'."
        }
        $check = $conn.CreateCommand()
        try {
            $check.CommandText = 'SELECT DB_ID(@name)'
            [void]$check.Parameters.AddWithValue('@name', $TargetDatabase)
            if ($null -eq $check.ExecuteScalar()) { throw "Database '$TargetDatabase' does not exist." }
        } finally { $check.Dispose() }
        $conn.ChangeDatabase($TargetDatabase)
        Run-SqlFile 'UC3_Tests.sql'
        Write-Host 'PASS: UC3 SQL assertions' -ForegroundColor Green
    } else {
        if ([string]::IsNullOrWhiteSpace($TargetDatabase) -or $TargetDatabase -eq 'master') {
            throw 'Set -TargetDatabase to the existing SaigonBite application database.'
        }
        $check = $conn.CreateCommand()
        try {
            $check.CommandText = 'SELECT DB_ID(@name)'
            [void]$check.Parameters.AddWithValue('@name', $TargetDatabase)
            if ($null -eq $check.ExecuteScalar()) { throw "Database '$TargetDatabase' does not exist; no database was created." }
        } finally { $check.Dispose() }
        $conn.ChangeDatabase($TargetDatabase)
        Run-SqlFile 'UC3_Patch.sql'
        Run-SqlFile '../SaigonBite/Data/Migrations/UC2.sql'
        Write-Host "PASS: UC3 procedures and UC2 schema updates applied to '$TargetDatabase'. Existing data was not seeded." -ForegroundColor Green
    }
} finally { $conn.Dispose() }
