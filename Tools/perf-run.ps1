# Runs the scripted performance run on a connected phone and pulls the record.
#   .\Tools\perf-run.ps1 [-Serial <adb serial>] [-OutDir docs\performance-records] [-Package com.example.raft.dev]
# The build must be a development build (it holds the dev tools). Put the phone on a fixed brightness,
# close other apps, and keep it UNPLUGGED from charging if you can (the note goes into the record name).
# Exit 0 and the path of the record when one arrives; exit 1 when none arrives in time, so a run that
# was cut short (cable pulled, app crashed) fails instead of passing quietly.
param(
    [string]$Serial = '',
    [string]$Package = 'com.example.raft.dev',
    [string]$OutDir = '',
    [int]$TimeoutSeconds = 420,
    [string]$Adb = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe'
)
$root = Split-Path -Parent $PSScriptRoot
if (-not $OutDir) { $OutDir = Join-Path $root 'docs\performance-records' }
New-Item -ItemType Directory -Force $OutDir | Out-Null
$target = @(); if ($Serial) { $target = @('-s', $Serial) }
function Adb { & $Adb @target @args }

$devices = (Adb devices) | Select-Object -Skip 1 | Where-Object { $_ -match '\tdevice$' }
if (-not $devices) { Write-Host 'No phone is connected.' -ForegroundColor Red; exit 1 }
$data = "/sdcard/Android/data/$Package/files"
Adb shell am force-stop $Package | Out-Null
$before = @(Adb shell "ls $data/performance 2>/dev/null") | ForEach-Object { $_.Trim() } | Where-Object { $_ -like 'run-*.json' }
$request = Join-Path ([IO.Path]::GetTempPath()) 'perf-request.txt'
Set-Content -LiteralPath $request -Value 'run' -Encoding ascii
Adb shell "rm -f $data/performance/perf-lines.txt" | Out-Null   # lines of this run only
Adb push $request "$data/perf-request.txt" | Out-Null
Adb shell am start -n "$Package/com.unity3d.player.UnityPlayerGameActivity" | Out-Null
Write-Host "Run started on the phone. Waiting up to $TimeoutSeconds s for the record..."
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$found = $null
while ((Get-Date) -lt $deadline -and -not $found) {
    Start-Sleep -Seconds 5
    $now = @(Adb shell "ls $data/performance 2>/dev/null") | ForEach-Object { $_.Trim() } | Where-Object { $_ -like 'run-*.json' }
    $found = $now | Where-Object { $before -notcontains $_ } | Select-Object -Last 1
}
if (-not $found) {
    Write-Host 'No record arrived. The run did not finish (phone unplugged, app closed or stuck?).' -ForegroundColor Red
    exit 1
}
$local = Join-Path $OutDir $found
Adb pull "$data/performance/$found" $local | Out-Null
if (-not (Test-Path -LiteralPath $local)) { Write-Host 'The record could not be copied.' -ForegroundColor Red; exit 1 }
$lines = Join-Path $OutDir ($found -replace "\.json$", ".lines.txt")
Adb pull "$data/performance/perf-lines.txt" $lines 2>$null | Out-Null
Write-Host "Record: $local"
exit 0
