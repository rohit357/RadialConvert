[CmdletBinding()]
param([string]$Compiler)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content -Raw -LiteralPath (Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.Version
if ($env:GITHUB_REF_TYPE -eq 'tag' -and $env:GITHUB_REF_NAME -cne "v$version") {
    throw "Release tag must match v$version from Directory.Build.props."
}
if (!$Compiler) {
    $Compiler = @((Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source,
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") |
        Where-Object { $_ -and [IO.File]::Exists($_) } | Select-Object -First 1
}
if (!$Compiler) { throw 'Install Inno Setup 6 or pass -Compiler with the ISCC.exe path.' }

$artifacts = Join-Path $root 'artifacts'
$release = Join-Path $artifacts "release\$version"
[IO.Directory]::CreateDirectory($release) | Out-Null
# A fresh staging directory keeps deleted files from previous publishes out of both packages.
$stage = Join-Path $artifacts ([guid]::NewGuid().ToString('N'))
$payload = Join-Path $stage 'publish'
try {
    dotnet publish (Join-Path $root 'src/RadialConvert') -c Release -p:PublishProfile=Windows -p:DebugType=None -o $payload
    if ($LASTEXITCODE) { throw 'Self-contained publish failed.' }
    Copy-Item -LiteralPath (Join-Path $root 'LICENSE'), (Join-Path $root 'THIRD_PARTY_NOTICES.md') -Destination $payload
    Copy-Item -LiteralPath (Join-Path $root 'installer/PORTABLE.txt') -Destination (Join-Path $payload 'README.txt')
    $cache = (dotnet nuget locals global-packages --list) -replace '^.*?:\s*',''
    $deps = Get-Content -Raw -LiteralPath (Join-Path $payload 'RadialConvert.deps.json') | ConvertFrom-Json
    foreach ($pack in 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App') {
        $library = @($deps.libraries.PSObject.Properties.Name | Where-Object { $_ -like "runtimepack.$pack.Runtime.win-x64/*" })
        if ($library.Count -ne 1) { throw "Cannot identify runtime version for $pack." }
        $packDir = Join-Path $cache ("$pack.Runtime.win-x64\" + $library[0].Split('/')[-1])
        $notices = if ($pack -eq 'Microsoft.WindowsDesktop.App') { @('LICENSE') } else { @('LICENSE.TXT','THIRD-PARTY-NOTICES.TXT') }
        foreach ($name in $notices) {
            Copy-Item -LiteralPath (Join-Path $packDir $name) -Destination (Join-Path $payload "$pack-$name")
        }
    }
    $manifest = Join-Path $stage 'payload-list.txt'
    $files = @(Get-ChildItem -LiteralPath $payload -Recurse -File | ForEach-Object { $_.FullName.Substring($payload.Length+1) })
    [IO.File]::WriteAllLines($manifest,[string[]]$files)
    & $Compiler /Qp "/DPayload=$payload" "/DManifest=$manifest" "/DAppVersion=$version" "/DReleaseDir=$release" (Join-Path $root 'installer/RadialConvert.iss')
    if ($LASTEXITCODE) { throw 'Inno compilation failed.' }
    $base = "RadialConvert-$version-win-x64"
    $zip = Join-Path $release "$base-portable.zip"
    Compress-Archive -Path (Join-Path $payload '*') -DestinationPath $zip -Force
    $hashes = foreach ($file in @((Join-Path $release "$base-setup.exe"), $zip)) {
        '{0}  {1}' -f (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash.ToLowerInvariant(), [IO.Path]::GetFileName($file)
    }
    [IO.File]::WriteAllLines((Join-Path $release 'SHA256SUMS.txt'), [string[]]$hashes)
    Write-Output "Release packages: $release"
} finally {
    $resolvedStage = [IO.Path]::GetFullPath($stage)
    if ([IO.Path]::GetDirectoryName($resolvedStage) -eq $artifacts -and (Test-Path -LiteralPath $resolvedStage)) {
        Remove-Item -LiteralPath $resolvedStage -Recurse -Force
    }
}
