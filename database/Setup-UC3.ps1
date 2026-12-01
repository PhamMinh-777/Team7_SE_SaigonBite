param([string]$ServerInstance = '.\MSSQLSERVER02', [switch]$TestsOnly)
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
    if ($TestsOnly) {
        $conn.ChangeDatabase('SaigonBiteUC3Dev')
        Run-SqlFile 'UC3_Tests.sql'
        Write-Host 'PASS: UC3 SQL assertions' -ForegroundColor Green
    } else {
        Run-SqlFile 'UC3_CreateDevDB.sql'
        $conn.ChangeDatabase('SaigonBiteUC3Dev')
        Run-SqlFile 'UC3_Patch.sql'
        Run-SqlFile '../SaigonBite/Data/Migrations/UC2.sql'
        Run-SqlFile 'UC3_SeedDemo.sql'
        Write-Host 'PASS: UC3 isolated database, procedures and demo data' -ForegroundColor Green
    }
} finally { $conn.Dispose() }
