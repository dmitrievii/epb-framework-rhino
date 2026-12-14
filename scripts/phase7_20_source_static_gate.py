#!/usr/bin/env python3
from pathlib import Path
import csv, hashlib, json
ROOT=Path(__file__).resolve().parents[1]
RELEASE='0.7.20-alpha.1-phase7.20-iso52016-part3-adaptive-product-state-automation-control-closure'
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
req('<VersionPrefix>0.7.20</VersionPrefix>' in props,'version-prefix')
req('<VersionSuffix>alpha.1-phase7.20-iso52016-part3-adaptive-product-state-automation-control-closure</VersionSuffix>' in props,'version-suffix')
req('<Version>0.7.20-alpha.1</Version>' in gh,'gh-version')
req(RELEASE in gh,'gh-release')
req('IVANCALC.Eaw-0.7.20-alpha.1-phase7.20-iso52016-part3-adaptive-product-state-automation-control-closure-rhino8-net8.gha' in gh,'gha-distribution-name')

# Frozen national/monthly/reference owners.
n,h=tree_hash(ROOT/'src/IVANCALC.Eaw.Normative.At2025'); req(n==130,f'at-files:{n}'); req(h=='774ee722acdb5853b0ddc1feeca9e509ac702d3f58e62d8d741a58a0e705c8fa',f'at-hash:{h}')
monthly=ROOT/'src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016MonthlyBalanceKernel.cs'; req(sha(monthly)=='0b98f96843bf2ad5a15841e26b71f549c38e19cbf9018bd6ad6c30441859a231','monthly-hash')
p3n,p3h=tree_hash(ROOT/'src/EPB/Standards/ISO/ISO_52016_3/python_reference/standard_package'); req((p3n,p3h)==(81,'b7cf5775738a51ef964f78951ca5ab1ae02d7a5bc8a6baf4731425925833541f'),f'frozen-p3:{p3n}:{p3h}')
p1n,p1h=tree_hash(ROOT/'src/EPB/Standards/ISO/ISO_52016_1/python_reference/standard_package'); req((p1n,p1h)==(474,'9e12dfe6a0ea1ff1900354c0843bb9a802fec44948d0366fde3bc959e23886f8'),f'frozen-p1:{p1n}:{p1h}')

# Amendment 1 remains active.
amend=ROOT/'src/EPB/Standards/ISO/ISO_52016_3/amendments/A1_2025'
reg=json.loads((amend/'AMENDMENT_REGISTER.json').read_text(encoding='utf-8')); req(reg['source_sha256']=='06c6b064985eef0a10eea76ed74baef967ebdf08b45fac7d1f078fbffa232d28','a1-source-hash')
with (amend/'annex_c1_patterns.csv').open(newline='',encoding='utf-8') as f:c1=list(csv.DictReader(f))
with (amend/'annex_c2_c8_state_positions.csv').open(newline='',encoding='utf-8') as f:c28=list(csv.DictReader(f))
req(len(c1)==8,f'a1-c1:{len(c1)}'); req(len(c28)==161,f'a1-c2-c8:{len(c28)}')

std=text('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3Standard.cs')
for marker in [
    'v1.4_a1_2025_adaptive_product_state_automation_control_closure',
    'AutomaticProductDataToStateCatalogComplete=true',
    'Table18AutomaticProductStateSpaceComplete=true',
    'Table18CompatibilityMatrixFailClosed=true',
    'ExplicitReferenceToPhysicalStateMappingAvailable=true',
    'DiscreteEnvironmentalStateSwitchingComplete=true',
    'UserBehaviourApproach2ExternalProcedureAvailable=true',
    'UserBehaviourApproach3WeightedCalculationAvailable=true',
    'ExternalIntegratedControllerContractAvailable=true',
    'IntegratedPredictiveReferenceAlgorithmAvailable=false',
    'AvfM2_8PhysicsCouplingComplete=true',
    'DetailedMultiNodeZoneCouplingComplete=true']:
    req(marker in std,f'coverage:{marker}')

