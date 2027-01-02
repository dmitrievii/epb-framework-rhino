param(
    [ValidateSet('Auto','Local','Strict')][string]$Mode = 'Auto',
    [Parameter(Mandatory=$true)][string]$Root,
    [Parameter(Mandatory=$true)][string]$Run,
    [switch]$Prepare,
    [string]$RecoveryDirectory
)

$ErrorActionPreference = 'Stop'
$manifestNames = @('PACKAGE_MANIFEST.json','build/native/source-lock.json')
$recoveryRoot = Join-Path $Root 'artifacts/native/recovery'
$recovery = if ($RecoveryDirectory) { $RecoveryDirectory } else { Join-Path $recoveryRoot ((Get-Date -Format 'yyyyMMdd_HHmmss_fff') + '_' + [guid]::NewGuid().ToString('N')) }
New-Item -ItemType Directory -Path $recovery -Force | Out-Null
$records = @{}

function Hash([string]$Path) { (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }

foreach ($name in $manifestNames) {
    $path = Join-Path $Root $name
    $backup = Join-Path $recovery (($name -replace '[\\/]','_') + '.original')
    Copy-Item -LiteralPath $path -Destination $backup
    $records[$name] = [ordered]@{
        path=$name; originalBackup=$backup; originalSha256=(Hash $path)
        originalBytes=(Get-Item -LiteralPath $path).Length; refreshedSha256=$null
        restored=$false; restorationStatus='PENDING'
    }
}

$manifestMode = if ($Mode -eq 'Auto') {
    if ($env:CI -eq 'true' -or $env:GITHUB_ACTIONS -eq 'true') { 'Strict' }
    elseif ($env:EPB_LOCAL_SDK -eq '1') { 'Local' } else { 'Local' }
} else { $Mode }

$state = [ordered]@{ mode=$manifestMode; startedUtc=(Get-Date).ToUniversalTime().ToString('o'); recoveryDirectory=$recovery; records=$records }
$state | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $recovery 'recovery.json') -Encoding UTF8
@"
Recovery evidence is persistent and must be reviewed before retrying an interrupted build.
If each manifest currently hashes to its recorded refreshedSha256, restore the corresponding originalBackup file.
If a manifest has another hash, preserve it and resolve the user change manually.
After review, rerun the native launcher with EPB_BUILD_MODE=Local or Strict as appropriate.
"@ | Set-Content -LiteralPath (Join-Path $recovery 'recovery-instructions.txt') -Encoding UTF8

function Save-State { $state | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $recovery 'recovery.json') -Encoding UTF8 }

if ($manifestMode -eq 'Strict') {
    & python (Join-Path $Root 'build/package.py')
    if ($LASTEXITCODE -ne 0) { Remove-Item -LiteralPath $recovery -Recurse -Force -ErrorAction SilentlyContinue; throw 'Strict mode rejected stale or invalid package/source locks.' }
} else {
    & python (Join-Path $Root 'build/package.py') --refresh
    if ($LASTEXITCODE -ne 0) { throw 'Local manifest refresh failed.' }
}

foreach ($name in $manifestNames) {
    $path = Join-Path $Root $name
    $records[$name].refreshedSha256 = Hash $path
}
$state.refreshedUtc=(Get-Date).ToUniversalTime().ToString('o'); Save-State

if ($Prepare) { Write-Output $recovery; exit 0 }

function Restore-Manifests {
    foreach ($name in $manifestNames) {
        $path = Join-Path $Root $name
        $current = Hash $path
        $record = $records[$name]
        if ($current -eq $record.refreshedSha256) {
            Copy-Item -LiteralPath $record.originalBackup -Destination $path -Force
            $record.restored = ((Hash $path) -eq $record.originalSha256)
            $record.restorationStatus = if ($record.restored) { 'RESTORED_BYTE_EXACT' } else { 'RESTORE_HASH_FAILURE' }
        } else {
            $record.restorationStatus = 'PRESERVED_POST_REFRESH_USER_CHANGE'
        }
    }
    $state.finishedUtc=(Get-Date).ToUniversalTime().ToString('o'); Save-State
}

try { Restore-Manifests } finally { Remove-Item -LiteralPath $recovery -Recurse -Force -ErrorAction SilentlyContinue }
