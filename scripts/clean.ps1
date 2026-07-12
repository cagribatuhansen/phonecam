#requires -Version 5.1
<#
.SYNOPSIS
  Removes build outputs (bin/obj, Flutter/native build dirs). Non-destructive to
  source. Re-runnable.
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot

$targets = @('bin', 'obj', 'TestResults')
Get-ChildItem -Path $root -Recurse -Directory -ErrorAction SilentlyContinue |
    Where-Object { $targets -contains $_.Name } |
    ForEach-Object {
        Write-Host "Removing $($_.FullName)"
        Remove-Item -Recurse -Force -ErrorAction SilentlyContinue $_.FullName
    }

foreach ($d in @('apps\mobile\build', 'apps\mobile\.dart_tool', 'native\webrtc\build', 'native\windows-media\build')) {
    $p = Join-Path $root $d
    if (Test-Path $p) { Write-Host "Removing $p"; Remove-Item -Recurse -Force -ErrorAction SilentlyContinue $p }
}

Write-Host 'Clean complete.' -ForegroundColor Green
exit 0
