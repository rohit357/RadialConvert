$associationRoot = 'Software\Classes\SystemFileAssociations'
$stateDir = Join-Path $env:LOCALAPPDATA 'RadialConvert'
$logFile = Join-Path $stateDir 'installed-keys.txt'
$owner = 'RadialConvert.RegistryVerb.v1'

function Read-VerbLog {
    if ([IO.File]::Exists($logFile)) {
        foreach ($key in [IO.File]::ReadAllLines($logFile)) {
            if ($key -notmatch '^HKCU\\Software\\Classes\\SystemFileAssociations\\\.[a-z0-9]+\\shell\\RadialConvert\z') {
                throw "Unexpected path in $logFile. Check the log before continuing."
            }
            $key
        }
    }
}

function Get-VerbInfo([string]$key) {
    $verb = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($key.Substring(5))
    if ($null -eq $verb) { return }
    try {
        $command = $verb.OpenSubKey('command')
        try {
            [pscustomobject]@{
                Owned = $verb.GetValue('RadialConvertOwner') -ceq $owner
                Label = $verb.GetValue('')
                Icon = $verb.GetValue('Icon')
                Model = $verb.GetValue('MultiSelectModel')
                Command = if ($command) { $command.GetValue('') }
            }
        } finally { if ($command) { $command.Dispose() } }
    } finally { $verb.Dispose() }
}

function Update-ExplorerAssociations {
    if (-not ('RadialConvert.ShellNotify' -as [type])) {
        Add-Type -Namespace RadialConvert -Name ShellNotify -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("shell32.dll")]
public static extern void SHChangeNotify(int eventId, uint flags, System.IntPtr item1, System.IntPtr item2);
'@
    }
    [RadialConvert.ShellNotify]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)
}

function Enter-VerbLock {
    $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    $mutex = [Threading.Mutex]::new($false, "Local\RadialConvert.Shell.$sid")
    try {
        if (!$mutex.WaitOne(0)) { throw 'Another shell integration operation is running.' }
    } catch [Threading.AbandonedMutexException] {
        # An interrupted registration leaves its write-ahead log available for recovery.
    } catch { $mutex.Dispose(); throw }
    $mutex
}
