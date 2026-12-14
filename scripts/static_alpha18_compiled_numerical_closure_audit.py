#!/usr/bin/env python3
from pathlib import Path
import json, sys, re
ROOT=Path(__file__).resolve().parents[1]
checks=[]
def ck(name,ok,detail=''):
    checks.append((name,bool(ok),detail)); print(('PASS' if ok else 'FAIL')+' | '+name+((' | '+str(detail)) if detail else ''))
def txt(rel): return (ROOT/rel).read_text(encoding='utf-8',errors='ignore')
def load(rel): return json.loads(txt(rel))

prog=txt('tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs')
csproj=txt('tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/IVANCALC.Eaw.H5057H5058.Validation.Tests.csproj')
h57=load('validation/H5057_2_2025/h5057-2-alpha12-targets.json')
h58=load('validation/H5058_2_2025/h5058-2-alpha12-targets.json')
a57=load('validation/H5057_2_2025/h5057-2-alpha18-acceptance.json')
a58=load('validation/H5058_2_2025/h5058-2-alpha18-acceptance.json')

ck('compiled harness env gate','H5057_H5058_NUMERICAL_CLOSURE' in prog)
ck('compiled harness runs H5057 closure','RunH5057NumericalClosure' in prog)
ck('compiled harness runs H5058 closure','RunH5058NumericalClosure' in prog)
ck('compiled harness uses production orchestrator','new At2025EawCalculationOrchestrator().Calculate(request)' in prog)
ck('serialization project reference','IVANCALC.Eaw.Serialization' in csproj)
ck('B8110 NWG V1 fixture is production input','B8110_6_2_NWG_V1/heating-1.json' in prog)
ck('validation n50 override 0.60','AirChangeRateAt50PascalPerHour = 0.60' in prog)
ck('target tolerance 0.011','max <= 0.011' in prog)
ck('H5057 input identity gate','H 5057-2 numerical closure requires all four exact input identities' in prog)
ck('H5058 input identity gate','H 5058-2 numerical closure requires all four exact input identities' in prog)

ck('H5057 corpus validation-only',h57.get('validationOnly') is True)
ck('H5057 four variants',len(h57.get('variants',[]))==4)
ck('H5057 eight target climates',sum(1 for v in h57['variants'] for k in ('reference','site') if v['targets'].get(k) is not None)==8)
ck('H5057 all input identities closed',all(v.get('inputIdentityClosed') is True for v in h57['variants']))
ck('H5058 corpus validation-only',h58.get('validationOnly') is True)
ck('H5058 four variants',len(h58.get('variants',[]))==4)
ck('H5058 eight final target climates',sum(1 for v in h58['variants'] for k in ('reference','site') if v['finalTargets'].get(k) is not None)==8)
ck('H5058 all input identities closed',all(v.get('inputIdentityClosed') is True for v in h58['variants']))

for token in ['QhStar','Qc','QLFh','QLFc','QHrlt','QCrlt','QStrlt']:
    ck('H5057 compares '+token,('['+f'"{token}"'+']') in prog)
for token in ['QKKM','QRejection','QStaticPump','QRltPump','QRoomFan','QLFc','QKEB']:
    ck('H5058 compares '+token,('['+f'"{token}"'+']') in prog)

# Exact validation-system identities are materialized, not inferred from target output vectors.
for token in [
    'H5057SystemKind.AirRenewal','H5057SystemKind.ConstantVolumeProcess','H5057SystemKind.VariableVolumeProcess',
    'HeatRecoveryFraction: 0.50','HeatRecoveryFraction: 0.67','HeatRecoveryFraction: 0.73','MoistureRecoveryFraction: 0.50','MaximumVolumeFlowCubicMetresPerHour: 40000.0',
    'H5058RoomUnitKind.MultiSplit','H5058PartLoadControlKind.OnOffSingleZoneD',
    'H5058Refrigerant.R717','H5058CompressorKind.Screw','H5058PartLoadControlKind.ScrewSlideSingleStageV',
    'H5058Refrigerant.R407C','H5058CompressorKind.PistonScroll','H5058PartLoadControlKind.PistonScrollMultistageII',
    'H5058PartLoadControlKind.LibrAbsorptionVII','H5058CoolingSystemKind.AbsorptionActivatedSlab']:
    ck('materializer '+token,token in prog)

src='\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in (ROOT/'src').rglob('*.cs'))
for marker in ['h5057-2-alpha12-targets','h5058-2-alpha12-targets','91607.25','31147.77','41527.05','107886.20']:
    ck('validation oracle absent from production '+marker,marker.lower() not in src.lower())

# Acceptance is intentionally not promotable before a real compiled run.
ck('H5057 acceptance compiled harness implemented',a57.get('compiledHarnessImplemented') is True)
r57=ROOT/'validation/H5057_2_2025/h5057-2-alpha18-production-results.json'
r58=ROOT/'validation/H5058_2_2025/h5058-2-alpha18-production-results.json'
def acceptance_consistent(a,key,r):
    if a.get(key) is True:
        if not r.is_file(): return False
        d=json.loads(r.read_text(encoding='utf-8')); return d.get('allVariantsPassed') is True and d.get('passedVariants')==4 and a.get('numericallyAccepted')==4 and a.get('compiledProductionExecutions')==8
    return a.get('compiledProductionExecutions')==0 and a.get('numericallyAccepted')==0 and a.get(key) is False
