[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'release.ps1')
Set-Location -LiteralPath $root
$mode = if ($env:EPB_BUILD_MODE) { $env:EPB_BUILD_MODE } elseif ($env:CI -eq 'true' -or $env:GITHUB_ACTIONS -eq 'true') { 'Strict' } else { 'Auto' }
$lockDir=Join-Path $root 'artifacts/.build-gha.lock'
New-Item -ItemType Directory -Path (Split-Path $lockDir) -Force | Out-Null
if (Test-Path -LiteralPath $lockDir) { throw "Another native build owns $lockDir" }
New-Item -ItemType Directory -Path $lockDir -ErrorAction Stop | Out-Null
Set-Content -LiteralPath (Join-Path $lockDir 'owner.txt') -Value "EPB mode=$mode PID=$PID"
try {
$transactionRun=Join-Path $root ('artifacts/native/runs/'+(Get-Date -Format 'yyyyMMdd_HHmmss_fff')+'_'+[string](New-Guid))
New-Item -ItemType Directory -Path $transactionRun -Force | Out-Null
$transactionOutput = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'manifest-transaction.ps1') -Mode $mode -Root $root -Run $transactionRun -Prepare
if($LASTEXITCODE -ne 0){throw 'Manifest transaction preparation failed.'}
$recoveryDirectory=@($transactionOutput | Where-Object {Test-Path -LiteralPath $_ -PathType Container} | Select-Object -Last 1)
if(!$recoveryDirectory){throw 'Manifest transaction did not return recovery evidence.'}
} catch { if(Test-Path -LiteralPath $lockDir){Remove-Item -LiteralPath $lockDir -Recurse -Force}; throw }
$env:VERSION=$null
$env:IVANCALC_RELEASE_VERSION=$null
$env:DOTNET_CLI_UI_LANGUAGE='en'
$dotnet=if($mode -eq 'Strict'){'dotnet'}else{Join-Path $root 'build/local_dotnet.py'}
$run=Join-Path $root ('artifacts/native/runs/'+(Get-Date -Format 'yyyyMMdd_HHmmss_fff')+'_'+[string](New-Guid))
New-Item -ItemType Directory -Path $run -Force | Out-Null
$owned=$false; $exit=1; $failure=$null; $digest=$null
$roster=Join-Path $PSScriptRoot 'component-roster.json'
function Hash([string]$p){(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()}
function Run([string]$name,[string[]]$argv){
    Write-Host "=== $name ==="
    # Capture both streams and preserve the actual native exit code.
    if($mode -eq 'Strict') { & $dotnet @argv 2>&1 | ForEach-Object { "$_" } | Tee-Object -FilePath (Join-Path $run ($name+'.log')) | Out-Host }
    else { & python $dotnet @argv 2>&1 | ForEach-Object { "$_" } | Tee-Object -FilePath (Join-Path $run ($name+'.log')) | Out-Host }
    if($LASTEXITCODE -ne 0){throw "$name failed: $LASTEXITCODE"}
}
try {
    $owned=$true
    Set-Content -LiteralPath (Join-Path $lockDir 'owner.txt') -Value "EPB $version build PID=$PID"
    Assert-NativeInputs; $sourceHash=Hash $manifest; $rosterHash=Hash $roster
    Run 'dotnet-info' @('--info')
    $gh='src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'
    $gp='tools/IVANCALC.Eaw.BuildPerfGate/BuildPerfGate.csproj'
    # A unique lane prevents stale outputs or stub contamination.
    $lane='native-'+[string](New-Guid)
    $gateLane='metadata-'+[string](New-Guid)
    $flags=@('-p:Platform=AnyCPU','-p:UseGrasshopperStubs=false','-p:MonolithicGhaBuild=true',"-p:EawBuildPerfLane=$lane","-p:InformationalVersion=$version",'-p:UseSharedCompilation=false','-m:1')
    Run 'native-build' (@('build',$gh,'-c','Release','-v:minimal',"-bl:$run/native.binlog")+$flags)
    Run 'metadata-build' @('build',$gp,'-c','Release','-p:Platform=AnyCPU',"-p:EawBuildPerfLane=$gateLane",'-p:UseSharedCompilation=false','-m:1')
    $g="tools/IVANCALC.Eaw.BuildPerfGate/bin/build-perf/$gateLane/Release/net8.0/BuildPerfGate.dll"
    $n="src/IVANCALC.Eaw.Grasshopper/bin/build-perf/$lane/Release/net8.0-windows/IVANCALC.Eaw.Grasshopper.gha"
    $a="src/IVANCALC.Eaw.Grasshopper/obj/build-perf/$lane/project.assets.json"
    $r="src/IVANCALC.Eaw.Grasshopper/obj/build-perf/$lane/Release/net8.0-windows/E5A_compile_references.txt"
    $digest=Hash $n
    [xml]$ghProject=Get-Content -LiteralPath $gh -Raw
    $clrVersion=[string](@($ghProject.Project.PropertyGroup | Where-Object {$_.AssemblyVersion})[0].AssemblyVersion)
    Run 'release-version' @($g,'--release-version',$n,$version,$fileVersion,$clrVersion)
    Run 'native-shape' @($g,'--native-build-perf-shape',$n,$roster)
    Run 'native-dependencies' @($g,'--native-dependencies',$n,$a,$gh,$r)
    Copy-Item -LiteralPath $a -Destination (Join-Path $run 'native-project.assets.json')
    Copy-Item -LiteralPath $r -Destination (Join-Path $run 'native-compile-references.txt')
    Assert-NativeInputs
    if((Hash $manifest) -ne $sourceHash -or (Hash $roster) -ne $rosterHash -or (Hash $n) -ne $digest){throw 'Source or binary changed during qualification'}
    Run 'native-dependencies-final' @($g,'--native-dependencies',$n,$a,$gh,$r)
    if((Hash (Join-Path $run 'native-dependencies.log')) -ne (Hash (Join-Path $run 'native-dependencies-final.log'))){throw 'Native dependency audit changed'}
    Run 'publish' @($g,'--publish',$n,$dist)
    Run 'checksum' @($g,'--finalize',$dist)
    if((Hash $dist) -ne $digest){throw 'Published GHA mismatch'}
    @{stage=$releaseId;productVersion=$version;mode='Qualification';candidateStatus='NATIVE_BUILD_AND_METADATA_PASS';nativeRuntimeQualified=$false;sourceSha256=$sourceHash;rosterSha256=$rosterHash;sha256=$digest;run=$run;nativeVersionAuditSha256=(Hash (Join-Path $run 'release-version.log'));nativeAssetsSha256=(Hash (Join-Path $run 'native-project.assets.json'));nativeReferencesSha256=(Hash (Join-Path $run 'native-compile-references.txt'));nativeDependencyAuditSha256=(Hash (Join-Path $run 'native-dependencies.log'))} | ConvertTo-Json | Set-Content -LiteralPath ($dist+'.build-perf.json') -Encoding UTF8
    $exit=0; Write-Host 'Native candidate built; Rhino runtime qualification still required.'
} catch {$failure=$_.Exception.Message;Write-Host "EPB $version FAILED: $failure" -ForegroundColor Red}
finally {
    @{stage=$releaseId;productVersion=$version;exitCode=$exit;failure=$failure;ghaSha256=$digest;nativeRuntimeQualified=$false} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $run 'summary.json') -Encoding UTF8
    if($owned){Remove-Item -LiteralPath $lockDir -Recurse -Force}
    if($recoveryDirectory -and (Test-Path -LiteralPath (Join-Path $recoveryDirectory 'recovery.json'))){
        $recoveryState=Get-Content -LiteralPath (Join-Path $recoveryDirectory 'recovery.json') -Raw | ConvertFrom-Json
        foreach($row in @($recoveryState.records.psobject.Properties.Value)){
            $path=Join-Path $root $row.path
            if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant() -eq $row.refreshedSha256){
                Copy-Item -LiteralPath $row.originalBackup -Destination $path -Force
                $row.restored=((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant() -eq $row.originalSha256)
                $row.restorationStatus=if($row.restored){'RESTORED_BYTE_EXACT'}else{'RESTORE_HASH_FAILURE'}
            }else{$row.restorationStatus='PRESERVED_POST_REFRESH_USER_CHANGE'}
        }
        $recoveryState | Add-Member -NotePropertyName finishedUtc -NotePropertyValue ((Get-Date).ToUniversalTime().ToString('o')) -Force
        $recoveryState | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $recoveryDirectory 'recovery.json') -Encoding UTF8
    }
    if($owned -and (Test-Path -LiteralPath $lockDir)){Remove-Item -LiteralPath $lockDir -Recurse -Force}
    Write-Host "Evidence: $run"
}
exit $exit
