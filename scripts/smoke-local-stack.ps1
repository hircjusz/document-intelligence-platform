#!/usr/bin/env pwsh
# Smoke test for the local Docker Compose stack (docker-compose.yml).
# Waits for each service and checks that SQL Server has Full-Text Search,
# Azurite answers on the Blob port and the Service Bus emulator is healthy.
# Usage, from the repository root after `docker compose up -d` (PowerShell 7):
#   ./scripts/smoke-local-stack.ps1
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')

$settings = @{}
if (Test-Path .env) {
    foreach ($line in Get-Content .env) {
        if ($line -match '^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*)$') { $settings[$Matches[1]] = $Matches[2].Trim() }
    }
}
function Get-Setting([string] $name, [string] $default) {
    $value = [Environment]::GetEnvironmentVariable($name)
    if (-not $value) { $value = $settings[$name] }
    if (-not $value) { $value = $default }
    return $value
}
$saPassword = Get-Setting 'MSSQL_SA_PASSWORD' ''
$blobPort = Get-Setting 'AZURITE_BLOB_PORT' '10000'
$serviceBusHttpPort = Get-Setting 'SERVICEBUS_HTTP_PORT' '5300'
$timeoutSeconds = [int](Get-Setting 'SMOKE_TIMEOUT_SECONDS' '180')

function Wait-For([string] $name, [scriptblock] $probe) {
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ($true) {
        try { if (& $probe) { return } } catch { }
        if ((Get-Date) -ge $deadline) { throw "FAIL  ${name}: not ready after ${timeoutSeconds}s" }
        Start-Sleep -Seconds 3
    }
}

function Invoke-Sql([string] $query) {
    $output = docker compose exec -T sqlserver /opt/mssql-tools18/bin/sqlcmd `
        -C -S localhost -U sa -P $saPassword -b -h -1 -W -Q "SET NOCOUNT ON; $query" 2>$null
    if ($LASTEXITCODE -ne 0) { throw "sqlcmd exited with $LASTEXITCODE" }
    return ($output -join '').Trim()
}

Wait-For 'SQL Server' { (Invoke-Sql 'SELECT 1') -eq '1' }
$fts = Invoke-Sql "SELECT SERVERPROPERTY('IsFullTextInstalled')"
if ($fts -ne '1') { throw "FAIL  SQL Server: IsFullTextInstalled = '$fts', expected 1" }
Write-Host 'OK    SQL Server: Full-Text Search installed'

# Azurite answers an anonymous request with an HTTP status (403); any response means it is up.
Wait-For 'Azurite' {
    $response = Invoke-WebRequest "http://127.0.0.1:$blobPort/devstoreaccount1?comp=list" -SkipHttpErrorCheck -TimeoutSec 5
    $null -ne $response.StatusCode
}
Write-Host "OK    Azurite: Blob endpoint on port $blobPort"

Wait-For 'Service Bus emulator' {
    (Invoke-WebRequest "http://127.0.0.1:$serviceBusHttpPort/health" -TimeoutSec 5).StatusCode -eq 200
}
Write-Host "OK    Service Bus emulator: healthy on port $serviceBusHttpPort"

Write-Host 'Local stack is ready.'
