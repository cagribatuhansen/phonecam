#requires -Version 5.1
<#
.SYNOPSIS
  Unregisters the PhoneCam virtual camera and removes its registry footprint.
  Requires Administrator. Safe to run even if the camera was never registered.
#>
[CmdletBinding()]
param(
    [string]$DllPath
)
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot

function Test-Admin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    (New-Object Security.Principal.WindowsPrincipal($id)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}
if (-not (Test-Admin)) { Write-Error 'Administrator rights required.'; exit 1 }

# The installed DLL lives under Program Files (see install-virtual-camera.ps1).
if (-not $DllPath) { $DllPath = Join-Path $env:ProgramFiles 'PhoneCam\PhoneCamVCam.dll' }

if (Test-Path $DllPath) {
    Write-Host "Unregistering $DllPath ..." -ForegroundColor Cyan
    regsvr32 /u /s "$DllPath"
    Stop-Service FrameServer -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 500
    Remove-Item $DllPath -Force -ErrorAction SilentlyContinue
    Start-Service FrameServer -ErrorAction SilentlyContinue
    $dir = Split-Path $DllPath
    if ((Test-Path $dir) -and -not (Get-ChildItem $dir -ErrorAction SilentlyContinue)) { Remove-Item $dir -Force -ErrorAction SilentlyContinue }
}

# Clean any leftover CLSID registration for the frame source (GUID from the native project).
$clsid = '{7C3B6A20-4F1E-4B9C-9E2A-8D1F0C2B5A11}'  # PhoneCamVCam CLSID (keep in sync with native)
foreach ($hive in @('HKLM:\SOFTWARE\Classes\CLSID', 'HKLM:\SOFTWARE\WOW6432Node\Classes\CLSID')) {
    $key = Join-Path $hive $clsid
    if (Test-Path $key) {
        Write-Host "Removing $key"
        Remove-Item -Recurse -Force -ErrorAction SilentlyContinue $key
    }
}

Write-Host 'PhoneCam virtual camera unregistered and registry cleaned.' -ForegroundColor Green
exit 0
