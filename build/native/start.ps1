[CmdletBinding()]
param([switch]$BuildOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'release.ps1')
if (!$BuildOnly -and (Get-Process -Name Rhino -ErrorAction SilentlyContinue)) {throw 'Close Rhino before building and installing.'}
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'build.ps1')
if ($LASTEXITCODE -ne 0) {exit $LASTEXITCODE}
if (!$BuildOnly) {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'install.ps1') -Source $dist
    if ($LASTEXITCODE -ne 0) {exit $LASTEXITCODE}
}
Write-Host "EPB $version candidate. Native runtime acceptance remains pending."
exit 0
