[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$localManifestBackup=$null
if($env:EPB_LOCAL_SDK -eq '1') {
    $localManifestBackup=@{}
    foreach($manifestPath in @('PACKAGE_MANIFEST.json','build/native/source-lock.json')) {
        $fullManifestPath=Join-Path (Get-Location) $manifestPath
        $backupPath=Join-Path $env:TEMP ('epb-manifest-backup-'+[guid]::NewGuid().ToString('N'))
        Copy-Item -LiteralPath $fullManifestPath -Destination $backupPath
        $localManifestBackup[$fullManifestPath]=$backupPath
    }
    & python (Join-Path $PSScriptRoot '../package.py') --refresh
    if($LASTEXITCODE -ne 0){throw "Local manifest refresh failed: $LASTEXITCODE"}
}
. (Join-Path $PSScriptRoot 'release.ps1')
Set-Location -LiteralPath $root
$env:VERSION=$null
$env:IVANCALC_RELEASE_VERSION=$null
$env:DOTNET_CLI_UI_LANGUAGE='en'
if($env:EPB_LOCAL_SDK -eq '1') {$dotnet=Join-Path $root 'build/local_dotnet.py'} else {$dotnet='dotnet'}
$run=Join-Path $root ('artifacts/native/runs/'+(Get-Date -Format 'yyyyMMdd_HHmmss_fff')+'_'+[string](New-Guid))
New-Item -ItemType Directory -Path $run -Force | Out-Null
$lockDir=Join-Path $root 'artifacts/.build-gha.lock'
$owned=$false; $exit=1; $failure=$null; $digest=$null
$roster=Join-Path $PSScriptRoot 'component-roster.json'
function Hash([string]$p){(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()}
function Run([string]$name,[string[]]$argv){
    Write-Host "=== $name ==="
    # Capture both streams and preserve the actual native exit code.
    if($env:EPB_LOCAL_SDK -eq '1') {
        & python $dotnet @argv 2>&1 | ForEach-Object { "$_" } | Tee-Object -FilePath (Join-Path $run ($name+'.log')) | Out-Host
    } else {
        & $dotnet @argv 2>&1 | ForEach-Object { "$_" } | Tee-Object -FilePath (Join-Path $run ($name+'.log')) | Out-Host
    }
    if($LASTEXITCODE -ne 0){throw "$name failed: $LASTEXITCODE"}
}
try {
    New-Item -ItemType Directory -Path $lockDir -ErrorAction Stop | Out-Null; $owned=$true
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
    if($localManifestBackup) { foreach($item in $localManifestBackup.GetEnumerator()){Copy-Item -LiteralPath $item.Value -Destination $item.Key -Force;Remove-Item -LiteralPath $item.Value -Force} }
    Write-Host "Evidence: $run"
}
exit $exit
