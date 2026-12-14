#!/usr/bin/env python3
from pathlib import Path
import csv, hashlib, json
ROOT=Path(__file__).resolve().parents[1]
RELEASE='0.7.19-alpha.1-phase7.19-iso52016-part3-avf-physics-coupling'
issues=[]
def req(ok,msg):
    if not ok: issues.append(msg)
def text(rel):
    p=ROOT/rel; req(p.is_file(),f'missing:{rel}'); return p.read_text(encoding='utf-8') if p.is_file() else ''
def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
def tree_hash(d):
    fs=[p for p in d.rglob('*') if p.is_file() and not any(x in {'bin','obj','__pycache__','.pytest_cache'} for x in p.relative_to(d).parts)]
    h=hashlib.sha256()
    for p in sorted(fs,key=lambda x:x.relative_to(d).as_posix()):
        h.update(p.relative_to(d).as_posix().encode()+b'\0'+sha(p).encode()+b'\n')
    return len(fs),h.hexdigest()

props=text('Directory.Build.props'); gh=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
req('<VersionPrefix>0.7.19</VersionPrefix>' in props,'version-prefix')
req('<VersionSuffix>alpha.1-phase7.19-iso52016-part3-avf-physics-coupling</VersionSuffix>' in props,'version-suffix')
req('<Version>0.7.19-alpha.1</Version>' in gh,'gh-version')
req(RELEASE in gh,'gh-release')
req('IVANCALC.Eaw-0.7.19-alpha.1-phase7.19-iso52016-part3-avf-physics-coupling-rhino8-net8.gha' in gh,'gha-distribution-name')

# Frozen national/monthly owners.
n,h=tree_hash(ROOT/'src/IVANCALC.Eaw.Normative.At2025'); req(n==130,f'at-files:{n}'); req(h=='774ee722acdb5853b0ddc1feeca9e509ac702d3f58e62d8d741a58a0e705c8fa',f'at-hash:{h}')
monthly=ROOT/'src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016MonthlyBalanceKernel.cs'; req(sha(monthly)=='0b98f96843bf2ad5a15841e26b71f549c38e19cbf9018bd6ad6c30441859a231','monthly-hash')

# Amendment 1 remains the production reference-control overlay.
amend=ROOT/'src/EPB/Standards/ISO/ISO_52016_3/amendments/A1_2025'
reg=json.loads((amend/'AMENDMENT_REGISTER.json').read_text(encoding='utf-8')); req(reg['source_sha256']=='06c6b064985eef0a10eea76ed74baef967ebdf08b45fac7d1f078fbffa232d28','a1-source-hash')
with (amend/'annex_c1_patterns.csv').open(newline='',encoding='utf-8') as f:c1=list(csv.DictReader(f))
with (amend/'annex_c2_c8_state_positions.csv').open(newline='',encoding='utf-8') as f:c28=list(csv.DictReader(f))
req(len(c1)==8,f'a1-c1:{len(c1)}'); req(len(c28)==161,f'a1-c2-c8:{len(c28)}')
for t in range(2,9): req(sum(r['table']==f'Table C.{t}' for r in c28)==23,f'a1-c{t}-23-states')

# Part 3 coverage / ownership.
std=text('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3Standard.cs')
for marker in [
    'AvfM2_8PhysicsCouplingComplete=true',
    'NativeIso52022AvfBridgeAvailable=true',
    'AvfAirflowPressureBuoyancyCavitySolverComplete=false',
    'DetailedMultiNodeZoneCouplingComplete=true',
    'AutomaticProductDataToStateCatalogComplete=false']:
    req(marker in std,f'coverage:{marker}')

avf=text('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3AvfIntegration.cs')
for marker in [
    'IIso52016Part3AvfPhysicsProvider',
    'Iso52016Part3AvfPhysicsResult',
    'Iso52016Part3Iso52022AvfPhysicsProvider',
    'ISO52022-3_M2-8_Phase7.19_AVF_bridge',
    'AVF_HYB', 'AVF_IE', 'AVF_EI', 'AVF_BUF', 'AVF_II', 'AVF_EE',
    'Iso52016Part3AvfStateBinding',
    'Iso52016Part3AvfStateCatalog',
    'Iso52016Part3AvfControlPlan',
    'Iso52016Part3AvfInteractiveIntegration']:
    req(marker in avf,f'avf:{marker}')
req(avf.count('Iso52016HourlySolver.Calculate(')==1,'avf-integration-single-part1-solver-call')
req('does not invent HYB' in avf or 'does not invent HYB natural+mechanical' in avf,'hyb-fail-closed')
req('cannot model IE/EI through-flow' in avf,'through-flow-fail-closed')

