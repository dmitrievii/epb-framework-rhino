#!/usr/bin/env python3
from pathlib import Path
import json, re, sys

ROOT=Path(__file__).resolve().parents[1]
checks=[]
def ck(name, ok, detail=''):
    checks.append((name,bool(ok),detail))
    print(('PASS' if ok else 'FAIL')+' | '+name+((' | '+str(detail)) if detail else ''))

props=(ROOT/'Directory.Build.props').read_text(encoding='utf-8')
gh=(ROOT/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
build=(ROOT/'build.bat').read_text(encoding='utf-8')
runner=(ROOT/'scripts/RUN_STAGE5_H5057_H5058_ALPHA9_VALIDATION.bat').read_text(encoding='utf-8')
readme=(ROOT/'README.md').read_text(encoding='utf-8')
status=(ROOT/'STATUS.md').read_text(encoding='utf-8')
arch=(ROOT/'ARCHITECTURE_STAGE5_H5057_H5058_ALPHA9.md').read_text(encoding='utf-8')

ck('VersionSuffix alpha.9','<VersionSuffix>alpha.9</VersionSuffix>' in props)
ck('GHA package version','<Version>0.6.0-alpha.9</Version>' in gh)
ck('GHA file version','<FileVersion>0.6.0.9</FileVersion>' in gh)
ck('expected GHA filename','IVANCALC.Eaw-0.6.0-alpha.9-rhino8-net8.gha' in gh)
ck('build launcher alpha.9','0.6.0-alpha.9' in build)
ck('README alpha.9','v0.6.0-alpha.9' in readme)
ck('STATUS alpha.9','v0.6.0-alpha.9' in status)
ck('stage5 architecture exists',len(arch)>1000)

required=[
'src/IVANCALC.Eaw.Orchestration/National/H5050/H5050ScenarioMaterializer.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050OperationalElectricityCalculator.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057Contracts.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057EquationKernel.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057RltCalculator.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057NormativeCoverage.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058Contracts.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058EquationKernel.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058CoolingCalculator.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058NormativeCoverage.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056RltCoupling.cs',
'tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs',
'tests/IVANCALC.Eaw.H5050.Validation.Tests/Program.cs',
]
for rel in required: ck('required file '+rel,(ROOT/rel).is_file())

h57=json.loads((ROOT/'validation/H5057_2_2025/h5057-2-alpha9-acceptance.json').read_text(encoding='utf-8'))
h58=json.loads((ROOT/'validation/H5058_2_2025/h5058-2-alpha9-acceptance.json').read_text(encoding='utf-8'))
h50=json.loads((ROOT/'validation/H5050_2_2025/h5050-2-alpha9-acceptance.json').read_text(encoding='utf-8'))
ck('H5057 integration closed',h57.get('integrationSurfaceClosed') is True)
ck('H5057 full source not promoted',h57.get('fullSourceSurfaceClosed') is False)
ck('H5057 variants=4',h57.get('validationVariantsRegistered')==4)
ck('H5057 numerical not promoted',h57.get('numericallyAccepted')==0 and h57.get('H5057_2NumericallyAccepted') is False)
ck('H5058 integration closed',h58.get('integrationSurfaceClosed') is True)
ck('H5058 full source not promoted',h58.get('fullSourceSurfaceClosed') is False)
ck('H5058 variants=4',h58.get('validationVariantsRegistered')==4)
ck('H5058 numerical not promoted',h58.get('numericallyAccepted')==0 and h58.get('H5058_2NumericallyAccepted') is False)
sc=h50.get('scenarioClosure',{})
up=h50.get('upstreamIntegration',{})
nu=h50.get('numericalClosure',{})
ck('H5050 six scenario materializer',sc.get('sixScenarioMaterializerImplemented') is True and sc.get('scenarioKindsMaterialized')==6)
ck('H5050 nRef=0.4',abs(sc.get('referenceVentilationAirChangeRatePerHour',-1)-0.4)<1e-12)
ck('H5050 Fall2 mapping',sc.get('fall2MappedToReferenceVentilationNotAllowable') is True)
ck('allowable DHW iteration rule',sc.get('allowableHwbIterationExcludesRecoverableDhwGains') is True and sc.get('finalAllowableHebRestoresRecoverableDhwGains') is True)
ck('NWG BSB route closed',up.get('nwgBsbEquation4Closed') is True)
ck('H5057/H5058 upstream integrated',all(up.get(k) is True for k in ['h5057PrePostIntegrated','h5057CoolingFanTransferredToH5058','h5057HeatingFanTransferredToH5056','h5058FinalEnergyCarrierIntegrated']))
ck('H5057/H5058 full source gates false',up.get('h5057FullSourceSurfaceClosed') is False and up.get('h5058FullSourceSurfaceClosed') is False)
ck('H5050 variants=44',nu.get('validationVariantsRegistered')==44)
ck('H5050 numerical not promoted',nu.get('compiledProductionExecutions')==0 and nu.get('numericallyAccepted')==0 and h50.get('H5050_2NumericallyAccepted') is False)

compdir=ROOT/'src/IVANCALC.Eaw.Grasshopper/Components'
cs=list(compdir.glob('*.cs'))
ck('public component source count remains 16',len(cs)==16,len(cs))
names='\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in cs)
ck('no public H5057 component','H5057Component' not in names and 'H 5057 Component' not in names)
ck('no public H5058 component','H5058Component' not in names and 'H 5058 Component' not in names)
ck('no public H5050 component','H5050Component' not in names and 'H 5050 Component' not in names)

ck('runner executes new H5057/H5058 tests','IVANCALC.Eaw.H5057H5058.Validation.Tests' in runner)
ck('runner executes H5050 alpha9 tests','IVANCALC.Eaw.H5050.Validation.Tests' in runner)
ck('runner retains H5056 regression','IVANCALC.Eaw.H5056.Validation.Tests' in runner)
ck('runner executes alpha9 static audit','static_alpha9_h5057_h5058_upstream_closure.py' in runner)

all_prod='\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in (ROOT/'src').rglob('*.cs'))
ck('no invalid ResidentialBuilding enum in production','BuildingCategory.ResidentialBuilding' not in all_prod)
ck('no invalid ResidentialBuilding enum in tests','BuildingCategory.ResidentialBuilding' not in '\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in (ROOT/'tests').rglob('*.cs')))
ck('no H5057 validation target lookup in production','H5057_2_2025' not in all_prod and 'h5057-2-alpha9' not in all_prod.lower())
ck('no H5058 validation target lookup in production','H5058_2_2025' not in all_prod and 'h5058-2-alpha9' not in all_prod.lower())

binobj=[p for p in ROOT.rglob('*') if p.is_dir() and p.name in {'bin','obj'}]
ck('no bin/obj payload directories',len(binobj)==0,len(binobj))

bad=[]
for p in [ROOT/'README.md',ROOT/'STATUS.md',ROOT/'RELEASE_NOTES.md',ROOT/'GRASSHOPPER_QUICK_START.md',ROOT/'STATUS_GHA.md']:
    t=p.read_text(encoding='utf-8')
    if '0.6.0-alpha.7' in t: bad.append(p.name)
ck('active release docs contain no alpha.7 version',not bad,','.join(bad))

failed=[x for x in checks if not x[1]]
print(f'\nchecks={len(checks)} failed={len(failed)}')
print('RESULT:', 1 if failed else 0)
sys.exit(1 if failed else 0)
