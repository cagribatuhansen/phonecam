#requires -Version 5.1
<#
.SYNOPSIS
  Checks for the tools needed to build each part of PhoneCam and reports what is
  present/missing. Never modifies the system. Exit code 0 if the Windows .NET
  core can be built, 1 otherwise.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Continue'
$results = @()

function Test-Tool {
    param([string]$Name, [string]$Command, [string]$VersionArg = '--version', [switch]$Required)
    $found = $false; $version = ''
    try {
        $cmd = Get-Command $Command -ErrorAction Stop
        $found = $true
        try { $version = (& $cmd.Path $VersionArg 2>$null | Select-Object -First 1) } catch { $version = '(version unavailable)' }
    } catch { $found = $false }
    $script:results += [pscustomobject]@{ Tool = $Name; Found = $found; Version = $version; Required = [bool]$Required }
}

Write-Host '=== PhoneCam environment check ===' -ForegroundColor Cyan

Test-Tool -Name '.NET 8 SDK'      -Command 'dotnet' -VersionArg '--version' -Required
Test-Tool -Name 'Git'             -Command 'git'
Test-Tool -Name 'Node.js'         -Command 'node'   -VersionArg '--version'
Test-Tool -Name 'Flutter'         -Command 'flutter' -VersionArg '--version'
Test-Tool -Name 'Java (JDK 17+)'  -Command 'java'   -VersionArg '-version'
Test-Tool -Name 'CMake'           -Command 'cmake'
Test-Tool -Name 'Ninja'           -Command 'ninja'
Test-Tool -Name 'WiX v4 (wix)'    -Command 'wix'

# Windows SDK / MSBuild presence (best-effort).
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vsFound = Test-Path $vswhere
$results += [pscustomobject]@{ Tool = 'Visual Studio / Build Tools'; Found = $vsFound; Version = $(if ($vsFound) { (& $vswhere -latest -property catalog_productDisplayVersion 2>$null) } else { '' }); Required = $false }

$results | Format-Table -AutoSize

Write-Host ''
Write-Host 'Build capability:' -ForegroundColor Cyan
$dotnet = ($results | Where-Object Tool -eq '.NET 8 SDK').Found
$flutter = ($results | Where-Object Tool -eq 'Flutter').Found
$native  = $vsFound -and ($results | Where-Object Tool -eq 'CMake').Found

Write-Host ("  Windows .NET core (protocol/signaling/discovery/host/tests): {0}" -f ($(if ($dotnet) { 'READY' } else { 'MISSING .NET 8 SDK' })))
Write-Host ("  Native (libwebrtc + Media Foundation virtual camera):        {0}" -f ($(if ($native) { 'READY' } else { 'needs VS 2022 + Windows SDK + CMake' })))
Write-Host ("  Android app (Flutter):                                       {0}" -f ($(if ($flutter) { 'READY' } else { 'needs Flutter + Android SDK + JDK 17' })))
Write-Host '  iOS app: requires macOS + Xcode (cannot be built on Windows).'

if (-not $dotnet) { exit 1 }
exit 0
