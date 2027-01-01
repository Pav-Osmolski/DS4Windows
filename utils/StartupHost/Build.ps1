#requires -Version 7.6
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Desktop','Bootstrapper','SetupActions')][string]$Kind,
    [Parameter(Mandatory)][string]$Destination,
    [Parameter(Mandatory)][string]$Resources
)
$ErrorActionPreference = 'Stop'
$Destination = [IO.Path]::GetFullPath($Destination)
$Resources = (Resolve-Path -LiteralPath $Resources).Path
$work = Join-Path ([IO.Path]::GetTempPath()) ('ds4w-startup-' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $work
Push-Location -LiteralPath $work
try {
    $vswhere = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
    $tools = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    if (!$tools) { throw 'Publishing for Windows x64 requires the MSVC x64 build tools and Windows 10 SDK or newer.' }
    $vcvars = Join-Path $tools 'VC\Auxiliary\Build\vcvars64.bat'
    if ($Kind -ne 'Desktop') {
        $hash = (Get-FileHash -LiteralPath $Resources -Algorithm SHA256).Hash
        $bytes = [regex]::Replace($hash, '..', '0x$0,')
        "constexpr BYTE expectedDigest[] = { $bytes };" | Set-Content -LiteralPath 'PayloadHash.h' -Encoding ascii
    }
    & "$PSScriptRoot\Compile.cmd" $vcvars $Kind
    if ($LASTEXITCODE) { throw "Native startup build failed for $Kind." }

    # Preserve the SDK apphost's complete manifest, icon and version resources
    # before signing. No modifications to any signed payload.
    $sdk = (Get-Content -Raw -LiteralPath "$PSScriptRoot\..\..\global.json" | ConvertFrom-Json).sdk.version
    $path = & dotnet --list-sdks | Where-Object { $_.StartsWith("$sdk [") } | Select-Object -First 1
    if (!$path) { throw "Cannot find the repository SDK $sdk." }
    $root = $path.Substring($sdk.Length + 2).TrimEnd(']')
    $null = [Reflection.Assembly]::LoadFrom("$root\$sdk\Microsoft.NET.HostModel.dll")
    $image = Join-Path $work 'Startup.exe'
    $writer = [Microsoft.NET.HostModel.ResourceUpdater]::new($image)
    try {
        $null = $writer.AddResourcesFromPEImage($Resources)
        $writer.Update()
    } finally { $writer.Dispose() }
    if ([Diagnostics.FileVersionInfo]::GetVersionInfo($image).ProductVersion -cne
        [Diagnostics.FileVersionInfo]::GetVersionInfo($Resources).ProductVersion) {
        throw "Failed to preserve $Kind version resources."
    }
    [IO.File]::Copy($image, $Destination, $true)
} finally {
    Pop-Location
    if ([IO.Path]::GetDirectoryName($work) -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath()) -and
        [IO.Path]::GetFileName($work) -match '^ds4w-startup-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $work -Recurse -Force
    }
}
