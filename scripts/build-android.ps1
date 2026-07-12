#requires -Version 5.1
<#
.SYNOPSIS
  Builds the Android app (Flutter). Verifies the toolchain, runs `flutter pub get`
  and `flutter build apk`. Exits with a clear message if Flutter/Android SDK are
  missing rather than pretending success.
.PARAMETER Release
  Build a release APK (default is debug).
#>
[CmdletBinding()]
param([switch]$Release)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$mobile = Join-Path $root 'apps\mobile'

if (-not (Get-Command flutter -ErrorAction SilentlyContinue)) {
    Write-Warning 'Flutter SDK not found on PATH.'
    Write-Host 'Install Flutter (https://docs.flutter.dev/get-started/install/windows) and a'
    Write-Host 'JDK 17 + Android SDK, then re-run. See docs/ANDROID_BUILD.md.'
    exit 2
}
if (-not (Test-Path (Join-Path $mobile 'pubspec.yaml'))) {
    Write-Error "Flutter project not found at $mobile"; exit 1
}

Push-Location $mobile
try {
    Write-Host 'flutter pub get...' -ForegroundColor Cyan
    flutter pub get
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    $mode = if ($Release) { '--release' } else { '--debug' }
    Write-Host "flutter build apk $mode..." -ForegroundColor Cyan
    flutter build apk $mode
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    Write-Host 'APK build succeeded. Output under apps\mobile\build\app\outputs\flutter-apk\.' -ForegroundColor Green
}
finally { Pop-Location }
exit 0
