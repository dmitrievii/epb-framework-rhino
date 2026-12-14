[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Source)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'release.ps1')
$lock=Join-Path $root 'artifacts/.build-gha.lock'
$libraries=Join-Path $env:APPDATA 'Grasshopper/Libraries'
$targetDir=Join-Path $libraries 'IVANCALC.Eaw'
$target=Join-Path $targetDir 'IVANCALC.Eaw.gha'
$installLock=Join-Path $env:LOCALAPPDATA 'IVANCALC/Eaw/.installation.lock'
$installOwned=$false; $owned=$false; $staged=$null; $backup=$null; $moved=@(); $installed=@(); $code=1
try {
    New-Item -ItemType Directory -Path (Split-Path -Parent $lock) -Force | Out-Null
    New-Item -ItemType Directory -Path $lock -ErrorAction Stop | Out-Null
    $owned=$true
    Set-Content -LiteralPath (Join-Path $lock 'owner.txt') -Value "EPB $version install PID=$PID"
    New-Item -ItemType Directory -Path (Split-Path -Parent $installLock) -Force | Out-Null
    New-Item -ItemType Directory -Path $installLock -ErrorAction Stop | Out-Null
    $installOwned=$true
    if (Get-Process -Name Rhino -ErrorAction SilentlyContinue) { throw 'Close all Rhino processes before installation.' }
    $Source=(Resolve-Path -LiteralPath $Source).Path
    if ($Source -ine $dist) { throw "Not the canonical distribution path: $dist" }
    Assert-NativeInputs
    $expected=(Get-Content -LiteralPath ($Source+'.sha256') -Raw).Trim()
    $receipt=Get-Content -LiteralPath ($Source+'.build-perf.json') -Raw | ConvertFrom-Json
    $actual=(Get-FileHash -LiteralPath $Source -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($expected -notmatch '^[a-fA-F0-9]{64}$' -or $actual -ne $expected -or $actual -ne $receipt.sha256) { throw 'Candidate GHA hash mismatch.' }
    if ($receipt.stage -cne $releaseId -or $receipt.productVersion -cne $version -or $receipt.candidateStatus -ne 'NATIVE_BUILD_AND_METADATA_PASS' -or $receipt.mode -ne 'Qualification' -or $receipt.sourceSha256 -ne (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'source-lock.json') -Algorithm SHA256).Hash -or $receipt.rosterSha256 -ne (Get-FileHash -LiteralPath (Join-Path $PSScriptRoot 'component-roster.json') -Algorithm SHA256).Hash) { throw 'Run START.bat successfully first.' }
    if ($receipt.nativeVersionAuditSha256 -notmatch '^[a-fA-F0-9]{64}$' -or $receipt.nativeAssetsSha256 -notmatch '^[a-fA-F0-9]{64}$' -or $receipt.nativeReferencesSha256 -notmatch '^[a-fA-F0-9]{64}$' -or $receipt.nativeDependencyAuditSha256 -notmatch '^[a-fA-F0-9]{64}$') { throw 'Native dependency evidence incomplete.' }
    $run=(Resolve-Path -LiteralPath $receipt.run).Path
    $runRoot=(Resolve-Path -LiteralPath $runRoot).Path
    if (!$run.StartsWith($runRoot+'\',[System.StringComparison]::OrdinalIgnoreCase)) { throw 'Build evidence is not in this source tree.' }
    foreach ($pair in @(@('release-version.log',$receipt.nativeVersionAuditSha256),@('native-project.assets.json',$receipt.nativeAssetsSha256),@('native-compile-references.txt',$receipt.nativeReferencesSha256),@('native-dependencies.log',$receipt.nativeDependencyAuditSha256))) {
        if ((Get-FileHash -LiteralPath (Join-Path $run $pair[0]) -Algorithm SHA256).Hash -ne $pair[1]) { throw "Build evidence hash mismatch: $($pair[0])" }
    }
    $summary=Get-Content -LiteralPath (Join-Path $run 'summary.json') -Raw | ConvertFrom-Json
    if ($summary.exitCode -ne 0 -or $summary.ghaSha256 -ne $actual -or $summary.productVersion -cne $version) { throw 'Build completion receipt missing or inconsistent.' }
    $id=[string](New-Guid)
    $backup=Join-Path $env:LOCALAPPDATA "IVANCALC/Eaw/installation-backups/$id"
    New-Item -ItemType Directory -Path $backup -Force | Out-Null
    New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
    $staged=Join-Path $backup 'pending'; New-Item -ItemType Directory -Path $staged | Out-Null
    foreach ($suffix in @('','.sha256','.build-perf.json')) { Copy-Item -LiteralPath ($Source+$suffix) -Destination (Join-Path $staged ('IVANCALC.Eaw.gha'+$suffix)) }
    if ((Get-FileHash -LiteralPath (Join-Path $staged 'IVANCALC.Eaw.gha') -Algorithm SHA256).Hash -ne $actual) { throw 'Staging copy hash mismatch.' }
    if (Get-Process -Name Rhino -ErrorAction SilentlyContinue) { throw 'Rhino started during installation; no replacement performed.' }
    # Preserve existing canonical cleanup and also retire flat EAW GHA copies.
    # Use distinct backup directories and original absolute paths for rollback.
    $canonicalBackup=Join-Path $backup 'canonical'
    $flatBackup=Join-Path $backup 'flat'
    New-Item -ItemType Directory -Path $canonicalBackup,$flatBackup -Force | Out-Null
    $old=@(Get-ChildItem -LiteralPath $targetDir -File | Where-Object {$_.Name -match '^IVANCALC\.(Eaw|Epb|BuildingCreator).*\.(gha|dll)(\.sha256|\.build-perf\.json)?$'})
    $flat=@(Get-ChildItem -LiteralPath $libraries -File | Where-Object {$_.Name -match '^IVANCALC\.Eaw(?:[-.].*)?\.gha(\.sha256|\.build-perf\.json)?$'})
    foreach($file in $old){
        $saved=Join-Path $canonicalBackup $file.Name
        Move-Item -LiteralPath $file.FullName -Destination $saved
        $moved += @{original=$file.FullName; saved=$saved}
    }
    foreach($file in $flat){
        $saved=Join-Path $flatBackup $file.Name
        Move-Item -LiteralPath $file.FullName -Destination $saved
        $moved += @{original=$file.FullName; saved=$saved}
        Write-Host "Backed up flat EAW file: $($file.FullName)"
    }
    foreach($suffix in @('','.sha256','.build-perf.json')) { $dest=$target+$suffix; Move-Item -LiteralPath (Join-Path $staged ('IVANCALC.Eaw.gha'+$suffix)) -Destination $dest; $installed += $dest }
    if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $actual) { throw 'Installed GHA hash mismatch.' }
    $code=0
    Write-Host "Installed EPB $version qualification candidate: $target"
    Write-Host "Previous installation backup: $backup"
    Write-Host 'Native Rhino runtime qualification remains pending. Restart Rhino 8 in .NET 8 or later mode and open Grasshopper.'
} catch {
    Write-Host "INSTALL FAILED: $($_.Exception.Message)" -ForegroundColor Red
    try {
        foreach($file in $installed){Remove-Item -LiteralPath $file -Force}
        foreach($entry in $moved){Move-Item -LiteralPath $entry.saved -Destination $entry.original}
    } catch { Write-Host "ROLLBACK INCOMPLETE: $($_.Exception.Message). Recovery backup: $backup" -ForegroundColor Red }
} finally {
    if($installOwned){Remove-Item -LiteralPath $installLock -Recurse -Force -ErrorAction SilentlyContinue}
    if($owned){Remove-Item -LiteralPath $lock -Recurse -Force -ErrorAction SilentlyContinue}
}
exit $code
