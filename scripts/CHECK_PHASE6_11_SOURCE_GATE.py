#!/usr/bin/env python3
from pathlib import Path
import hashlib, json, re, sys, xml.etree.ElementTree as ET
ROOT=Path(__file__).resolve().parents[1]
PASS=[]; FAIL=[]
def txt(rel):
 p=ROOT/rel
 if not p.is_file(): FAIL.append(f'missing {rel}'); return ''
 return p.read_text(encoding='utf-8')
def req(name, cond, detail=''):
 (PASS if cond else FAIL).append(name + (f' — {detail}' if detail else ''))
def contains(rel,*needles):
 s=txt(rel)
 for n in needles: req(f'{rel}: {n}', n in s)
def balanced(s):
 # coarse lexical balance; remove comments and string literals sufficiently for regression gating
 x=re.sub(r'/\*.*?\*/','',s,flags=re.S); x=re.sub(r'//.*','',x)
 x=re.sub(r'@?"(?:""|\\.|[^"\\])*"','""',x); x=re.sub(r"'(?:\\.|[^'\\])'","''",x)
 st=[]; pairs={')':'(',']':'[','}':'{'}
 for c in x:
  if c in '([{': st.append(c)
  elif c in ')]}':
   if not st or st.pop()!=pairs[c]: return False
 return not st

# Release/version identity
contains('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawGrasshopperRuntimeInfo.cs','0.6.0-alpha.94-phase6.11-hotfix1-infiltration-battery-zero-chart-compile-fix')
contains('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj','<Version>0.6.0-alpha.94</Version>','<FileVersion>0.6.0.94</FileVersion>')
contains('src/IVANCALC.Eaw.BuildingCreator.Core/ModelContracts.cs','0.1.0-alpha.10')
contains('src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs','0.1.0-alpha.10')

# Curved geometry: exact calc remains, preview is host-once + local-normal, and band crossing is allowed.
geo=txt('src/IVANCALC.Eaw.BuildingCreator.Rhino/GeometryAlgorithms.cs')
for n in ['FindTrimAwareUvPatch','CreateTrimAwareFacePatch','TrimAwareIsoCurve','face.Split(cutters','TryMapBrepToUvRect','actualRect','estimate.BandCoverage < 0.20','correctedEstimate.BandCoverage >= 0.20']:
 req('curved window: '+n,n in geo)
req('curved window: no expensive BrepBrep loop in finalist search','Intersection.BrepBrep' not in geo[geo.find('private static Brep? FindTrimAwareUvPatch'):geo.find('private static double UvCellNormalSpreadDegrees')])
preview=txt('src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs')
for n in ['result.BoundaryGeometry.TryGetValue(boundary.BoundaryId','LocalHostNormal(hostGeometry, preview)','starburst/honeycomb artefacts']:
 req('curved preview: '+n,n in preview)
req('curved preview: old exact-fragment preview loop removed','surfaceById' not in preview[preview.find('private void BuildPreview'):preview.find('private static Color BoundaryColor')])

# Physics cooled auto toggle
physics=txt('src/IVANCALC.Eaw.Grasshopper/Components/Building/BuildingPhysicsPresetComponent.cs')
for n in ['"Auto Cooled"','"Auto C"','Cooled (manual)','var autoCooled =','profiles.Select(x => x.CoolingSetpointCelsius.HasValue)','(auto)']:
 req('physics auto cooled: '+n,n in physics)

# H5056 profile source-eligibility = family, not exact validation fixture ID.
h56=txt('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCalculator.cs')
req('H5056 profile routing: group guard present','profile.Group != metadata.IntendedUsageGroup' in h56)
req('H5056 profile routing: exact profile-id guard removed','profile.Id != metadata.IntendedUsageProfileId' not in h56)
for id in ['WG_3_9','EDUCATION','HOSPITAL','HOME','HOTEL','RESTAURANT','EVENT','SPORTS','RETAIL']:
 req('H5056 profile regression: '+id,id in txt('tests/IVANCALC.Eaw.H5056.Validation.Tests/Program.cs'))

# Summer RLT fans retain ventilation provenance in cooling route.
h58=txt('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058CoolingCalculator.cs')
for n in ['ventilationFanElectricity = finalLedger.MonthlyAirTransportCoolingElectricity','H5050EnergyUse.Ventilation','ventilationFanElectricity']:
 req('H5058 fan provenance: '+n,n in h58)

# Heat/cooling chart closure and heat-loss clarification.
charts=txt('src/IVANCALC.Eaw.Grasshopper/Components/Results/EnergyChartsComponent.cs')
for n in ['Utilization / thermal-storage balance','residual[month] = -baseSeries.Sum','Useful cooling demand", Neg','Fan electricity is never mixed into Heat Loss']:
 req('heat balance: '+n,n in charts)

# Numeric labels: dynamic, no backing rectangle, contrast halo.
for n in ['sizePt >= 4.5f','luminance =','No backing rectangle','DrawSegmentValue(g,rect,v,f,text,segmentColor)']:
 req('chart labels: '+n,n in charts)
