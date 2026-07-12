#requires -Version 5.1
<#
.SYNOPSIS
  Builds the native PhoneCam virtual camera DLL (PhoneCamVCam.dll). Prefers CMake if
  present, otherwise uses MSBuild + the .vcxproj. If neither the C++ toolset nor the
  Windows SDK is installed, prints the exact one-line install command and exits
  non-zero — it never pretends to have built anything.
.PARAMETER Configuration
  Release (default) or Debug.
#>
[CmdletBinding()]
param([ValidateSet('Release','Debug')] [string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$nativeDir = Join-Path $root 'native\windows-media'

function Find-VsWithCpp {
    # Prefer vswhere, but fall back to probing for an MSVC toolset directly, since
    # vswhere -requires can return empty right after a workload install.
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) {
        $path = & $vswhere -latest -products * -property installationPath 2>$null
        if ($path -and (Test-Path (Join-Path $path 'VC\Tools\MSVC'))) { return $path }
    }
    foreach ($ed in 'BuildTools','Community','Professional','Enterprise') {
        $p = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\$ed"
        if (Test-Path (Join-Path $p 'VC\Tools\MSVC')) { return $p }
    }
    return $null
}

$vsPath = Find-VsWithCpp
$hasCMake = [bool](Get-Command cmake -ErrorAction SilentlyContinue)

if (-not $vsPath) {
    Write-Warning 'C++ toolset (VC.Tools) and/or Windows SDK not found.'
    Write-Host ''
    Write-Host 'Install the build prerequisites (one line, requires internet + admin):' -ForegroundColor Cyan
    Write-Host '  winget install --id Microsoft.VisualStudio.2022.BuildTools --override "--quiet --add Microsoft.VisualStudio.Workload.VCTools --add Microsoft.VisualStudio.Component.Windows11SDK.22621"'
    Write-Host ''
    Write-Host 'Then re-run this script. See docs/WINDOWS_VIRTUAL_CAMERA.md.'
    exit 2
}

$outDll = $null
if ($hasCMake) {
    Write-Host "Building with CMake ($Configuration)..." -ForegroundColor Cyan
    $build = Join-Path $nativeDir 'build'
    cmake -S $nativeDir -B $build -DCMAKE_BUILD_TYPE=$Configuration
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    cmake --build $build --config $Configuration
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    $outDll = Get-ChildItem -Path $build -Recurse -Filter 'PhoneCamVCam.dll' -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
} else {
    Write-Host "CMake not found; building with MSBuild + vcxproj ($Configuration)..." -ForegroundColor Cyan
    $msbuild = Join-Path $vsPath 'MSBuild\Current\Bin\MSBuild.exe'
    if (-not (Test-Path $msbuild)) { Write-Error "MSBuild not found under $vsPath"; exit 1 }
    & $msbuild (Join-Path $nativeDir 'PhoneCamVCam.vcxproj') /p:Configuration=$Configuration /p:Platform=x64 /m /nologo
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    $outDll = Join-Path $nativeDir "x64\$Configuration\PhoneCamVCam.dll"
}

if ($outDll -and (Test-Path $outDll)) {
    Write-Host "Built: $outDll" -ForegroundColor Green
    Write-Host 'Register it (elevated):  .\scripts\install-virtual-camera.ps1'
    exit 0
}
Write-Error 'Build reported success but PhoneCamVCam.dll was not found.'
exit 1
