<#
Turns the Unity editor MCP (a development tool) on or off in Packages/manifest.json.

  Tools/dev-mcp.ps1 on     adds the two packages the MCP needs; the editor reloads
  Tools/dev-mcp.ps1 off    removes them; the committed manifest and lock come back

Why: the release gate and the tests refuse a package that is not in docs/third-party-register.md,
and refuse any vendor or network package (com.unity.services.*). The MCP package pulls one in, so
it must not be in a commit or a release build. Run "off" before tests, a commit or a build.
#>
param([Parameter(Mandatory=$true)][ValidateSet('on','off')][string]$State)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$manifest = 'Packages/manifest.json'
$lock = 'Packages/packages-lock.json'
$mcp = '    "com.coplaydev.unity-mcp": "https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#main",'
$auth = '    "com.unity.services.authentication": "3.9.0",'

if ($State -eq 'off') {
  # Only restore when removing the two MCP lines gives exactly the committed manifest, so no other
  # package change is lost.
  $norm = { param($s) (($s -split "`r?`n") | ForEach-Object { $_.TrimEnd() } | Where-Object { $_ -ne '' } | ForEach-Object { $_.TrimEnd(',') } | Sort-Object) -join "`n" }
  $now = & $norm ((Get-Content $manifest -Raw) -split "`r?`n" | Where-Object { $_ -notmatch 'unity-mcp|services\.authentication' } | Out-String)
  $head = & $norm ((git show "HEAD:$manifest") | Out-String)
  if ($now -ne $head) { throw 'The manifest has other changes besides the two MCP lines; remove them by hand.' }
  git checkout -- $manifest $lock
  Write-Host 'MCP off: manifest and lock are back to the committed state. The editor will reload.'
} else {
  $text = Get-Content $manifest -Raw
  if ($text -match 'unity-mcp') { Write-Host 'MCP is already on.'; return }
  $text = $text -replace '(?m)^(\s*"dependencies": \{\r?\n)', "`$1$mcp`n$auth`n"
  [IO.File]::WriteAllText((Resolve-Path $manifest), $text)
  Write-Host 'MCP on: open the editor, start the server in Window > MCP for Unity, then start a new Claude Code session.'
}
