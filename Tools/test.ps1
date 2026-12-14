# Runs the EditMode and PlayMode tests. Close the Unity editor first.
#   .\Tools\test.ps1
param([string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe')
$root = Split-Path -Parent $PSScriptRoot
New-Item -ItemType Directory -Force (Join-Path $root 'Logs') | Out-Null
$failed = $false
foreach ($platform in 'EditMode', 'PlayMode') {
    $log = Join-Path $root "Logs\test-$platform.log"
    $results = Join-Path $root "Logs\test-$platform.xml"
    Remove-Item -LiteralPath $results -ErrorAction SilentlyContinue   # an old result is not a pass
    $run = Start-Process -FilePath $Unity -Wait -PassThru -ArgumentList @('-batchmode', '-nographics',
        '-projectPath', "`"$root`"", '-runTests', '-testPlatform', $platform,
        '-testResults', "`"$results`"", '-logFile', "`"$log`"")
    if (-not (Test-Path -LiteralPath $results)) {
        Write-Host "$platform FAILED: no result file (exit $($run.ExitCode)). Log: $log" -ForegroundColor Red
        $failed = $true
        continue
    }
    [xml]$xml = Get-Content -LiteralPath $results
    $summary = $xml.'test-run'
    Write-Host "$platform result=$($summary.result) total=$($summary.total) passed=$($summary.passed) failed=$($summary.failed)"
    $xml.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { Write-Host "FAIL $($_.fullname): $($_.failure.message.'#cdata-section')" }
    if ($run.ExitCode -ne 0 -or $summary.result -ne 'Passed') { $failed = $true }
}
if ($failed) { exit 1 }
exit 0
