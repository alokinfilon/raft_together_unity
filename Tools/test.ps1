# Runs the EditMode tests. Close the Unity editor first.
#   .\Tools\test.ps1
param([string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe')
$root = Split-Path -Parent $PSScriptRoot
$log = Join-Path $root 'Logs\test.log'
$results = Join-Path $root 'Logs\test-results.xml'
New-Item -ItemType Directory -Force (Join-Path $root 'Logs') | Out-Null
Remove-Item -LiteralPath $results -ErrorAction SilentlyContinue   # an old result is not a pass
$run = Start-Process -FilePath $Unity -Wait -PassThru -ArgumentList @('-batchmode', '-nographics',
    '-projectPath', "`"$root`"", '-runTests', '-testPlatform', 'EditMode',
    '-testResults', "`"$results`"", '-logFile', "`"$log`"")
if (-not (Test-Path -LiteralPath $results)) {
    Write-Host "TESTS FAILED: no result file (exit $($run.ExitCode)). Log: $log" -ForegroundColor Red
    exit 1
}
[xml]$xml = Get-Content -LiteralPath $results
$summary = $xml.'test-run'
Write-Host "result=$($summary.result) total=$($summary.total) passed=$($summary.passed) failed=$($summary.failed)"
$xml.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { Write-Host "FAIL $($_.fullname): $($_.failure.message.'#cdata-section')" }
if ($run.ExitCode -ne 0 -or $summary.result -ne 'Passed') { exit 1 }
exit 0
