from pathlib import Path
import json, sys
ROOT=Path(__file__).resolve().parents[1]
def read(rel): return (ROOT/rel).read_text(encoding='utf-8')
def check(name, cond): checks.append((name, bool(cond)))
checks=[]
comp=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs')
assign=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs')
phys=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Equipment/PhysicalSystemCustomizationRuntime.cs')
preset=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/SystemPresetCatalog.cs')
staged=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/SystemsComponent.cs')
h5056_contract=read('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs')
h5056_emission=read('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingEmissionCatalog.cs')
h5056_calc=read('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs')
program=read('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')
snap=ROOT/'specification/phase7_23/phase7_23_11_repair1_zone_manager_ventilation_labels_h5056_physical_monolithic_component_snapshot.json'

# Issue 1: Ventilation service button/subviews must be accepted by SetView/Read.
check('Ventilation internal views are valid component views', all(x in comp for x in ['IsInternalPhysicalView','view.StartsWith("Ventilation ",StringComparison.OrdinalIgnoreCase)','IsValidView(view)','SetView("Ventilation System")']))
check('Ventilation click is handled', '_serviceVentilation.Contains(point)' in comp and '_owner.SetPhysicalServiceView("Ventilation")' in comp)
check('Ventilation subview persists through GH read', 'var savedView=reader.ItemExists("StageGView")' in comp and '_view=IsValidView(savedView)?savedView:"Use"' in comp)
check('Preview selector stays on top-level Ventilation', 'PreviewSelectionForView' in comp and 'IsInternalPhysicalView(view) ? "Ventilation" : view' in comp and 'auto Value List echo' in comp)

# Issue 2: one canonical user-facing name registry.
for token,label in [
    ('DISTRICT_HEATING','District heating'),
    ('DIRECT_ELECTRIC','Direct electric heating'),
    ('AIR_WATER_HEAT_PUMP','Air-to-water heat pump'),
    ('AIR_COOLED_ROOM_COMPRESSION','Air-cooled room compression'),
    ('WATER_COOLED_CENTRAL_COMPRESSION','Water-cooled central compression'),
    ('RLT_PLUS_FANCOIL_COMPRESSION','AHU + fan-coil compression'),
    ('NATURAL','Natural ventilation'),
    ('MECHANICAL_AIR_RENEWAL','Mechanical ventilation with heat recovery')]:
    check(f'human display name {token}', token in preset and label in preset)
check('resolved service labels use display-name registry', 'StageDSystemPresetCatalog.DisplayName(selection.PresetId)' in assign)
check('physical UI reuses display-name registry', 'StageDSystemPresetCatalog.DisplayName(normalizedPreset)' in phys)
check('Stage-D preset value lists reuse display names', 'StageDSystemPresetCatalog.DisplayName' in staged)
check('Zone Manager default report humanizes system defaults', 'Systems Default=Heating: {StageDSystemPresetCatalog.DisplayName(defaultSystem.Heating)}' in comp)

# Issue 3: Heating Emission / Distribution / Control are numerical H5056 authoring, not provenance only.
check('H5056 typed heating-emission authoring contract exists', 'H5056HeatingEmissionAuthoringDefinition' in h5056_emission and 'RoomControlType' in h5056_emission and 'EmitterType' in h5056_emission)
check('H5056 system definition carries heating-emission authoring', 'HeatingEmissionAuthoring' in h5056_contract)
check('H5056 calculator applies authored emission/control', 'definition.HeatingEmissionAuthoring' in h5056_calc and '.Apply(' in h5056_calc)
check('StageG applies Heating physical customization to numerical payload', 'ApplyHeatingCustomization' in assign and 'HeatingEmissionAuthoring = emissionAuthoring' in assign and 'HeatingDistributionAuthoring = MergeDistribution' in assign)
check('Heating control maps to exact H5056 room-control enums', all(x in assign for x in ['ElectronicRoomControlWithOptimization','ThermostaticValves','ManualValves','NoControl']))
check('Heating emission maps to exact H5056 emitter enums', all(x in assign for x in ['RadiatorOrIndividualHeater','SurfaceHeating','FanCoil']))
check('Heating distribution maps to typed two-pipe topology', 'SharedTwoPipeDistribution: true' in assign and 'SharedTwoPipeDistribution: false' in assign)
check('ambiguous Heating distributions are disabled', 'id == "DECENTRALIZED"' in phys and 'id == "FOUR_PIPE"' in phys and 'not a unique H5056' in phys)

# Cooling physical editor must either be numerical or explicitly disabled.
check('StageG applies Cooling physical customization to numerical H5058 payload', 'ApplyCoolingCustomization' in assign and 'StaticCoolingSystem = staticKind.Value' in assign and 'EAW-STAGEG-PHYS-NUM-110' in assign)
check('Cooling terminal maps to typed H5058 static-system enums', all(x in assign for x in ['FanCoil8_14','CoolingCeiling16_18','ActivatedSlab18_20','Induction14_18','DirectExpansion']))
check('Cooling RLT transitions without source-backed branch are disabled', 'no source-backed RLT medium/pump branch' in phys)

# Cold-load snapshot for this repair must be preferred.
check('Repair1 cold-load census preferred', snap.exists() and 'phase7_23_11_repair1_zone_manager_ventilation_labels_h5056_physical_monolithic_component_snapshot.json' in program)
if snap.exists():
    data=json.loads(snap.read_text())
    check('Repair1 census shape recorded', data.get('sourceTypeCount',0)>0 and data.get('assemblyTypeCount',0)>0 and data.get('concreteComponentCount')==133)

for name,ok in checks:
    print(('PASS' if ok else 'FAIL'), name)
failed=[n for n,ok in checks if not ok]
if failed:
    print(f'PHASE 7.23.11 REPAIR1 STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
    sys.exit(1)
print(f'PHASE 7.23.11 REPAIR1 STATIC GATE: {len(checks)}/{len(checks)} PASS')
