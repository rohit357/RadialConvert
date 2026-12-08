[CmdletBinding()]
param([switch]$Check)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$matrix = Get-Content -Raw -LiteralPath (Join-Path $root 'conversions.json') | ConvertFrom-Json
$path = Join-Path $root 'README.md'
$readme = [IO.File]::ReadAllText($path)
$rows = foreach ($inputType in $matrix.PSObject.Properties) {
    '| {0} | {1} |' -f $inputType.Name, ($inputType.Value.outputExt -join ', ')
}
$block = @('<!-- formats:start -->','| Input | Outputs |','| --- | --- |') + $rows + '<!-- formats:end -->'
$pattern = '(?s)<!-- formats:start -->.*?<!-- formats:end -->'
if (![Regex]::IsMatch($readme,$pattern)) { throw 'README format markers missing.' }
$newline = if ($readme.Contains([char]13)) { [Environment]::NewLine } else { [char]10 }
$updated = [Regex]::Replace($readme,$pattern,($block -join $newline))
if ($Check) { if ($updated -cne $readme) { throw 'Regenerate the format table with scripts/update-formats.ps1.' } }
else { [IO.File]::WriteAllText($path,$updated) }
