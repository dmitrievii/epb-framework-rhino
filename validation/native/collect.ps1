$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '../../build/native/release.ps1')
$homePath=Join-Path ([Environment]::GetFolderPath('MyDocuments')) ('IVANCALC_'+$releaseId)
$run=Get-ChildItem -LiteralPath $homePath -Directory | Sort-Object Name -Descending | Where-Object {Test-Path -LiteralPath (Join-Path $_.FullName 'receipt.json')} | Select-Object -First 1
if(!$run){throw 'Run NATIVE_AHU_ROUNDTRIP.py in Rhino first.'}
$checklist=Join-Path $run.FullName 'native-checklist.csv'
if(!(Test-Path -LiteralPath $checklist)){Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'native-checklist.csv') -Destination $checklist}
$out=Join-Path ([Environment]::GetFolderPath('MyDocuments')) (($releaseId+'_EVIDENCE_')+(Get-Date -Format 'yyyyMMdd_HHmmss_fff')+'.zip')
Compress-Archive -Path (Join-Path $run.FullName '*') -DestinationPath $out -CompressionLevel Optimal
Write-Host ('Evidence archive: '+$out)
Write-Host ('Checklist to complete before collecting final evidence: '+$checklist)
Write-Host 'Includes test project and AHU declarations; review before sharing. Archive roundtrip alone is not full native acceptance.'
