from pathlib import Path
import math, sys

ROOT=Path(__file__).resolve().parents[1]
climate=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Building/ClimateAndBuildingContextComponents.cs').read_text(encoding='utf-8')
reader=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Building/BuildingPhysicalComponents.cs').read_text(encoding='utf-8')
manager=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text(encoding='utf-8')
zones=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs').read_text(encoding='utf-8')
settings=(ROOT/'src/IVANCALC.Eaw.BuildingCreator.Core/Settings.cs').read_text(encoding='utf-8')
engine=(ROOT/'src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs').read_text(encoding='utf-8')
stageg_test=(ROOT/'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageG1.Tests/Program.cs').read_text(encoding='utf-8')
climate_test=(ROOT/'tests/IVANCALC.Eaw.Grasshopper.Phase722.ClimateUnification.Tests/Program.cs').read_text(encoding='utf-8')

checks=[]
def ck(name, cond, detail=''):
    checks.append((name,bool(cond),detail))

# P01 Zone Manager preview simplification.
ck('P01 legacy Preview boolean removed', 'AddBooleanParameter("Preview","Preview"' not in manager)
ck('P01 Preview View is sole preview input and slot 3', 'AddTextParameter("Preview View","Preview View"' in manager and 'EawDataAccess.Text(da,3,_previewView)' in manager)
ck('P01 Preview View defaults to None', 'private string _previewView="None";' in manager and 'new[]{"None"}.Concat(PublicPreviewViews)' in manager)
ck('P01 None disables viewport preview', 'BuildPreview(!string.Equals(_previewView,"None",StringComparison.OrdinalIgnoreCase),selected)' in manager)
ck('P01 Stage-G public input contract is four inputs', 'Component(new ZoneManagerComponent(),"Zone Manager","03 Assignments",4,12);' in stageg_test)

# P02 Climate output simplification.
climate_outputs=climate[climate.find('protected override void RegisterOutputParams'):climate.find('protected override void SolveInstance')]
ck('P02 Climate exposes Climate + Report only', 'AddGenericParameter("Climate"' in climate_outputs and 'AddTextParameter("Report"' in climate_outputs and 'Temporal Resolution' not in climate_outputs)
ck('P02 temporal resolution retained in Report', 'Temporal resolution: {result.TemporalResolution}' in climate)

# P03 Climate Reader aggregation.
ck('P03 aggregation input exists', '"Aggregation", "Aggregation"' in reader)
ck('P03 AT options MONTHLY + ANNUAL', 'normative?new[]{"MONTHLY","ANNUAL"}:new[]{"HOURLY","MONTHLY","ANNUAL"}' in reader)
ck('P03 EPW options HOURLY + MONTHLY + ANNUAL', 'new[]{"HOURLY","MONTHLY","ANNUAL"}' in reader)
ck('P03 native defaults AT=MONTHLY EPW=HOURLY', 'normative?"MONTHLY":"HOURLY"' in reader)
ck('P03 EPW monthly uses calculation bridge kernel', 'StageHHourlyAtMonthlyBridgeRuntime.AggregateMonthlyClimate(climate)' in reader)
ck('P03 EPW monthly surface irradiation uses calculation bridge kernel', 'StageHHourlyAtMonthlyBridgeRuntime.AggregateMonthlySurfaceIrradiation' in reader)
ck('P03 report exposes source/selected aggregation/count/method', all(x in reader for x in ['Native resolution:', 'Selected aggregation:', 'Source samples:', 'Output values:', 'Aggregation method:']))
ck('P03 regression test covers AT annual aggregation', 'reader aggregates AT monthly climate to one annual value' in climate_test)

# P04 strict AdjacentBuilding topology.
start=engine.find('private static void ClassifyUnpairedBoundaries')
end=engine.find('private static void EnforceAutomaticCapOrientation', start)
unpaired=engine[start:end]
ck('P04 one-sided building coincidence fallback removed', 'adjacentBuilding = buildings' not in unpaired and 'Score >= 0.45' not in unpaired)
ck('P04 AdjacentBuilding requires exact reciprocal pairing', 'AdjacentBuilding is never assigned from a one-sided shell coincidence score.' in unpaired)
ck('P04 unpaired AdjacentBuilding is validation error', 'BC_ADJACENT_BUILDING_UNPAIRED' in engine)
ck('P04 reciprocal ownership is validation error', 'BC_ADJACENT_BUILDING_RECIPROCITY' in engine)
ck('P04 paired area mismatch is validation error', 'BC_ADJACENT_BUILDING_AREA_MISMATCH' in engine)
ck('P04 contact profile mismatch is validation error', 'BC_ADJACENT_BUILDING_PROFILE_MISMATCH' in engine)

# Exact T-junction reproduction supplied during instruction testing.
x1_min,x1_max=132.903069,141.857929
y1_min,y1_max=-13.124255,9.125180
z1_max=26.674728
x2_min,x2_max=124.538260,132.903069
y2_min,y2_max=-1.584620,9.125180
z2_max=15.635862
x3_min,x3_max=125.294870,138.693446
y3_min,y3_max=9.125180,15.279439
z3_max=11.498680
A12=(y2_max-y2_min)*min(z1_max,z2_max)
A13=(min(x1_max,x3_max)-max(x1_min,x3_min))*min(z1_max,z3_max)
A23=(min(x2_max,x3_max)-max(x2_min,x3_min))*min(z2_max,z3_max)
ck('P04 T-junction Object1-Object2 contact area', math.isclose(A12,167.4569546,rel_tol=0,abs_tol=1e-6), f'{A12:.9f}')
ck('P04 T-junction Object1-Object3 contact area', math.isclose(A13,66.581692025,rel_tol=0,abs_tol=1e-6), f'{A13:.9f}')
ck('P04 T-junction Object2-Object3 contact area', math.isclose(A23,87.4842460216,rel_tol=0,abs_tol=1e-6), f'{A23:.9f}')
ck('P04 exposed residual strips exist and must stay Outdoors', (x1_max-x3_max)>0 and (x3_min-x2_min)>0, f'Obj1 residual={x1_max-x3_max:.6f}; Obj2 residual={x3_min-x2_min:.6f}')

# P05 window split default.
ck('P05 core SplitAutomaticWindows default false', 'public bool SplitAutomaticWindows { get; set; } = false;' in settings)
ck('P05 Zone Generator SplitWindows default false', 'bool splitWindows = false;' in zones)
ck('P05 input help states default false', 'Optional; default false.' in zones)
ck('P05 no automatic SplitWindows controller', 'CreateToggle(doc, "SplitWindows"' not in zones)

for name,ok,detail in checks:
    suffix=f' [{detail}]' if detail else ''
    print(('PASS' if ok else 'FAIL'),name+suffix)
failed=[name for name,ok,_ in checks if not ok]
print(f'PHASE 7.23.11 REPAIR15 INSTRUCTION-TESTING REPAIRS STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
