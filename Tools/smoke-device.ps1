# Nightly device smoke: build, install, start, and prove the app is alive on the reference phone.
#   .\Tools\smoke-device.ps1 [-Variant qa|dev] [-SkipBuild] [-Serial <serial>] [-WaitSeconds 25] [-MinBattery 30]
# Fails loudly (exit 1, and a line in Logs\smoke-result.txt) when the phone is missing, locked or low on battery,
# when the build fails, when the app is not running after the wait, or, on a dev or QA build, when the
# cold-start marker (`PERF cold_start` in performance\perf-lines.txt) is missing. Appends the cold start time.
# A release App Bundle cannot be installed directly: derive APKs first (`Tools\bundle-to-apks.ps1`).
param(
    [ValidateSet('dev', 'qa')][string]$Variant = 'qa',
    [switch]$SkipBuild,
    [string]$Serial = '',
    [int]$WaitSeconds = 25,
    [int]$MinBattery = 30,
    [string]$Adb = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe'
)
$root = Split-Path -Parent $PSScriptRoot
New-Item -ItemType Directory -Force (Join-Path $root 'Logs') | Out-Null
$result = Join-Path $root 'Logs\smoke-result.txt'
$target = @(); if ($Serial) { $target = @('-s', $Serial) }
function Adb { & $Adb @target @args }
function Fail([string]$why) {
    $line = "{0} SMOKE FAILED ({1}): {2}" -f (Get-Date -Format s), $Variant, $why
    Add-Content -LiteralPath $result -Value $line
    Write-Host $line -ForegroundColor Red
    exit 1
}
$package = if ($Variant -eq 'qa') { 'com.example.raft.qa' } else { 'com.example.raft.dev' }

if (-not ((Adb devices) | Where-Object { $_ -match '\tdevice$' })) { Fail 'no phone is connected' }
$battery = [int]((Adb shell dumpsys battery | Select-String 'level:\s*(\d+)').Matches[0].Groups[1].Value)
if ($battery -lt $MinBattery) { Fail "battery is $battery percent" }
$locked = (Adb shell dumpsys window | Select-String 'mDreamingLockscreen=true|isStatusBarKeyguard=true|mShowingLockscreen=true')
if ($locked) { Fail 'the phone is locked' }

if (-not $SkipBuild) {
    & (Join-Path $PSScriptRoot 'build.ps1') -Variant $Variant -SkipTests
    if ($LASTEXITCODE -ne 0) { Fail 'the build failed' }
}
$apk = Join-Path $root "Builds\raft-$Variant.apk"
if (-not (Test-Path -LiteralPath $apk)) { Fail "no $apk" }
$install = Adb install -r $apk | Out-String
if ($install -notmatch 'Success') { Fail "install: $install" }
Adb shell am force-stop $package | Out-Null
$data = "/sdcard/Android/data/$package/files"
Adb shell "rm -f $data/performance/perf-lines.txt" | Out-Null
Adb shell am start -n "$package/com.unity3d.player.UnityPlayerGameActivity" | Out-Null
Start-Sleep -Seconds $WaitSeconds
$processId = (Adb shell pidof $package | Out-String).Trim()
if (-not $processId) { Fail 'the app is not running after the wait' }
$cold = ''
$lines = Adb shell "cat $data/performance/perf-lines.txt 2>/dev/null" | Out-String
if ($lines -match 'PERF cold_start ms=(\d+)') { $cold = $Matches[1] }
elseif ($Variant -ne 'release') { Fail 'the cold-start marker is missing: the app did not reach the menu' }
$ok = "{0} SMOKE OK ({1}): pid {2}, cold start {3} ms, battery {4}" -f (Get-Date -Format s), $Variant, $processId, $cold, $battery
Add-Content -LiteralPath $result -Value $ok
Write-Host $ok
exit 0
