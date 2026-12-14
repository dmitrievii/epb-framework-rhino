#!/usr/bin/env python3
from pathlib import Path
import json, re, sys
root=Path(__file__).resolve().parents[1]
checks=[]
def c(ok,name):
    checks.append((bool(ok),name)); print(("PASS" if ok else "FAIL")+" | "+name)
def text(rel): return (root/rel).read_text(encoding='utf-8')

systems=text('src/IVANCALC.Eaw.Grasshopper/Components/Systems/SystemsComponent.cs')
adv=text('src/IVANCALC.Eaw.Grasshopper/Components/Systems/AdvancedTechnicalSystemComponents.cs')
ren=text('src/IVANCALC.Eaw.Grasshopper/Components/Systems/RenewableSystemComponents.cs')
mat=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/SystemPresetMaterializer.cs')
cat=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/SystemPresetCatalog.cs')
epb=text('src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs')
wf=text('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs')
reg=text('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/CanonicalComponents.cs')
all_components='\n'.join(p.read_text(encoding='utf-8') for p in (root/'src/IVANCALC.Eaw.Grasshopper/Components').glob('*.cs'))
hourly=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Identity/HourlySystemOwnershipAdapter.cs')
phase46=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Reporting/ResultPresentationComponentRuntime.cs')
phase43=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs')
proj=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
tests=text('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageD.Tests/Program.cs')
snapshot=json.loads(text('specification/phase7_22/stage_d_public_component_snapshot.json'))
mono_snapshot=json.loads(text('specification/phase7_22/stage_d_monolithic_component_snapshot.json'))

c('class StageDSystemsComponent' in systems and 'GH_Exposure.primary' in systems,'one canonical Systems production component')
for name in ['"Heating"','"Cooling"','"Ventilation"','"DHW"','"Solar Thermal"','"Photovoltaic"']:
    c(name in systems,f'Systems input present {name}')
c('Carrier' not in systems.split('RegisterInputParams')[1].split('RegisterOutputParams')[0],'Systems has no independent carrier input')
c('SHARED_HEATING_GENERATOR' in systems and 'SHARED_HEATING_GENERATOR' in cat,'DHW shared-heating-generator preset source-registered')
c('EN 16798' not in systems,'Systems has no EN 16798 requirement fallback')

for cls in ['StageDHeatingAssemblerComponent','StageDDhwAssemblerComponent','StageDCoolingGeneratorComponent','StageDCoolingAssemblerComponent']:
    c(('class '+cls) in adv,f'advanced canonical component exists {cls}')
c('Energy Carrier' not in adv[adv.index('class StageDCoolingGeneratorComponent'):adv.index('class StageDCoolingAssemblerComponent')],'Cooling Generator has no unrestricted carrier input')
c('H5058CoolingSystemKind.AirCooledRoomCompression => H5050EnergyCarrier.Electricity' in adv and 'H5058CoolingSystemKind.AbsorptionActivatedSlab => H5050EnergyCarrier.DistrictHeatRenewable' in adv,'cooling technology owns typed H5050 carrier boundary')
for cls in ['StageDPhotovoltaicComponent','StageDSolarThermalComponent']:
    c(('class '+cls) in ren,f'canonical renewable exists {cls}')
c('"Heating System"' not in ren[ren.index('class StageDSolarThermalComponent'):],'Solar Thermal has no Heating input')

c('class StageDSystemPresetMaterializer' in mat,'EPB-boundary preset materializer exists')
c('Phase46ComponentRuntime.BuildHeating' in mat,'preset Heating reuses source-backed typed builder')
c('Phase46ComponentRuntime.BuildCooling' in mat,'preset Cooling reuses source-backed typed builder')
c('Phase46ComponentRuntime.BuildVentilation' in mat,'preset Ventilation reuses source-backed typed builder')
c('Generator: h.Data.Generator' in mat,'DHW shared preset preserves resolved Heating generator')
c('no independent dhw generator' in mat.lower() or 'no standalone dhw generator' in systems.lower(),'standalone DHW generator is not inferred')
c('EAW-STAGED-RESOLVE-100' in mat,'canonical convergence diagnostic exists')
c('internal static IReadOnlyList<EawHeatingSystem> BuildHeating' in phase46,'legacy source-backed Heating builder reusable internally')
c('internal static IReadOnlyList<EawCoolingSystem> BuildCooling' in phase46,'legacy source-backed Cooling builder reusable internally')
c('internal static (IReadOnlyList<EawVentilation> Ventilation, IReadOnlyList<EawRltSystem> Rlt) BuildVentilation' in phase46,'legacy source-backed Ventilation builder reusable internally')

