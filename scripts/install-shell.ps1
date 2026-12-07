[CmdletBinding(SupportsShouldProcess)]
param([string]$ExePath)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'shell-common.ps1')

if (!$ExePath) {
    $root = Split-Path $PSScriptRoot
    $ExePath = @('Release', 'Debug') | ForEach-Object {
        Join-Path $root "src\RadialConvert\bin\$_\net8.0-windows\RadialConvert.exe"
    } | Where-Object { [IO.File]::Exists($_) } | Select-Object -First 1
    if (!$ExePath) { throw 'Build RadialConvert first or supply -ExePath.' }
}
$file = Get-Item -LiteralPath $ExePath
if ($file -isnot [IO.FileInfo] -or $file.Extension -ine '.exe') { throw 'Expected an executable file.' }
$exe = $file.FullName
$matrix = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $file.DirectoryName 'conversions.json') | ConvertFrom-Json
$keys = @(foreach ($ext in $matrix.PSObject.Properties.Name) {
    if ($ext -notmatch '^[a-z0-9]+\z') { throw "Invalid extension '$ext'." }
    "HKCU\$associationRoot\.$ext\shell\RadialConvert"
})
if (!$keys.Count) { throw 'The matrix has no input extensions.' }
$command = '"{0}" "%1"' -f $exe
$icon = '"{0}",0' -f $exe

$lock = Enter-VerbLock
try {
    $old = @(Read-VerbLog)
    foreach ($key in $old) {
        if ($key -notin $keys -and (Get-VerbInfo $key)) { throw 'Matrix inputs changed. Uninstall the old registration first.' }
    }
    $changes = @(foreach ($key in $keys) {
        $info = Get-VerbInfo $key
        if ($info -and !$info.Owned) { throw "Existing key has a different or unknown owner: $key" }
        if (!$info -or $info.Command -cne $command -or $info.Icon -cne $icon -or
            $info.Label -cne 'Convert...' -or $info.Model -cne 'Single') {
            [pscustomobject]@{ Key = $key; Exists = [bool]$info }
        }
    })
    if (!$PSCmdlet.ShouldProcess("$($keys.Count) extensions for $exe", 'Register Explorer Convert... verb')) { return }
    [IO.Directory]::CreateDirectory($stateDir) | Out-Null
    foreach ($change in $changes) {
        if ($change.Exists) {
            $ext = $change.Key.Split('\')[-3]
            $backup = Join-Path $stateDir ("backup-{0}-{1}.reg" -f $ext, [guid]::NewGuid())
            & "$env:SystemRoot\System32\reg.exe" export $change.Key $backup | Out-Null
            if ($LASTEXITCODE) { throw "Backup failed for $($change.Key)." }
            Write-Verbose "Backed up $($change.Key) to $backup"
        }
    }
    # Commit the recovery list before the first registry write.
    $pending = Join-Path $stateDir ([guid]::NewGuid().ToString() + '.tmp')
    try {
        [IO.File]::WriteAllLines($pending, [string[]]$keys)
        if ([IO.File]::Exists($logFile)) { [IO.File]::Replace($pending, $logFile, [NullString]::Value) }
        else { [IO.File]::Move($pending, $logFile) }
    } finally { [IO.File]::Delete($pending) }
    foreach ($change in $changes) {
        Write-Verbose "Registering $($change.Key)"
        $verb = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($change.Key.Substring(5))
        try {
            $verb.SetValue('RadialConvertOwner', $owner)
            $verb.SetValue('', 'Convert...')
            $verb.SetValue('Icon', $icon)
            $verb.SetValue('MultiSelectModel', 'Single')
            $sub = $verb.CreateSubKey('command')
            try { $sub.SetValue('', $command) } finally { $sub.Dispose() }
        } finally { $verb.Dispose() }
    }
    if ($changes.Count) { Update-ExplorerAssociations }
    Write-Output "Registered $($keys.Count) extensions for RadialConvert."
} finally { $lock.ReleaseMutex(); $lock.Dispose() }
