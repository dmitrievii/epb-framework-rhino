from pathlib import Path
import json,re

root=Path(__file__).resolve().parents[1]
canonical=(root/'src/IVANCALC.Eaw.BuildingIntegration/National/SIA/Sia2024CanonicalProfileRuntime.cs').read_text(encoding='utf-8')
sia=(root/'src/IVANCALC.Eaw.BuildingIntegration/National/SIA/Sia2024ProfileLibrary.cs').read_text(encoding='utf-8')
vent=(root/'src/IVANCALC.Eaw.BuildingIntegration/Ventilation/HourlyVentilationControl.cs').read_text(encoding='utf-8')
ownership=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Identity/HourlySystemOwnershipAdapter.cs').read_text(encoding='utf-8')
stagec=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs').read_text(encoding='utf-8')
calc=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Calculation/CanonicalComponents.cs').read_text(encoding='utf-8')
charts=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Results/EnergyChartsComponent.cs').read_text(encoding='utf-8')
viewer=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Results/Energy3DViewerComponent.cs').read_text(encoding='utf-8')
stageh=(root/'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageH.Tests/Program.cs').read_text(encoding='utf-8')
viewtests=(root/'tests/IVANCALC.Eaw.Grasshopper.Phase722.ResultsViewer.Tests/Program.cs').read_text(encoding='utf-8')
profiletests=(root/'tests/IVANCALC.Eaw.Phase72311.Repair17CanonicalProfile.Tests/Program.cs').read_text(encoding='utf-8')
resource=json.loads((root/'src/IVANCALC.Eaw.BuildingIntegration/Resources/sia2024_user_code_profile_library_v4.json').read_text(encoding='utf-8'))
coldload=(root/'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs').read_text(encoding='utf-8')
census=json.loads((root/'specification/phase7_23/phase7_23_11_repair18_sia_climate_ventilation_results_ui_monolithic_component_snapshot.json').read_text(encoding='utf-8'))

# Every scalar and 12/24-value profile row in the full SIA v4 payload must have an explicit label.
label_block=canonical.split('private static readonly Dictionary<string,string> LabelOverrides',1)[1].split('private static readonly Dictionary<string,string> UnitOverrides',1)[0]
label_paths=set(re.findall(r'\["([^"]+)"\]\s*=\s*"',label_block))
visible_paths=set()
def walk(node,prefix=''):
    if isinstance(node,dict):
        for k,v in node.items():
            walk(v,f'{prefix}.{k}' if prefix else k)
    elif isinstance(node,list):
        if len(node) in (12,24) and all(not isinstance(x,(dict,list)) for x in node): visible_paths.add(prefix)
    elif node is not None:
        visible_paths.add(prefix)
for profile in resource['profiles']:
    for scenario in ('Existing','Standard','Target'):
        walk(profile['scenarios'][scenario]['fullResolved'])
unlabelled=sorted(visible_paths-label_paths)

