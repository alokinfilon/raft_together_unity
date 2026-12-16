# Derives device APKs from the release App Bundle with bundletool, so the nightly smoke tests the file the store would send.
#   .\Tools\bundle-to-apks.ps1 -Bundle Builds\raft-release.aab -BundleTool C:\tools\bundletool.jar [-Universal]
# The upload key is read from the environment (RAFT_KEYSTORE, RAFT_KEYSTORE_PASS, RAFT_KEY_ALIAS, RAFT_KEY_PASS); with
# none set the APKs are signed with bundletool's debug key and are for the team only. Needs Java and bundletool;
# neither is installed on this machine yet, so this script has not been run (verify the bundletool flags on the version you install).
param([Parameter(Mandatory = $true)][string]$Bundle, [Parameter(Mandatory = $true)][string]$BundleTool, [switch]$Universal)
$root = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path -LiteralPath $Bundle)) { Write-Host "No bundle at $Bundle" -ForegroundColor Red; exit 1 }
if (-not (Test-Path -LiteralPath $BundleTool)) { Write-Host "bundletool not found at $BundleTool" -ForegroundColor Red; exit 1 }
$out = Join-Path $root 'Builds\raft-release.apks'
Remove-Item -LiteralPath $out -ErrorAction SilentlyContinue
$cmd = @('-jar', $BundleTool, 'build-apks', "--bundle=$Bundle", "--output=$out")
if ($Universal) { $cmd += '--mode=universal' }
if ($env:RAFT_KEYSTORE) { $cmd += @("--ks=$env:RAFT_KEYSTORE", "--ks-pass=env:RAFT_KEYSTORE_PASS", "--ks-key-alias=$env:RAFT_KEY_ALIAS", "--key-pass=env:RAFT_KEY_PASS") }
& java @cmd
if ($LASTEXITCODE -ne 0) { Write-Host 'bundletool failed' -ForegroundColor Red; exit 1 }
Write-Host "Wrote $out (install with: java -jar bundletool.jar install-apks --apks=$out)"
exit 0
