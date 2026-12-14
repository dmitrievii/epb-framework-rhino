# Shared release identity. Dot-source from build/native scripts.
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$manifest=Join-Path $PSScriptRoot 'source-lock.json'
$release=Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
[xml]$versionProps=Get-Content -LiteralPath (Join-Path $root 'build/Version.props') -Raw
$version=[string]$versionProps.Project.PropertyGroup.EpbVersionPrefix
$suffix=[string]$versionProps.Project.PropertyGroup.EpbVersionSuffix
if ($suffix) {$version+='-'+$suffix}
if ($version -notmatch '^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$' -or $release.productVersion -cne $version -or $release.format -ne 'EPB-NATIVE-INPUTS-2') {throw 'Release version or native manifest mismatch.'}
$fileVersion=[string]$versionProps.Project.PropertyGroup.EpbFileVersion
$dist=Join-Path $root ('dist/IVANCALC.Eaw-'+$version+'-rhino8-net8.gha')
$runRoot=Join-Path $root 'artifacts/native/runs'
$releaseId='EPB-'+$version

function Assert-NativeInputs {
    $m=Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
    if ($m.productVersion -cne $version -or $m.format -ne 'EPB-NATIVE-INPUTS-2') {throw 'Wrong native input manifest'}
    foreach($f in $m.files){
        $p=Join-Path $root $f.path
        if(!(Test-Path -LiteralPath $p -PathType Leaf) -or (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash -ne $f.sha256){throw "Native input mismatch: $($f.path)"}
    }
    foreach($folder in @('src','specification','build/native','tools/IVANCALC.Eaw.BuildPerfGate')) {
        $expected=@($m.files | Where-Object {$_.path.StartsWith($folder+'/')} | ForEach-Object {$_.path})
        $actual=@(Get-ChildItem -LiteralPath (Join-Path $root $folder) -File -Recurse -Force | Where-Object {$_.FullName -notmatch '[\\/](bin|obj|\.git|\.vs|__pycache__)[\\/]' -and $_.FullName -ne $manifest -and $_.Extension -notin @('.user','.suo','.pyc')} | ForEach-Object {$_.FullName.Substring($root.Length+1).Replace('\','/')})
        if (@(Compare-Object $expected $actual).Count -ne 0){throw "Native input roster mismatch: $folder; extract into a clean directory."}
    }
}
