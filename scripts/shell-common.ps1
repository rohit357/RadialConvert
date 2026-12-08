function Resolve-RadialExecutable([string]$ExePath) {
    if (!$ExePath) {
        $root = Split-Path $PSScriptRoot
        $ExePath = @('Release', 'Debug') | ForEach-Object {
            Join-Path $root "src\RadialConvert\bin\$_\net8.0-windows\RadialConvert.exe"
        } | Where-Object { [IO.File]::Exists($_) } | Select-Object -First 1
        if (!$ExePath) { throw 'Build RadialConvert first or supply -ExePath.' }
    }
    $file = Get-Item -LiteralPath $ExePath
    if ($file -isnot [IO.FileInfo] -or $file.Extension -ine '.exe') { throw 'Expected an executable file.' }
    $file.FullName
}
