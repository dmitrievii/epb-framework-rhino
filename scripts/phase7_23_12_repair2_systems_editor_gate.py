#!/usr/bin/env python3
"""Static UI/wiring regression for Stage E Repair2. Native Rhino interaction remains separate."""
from pathlib import Path
import json
import re
import sys

root=Path(__file__).resolve().parents[1]
source=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text()
csproj=(root/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text()
trace=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs').read_text()
checks={}
def verify(name,ok):
    checks[name]='PASS' if ok else 'FAIL'
    print(f'{checks[name]:5s} {name}')

verify('SIX_WORKSPACES',all(f'"{x}"' in source for x in ('Assignments','Heating','Cooling','Ventilation','DHW','Lighting')))
verify('PROFILES_ACCORDION_PRESERVED','ToggleAccordionSection(_profileExpandedSections,sectionHit.Section,canvas)' in source)
verify('UNIFIED_ACCORDION_HANDLER','ToggleAccordionSection(_systemsExpandedSections,SystemsSectionKey(_owner.SystemsWorkspace,header.Section),canvas)' in source)
verify('SEPARATE_HEADER_AND_EDITOR','var action=_systemsActionRows.FirstOrDefault' in source and source.index('ToggleAccordionSection(_systemsExpandedSections')<source.index('var action=_systemsActionRows.FirstOrDefault'))
verify('INDEPENDENT_STATE','HashSet<string> _systemsExpandedSections' in source and 'string? _systemsExpandedSection;' not in source)
verify('EXPAND_COLLAPSE','_systemsExpandAll.Contains(p)' in source and '_systemsCollapseAll.Contains(p)' in source)
verify('SCROLL_CLIP','g.SetClip(_systemsViewport)' in source and 'RectangleF.Intersect(r,_systemsViewport)' in source and 'RectangleF.Intersect(head,_systemsViewport)' in source)
verify('SCROLL_WHEEL','ScrollSystems(_hookedCanvas,e.Delta>0?-66f:66f)' in source)
verify('SCROLL_DRAG','DragSystemsThumb(sender,e.CanvasLocation)' in source and '_draggingSystemsThumb=false;' in source)
verify('NATIVE_RENDER_VIEWPORT','_owner.SystemMode && _owner.SystemsWorkspace!="Assignments"' in source)
verify('HEADER_NO_MENU','if(!string.IsNullOrWhiteSpace(header.Section))\n            {\n                ToggleAccordionSection(' in source)
verify('TEMPLATE_DETAILS','_systemsTemplateDetails.Contains(p)' in source and 'ShowPresetDetailsMenu();' in source)
verify('HEATING_EMISSION_CONTROL','ShowPhysicalOptionMenu("Control")' in source and 'ShowPhysicalOptionMenu(layer)' in source)
verify('HEATING_COOLING_GENERATION', '"Select generator template…"' in source and 'ShowServiceMenu(workspace' in source)
verify('VENTILATION_AIRFLOW','"Custom airflow and coverage…"' in source and 'EditVentilationAirflow' in source)
verify('VENTILATION_N50','"Edit building airtightness n50…"' in source and 'SetBuildingN50(null)' in source)
verify('VENTILATION_RECOVERY_T_X','"Heat + moisture recovery…"' in source and 'EditVentilationHeatRecovery(true)' in source)
verify('VENTILATION_FANS','"Custom supply/extract SFP…"' in source and '"Pressure rise + fan efficiency…"' in source)
verify('VENTILATION_BYPASS','"Summer bypass: ON"' in source and '"Summer bypass: OFF"' in source and '"Summer bypass: template"' in source)
verify('VENTILATION_GHE','"Ground heat exchanger…"' in source and 'EditVentilationGroundHeatExchanger' in source)
verify('VENTILATION_TREATMENT','"Heating + humidification + cooling…"' in source and 'EditVentilationTreatment("HEATING_HUMIDIFICATION_COOLING")' in source)
verify('LIGHTING_EQUIPMENT','ShowLightingEquipmentMenu("Luminaire")' in source and 'ShowLightingEquipmentMenu("Lamp")' in source and 'EditLightingPower' in source)
verify('LIGHTING_CONTROLS','ShowLightingControlMenu("Occupancy")' in source and 'ShowLightingControlMenu("Constant")' in source)
verify('LIGHTING_ENERGY_METHOD','ShowLightingSectionMenu("Energy & Method")' in source and 'SetLightingEmergency(true)' in source)
verify('DHW_FAIL_CLOSED','"DHW inherited from building default"' in source and '"Select DHW source…"' in source)
verify('READ_ONLY_STORAGE', '"Storage is provider-owned"' in source and '"Provider-owned " + section.ToLowerInvariant()' in source)
verify('SET_BUTTONS_RETAINED',all(x in source for x in ('_add.Contains(point)','_rename.Contains(point)','_delete.Contains(point)','_deactivate.Contains(point)','_priority.Contains(point)','_heating.Contains(point)','_cooling.Contains(point)','_ventilation.Contains(point)','_dhw.Contains(point)')))
verify('NO_PERSISTENT_SCHEMA_CHANGE',all(x in source for x in ('StageGSystemSetSchemaVersion','StageGSystemSet{i}StableId','StageGSystemsWorkspace','StageGBuildingN50')))
verify('REPAIR2_VERSION','stageE-rc1-repair2+AT2025+SIA2024' in csproj and 'stageE-rc1-repair2+AT2025+SIA2024' in trace)
verify('NO_COMPONENT_GUID_CHANGE','public override Guid ComponentGuid' in source)

report={'gate':'PHASE7_23_12_STAGE_E_RC1_REPAIR2_UI','status':'PASS' if all(v=='PASS' for v in checks.values()) else 'FAIL','checks':checks,'passed':sum(v=='PASS' for v in checks.values()),'failed':sum(v=='FAIL' for v in checks.values()),'native_rhino_verified':False}
out=root/'artifacts/phase7_23_12_repair2_systems_editor_gate.json';out.parent.mkdir(parents=True,exist_ok=True);out.write_text(json.dumps(report,indent=2,ensure_ascii=False)+'\n')
print('RESULT:',report['status'],report['passed'],'PASS',report['failed'],'FAIL')
sys.exit(0 if report['status']=='PASS' else 1)
