#!/usr/bin/env python3
from pathlib import Path
import csv, hashlib, json, re
ROOT=Path(__file__).resolve().parents[1]
RELEASE='0.7.17-alpha.1-phase7.17-iso52016-part3-production-completeness-a1'
issues=[]
def req(ok,msg):
    if not ok: issues.append(msg)
def text(rel):
    p=ROOT/rel;req(p.is_file(),f'missing:{rel}');return p.read_text(encoding='utf-8') if p.is_file() else ''
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def tree_hash(d):
    fs=[p for p in d.rglob('*') if p.is_file() and not any(x in {'bin','obj','__pycache__','.pytest_cache'} for x in p.relative_to(d).parts)]
    h=hashlib.sha256()
    for p in sorted(fs,key=lambda x:x.relative_to(d).as_posix()):h.update(p.relative_to(d).as_posix().encode()+b'\0'+sha(p).encode()+b'\n')
    return len(fs),h.hexdigest()
props=text('Directory.Build.props');gh=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
req('<VersionPrefix>0.7.17</VersionPrefix>' in props,'version-prefix')
req('<VersionSuffix>alpha.1-phase7.17-iso52016-part3-production-completeness-a1</VersionSuffix>' in props,'version-suffix')
req('<Version>0.7.17-alpha.1</Version>' in gh,'gh-version');req(RELEASE in gh,'gh-release')
# Frozen AT2025/monthly ownership.
n,h=tree_hash(ROOT/'src/IVANCALC.Eaw.Normative.At2025');req(n==130,f'at-files:{n}');req(h=='774ee722acdb5853b0ddc1feeca9e509ac702d3f58e62d8d741a58a0e705c8fa',f'at-hash:{h}')
monthly=ROOT/'src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016MonthlyBalanceKernel.cs';req(sha(monthly)=='0b98f96843bf2ad5a15841e26b71f549c38e19cbf9018bd6ad6c30441859a231','monthly-hash')
# A1 evidence and production data.
amend=ROOT/'src/EPB/Standards/ISO/ISO_52016_3/amendments/A1_2025'
reg=json.loads((amend/'AMENDMENT_REGISTER.json').read_text(encoding='utf-8'));req(reg['source_sha256']=='06c6b064985eef0a10eea76ed74baef967ebdf08b45fac7d1f078fbffa232d28','a1-source-hash')
with (amend/'annex_c1_patterns.csv').open(newline='',encoding='utf-8') as f:c1=list(csv.DictReader(f))
with (amend/'annex_c2_c8_state_positions.csv').open(newline='',encoding='utf-8') as f:c28=list(csv.DictReader(f))
req(len(c1)==8,f'a1-c1:{len(c1)}');req(len(c28)==161,f'a1-c2-c8-combined-state-rows:{len(c28)}');req(len({r['table'] for r in c28})==7,'a1-seven-state-tables');
for t in range(2,9):req(sum(r['table']==f'Table C.{t}' for r in c28)==23,f'a1-c{t}-23-states')
native=text('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3AnnexCData.cs')
for marker in ['AnnexC2ToC8StatePositions','new List<Iso52016Part3AnnexCStatePosition>(322)','XxYy-AUT-OFFHECO','"Table C.8"','"internal_venetian_manual"'] : req(marker in native,f'a1-native:{marker}')
std=text('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3Standard.cs')
for marker in ['Amendment1Applied=true','AnnexC1PatternCount=8','AnnexC2ToC8StateRowCount=322','Tables7To18TypedMaterializersComplete=true','AutomaticControlSignalsComplete=true','NativePerformanceKpisComplete=true','NativeClause7QualityControlSupportComplete=true','DetailedMultiNodeZoneCouplingComplete=false','AvfAirflowPressureBuoyancyCavitySolverComplete=false','AutomaticProductDataToStateCatalogComplete=false']:
    req(marker in std,f'coverage:{marker}')
mat=text('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3InputMaterialization.cs')
for table in range(7,19):req(f'Table {table}' in mat or f'Table{table}' in mat or f'Table{table}' in mat.replace(' ',''),f'typed-table-{table}')
req('slat position' in mat,'a1-slat-position');req('incident on the adaptive building envelope element' in mat,'a1-incident-wording')
logic=text('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3ControlLogic.cs');adapt=text('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3AdaptiveIntegration.cs')
req('"LN","LL","LX"' in logic,'a1-ln-ll');req('"DN"' not in logic,'legacy-dn-not-production-control')
req('previous time interval' in adapt and '_previousOperativeTemperatureCelsius' in adapt,'a1-tint-previous-interval')
req('Iso52016Part3AutomaticControlSignalMaterializer' in logic,'automatic-control-signal-materializer')
req(adapt.count('Iso52016HourlySolver.Calculate(')==1,'one-part1-solver-call')
perf=text('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3Performance.cs');qc=text('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3QualityControl.cs')
for marker in ['HeatingAbsoluteKilowattHoursPerSquareMetreYear','LowTemperatureAbsoluteKelvinHours','MeanThermalTransmittanceWattsPerSquareMetreKelvin','not product information']:req(marker in perf,f'kpi:{marker}')
for marker in ['EvaluateFixedExtremeStates','AnalyzeRepresentativeShortSeries','NormativeRecommendation','EngineeringDiagnostic']:req(marker in qc,f'qc:{marker}')
# No GH public surface expansion: exact 69 remains.
mono=text('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs');req('const int expectedComponentCount = 57 + 12;' in mono,'component-count-69')
for name in ['AdaptiveEnvelopeStatesComponent','AdaptiveEnvelopeControlComponent','AdaptiveControlSettingsComponent']:req(name in mono,f'component:{name}')
# Test/source surface.
p3=text('tests/IVANCALC.Epb.Iso52016Part3.Tests/Program.cs');req('PHASE 7.17 A1 PRODUCTION COMPLETENESS' in p3,'phase717-native-test-banner');req('got {p}' in p3,'native-test-count-guard')
# Release hygiene. Licensed standards are evidence inputs only and compiled output is not source content.
for p in ROOT.rglob('*'):
    rel=p.relative_to(ROOT)
    if p.is_dir() and p.name in {'bin','obj','__pycache__','.pytest_cache'}:issues.append(f'generated-dir:{rel}')
    if p.is_file() and p.suffix.lower() in {'.dll','.pdb','.exe','.pyc'}:issues.append(f'compiled-file:{rel}')
    if p.is_file() and p.suffix.lower() in {'.pdf','.docx'}:issues.append(f'licensed-document:{rel}')
if issues:
    print(f'FAIL phase7.17 source static gate: {len(issues)} issue(s)')
    for x in issues[:200]:print(' -',x)
    raise SystemExit(1)
print('PASS phase7.17 source static gate')
print('release='+RELEASE);print(f'A1 Annex C=8 C.1 patterns / 161 combined C.2-C.8 state rows = 322 control rows')
print(f'AT2025 files={n} tree_sha256={h}');print('monthly_kernel_sha256='+sha(monthly))
