<#
.SYNOPSIS
Builds the PaneKeys installer and runs it on this PC, without its windows.

.DESCRIPTION
Asks for administrator approval once. Quits a running copy and starts the installed one. Settings and the way
it starts at sign-in are kept. Run it again to update.
#>
$ErrorActionPreference = 'Stop'

& (Join-Path $PSScriptRoot 'build-release.ps1') -Only Installer
$setup = Get-ChildItem (Join-Path $PSScriptRoot 'dist') -Filter 'PaneKeys-Setup-*.exe' | Sort-Object LastWriteTime | Select-Object -Last 1

$run = Start-Process $setup.FullName -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Verb RunAs -Wait -PassThru
if ($run.ExitCode -ne 0) { throw "The installer did not finish (code $($run.ExitCode))." }

$exe = Join-Path $env:ProgramFiles 'PaneKeys\PaneKeys.exe'
if (Get-ScheduledTask -TaskName PaneKeys -TaskPath '\' -ErrorAction SilentlyContinue) {
    # Starts as administrator at sign-in, so it goes on that way.
    Start-ScheduledTask -TaskName PaneKeys
} else {
    # Through Explorer, so it starts without administrator rights even from an administrator terminal.
    explorer.exe $exe
}
Write-Host "Installed $exe and started it."
