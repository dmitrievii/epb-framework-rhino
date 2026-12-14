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
runner=text('scripts/RUN_STAGE6_H5057_H5058_ALPHA10_NUMERICAL_CLOSURE.bat')
readme=text('README.md'); status=text('STATUS.md'); notes=text('RELEASE_NOTES.md')
quick=text('GRASSHOPPER_QUICK_START.md'); statusgh=text('STATUS_GHA.md')
arch=text('ARCHITECTURE_STAGE6_H5057_H5058_ALPHA10.md')

ck('VersionSuffix alpha.10','<VersionSuffix>alpha.10</VersionSuffix>' in props)
ck('GHA package version','<Version>0.6.0-alpha.10</Version>' in gh)
ck('expected GHA filename','IVANCALC.Eaw-0.6.0-alpha.10-rhino8-net8.gha' in gh)
ck('build launcher alpha.10','0.6.0-alpha.10' in build)
for name,txt in [('README',readme),('STATUS',status),('RELEASE_NOTES',notes),('GRASSHOPPER_QUICK_START',quick),('STATUS_GHA',statusgh)]:
    ck(name+' alpha.10','alpha.10' in txt)
ck('stage6 architecture exists',len(arch)>1500)
ck('stage6 runner exists',len(runner)>500)

required=[
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057NormativeDefaults.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057Contracts.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057EquationKernel.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057RltCalculator.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057NormativeCoverage.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058NormativeDefaults.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058Contracts.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058EquationKernel.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058CoolingCalculator.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058NormativeCoverage.cs',
'validation/H5057_2_2025/h5057-2-alpha10-targets.json',
'validation/H5057_2_2025/h5057-2-alpha10-acceptance.json',
'validation/H5058_2_2025/h5058-2-alpha10-targets.json',
'validation/H5058_2_2025/h5058-2-alpha10-acceptance.json',
'tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs',
'scripts/static_alpha10_h5057_h5058_normative_numeric_closure.py',
]
for rel in required: ck('required file '+rel,(ROOT/rel).is_file())

h57=json.loads(text('validation/H5057_2_2025/h5057-2-alpha10-acceptance.json'))
h58=json.loads(text('validation/H5058_2_2025/h5058-2-alpha10-acceptance.json'))
t57=json.loads(text('validation/H5057_2_2025/h5057-2-alpha10-targets.json'))
t58=json.loads(text('validation/H5058_2_2025/h5058-2-alpha10-targets.json'))
ck('H5057 release alpha.10',h57.get('release')=='v0.6.0-alpha.10')
ck('H5057 four identities closed',h57.get('validationVariantsRegistered')==4 and h57.get('inputIdentitiesClosed')==4)
ck('H5057 numerical acceptance not falsely promoted',h57.get('compiledProductionExecutions')==0 and h57.get('numericallyAccepted')==0 and h57.get('H5057_2NumericallyAccepted') is False)
ck('H5057 source closure not falsely promoted',h57.get('fullSourceSurfaceClosed') is False)
ck('H5058 release alpha.10',h58.get('release')=='v0.6.0-alpha.10')
ck('H5058 four identities closed',h58.get('validationVariantsRegistered')==4 and h58.get('inputIdentitiesClosed')==4)
ck('H5058 numerical acceptance not falsely promoted',h58.get('compiledProductionExecutions')==0 and h58.get('numericallyAccepted')==0 and h58.get('H5058_2NumericallyAccepted') is False)
ck('H5058 source closure not falsely promoted',h58.get('fullSourceSurfaceClosed') is False)

# Corpus completeness remains explicit and fail-closed rather than inferred.
def climate_count(doc):
    n=0
    for v in doc.get('variants',[]):
        bucket=v.get('targets') if isinstance(v.get('targets'),dict) else v.get('finalTargets')
        bucket=bucket if isinstance(bucket,dict) else {}
        for k in ('reference','site'):
            if bucket.get(k) is not None: n+=1
    return n
ck('H5057 current target sets are explicit 6/8',climate_count(t57)==6,climate_count(t57))
ck('H5058 current final target sets are explicit 4/8',climate_count(t58)==4,climate_count(t58))

cov57=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057NormativeCoverage.cs')
cov58=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058NormativeCoverage.cs')
ck('H5057 Tables7-18 fail closed','AreTables7To18MonthlyCharacteristicsClosed => false' in cov57)
ck('H5057 site degree-hour fail closed','IsExactSiteDegreeHourRouteClosed => false' in cov57)
ck('H5057 numerical fail closed','IsNumericallyAccepted => false' in cov57)
ck('H5058 cooling-period fail closed','IsCoolingPeriod2025RouteClosed => false' in cov58)
ck('H5058 part-load matrix fail closed','IsFullPartLoadMatrixClosed => false' in cov58)
ck('H5058 numerical fail closed','IsNumericallyAccepted => false' in cov58)

compdir=ROOT/'src/IVANCALC.Eaw.Grasshopper/Components'
cs=list(compdir.glob('*.cs'))
ck('public GH component source count remains 16',len(cs)==16,len(cs))
vent=text('src/IVANCALC.Eaw.Grasshopper/Components/EawVentilationComponent.cs')
heat=text('src/IVANCALC.Eaw.Grasshopper/Components/EawHeatingDhwComponent.cs')
ck('EAW Ventilation GUID preserved','2b6d8f48-c7b7-47e4-b48f-c1b2cf94d516' in vent.lower())
ck('EAW Heating & DHW GUID preserved','b2f2d1d5-7112-4c42-8ca8-8cd53c7bd313' in heat.lower())

ck('runner builds first','call build.bat' in runner.lower() or 'call "%ROOT%build.bat"' in runner)
ck('runner executes H5057/H5058 compiled tests','IVANCALC.Eaw.H5057H5058.Validation.Tests' in runner)
ck('runner retains H5050 regression','IVANCALC.Eaw.H5050.Validation.Tests' in runner)
ck('runner retains H5056 regression','IVANCALC.Eaw.H5056.Validation.Tests' in runner)
ck('runner executes alpha10 static audit','static_alpha10_h5057_h5058_normative_numeric_closure.py' in runner)
ck('runner executes source preflight','static_source_compile_preflight.py' in runner)

all_prod='\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in (ROOT/'src').rglob('*.cs'))
for marker in ['91607.25','36271.47','25315.39','12890.95','h5057-2-alpha10-targets','h5058-2-alpha10-targets']:
    ck('validation oracle absent from production '+marker,marker.lower() not in all_prod.lower())

binobj=[p for p in ROOT.rglob('*') if p.is_dir() and p.name in {'bin','obj'}]
ck('no bin/obj payload directories',len(binobj)==0,len(binobj))

failed=[x for x in checks if not x[1]]
print(f'\nchecks={len(checks)} failed={len(failed)}')
print('RESULT:',1 if failed else 0)
sys.exit(1 if failed else 0)
