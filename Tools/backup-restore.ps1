# Backup and restore check for the app's saved files on a connected phone (D-10 helper).
#   .\Tools\backup-restore.ps1 -Step save|backup|uninstall|restore|show [-Serial <serial>] [-Package ...]
# save       copies the app's files to a folder on this computer (what the rules say should travel)
# backup     asks the phone's backup service to back up the package now (`bmgr backupnow`)
# uninstall  keeps the data off the phone: removes the app
# restore    after reinstalling, asks the backup service to restore it (`bmgr restore`) and lists the files
# show       lists the files the app has now with sizes
# The cloud backup transport depends on the phone and the account; if `bmgr` says the transport is not
# available, the result is recorded as "not reproducible on this phone" in the D-10 sheet. The files that must
# come back are profile.sav, profile.bak and settings.json; consent.dat, profile.tmp and quarantine must not.
param(
    [Parameter(Mandatory = $true)][ValidateSet('save', 'backup', 'uninstall', 'restore', 'show')][string]$Step,
    [string]$Serial = '',
    [string]$Package = 'com.example.raft.dev',
    [string]$Folder = '',
    [string]$Adb = 'C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe'
)
$root = Split-Path -Parent $PSScriptRoot
if (-not $Folder) { $Folder = Join-Path $root 'Logs\backup-copy' }
$target = @(); if ($Serial) { $target = @('-s', $Serial) }
function Adb { & $Adb @target @args }
$data = "/sdcard/Android/data/$Package/files"
switch ($Step) {
    'save' { New-Item -ItemType Directory -Force $Folder | Out-Null; Adb pull $data $Folder | Out-Null; Write-Host "Copied to $Folder" }
    'backup' { Adb shell bmgr enabled; Adb shell bmgr backupnow $Package }
    'uninstall' { Adb uninstall $Package }
    'restore' { Adb shell bmgr restore $Package; Start-Sleep -Seconds 5; Adb shell "ls -la $data" }
    'show' { Adb shell "ls -la $data" }
}
exit 0
