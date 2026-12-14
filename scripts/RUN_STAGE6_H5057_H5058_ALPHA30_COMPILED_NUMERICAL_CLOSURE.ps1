[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
Set-Location $root
$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Force -Path $artifacts | Out-Null
$log = Join-Path $artifacts 'alpha30-compiled-numerical-closure-run.log'

# Create the transcript before any external command. If anything fails later, this file remains.
Set-Content -LiteralPath $log -Value @(
    '============================================================',
    'IVANCALC EAW v0.6.0-alpha.30',
    'H 5057-2 / H 5058-2 COMPILED NUMERICAL CLOSURE',
    ('Started: ' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss.fff')),
    ('Root: ' + $root),
    '============================================================'
) -Encoding UTF8

function Write-RunLine([string]$Text = '') {
    Write-Host $Text
    Add-Content -LiteralPath $script:log -Value $Text -Encoding UTF8
}

function Invoke-NativeStep {
    param(
        [Parameter(Mandatory=$true)][string]$Name,
        [Parameter(Mandatory=$true)][string]$FilePath,
        [Parameter(Mandatory=$false)][string[]]$ArgumentList = @()
    )
    Write-RunLine ''
    Write-RunLine ('>>> STEP START: ' + $Name)
    Write-RunLine ('Command: ' + $FilePath + ' ' + ($ArgumentList -join ' '))
    $global:LASTEXITCODE = 0
    $previousErrorActionPreference = $ErrorActionPreference
    try {
        # PowerShell 5.1 can promote native stderr records to NativeCommandError when the
        # script-level preference is Stop. Numerical FAIL output is evidence, not a
        # PowerShell exception, so capture it under Continue and use the native exit code.
        $ErrorActionPreference = 'Continue'
        & $FilePath @ArgumentList 2>&1 | ForEach-Object {
            $line = $_.ToString()
            Write-Host $line
            Add-Content -LiteralPath $script:log -Value $line -Encoding UTF8
        }
        $code = $LASTEXITCODE
    } finally {
        $ErrorActionPreference = $previousErrorActionPreference
    }
    if ($null -eq $code) { $code = 0 }
    Write-RunLine ('<<< STEP END: ' + $Name + ' | exit=' + $code)
    return [int]$code
}

function Fail-Run([int]$Code, [string]$Message) {
    Write-RunLine ''
    Write-RunLine ('NUMERICAL RUN FAILED | exit=' + $Code)
    Write-RunLine $Message
    Write-RunLine ('Transcript preserved: ' + $script:log)
    exit $Code
}

function Assert-CompiledResult {
    param([string]$Path, [string]$Standard)
    if (-not (Test-Path -LiteralPath $Path)) { throw "Missing compiled result: $Path" }
    $d = Get-Content -LiteralPath $Path -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($d.release -ne 'v0.6.0-alpha.30') { throw "Wrong release in $Path" }
    if ($d.standard -ne $Standard) { throw "Wrong standard in $Path" }
    if ([int]$d.totalVariants -ne 4 -or [int]$d.passedVariants -ne 4 -or $d.allVariantsPassed -ne $true) {
        throw "Compiled closure is not 4/4 in $Path"
    }
    foreach ($r in @($d.results)) {
        $status = if ($null -ne $r.Status) { $r.Status } else { $r.status }
        if ($status -ne 'PASS') { throw "A variant is not PASS in $Path" }
        $climates = if ($null -ne $r.Climates) { @($r.Climates) } else { @($r.climates) }
        if ($climates.Count -ne 2) { throw "A variant does not have two climate branches in $Path" }
        foreach ($c in $climates) {
            $cs = if ($null -ne $c.Status) { $c.Status } else { $c.status }
            if ($cs -ne 'PASS') { throw "A climate branch is not PASS in $Path" }
        }
    }
}

function Set-ObjectProperty {
    param([object]$Object, [string]$Name, $Value)
    $prop = $Object.PSObject.Properties[$Name]
    if ($null -eq $prop) { $Object | Add-Member -NotePropertyName $Name -NotePropertyValue $Value }
    else { $prop.Value = $Value }
}

function Promote-Acceptance {
    $r57 = Join-Path $root 'validation\H5057_2_2025\h5057-2-alpha30-production-results.json'
    $r58 = Join-Path $root 'validation\H5058_2_2025\h5058-2-alpha30-production-results.json'
    Assert-CompiledResult -Path $r57 -Standard 'ÖNORM H 5057-2:2025-10'
    Assert-CompiledResult -Path $r58 -Standard 'ÖNORM H 5058-2:2025-10'

    $items = @(
        @{ Path = (Join-Path $root 'validation\H5057_2_2025\h5057-2-alpha30-acceptance.json'); Key = 'H5057_2NumericallyAccepted' },
        @{ Path = (Join-Path $root 'validation\H5058_2_2025\h5058-2-alpha30-acceptance.json'); Key = 'H5058_2NumericallyAccepted' }
    )
    foreach ($item in $items) {
        $d = Get-Content -LiteralPath $item.Path -Raw -Encoding UTF8 | ConvertFrom-Json
        Set-ObjectProperty $d 'compiledExecutionPerformed' $true
        Set-ObjectProperty $d 'compiledProductionExecutions' 8
        Set-ObjectProperty $d 'numericallyAccepted' 4
        Set-ObjectProperty $d $item.Key $true
        Set-ObjectProperty $d 'acceptanceEvidence' 'alpha30 compiled production-results JSON; 4 variants × reference/site climate; all published component comparisons within 0.011 kWh/month and all validation mappings closed'
        Set-ObjectProperty $d 'currentBlocker' $null
        $json = $d | ConvertTo-Json -Depth 100
        Set-Content -LiteralPath $item.Path -Value $json -Encoding UTF8
    }
    $acceptanceTxt = Join-Path $artifacts 'alpha30-compiled-acceptance.txt'
    Set-Content -LiteralPath $acceptanceTxt -Encoding UTF8 -Value @(
        'IVANCALC EAW v0.6.0-alpha.30 — COMPILED NUMERICAL ACCEPTANCE',
        'H 5057-2: 4/4 PASS (8/8 climate executions)',
        'H 5058-2: 4/4 PASS (8/8 climate executions)',
        'Evidence: validation/*/h505*-2-alpha30-production-results.json'
    )
    Write-RunLine 'PROMOTED: H5057-2 4/4 + H5058-2 4/4 compiled numerical acceptance'
}

Write-RunLine ''
Write-RunLine ('Transcript: ' + $log)
Write-RunLine ('PowerShell: ' + $PSVersionTable.PSVersion.ToString())

$dotnet = Get-Command dotnet.exe -ErrorAction SilentlyContinue
if ($null -eq $dotnet) { Fail-Run 10 '.NET SDK was not found on PATH.' }

$code = Invoke-NativeStep -Name 'dotnet --info' -FilePath $dotnet.Source -ArgumentList @('--info')
if ($code -ne 0) { Fail-Run 11 'dotnet --info failed.' }

Write-RunLine ''
Write-RunLine '>>> STEP START: validation corpus integrity preflight'
$requiredValidationFiles = @(
    'validation\H5057_2_2025\h5057-2-alpha12-targets.json',
    'validation\H5058_2_2025\h5058-2-alpha12-targets.json',
    'validation\B8110_6_2_2025\B8110_6_2_NWG_V1.json',
    'validation\B8110_6_2_2025\execution\projects\B8110_6_2_NWG_V1\heating-1.json'
)
foreach ($relativePath in $requiredValidationFiles) {
    $fullPath = Join-Path $root $relativePath
    if (-not (Test-Path -LiteralPath $fullPath -PathType Leaf)) {
        Fail-Run 12 ('Required validation file is missing: ' + $relativePath + '. Restore the validation folder from the release archive before running numerical closure.')
    }
    Write-RunLine ('FOUND | ' + $relativePath)
}
Write-RunLine '<<< STEP END: validation corpus integrity preflight | exit=0'

# Build is executed in its own cmd.exe process. No nested BAT control flow can terminate this runner.
$buildBat = Join-Path $root 'scripts\BUILD_GHA.bat'
$cmd = if ($env:ComSpec) { $env:ComSpec } else { 'cmd.exe' }
$buildCommand = 'call "' + $buildBat + '"'
$code = Invoke-NativeStep -Name 'self-contained Grasshopper build' -FilePath $cmd -ArgumentList @('/d','/c',$buildCommand)
if ($code -ne 0) { Fail-Run 1 'Grasshopper build failed. See artifacts\build-gha.log as well.' }

$env:H5057_H5058_NUMERICAL_CLOSURE = '1'
$code = Invoke-NativeStep -Name 'H5057/H5058 eight-case production-vs-oracle harness' -FilePath $dotnet.Source -ArgumentList @(
    'run','--project','tests\IVANCALC.Eaw.H5057H5058.Validation.Tests\IVANCALC.Eaw.H5057H5058.Validation.Tests.csproj','-c','Release'
)
if ($code -ne 0) {
    Write-RunLine ''
    Write-RunLine 'The numerical harness returned FAIL. This is now a diagnostic result, not a runner failure.'
    Write-RunLine 'Expected evidence files (if each standard reached execution):'
    Write-RunLine '  validation\H5057_2_2025\h5057-2-alpha30-production-results.json'
    Write-RunLine '  validation\H5058_2_2025\h5058-2-alpha30-production-results.json'
    Fail-Run 20 'Upload this transcript plus the two production-results JSON files.'
}

try {
    Write-RunLine ''
    Write-RunLine '>>> STEP START: acceptance promotion (PowerShell, no Python required)'
    Promote-Acceptance
    Write-RunLine '<<< STEP END: acceptance promotion | exit=0'
} catch {
    Write-RunLine ('Acceptance promotion error: ' + $_.Exception.Message)
    Fail-Run 26 'Compiled harness passed but acceptance promotion validation failed.'
}

$code = Invoke-NativeStep -Name 'H5056 regression' -FilePath $dotnet.Source -ArgumentList @(
    'run','--project','tests\IVANCALC.Eaw.H5056.Validation.Tests\IVANCALC.Eaw.H5056.Validation.Tests.csproj','-c','Release'
)
if ($code -ne 0) { Fail-Run 21 'H5056 regression failed after numerical closure.' }

$code = Invoke-NativeStep -Name 'H5050 six-scenario regression' -FilePath $dotnet.Source -ArgumentList @(
    'run','--project','tests\IVANCALC.Eaw.H5050.Validation.Tests\IVANCALC.Eaw.H5050.Validation.Tests.csproj','-c','Release'
)
if ($code -ne 0) { Fail-Run 22 'H5050 regression failed after numerical closure.' }

# Python static audits are useful evidence, but no longer a prerequisite for executing/promoting the compiled numerical gate.
$pythonCmd = $null
$pythonArgsPrefix = @()
$py = Get-Command py.exe -ErrorAction SilentlyContinue
if ($null -ne $py) {
    $pythonCmd = $py.Source
    $pythonArgsPrefix = @('-3')
} else {
    $py2 = Get-Command python.exe -ErrorAction SilentlyContinue
    if ($null -ne $py2) { $pythonCmd = $py2.Source }
}
if ($null -ne $pythonCmd) {
    foreach ($script in @('scripts\static_alpha30_windows_powershell_encoding_audit.py','scripts\static_alpha30_b8110_cooling_and_qhstar_mapping_audit.py','scripts\static_alpha30_alpha29_evidence_replay.py','scripts\static_source_compile_preflight.py','scripts\static_h5057_h5058_alpha12_validation_oracle_closure.py')) {
        $args = @($pythonArgsPrefix + @($script))
        $code = Invoke-NativeStep -Name ('optional static audit: ' + $script) -FilePath $pythonCmd -ArgumentList $args
        if ($code -ne 0) { Fail-Run 30 ('Static audit failed: ' + $script) }
    }
} else {
    Write-RunLine ''
    Write-RunLine 'OPTIONAL STATIC AUDITS SKIPPED: Python launcher was not found. Compiled numerical acceptance remains valid because promotion is PowerShell-native.'
}

Write-RunLine ''
Write-RunLine '============================================================'
Write-RunLine 'ALPHA.30 COMPILED NUMERICAL CLOSURE PASS'
Write-RunLine 'H 5057-2 = 4/4'
Write-RunLine 'H 5058-2 = 4/4'
Write-RunLine ('Finished: ' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss.fff'))
Write-RunLine ('Transcript: ' + $log)
Write-RunLine '============================================================'
exit 0
