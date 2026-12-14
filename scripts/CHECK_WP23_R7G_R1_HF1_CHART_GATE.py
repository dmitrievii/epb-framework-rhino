#!/usr/bin/env python3
"""R7G R1 HF1 exact-source contract and scoped chart wiring; no native build claim."""
from pathlib import Path
import json,hashlib,sys
root=Path(__file__).resolve().parents[1]
sha=lambda x:hashlib.sha256(x).hexdigest()
lock=json.loads((root/'specification/phase7_23/wp23_r7g_r1_hf1_chart_provenance_source_lock.json').read_text())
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
assert all(k in c for k in [
 'record EawChartThermalPolicy', 'HOURLY_INSTALLED_CAPACITY_LIMIT:',
 'HOURLY_IDEAL_LOAD_NEEDS_MODE:', 'HVAC calculation policy:',
 'Calculation fingerprint:', 'Source-model fingerprint:',
 'EAW-R7G-CHART-POLICY-CONFLICT', 'EAW-R7G-CHART-POLICY-INCOMPLETE',
 'EAW-R7G-CHART-ERROR:', 'values.Average()',
])
t=read('tests/IVANCALC.Eaw.Grasshopper.Phase722.ResultsViewer.Tests/Program.cs')
assert all(k in t for k in [
 'R7G chart policy and true per-service capacity receipts',
 'R7G wrapped chart includes real calculation and model fingerprints',
 'R7G hourly temperature Totals is reporting-hour mean degC',
 'R7G partial zone receipt fails closed and clears downstream series',
 'R7G mixed-policy aggregate fails closed',
 'R7G contradictory per-zone receipt fails closed',
])
assert 'R7G_R1' not in read('specification/phase7_23/wp23_r7f4_hf5_admission_diagnostics_source_lock.json')
print('WP-23 R7G R1 HF1 SOURCE LOCK / STATIC CHART COUPLING: PASS,',len(rows),'C# files,',len(lock['changedFiles']),'reviewed changes, 137 original Grasshopper components')
