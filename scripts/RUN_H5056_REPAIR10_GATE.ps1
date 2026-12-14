param([switch]$Native)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$logDir = Join-Path $root 'artifacts/repair10'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$manifest = @()
function RunChecked([string]$name,[string]$program,[string[]]$arguments) {
    Write-Host "Running $name"
    $dest=Join-Path $logDir (($name -replace '[^a-zA-Z0-9_-]','_') + '.log')
    & $program @arguments 2>&1 | Tee-Object -FilePath $dest
    if ($LASTEXITCODE -ne 0) { throw "$name FAILED: see $dest" }
}
RunChecked 'CSharp_Grasshopper_Stub_Build' 'dotnet' @('build',(Join-Path $root 'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'),'-c','Release','-p:UseGrasshopperStubs=true')
foreach($item in @(
    @('Repair8_Table41','tools/IVANCALC.Eaw.H5056.Repair8Regression/IVANCALC.Eaw.H5056.Repair8Regression.csproj'),
    @('Repair9_JointHP','tools/IVANCALC.Eaw.H5056.Repair9Regression/IVANCALC.Eaw.H5056.Repair9Regression.csproj'),
    @('Repair10_DHW_Inputs','tools/IVANCALC.Eaw.H5056.Repair10Validation/IVANCALC.Eaw.H5056.Repair10Validation.csproj')
)) {
    RunChecked $item[0] 'dotnet' @('run','--project',(Join-Path $root $item[1]),'-c','Release','-p:UseGrasshopperStubs=true')
}
if($Native){
    RunChecked 'Native_GHA_Build' (Join-Path $root 'scripts/BUILD_GHA.bat') @()
}
"Source and numerical tests passed. Native=$Native. Execute Rhino 8 interactive smoke tests separately." | Set-Content (Join-Path $logDir 'REPAIR10_GATE_PASS.txt')
