#!/usr/bin/env python3
"""Source-exact static R7G R3 gate; DOES NOT compile or run native C#."""
from pathlib import Path
import hashlib,json,sys
root=Path(__file__).resolve().parents[1]
sha=lambda x:hashlib.sha256(x).hexdigest()
read=lambda p:(root/p).read_text(encoding='utf-8-sig')
lock=json.loads(read('specification/phase7_23/wp23_r7g_r3_unified_hvac_source_lock.json'))
parent=json.loads(read('specification/phase7_23/wp23_r7g_r2_hf3_monthly_compile_source_lock.json'))
src=sorted((p.relative_to(root).as_posix(),p) for p in (root/'src').rglob('*.cs') if not {'obj','bin'} & set(p.relative_to(root).parts))
assert len(src)==lock['sourceCsFileCount']==parent['sourceCsFileCount']==683
assert sha(''.join(f'{n}\t{sha(p.read_bytes())}\n' for n,p in src).encode('ascii'))==lock['sourceCsFingerprintSha256']
assert lock['parentSourceCsFingerprintSha256']==parent['sourceCsFingerprintSha256']
assert lock['concreteComponentCount']==parent['concreteComponentCount']==137
assert lock['concreteComponentTypes']==parent['concreteComponentTypes']
expected={
'src/IVANCALC.Eaw.BuildingIntegration/Building/HourlyOperatingResolution.cs',
'src/IVANCALC.Eaw.BuildingIntegration/ThermalBalance/ISO52016/Iso52016HourlyMaterializer.cs',
'src/IVANCALC.Eaw.Grasshopper/Components/Systems/HourlySystemContextComponent.cs',
'src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs',
'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs',
'src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs',
'src/IVANCALC.Eaw.Grasshopper/Runtime/Identity/HourlySystemOwnershipAdapter.cs',
}
assert {x['path'] for x in lock['changedFiles']}==expected
for x in lock['changedFiles']:assert sha((root/x['path']).read_bytes())==x['candidateSha256'],x['path']
assert 'wp23_r7g_r3_unified_hvac_source_lock.json' in read('scripts/BUILD_PERF.ps1')
b=read('src/IVANCALC.Eaw.BuildingIntegration/Building/HourlyOperatingResolution.cs')
assert 'public static class EawHvacCapacityLimits' in b
assert 'UnspecifiedInstalledWatts = 1_000_000d' in b
assert 'if (!installed) return 0d;' in b
assert 'if (declaredWatts is not { } rated) return UnspecifiedInstalledWatts;' in b
hourly=read('src/IVANCALC.Eaw.BuildingIntegration/ThermalBalance/ISO52016/Iso52016HourlyMaterializer.cs')
assert 'var maxHeating=EawHvacCapacityLimits.Resolve(' in hourly and 'var maxCooling=EawHvacCapacityLimits.Resolve(' in hourly
assert 'HOURLY_INSTALLED_CAPACITY_LIMIT:' in hourly and 'HOURLY_IDEAL_LOAD_NEEDS_MODE:' not in hourly
assert 'IdealLoadPowerPerAreaWatts' not in hourly
owner=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Identity/HourlySystemOwnershipAdapter.cs')
assert 'EAW-R7G-CAPACITY-UNRESOLVED' not in owner
assert 'HeatingSystemInstalled=heatingInstalled' in owner and 'CoolingSystemInstalled=coolingInstalled' in owner
assert 'var heating=EawHvacCapacityLimits.Resolve(heatingInstalled,authoredHeating' in owner
assert 'var cooling=EawHvacCapacityLimits.Resolve(coolingInstalled,authoredCooling' in owner
assert 'Math.Min(typed.Value,authored.Value)' not in owner
ui=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs')
assert '_r7gActualHourly' not in ui and 'SelectR7GActualHourly' not in ui and 'R7G:HourlyMode' not in ui
assert 'var frozen=ResolveR7GZoneLimits(_plan);' in ui
assert 'HeatingInstalled=' in ui and 'CoolingInstalled=' in ui
assert 'Unspecified = 1,000,000 W per installed zone' in ui
assert 'key is not ("HeatingEmitterPower" or "CoolingEmitterPower")' in ui
assert 'if(key is "R7F2:TerminalAdd" or "R7F2:CircuitAdd")return false;' in ui
stage=read('src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs')
assert '{R7GZoneLimits.Count:>0}' in stage and 'EawR7GActualHvacCapacityBridge.Apply' in stage
legacy=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/HourlySystemContextComponent.cs')
assert 'var capacityMode=EawHvacCapacityMode.InstalledCapacity;' in legacy
assert 'ParseCapacityMode' not in legacy
assert 'ScheduleValueList(document,this,8' not in legacy
# Preserve the previous R2 SIA monthly repairs exactly: no changed file in the SIA kernel.
assert not any('Sia2024' in x['path'] for x in lock['changedFiles'])
tests=read('tests/IVANCALC.Eaw.BuildingIntegration.Phase722.HourlyPipeline.Tests/Program.cs')
for item in ['unspecified installed heating uses 1 MW numerical ceiling','single Zone Manager emitter cap owns exactly 3 W','Not installed wins stale typed owner','R7G R3 one backend capacity resolver']:
 assert item in tests,item
uitests=read('tests/IVANCALC.Eaw.Grasshopper.Phase72311.Repair11ZoneManagerUi.Tests/Program.cs')
for item in ['R7G R3 installed services can retain unspecified capacity','R7G R3 no ideal/actual selector remains','R7G R3 heating/cooling Not installed freeze zero-service']:
 assert item in uitests,item
print('R7G R3 UNIFIED HVAC STATIC GATE PASS: 683 C# files; 137 component types unchanged; 7 modified production files; no native compilation claimed.')
