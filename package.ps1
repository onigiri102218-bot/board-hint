# Builds the app, runs the test suite, stages a release folder, creates a
# portable zip and a signed MSIX (the modern per-user package).
#
#   powershell -ExecutionPolicy Bypass -File .\package.ps1
#   powershell -ExecutionPolicy Bypass -File .\package.ps1 -DesktopTest
#
# The large px0 engine and network are read from dist\engine\px0 (installed by
# tools\setup-px0.ps1) and are intentionally not committed to git.

[CmdletBinding()]
param(
    [string]$Version = '1.0.0',
    [switch]$SkipTests,
    [switch]$DesktopTest,
    [switch]$SkipInstaller
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$release = Join-Path $root 'release'
$stage = Join-Path $release "BoardHint-$Version"
$app = Join-Path $root 'artifacts\BoardHint.exe'
$engineSource = Join-Path $root 'dist\engine\px0'
$modelsSource = Join-Path $root 'models'
$goSource = Join-Path $root 'dist\engine\go'
$null = New-Item -ItemType Directory -Force -Path $release

Write-Host "== Board Hint package $Version =="
Write-Host "Root: $root"
$dirty = git -C $root status --porcelain
if ($dirty) { Write-Warning 'Working tree is not clean; the package includes the current files.' }

if (!$SkipTests) {
    $testArgs = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $root 'build.ps1'))
    if ($DesktopTest) { $testArgs += '-DesktopTest' } else { $testArgs += '-Test' }
    & powershell @testArgs
    if ($LASTEXITCODE -ne 0) { throw "Tests failed ($LASTEXITCODE)." }
}

if (!(Test-Path -LiteralPath $app)) { throw 'artifacts\BoardHint.exe is missing; run build.ps1 first.' }
$fileVersion = (Get-Item -LiteralPath $app).VersionInfo.FileVersion
if ($fileVersion -and !$fileVersion.StartsWith($Version)) {
    Write-Warning "Executable version $fileVersion does not match package version $Version."
}

$goFiles = @('katago_cpu.exe', 'katago.cfg')
$goModel = Get-ChildItem -LiteralPath $goSource -Filter '*.bin.gz' -ErrorAction SilentlyContinue | Select-Object -First 1
if (!$goModel) { throw 'Missing Go model dist\engine\go\*.bin.gz. Run tools\setup-go-engine.ps1 first.' }
foreach ($file in $goFiles) {
    if (!(Test-Path -LiteralPath (Join-Path $goSource $file))) {
        throw "Missing Go engine file dist\engine\go\$file. Run tools\setup-go-engine.ps1 first."
    }
}

$modelsFiles = @('layout.onnx', 'pose.onnx', 'onnxruntime.dll', 'onnxruntime_providers_shared.dll')
foreach ($file in $modelsFiles) {
    if (!(Test-Path -LiteralPath (Join-Path $modelsSource $file))) {
        throw "Missing recognition file models\$file. Copy the OC models/native ONNX runtime into models\ first."
    }
}

$engineFiles = @('lc0.exe', 'onnxruntime.dll', 'net.gz')
foreach ($file in $engineFiles) {
    if (!(Test-Path -LiteralPath (Join-Path $engineSource $file))) {
        throw "Missing engine file dist\engine\px0\$file. Run tools\setup-px0.ps1 first."
    }
}

if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
$null = New-Item -ItemType Directory -Force -Path (Join-Path $stage 'engine\px0')
Copy-Item -LiteralPath $app -Destination (Join-Path $stage '黑棋落点助手.exe')
Copy-Item -Path (Join-Path $engineSource '*') -Destination (Join-Path $stage 'engine\px0') -Recurse
$null = New-Item -ItemType Directory -Force -Path (Join-Path $stage 'models')
Copy-Item -Path (Join-Path $modelsSource '*') -Destination (Join-Path $stage 'models') -Recurse
$null = New-Item -ItemType Directory -Force -Path (Join-Path $stage 'engine\go')
Copy-Item -Path (Join-Path $goSource '*') -Destination (Join-Path $stage 'engine\go') -Recurse
Set-Content -LiteralPath (Join-Path $stage 'engine.ini') -Value "think=5000`r`nmultipv=5`r`ngoThink=5" -Encoding utf8
$null = New-Item -ItemType Directory -Force -Path (Join-Path $stage 'assets')
Copy-Item -LiteralPath (Join-Path $root 'assets\home.png') -Destination (Join-Path $stage 'assets\home.png')
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $stage
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination $stage
Copy-Item -LiteralPath (Join-Path $root 'packaging\THIRD_PARTY_NOTICES.txt') -Destination $stage
Copy-Item -LiteralPath (Join-Path $root 'packaging\RELEASE_NOTES.md') -Destination $stage
Write-Host "Staged $stage"

# Portable ZIP. The network is already compressed, so use fast deflate.
$zip = Join-Path $release "BoardHint-$Version-portable.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
$sevenZip = (Get-Command 7z -ErrorAction SilentlyContinue).Source
Push-Location $release
try {
    if ($sevenZip) {
        & $sevenZip a -tzip -mx=1 $zip "BoardHint-$Version" | Out-Null
        if ($LASTEXITCODE -ne 0) { throw '7z failed to create the portable zip.' }
    } else {
        Compress-Archive -LiteralPath $stage -DestinationPath $zip -CompressionLevel Fastest
    }
} finally { Pop-Location }
Write-Host "Portable: $zip"

if (!$SkipInstaller) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'packaging\build-msix.ps1') -Version $Version -SourceDir $stage -OutDir $release
    if ($LASTEXITCODE -ne 0) { throw "MSIX build failed ($LASTEXITCODE)." }
}
Get-ChildItem -LiteralPath $release -Filter 'BoardHint-*-Setup.exe' -ErrorAction SilentlyContinue | Remove-Item -Force

$msix = Join-Path $release "msix\BoardHint-$Version.msix"
$sums = @()
foreach ($file in @(
        $msix,
        (Join-Path $release "msix\BoardHint.cer"),
        (Join-Path $release "msix\Install-BoardHint.ps1"),
        $zip
    )) {
    if (Test-Path -LiteralPath $file) {
        $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash
        $rel = $file.Substring($release.Length).TrimStart('\')
        $sums += "$hash  $rel"
    }
}
if ($sums.Count -gt 0) {
    Set-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt') -Value $sums -Encoding ascii
}

Write-Host ''
Write-Host '== Release =='
Get-ChildItem -LiteralPath $release -File | Select-Object Name, @{n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize
if (Test-Path -LiteralPath (Join-Path $release 'SHA256SUMS.txt')) {
    Get-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt')
}
