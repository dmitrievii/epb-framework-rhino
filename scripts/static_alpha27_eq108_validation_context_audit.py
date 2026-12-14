from pathlib import Path
import json, sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(n,c): checks.append((n,bool(c)))
props=(R/'Directory.Build.props').read_text(encoding='utf-8')
gh=(R/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
contracts=(R/'src/IVANCALC.Eaw.Core/Calculation/Indicators/EnergyIndicatorContracts.cs').read_text(encoding='utf-8')
extcalc=(R/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Indicators/B8110ExternalCoolingDemandCalculator.cs').read_text(encoding='utf-8')
orch=(R/'src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs').read_text(encoding='utf-8')
tests=(R/'tests/IVANCALC.Eaw.B8110.EnergyIndicators.Tests/Program.cs').read_text(encoding='utf-8')
harness=(R/'tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs').read_text(encoding='utf-8')
ps=(R/'scripts/RUN_STAGE6_H5057_H5058_ALPHA27_COMPILED_NUMERICAL_CLOSURE.ps1').read_text(encoding='utf-8-sig')
ck('version suffix alpha27','<VersionSuffix>alpha.27</VersionSuffix>' in props)
ck('GHA package version alpha27','<Version>0.6.0-alpha.27</Version>' in gh)
ck('GHA file version 26','<FileVersion>0.6.0.27</FileVersion>' in gh)
ck('GHA distribution name alpha27','IVANCALC.Eaw-0.6.0-alpha.27-rhino8-net8.gha' in gh)
ck('external cooling option has H5057 validation context flag','AllowNonResidentialMechanicalAirflowToBeResolvedByH5057 = false' in contracts)
ck('default remains strict false','ExternalCoolingDemandCalculationOptions Default' in contracts and 'ExternalCoolingScenarioDefinition.Normative);' in contracts)
ck('derived Eq108 project uses propagated validation option','scenarioValidationOptions' in extcalc and 'AllowNonResidentialMechanicalAirflowToBeResolvedByH5057: true' in extcalc)
ck('strict Eq108 path retained','EawProjectValidationOptions.Strict' in extcalc)
ck('orchestrator passes already-proven complete coverage flag','AllowNonResidentialMechanicalAirflowToBeResolvedByH5057: h5057ResolvesEveryMissingNonResidentialMechanicalAirflow' in orch)
ck('main project still proves complete H5057 coverage','unresolvedNonResidentialMechanicalDefinitions.All(x => rltVentilationIds.Contains(x.Id))' in orch)
ck('Eq108 regression test present','Equation 108 preserves explicit H5057-resolved airflow validation context' in tests)
ck('Eq108 regression checks EAW-VENT-007 absent','EAW-VENT-007' in tests and 'lost the upstream H 5057 airflow-resolution validation context' in tests)
ck('energy indicator test count 17','B 8110 ENERGY INDICATOR TESTS PASS: 17 cases' in tests)
ck('harness prints numerical max-delta detail','NUMERICAL_DELTA |' in harness and 'maxMonth' in harness and 'maxActual' in harness and 'maxExpected' in harness)
ck('harness alpha27 H5057 result','h5057-2-alpha27-production-results.json' in harness)
ck('harness alpha27 H5058 result','h5058-2-alpha27-production-results.json' in harness)
ck('harness release alpha27','release = "v0.6.0-alpha.27"' in harness)
ck('runner transcript alpha27','alpha27-compiled-numerical-closure-run.log' in ps)
ck('runner result paths alpha27','h5057-2-alpha27-production-results.json' in ps and 'h5058-2-alpha27-production-results.json' in ps)
ck('runner acceptance paths alpha27','h5057-2-alpha27-acceptance.json' in ps and 'h5058-2-alpha27-acceptance.json' in ps)
ck('runner uses alpha27 focused audit','static_alpha27_eq108_validation_context_audit.py' in ps)
for name in ['RUN_H5057_H5058_NUMERICAL_CLOSURE.cmd','RUN_H5057_H5058_NUMERICAL_CLOSURE.bat','RUN_H5057_H5058_NUMERICAL_CLOSURE.ps1']:
    p=R/name; ck(name+' exists',p.exists())
    if p.exists():
        t=p.read_text(encoding='utf-8',errors='ignore')
        ck(name+' calls alpha27 stage','RUN_STAGE6_H5057_H5058_ALPHA27_COMPILED_NUMERICAL_CLOSURE.ps1' in t)
for std,prefix,key in [('H5057_2_2025','h5057-2','H5057_2NumericallyAccepted'),('H5058_2_2025','h5058-2','H5058_2NumericallyAccepted')]:
    p=R/'validation'/std/f'{prefix}-alpha27-acceptance.json'
    ck(prefix+' alpha27 acceptance exists',p.exists())
    if p.exists():
        d=json.loads(p.read_text(encoding='utf-8-sig'))
        ck(prefix+' alpha27 fail closed',d.get('compiledProductionExecutions')==0 and d.get('numericallyAccepted')==0 and d.get(key) is False)
        ck(prefix+' alpha27 release',d.get('release')=='v0.6.0-alpha.27')
src='\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in (R/'src').rglob('*.cs'))
ck('no H5057 oracle filename in production source','h5057-2-alpha12-targets.json' not in src)
ck('no H5058 oracle filename in production source','h5058-2-alpha12-targets.json' not in src)
failed=[n for n,c in checks if not c]
for n,c in checks: print(('PASS | ' if c else 'FAIL | ')+n)
print(f'checks={len(checks)} failed={len(failed)}')
if failed: print('FAILED:', ' || '.join(failed))
sys.exit(1 if failed else 0)
