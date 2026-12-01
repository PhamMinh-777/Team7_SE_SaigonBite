
param(
    [string]$ServerInstance = '.\SQLEXPRESS',
    [switch]$Headed,
    [string]$TestFilter = ''
)

$ErrorActionPreference = 'Stop'

$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path

if (!(Test-Path (Join-Path $root 'SaigonBite.sln'))) {
    throw 'Place this folder inside project\tests\UC3_Playwright.'
}

foreach ($cmd in @(
    'node.exe',
    'npm.cmd',
    'dotnet.exe',
    'powershell.exe'
)) {
    if (!(Get-Command $cmd -ErrorAction SilentlyContinue)) {
        throw "Missing $cmd. Install Node.js 20+ / .NET SDK / Windows PowerShell."
    }
}

if ($ServerInstance -notmatch '^(?:\.|localhost)(?:\\[A-Za-z0-9_]+)?$') {
    throw 'Use a local SQL Server instance only.'
}

$version = & node.exe --version

if ($version -notmatch '^v(\d+)\.' -or [int]$Matches[1] -lt 20) {
    throw 'Node.js 20 or newer required.'
}

if (Get-NetTCPConnection -LocalPort 5114 -State Listen -ErrorAction SilentlyContinue) {
    throw 'Port 5114 is already in use; stop that test server first.'
}

$running = @(
    Get-Process -Name SaigonBite -ErrorAction SilentlyContinue |
        Where-Object {
            $_.Path -and
            $_.Path.StartsWith(
                $root + '\',
                [StringComparison]::OrdinalIgnoreCase
            )
        }
)

if ($running.Count -gt 0) {
    throw 'Stop the running SaigonBite app before building.'
}

# Environment configuration

$env:UC3_SQL_INSTANCE = $ServerInstance

$env:UC3_E2E_RUN = (
    Get-Date -Format 'yyyyMMdd_HHmmss'
) + '_' + [Guid]::NewGuid().ToString('N').Substring(0,8)

$env:UC3_E2E_OUTPUT = Join-Path $PSScriptRoot (
    'artifacts\' + $env:UC3_E2E_RUN
)

$env:UC3_HEADED = if ($Headed) {
    '1'
} else {
    '0'
}

$env:UC3_E2E_PASSWORD = if ($env:UC3_E2E_PASSWORD) {
    $env:UC3_E2E_PASSWORD
} else {
    'UC3Demo!2026'
}

New-Item `
    -ItemType Directory `
    -Path $env:UC3_E2E_OUTPUT `
    -Force | Out-Null

Start-Transcript `
    -Path (Join-Path $env:UC3_E2E_OUTPUT 'run.log') |
    Out-Null

try {

    Write-Host '=== Check SQL Server and test accounts ===' `
        -ForegroundColor Cyan

    & powershell.exe `
        -NoProfile `
        -ExecutionPolicy Bypass `
        -File (Join-Path $PSScriptRoot 'Db-UC3E2E.ps1') `
        -Mode Check

    if ($LASTEXITCODE -ne 0) {
        throw 'Database preflight failed.'
    }

    # Build SaigonBite

    Push-Location $root

    try {
        Write-Host '=== Build SaigonBite ===' `
            -ForegroundColor Cyan

        & dotnet.exe build .\SaigonBite.sln

        if ($LASTEXITCODE -ne 0) {
            throw 'Build failed.'
        }
    }
    finally {
        Pop-Location
    }

    Push-Location $PSScriptRoot

    try {

        # Install dependencies

        Write-Host '=== Install npm dependencies ===' `
            -ForegroundColor Cyan

        if (Test-Path .\package-lock.json) {
            & npm.cmd ci --no-audit --no-fund
        }
        else {
            & npm.cmd install --no-audit --no-fund
        }

        if ($LASTEXITCODE -ne 0) {
            throw 'npm install failed.'
        }

        # Use installed Google Chrome

        Write-Host '=== Check installed Google Chrome ===' `
            -ForegroundColor Cyan

        & node.exe -e "const { chromium } = require('playwright'); (async () => { const browser = await chromium.launch({channel:'chrome',headless:true}); await browser.close(); console.log('PASS: Google Chrome is ready.'); })().catch(e => { console.error(e); process.exit(1); });"

        if ($LASTEXITCODE -ne 0) {
            throw 'Google Chrome smoke test failed.'
        }

        # Execute Playwright

        Write-Host '=== Run UC3 E2E Tests ===' `
            -ForegroundColor Cyan

        $playwright = Join-Path `
            $PSScriptRoot `
            'node_modules\.bin\playwright.cmd'

        $testArgs = @(
            'test',
            '--retries', '0'
        )

        if ($TestFilter) {

            Write-Host "Test filter: $TestFilter" `
                -ForegroundColor Yellow

            $testArgs += @(
                '--grep', $TestFilter,
                '--timeout', '120000',
                '--global-timeout', '240000'
            )

        }
        else {

            Write-Host 'Running full UC3 test suite' `
                -ForegroundColor Yellow

        }

        & $playwright @testArgs

        $testExit = $LASTEXITCODE

        Write-Host "Artifacts: $env:UC3_E2E_OUTPUT" `
            -ForegroundColor Cyan

        if ($testExit -ne 0) {
            throw "Playwright exit code $testExit. Inspect results.json and html-report."
        }

        Write-Host 'PASS: UC3 browser suite completed.' `
            -ForegroundColor Green

    }
    finally {
        Pop-Location
    }

}
finally {
    Stop-Transcript | Out-Null
}
