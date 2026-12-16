# Turns a native crash log from an archived build into a readable stack with the NDK's ndk-stack.
#   .\Tools\symbolicate.ps1 -Number 3 -Variant qa -Log crash.txt
# Takes the symbols of that build from Builds\archive\<n>-<variant> (the .symbols.zip Unity wrote), unpacks the
# arm64 libraries, and runs ndk-stack. Managed (IL2CPP) frames need the il2cpp mapping as well: verify on the pinned version.
param([Parameter(Mandatory = $true)][int]$Number, [Parameter(Mandatory = $true)][string]$Variant, [Parameter(Mandatory = $true)][string]$Log,
      [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe')
$root = Split-Path -Parent $PSScriptRoot
$entry = Join-Path $root "Builds\archive\$Number-$Variant"
$zip = Get-ChildItem -LiteralPath $entry -Recurse -Filter '*.symbols.zip' -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $zip) { Write-Host "No symbols zip in $entry" -ForegroundColor Red; exit 1 }
$ndk = Get-ChildItem -Path (Join-Path (Split-Path $Unity) 'Data\PlaybackEngines\AndroidPlayer\NDK') -Filter ndk-stack.cmd -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $ndk) { $ndk = Get-ChildItem -Path (Join-Path (Split-Path $Unity) 'Data\PlaybackEngines\AndroidPlayer\NDK') -Filter ndk-stack.exe -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1 }
if (-not $ndk) { Write-Host 'ndk-stack was not found in the Unity NDK folder' -ForegroundColor Red; exit 1 }
$work = Join-Path ([IO.Path]::GetTempPath()) "symbols-$Number-$Variant"
Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
Expand-Archive -LiteralPath $zip.FullName -DestinationPath $work
$libs = Get-ChildItem -LiteralPath $work -Recurse -Directory -Filter 'arm64-v8a' | Select-Object -First 1
if (-not $libs) { Write-Host 'No arm64-v8a symbols in the zip' -ForegroundColor Red; exit 1 }
Get-Content -LiteralPath $Log | & $ndk.FullName -sym $libs.FullName
exit $LASTEXITCODE
