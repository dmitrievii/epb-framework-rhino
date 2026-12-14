#!/usr/bin/env python3
from pathlib import Path
import json, sys

ROOT=Path(__file__).resolve().parents[1]
checks=[]
def ck(name, ok, detail=''):
    checks.append((name,bool(ok),detail))
    print(('PASS' if ok else 'FAIL')+' | '+name+((' | '+str(detail)) if detail else ''))
def text(rel): return (ROOT/rel).read_text(encoding='utf-8',errors='ignore')

props=text('Directory.Build.props')
gh=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
build=text('build.bat')
runner=text('scripts/RUN_STAGE6_H5057_H5058_ALPHA11_SOURCE_CLOSURE.bat')
for name,rel in [('README','README.md'),('STATUS','STATUS.md'),('RELEASE_NOTES','RELEASE_NOTES.md'),('GRASSHOPPER_QUICK_START','GRASSHOPPER_QUICK_START.md'),('STATUS_GHA','STATUS_GHA.md')]:
    ck(name+' alpha.11','alpha.11' in text(rel))
ck('VersionSuffix alpha.11','<VersionSuffix>alpha.11</VersionSuffix>' in props)
ck('GHA package version','<Version>0.6.0-alpha.11</Version>' in gh)
ck('expected GHA filename','IVANCALC.Eaw-0.6.0-alpha.11-rhino8-net8.gha' in gh)
ck('build launcher alpha.11','0.6.0-alpha.11' in build)
ck('stage6 alpha11 architecture exists',(ROOT/'ARCHITECTURE_STAGE6_H5057_H5058_ALPHA11.md').stat().st_size>1200)
ck('stage6 alpha11 runner exists',len(runner)>900)

required=[
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057MonthlyProcessCharacteristicCatalog.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057NormativeDefaults.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057Contracts.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057EquationKernel.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057RltCalculator.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057NormativeCoverage.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058PartLoadCatalog.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058NormativeDefaults.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058Contracts.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058EquationKernel.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058CoolingCalculator.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058NormativeCoverage.cs',
'validation/H5057_2_2025/h5057-2-alpha11-targets.json',
'validation/H5057_2_2025/h5057-2-alpha11-acceptance.json',
'validation/H5058_2_2025/h5058-2-alpha11-targets.json',
'validation/H5058_2_2025/h5058-2-alpha11-acceptance.json',
'tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs',
'scripts/static_h5057_h5058_alpha11_source_closure.py',
'artifacts/alpha11-dotnet-runtime-gate.txt',
]
for rel in required: ck('required file '+rel,(ROOT/rel).is_file())

h57=json.loads(text('validation/H5057_2_2025/h5057-2-alpha11-acceptance.json'))
h58=json.loads(text('validation/H5058_2_2025/h5058-2-alpha11-acceptance.json'))
t57=json.loads(text('validation/H5057_2_2025/h5057-2-alpha11-targets.json'))
t58=json.loads(text('validation/H5058_2_2025/h5058-2-alpha11-targets.json'))
ck('H5057 release alpha.11',h57.get('release')=='v0.6.0-alpha.11')
ck('H5057 Tables7-18 source closed',h57.get('tables7To18SourceClosed') is True and h57.get('tables7To18SourceValues')==5904)
ck('H5057 full source not falsely promoted',h57.get('fullSourceSurfaceClosed') is False)
ck('H5057 numerical acceptance not falsely promoted',h57.get('compiledProductionExecutions')==0 and h57.get('numericallyAccepted')==0 and h57.get('H5057_2NumericallyAccepted') is False)
ck('H5058 release alpha.11',h58.get('release')=='v0.6.0-alpha.11')
ck('H5058 §5.5 closed',h58.get('coolingPeriodSection55Closed') is True)
ck('H5058 14x10 part-load closed',h58.get('partLoadCurveCatalogClosed') is True and h58.get('partLoadCurveCount')==14 and h58.get('partLoadBinCount')==10)
ck('H5058 source surface closed',h58.get('fullSourceSurfaceClosed') is True)
ck('H5058 numerical acceptance not falsely promoted',h58.get('compiledProductionExecutions')==0 and h58.get('numericallyAccepted')==0 and h58.get('H5058_2NumericallyAccepted') is False)