# Part1 matrix-ready AVF contribution.
det1=text('src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016DetailedAdaptiveContracts.cs')
for marker in [
    'Iso52016HourlyAvfContribution',
    'VentilationAirFlowRateCubicMetresPerSecond',
    'AdditionalNodeHeatFluxWattsPerSquareMetre',
    'AdditionalZoneConvectiveHeatFluxWattsPerSquareMetre',
    'AuxiliaryElectricPowerWatts',
    'AVF_BUF','AVF_IE','AVF_EI','AVF_II','AVF_EE']:
    req(marker in det1,f'part1-avf-contract:{marker}')
solver=text('src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016HourlySolver.cs')
for marker in ['AvfContribution','AdditionalNodeHeatFluxWattsPerSquareMetre','AdditionalZoneConvectiveHeatFluxWattsPerSquareMetre','AuxiliaryElectricPowerWatts']:
    req(marker in solver,f'part1-avf-solver:{marker}')

# GH production surface.
ghstate=text('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/ActivelyVentilatedFacadeStateComponent.cs')
for marker in ['AVF State — Validation','04 Adaptive','M2-8','does not calculate wind pressure, buoyancy or cavity airflow','Iso52016Part3AvfStateBinding']:
    req(marker in ghstate,f'gh-avf-state:{marker}')
ghcontrol=text('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/ActivelyVentilatedFacadeControlComponent.cs')
for marker in ['AVF Control — Validation','04 Adaptive','Table 34','Iso52016Part3AvfControlPlan','Preferred mode']:
    req(marker in ghcontrol,f'gh-avf-control:{marker}')
tb=text('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EpbThermalBalanceComponent.cs')
for marker in ['Iso52016Part3AvfControlPlan','Iso52016Part3AvfInteractiveIntegration','Part3-AVF']:
    req(marker in tb,f'gh-tb-avf:{marker}')
mono=text('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')
for marker in ['ActivelyVentilatedFacadeStateComponent','ActivelyVentilatedFacadeControlComponent','const int expectedComponentCount = 57 + 15;']:
    req(marker in mono,f'monolith:{marker}')

# Native/GH exact test census oracles.
p719=text('tests/IVANCALC.Epb.Iso52016Part3.Phase719.Tests/Program.cs')
req('if(p!=42)' in p719 and 'PHASE 7.19 AVF PHYSICS COUPLING TESTS PASS' in p719,'phase719-native-42')
gh719=text('tests/IVANCALC.Eaw.Grasshopper.Phase719.Avf.Tests/Program.cs')
req('if(p!=14)' in gh719 and 'PHASE 7.19 AVF PRODUCTION SURFACE TESTS PASS' in gh719,'phase719-gh-14')
p718=text('tests/IVANCALC.Epb.Iso52016Part3.Phase718.Tests/Program.cs')
req('if(p!=33)' in p718,'phase718-native-33-preserved')

# Required release evidence/gates.
for rel in [
    'PHASE7_19_CHANGE_REGISTER.md','PHASE7_19_AVF_RECONCILIATION.md','PHASE7_19_INTEGRATION_REPORT.md',
    'PHASE7_19_BUILD_VERIFICATION_REPORT.md','PHASE7_19_RELEASE_STATUS.md',
    'scripts/PHASE7_19_GATE_LINUX.sh','scripts/PHASE7_19_GATE.cmd']:
    req((ROOT/rel).is_file(),f'release-evidence:{rel}')

# Release hygiene.
for p in ROOT.rglob('*'):
    rel=p.relative_to(ROOT)
    if p.is_dir() and p.name in {'bin','obj','__pycache__','.pytest_cache','.vs'}: issues.append(f'generated-dir:{rel}')
    if p.is_file() and p.suffix.lower() in {'.dll','.pdb','.exe','.pyc','.gha'}: issues.append(f'compiled-file:{rel}')
    if p.is_file() and p.suffix.lower() in {'.pdf','.docx'}: issues.append(f'licensed-document:{rel}')
if issues:
    print(f'FAIL phase7.19 source static gate: {len(issues)} issue(s)')
    for x in issues[:300]: print(' -',x)
    raise SystemExit(1)
print('PASS phase7.19 source static gate')
print('release='+RELEASE)
print('native AVF oracle=42 checks')
print('GH AVF production oracle=14 checks')
print('strict monolithic source oracle=72 concrete GH components')
print('native ISO52022 bridge=BUF/II/EE; IE/EI/HYB remain fail-closed/external-provider routes')
print(f'AT2025 files={n} tree_sha256={h}')
print('monthly_kernel_sha256='+sha(monthly))
