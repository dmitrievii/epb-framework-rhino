#!/usr/bin/env python3
"""R7G R1 exact-source contract, immutable baseline and scoped wiring; no runtime claims."""
from pathlib import Path
import json,hashlib,sys
root=Path(__file__).resolve().parents[1]
sha=lambda x:hashlib.sha256(x).hexdigest()
lock=json.loads((root/'specification/phase7_23/wp23_r7g_r1_actual_hvac_source_lock.json').read_text())
rows=sorted((p.relative_to(root).as_posix(),p) for p in (root/'src').rglob('*.cs') if not {'bin','obj'}.intersection(p.relative_to(root).parts))
assert len(rows)==lock['sourceCsFileCount']==682
assert sha(''.join(f'{n}\t{sha(p.read_bytes())}\n' for n,p in rows).encode('ascii'))==lock['sourceCsFingerprintSha256']
for changed in lock['changedFiles']:
 assert sha((root/changed['path']).read_bytes())==changed['candidateSha256'],changed['path']
old=json.loads((root/'specification/phase7_23/wp23_r7f4_hf5_admission_diagnostics_source_lock.json').read_text())
assert lock['concreteComponentTypes']==old['concreteComponentTypes'] and len(old['concreteComponentTypes'])==137
read=lambda path:(root/path).read_text(encoding='utf8')
z=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs')
a=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Identity/HourlySystemOwnershipAdapter.cs')
s=read('src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs')
m=read('src/IVANCALC.Eaw.BuildingIntegration/ThermalBalance/ISO52016/Iso52016HourlyMaterializer.cs')
c=read('src/IVANCALC.Eaw.Grasshopper/Components/Results/EnergyChartsComponent.cs')
assert all(k in z for k in ['R7G:HourlyMode','StageGR7GActualHourly','R7GActualHourlyRequested','R7GZoneLimits','_r7gActualHourly','ValueFingerprint=EawFingerprint.Of(new { Base=_plan.ValueFingerprint'])
assert 'EawR7GActualHvacCapacityBridge.Apply(systems,actualPolicy,buildingModel)' in s
assert all(k in a for k in ['EAW-R7G-CAPACITY-UNRESOLVED','EAW-R7G-LIMIT-COVERAGE','EAW-R7G-OWNERSHIP-CONFLICT','CapacityMode=EawHvacCapacityMode.InstalledCapacity','if(!installed)return 0d;'])
assert 'system.CapacityMode==EawHvacCapacityMode.InstalledCapacity' in m
assert 'ts.MonthlyAggregate(), ts.ReportingValues().Average()' in c
assert 'R7G_R1' not in read('specification/phase7_23/wp23_r7f4_hf5_admission_diagnostics_source_lock.json')
print('WP-23 R7G R1 SOURCE LOCK / STATIC COUPLING: PASS,',len(rows),'C# files,',len(lock['changedFiles']),'reviewed changes, 137 original Grasshopper components')
