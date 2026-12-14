from pathlib import Path
import hashlib
ROOT=Path(__file__).resolve().parents[1]
def t(p): return (ROOT/p).read_text(encoding='utf-8')
comp=t('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs')
epb=t('src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs')
stageg=t('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageG1.Tests/Program.cs')
stageh=t('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageH.Tests/Program.cs')
engine=(ROOT/'src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs').read_bytes()
checks={
'default deactivation is not auto-reversed': '_activeSetName??=DefaultSetName' not in comp and '_activeSystemSetName??=DefaultSetName' not in comp and 'DeactivateActiveSet(){if(IsSystemMode)_activeSystemSetName=null;else _activeSetName=null;' in comp,
'default fallback remains virtual': 'SynchronizeVirtualDefaults' in comp and 'x=>x.IsDefault' in comp,
'binding panel moved below deactivate row': '_panel.Y + 240' in comp and '_panel.Y + 274' in comp and 'ACTIVE FUNCTIONAL BINDING' in comp and 'ACTIVE SYSTEM BINDING' in comp,
'panel enlarged for DHW row': 'private const float MinPanelHeight = 480f;' in comp and '_dhw = new RectangleF(left, y + 80, width, 18);' in comp,
'set viewport has independent scrollbar': all(x in comp for x in ['_setViewport','_setScrollUp','_setScrollDown','_setScrollTrack','_setScrollThumb','_setScrollOffset','ScrollSets']),
'set scrollbar supports thumb drag': '_draggingSetThumb' in comp and '_setScrollTrack.Height - _setScrollThumb.Height' in comp and 'DragSetThumb' in comp,
'set list wheel is independent': '_setViewport.Contains(canvasPoint)' in comp and 'ScrollSets(_hookedCanvas' in comp,
'newly active set is kept visible': 'EnsureActiveSetVisible' in comp and 'activeIndex >= _setScrollOffset + VisibleSetRowCount' in comp and 'activeIndex - VisibleSetRowCount + 1' in comp,
'zone table retains independent scroll': '_scrollOffset' in comp and 'private void Scroll(GH_Canvas canvas, int delta)' in comp,
'dhw persisted in system default state': 'public string Dhw { get; set; } = "INHERIT";' in comp and 'StageGSystemSet{i}Dhw' in comp,
'dhw default selector exposed': 'DHW: {Trim(StageGPhysicalSystemUiCatalog.Human(binding.Value.Dhw), 27)}' in comp and 'Same as heating' in comp and 'Not installed' in comp,
'dhw shared canonical mapping retained': 'DefaultDhwCanonical = "SHARED_HEATING_GENERATOR"' in comp and 'token is "SAME_AS_HEATING" or "SHARED_HEATING_GENERATOR"' in comp,
'heating off cascades impossible shared DHW off': 'StageDSystemPresetCatalog.IsNotInstalled(token)&&StageDSystemPresetCatalog.Normalize(a.Dhw)=="SAME_AS_HEATING"' in comp and 'a.Dhw="NOT_INSTALLED"' in comp,
'cannot select same-as-heating while heating off': 'token=="SAME_AS_HEATING"&&StageDSystemPresetCatalog.IsNotInstalled(a.Heating)' in comp,
'zone manager accepts solar thermal': 'p.AddGenericParameter("Solar Thermal","Solar Thermal"' in comp and 'ContractList<EawSolarThermalSystem>(da,2)' in comp,
'zone manager accepts photovoltaic': 'p.AddGenericParameter("Photovoltaic","Photovoltaic"' in comp and 'ContractList<EawPhotovoltaicSystem>(da,3)' in comp,
'renewables flow into default systems': 'SolarThermal=solarThermal' in comp and 'Photovoltaic=photovoltaic' in comp,
'renewable placeholder fails closed': 'EAW-STAGEG-MANAGER-023' in comp,
'epb public contract remains four canonical inputs': all(x in epb for x in ['p.AddGenericParameter("Climate", "Climate"','p.AddGenericParameter("Building Model", "Building Model"','p.AddGenericParameter("Constructions", "Constructions"','p.AddGenericParameter("Assignment Plan", "Assignment Plan"']),
'epb legacy four-wire migration is explicit': 'EAW-STAGEC-MODEL-MIGRATION-001' in epb and 'pre-Hotfix24 visible wire order' in epb,
'epb legacy migration requires typed four-wire pattern': all(x in epb for x in ['native0 is BuildingModelSnapshot legacyModel','native1 is EawConstructionAssignment legacyConstruction','native3 is EawZoneAssignmentPlan legacyPlan']),
'epb mismatch error reports actual types': 'EPB Model input contract mismatch. Expected Climate -> Building Model -> Constructions -> Assignment Plan' in epb,
'runtime regression covers deactivate': 'Deactivate active set keeps Functional Default unselected' in stageg,
'runtime regression covers no-heating DHW cascade': 'Heating NOT_INSTALLED cascades Default DHW away from SAME_AS_HEATING' in stageg,
'runtime regression covers renewables': 'Zone Manager Assignment Plan carries Solar Thermal and Photovoltaic inputs' in stageg,
'runtime regression covers EPB migration': 'EPB Model migrates historical 4-wire order with Assignment Plan' in stageh,
'buildingcreator unchanged': hashlib.sha256(engine).hexdigest()=='b61730da72b85e6457b1fe9ef607de086a7abf60482aeac8312afbf4014539ab',
}
for k,v in checks.items(): print(('PASS ' if v else 'FAIL ')+k)
bad=[k for k,v in checks.items() if not v]
if bad: raise SystemExit('HOTFIX25 STATIC GATE FAIL: '+', '.join(bad))
print(f'HOTFIX25 STATIC GATE PASS: {len(checks)}/{len(checks)}')
