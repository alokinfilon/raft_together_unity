# Interruption helper for a connected phone: puts the app in the background, optionally kills it, brings it back.
#   .\Tools\lifecycle-kill.ps1 [-Mode background|kill|trim|rotate] [-Repeat 1] [-Serial <serial>] [-Package com.example.raft.dev]
# background  home key, wait, bring the app back
# kill        home key, then `am kill` (what the system does to a background app), then start it again
# trim        send a memory trim signal; the app logs `PERF low_memory` to performance/perf-lines.txt (dev build)
# rotate      rotate to portrait and back (landscape app: the activity must keep its state)
# After each round the script reports whether the process came back and prints the last perf lines.
param(
    [ValidateSet('background', 'kill', 'trim', 'rotate')][string]$Mode = 'background',
    [int]$Repeat = 1,
    [string]$Serial = '',
    [string]$Package = 'com.example.raft.dev',
    [string]$Adb = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe'
)
$target = @(); if ($Serial) { $target = @('-s', $Serial) }
function Adb { & $Adb @target @args }
$activity = "$Package/com.unity3d.player.UnityPlayerGameActivity"
$data = "/sdcard/Android/data/$Package/files"
function ProcessId { (Adb shell pidof $Package | Out-String).Trim() }
$failed = 0
for ($round = 1; $round -le $Repeat; $round++) {
    if (-not (ProcessId)) { Adb shell am start -n $activity | Out-Null; Start-Sleep -Seconds 8 }
    $before = ProcessId
    switch ($Mode) {
        'background' { Adb shell input keyevent KEYCODE_HOME | Out-Null; Start-Sleep -Seconds 3; Adb shell am start -n $activity | Out-Null }
        'kill' { Adb shell input keyevent KEYCODE_HOME | Out-Null; Start-Sleep -Seconds 2; Adb shell am kill $Package | Out-Null; Start-Sleep -Seconds 2; Adb shell am start -n $activity | Out-Null }
        'trim' { Adb shell am send-trim-memory $before RUNNING_CRITICAL | Out-Null }
        'rotate' { Adb shell settings put system accelerometer_rotation 0 | Out-Null; Adb shell settings put system user_rotation 0 | Out-Null; Start-Sleep -Seconds 3; Adb shell settings put system user_rotation 1 | Out-Null }
    }
    Start-Sleep -Seconds 8
    $after = ProcessId
    $ok = [bool]$after
    if ($Mode -ne 'kill' -and $Mode -ne 'background') { $ok = $ok -and ($after -eq $before) }
    Write-Host ("round {0}: {1}  pid {2} -> {3}" -f $round, $(if ($ok) { 'app is alive' } else { 'APP IS GONE' }), $before, $after)
    if (-not $ok) { $failed++ }
}
$lines = Adb shell "tail -n 6 $data/performance/perf-lines.txt 2>/dev/null"
if ($lines) { Write-Host '--- last perf lines ---'; $lines | ForEach-Object { Write-Host $_ } }
if ($failed -gt 0) { Write-Host "$failed round(s) failed." -ForegroundColor Red; exit 1 }
exit 0
