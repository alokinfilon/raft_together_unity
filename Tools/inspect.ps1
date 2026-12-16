# Runs the artifact inspection gate on a built .apk or .aab and prints a pass or fail row list.
#   .\Tools\inspect.ps1 -Artifact Builds\raft-qa.apk [-DevTools]      (-DevTools for dev and QA builds)
# Exit 1 when any row fails. Warnings (stale thresholds) do not fail. Close the Unity editor first.
# Page-size alignment of native libraries: checked with zipalign when the Android build tools are installed
# (`zipalign -c -P 16 4 file.apk`); where they are not, the line says so and the check is still open.
param(
    [Parameter(Mandatory = $true)][string]$Artifact,
    [switch]$DevTools,
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe'
)
$root = Split-Path -Parent $PSScriptRoot
New-Item -ItemType Directory -Force (Join-Path $root 'Logs') | Out-Null
$full = (Resolve-Path -LiteralPath $Artifact).Path
$log = Join-Path $root 'Logs\inspect.log'
$args = @('-batchmode', '-nographics', '-quit', '-projectPath', "`"$root`"", '-executeMethod', 'Game.Editor.Build.ReleaseGate.InspectBatch',
    '-raftArtifact', "`"$full`"", '-logFile', "`"$log`"")
if ($DevTools) { $args += '-raftDevTools' }
$run = Start-Process -FilePath $Unity -Wait -PassThru -ArgumentList $args
Get-Content -LiteralPath $log | Where-Object { $_ -match '^INSPECT ' } | ForEach-Object { Write-Host $_ }
$zipalign = Get-ChildItem -Path (Join-Path (Split-Path $Unity) 'Data\PlaybackEngines\AndroidPlayer\SDK\build-tools') -Filter zipalign.exe -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
if ($full -like '*.apk' -and $zipalign) {
    & $zipalign.FullName -c -P 16 4 $full | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Host 'INSPECT FAIL page-size alignment (16 KB) is not met' -ForegroundColor Red; exit 1 }
    Write-Host 'INSPECT page-size alignment ok'
} else { Write-Host 'INSPECT page-size alignment NOT CHECKED (no zipalign or not an apk)' }
if ($run.ExitCode -ne 0) { Write-Host "inspection FAILED (exit $($run.ExitCode)). Log: $log" -ForegroundColor Red; exit 1 }
exit 0