ck('H5057 acceptance evidence-consistent',acceptance_consistent(a57,'H5057_2NumericallyAccepted',r57))
ck('H5058 acceptance compiled harness implemented',a58.get('compiledHarnessImplemented') is True)
ck('H5058 acceptance evidence-consistent',acceptance_consistent(a58,'H5058_2NumericallyAccepted',r58))

# Known source-readiness blockers are visible instead of hidden by validation targets.
h56full=txt('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs')
h57calc=txt('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057RltCalculator.cs')
h58calc=txt('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058CoolingCalculator.cs')
ck('alpha18 H5056 typed vectors passed directly','twEmit, twDist, twStore, new MonthlyValues<EnergyKWh>(genTw)' in h56full and 'hEmit, hDist, hStore, new MonthlyValues<EnergyKWh>(genH)' in h56full)
for bad in ['new MonthlyValues<EnergyKWh>(twEmit)','new MonthlyValues<EnergyKWh>(twDist)','new MonthlyValues<EnergyKWh>(twStore)','new MonthlyValues<EnergyKWh>(hEmit)','new MonthlyValues<EnergyKWh>(hDist)','new MonthlyValues<EnergyKWh>(hStore)']:
    ck('alpha18 H5056 no redundant wrapper '+bad,bad not in h56full)
ck('alpha18 H5057 nullable definition guard','else if (d is not null && processRows is { Count: 12 } rows)' in h57calc)
ck('H5057 free heat+moisture state currently fail-visible','Unsupported free heat+moisture-recovery states remain fail-visible' in h57calc)
ck('H5058 part-load contract explicitly references histogram','PartLoadHistogram' in h58calc)


# alpha.18 orchestration compiler-repair assertions
mat=txt('src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs')
orch=txt('src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs')
for ns in ['IVANCALC.Eaw.Core.Calculation.HeatLosses','IVANCALC.Eaw.Core.Calculation.ThermalStorage','IVANCALC.Eaw.Core.Calculation.TotalGains']:
    ck('alpha18 materializer using '+ns,('using '+ns+';') in mat)
for typ in ['TransmissionConductanceResult','VentilationConductanceResult','MonthlyHeatLossResult','InternalHeatGainResult','SolarHeatGainResult','TotalHeatGainResult','ThermalStorageResult','MonthlyDemandResult']:
    ck('alpha18 explicit Require '+typ,('Require<'+typ+'>(') in mat)
ck('alpha18 Require no dynamic-pattern &&','calculation.Result is T result &&' not in mat)
ck('alpha18 Require typed rawResult','object? rawResult = calculation.Result;' in mat and 'var result = rawResult as T;' in mat)
ck('alpha18 orchestrator primitives using','using IVANCALC.Eaw.Core.Primitives;' in orch)

# alpha.18 Grasshopper compiler-repair assertions
win=txt('src/IVANCALC.Eaw.Grasshopper/Components/EawWindowComponent.cs')
vent=txt('src/IVANCALC.Eaw.Grasshopper/Components/EawVentilationComponent.cs')
ck('alpha18 window ElementId primitives using','using IVANCALC.Eaw.Core.Primitives;' in win)
ck('alpha18 window ElementId creation preserved','new ElementId("WINDOW-"' in win)
ck('alpha18 residential HR switch explicitly typed','(double EtaT, double? EtaX) resolved = type switch' in vent)
ck('alpha18 residential HR assigns etaT after switch','etaT = resolved.EtaT;' in vent)
ck('alpha18 residential HR assigns etaX after switch','etaX = resolved.EtaX;' in vent)
ck('alpha18 residential HR no deconstruction switch','(etaT, etaX) = type switch' not in vent)

runner=txt('scripts/RUN_STAGE6_H5057_H5058_ALPHA18_COMPILED_NUMERICAL_CLOSURE.bat')
for token in ['where dotnet','dotnet --info',r'call scripts\BUILD_GHA.bat','set H5057_H5058_NUMERICAL_CLOSURE=1','IVANCALC.Eaw.H5057H5058.Validation.Tests','IVANCALC.Eaw.H5056.Validation.Tests','IVANCALC.Eaw.H5050.Validation.Tests','static_alpha18_compiled_numerical_closure_audit.py','static_alpha18_release_audit.py','promote_alpha18_compiled_acceptance.py']:
    ck('runner contains '+token,token.lower() in runner.lower())

compdir=ROOT/'src/IVANCALC.Eaw.Grasshopper/Components'
ck('public GH component source count unchanged 16',len(list(compdir.glob('*.cs')))==16,len(list(compdir.glob('*.cs'))))

failed=[x for x in checks if not x[1]]
print(f'\nchecks={len(checks)} failed={len(failed)}')
print('RESULT:',1 if failed else 0)
sys.exit(1 if failed else 0)
