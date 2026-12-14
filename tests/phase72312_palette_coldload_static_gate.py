#!/usr/bin/env python3
"""Offline structural guard for 7.23.12 palette + latest GetTypes census.

Not a replacement for the native BUILD_GHA.bat + Rhino/Grasshopper cold load.
"""
from __future__ import annotations
import json
import re
from pathlib import Path

root = Path(__file__).resolve().parents[1]
components = root / 'src' / 'IVANCALC.Eaw.Grasshopper' / 'Components'
coldload = (root / 'tests' / 'IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests' / 'Program.cs').read_text()
workflow = (components / 'EawCreateWorkflowComponent.cs').read_text()
snapshot_path = root / 'specification' / 'phase7_23' / 'phase7_23_12_stage_e_rc1_palette_coldload_monolithic_component_snapshot.json'
snapshot = json.loads(snapshot_path.read_text())

checks = []
def check(name: str, condition: bool):
    checks.append((name, condition))
    if not condition:
        print('FAIL', name)

check('new census 1923 source types', snapshot['sourceTypeCount'] == 1923)
check('new census 3085 raw assembly types', snapshot['assemblyTypeCount'] == 3085)
check('strict census retains 133 components', snapshot['concreteComponentCount'] == len(snapshot['concreteComponentTypes']) == 133)
check('unique concrete component names', len(set(snapshot['concreteComponentTypes'])) == 133)
check('newest census priority in cold-load test', coldload.index('File.Exists(phase72312StageERc1Census)') < coldload.index('File.Exists(phase72311Repair18Census)'))
check('source count checked strictly', 'sourceDefinedTypes.Length != declaredSourceTypeCount' in coldload)
check('component identities compared strictly', 'expectedComponentTypes.Except(componentTypes' in coldload and 'componentTypes.Except(expectedComponentTypes' in coldload)
check('GetTypes + PriorityLoad checks intact', 'assembly.GetTypes()' in coldload and 'PriorityLoad' in coldload)
check('historical Repair18 census intact', json.loads((root/'specification/phase7_23/phase7_23_11_repair18_sia_climate_ventilation_results_ui_monolithic_component_snapshot.json').read_text())['sourceTypeCount']==1919)

hide = {
    'BuildingPhysicsPresetComponent.cs': ('BuildingPhysicsPresetComponent','F31A35E9-7E65-4A53-9E1C-D92A20BB2D01'),
    'PhysicsOverrideComponent.cs': ('PhysicsOverrideComponent','B7ABAC33-92F4-45FA-9F19-8F9888446575'),
    'ActivelyVentilatedFacadeStateComponent.cs': ('ActivelyVentilatedFacadeStateComponent','A719B7E3-9E4C-4B7F-9C49-719000000001'),
    'ActivelyVentilatedFacadeControlComponent.cs': ('ActivelyVentilatedFacadeControlComponent','A719B7E3-9E4C-4B7F-9C49-719000000002'),
    'AdaptiveControlSignalsComponent.cs': ('AdaptiveControlSignalsComponent','A7200002-9E4C-4B7F-9C49-720000000002'),
}
for fname,(typename,guid) in hide.items():
    text=(components/fname).read_text()
    check(f'{typename}: hidden', bool(re.search(r'GH_Exposure\s+Exposure\s*=>\s*GH_Exposure\.hidden',text)))
    check(f'{typename}: original GUID', guid.lower() in text.lower())
    check(f'{typename}: retained in strict census', any(s.endswith('.'+typename) for s in snapshot['concreteComponentTypes']))
    check(f'{typename}: guarded by cold-load', typename in coldload)

# Only N(...) calls inside the eight workflow constructors denote palette-instantiated components;
# CreateComponent's historical ID mappings are intentionally retained for compatibility.
workflow_nodes = re.findall(r'\bN\(\s*"[^"]+"\s*,\s*"([^"]+)"', workflow)
check('workflow definitions still present (8)', len(re.findall(r'private static EawWorkflowDefinition (?:At2025|Hourly|MixedUse|SystemsRenewables|SolarShading|ExternalRaytracing|AdaptiveEnvelope|EnvelopeQa)\(',workflow))==8)
check('all workflows have node definitions', len(workflow_nodes)>=8)
check('hidden physics IDs absent in current workflow nodes', not set(workflow_nodes)&{'utility.building-physics','utility.physics-override'})
check('Zone Manager remains visible',bool(re.search(r'class\s+ZoneManagerComponent\b[\s\S]*?GH_Exposure\s+Exposure\s*=>\s*GH_Exposure\.primary', (components/'ZoneManagerAndAssignmentComponents.cs').read_text())))
check('Solar Thermal and PV production nodes remain', 'staged.solar-thermal' in workflow_nodes and 'staged.pv' in workflow_nodes)
for typename in ['ZoneSetComponent','ZoneOverrideComponent']:
    text=(components/'ZoneManagerAndAssignmentComponents.cs').read_text()
    start=text.index('public sealed class '+typename)
    next_start=text.find('public sealed class ',start+20)
    segment=text[start:next_start if next_start!=-1 else None]
    check(f'{typename}: expert exposure', 'GH_Exposure.septenary' in segment)
check('standalone Systems retained in expert exposure', 'GH_Exposure.quarternary' in (components/'SystemsComponent.cs').read_text())
check('standalone Lighting retained in expert exposure', 'GH_Exposure.quarternary' in (components/'BuildingPhysicalComponents.cs').read_text()[(components/'BuildingPhysicalComponents.cs').read_text().index('public sealed class StageBLightingComponent'):])
check('historical compatibility test expectations updated', all('GH_Exposure.hidden' in (root/p).read_text() for p in [
    'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageF1.Tests/Program.cs',
    'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageE3.Tests/Program.cs',
    'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageE4.Tests/Program.cs'
]))
failed=[name for name,ok in checks if not ok]
print(f'PHASE 7.23.12 PALETTE/COLD-LOAD STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed: raise SystemExit(1)
