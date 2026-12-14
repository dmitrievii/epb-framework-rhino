from pathlib import Path
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(name,cond): checks.append((name,bool(cond)))
calc=(R/'src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/CanonicalH505xCalculateRuntime.cs').read_text()
model=(R/'src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs').read_text()
epb=(R/'src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs').read_text()
stageh=(R/'src/IVANCALC.Eaw.Grasshopper/Runtime/National/HourlyAtMonthlyBridgeRuntime.cs').read_text()
stagec=(R/'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs').read_text()
for t in ['ApplyToModel','AssertCalculatePayload','HeatingDhwDefinitions = adapter.HeatingDhwDefinitions','RltDefinitions = adapter.RltDefinitions','CoolingDefinitions = adapter.CoolingDefinitions','diverged from the canonical numerical adapter payload']:
    ck('calculate seam '+t,t in calc)
ck('model retains adapter','CanonicalH505xNumericalAdapter { get; init; }' in model)
ck('AT EPB assembly applies adapter','StageGCanonicalH505xCalculateRuntime.ApplyToModel' in epb)
ck('hourly EPB retains adapter','CanonicalH505xNumericalAdapter = canonicalH505xNumericalAdapter' in epb)
for t in ['source.CanonicalH505xNumericalAdapter','HeatingDhw = canonicalAdapter.HeatingDhwDefinitions','Rlt = canonicalAdapter.RltDefinitions','Cooling = canonicalAdapter.CoolingDefinitions','legacy Systems rematerialization cannot override them']:
    ck('StageH '+t,t in stageh)
ck('native monthly asserts payload','StageGCanonicalH505xCalculateRuntime.AssertCalculatePayload(model);' in stagec)
ck('ordinary hourly asserts payload',stagec.count('StageGCanonicalH505xCalculateRuntime.AssertCalculatePayload(model);')>=2)
ck('no preset fallback in closure','PresetManifest' not in calc and 'TechnologyId' not in calc)
for n,ok in checks: print(('PASS' if ok else 'FAIL'),n)
assert all(ok for _,ok in checks),[n for n,ok in checks if not ok]
print(f'{len(checks)}/{len(checks)} PASS')
