# Copies one build's archive folder (Builds\archive\<number>-<variant>) to a second place and checks the copy.
#   .\Tools\archive.ps1 -Number 3 -Variant qa -To D:\raft-archive
# Fails when the folder is missing, a file did not copy, or the symbols file is absent for qa and release.
param([Parameter(Mandatory = $true)][int]$Number, [Parameter(Mandatory = $true)][string]$Variant, [Parameter(Mandatory = $true)][string]$To)
$root = Split-Path -Parent $PSScriptRoot
$from = Join-Path $root "Builds\archive\$Number-$Variant"
if (-not (Test-Path -LiteralPath $from)) { Write-Host "No archive entry $from" -ForegroundColor Red; exit 1 }
$dest = Join-Path $To "$Number-$Variant"
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item -Path (Join-Path $from '*') -Destination $dest -Recurse -Force
$missing = Get-ChildItem -LiteralPath $from -Recurse -File | Where-Object { -not (Test-Path -LiteralPath (Join-Path $dest $_.FullName.Substring($from.Length + 1))) }
if ($missing) { Write-Host "Not copied: $($missing.Name -join ', ')" -ForegroundColor Red; exit 1 }
if ($Variant -ne 'dev' -and -not (Get-ChildItem -LiteralPath $dest -Recurse -Filter '*symbols*' -ErrorAction SilentlyContinue)) { Write-Host 'The symbols are not in the copy.' -ForegroundColor Red; exit 1 }
Write-Host "Archived $Number-$Variant to $dest"
exit 0
