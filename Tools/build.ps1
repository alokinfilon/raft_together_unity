# Runs the tests, then builds an Android APK into Builds\. Close the Unity editor first.
# None of the variants may be published yet: all are signed with the debug key.
#   .\Tools\build.ps1                                   the development build
#   .\Tools\build.ps1 -Variant release -Version 0.2.0 -BuildNumber 2
# dev and qa carry the developer tools (qa is a release-style build, not a Development build); release does not.
# qa and release need a committed tree, are inspected by the release gate, and are kept under Builds\archive\<n>-<variant>\.
param(
    [ValidateSet('dev', 'qa', 'release')][string]$Variant = 'dev',
    [ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version = '0.1.0',
    [ValidateRange(1, 2100000000)][int]$BuildNumber = 1,
    [switch]$SkipTests,
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe'
)
$root = Split-Path -Parent $PSScriptRoot
$log = Join-Path $root 'Logs\build.log'
New-Item -ItemType Directory -Force (Join-Path $root 'Logs') | Out-Null

$commit = 'none'
$dirty = $true
$head = git -C $root rev-parse --short HEAD
if ($LASTEXITCODE -eq 0) {
    $commit = "$head"
    $dirty = [bool](git -C $root status --porcelain)
}
if ($dirty -and $Variant -ne 'dev') {
    Write-Host "BUILD FAILED: $Variant builds need a clean, committed tree." -ForegroundColor Red
    exit 1
}
if ($dirty) {
    Write-Warning 'The working tree has uncommitted changes. This build must not be handed to anyone.'
    $commit = "$commit-dirty"
}

if (-not $SkipTests) {
    & (Join-Path $PSScriptRoot 'test.ps1') -Unity $Unity
    if ($LASTEXITCODE -ne 0) { Write-Host 'BUILD FAILED: the tests did not pass.' -ForegroundColor Red; exit 1 }
}

$run = Start-Process -FilePath $Unity -Wait -PassThru -ArgumentList @('-batchmode', '-quit', '-nographics',
    '-projectPath', "`"$root`"", '-buildTarget', 'Android', '-executeMethod', 'Game.Editor.Build.BuildScript.Android',
    '-raftVariant', $Variant, '-raftVersion', $Version, '-raftBuildNumber', $BuildNumber, '-raftCommit', $commit,
    '-logFile', "`"$log`"")
if ($run.ExitCode -ne 0) { Write-Host "BUILD FAILED. Log: $log" -ForegroundColor Red; exit 1 }
Write-Host "Built $(Join-Path $root "Builds\raft-$Variant.$(if ($Variant -eq 'release') { 'aab' } else { 'apk' })")"
