[CmdletBinding(SupportsShouldProcess)]
param([string]$ExePath)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'shell-common.ps1')
$exe = Resolve-RadialExecutable $ExePath
if ($PSCmdlet.ShouldProcess($exe, 'Unregister RadialConvert Explorer verbs')) {
    $process = Start-Process -FilePath $exe -ArgumentList '--uninstall-shell' -Wait -PassThru -WindowStyle Hidden
    if ($process.ExitCode) { throw "Shell registration command failed with exit code $($process.ExitCode)." }
    'Removed RadialConvert shell registration.'
}
