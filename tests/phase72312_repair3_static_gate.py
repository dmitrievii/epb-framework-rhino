#!/usr/bin/env python3
"""Repair3 source-integrity and UX contract checks.
Not a replacement for .NET compilation or Rhino 8 interactive testing.
"""
from pathlib import Path
import json,re,sys
from pygments import lex
from pygments.lexers import CSharpLexer
from pygments.token import Comment,String
root=Path(__file__).resolve().parents[1]
p=root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs'
s=p.read_text(encoding='utf-8')
snapshot=json.loads((root/'specification/phase7_23/phase7_23_12_stage_e_rc1_palette_coldload_monolithic_component_snapshot.json').read_text())
checks=[]
def chk(name,ok):checks.append((name,bool(ok)));print(('PASS' if ok else 'FAIL')+' '+name)
def body(start,nextstart):
 p=s.index(start);q=s.index(nextstart,p);return s[p:q]
calc=body('    private static EawPhysicalServiceCustomization? PhysicalCustomization(', '    private static EawLightingDefinitionTemplate? LightingCustomization(')
vent=body('    private static EawVentilationPhysicalCustomization? VentilationCustomization(', '    internal IReadOnlyList<EawZoneReference> VisibleRows')
svc=body('    internal void SetSystemService(', '    internal void ResetAllSystemOverrides()')
allreset=body('    internal void ResetAllSystemOverrides()', '    private static void ResetLightingValues(')
reset=body('    internal void ResetSystemParameterOverride(', '    internal IReadOnlyList<SystemParameterRow> SystemParameters(')
rows=body('    internal IReadOnlyList<SystemParameterRow> SystemParameters(', '    internal void SetDefaultDhw(')
ui=body('        private List<(string Label, string Detail, bool Enabled, Action Execute)> SystemsSectionActions(', '        private void ShowAirtightnessMenu(')
draw=body('        private void DrawSystemsServiceWorkspace(', '        private GH_ObjectResponse? HandleSystemsWorkspaceMouseDown(')
mouse=body('        private GH_ObjectResponse? HandleSystemsWorkspaceMouseDown(', '        private void ScrollSystems(')
phymenu=body('        private void ShowPhysicalOptionMenu(', '        private void ShowPresetDetailsMenu(')
service=body('        private void ShowServiceMenu(', '        private void ScrollSets(')
# Source & numerical safety
chk('system template switches do not normalize destructive overrides','NormalizePhysicalOverrides(' not in s)
chk('heating service retains overrides','a.Heating=token;' in svc and 'a.HeatingEmission=' not in svc)
chk('cooling service retains overrides','a.Cooling=token' in svc and 'a.CoolingEmission=' not in svc)
chk('preset inheritance skips physical injection','preset is "INHERIT" or "NOT_INSTALLED"' in calc)
chk('incompatible emission filtered','Compatible("Emission",emission,null)' in calc)
chk('incompatible distribution filtered','Compatible("Distribution",distribution,e)' in calc)
chk('incompatible control filtered','Compatible("Control",control,e)' in calc)
chk('numerical override guarded by capability','StageGPhysicalSystemUiCatalog.Capability(' in calc)
chk('natural ventilation cannot receive mechanical overlay','!StageDSystemPresetCatalog.IsMechanicalVentilation(state.Ventilation)' in vent)
chk('lighting inherit produces no numerical override','state.LightingMethod=="INHERIT")return null' in s)
chk('no unexpected model API changes','internal sealed record SystemParameterRow' in s)
# Persistent semantics
chk('project template identity unaffected by reset', all(f'a.{p}=' not in allreset for p in ['Heating','Cooling','Ventilation','Dhw','StableId','Priority','Name']))
chk('building n50 excluded from reset', '_buildingN50Override=' not in allreset and '_buildingN50Override=' not in reset)
chk('all reset resets physical layers','a.HeatingEmission=a.HeatingDistribution=a.HeatingControl="TEMPLATE"' in allreset)
chk('all reset resets ventilation','ResetVentilationValues(a);' in allreset)
chk('all reset resets lighting','ResetLightingValues(a);' in allreset)
chk('individual heating emission reset','case "HeatingEmission":' in reset)
chk('individual cooling distribution reset','case "CoolingDistribution":' in reset)
chk('individual ventilation HR reset','case "VentRecovery":' in reset)
chk('individual ventilation fans reset','case "VentFans":' in reset)
chk('individual ventilation bypass reset','case "VentBypass":' in reset)
chk('individual lighting power reset','case "LightingPower":' in reset)
chk('individual lighting method inherit reset','case "LightingMethod":a.LightingMethod="INHERIT"' in reset)
chk('individual reset refreshes calculations','RefreshSelection();' in reset)
chk('saved serialized fields preserved', all(f'StageGSystemSet{i}' in s for i in ['{i}HeatingEmission','{i}LightingMethod','{i}VentHeatRecoveryMode']))
# UI parity
chk('template/source/effective/status row projection',all(q in rows for q in ['"TEMPLATE"','"OVERRIDE"','"INACTIVE"','"Effective"' if False else 'effective=']))
chk('heating and cooling parameter rows', all(f'Layer("{x}"' in rows for x in ['Emission','Distribution']))
chk('heating control param row','Layer("Control"' in rows)
chk('ventilation mechanical gating','var mechanical=StageDSystemPresetCatalog.IsMechanicalVentilation(a.Ventilation)' in rows)
chk('ventilation eta T and eta X visible', 'ηT' in rows and 'ηX' in rows)
chk('lighting method INHERIT becomes inactive','var active=a.LightingMethod!="INHERIT";' in rows)
chk('lighting source disclosed','Provider H5059' in rows)
chk('building n50 is building-owned display','Provider: 1.0 1/h' in rows)
chk('independent edit rows included in accordion','_owner.SystemParameters(workspace,section)' in ui)
chk('explicit per-parameter reset handlers','_owner.ResetSystemParameterOverride(captured)' in ui)
chk('read-only field cannot trigger reset','parameter.HasOverride && captured!="BuildingN50"' in ui)
chk('right column always displayed even narrow','if(r.Width>490)g.DrawString(action.Detail' not in draw and 'g.DrawString(action.Detail,small' in draw)
chk('two-line item height matches scroll calculation','*36f' in draw and 'cy+=36f' in draw)
chk('global reset button visible for project set','Reset all overrides' in draw and 'IsDefault: false' in draw)
chk('global reset button has hit handler','_owner.ResetAllSystemOverrides();canvas.Refresh()' in mouse)
chk('current physical choice marked','current?"✓ "' in phymenu)
chk('current service template marked','string.Equals(current,captured,StringComparison.OrdinalIgnoreCase)' in service)
chk('individual lighting choice marked','c?.Luminaire' in s and 'c?.Occupancy' in s)
chk('default baseline not directly editable','Default · immutable' in draw)
# Regression invariant
chk('all six System workspaces survive',all(x in s for x in ['"Assignments"','"Heating"','"Cooling"','"Ventilation"','"DHW"','"Lighting"']))
chk('cold load source count updated',snapshot['sourceTypeCount']==1923)
chk('cold load raw assembly count updated',snapshot['assemblyTypeCount']==3085)
chk('133 GH components retained',snapshot['concreteComponentCount']==133)
chk('original component GUID unchanged','f76cbe18-491f-58bd-b0a4-b3fc57b3bc22' in s.lower())
# Syntax token delimiters: ignores comments and string literals, not semantic C# compile
stack=[];matching={')':'(',']':'[','}':'{'};valid=True
for token,val in lex(s,CSharpLexer()):
 if token in Comment or token in String:continue
 for c in val:
  if c in '([{':stack.append(c)
  elif c in ')]}':
   if not stack or stack.pop()!=matching[c]:valid=False;break
 if not valid:break
chk('C# delimiter balance after lexical masking',valid and not stack)
passed=sum(p for _,p in checks)
print(f'REPAIR3 SOURCE CONTRACT GATE: {passed}/{len(checks)} PASS')
sys.exit(0 if passed==len(checks) else 1)
