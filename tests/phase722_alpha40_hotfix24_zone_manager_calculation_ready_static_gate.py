from pathlib import Path
import hashlib,re
ROOT=Path(__file__).resolve().parents[1]
def txt(p): return (ROOT/p).read_text(encoding='utf-8')
comp=txt('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs')
epb=txt('src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs')
runtime=txt('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs')
contracts=txt('src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs')
engine=(ROOT/'src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs').read_bytes()
checks={
'zone manager compact model+preview+renewables inputs': 'p.AddGenericParameter("Building Model","Model"' in comp and 'p.AddBooleanParameter("Preview","Preview"' in comp and 'p.AddGenericParameter("Solar Thermal","Solar Thermal"' in comp and 'p.AddGenericParameter("Photovoltaic","Photovoltaic"' in comp and 'Optional Zone Assignments plan' not in comp and '"Selection Name","Name"' not in comp,
'view is internal UI': 'internal void SetView(string view)' in comp and '_viewButton' in comp and 'ScheduleValueList(document,this,2,"View"' not in comp,
'internal filter modes': all(x in comp for x in ['"All"', '"Assigned"', '"Using Default"', '"Unresolved"', '"Current View"', '"Functional"', '"Systems"']) and 'SetFilterMode' in comp and 'SetFilterScope' in comp,
'visible all none invert': 'SelectAllVisible()' in comp and 'ClearPicked()' in comp and 'InvertVisible()' in comp,
'mandatory default sets': 'DefaultSetName = "Default"' in comp and 'EnsureDefaults()' in comp and 'IsDefault' in comp,
'functional default residential': 'DefaultFunctionalProfile = "WG_1_2"' in comp,
'systems defaults': all(x in comp for x in ['DefaultHeating = "DISTRICT_HEATING"','DefaultCooling = "WATER_COOLED_CENTRAL_COMPRESSION"','DefaultVentilation = "NATURAL"','DefaultDhwUi = "SAME_AS_HEATING"']),
'default cannot delete or rename': 'a is null||a.IsDefault' in comp and 'string.Equals(name,DefaultSetName,StringComparison.OrdinalIgnoreCase)' in comp,
'zone manager uses common resolver': 'StageGZoneAssignmentRuntime.Resolve(_model,defaultIndoor,defaultSystems' in comp,
'zone manager outputs plan': 'p.AddGenericParameter("Assignment Plan","Assignment Plan"' in comp and 'da.SetData(11,_plan)' in comp,
'plan owns systems': 'public EawBuildingSystems? Systems { get; init; }' in contracts and 'Systems = systems' in runtime,
'plan fingerprint includes systems': 'Systems = systems.ValueFingerprint' in runtime,
'dhw same-as-heating follows resolved heating': 'MaterializeDhwSameAsHeating' in runtime and 'DHW=SAME_AS_HEATING follows the final resolved per-zone Heating ownership' in runtime,
'epb exact four inputs': all(x in epb for x in ['p.AddGenericParameter("Climate", "Climate"','p.AddGenericParameter("Building Model", "Building Model"','p.AddGenericParameter("Constructions", "Constructions"','p.AddGenericParameter("Assignment Plan", "Assignment Plan"']) and 'p.AddGenericParameter("Indoor Conditions"' not in epb and 'p.AddGenericParameter("Systems", "Systems"' not in epb,
'epb canonical input order retained': all(x in epb for x in ['var native0 = Unwrap(EawDataAccess.Object(da, 0))','var native1 = Unwrap(EawDataAccess.Object(da, 1))','var native2 = Unwrap(EawDataAccess.Object(da, 2))','var native3 = Unwrap(EawDataAccess.Object(da, 3))','if (native1 is BuildingModelSnapshot canonicalModel)','construction = native2 as EawConstructionAssignment','plan = RequireCalculationReadyPlan(native3, buildingModel)']),
'epb consumes plan systems': 'resolvedTechnicalSystems = plan.Systems' in epb and 'ValidateExplicitMap(buildingModel, plan.IndoorConditionsByZoneId)' in epb,
'advanced zone assignments demoted': 'class ZoneAssignmentsComponent' in comp and 'public override GH_Exposure Exposure=>GH_Exposure.secondary;' in comp,
'viewport contextual legend': 'DrawViewportLegend(args)' in comp and 'Draw2dRectangle' in comp and 'Draw2dText($"Zone Manager · {_view}"' in comp,
'canvas legend removed': 'RenderLegend(' not in comp and 'LEGEND · {_owner.ViewName}' not in comp,
'horizontal resize': '_resizing' in comp and '_panelWidth' in comp and '_resizeHandle' in comp,
'adaptive right table': 'var rightWidth = _panel.Right - rightX - 24' in comp and 'var zoneWidth = Math.Max' in comp and 'var setWidth = Math.Max' in comp,
'system set chips': 'SystemSetChipsFor' in comp and ' · +{custom.Length-2}' in comp,
'hover full-set tooltip': '_hoverZoneId' in comp and 'RowSetTooltip' in comp and 'Brushes.LightYellow' in comp,
'no illegal repair1 declarator':'var col=i%2,row=i/2' not in comp,
'buildingcreator unchanged':hashlib.sha256(engine).hexdigest()=='b61730da72b85e6457b1fe9ef607de086a7abf60482aeac8312afbf4014539ab',
}
for k,v in checks.items(): print(('PASS ' if v else 'FAIL ')+k)
bad=[k for k,v in checks.items() if not v]
if bad: raise SystemExit('HOTFIX24 STATIC GATE FAIL: '+', '.join(bad))
print(f'HOTFIX24 STATIC GATE PASS: {len(checks)}/{len(checks)}')
