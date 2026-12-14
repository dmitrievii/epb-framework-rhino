from pathlib import Path
import json, sys
ROOT=Path(__file__).resolve().parents[1]
comp=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text()
contracts=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs').read_text()
runtime=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Equipment/PhysicalSystemCustomizationRuntime.cs').read_text()
library=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/PhysicalSystemLibraryRuntime.cs').read_text()
assign=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs').read_text()
program=(ROOT/'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs').read_text()
snap_path=ROOT/'specification/phase7_23/phase7_23_10_zone_manager_physical_preset_editor_ux_monolithic_component_snapshot.json'

checks=[]
def check(name, cond):
    checks.append((name,bool(cond)))

check('physical customization contract', all(x in contracts for x in ['EawPhysicalServiceCustomization','HeatingPhysical','CoolingPhysical','EmissionTypeId','DistributionTypeId','ControlTypeId']))
check('canonical authoring overlay', all(x in runtime for x in ['StageGPhysicalSystemCustomizationRuntime','EAW-TSA-230','TechnologyId = tech','selected Stage-D preset remains numerical-provider authority']) and 'StageGPhysicalSystemCustomizationRuntime.Apply(canonicalTechnicalSystems, systemLayer)' in assign)
check('readable UI catalog', all(x in runtime for x in ['District heating','Floor heating','Central two-pipe hydronic','Air-cooled room compression','FriendlyTechnology']))
check('explicit capability reasons', all(x in runtime for x in ['requires an air-side H5057/AHU authoring route','central chilled-water combinations are not compatible']) and all(x in comp for x in ['ShowCapabilityMenu','ToolTipText = item.Reason','RequireCompatible','↳ {reason}']))
check('clear service/layer UI', all(x in comp for x in ['"Heating"','"Cooling"','"Emission"','"Distribution"','"Plant"','"Generator"','PHYSICAL CONFIGURATION']) and 'resolved physical topology' not in comp)
check('left-pane flow repaired', all(x in comp for x in ['VisibleSetRowCount = 5','_panel.Y + 231','_panel.Y + 274','LeftPaneWidth = 250f']))
check('neutral hover', 'Brushes.LightYellow' not in comp and 'Pens.Goldenrod' not in comp and 'Color.FromArgb(246, 248, 250)' in comp)
check('content-capped table columns', all(x in comp for x in ['g.MeasureString','var zoneWidth = Desired','var setWidth = Desired','var valueWidth = Desired','Math.Min(_panel.Right - 24, rightX + zoneWidth + levelWidth + setWidth + valueWidth)']))
check('composition persistence', all(x in comp for x in ['StageGSystemSet{i}HeatingEmission','StageGSystemSet{i}HeatingDistribution','StageGSystemSet{i}HeatingControl','StageGSystemSet{i}CoolingEmission','StageGSystemSet{i}CoolingDistribution']))
check('project library modified state and exact owner scope', all(x in library for x in ['EawPhysicalSystemInstanceState.Modified','zoneIds.Contains(x.ZoneId.Value)','string.Equals(x.AuthoringSource, source, StringComparison.Ordinal)','project override: emission=']))
check('generator remains real preset selector', 'ShowServiceMenu(_owner.PhysicalService, ids)' in comp and '_owner.SetSystemService(service, captured)' in comp)
check('7.23.10 cold-load census preferred', snap_path.exists() and 'phase7_23_10_zone_manager_physical_preset_editor_ux_monolithic_component_snapshot.json' in program)
if snap_path.exists():
    snap=json.loads(snap_path.read_text())
    check('7.23.10 census shape', snap.get('sourceTypeCount')==1900 and snap.get('assemblyTypeCount')==2996 and snap.get('concreteComponentCount')==133)

for name,ok in checks:
    print(('PASS' if ok else 'FAIL'), name)
failed=[name for name,ok in checks if not ok]
if failed:
    print(f'PHASE 7.23.10 STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
    sys.exit(1)
print(f'PHASE 7.23.10 STATIC GATE: {len(checks)}/{len(checks)} PASS')
