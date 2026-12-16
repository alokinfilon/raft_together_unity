# Proves the build gate catches what it should: runs the seeded-violation tests (permission, debuggable flag,
# development assemblies, ad library, unlisted component, other processor, size, key material, committed
# GAME_DEV, wrong API or editor, duplicate build number, expired exception, stale thresholds) and, when the
# working tree is dirty, that a QA build is refused. Close the Unity editor first.
param([string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe')
$root = Split-Path -Parent $PSScriptRoot
New-Item -ItemType Directory -Force (Join-Path $root 'Logs') | Out-Null
$results = Join-Path $root 'Logs\selftest.xml'
Remove-Item -LiteralPath $results -ErrorAction SilentlyContinue
$filter = 'Game.Tests.EditMode.InspectionRuleTests;Game.Tests.EditMode.ReleaseGateTests;Game.Tests.EditMode.DebugToolsTests;Game.Tests.EditMode.MobileTests'
$run = Start-Process -FilePath $Unity -Wait -PassThru -ArgumentList @('-batchmode', '-nographics', '-projectPath', "`"$root`"",
    '-runTests', '-testPlatform', 'EditMode', '-testFilter', "`"$filter`"", '-testResults', "`"$results`"", '-logFile', "`"$(Join-Path $root 'Logs\selftest.log')`"")
if (-not (Test-Path -LiteralPath $results)) { Write-Host 'SELFTEST FAILED: no result file' -ForegroundColor Red; exit 1 }
[xml]$xml = Get-Content -LiteralPath $results
$s = $xml.'test-run'
Write-Host "selftest result=$($s.result) total=$($s.total) passed=$($s.passed) failed=$($s.failed)"
$failed = ($s.result -ne 'Passed' -or [int]$s.total -lt 10)
if ($failed -and [int]$s.total -lt 10) { Write-Host 'too few tests ran' -ForegroundColor Red }
if (git -C $root status --porcelain) {
    & (Join-Path $PSScriptRoot 'build.ps1') -Variant qa -SkipTests *> $null
    if ($LASTEXITCODE -eq 0) { Write-Host 'SELFTEST FAILED: a QA build was made from a dirty tree' -ForegroundColor Red; $failed = $true }
    else { Write-Host 'dirty tree refused for a QA build: ok' }
} else { Write-Host 'dirty-tree refusal not exercised: the tree is clean' }
if ($failed) { exit 1 }
exit 0
