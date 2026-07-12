#requires -Version 5.1
<#
.SYNOPSIS
  Prepares a Windows machine for LOCAL development of PhoneCam: reserves the
  signaling URL for the current user (so the host can bind without elevation) and
  adds a Private-profile firewall rule. Prints exactly what it will do and asks
  for confirmation. Requires elevation for the urlacl/firewall steps.
.PARAMETER Port
  Signaling TCP port (default 43100).
.PARAMETER DiscoveryPort
  UDP discovery port (default 43101).
.PARAMETER Revert
  Remove the reservation and firewall rule instead of adding them.
#>
[CmdletBinding()]
param(
    [int]$Port = 43100,
    [int]$DiscoveryPort = 43101,
    [switch]$Revert
)
$ErrorActionPreference = 'Stop'

function Test-Admin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    (New-Object Security.Principal.WindowsPrincipal($id)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

if (-not (Test-Admin)) {
    Write-Warning 'This script needs Administrator rights for the urlacl and firewall changes.'
    Write-Host 'Re-run from an elevated PowerShell. No changes were made.'
    exit 1
}

$urlLeft = "http://+:$Port/ws/"
$ruleName = 'PhoneCam Signaling (Private)'

if ($Revert) {
    Write-Host "Reverting: removing urlacl $urlLeft and firewall rule '$ruleName'..." -ForegroundColor Cyan
    netsh http delete urlacl url=$urlLeft | Out-Null
    Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue | Remove-NetFirewallRule
    Write-Host 'Reverted.' -ForegroundColor Green
    exit 0
}

Write-Host 'This will make the following LOCAL changes:' -ForegroundColor Yellow
Write-Host "  1) Reserve $urlLeft for user '$env:USERNAME' (netsh http add urlacl)"
Write-Host "  2) Allow inbound TCP $Port and UDP $DiscoveryPort on the PRIVATE network profile only"
$ans = Read-Host 'Proceed? (y/N)'
if ($ans -ne 'y') { Write-Host 'Aborted. No changes made.'; exit 0 }

$acct = "$env:USERDOMAIN\$env:USERNAME"
netsh http add urlacl url=$urlLeft user=$acct | Out-Null

New-NetFirewallRule -DisplayName $ruleName -Direction Inbound -Action Allow `
    -Protocol TCP -LocalPort $Port -Profile Private -ErrorAction SilentlyContinue | Out-Null
New-NetFirewallRule -DisplayName 'PhoneCam Discovery (Private)' -Direction Inbound -Action Allow `
    -Protocol UDP -LocalPort $DiscoveryPort -Profile Private -ErrorAction SilentlyContinue | Out-Null

Write-Host 'Setup complete. You can now run the host bound to all interfaces:' -ForegroundColor Green
Write-Host '  dotnet run --project apps\windows\PhoneCam.Host'
exit 0
