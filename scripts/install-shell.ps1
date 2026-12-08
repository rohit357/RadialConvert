[CmdletBinding(SupportsShouldProcess)]
param([string]$ExePath)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'shell-common.ps1')
$exe = Resolve-RadialExecutable $ExePath
if ($PSCmdlet.ShouldProcess($exe, 'Register RadialConvert Explorer verbs')) {
    $process = Start-Process -FilePath $exe -ArgumentList '--install-shell' -Wait -PassThru -WindowStyle Hidden
    if ($process.ExitCode) { throw "Shell registration command failed with exit code $($process.ExitCode)." }
    $log = Join-Path $env:LOCALAPPDATA 'RadialConvert/installed-keys.txt'
    "Registered $(@(Get-Content -LiteralPath $log).Count) extensions for RadialConvert."
}