def climate_count(doc):
    n=0
    for v in doc.get('variants',[]):
        bucket=v.get('targets') if isinstance(v.get('targets'),dict) else v.get('finalTargets')
        bucket=bucket if isinstance(bucket,dict) else {}
        for k in ('reference','site'):
            if bucket.get(k) is not None: n+=1
    return n
ck('H5057 target sets explicit 7/8',climate_count(t57)==7,climate_count(t57))
ck('H5058 final target sets explicit 4/8',climate_count(t58)==4,climate_count(t58))

cov57=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057NormativeCoverage.cs')
cov58=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058NormativeCoverage.cs')
ck('H5057 table matrix gate source-derived','SourceValueCount == 5904' in cov57)
ck('H5057 site degree-hour remains fail-closed','IsExactSiteDegreeHourRouteClosed => false' in cov57)
ck('H5057 numerical remains fail-closed','IsNumericallyAccepted => false' in cov57)
ck('H5058 cooling-period gate true','IsCoolingPeriod2025RouteClosed => true' in cov58)
ck('H5058 part-load matrix source-derived','H5058PartLoadCatalog.BinCount == 10' in cov58)
ck('H5058 numerical remains fail-closed','IsNumericallyAccepted => false' in cov58)

compdir=ROOT/'src/IVANCALC.Eaw.Grasshopper/Components'
cs=list(compdir.glob('*.cs'))
ck('public GH component source count remains 16',len(cs)==16,len(cs))
vent=text('src/IVANCALC.Eaw.Grasshopper/Components/EawVentilationComponent.cs')
heat=text('src/IVANCALC.Eaw.Grasshopper/Components/EawHeatingDhwComponent.cs')
ck('EAW Ventilation GUID preserved','2b6d8f48-c7b7-47e4-b48f-c1b2cf94d516' in vent.lower())
ck('EAW Heating & DHW GUID preserved','b2f2d1d5-7112-4c42-8ca8-8cd53c7bd313' in heat.lower())

ck('runner checks dotnet','where dotnet' in runner.lower())
ck('runner builds first','call build.bat' in runner.lower())
ck('runner executes H5057/H5058 compiled tests','IVANCALC.Eaw.H5057H5058.Validation.Tests' in runner)
ck('runner retains H5050 regression','IVANCALC.Eaw.H5050.Validation.Tests' in runner)
ck('runner retains H5056 regression','IVANCALC.Eaw.H5056.Validation.Tests' in runner)
ck('runner executes alpha11 source audit','static_h5057_h5058_alpha11_source_closure.py' in runner)
ck('runner executes source preflight','static_source_compile_preflight.py' in runner)
ck('runner executes release audit','static_alpha11_release_audit.py' in runner)

all_prod='\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in (ROOT/'src').rglob('*.cs'))
for marker in ['h5057-2-alpha11-targets','h5058-2-alpha11-targets','91607.25','25315.39']:
    ck('validation oracle absent from production '+marker,marker.lower() not in all_prod.lower())
# Explicit unsupported combined recovery is fail-visible, not an uncaught validation shortcut.
rlt=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057RltCalculator.cs')
ck('unsupported H5057 recovery returns unresolved','catch (ArgumentException)' in rlt and 'return null;' in rlt)

binobj=[p for p in ROOT.rglob('*') if p.is_dir() and p.name in {'bin','obj'}]
ck('no bin/obj payload directories',len(binobj)==0,len(binobj))

failed=[x for x in checks if not x[1]]
print(f'\nchecks={len(checks)} failed={len(failed)}')
print('RESULT:',1 if failed else 0)
sys.exit(1 if failed else 0)
