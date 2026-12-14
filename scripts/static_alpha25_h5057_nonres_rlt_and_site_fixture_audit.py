from pathlib import Path
import json, sys, hashlib
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(n,c): checks.append((n,bool(c)))
props=(R/'Directory.Build.props').read_text(encoding='utf-8')
gh=(R/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
opts=(R/'src/IVANCALC.Eaw.Core/Validation/EawProjectValidationOptions.cs').read_text(encoding='utf-8')
vrules=(R/'src/IVANCALC.Eaw.Core/Validation/AirAndVentilationValidationRules.cs').read_text(encoding='utf-8')
orch=(R/'src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs').read_text(encoding='utf-8')
prog=(R/'tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs').read_text(encoding='utf-8')
ps=(R/'scripts/RUN_STAGE6_H5057_H5058_ALPHA26_COMPILED_NUMERICAL_CLOSURE.ps1').read_text(encoding='utf-8-sig')

ck('alpha26 suffix','<VersionSuffix>alpha.26</VersionSuffix>' in props)
ck('alpha26 GHA version','<Version>0.6.0-alpha.26</Version>' in gh)
ck('alpha26 file version','<FileVersion>0.6.0.25</FileVersion>' in gh)
ck('alpha26 informational version','0.6.0-alpha.26+OIB-RL6-2025' in gh)
ck('alpha26 distribution GHA','IVANCALC.Eaw-0.6.0-alpha.26-rhino8-net8.gha' in gh)

ck('validation option exists','AllowNonResidentialMechanicalAirflowToBeResolvedByH5057 = false' in opts)
ck('strict default remains false','AllowNonResidentialMechanicalAirflowToBeResolvedByH5057 = false' in opts)
ck('EAW-VENT-007 keeps default strict path','EAW-VENT-007' in vrules and 'airflowMayBeResolvedByH5057' in vrules)
ck('relaxation limited to nonres','BuildingCategory.NonResidentialBuilding' in vrules)
ck('orchestrator opt-in requires complete RLT coverage','h5057ResolvesEveryMissingNonResidentialMechanicalAirflow' in orch and 'unresolvedNonResidentialMechanicalDefinitions.All(x => rltVentilationIds.Contains(x.Id))' in orch)
projecttests=(R/'tests/IVANCALC.Eaw.ProjectModel.Tests/Program.cs').read_text(encoding='utf-8')
ck('project-model regression keeps default strict and explicit relaxation','Non-residential missing mechanical airflow is strict by default and relaxable only by explicit H5057-resolution option' in projecttests and 'EAW-VENT-007' in projecttests)
ck('nonres B8110 still requires H5057 transfer','EAW-VNT-CALC-012' in (R/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Ventilation/B8110VentilationConductanceCalculator.cs').read_text(encoding='utf-8'))

ck('harness resolves production location by municipality','FindLocationsByName(p.Location.Municipality)' in prog)
ck('harness site route constrained to ZA','x.ClimateRegionCode == "ZA"' in prog)
ck('harness elevation-range guard','x.ElevationMinimumMetres' in prog and 'x.ElevationMaximumMetres' in prog)
ck('harness demands unique location','locations.Length != 1' in prog)
ck('harness writes resolved cadastral key','CadastralCommunityNumber = locations[0].CadastralCommunityNumber' in prog)
ck('harness does not hardcode Schladming cadastral number','67612' not in prog)
ck('harness no global exception throw before H5057 result','if (r.Exception is not null) throw r.Exception;' not in prog)
ck('harness H5057 requires both zone and monthly demand','if (z is null || md is null)' in prog)
ck('harness H5058 requires module result before downstream exception','if (z is null)' in prog)
ck('harness diagnostics include downstream exception text','upstreamException=' in prog)
ck('H5057 result alpha26','h5057-2-alpha26-production-results.json' in prog)
ck('H5058 result alpha26','h5058-2-alpha26-production-results.json' in prog)
ck('harness release alpha26','release = "v0.6.0-alpha.26"' in prog)

ck('runner alpha26 transcript','alpha26-compiled-numerical-closure-run.log' in ps)
ck('runner alpha26 result names','h5057-2-alpha26-production-results.json' in ps and 'h5058-2-alpha26-production-results.json' in ps)
ck('runner alpha26 acceptance names','h5057-2-alpha26-acceptance.json' in ps and 'h5058-2-alpha26-acceptance.json' in ps)
ck('runner alpha26 audit','static_alpha26_h5057_nonres_rlt_and_site_fixture_audit.py' in ps)
ck('runner alpha26 banner','ALPHA.26 COMPILED NUMERICAL CLOSURE PASS' in ps)

for std,prefix,key in [('H5057_2_2025','h5057-2','H5057_2NumericallyAccepted'),('H5058_2_2025','h5058-2','H5058_2NumericallyAccepted')]:
    p=R/'validation'/std/f'{prefix}-alpha26-acceptance.json'
    ck(prefix+' alpha26 acceptance exists',p.exists())
    if p.exists():
        d=json.loads(p.read_text(encoding='utf-8-sig'))
        ck(prefix+' alpha26 release',d.get('release')=='v0.6.0-alpha.26')
        ck(prefix+' alpha26 fail closed',d.get('compiledProductionExecutions')==0 and d.get('numericallyAccepted')==0 and d.get(key) is False)

for name in ['RUN_H5057_H5058_NUMERICAL_CLOSURE.cmd','RUN_H5057_H5058_NUMERICAL_CLOSURE.bat']:
    p=R/name
    ck(name+' exists',p.exists())
    if p.exists():
        t=p.read_text(encoding='utf-8',errors='ignore')
        ck(name+' calls alpha26 stage','RUN_STAGE6_H5057_H5058_ALPHA26_COMPILED_NUMERICAL_CLOSURE.ps1' in t)
        ck(name+' alpha26 transcript','alpha26-compiled-numerical-closure-run.log' in t)

fixture=R/'validation/B8110_6_2_2025/execution/projects/B8110_6_2_NWG_V1/heating-1.json'
if fixture.exists():
    d=json.loads(fixture.read_text(encoding='utf-8'))
    ck('fixture municipality Schladming',d['location']['municipality']=='Schladming')
    ck('fixture elevation 750',abs(d['location']['elevationMetres']-750.0)<1e-12)
    ck('fixture intentionally lacks cadastral key','cadastralCommunityNumber' not in d['location'])
else: ck('NWG fixture exists',False)
loc=R/'normative-data/AT-OIB6-2025/location-climate-index.json'
if loc.exists():
    d=json.loads(loc.read_text(encoding='utf-8'))
    rows=[x for x in d['records'] if x['name'].lower()=='schladming' and x['climateRegionCode']=='ZA' and x['elevationMinimumMetres']<=750<=x['elevationMaximumMetres']]
    ck('production climate dataset uniquely resolves Schladming ZA 750',len(rows)==1)
    ck('resolved source record NAT at minimum is -13.4',len(rows)==1 and abs(rows[0]['normalOutdoorTemperatureAtMinimumElevationCelsius']+13.4)<1e-12)

src_text='\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in (R/'src').rglob('*.cs'))
ck('no H5057 oracle target file in production source','h5057-2-alpha12-targets.json' not in src_text)
ck('no H5058 oracle target file in production source','h5058-2-alpha12-targets.json' not in src_text)
ck('no validation result file in production source','alpha26-production-results.json' not in src_text)

# Normative H5057/H5058 equation/source trees must be unchanged from alpha24.
base=R.parent/'a24'/'IVANCALC_Eaw_v0_6_0_alpha_24_lighting_compatibility_orchestration_fix'
def tree_hash(path):
    h=hashlib.sha256()
    for p in sorted(path.rglob('*.cs')):
        h.update(str(p.relative_to(path)).encode()); h.update(p.read_bytes())
    return h.hexdigest()
if base.exists():
    for rel in ['src/IVANCALC.Eaw.Normative.At2025/H5057_1','src/IVANCALC.Eaw.Normative.At2025/H5058_1']:
        ck(rel+' unchanged from alpha24',tree_hash(R/rel)==tree_hash(base/rel))
else: ck('alpha24 baseline available',False)

failed=[n for n,c in checks if not c]
for n,c in checks: print(('PASS | ' if c else 'FAIL | ')+n)
print(f'checks={len(checks)} failed={len(failed)}')
if failed: print('FAILED:', ' || '.join(failed))
sys.exit(1 if failed else 0)
