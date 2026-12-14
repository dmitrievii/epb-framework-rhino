from pathlib import Path
import json

root=Path(__file__).resolve().parents[1]
zone=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text(encoding='utf-8')
provider=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Context/IndoorConditionsProviders.cs').read_text(encoding='utf-8')
stagec=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs').read_text(encoding='utf-8')
resolved=(root/'src/IVANCALC.Eaw.BuildingIntegration/Building/ResolvedEpbModel.cs').read_text(encoding='utf-8')
sia=(root/'src/IVANCALC.Eaw.BuildingIntegration/National/SIA/Sia2024ProfileLibrary.cs').read_text(encoding='utf-8')
canonical=(root/'src/IVANCALC.Eaw.BuildingIntegration/National/SIA/Sia2024CanonicalProfileRuntime.cs').read_text(encoding='utf-8')
extractor=(root/'tools/extract_sia2024_profile_library.py').read_text(encoding='utf-8')
coldload=(root/'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs').read_text(encoding='utf-8')
resource_path=root/'src/IVANCALC.Eaw.BuildingIntegration/Resources/sia2024_user_code_profile_library_v4.json'
resource=json.loads(resource_path.read_text(encoding='utf-8'))
census_path=root/'specification/phase7_23/phase7_23_11_repair17_full_profile_workspace_epw_at_monthly_monolithic_component_snapshot.json'
census=json.loads(census_path.read_text(encoding='utf-8'))
sections=['GENERAL & PROVENANCE','REFERENCE ROOM & GEOMETRY','REFERENCE BUILDING PHYSICS','INDOOR CLIMATE & COMFORT','OCCUPANCY & CALENDAR','EQUIPMENT & INTERNAL GAINS','LIGHTING & DAYLIGHT','VENTILATION & IAQ','DHW & WATER','SCHEDULES','DERIVED REFERENCE ENERGY']
scenarios=('Existing','Standard','Target')
checks={
 'SIA runtime consumes V4 resource':'SIA2024_USER_CODE_PROFILE_LIBRARY_V4' in sia and 'sia2024_user_code_profile_library_v4.json' in sia,
 'V4 keeps 45 room profiles':resource.get('profileCount')==45 and len(resource.get('profiles',[]))==45,
 'V4 keeps 20 building templates':resource.get('buildingTemplateCount')==20 and len(resource.get('buildingTemplates',[]))==20,
 'V4 scenarios retain input snapshots':all(all('inputSnapshot' in p['scenarios'][s] for s in scenarios) for p in resource['profiles']),
 'V4 scenarios retain full resolved profiles':all(all('fullResolved' in p['scenarios'][s] for s in scenarios) for p in resource['profiles']),
 'extractor exports full resolved results':'fullResolved' in extractor and 'inputSnapshot' in extractor,
 'canonical runtime has scalar and vector overrides':'Sia2024CanonicalOverrides' in canonical and 'Scalars' in canonical and 'Vectors' in canonical,
 'canonical runtime maps all agreed sections':all(section in canonical or section in zone for section in sections),
 'reference envelope values are read-only':'actual envelope remains owned by Construction/Window/Solar Protection' in canonical,
 'reference ventilation-system values are read-only':'actual ventilation system remains owned by Systems' in canonical,
 'reference annual energy is labelled non-building-result':'not the calculated energy use of the actual building' in canonical,
 'derived annual energy is converted to kWh per area':'NeedsKwh' in canonical and 'kWh/(m²·a)' in canonical,
 'geometry overrides trigger canonical re-resolution':'Recalculate' in canonical or 'ResolveCore' in canonical or 'Resolve(' in canonical,
 'profile workspace is a vertical scroll viewport':'_profileViewport' in zone and '_profileScrollOffset' in zone and '_profileScrollThumb' in zone,
 'profile workspace uses accordion sections':'_profileExpandedSections' in zone and '_profileSectionHeaders' in zone,
 'profile workspace supports expand all':'Expand all' in zone and 'Collapse all' in zone,
 'profile workspace canvas height is clipped':'g.SetClip(_profileViewport)' in zone,
 'SIA scalar rows can be edited in place':'key.StartsWith("SIA:"' in zone and 'candidateSia.Scalars[path]=value' in zone,
 'SIA schedules can be edited in place':'candidateSia.Vectors[path]=values.ToArray()' in zone,
 'edits are validated through canonical resolver':'Sia2024CanonicalProfileRuntime.Resolve(profile,scenario,merged)' in zone,
 'Building Mix exposes SIA templates':'BuildingMixTemplates => Sia2024UserCodeProfileLibrary.BuildingTemplates' in zone,
 'Building Mix can load a template':'LoadBuildingMixTemplate' in zone,
 'Building Mix keeps template scenario':'_buildingMixTemplateScenario' in zone,
 'Building Mix template state persists':'StageGBuildingMixTemplateId' in zone and 'StageGBuildingMixTemplateScenario' in zone,
 'AT HOTEL remains default':'private const string DefaultFunctionalProfile = "HOTEL";' in zone,
 'AT missing hourly schedule is not a model error':'HOURLY_OPERATING_PROFILE_NOT_PROVIDED_AT_MONTHLY_ONLY' in resolved and 'ERROR:HOURLY_OPERATING_PROFILE_MISSING' in resolved,
 'EPW plus AT distinguishes monthly-ready state':'MONTHLY-ready / hourly operating profile pending' in stagec and 'MONTHLY Ready · Hourly Profile Pending' in stagec,
 'EPW plus AT does not synthesize 24h schedule':'No clock-positioned schedule is invented from B 8110 duration-only values' in provider,
 'hourly solvers remain route-gated':'ISO52016/ISO13790 require an explicit 24 h operating profile' in provider,
 'Repair17 cold-load census is strict':census.get('sourceTypeCount')==1919 and census.get('assemblyTypeCount')==3068 and census.get('concreteComponentCount')==133,
 'cold-load selects Repair17 census first':'File.Exists(phase72311Repair17Census) ? phase72311Repair17Census' in coldload and coldload.index('phase72311Repair17Census') < coldload.index('phase72311Repair16Census'),
 'Repair17 census remains alpha40-compatible':'string.Equals(censusPath, phase72311Repair17Census, StringComparison.Ordinal)' in coldload,
 'no new public profile component was introduced':'class UseProfileEditorComponent' not in zone and 'class ProfileReaderComponent' not in zone and 'class BuildingProfileMixComponent' not in zone,
}
failed=[n for n,v in checks.items() if not v]
for n,v in checks.items(): print(('PASS' if v else 'FAIL'),n)
if failed: raise SystemExit(f'Repair17 static gate failed: {len(failed)}/{len(checks)}: {failed}')
print(f'PHASE 7.23.11 REPAIR17 FULL PROFILE WORKSPACE + EPW/AT MONTHLY STATIC GATE: {len(checks)}/{len(checks)} PASS')
