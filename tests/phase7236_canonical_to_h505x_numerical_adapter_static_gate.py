from pathlib import Path
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(name,cond):
    checks.append((name,bool(cond)))
contracts=(R/'src/IVANCALC.Eaw.Grasshopper/Goo/CanonicalH505xNumericalAdapterContracts.cs').read_text()
runtime=(R/'src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/CanonicalH505xNumericalAdapterRuntime.cs').read_text()
plan=(R/'src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs').read_text()
stage=(R/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs').read_text()
for token in ['HeatingDhwDefinitions','RltDefinitions','CoolingDefinitions','Capabilities','IsCalculationReady']:
    ck('contract '+token,token in contracts)
for token in ['CanonicalModel.Emissions','CanonicalModel.Circuits','CanonicalModel.GeneratorUnits','CanonicalBindings','numerical payload withheld','CoreDefinitions','CoreDefinition']:
    ck('runtime '+token,token in runtime)
ck('plan seam','CanonicalH505xNumericalAdapter' in plan)
ck('stage invokes adapter','StageGCanonicalH505xNumericalAdapterRuntime.Resolve' in stage)
ck('fail closed unsupported','EawCanonicalH505xCapabilityState.Unsupported' in runtime)
ck('fail closed incomplete','EawCanonicalH505xCapabilityState.Incomplete' in runtime)
ck('no preset inference','PresetManifest' not in runtime and 'TechnologyId' not in runtime)
for n,ok in checks: print(('PASS' if ok else 'FAIL'),n)
assert all(ok for _,ok in checks), [n for n,ok in checks if not ok]
print(f'{len(checks)}/{len(checks)} PASS')
