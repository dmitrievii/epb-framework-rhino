param([switch]$Native)
$ErrorActionPreference='Stop'
$root = Split-Path -Parent $PSScriptRoot
$art = Join-Path $root 'artifacts/repair9'
New-Item -ItemType Directory -Force -Path $art | Out-Null
function Run([string]$name,[string]$project) {
 Write-Host "-- $name --"
 & dotnet run --project (Join-Path $root $project) --configuration Release
 if ($LASTEXITCODE -ne 0) { throw "$name FAILED" }
}
Run 'Repair8 Table41' 'tools/IVANCALC.Eaw.H5056.Repair8Regression/IVANCALC.Eaw.H5056.Repair8Regression.csproj'
Run 'Repair9 DHW topology + shared HP' 'tools/IVANCALC.Eaw.H5056.Repair9Regression/IVANCALC.Eaw.H5056.Repair9Regression.csproj'
if ($Native) {
 & (Join-Path $root 'scripts/BUILD_GHA.bat')
 if ($LASTEXITCODE -ne 0) { throw 'BUILD_GHA failed' }
}
"Repair9 .NET focused checks passed; native=$Native" | Set-Content (Join-Path $art 'repair9_gate.txt')
