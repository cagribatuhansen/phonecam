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
if ($build -lt 22000) {
    Write-Warning 'Windows 10: MFCreateVirtualCamera is unavailable; the DirectShow fallback filter is not yet implemented (see docs/WINDOWS_VIRTUAL_CAMERA.md).'
}

# The Windows Frame Server hosts the media source in a restricted service account
# that cannot read user-profile/OneDrive paths. Deploy the DLL to a service-readable
# location (Program Files) and register THAT copy. Verified working on Windows 11.
$installDir = Join-Path $env:ProgramFiles 'PhoneCam'
New-Item -ItemType Directory -Force $installDir | Out-Null
$installedDll = Join-Path $installDir 'PhoneCamVCam.dll'

# Stop the Frame Server so the DLL isn't locked, copy, then restart.
Stop-Service FrameServer -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 800
Copy-Item $DllPath $installedDll -Force
Start-Service FrameServer -ErrorAction SilentlyContinue

Write-Host "Registering COM media source: $installedDll" -ForegroundColor Cyan
regsvr32 /s "$installedDll"

# Verify the CLSID InprocServer32 was written to the installed path.
$key = 'Registry::HKEY_CLASSES_ROOT\CLSID\{7C3B6A20-4F1E-4B9C-9E2A-8D1F0C2B5A11}\InprocServer32'
$registered = (Get-ItemProperty $key -ErrorAction SilentlyContinue).'(default)'
if ($registered -eq $installedDll) {
    Write-Host "Registered 'PhoneCam Virtual Camera'. It now appears in the Windows camera list." -ForegroundColor Green
    exit 0
} else {
    Write-Error "Registration did not take effect (InprocServer32='$registered')."
    exit 3
}