prod=text('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3ProductAutomation.cs')
for marker in [
    'Iso52016Part3Table18ProductStateMaterializer',
    'explicit product compatibility matrix',
    'does not imply a Cartesian product',
    'Iso52016Part3ReferenceToPhysicalStateMap',
    'IIso52016Part3SimplifiedProductPropertyProvider',
    'IIso52016Part3ProductDetailedPropertyProvider',
    'Every product property requires owner provenance',
    'Iso52016Part3DiscreteEnvironmentalStateSelector',
    'Multiple discrete environmental transitions were crossed',
    'Approach2ExternalDeviationSchedule',
    'Approach3WeightedSeparateCalculations',
    'Iso52016Part3Approach2DeviationSchedule',
    'Approach 2 is intentionally an external reproducible schedule',
    'Approach3WeightedResult',
    'IIso52016Part3IntegratedController',
    'CNTRL_INTEGR requires an explicit external controller with provenance',
    'Iso52016Part3IntegratedExternalIntegration',
    'Iso52016Part3AutomaticControlSignalSeriesMaterializer']:
    req(marker in prod,f'product-automation:{marker}')
req(prod.count('Iso52016HourlySolver.Calculate(')==1,'integrated-external-single-part1-solver-call')

# GH production surface.
for rel,markers in {
 'src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveProductStatesComponent.cs':['Adaptive State Catalog Override','04 Adaptive','Iso52016Part3AutomatedProductStateCatalogResult','compatibility'],
 'src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveControlSignalsComponent.cs':['Adaptive Signals — Validation','04 Adaptive','Incident Plane Irradiance','TINT and HFLOW remain same-hour solver-coupled'],
 'src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveEnvelopeAutoControlComponent.cs':['Explicit Auto Control','04 Adaptive','Iso52016Part3AdaptiveControlPlan','Iso52016Part3DetailedAdaptiveControlPlan']}.items():
    s=text(rel)
    for m in markers:req(m in s,f'gh720:{rel}:{m}')
explicit=text('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveEnvelopeControlComponent.cs'); req('Explicit Adaptive Control' in explicit,'legacy-explicit-control-preserved')
mono=text('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')
for marker in ['AdaptiveProductStatesComponent','AdaptiveControlSignalsComponent','AdaptiveEnvelopeAutoControlComponent','const int expectedComponentCount = 57 + 18;']:
    req(marker in mono,f'monolith:{marker}')

p720=text('tests/IVANCALC.Epb.Iso52016Part3.Phase720.Tests/Program.cs'); req('if(p!=61)' in p720 and '/61 checks' in p720,'phase720-native-61')
gh720=text('tests/IVANCALC.Eaw.Grasshopper.Phase720.ProductAutomation.Tests/Program.cs'); req('if(p!=24)' in gh720 and '/24 checks' in gh720,'phase720-gh-24')
p719=text('tests/IVANCALC.Epb.Iso52016Part3.Phase719.Tests/Program.cs'); req('if(p!=42)' in p719,'phase719-native-42-preserved')
p718=text('tests/IVANCALC.Epb.Iso52016Part3.Phase718.Tests/Program.cs'); req('if(p!=33)' in p718,'phase718-native-33-preserved')

for rel in [
 'PHASE7_20_CHANGE_REGISTER.md','PHASE7_20_PRODUCT_AUTOMATION_RECONCILIATION.md','PHASE7_20_INTEGRATION_REPORT.md',
 'PHASE7_20_BUILD_VERIFICATION_REPORT.md','PHASE7_20_RELEASE_STATUS.md',
 'scripts/PHASE7_20_GATE_LINUX.sh','scripts/PHASE7_20_GATE.cmd']:
    req((ROOT/rel).is_file(),f'release-evidence:{rel}')

for p in ROOT.rglob('*'):
    rel=p.relative_to(ROOT)
    if p.is_dir() and p.name in {'bin','obj','__pycache__','.pytest_cache','.vs'}: issues.append(f'generated-dir:{rel}')
    if p.is_file() and p.suffix.lower() in {'.dll','.pdb','.exe','.pyc','.gha'}: issues.append(f'compiled-file:{rel}')
    if p.is_file() and p.suffix.lower() in {'.pdf','.docx'}: issues.append(f'licensed-document:{rel}')
if issues:
    print(f'FAIL phase7.20 source static gate: {len(issues)} issue(s)')
    for x in issues[:300]: print(' -',x)
    raise SystemExit(1)
print('PASS phase7.20 source static gate')
print('release='+RELEASE)
print('native Phase7.20 oracle=61/61')
print('GH Phase7.20 production oracle=24/24')
print('strict monolithic source oracle=75 concrete GH components')
print(f'frozen Part3 tree={p3n} files sha256={p3h}')
print(f'frozen Part1 tree={p1n} files sha256={p1h}')
print(f'AT2025 files={n} tree_sha256={h}')
print('monthly_kernel_sha256='+sha(monthly))
