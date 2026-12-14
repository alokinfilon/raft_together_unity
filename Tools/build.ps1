# Builds the development APK into Builds\. Close the Unity editor first.
#   .\Tools\build.ps1
param([string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe')
$root = Split-Path -Parent $PSScriptRoot
$log = Join-Path $root 'Logs\build.log'
$run = Start-Process -FilePath $Unity -Wait -PassThru -ArgumentList @('-batchmode', '-quit', '-nographics',
    '-projectPath', "`"$root`"", '-buildTarget', 'Android',
    '-executeMethod', 'Game.Editor.Build.BuildScript.AndroidDev', '-logFile', "`"$log`"")
if ($run.ExitCode -ne 0) { Write-Host "BUILD FAILED. Log: $log" -ForegroundColor Red; exit 1 }
Write-Host "Built $(Join-Path $root 'Builds\raft-dev.apk')"
