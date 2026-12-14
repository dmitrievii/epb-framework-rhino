from pathlib import Path
import hashlib
ROOT=Path(__file__).resolve().parents[1]
stagec=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/At2025AuthoringRuntime.cs').read_text(encoding='utf-8')
stageh=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/National/HourlyAtMonthlyBridgeRuntime.cs').read_text(encoding='utf-8')
phase43=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs').read_text(encoding='utf-8')
phase44=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs').read_text(encoding='utf-8')
stageh_test=(ROOT/'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageH.Tests/Program.cs').read_text(encoding='utf-8')
focused=(ROOT/'tests/IVANCALC.Eaw.Grasshopper.Phase722.Hotfix25Repair6.NoHeating.Tests/Program.cs').read_text(encoding='utf-8')
build=(ROOT/'scripts/BUILD_GHA.bat').read_bytes()
engine=(ROOT/'src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs').read_bytes()
register=(ROOT/'specification/diagnostic_code_register.csv').read_text(encoding='utf-8')
checks=[]
def check(name,ok):
    checks.append((name,bool(ok))); print(('PASS' if ok else 'FAIL')+' '+name)
check('known-good BUILD_GHA retained',hashlib.sha256(build).hexdigest()=='597ac2e36e65b46ff55ee30ae8e0b7bb05fdf872291dd66306f29d5a9663c3bb')
check('StageC AT zone heating criterion independent from installed system','IsHeated: true' in stagec and 'EAW-STAGEC-AT-HEATING-110' in stagec)
check('StageC no longer maps HeatingSystemInstalled into EawUseZone IsHeated','system.HeatingSystemInstalled,\n                system.CoolingSystemInstalled' not in stagec)
check('StageH monthly bridge allows no installed H/C service','completely unconditioned analytical zone' not in stageh)
check('StageH retains useful heating need','IsHeated: true' in stageh and 'IsCooled: system.CoolingSystemInstalled' in stageh)
check('Phase43 recognizes explicit NOT_INSTALLED', 'ExplicitlyNotInstalled(EawBuildingSystems systems' in phase43 and 'EAW-GH-SYS-436' in phase43)
check('Phase43 preserves missing-H5056 error for accidental gaps','EAW-GH-SYS-431' in phase43)
check('Phase44 recognizes explicit NOT_INSTALLED', 'ExplicitlyNotInstalled(EawBuildingSystems? systems' in phase44 and 'EAW-GH-CALC-006' in phase44)
check('Phase44 preserves missing-H5056 error for accidental gaps','EAW-GH-CALC-003' in phase44)
check('diagnostic register updated',all(x in register for x in ['EAW-GH-SYS-436','EAW-GH-CALC-006','EAW-STAGEC-AT-HEATING-110']))
check('StageH regression covers Zone Manager Assignment Plan no-heating path','Heating NOT_INSTALLED resolves without fabricating H5056' in stageh_test and 'Calculate completes with useful heating need and no installed heating system' in stageh_test)
check('focused no-heating runtime test retained','HOTFIX25 REPAIR6 NO-HEATING TEST PASS' in focused and 'Zone does not trigger EAW-ZONE-008' in focused)
check('BuildingCreator unchanged',hashlib.sha256(engine).hexdigest()=='b61730da72b85e6457b1fe9ef607de086a7abf60482aeac8312afbf4014539ab')
failed=[n for n,ok in checks if not ok]
if failed: raise SystemExit('HOTFIX25 REPAIR6 STATIC GATE FAIL: '+', '.join(failed))
print(f'HOTFIX25 REPAIR6 NO-HEATING CALCULATE STATIC GATE PASS: {len(checks)}/{len(checks)}')
