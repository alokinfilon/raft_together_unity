# DRAFT, never run: needs a phone with USB debugging and a qa build installed.
# Starts the app, waits a random time, force-stops it, and repeats. Between repetitions the
# person (or a later driver) plays to a result so that a commit is in flight when the kill comes.
# After the loop, launch the app and check by hand: the profile loads, nothing was reset silently
# (docs/test-procedures/D-04.md).
param(
    [string]$Package = 'com.example.raft.qa',
    [int]$Repetitions = 20,
    [int]$MinMs = 200,
    [int]$MaxMs = 4000
)
$adb = (Get-Command adb -ErrorAction SilentlyContinue)
if (-not $adb) { Write-Host 'adb not found' -ForegroundColor Red; exit 1 }
if (-not (& adb devices | Select-String -Pattern '\tdevice$')) { Write-Host 'no phone connected' -ForegroundColor Red; exit 1 }
for ($i = 1; $i -le $Repetitions; $i++) {
    & adb shell monkey -p $Package -c android.intent.category.LAUNCHER 1 | Out-Null
    Read-Host "[$i/$Repetitions] play to a result, then press Enter to start the kill timer" | Out-Null
    Start-Sleep -Milliseconds (Get-Random -Minimum $MinMs -Maximum $MaxMs)
    & adb shell am force-stop $Package
    Write-Host "[$i/$Repetitions] killed"
}
Write-Host 'Done. Launch the app and follow D-04 for the check.'