labelblock=charts[charts.find('private static void DrawSegmentValue'):charts.find('private static string FormatDataLabel')]
req('chart labels: no opaque rectangle fill','FillRectangle' not in labelblock)

# PV diagram: two outlines, closed PV partition, honest battery semantics.
for n in ['Building electricity demand (outline)','PV generation (outline)','PV direct self-consumption','PV charged to battery','PV grid out','PV curtailed / unallocated','IsPvFlowDiagram: true','Math.Clamp']:
 req('PV chart: '+n,n in charts)
req('PV chart: no battery loss double counted as generation slice','(batteryLoss, "Battery conversion losses")' not in charts)
phase46=txt('src/IVANCALC.Eaw.Grasshopper/Runtime/Reporting/ResultPresentationComponentRuntime.cs')
for n in ['Automatic battery capacity is intentionally zero/not declared','EawBatterySystem? defaultBattery = null','chart fields remain zero']:
 req('battery preset zero: '+n,n in phase46)
req('battery preset zero: no automatic 1 kWh/kWp declaration','var capacity = pvPeakPower; // 1 kWh usable capacity / kWp PV' not in phase46)
phase44=txt('src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs')
for n in ['BatteryUsableCapacity','BatteryChargeTechnical','BatteryDischargeTechnical','BatteryLossTechnical','BatteryUsableCapacity']:
 req('battery result honesty: '+n,n in phase44)

# Infiltration is a separate chart/result field and is not double-counted.
contracts=txt('src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs')
for n in ['InfiltrationTransmissionHeating','InfiltrationTransmissionCooling']:
 req('infiltration contract: '+n,n in contracts)
phase44=txt('src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs')
for n in ['explicitInfiltrationIncluded','qVentOnlyH','qInfH','Subtract(heat.VentilationHeatTransferHeating.ToArray(), qInfH)']:
 req('infiltration decomposition: '+n,n in phase44)
for n in ['S("Infiltration", Neg(Sum(x=>x.InfiltrationTransmissionHeating))','"Ventilation","Infiltration"']:
 req('infiltration charts: '+n,n in charts)

# Native Windows compile regression: PV branch locals must not shadow later locals.
for n in ['var pvLegendBottom=','var pvPlotTop=','var pvPlot=']:
 req('chart native compile shadow fix: '+n,n in charts)

# Environmental + summary readability.
for n in ['PV SCR — Self-consumption ratio','PV SSR — Self-sufficiency ratio','Math.Clamp(100.0','CO₂e uncompensated','CO₂e offset by PV']:
 req('environment: '+n,n in charts)
for n in ['HWB — Heating demand / Heizwärmebedarf','EEB — Final energy demand / Endenergiebedarf','PEBnr — Non-renewable primary energy','How to read these indicators']:
 req('summary readability: '+n,n in charts)

# Workflow no Scenario/Summary; carrier/service chart exists.
workflow=txt('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs')
req('workflow: standard count 9','public const int StandardComponentCount = 9;' in workflow)
nodeblock=workflow[workflow.find('private static readonly Node[] Nodes'):workflow.find('private static readonly Link[] Links')]
req('workflow: Scenario absent','eaw.result.scenario-selector' not in nodeblock)
req('workflow: Summary absent','eaw.result.summary' not in nodeblock)
for n in ['Energy Carrier by Service','BuildCarrierByService']:
 req('carrier/service chart: '+n,n in charts)

# Frozen Phase-4 contract bytes remain unchanged even though release runtime advances.
names=sorted(['grasshopper_clean_runtime_policy_v1.json','grasshopper_component_contract_v1.json','grasshopper_enum_contract_v1.json','grasshopper_serialization_contract_v1.json','grasshopper_typed_goo_contract_v1.json'])
h=hashlib.sha256()
for name in names:
 h.update(name.encode());h.update(b'\0');h.update((ROOT/'specification/phase4'/name).read_bytes())
fp=h.hexdigest(); runtime=txt('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawGrasshopperRuntimeInfo.cs')
m=re.search(r'CoreContractFingerprint = "([0-9a-f]{64})"',runtime)
req('frozen Grasshopper contract fingerprint',m is not None and m.group(1)==fp,fp)

# Parse/build-shape gates.
jsons=list((ROOT/'specification').rglob('*.json')); ok=True
for p in jsons:
 try:json.loads(p.read_text())
 except Exception as e:ok=False;FAIL.append(f'JSON {p.relative_to(ROOT)}: {e}')
req('all specification JSON parses',ok,str(len(jsons)))
try: ET.parse(ROOT/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'); req('Grasshopper csproj XML parses',True)
except Exception as e:req('Grasshopper csproj XML parses',False,str(e))
req('source gate delegates C# syntax to compiler gates', True)

print('PHASE 6.11 SOURCE GATE')
print('PASS checks:',len(PASS))
if FAIL:
 print('FAIL checks:',len(FAIL)); [print(' FAIL',x) for x in FAIL]; sys.exit(1)
print('Status: PASS')
