# Validates every level and writes the residency list. Close the Unity editor first.
#   .\Tools\validate-content.ps1
# Exit 1 when a level has an error (its id is printed) or the textures are over budget.
param([string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe')
$root = Split-Path -Parent $PSScriptRoot
New-Item -ItemType Directory -Force (Join-Path $root 'Logs') | Out-Null
$failed = $false
foreach ($step in @(@('Game.Editor.Build.ContentChecks.ValidateAllLevels', 'content'), @('Game.Editor.Build.ResidencyReport.WriteArtifact', 'residency'))) {
    $log = Join-Path $root "Logs\validate-$($step[1]).log"
    $run = Start-Process -FilePath $Unity -Wait -PassThru -ArgumentList @('-batchmode', '-nographics',
        '-projectPath', "`"$root`"", '-executeMethod', $step[0], '-logFile', "`"$log`"")
    Get-Content -LiteralPath $log | Where-Object { $_ -match '^CONTENT ' -or $_ -match 'Level validation' } | ForEach-Object { Write-Host $_ }
    if ($run.ExitCode -ne 0) { Write-Host "$($step[1]) FAILED (exit $($run.ExitCode)). Log: $log" -ForegroundColor Red; $failed = $true }
}
if ($failed) { exit 1 }
exit 0
