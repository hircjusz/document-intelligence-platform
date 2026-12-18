#!/usr/bin/env pwsh
# End-to-end smoke test of the platform's container images (Stage 1 task 11).
# Uploads a one-page PDF with a text layer to the API container, waits until the
# OCR worker container has processed it, then reads its text and finds it through
# the full-text search.
# Usage, from the repository root (PowerShell 7):
#   docker compose --profile app up -d --build
#   ./scripts/smoke-app.ps1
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
$api = "http://localhost:$(Get-Setting 'API_PORT' '8080')"
$timeoutSeconds = [int](Get-Setting 'SMOKE_TIMEOUT_SECONDS' '180')
$deadline = (Get-Date).AddSeconds($timeoutSeconds)
# A word no other document is likely to hold, so the search finds this upload.
$marker = 'kwarcytowy'
$text = "Faktura testowa $marker dla platformy przetwarzania dokumentow"

function Fail([string] $message) {
    Write-Host "FAIL  $message"
    exit 1
}

# Writes a minimal one-page PDF (Helvetica, ASCII text) with a correct xref table.
function Write-Pdf([string] $path) {
    $stream = "BT /F1 18 Tf 72 720 Td ($text) Tj ET"
    $objects = @(
        '<< /Type /Catalog /Pages 2 0 R >>'
        '<< /Type /Pages /Kids [3 0 R] /Count 1 >>'
        '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>'
        "<< /Length $($stream.Length) >>`nstream`n$stream`nendstream"
        '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>'
    )
    $pdf = [Text.StringBuilder]::new("%PDF-1.4`n")
    $offsets = @()
    for ($i = 0; $i -lt $objects.Count; $i++) {
        $offsets += $pdf.Length
        [void]$pdf.Append("$($i + 1) 0 obj`n$($objects[$i])`nendobj`n")
    }
    $xref = $pdf.Length
    [void]$pdf.Append("xref`n0 $($objects.Count + 1)`n0000000000 65535 f `n")
    foreach ($offset in $offsets) { [void]$pdf.Append(('{0:D10} 00000 n ' -f $offset) + "`n") }
    [void]$pdf.Append("trailer`n<< /Size $($objects.Count + 1) /Root 1 0 R >>`nstartxref`n$xref`n%%EOF`n")
    [IO.File]::WriteAllBytes($path, [Text.Encoding]::ASCII.GetBytes($pdf.ToString()))
}

while ($true) {
    try { Invoke-RestMethod "$api/api/categories" | Out-Null; break } catch { }
    if ((Get-Date) -ge $deadline) { Fail "API: no answer on $api after ${timeoutSeconds}s" }
    Start-Sleep -Seconds 3
}
Write-Host "OK    API: answers on $api"

$pdfPath = Join-Path ([IO.Path]::GetTempPath()) "docintel-smoke-$([guid]::NewGuid()).pdf"
try {
    Write-Pdf $pdfPath
    # Text fields must come before the file part, hence the ordered form.
    $form = [ordered]@{ title = 'Smoke test'; language = 'pl'; file = Get-Item $pdfPath }
    $upload = Invoke-RestMethod -Method Post -Uri "$api/api/documents" -Form $form
} finally {
    Remove-Item $pdfPath -ErrorAction SilentlyContinue
}
$id = $upload.documentId
if (-not $id) { Fail "upload: unexpected response: $($upload | ConvertTo-Json -Compress)" }
Write-Host "OK    upload: document $id queued"

while ($true) {
    $status = Invoke-RestMethod "$api/api/documents/$id/status"
    if ($status.status -eq 'Completed') { break }
    if ($status.status -eq 'Failed') { Fail "worker: document $id failed: $($status | ConvertTo-Json -Compress)" }
    if ((Get-Date) -ge $deadline) { Fail "worker: document $id is '$($status.status)' after ${timeoutSeconds}s" }
    Start-Sleep -Seconds 2
}
Write-Host "OK    worker: document $id processed"

$extracted = Invoke-RestMethod "$api/api/documents/$id/text" | ConvertTo-Json -Depth 10
if ($extracted -notmatch $marker) { Fail "text: '$marker' missing from the extracted text of $id" }
Write-Host "OK    text: extracted text holds '$marker'"

# The full-text index is populated in the background, a moment after the pages are stored.
while ($true) {
    $results = Invoke-RestMethod "$api/api/search?q=$marker&pageSize=100"
    if ($results.items | Where-Object { $_.documentId -eq $id }) { break }
    if ((Get-Date) -ge $deadline) { Fail "search: '$marker' does not find document $id after ${timeoutSeconds}s" }
    Start-Sleep -Seconds 2
}
Write-Host "OK    search: '$marker' finds document $id"
