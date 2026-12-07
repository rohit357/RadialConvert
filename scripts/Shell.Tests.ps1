# Integration test against the current user's real Explorer registrations.
Describe 'RadialConvert shell registration' {
    It 'previews, registers the matrix idempotently, and uninstalls only the logged verbs' {
        $ErrorActionPreference = 'Stop'
        $install = Join-Path $PSScriptRoot 'install-shell.ps1'
        $uninstall = Join-Path $PSScriptRoot 'uninstall-shell.ps1'
        $repo = Split-Path $PSScriptRoot
        $exe = @('Release', 'Debug') | ForEach-Object {
            Join-Path $repo "src\RadialConvert\bin\$_\net8.0-windows\RadialConvert.exe"
        } | Where-Object { [IO.File]::Exists($_) } | Select-Object -First 1
        if (!$exe) { throw 'Build RadialConvert before running the shell tests.' }
        $matrix = Get-Content -Raw -LiteralPath (Join-Path (Split-Path $exe) 'conversions.json') | ConvertFrom-Json
        $state = Join-Path $env:LOCALAPPDATA 'RadialConvert'
        $keys = @($matrix.PSObject.Properties.Name | ForEach-Object {
            "HKCU:\Software\Classes\SystemFileAssociations\.$_\shell\RadialConvert"
        })
        if ((Test-Path -LiteralPath $state) -or @($keys | Where-Object { Test-Path -LiteralPath $_ }).Count) {
            throw 'Shell tests require a clean registration. Existing state was preserved.'
        }
        & $install -ExePath $exe -WhatIf
        (Test-Path -LiteralPath $state) | Should Be $false
        @($keys | Where-Object { Test-Path -LiteralPath $_ }).Count | Should Be 0
        try {
            & $install -ExePath $exe
            & $install -ExePath $exe
            & $uninstall -WhatIf
            foreach ($ext in 'png', 'mp4') {
                $key = Get-Item -LiteralPath "HKCU:\Software\Classes\SystemFileAssociations\.$ext\shell\RadialConvert"
                $key.GetValue('') | Should Be 'Convert...'
                $key.GetValue('MultiSelectModel') | Should Be 'Single'
                $key.GetValue('Icon') | Should Be ('"{0}",0' -f $exe)
                $sub = $key.OpenSubKey('command')
                try { $sub.GetValue('') | Should Be ('"{0}" "%1"' -f $exe) } finally { $sub.Dispose(); $key.Dispose() }
            }
            $log = Join-Path $state 'installed-keys.txt'
            $lines = @(Get-Content -LiteralPath $log)
            $lines.Count | Should Be $keys.Count
            foreach ($key in $keys) {
                (Test-Path -LiteralPath $key) | Should Be $true
                ($lines -contains $key.Replace('HKCU:', 'HKCU')) | Should Be $true
            }
        } finally {
            if ([IO.File]::Exists((Join-Path $state 'installed-keys.txt'))) { & $uninstall }
        }
        @($keys | Where-Object { Test-Path -LiteralPath $_ }).Count | Should Be 0
        (Test-Path -LiteralPath $state) | Should Be $false
    }
}
