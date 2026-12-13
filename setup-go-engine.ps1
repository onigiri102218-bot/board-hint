[CmdletBinding()]
param([switch]$Force)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$dest=Join-Path $root 'dist\engine\go'
$url='https://github.com/pasky/pachi/releases/download/pachi-12.90/pachi-12.90-win64-avx.zip'
$zip=Join-Path $env:TEMP 'pachi-12.90-win64-avx.zip'
if((Test-Path (Join-Path $dest 'katago_cpu.exe')) -and !$Force){Write-Host 'Go engine already installed.';exit 0}
New-Item -ItemType Directory -Force -Path $dest | Out-Null
if(!(Test-Path $zip)){Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing}
$tmp=Join-Path $env:TEMP ('pachi-'+[guid]::NewGuid().ToString('N'))
Expand-Archive -LiteralPath $zip -DestinationPath $tmp -Force
$src=(Get-ChildItem $tmp -Directory | Select-Object -First 1).FullName
Copy-Item -Path (Join-Path $src '*') -Destination $dest -Recurse -Force
Remove-Item $tmp -Recurse -Force
if(!(Test-Path (Join-Path $dest 'katago_cpu.exe'))){throw 'KataGo CPU engine missing after extraction.'}
Write-Host "Installed Go engine (KataGo CPU/Pachi) in $dest"
