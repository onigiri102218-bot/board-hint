[CmdletBinding()]
param(
    [string]$Target = '/sdcard/Download',
    [int]$TimeoutSec = 20
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$zip = Join-Path $repo 'artifacts\board-hint-repo.zip'
$null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $zip)

function Find-Adb {
    $cmd = Get-Command adb -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $candidates = @(
        (Join-Path $env:LOCALAPPDATA 'Android\Sdk\platform-tools\adb.exe'),
        (Join-Path $env:USERPROFILE 'AppData\Local\Android\Sdk\platform-tools\adb.exe'),
        'C:\Android\platform-tools\adb.exe',
        'C:\platform-tools\adb.exe'
    )
    foreach ($p in $candidates) { if (Test-Path -LiteralPath $p) { return $p } }
    return $null
}

$adb = Find-Adb
if (!$adb) { throw 'adb.exe not found. Install Android platform-tools or add adb to PATH.' }

git -C $repo archive --format=zip --output=$zip HEAD
if (!(Test-Path -LiteralPath $zip)) { throw "Failed to create $zip" }

& $adb start-server | Out-Null
$deadline = (Get-Date).AddSeconds([Math]::Max(1, $TimeoutSec))
$serial = $null
while ((Get-Date) -lt $deadline) {
    $lines = & $adb devices 2>$null
    $deviceLine = $lines | Where-Object { $_ -match '^\S+\s+device$' } | Select-Object -First 1
    if ($deviceLine) { $serial = ($deviceLine -split '\s+')[0]; break }
    Start-Sleep -Milliseconds 800
}

if (!$serial) {
    $state = (& $adb devices 2>$null | Select-Object -Skip 1 | Where-Object { $_.Trim() }) -join '; '
    Write-Host 'No authorized ADB device found.'
    if ($state) { Write-Host "adb state: $state" }
    Write-Host ''
    Write-Host 'On the phone:'
    Write-Host '  1. Enable Developer options and USB debugging.'
    Write-Host '  2. Connect USB and choose File Transfer / MTP if prompted.'
    Write-Host '  3. Accept the "Allow USB debugging" RSA prompt.'
    Write-Host '  4. Re-run: .\tools\push-repo-adb.ps1 -TimeoutSec 120'
    exit 2
}

& $adb -s $serial shell mkdir -p $Target | Out-Null
$remote = "$Target/board-hint-repo.zip"
& $adb -s $serial push $zip $remote
if ($LASTEXITCODE -ne 0) { throw "adb push failed ($LASTEXITCODE)." }
& $adb -s $serial shell ls -l $remote
& $adb -s $serial shell am broadcast -a android.intent.action.MEDIA_SCANNER_SCAN_FILE -d "file://$remote" 2>$null | Out-Null
Write-Host "Pushed $zip to ${serial}:$remote"
