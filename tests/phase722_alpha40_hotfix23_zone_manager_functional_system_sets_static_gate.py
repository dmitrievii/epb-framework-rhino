from pathlib import Path
root=Path(__file__).resolve().parents[1]
def txt(p): return (root/p).read_text(encoding='utf-8')
comp=txt('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs')
contracts=txt('src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs')
values=txt('src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs')
runtime=txt('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs')
staged=txt('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/SystemPresetMaterializer.cs')
hourly=txt('src/IVANCALC.Eaw.Grasshopper/Runtime/Identity/HourlySystemOwnershipAdapter.cs')
cold=txt('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')
import hashlib
engine=(root/'src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs').read_bytes()
checks={
'system binding contract':'record EawZoneSystemBinding' in contracts,
'per-zone subsystem contract':'record EawZoneSubsystemSelectionSet' in values,
'per-zone subsystem metadata':'ZoneSubsystemSelections' in values,
'functional sets output':'"Functional Sets","Functional Sets"' in comp,
'system sets output':'"System Sets","System Sets"' in comp,
'system bindings output':'"System Bindings","System Bindings"' in comp,
'use bindings second input':comp.index('"Use Bindings","Use Bindings"') < comp.index('"Default Indoor Conditions","Default Indoor Conditions"'),
'default indoor optional':'Default Indoor Conditions may remain unconnected' in comp and 'p[i].Optional=true' in comp[comp.index('"Default Indoor Conditions"'):comp.index('"Default Systems"')],
'system bindings optional':'Optional overlapping sparse System Bindings' in comp,
'functional/system tabs':'"Functional"' in comp and '"Systems"' in comp and '_tabFunctional' in comp and '_tabSystems' in comp,
'deactivate active set':'DeactivateActiveSet()' in comp and 'Deactivate active set' in comp,
'legend':('LEGEND ·' in comp and 'LegendValues' in comp) or ('DrawViewportLegend(args)' in comp and 'Draw2dRectangle' in comp),
'semantic ventilation colors':'"NATURAL"=>Color.SeaGreen' in comp and '"MECHANICAL_AIR_RENEWAL"=>Color.SteelBlue' in comp,
'draggable thumb':'RespondToMouseMove' in comp and '_draggingThumb' in comp,
'mouse-up release':'RespondToMouseUp' in comp and 'GH_ObjectResponse.Release' in comp,
'arrow autorepeat':'System.Windows.Forms.Timer' in comp and 'StartRepeat' in comp,
'mouse wheel':'MouseWheel' in comp and 'CanvasMouseWheel' in comp,
'system-set persistence':'StageGSystemSetCount' in comp and 'StageGManagerMode' in comp,
'layered manager semantics':'private const int ManagerLayer = 1' in runtime and 'private const int ExplicitOverrideLayer = 2' in runtime,
'uncovered default fail-closed':'EAW-STAGEG-ASSIGN-010' in runtime,
'heating DHW fail-closed retained':'EAW-STAGEG-ASSIGN-033' in runtime and 'SHARED_HEATING_GENERATOR' in runtime,
'non-at heating ownership':'EAW-STAGEG-ASSIGN-061' in runtime,
'non-at cooling ownership':'EAW-STAGEG-ASSIGN-062' in runtime,
'non-at ventilation ownership':'EAW-STAGEG-ASSIGN-063' in runtime,
'mixed-provider partition info':'EAW-STAGED-RESOLVE-MIXED-USE-103' in staged,
'old mixed global blocker removed':'EAW-STAGED-RESOLVE-MIXED-USE-003' not in staged,
'hourly consumes per-zone ownership':'ZoneSubsystemSelections' in hourly and 'EAW_STAGE_G_ZONE_SERVICE_OWNERSHIP' in hourly,
'hotfix23 cold-load snapshot preferred':'hotfix23_zone_manager_functional_system_sets_monolithic_component_snapshot.json' in cold,
'external selection empty fast-path':('externalRaw.Length==0?Array.Empty<string>():StageGZoneComponentHelpers.ResolveSet' in comp) or ('p.AddGenericParameter("Selection"' not in comp and 'p.AddGenericParameter("Building Model","Model"' in comp),
'window engine unchanged':hashlib.sha256(engine).hexdigest()=='b61730da72b85e6457b1fe9ef607de086a7abf60482aeac8312afbf4014539ab',
}
failed=[n for n,v in checks.items() if not v]
for n,v in checks.items(): print(('PASS ' if v else 'FAIL ')+n)
if failed: raise SystemExit('HOTFIX23 STATIC GATE FAIL: '+', '.join(failed))
print(f'HOTFIX23 STATIC GATE PASS: {len(checks)} checks')