c('StageDSystemPresetMaterializer.Resolve' in epb,'EPB Model resolves Stage-D presets after use/building ownership')
c('resolvedTechnicalSystems' in epb,'EPB Model stores resolved technical systems')
c('ventilation!.SummerBypassAvailable' not in hourly and 'var summerBypass' in hourly,'hourly ownership no longer dereferences absent legacy Ventilation')

c('N("systems","phase722.systems"' in wf,'Hourly workflow uses canonical Systems')
c('("systems", "phase722.system-context"' not in wf,'Hourly Full no longer creates Systems Context')
c('systems.Params.Input[0].AddSource' not in wf,'Systems receives no zone/use runtime ownership wire')
c('SYSTEMS_RENEWABLES' in wf and 'AdvancedShelfComponentCount => 0' in wf,'task-based Systems & Renewables replaces the old Advanced shelf')
for id_ in ['phase722.system.advanced.heating','phase722.system.advanced.dhw','phase722.system.advanced.cooling-generator','phase722.system.advanced.cooling','phase722.renewable.photovoltaic','phase722.renewable.solar-thermal','phase722.systems']:
    c(id_ in reg,f'canonical registry retains {id_}')
c('N("pv","staged.pv"' in wf and 'N("solar-thermal","staged.solar-thermal"' in wf and 'N("systems","phase722.systems"' in wf,'Systems & Renewables workflow uses canonical Stage-D systems/renewables')

for cls in snapshot['hiddenCompatibility']:
    m=re.search(r'class\s+'+re.escape(cls)+r'\b',all_components)
    c(bool(m),f'legacy class retained {cls}')
    if m:
        chunk=all_components[m.start():m.start()+1800]
        c('GH_Exposure.hidden' in chunk,f'legacy class hidden {cls}')
c(len(snapshot['production'])==7,'Stage-D affected production snapshot contains seven canonical concepts')
c(snapshot['release'].startswith('0.7.22-alpha.7'),'Stage-D component snapshot version alpha7')
mono_types=mono_snapshot['concreteComponentTypes']
c(mono_snapshot['release'].startswith('0.7.22-alpha.7-phase7.22-stage-d-final-architecture'),'Stage-D monolithic component census version alpha7')
c(mono_snapshot['concreteComponentCount']==110 and len(mono_types)==110 and len(set(mono_types))==110,'Stage-D monolithic component census has exact unique 110-type set')
for item in snapshot['production']:
    c('IVANCALC.Eaw.Grasshopper.Components.'+item['class'] in mono_types,f'monolithic census contains production {item["class"]}')
for cls in snapshot['hiddenCompatibility']:
    c('IVANCALC.Eaw.Grasshopper.Components.'+cls in mono_types,f'monolithic census contains hidden compatibility {cls}')

mver=re.search(r'<Version>0\.7\.22-alpha\.(\d+)</Version>',proj); c(bool(mver and int(mver.group(1))>=7 and 'phase7.22' in proj),'Grasshopper version retains final Stage-D closure in alpha7-or-later cumulative package')
c('// D4 final architecture' in tests,'compiled D4 architecture gate present')
c('canonical Heating assembler registered' in tests,'compiled registry covers canonical Heating assembler')
c('canonical Cooling assembler registered' in tests,'compiled registry covers canonical Cooling assembler')
c('canonical Systems registered for workflow factory' in tests,'compiled registry covers canonical Systems')
c('retired Advanced shelf removed' in tests and 'Systems & Renewables contains canonical renewables' in tests,'compiled task-based Systems/renewables closure assertions')
c('EAW-STAGED-H5056' in phase43,'H5056 independent Heating/DHW fail-closed bridge retained')

for rel in [
 'src/IVANCALC.Eaw.Grasshopper/Components/Systems/SystemsComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/Systems/AdvancedTechnicalSystemComponents.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/Systems/RenewableSystemComponents.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/SystemPresetMaterializer.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs',
 'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageD.Tests/Program.cs']:
    t=text(rel); c(not any(x in t for x in ['<<<<<<<','>>>>>>>','=======']),f'no merge markers {rel}')

passed=sum(x for x,_ in checks)
print(f'PHASE 7.22 STAGE D D4 FINAL ARCHITECTURE STATIC GATE: {passed}/{len(checks)} PASS')
sys.exit(0 if passed==len(checks) else 1)
