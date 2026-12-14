#!/usr/bin/env python3
"""Exact R7H1 production source gate. Static only; never substitutes for Roslyn."""
from pathlib import Path
from hashlib import sha256
import json
root=Path(__file__).resolve().parents[1]
read=lambda p:(root/p).read_text(encoding='utf-8-sig')
sha=lambda b:sha256(b).hexdigest()
parent=json.loads(read('specification/phase7_23/wp23_r7g_r3_unified_hvac_source_lock.json'))
lock=json.loads(read('specification/phase7_23/wp23_r7h1_building_ownership_source_lock.json'))
cs=sorted(((p.relative_to(root).as_posix(),p) for p in (root/'src').rglob('*.cs') if not {'bin','obj'} & set(p.relative_to(root).parts)),key=lambda x:x[0])
assert len(cs)==lock['sourceCsFileCount']==parent['sourceCsFileCount']+1==684
assert lock['parentSourceCsFingerprintSha256']==parent['sourceCsFingerprintSha256']
actual=sha(''.join(f'{n}\t{sha(p.read_bytes())}\n' for n,p in cs).encode('ascii'))
assert actual==lock['sourceCsFingerprintSha256'],(actual,lock['sourceCsFingerprintSha256'])
assert lock['concreteComponentCount']==parent['concreteComponentCount']==137
assert lock['concreteComponentTypes']==parent['concreteComponentTypes']
expected={
'src/IVANCALC.Eaw.Core/TechnicalSystems/BuildingOwnershipProjection.cs',
'src/IVANCALC.Eaw.BuildingIntegration/Building/HourlyOperatingResolution.cs',
'src/IVANCALC.Eaw.Grasshopper/Runtime/Identity/HourlySystemOwnershipAdapter.cs',
'src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs',
'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs',
'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs',
}
assert {x['path'] for x in lock['changedFiles']}==expected
for x in lock['changedFiles']:assert sha((root/x['path']).read_bytes())==x['candidateSha256'],x['path']
assert lock['parentSourceCsFingerprintSha256']!=lock['sourceCsFingerprintSha256']
ui=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs')
assert '"Assignments", "Building", "Heating", "Cooling"' in ui
assert 'R7HBuildingOwnership => _plan?.R7HBuildingOwnership' in ui
assert 'DrawR7HBuildingOverview(g,text,font,small,x,width,top);' in ui
assert 'R7H1 building scope: a live READ-ONLY view' in ui
plan=read('src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs')
assert 'R7HBuildingOwnership { get; init; }' in plan
core=read('src/IVANCALC.Eaw.Core/TechnicalSystems/BuildingOwnershipProjection.cs')
for phrase in ['EawTechnicalSystemTopologyResolution topology','ZoneEmissionAssignments','EAW-R7H-OWN-001','EAW-R7H-OWN-002','EAW-R7H-DISPATCH-010','EAW-R7H-TEMP-010','EAW-R7H-TEMP-011']:
 assert phrase in core,phrase
runtime=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs')
assert 'R7HBuildingOwnership = r7hOwnership' in runtime
assert 'EawR7HBuildingOwnershipProjection.Resolve(canonicalTechnicalSystems.Topology)' in runtime
assert 'Numerical ownership unchanged.' in runtime
build=read('scripts/BUILD_PERF.ps1')
assert "wp23_r7h1_building_ownership_source_lock.json" in build
assert 'r7h-building-ownership' in build
# No new numerical dispatch branch or equipment persistence was introduced in this milestone.
assert 'R7HBuildingOwnership' not in read('src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs')
assert 'rated<0d' in read('src/IVANCALC.Eaw.BuildingIntegration/Building/HourlyOperatingResolution.cs')
assert 'watts<0d' in read('src/IVANCALC.Eaw.Grasshopper/Runtime/Identity/HourlySystemOwnershipAdapter.cs')
assert 'number<0d' in ui and 'v=>v>=0' in ui
assert 'StageGR7HBuildingRegistryJson' not in ui
assert 'WP-23 R7H1' in read('reports/archive/wp23/r7h/r1/implementation.md')
print('R7H1 SOURCE GATE PASS: 684 C# sources; 137 GH component types; 6 changed/new production files; source lock exact. Native compilation NOT tested.')
