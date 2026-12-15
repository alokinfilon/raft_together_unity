# Sets the Unity YAML merge tool in this repository's git config. Run once on every machine:
#   .\Tools\setup-merge.ps1
# The .gitattributes file already says which files use it.
param([string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe')
$root = Split-Path -Parent $PSScriptRoot
$merge = Join-Path (Split-Path -Parent $Unity) 'Data\Tools\UnityYAMLMerge.exe'
if (-not (Test-Path $merge)) { Write-Host "UnityYAMLMerge not found at $merge" -ForegroundColor Red; exit 1 }
$unix = $merge -replace '\\', '/'
git -C $root config merge.tool unityyamlmerge
git -C $root config mergetool.unityyamlmerge.trustExitCode false
git -C $root config mergetool.unityyamlmerge.cmd "'$unix' merge -p `"`$BASE`" `"`$REMOTE`" `"`$LOCAL`" `"`$MERGED`""
git -C $root config merge.unityyamlmerge.name 'Unity YAML merge'
git -C $root config merge.unityyamlmerge.driver "'$unix' merge -h -p --force %O %B %A %A"
Write-Host "merge tool set: $(git -C $root config --get merge.tool)"
