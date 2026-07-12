#requires -Version 5.1
<#
.SYNOPSIS
  Registers the PhoneCam Media Foundation virtual camera. Requires the native
  component (PhoneCamVCam.dll) to have been built first (see
  docs/WINDOWS_VIRTUAL_CAMERA.md). Requires Administrator.
.DESCRIPTION
  Windows 11: the camera is activated at runtime via MFCreateVirtualCamera by the
  desktop app; this script pre-registers the COM frame source so the camera also
  survives app restarts and is discoverable by the Frame Server. Windows 10 22H2:
  registers the DirectShow source filter (regsvr32) as documented.
.PARAMETER DllPath
  Path to the built native DLL. Defaults to the Release output.
#>
[CmdletBinding()]
param(
    [string]$DllPath
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Test-Admin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    (New-Object Security.Principal.WindowsPrincipal($id)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}
if (-not (Test-Admin)) { Write-Error 'Administrator rights required.'; exit 1 }

if (-not $DllPath) {
    # Search both the CMake and MSBuild output locations.
    $candidates = @(
        'native\windows-media\build\Release\PhoneCamVCam.dll',
        'native\windows-media\build\PhoneCamVCam.dll',
        'native\windows-media\x64\Release\PhoneCamVCam.dll'
    ) | ForEach-Object { Join-Path $root $_ }
    $DllPath = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $DllPath) { $DllPath = $candidates[0] }
}

if (-not (Test-Path $DllPath)) {
    Write-Warning "Native virtual-camera DLL not found at:`n  $DllPath"
    Write-Host ''
    Write-Host 'The virtual camera is a NATIVE component and must be built before registration.'
    Write-Host 'See docs/WINDOWS_VIRTUAL_CAMERA.md for the exact build steps (VS 2022 +'
    Write-Host 'Windows SDK + CMake). This script does not fabricate a camera; it only'
    Write-Host 'registers a real built binary.'
    exit 2
}

$build = [System.Environment]::OSVersion.Version.Build
Write-Host "Windows build $build detected." -ForegroundColor Cyan

if ($build -ge 22000) {
    Write-Host 'Windows 11: registering COM frame source for PhoneCam Virtual Camera...' -ForegroundColor Cyan
    regsvr32 /s "$DllPath"
    Write-Host "Registered. The camera activates when the PhoneCam desktop app enables it." -ForegroundColor Green
} else {
    Write-Host 'Windows 10: registering DirectShow source filter...' -ForegroundColor Cyan
    regsvr32 /s "$DllPath"
    Write-Host 'Registered DirectShow filter "PhoneCam Virtual Camera".' -ForegroundColor Green
}
exit 0
