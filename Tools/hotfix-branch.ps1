param(
  [Parameter(Mandatory=$true)][string]$Issue,
  [Parameter(Mandatory=$true)][string]$Tag
)
$ErrorActionPreference = 'Stop'
if ($Issue -notmatch '^[A-Za-z0-9._-]+$') { throw "Issue name may only use letters, digits, dot, dash, underscore." }
git rev-parse --verify --quiet "refs/tags/$Tag" | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Tag '$Tag' does not exist. Branch hotfixes from the tag of the released build." }
git switch -c "fix/$Issue" $Tag
Write-Host "On fix/$Issue from $Tag. Next: smallest change, regression test, full tests, higher version code."
