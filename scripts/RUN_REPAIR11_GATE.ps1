# Repair11 local Windows acceptance. Runs existing complete GHA gate and standalone source contracts.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$bat = Join-Path $PSScriptRoot 'BUILD_GHA.bat'
if (-not (Test-Path $bat)) { throw 'Missing BUILD_GHA.bat' }
Push-Location $root
try {
    & $bat
    if ($LASTEXITCODE -ne 0) { throw "BUILD_GHA failed: $LASTEXITCODE" }
    $python = Get-Command python -ErrorAction SilentlyContinue
    if ($python) {
        & python (Join-Path $root 'tests/repair11_unified_systems_static_gate.py')
        if ($LASTEXITCODE -ne 0) { throw "Repair11 static gate failed: $LASTEXITCODE" }
    }
} finally { Pop-Location }