checks={
 'occupancy density is canonical DERIVED': '"people.occupancy_density"' in canonical.split('DerivedPaths',1)[1].split('LabelOverrides',1)[0],
 'derived density cannot be edited': 'number.HasValue&&!derivedScalar&&sourceInput&&IsEditable(path)' in canonical,
 'cooling design temperature has explicit label': '["climate.design_temperature.cooling_case"]="Cooling design temperature"' in canonical,
 'heating design temperature has explicit label': '["climate.design_temperature.heating_case"]="Heating design temperature"' in canonical,
 'daylight balcony depth has explicit label': '["daylight.a_b_light"]="Balcony projection depth"' in canonical,
 'daylight kLi has explicit label': '["daylight.k_li_light"]="Window-lintel correction factor kLi"' in canonical,
 'all full SIA visible rows have explicit labels': not unlabelled,
 'legacy ambiguous labels are regression tested': all(x in profiletests for x in ('Cooling Case','Heating Case','A B Light','K Li Light')),
 'SIA default and overrides share one materializer': 'return Sia2024CanonicalProfileRuntime.MaterializeOperatingProfile(room,scenario,overrides);' in sia,
 'IAQ category restores CO2 criterion map': '1=>550d,2=>800d,3=>1350d' in canonical,
 'LPB emission category selects building airflow map': 'emissionClass switch{1=>1.0d,2=>0.7d,3=>0.4d' in canonical,
 'LPB pollution factor affects airflow': 'emissionClass switch{1=>0.5d,3=>2.0d' in canonical,
 'LPB category is tested numerically': all(x in profiletests for x in ('LPB1 building-emission airflow','LPB2 building-emission airflow','LPB3 building-emission airflow')),
 'NATURAL owner marker is authored explicitly': 'NATURAL_REQUIREMENT_AIRFLOW_OWNER:' in ownership,
 'NATURAL owner is required before conversion': 'if(!naturalOwner)' in vent,
 'NATURAL requirement converts to actual flow': 'naturalRequirementLpsM2*floorAreaSquareMetres*factor/1000d' in vent,
 'NATURAL conversion does not imply fan': 'no fan or heat-recovery ownership is implied' in ownership,
 'missing airflow owner still fails closed': 'has a use-profile ventilation requirement reference, but no actual airflow owner' in vent,
 'SIA NATURAL EPW monthly regression exists': 'EPW + SIA + NATURAL executes monthly aggregation without missing-airflow-owner failure' in stageh,
 'SIA AT authoring route is explicit': 'AT_NORMATIVE_NONAT_PROFILE' in stagec,
 'SIA AT route is warning not fabricated certification': 'EAW-STAGEC-AT-NONAT-110' in stagec,
 'SIA AT exposes no fake calculate model': 'AT_NORMATIVE + non-AT profile' in calc and 'return Array.Empty<string>();' in calc,
 'SIA AT regression exists': 'SIA + AT_NORMATIVE EPB Model no longer throws B8110-profile exception' in stageh,
 'charts gate H5050 diagrams on scenarios': 'if(data.Scenarios.Count>0)' in charts,
 'charts thermal-only Real_SK regression exists': 'thermal-only wrapped result rejects stale H5050/Real_SK chart selection' in viewtests,
 '3D viewer falls back to thermal when PhysicalAnalysis absent': 'thermal is not null && (complete is null || complete.PhysicalAnalysis is null)' in viewer,
 '3D wrapped thermal regression exists': '3D Viewer uses ThermalBalance fallback for wrapped EawResult without PhysicalAnalysis' in viewtests,
 'source auxiliary occupancy heat schedule is recalculated': 'SetArray(root,"people.schedule_occupancy_heat",heatSchedule)' in canonical,
 'canonical alias sensible heat schedule is recalculated': 'SetArray(root,"people.schedule_occupancy_sensible_heat_emission",heatSchedule)' in canonical,
 'SIA v4 remains full 45x3 dataset': len(resource['profiles'])==45 and all(all(s in p['scenarios'] for s in ('Existing','Standard','Target')) for p in resource['profiles']),
 'Repair18 census keeps 133 GH components': census.get('concreteComponentCount')==133,
 'Repair18 census strict source type count is 1919': census.get('sourceTypeCount')==1919,
 'Repair18 raw assembly type count records 3069': census.get('assemblyTypeCount')==3069,
 'cold-load selects Repair18 census before Repair17': 'File.Exists(phase72311Repair18Census) ? phase72311Repair18Census' in coldload and coldload.index('phase72311Repair18Census') < coldload.index('phase72311Repair17Census'),
 'Repair18 census is alpha40 compatible': 'string.Equals(censusPath, phase72311Repair18Census, StringComparison.Ordinal)' in coldload,
}
failed=[n for n,v in checks.items() if not v]
for n,v in checks.items(): print(('PASS' if v else 'FAIL'),n)
if unlabelled: print('UNLABELLED:',unlabelled)
if failed: raise SystemExit(f'Repair18 static gate failed: {len(failed)}/{len(checks)}: {failed}')
print(f'PHASE 7.23.11 REPAIR18 SIA/CLIMATE/VENTILATION/RESULTS/UI STATIC GATE: {len(checks)}/{len(checks)} PASS')
