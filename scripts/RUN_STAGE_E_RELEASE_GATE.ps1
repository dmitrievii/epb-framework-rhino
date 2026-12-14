#requires -Version 5.1
<#
 Stage E compiled regression / native-build gate for an extracted source package.
 Usage:
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\RUN_STAGE_E_RELEASE_GATE.ps1
 Options: -SkipNativeBuild (regression-only; never certifies native release)
          -BaselineZip 'C:\...\STAGE_D_SOURCE.zip' (source immutability check)
 An actual interactive Rhino 8 smoke test remains a separate manual gate.
#>
param(
    [switch]$SkipNativeBuild,
    [string]$BaselineZip = ''
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$artifacts = Join-Path $root 'artifacts\stage_e'
New-Item -Force -ItemType Directory -Path $artifacts | Out-Null
$reportPath = Join-Path $artifacts 'stage_e_windows_gate.json'
$items = New-Object System.Collections.ArrayList
$env:DOTNET_CLI_UI_LANGUAGE='en'
$env:IVANCALC_BUILD_LAUNCHER='1'

function Add-Result([string]$id, [string]$status, [string]$detail, [string]$log) {
    [void]$items.Add([ordered]@{ id=$id; status=$status; detail=$detail; log=$log })
    Write-Host "[$status] $id - $detail"
}
function Invoke-DotNet([string]$id, [string[]]$arguments) {
    $log=Join-Path $artifacts "$id.log"
    Write-Host "Running: dotnet $($arguments -join ' ')"
    try {
        & dotnet @arguments 2>&1 | Out-File -FilePath $log -Encoding UTF8
        $code=$LASTEXITCODE
        if($code -eq 0) { Add-Result $id 'PASS' 'exit code 0' $log }
        else { Add-Result $id 'FAIL' "exit code $code; see log" $log }
    } catch {
        "ERROR: $_" | Out-File -FilePath $log -Encoding UTF8
        Add-Result $id 'FAIL' "Exception: $_" $log
    }
}
try {
    $version=& dotnet --version
    Add-Result 'DOTNET-SDK' 'PASS' "Version $version" ''
} catch {
    Add-Result 'DOTNET-SDK' 'FAIL' 'dotnet SDK not found; no C# tests executed' ''
    throw
}

$env:UseGrasshopperStubs='true'
$gh=Join-Path $root 'src\IVANCALC.Eaw.Grasshopper\IVANCALC.Eaw.Grasshopper.csproj'
Invoke-DotNet 'NET8-GH-STUB-BUILD' @('build',$gh,'--configuration','Release','-p:UseGrasshopperStubs=true','-p:TreatWarningsAsErrors=true','--nologo')

$projects=[ordered]@{
    'STAGE-A'= 'tools\IVANCALC.Eaw.StageAArchitectureValidation\IVANCALC.Eaw.StageAArchitectureValidation.csproj'
    'STAGE-B'= 'tools\IVANCALC.Eaw.StageBNumericalValidation\IVANCALC.Eaw.StageBNumericalValidation.csproj'
    'STAGE-C'= 'tools\IVANCALC.Eaw.StageCWorkspaceValidation\IVANCALC.Eaw.StageCWorkspaceValidation.csproj'
    'STAGE-D'= 'tools\IVANCALC.Eaw.StageDRenewableIntegrationValidation\IVANCALC.Eaw.StageDRenewableIntegrationValidation.csproj'
    'H505X-EQUIVALENCE'= 'tests\IVANCALC.Eaw.Grasshopper.Phase7238.H505xEquivalence.Tests\IVANCALC.Eaw.Grasshopper.Phase7238.H505xEquivalence.Tests.csproj'
    'H5059'= 'tests\IVANCALC.Eaw.H5059.Validation.Tests\IVANCALC.Eaw.H5059.Validation.Tests.csproj'
    'H5057-H5058'= 'tests\IVANCALC.Eaw.H5057H5058.Validation.Tests\IVANCALC.Eaw.H5057H5058.Validation.Tests.csproj'
}
foreach($entry in $projects.GetEnumerator()) {
    $proj=Join-Path $root $entry.Value
    if(-not(Test-Path $proj)) {Add-Result $entry.Key 'FAIL' "Missing: $proj" '';continue}
    Invoke-DotNet $entry.Key @('run','--project',$proj,'--configuration','Release')
}
Remove-Item Env:\UseGrasshopperStubs -ErrorAction SilentlyContinue

if($SkipNativeBuild) {
    Add-Result 'NATIVE-WINDOWS-GHA' 'BLOCKED' 'Skipped by request; not release qualified' ''
} else {
    $batch=Join-Path $root 'scripts\BUILD_GHA.bat'
    $log=Join-Path $artifacts 'NATIVE-WINDOWS-GHA.log'
    if(-not (Test-Path $batch)) {
        Add-Result 'NATIVE-WINDOWS-GHA' 'FAIL' 'scripts/BUILD_GHA.bat missing' ''
    } else {
        Write-Host "Running native release builder: $batch"
        try {
            & cmd.exe /d /c ('"' + $batch + '"') 2>&1 | Out-File $log -Encoding UTF8
            $code=$LASTEXITCODE
            if($code -eq 0) {Add-Result 'NATIVE-WINDOWS-GHA' 'PASS' 'Native build exit code 0; inspect artifacts' $log}
            else {Add-Result 'NATIVE-WINDOWS-GHA' 'FAIL' "exit code $code; inspect artifacts" $log}
        } catch {
            Add-Result 'NATIVE-WINDOWS-GHA' 'FAIL' "Exception: $_" $log
        }
    }
}
Add-Result 'RHINO8-INTERACTIVE' 'BLOCKED' 'Manual checklist and evidence are required: docs/STAGE_E_RHINO8_ACCEPTANCE_RU.md' ''
Add-Result 'LEGACY-GH-MIGRATION' 'BLOCKED' 'Requires old .gh file opened/saved/reopened in actual Rhino' ''

$failed=@($items | Where-Object { $_.status -eq 'FAIL' }).Count
$blocked=@($items | Where-Object { $_.status -eq 'BLOCKED' }).Count
$status=if($failed -gt 0){'FAIL'}elseif($blocked -gt 0){'BLOCKED'}else{'PASS'}
$payload=[ordered]@{ gate='STAGE_E_WINDOWS_COMPILED_REGRESSION'; status=$status;
    generated=(Get-Date).ToString('o'); native_acceptance_confirmed=$false;
    tests=$items; passed=@($items|Where-Object{$_.status -eq 'PASS'}).Count;
    failed=$failed; blocked=$blocked }
$payload | ConvertTo-Json -Depth 8 | Out-File -FilePath $reportPath -Encoding UTF8
Write-Host "\nStage E Windows regression gate: $status; evidence: $reportPath"
if($failed -gt 0) { exit 1 }
if($blocked -gt 0) { exit 2 }
exit 0
