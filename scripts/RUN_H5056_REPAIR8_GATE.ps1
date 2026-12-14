$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
  dotnet --info
  dotnet build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -p:UseGrasshopperStubs=true -c Release
  if ($LASTEXITCODE -ne 0) { throw 'Grasshopper Stub build failed' }
  dotnet run -c Release --project tools/IVANCALC.Eaw.H5056.Repair8Regression/IVANCALC.Eaw.H5056.Repair8Regression.csproj
  if ($LASTEXITCODE -ne 0) { throw 'H5056 Repair8 contract regression failed' }
  dotnet run -c Release --project tools/IVANCALC.Eaw.StageAArchitectureValidation/IVANCALC.Eaw.StageAArchitectureValidation.csproj -p:UseGrasshopperStubs=true
  if ($LASTEXITCODE -ne 0) { throw 'StageA architecture regression failed' }
  Write-Host 'REPAIR8 SOURCE REGRESSION PASS; native Rhino acceptance and full H5056-2 numerical oracle comparison remain separate.'
}
finally { Pop-Location }
