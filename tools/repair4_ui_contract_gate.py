#!/usr/bin/env python3
"""Static guard for Repair4 Systems UI (not a native Rhino or C# compiler test)."""
from pathlib import Path
import re,sys
root=Path(__file__).resolve().parents[1]
p=root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs'
c=root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Equipment/PhysicalSystemCustomizationRuntime.cs'
t=p.read_text(encoding='utf-8');catalog=c.read_text(encoding='utf-8')
checks={}
def ck(name,value): checks[name]=bool(value)
ck('Source H5056-2 emission/control catalog', 'H5056HeatingEmissionCatalog.Resolve(d.Preset)' in t)
ck('Source H5056-2 distribution catalog', 'H5056HeatingDistributionCatalog.Resolve(d.Preset)' in t)
ck('OIB source separated from H5056 installation', 'REFERENCE ONLY · OIB RL 6 §8.1' in t)
ck('Source template values presented', 'ResolvedHeatingBaseTemplate()' in t and 'source?.Control' in t)
ck('H5056 per-zone emitter coeff', 'H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre' in t)
ck('H5056 per-zone control coeff', 'H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre' in t)
ck('H5056 Table26 pipe formulas', all(x in t for x in ['7.5 + 0.048','0.10 × BF','0.35 surface / 0.70 radiator']))
ck('No fabricated numerical length', 'formulas shown, not fabricated lengths' in t)
ck('Single row action', 'EditSystemParameter(key)' in t)
ck('No duplicate edit-command in SystemsSectionActions', 'Edit emission technology' not in t[t.index('private List<(string Label, string Detail, bool Enabled, Action Execute)> SystemsSectionActions'):t.index('private void EditSystemParameter')])
ck('Heating/cooling selector routed', 'case "HeatingEmission":case "CoolingEmission"' in t and 'ShowPhysicalOptionMenu("Emission")' in t)
ck('Heating control selector routed', 'case "HeatingControl":ShowPhysicalOptionMenu("Control")' in t)
ck('Lighting selector routed', 'case "LightingLuminaire":ShowLightingEquipmentMenu("Luminaire")' in t)
ck('DHW remains read-only except installed source', 'no independent numeric editor' in t)
ck('Cooling storage no invented losses', 'Thermal storage losses not modelled' in t)
ck('System tabs six', all(re.search('"'+x+'"',t) for x in ['Assignments','Heating','Cooling','Ventilation','DHW','Lighting']))
ck('Accordion scrolling preserved', '_systemsScrollOffset' in t and '_systemsScrollThumb' in t)
ck('Native handler accepts explicit section', 'ShowVentilationSectionMenu(string? section = null)' in t)
ck('Templates no unspecified terminal', 'Terminal not specified by template' not in catalog)
ck('Heating source control not invented globally', 'H5056-2 control (depends on zone service preset)' in catalog)
ck('Reset all remains', 'ResetAllSystemOverrides' in t)
ck('Stable zone-manager GUID', 'f76cbe18-491f-58bd-b0a4-b3fc57b3bc22' in t)
ck('No new GH component classes', t.count('class ZoneManagerComponent')==1)
for k,v in checks.items(): print(('PASS' if v else 'FAIL'),k)
print(f"{sum(checks.values())}/{len(checks)} static checks")
sys.exit(0 if all(checks.values()) else 1)
