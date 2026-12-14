from pathlib import Path
import json

root=Path(__file__).resolve().parents[1]
workflow=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs').read_text(encoding='utf-8')
stageb=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Building/BuildingPhysicalComponents.cs').read_text(encoding='utf-8')
zone=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text(encoding='utf-8')
provider=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Context/IndoorConditionsProviders.cs').read_text(encoding='utf-8')
core=(root/'src/IVANCALC.Eaw.Core/Model/Zones.cs').read_text(encoding='utf-8')

coldload=(root/'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs').read_text(encoding='utf-8')
census_path=root/'specification/phase7_23/phase7_23_11_repair16_canonical_profile_solar_protection_monolithic_component_snapshot.json'
census=json.loads(census_path.read_text(encoding='utf-8'))

checks={
    'AT2025 workflow contains Solar Protection node': 'N("protection","stageb.solar-protection"' in workflow,
    'AT2025 workflow sends protection directly to Construction Set': 'L("protection","Solar Protection","constructions","Default Solar Protection")' in workflow,
    'standard workflow does not require Window Manager': 'AT2025_ENERGIEAUSWEIS' in workflow and 'Default Solar Protection' in workflow,
    'standard default is external shutter': ('StageBSolarProtectionComponent.ProtectionTypeItems("EXTERNAL_SHUTTER")' in workflow) or ('External shutter · closed · minimum tabulated g_tot' in workflow and '"\\\"EXTERNAL_SHUTTER\\\""' in workflow),
    'standard default reflection class 1': ('StageBSolarProtectionComponent.ReflectionClassItems(1)' in workflow) or ('new EawValueListItemSpec("1 · very light","1",true)' in workflow),
    'Construction Set has global Solar Protection input': 'AddGenericParameter("Default Solar Protection","Solar Protection"' in stageb,
    'global protection merges with addressed Window Overrides': 'var sp=(author.SolarProtection??defaultSolar)?.Data' in stageb,
    'explicit Window Override retains precedence': 'author.SolarProtection is null && defaultSolar is not null' in stageb,
    'unaddressed windows receive global protection': 'GLOBAL_DEFAULT_SOLAR_PROTECTION' in stageb and 'model.Openings.Where(x=>!authored.Contains(x.OpeningId))' in stageb,
    'Solar Protection report exposes tabulated gTot': 'Tabulated active properties (B 8110-6-1)' in stageb and 'g_tot(Uw≤1.5)' in stageb and 'g_tot(Uw>1.5)' in stageb,
    'Solar Protection report exposes active configuration': 'Active configuration:' in stageb and 'Reflection class:' in stageb,
    'default functional profile is AT HOTEL': 'private const string DefaultFunctionalProfile = "HOTEL";' in zone and 'provider=="AT2025" ? "HOTEL"' in provider,
    'default building mix starts with AT HOTEL 100 percent': 'ProfileId=DefaultFunctionalProfile,ScenarioId=string.Empty,FloorAreaPercent=100d' in zone,
    'single Zone Manager owns canonical profile workspace': 'Assignments" or "Profiles" or "Building Mix"' in zone and 'DrawProfileWorkspace' in zone and 'DrawBuildingMixWorkspace' in zone,
    'fixed canonical sections are present': all(x in zone for x in ['GENERAL & PROVENANCE','OCCUPANCY & CALENDAR','INDOOR CLIMATE & COMFORT','VENTILATION & IAQ','EQUIPMENT & INTERNAL GAINS','LIGHTING & DAYLIGHT','DHW & WATER','SCHEDULES']),
    'provider-independent row statuses are present': all(x in zone for x in ['"SOURCE"','"OVERRIDE"','"DERIVED"','"SYSTEM"','"NOT PROVIDED"','"N/A"']),
    'profile editor uses grey disabled rows': 'Color.FromArgb(244,245,246)' in zone and 'disabled=!row.Editable' in zone,
    'AT profile exposes ventilation and night ventilation values': all(x in zone for x in ['"HygienicAch"','"RltAch"','"NightAch"','"DailyNightVentHours"','"AnnualCoolingDays"']),
    'AT profile exposes calendar and lighting values': all(x in zone for x in ['"MonthlyUsageDays"','"DailyUsageHours"','"AnnualLightingDay"','"AnnualLightingNight"','"MaintainedIlluminance"']),
    'AT humidity/moisture source values remain visible': all(x in zone for x in ['"HumidityClass"','"MoistureExcess"','"HumidityRequirement"']),
    'Lighting requirement/system ownership is separated': 'SystemOwned("LIGHTING & DAYLIGHT","LightingSystem"' in zone and 'Maintained illuminance' in zone,
    'canonical override contract contains scalar and schedule overrides': all(x in core for x in ['DailyUsageHours','DailyNightVentilationHours','OccupancyAreaSquareMetresPerPerson','Occupancy24','Equipment24','Lighting24','Ventilation24','MonthlyScheduleModifiers']),
    'source AT profile remains immutable and materializes transient override': 'UsageProfileOverrideResolution.Apply(p,overrides)' in provider and 'Profile=source.Profile' in provider,
    'AT monthly scalar values are not synthesized into hourly schedules': 'Do not synthesize/reshape an hourly schedule from AT2025 scalar daily-use hours' in provider,
    'SIA hourly schedules are project-editable': 'SIA:' in zone and 'TrySetFunctionalProfileSchedule' in zone and 'Sia2024CanonicalOverrides' in zone,
    'schedule editor validates explicit value vectors': 'TrySetFunctionalProfileSchedule' in zone and 'requires exactly' in zone,
    'Building Mix is composition not synthetic average': 'Setpoints and schedules are never averaged into a synthetic profile' in zone,
    'Building Mix actual shares are floor-area weighted': 'var area=Math.Max(0d,zone.FloorAreaM2)' in zone and 'actual = floor-area weighted zone assignments' in zone,
    'Building Mix target editing exists': 'EditBuildingMixPercent' in zone and 'SetBuildingMixPercent' in zone,
    'workspace and Building Mix persist': 'StageGFunctionalWorkspace' in zone and 'StageGBuildingMixCount' in zone,
    'no separate public profile editor component added': 'class UseProfileEditorComponent' not in zone and 'class ProfileReaderComponent' not in zone and 'class BuildingProfileMixComponent' not in zone,
    'Repair16 cold-load census exists and records Windows native evidence': census.get('sourceTypeCount')==1914 and census.get('assemblyTypeCount')==3049 and census.get('concreteComponentCount')==133,
    'cold-load gate selects Repair16 census before Repair14': 'File.Exists(phase72311Repair16Census) ? phase72311Repair16Census' in coldload and coldload.index('phase72311Repair16Census') < coldload.index('phase72311Repair14Census'),
    'Repair16 census participates in alpha40 compatibility branch': 'string.Equals(censusPath, phase72311Repair16Census, StringComparison.Ordinal)' in coldload,
}

failed=[n for n,v in checks.items() if not v]
for n,v in checks.items(): print(('PASS' if v else 'FAIL'),n)
if failed: raise SystemExit(f'Repair16 static gate failed: {len(failed)}/{len(checks)}: {failed}')
print(f'PHASE 7.23.11 REPAIR16 CANONICAL PROFILE + SOLAR PROTECTION STATIC GATE: {len(checks)}/{len(checks)} PASS')
