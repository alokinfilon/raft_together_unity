# Compares two performance records and flags a regression of more than 10 percent.
#   .\Tools\perf-compare.ps1 -Baseline <record.json> -Candidate <record.json> [-Threshold 0.10]
# Compared per level: load time and the 95th percentile frame time; also the average retry time,
# the memory reserved at the end, and any level that did not finish. Exit 1 when anything is flagged.
param(
    [Parameter(Mandatory = $true)][string]$Baseline,
    [Parameter(Mandatory = $true)][string]$Candidate,
    [double]$Threshold = 0.10
)
$a = Get-Content -LiteralPath $Baseline -Raw | ConvertFrom-Json
$b = Get-Content -LiteralPath $Candidate -Raw | ConvertFrom-Json
$flags = New-Object System.Collections.Generic.List[string]
function Check([string]$what, [double]$old, [double]$new) {
    if ($old -le 0) { return }
    $change = ($new - $old) / $old
    $line = '{0,-38} {1,10:0.###} -> {2,10:0.###}  {3,7:+0.0%;-0.0%}' -f $what, $old, $new, $change
    if ($change -gt $Threshold) { $flags.Add($line); Write-Host "REGRESSION $line" -ForegroundColor Red }
    else { Write-Host "ok         $line" }
}
foreach ($level in $b.levels) {
    $old = $a.levels | Where-Object { $_.id -eq $level.id } | Select-Object -First 1
    if ($level.outcome -like 'failed*') { $flags.Add("$($level.id): $($level.outcome)"); Write-Host "REGRESSION $($level.id): $($level.outcome)" -ForegroundColor Red }
    if (-not $old) { Write-Host "new        $($level.id) has no baseline"; continue }
    Check "$($level.id) load seconds" $old.loadSeconds $level.loadSeconds
    Check "$($level.id) p95 ms" $old.p95Ms $level.p95Ms
}
function Mean($list) { if (-not $list -or $list.Count -eq 0) { return 0 }; return ($list | Measure-Object -Average).Average }
Check 'retry seconds (average)' (Mean $a.retrySeconds) (Mean $b.retrySeconds)
Check 'memory reserved at end (MB)' $a.memoryMb.reservedAtEnd $b.memoryMb.reservedAtEnd
if ($flags.Count -gt 0) { Write-Host "$($flags.Count) regression(s) over $([int]($Threshold * 100)) percent." -ForegroundColor Red; exit 1 }
Write-Host 'No regression.'
exit 0
