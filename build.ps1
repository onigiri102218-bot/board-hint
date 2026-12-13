[CmdletBinding()]
param(
    [switch]$Test,
    [switch]$DesktopTest
)

$ErrorActionPreference = 'Stop'
$framework = if ([Environment]::Is64BitOperatingSystem) { 'Framework64' } else { 'Framework' }
$csc = Join-Path $env:WINDIR "Microsoft.NET\$framework\v4.0.30319\csc.exe"
if (!(Test-Path -LiteralPath $csc)) {
    throw 'The .NET Framework C# compiler was not found. Install .NET Framework 4.8 on Windows.'
}

$out = Join-Path $PSScriptRoot 'artifacts'
$null = New-Item -ItemType Directory -Path $out -Force
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
$metadata = Join-Path $env:WINDIR 'System32\WinMetadata'
if ([Environment]::Is64BitOperatingSystem -and ![Environment]::Is64BitProcess) {
    $metadata = Join-Path $env:WINDIR 'Sysnative\WinMetadata'
}
$ocrRefs = @('Foundation','Graphics','Storage','Media','Globalization') | ForEach-Object {
    '/reference:' + (Join-Path $metadata "Windows.$_.winmd")
}
function Compile([string[]]$CompilerArguments) {
    & $csc /nologo /optimize+ /codepage:65001 /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Runtime.dll /reference:System.Runtime.WindowsRuntime.dll @ocrRefs @CompilerArguments
    if ($LASTEXITCODE -ne 0) { throw "C# compilation failed ($LASTEXITCODE)." }
}

$app = Join-Path $out 'BoardHint.exe'
$icon = Join-Path $PSScriptRoot 'assets\board-hint.ico'
$manifest = Join-Path $PSScriptRoot 'src\app.manifest'
$appArgs = @('/target:winexe', "/out:$app")
if (Test-Path -LiteralPath $icon) { $appArgs += "/win32icon:$icon" }
if (Test-Path -LiteralPath $manifest) { $appArgs += "/win32manifest:$manifest" }
Compile ($appArgs + $sources)
Write-Output "Built $app"
if ($Test -or $DesktopTest) {
    $entryPoints = [ordered]@{ BoardRulesProbe = 'RuleCheck'; ChessHintProbe = 'ChessHintProbe'; EngineProbe = 'EngineProbe'; HintGridProbe = 'Probe'; LandlordProbe = 'LandlordProbe'; UciProbe = 'UciProbe' }
    if ($DesktopTest) { $entryPoints.Add('HomeProbe', 'HomeProbe'); $entryPoints.Add('WhiteHintProbe', 'WhiteHintProbe') }
    foreach ($suite in $entryPoints.Keys) {
        $exe = Join-Path $out "$suite.exe"
        $probe = Join-Path $PSScriptRoot "tests\$suite.cs"
        $extra = @()
        if ($suite -eq 'LiveChessProbe') { $extra = @(Join-Path $PSScriptRoot 'tests\ChessHintProbe.cs') }
        Compile (@('/target:exe', "/main:$($entryPoints[$suite])", "/out:$exe") + $sources + $probe + $extra)
        & $exe
        if ($LASTEXITCODE -ne 0) { throw "$suite failed ($LASTEXITCODE)." }
    }
}
