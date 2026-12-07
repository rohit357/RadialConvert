[CmdletBinding(SupportsShouldProcess)]
param()

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'shell-common.ps1')

$lock = Enter-VerbLock
try {
    $keys = if ([IO.File]::Exists($logFile)) { Read-VerbLog } else {
        $root = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($associationRoot)
        if ($root) {
            try {
                foreach ($ext in $root.GetSubKeyNames()) {
                    if ($ext -match '^\.[a-z0-9]+\z') { "HKCU\$associationRoot\$ext\shell\RadialConvert" }
                }
            } finally { $root.Dispose() }
        }
    }
    $owned = @(foreach ($key in $keys) {
        $info = Get-VerbInfo $key
        if ($info -and $info.Owned) { $key }
        elseif ($info) { Write-Warning "Preserving unrecognized registration at $key" }
    })
    if (!$PSCmdlet.ShouldProcess("$($owned.Count) RadialConvert registrations", 'Unregister and clean up the installation log')) { return }
    foreach ($key in $owned) {
        Write-Verbose "Removing $key"
        [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($key.Substring(5), $false)
    }
    if ($owned.Count) { Update-ExplorerAssociations }
    if ([IO.File]::Exists($logFile)) { [IO.File]::Delete($logFile) }
    if ([IO.Directory]::Exists($stateDir) -and ![IO.Directory]::GetFileSystemEntries($stateDir).Length) {
        [IO.Directory]::Delete($stateDir)
    }
    Write-Output "Removed $($owned.Count) RadialConvert registrations."
} finally { $lock.ReleaseMutex(); $lock.Dispose() }
