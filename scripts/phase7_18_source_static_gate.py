#!/usr/bin/env python3
from pathlib import Path
import csv, hashlib, json
ROOT=Path(__file__).resolve().parents[1]
RELEASE='0.7.18-alpha.1-phase7.18-iso52016-part3-detailed-multinode-coupling'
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
req('<VersionPrefix>0.7.18</VersionPrefix>' in props,'version-prefix')
req('<VersionSuffix>alpha.1-phase7.18-iso52016-part3-detailed-multinode-coupling</VersionSuffix>' in props,'version-suffix')
req('<Version>0.7.18-alpha.1</Version>' in gh,'gh-version'); req(RELEASE in gh,'gh-release')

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
    'v1.2_a1_2025_detailed_multinode_coupling',
    'Amendment1Applied=true','Tables7To18TypedMaterializersComplete=true','AutomaticControlSignalsComplete=true',
    'NativePerformanceKpisComplete=true','NativeClause7QualityControlSupportComplete=true',
    'DetailedMultiNodeZoneCouplingComplete=true','AvfAirflowPressureBuoyancyCavitySolverComplete=false',
    'AutomaticProductDataToStateCatalogComplete=false']:
    req(marker in std,f'coverage:{marker}')

# Clause 6.5.2 detailed coupling seam: Part3 selects / converges, external property owner supplies properties, Part1 owns matrix.
det3=text('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3DetailedIntegration.cs')
for marker in [
    'NormativeDefaultToleranceSameUnit=0.03',
    'IIso52016Part3DetailedPropertyProvider',
    'Iso52016Part3DetailedPropertySnapshot',
    'Executable detailed coupling requires one externally supplied node heat capacity per Table 8 node.',
    'ExternalPropertyMethod',
    'Iso52016Part3DetailedAdaptiveStateCatalog',
    'Iso52016Part3DetailedInteractiveController',
    'Iso52016Part3DetailedInteractiveIntegration']:
    req(marker in det3,f'part3-detailed:{marker}')
req(det3.count('Iso52016HourlySolver.Calculate(')==1,'detailed-integration-single-part1-solver-call')

# Part1 matrix-ready contracts and solver execution.
det1=text('src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016DetailedAdaptiveContracts.cs')
for marker in [
    'Iso52016HourlyDetailedTransparentState','NumberOfNodes<2||NumberOfNodes>10',
    'NodeHeatCapacitiesJoulesPerSquareMetreKelvin','Iso52016DetailedNodeConnection',
    'EffectiveSolarAbsorptanceByNode','DirectSolarTransmittance','DaylightTransmittance',
    'IIso52016HourlyDetailedTransparentStateController']:
    req(marker in det1,f'part1-contract:{marker}')
contracts=text('src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016Contracts.cs')
for marker in ['DynamicDetailedTransparentStatesByElementId','InteractiveDetailedTransparentStateController','DetailedConvergence']:
    req(marker in contracts,f'part1-input:{marker}')
solver=text('src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016HourlySolver.cs')
for marker in ['InteractiveDetailedTransparentStateController','DynamicDetailedTransparentStatesByElementId','NodeHeatCapacitiesJoulesPerSquareMetreKelvin','EffectiveSolarAbsorptanceByNode','DirectSolarTransmittance','PropertyConvergenceToleranceSameUnit']:
    req(marker in solver,f'part1-solver:{marker}')

# A1 MM1 semantics remain in both simplified and detailed controller paths.
adapt=text('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3AdaptiveIntegration.cs')
req('_previousOperativeTemperatureCelsius' in adapt and 'previous time interval' in adapt,'a1-simplified-mm1-history')
req('_previousOperativeTemperatureCelsius' in det3 and 'A1_Table26_MM1_previous_time_interval' in det3 and 'ControlType.Manual or Iso52016Part3ControlType.Motorized' in det3,'a1-detailed-mm1-history')

# GH authoring surface and monolithic shape.
ghstate=text('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/DetailedAdaptiveEnvelopeStateComponent.cs')
for marker in ['Detailed State Override','04 Adaptive','ISO 52022-3','Node Heat Capacities','Iso52016Part3DetailedAdaptiveStateBinding']:
    req(marker in ghstate,f'gh-detailed:{marker}')
control=text('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveEnvelopeControlComponent.cs')
for marker in ['Iso52016Part3DetailedAdaptiveStateCatalog','Iso52016Part3DetailedAdaptiveStateBinding','GH_ParamAccess.list']:
    req(marker in control,f'gh-control:{marker}')
tb=text('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EpbThermalBalanceComponent.cs')
req('Iso52016Part3DetailedInteractiveIntegration' in tb,'gh-tb-detailed-dispatch')
mono=text('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')
req('DetailedAdaptiveEnvelopeStateComponent' in mono,'monolith-detailed-component')
req('const int expectedComponentCount = 57 + 13;' in mono,'component-count-70')

# Native test surfaces.
p718=text('tests/IVANCALC.Epb.Iso52016Part3.Phase718.Tests/Program.cs')
for marker in ['PHASE 7.18 DETAILED MULTI-NODE COUPLING TESTS PASS','if(p!=33)','0.03','limiting equivalence','three-node']:
    req(marker.lower() in p718.lower(),f'phase718-native:{marker}')
gh718=text('tests/IVANCALC.Eaw.Grasshopper.Phase718.DetailedAdaptive.Tests/Program.cs')
req('expected 6 checks' in gh718 and 'PHASE 7.18 DETAILED ADAPTIVE TESTS PASS' in gh718,'phase718-gh-tests')

# Release hygiene.
for p in ROOT.rglob('*'):
    rel=p.relative_to(ROOT)
    if p.is_dir() and p.name in {'bin','obj','__pycache__','.pytest_cache'}: issues.append(f'generated-dir:{rel}')
    if p.is_file() and p.suffix.lower() in {'.dll','.pdb','.exe','.pyc'}: issues.append(f'compiled-file:{rel}')
    if p.is_file() and p.suffix.lower() in {'.pdf','.docx'}: issues.append(f'licensed-document:{rel}')
if issues:
    print(f'FAIL phase7.18 source static gate: {len(issues)} issue(s)')
    for x in issues[:250]: print(' -',x)
    raise SystemExit(1)
print('PASS phase7.18 source static gate')
print('release='+RELEASE)
print('Part3 detailed property convergence tolerance=0.03')
print('strict monolithic source oracle=70 concrete GH components')
print(f'A1 Annex C=8 C.1 patterns / 161 combined C.2-C.8 state rows = 322 control rows')
print(f'AT2025 files={n} tree_sha256={h}')
print('monthly_kernel_sha256='+sha(monthly))
