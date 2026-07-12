#requires -Version 5.1
<#
.SYNOPSIS
  Restores, builds and tests the Windows .NET solution. Re-runnable; no global
  system changes. Exit code reflects build/test success.
.PARAMETER Configuration
  Debug (default) or Release.
.PARAMETER SkipTests
  Build only, do not run tests.
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')] [string]$Configuration = 'Debug',
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $root 'apps\windows\PhoneCam.sln'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Error '.NET 8 SDK not found. Install from https://dotnet.microsoft.com/download and re-run.'
    exit 1
}
if (-not (Test-Path $solution)) { Write-Error "Solution not found: $solution"; exit 1 }

Write-Host "Restoring..." -ForegroundColor Cyan
dotnet restore $solution
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Building ($Configuration)..." -ForegroundColor Cyan
dotnet build $solution -c $Configuration --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if (-not $SkipTests) {
    Write-Host "Testing..." -ForegroundColor Cyan
    dotnet test $solution -c $Configuration --no-build
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

Write-Host "Windows build succeeded." -ForegroundColor Green
exit 0
