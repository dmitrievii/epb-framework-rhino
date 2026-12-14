#!/usr/bin/env python3
"""WP-22 R1: stable source-located dependency, contract and SCC inventory.
Only source-confirmed first-class physical dependencies participate in qualified SCC.
Roslyn output is syntactic, NOT a bound C# semantic compilation.
"""
import argparse,collections,csv,hashlib,html,json,os,re,sys
from pathlib import Path
import networkx as nx

P=Path(__file__).resolve(); R=P.parents[2]
def sha(p):return hashlib.sha256(Path(p).read_bytes()).hexdigest()
parser=argparse.ArgumentParser();parser.add_argument('--roslyn',required=True);parser.add_argument('--out',required=True);parser.add_argument('--source',default=str(R));args=parser.parse_args()
root=Path(args.source).resolve();out=Path(args.out).resolve();out.mkdir(exist_ok=True,parents=True)
Rdata=json.loads(Path(args.roslyn).read_text());
paths={}
for p in root.glob('src/**/*.cs'):paths.setdefault(p.name,[]).append(p)
nodes=[]; edges=[]; unresolved=[]
def node(key,title,group,scope,qualification='CODE_REVIEWED'):
 nodes.append(dict(id=key,label=title,group=group,scope=scope,qualification=qualification))
def proof(file,needle):
 matches=paths.get(file,[])
 if not matches:raise ValueError(f'no source file: {file}')
 if len(matches)>1:raise ValueError(f'ambiguous file name: {file}: {matches}')
 text=matches[0].read_text(encoding='utf-8-sig'); lines=text.splitlines()
 for i,line in enumerate(lines):
  if needle in line:return dict(file=matches[0].relative_to(root).as_posix(),line=i+1,excerpt=line.strip()[:220])
 raise ValueError('anchor absent: '+file+' :: '+needle)
def edge(source,target,kind,temporal,file,needle,note='',confidence='SOURCE_CONFIRMED'):
 ref=proof(file,needle) if file else None
 feature='core'
 if file=='FixedSpeedSingleBranchHydronicHourSource.cs':feature='hydronic_R2C'
 elif file=='EawIso52016GlobalNativeControls.cs':feature='solar_lighting_controls'
 elif file=='EawIso52016HumanJ2CoupledSource.cs':feature='human_J2'
 elif file=='VentilationHourlyCouplingAdapter.cs':feature='stage_J'
 elif file in ('EawIso52016SharedInterzoneMapper.cs','EawIso52016UnifiedMultizoneDispatcher.cs'):feature='shared_interzone'
 elif file=='Iso52016UnifiedMultizoneMatrix.cs' and (source,target) in [('air','matrix'),('mrt','matrix')]:feature='coupled_candidate_iteration'
 edges.append(dict(source=source,target=target,kind=kind,temporal=temporal,feature=feature,confidence=confidence,evidence=ref,note=note))
def N(a):
 for row in a:node(*row)
N([
 ('mat','Материал: λ, ρ, c','Envelope','static'),('lay','Слой: материал + толщина','Envelope','static'),('con','Многослойная конструкция','Envelope','static'),
 ('res','R, U, теплоёмкость','Envelope','static'),('fw','Физические объёмы и узлы стены','Envelope','static'),('face','Контракт поверхности и стороны','Envelope','static'),
 ('pair','Единый PairId межзонной стены','Envelope','static'),('wall','Общие температурные узлы перегородки','Envelope','hour_state'),
 ('clim','Климат и часы','Climate','static'),('solar','Облучённость поверхности','Solar','hour_input'),('shade','Управление солнцезащитой','Solar','hour_iteration'),
 ('tau','Активные оптические коэффициенты','Solar','hour_iteration'),('solgain','Солнечные притоки','Solar','hour_iteration'),
 ('win','Окно и светопропускание','Solar','static'),('zone','Геометрия и объём зоны','Thermal','static'),
 ('matrix','Единая матрица ISO 52016','Thermal','hour_iteration'),('air','Температура воздуха зоны','Thermal','hour_iteration'),
 ('mrt','Средняя радиационная температура','Thermal','hour_iteration'),('walls','Температуры поверхностей','Thermal','hour_iteration'),
 ('load','Тепловая нагрузка/потребность','Thermal','hour_iteration'),('available','Доступная мощность эмиссии','Hydronics','hour_iteration'),
 ('hydro','Гидравлический рабочий режим','Hydronics','hour_iteration'),('pump','Физический насос и сеть','Hydronics','static'),
 ('emit','Эмиссия C.4, обратка','Hydronics','hour_iteration'),('gen','Генератор и паспорт','Generation','static'),
 ('genstep','Режим генератора и доступность','Generation','hour_iteration'),('gencommit','Принятый расход генератора','Generation','accepted_hour'),
 ('pumpcommit','Принятая энергия насоса','Hydronics','accepted_hour'),
 ('occ','Профиль присутствия и людей','Occupancy','hour_input'),('people','Физиология ISO 7730 / EAW','Occupancy','hour_iteration'),
 ('vapor','Выделение влаги людьми','Occupancy','hour_iteration'),('humanheat','Явное тепло людей','Occupancy','hour_iteration'),
 ('humidity','Влажность зоны / J2','Ventilation','hour_iteration'),('co2','CO₂ зоны','Ventilation','accepted_hour'),
 ('ahu','Замороженная сеть AHU','Ventilation','static'),('stagej','Рабочая точка Stage J','Ventilation','hour_preparation'),
 ('flow','Механическая подача и вытяжка','Ventilation','hour_preparation'),('ventheat','Тепловое влияние вентиляции','Ventilation','hour_iteration'),
 ('fanenergy','Электроэнергия вентилятора','Ventilation','accepted_hour'),
 ('daylight','Освещённость рабочей плоскости','Lighting','hour_iteration'),('lightctl','Контроллер света','Lighting','hour_iteration'),
 ('lightheat','Тепловыделение освещения','Lighting','hour_iteration'),('lightelectric','Электроэнергия светильника','Lighting','accepted_hour'),
 ('lighting','Замороженный паспорт светильника','Lighting','static'),
 ('accepted','Принятый час ISO/Stage J','Ledger','accepted_hour'),('month','Проекция физических месяцев','Ledger','month'),
 ('h5056','ÖNORM H 5056 — национальные показатели','Normative','month'),('h5059','ÖNORM H 5059 — оценка освещения','Normative','month'),
 ('h5050','H 5050 / AC, национальный расчёт','Normative','month'),('export','Экспорт и визуализатор','Results','output')])
# Static physical architecture; evidence anchors show concrete source traversal, not necessarily a method call.
edge('mat','lay','constitutes','static','EpbConstructionContracts.cs','public sealed record EpbMaterialLayer')
edge('lay','con','assemblage','static','EpbConstructionContracts.cs','public sealed record EpbOpaqueConstruction')
edge('con','res','property_calculation','static','ConstructionAuthoringProperties.cs','material.ThicknessMetres / lambda')
edge('con','fw','physical_discretization','static','EawIso52016SharedInterzoneMapper.cs','var cells=(int)Math.Ceiling')
edge('mat','fw','finite_volume_properties','static','EawIso52016SharedInterzoneMapper.cs','dyn.DensityKilogramsPerCubicMetre')
edge('fw','wall','physical_thermal_nodes','static','Iso52016LayeredWallDiscretization.cs','FromLayers(')
edge('con','face','assignment','static','Iso52016HourlyMaterializer.cs','ConstructionAssignmentMaterializer.DirectionFor(role)')
edge('res','face','thermal_contract','static','Iso52016HourlyMaterializer.cs','a.ThermalPerformance.For(')
edge('face','pair','shared_boundary','static','EawIso52016SharedInterzoneMapper.cs','p.PairId')
edge('pair','wall','one_shared_wall','static','EawIso52016UnifiedMultizoneDispatcher.cs','BuildLayered(materialization,layerOwners)')
edge('face','matrix','opaque_element','hour_input','Iso52016HourlyMaterializer.cs','Iso52016ElementKind.StrictGround')
edge('wall','matrix','thermal_mass_coupling','same_hour','Iso52016UnifiedMultizoneMatrix.cs','foreach(var w in walls)')
edge('matrix','wall','simultaneous_wall_state','same_hour','Iso52016UnifiedMultizoneMatrix.cs','acceptedState=state')
edge('zone','matrix','zone_geometry','static','Iso52016HourlyMaterializer.cs','Materialize(')
edge('clim','matrix','weather_boundary','hour_input','Iso52016HourlyMaterializer.cs','OutdoorAirTemperatureCelsius')
edge('clim','solar','weather_irradiance','hour_input','Iso52016HourlyMaterializer.cs','ISO52010SharedSkyHourlyBatch')
edge('solar','solgain','irradiance_to_heat','same_hour','Iso52016UnifiedMultizoneMatrix.cs','IncidentSolarIrradianceByOrientationWattsPerSquareMetre')
edge('win','solgain','glazing_transmittance','static','Iso52016HourlyMaterializer.cs','ResolveWindow(o.OpeningId)')
edge('solgain','matrix','thermal_source','same_hour','Iso52016UnifiedMultizoneMatrix.cs','var solar=new double[zones.Length]')
edge('matrix','air','solver_output','same_hour','Iso52016UnifiedMultizoneMatrix.cs','accepted.AirTemperatureCelsius')
edge('matrix','mrt','solver_output','same_hour','Iso52016UnifiedMultizoneMatrix.cs','accepted.MeanRadiantTemperatureCelsius')
edge('matrix','walls','solver_output','same_hour','Iso52016UnifiedMultizoneMatrix.cs','acceptedState=state')
edge('air','matrix','thermal_state_in_equations','same_hour','Iso52016UnifiedMultizoneMatrix.cs','guessAir[id]+=settings!.Relaxation')
edge('mrt','matrix','thermal_state_in_equations','same_hour','Iso52016UnifiedMultizoneMatrix.cs','guessMrt[id]+=settings.Relaxation')
edge('wall','air','interzone_thermal_coupling','same_hour','Iso52016UnifiedMultizoneMatrix.cs','w.Input.AreaSquareMetres*w.Capacitances[j]')
# Hydronic Stage C: true per-candidate feedback and accepted commit.
edge('air','emit','emitter_ambient_temperature','same_hour','FixedSpeedSingleBranchHydronicHourSource.cs','Evaluate(c,hour,provisionalAirCelsius[c.ZoneId])')
edge('pump','hydro','hydraulic_network','hour_input','FixedSpeedSingleBranchHydronicHourSource.cs','c.Pump,demand,emitters,hour')
edge('hydro','emit','flow_to_emitter','same_hour','FixedSpeedSingleBranchHydronicHourSource.cs','point.BranchFlowM3h[c.ZoneId]')
edge('gen','genstep','generator_properties','hour_input','FixedSpeedSingleBranchHydronicHourSource.cs','Step(c.Generation,')
edge('clim','genstep','ambient_generator_temperature','hour_input','FixedSpeedSingleBranchHydronicHourSource.cs','var outside=input.Boundary.OutdoorAirTemperatureCelsius[hour]')
edge('genstep','available','generator_capacity_limit','same_hour','FixedSpeedSingleBranchHydronicHourSource.cs','maxGenerationKw=plant.DeliveredHeatKilowattHours')
edge('emit','available','C4_capacity','same_hour','FixedSpeedSingleBranchHydronicHourSource.cs','var watts=Math.Min(c.Terminal.AvailableHeatingWatts')
edge('available','matrix','physical_terminal_cap','same_hour','FixedSpeedSingleBranchHydronicHourSource.cs','ActualAvailableHeatingWatts=trials[zone].AvailableWatts')
edge('matrix','load','accepted_HVAC_heat','same_hour','FixedSpeedSingleBranchHydronicHourSource.cs','accepted.DeliveredHvacWatts[c.ZoneId]')
edge('load','gencommit','accepted_heat_request','accepted_hour','FixedSpeedSingleBranchHydronicHourSource.cs','var genRequest=Math.Max(0,room-pumpKwh)')
edge('genstep','gencommit','plant_source_state','accepted_hour','FixedSpeedSingleBranchHydronicHourSource.cs','var step=StageHUniversalHourlyGenerationRuntime.Step(')
edge('hydro','pumpcommit','pump_electricity','accepted_hour','FixedSpeedSingleBranchHydronicHourSource.cs','var pumpKwh=trial.PumpPowerW*onHours/1000')
edge('load','pumpcommit','duty_from_delivered_heat','accepted_hour','FixedSpeedSingleBranchHydronicHourSource.cs','var onHours=room>0?room/trial.OnPowerKw:0')
edge('gencommit','accepted','atomic_receipt','accepted_hour','FixedSpeedSingleBranchHydronicHourSource.cs','_accepted.AddRange(prepared)')
edge('pumpcommit','accepted','atomic_receipt','accepted_hour','FixedSpeedSingleBranchHydronicHourSource.cs','_accepted.AddRange(prepared)')
edge('matrix','accepted','commit_once','accepted_hour','Iso52016UnifiedMultizoneMatrix.cs','physicalHourlySource?.CommitAcceptedHour(h,previousAir,acceptedHour)')
# Solar shading and lighting, current-hour source semantics.
edge('solar','shade','incident_solar_control','same_hour','EawIso52016GlobalNativeControls.cs','controller.Resolve(series[hour]')
edge('air','shade','operative_temperature_control','same_hour','EawIso52016GlobalNativeControls.cs','controller.Resolve(series[hour]')
edge('mrt','shade','operative_temperature_control','same_hour','EawIso52016GlobalNativeControls.cs','controller.Resolve(series[hour]')
edge('shade','tau','shade_transmittance','same_hour','EawIso52016GlobalNativeControls.cs','active.TotalSolarEnergyTransmittance')
edge('tau','solgain','window_optics_to_solar','same_hour','EawIso52016GlobalNativeControls.cs','SolarTransmittanceByElementId=solar.Count')
edge('tau','daylight','optics_to_daylight','same_hour','EawIso52016GlobalNativeControls.cs','new Iso52016HourlyInternalGainsObservation(')
edge('lighting','lightctl','installed_lighting','hour_input','EawIso52016GlobalNativeControls.cs','new EawLuxClosedLoopLightingController(')
edge('daylight','lightctl','lux_feedback','same_hour','EawIso52016GlobalNativeControls.cs','ResolveInternalHeatGainsWatts(')
edge('lightctl','lightheat','electric_heat_gain','same_hour','EawIso52016GlobalNativeControls.cs','var delta=newW-old')
edge('lightheat','matrix','gains_to_thermal','same_hour','EawIso52016GlobalNativeControls.cs','AdditionalConvectiveHeatWatts=conv')
edge('lightctl','lightelectric','accepted_lighting_energy','accepted_hour','EawIso52016GlobalNativeControls.cs','AcceptedLightingByHour.Add(')
edge('lightelectric','accepted','lighting_receipt','accepted_hour','EawIso52016GlobalNativeControls.cs','AcceptedLightingByHour.Add(')
# Human physiology and humidity: inner same-hour (mode-specific).
edge('occ','people','actual_occupancy','hour_input','EawIso52016HumanJ2CoupledSource.cs','_persons[id][hour]')
edge('air','people','body_heat_environment','same_hour','EawIso52016HumanJ2CoupledSource.cs','EawIso7730HumanSourceModel.Calculate(air[id],mrt[id]')
edge('mrt','people','radiant_temperature','same_hour','EawIso52016HumanJ2CoupledSource.cs','EawIso7730HumanSourceModel.Calculate(air[id],mrt[id]')
edge('humidity','people','humidity_affects_person','same_hour','EawIso52016HumanJ2CoupledSource.cs','EawIso7730HumanSourceModel.Calculate(air[id],mrt[id]')
edge('people','vapor','person_vapor','same_hour','EawIso52016HumanJ2CoupledSource.cs','nonHuman+human.WaterVaporKgH')
edge('vapor','humidity','humidity_balance','same_hour','EawIso52016HumanJ2CoupledSource.cs','_stageJ.PreviewZoneHumidityRatio(')
edge('people','humanheat','person_sensible_gains','same_hour','EawIso52016HumanJ2CoupledSource.cs','human.ConvectiveGainW')
edge('humanheat','matrix','body_heat_to_thermal','same_hour','EawIso52016HumanJ2CoupledSource.cs','AdditionalConvectiveHeatWatts=original.AdditionalConvectiveHeatWatts+human.ConvectiveGainW')
# Ventilation J uses PREVIOUS accepted air state for hour preparation.
edge('ahu','stagej','frozen_AHU_demand','hour_input','VentilationHourlyCouplingAdapter.cs','Dispatch(network,demand)')
edge('air','stagej','previous_accepted_temperature','lag_one_hour','VentilationHourlyCouplingAdapter.cs','ResolveHour(')
edge('co2','stagej','previous_accepted_CO2','lag_one_hour','VentilationHourlyCouplingAdapter.cs','RequiredOutdoorFractions(step)')
edge('stagej','flow','solved_duct_flow','hour_preparation','VentilationHourlyCouplingAdapter.cs','actual.Flow(d.Id)')
edge('stagej','fanenergy','fan_power_receipt','accepted_hour','VentilationHourlyCouplingAdapter.cs','FanElectricKwh')
edge('flow','ventheat','mechanical_air_exchange','same_hour','VentilationHourlyCouplingAdapter.cs','MechanicalPath(')
edge('ventheat','matrix','ventilation_heat','same_hour','Iso52016UnifiedMultizoneMatrix.cs','physicalHourlySource?.Preview(h,previousAir)')
edge('stagej','humidity','AHU_humidity_source','hour_preparation','EawIso52016HumanJ2CoupledSource.cs','_stageJ.ClosedLoop!.PreviousHumidityRatio[id]')
edge('stagej','co2','accepted_co2_state','accepted_hour','En16798Part51ClosedLoop.cs','ClosedLoop')
edge('fanenergy','accepted','AHU_receipt','accepted_hour','VentilationHourlyCouplingAdapter.cs','FanElectricKwh')
# Read-only physical hours; national assessments may have different basis.
edge('accepted','month','calendar_aggregation','aggregation','PhysicalDeviceEnergyMonthlyProjector.cs','public static Proof Project(')
edge('gencommit','month','generator_months','aggregation','PhysicalDeviceEnergyMonthlyProjector.cs','r.GeneratorCarrierKwh')
edge('pumpcommit','month','pump_months','aggregation','PhysicalDeviceEnergyMonthlyProjector.cs','PumpElectricityKwh')
edge('lightelectric','month','lamp_months','aggregation','PhysicalDeviceEnergyMonthlyProjector.cs','Lighting')
edge('month','export','engineering_results','output','BuildingEnergyCalculationCoordinator.cs','WP21R2E1PhysicalMonthlyClosure=e1Physical')
edge('month','h5050','prospective_unified_final_energy','aggregation','PhysicalDeviceEnergyMonthlyProjector.cs','Not a second',confidence='UNQUALIFIED_ROUTE',note='Engineering projection does not yet replace original H5050; full AC HOLD')
edge('h5056','h5050','regulatory_heating','aggregation','BuildingEnergyCalculationCoordinator.cs','Phase44ComponentRuntime.ExecuteComplete')
edge('h5059','h5050','regulatory_lighting','aggregation','BuildingEnergyCalculationCoordinator.cs','Phase44ComponentRuntime.ExecuteComplete')
# Cross-time semantics verified by solver.
edge('air','air','thermal_state_to_next_hour','lag_one_hour','Iso52016UnifiedMultizoneMatrix.cs','prev=acceptedState;lastEnergy=acceptedEnergy')
# Physical prerequisites not source-proven (NOT included in SCC or declared as actually implemented).
for source,target,note in [('gencommit','fanenergy','A shared generator between AHU and heating would need unified source ownership'),
 ('month','h5056','Method-specific national bridge still incomplete for nonresidential HP/boiler'),
 ('lightelectric','h5059','FastTrack is a different basis, not strict physical equality')]:
 edges.append(dict(source=source,target=target,kind='requested_integration',temporal='future',feature='unqualified',confidence='OPEN_GAP',evidence=None,note=note))
byid={n['id']:n for n in nodes};
assert len(byid)==len(nodes)
for e in edges:assert e['source'] in byid and e['target'] in byid
# STRICT same-hour physical graph: only sourced edges, no lag, outputs or regulatory.
allow={'same_hour'}
G=nx.DiGraph();G.add_nodes_from(byid)
for e in edges:
 if e['temporal'] in allow and e['confidence']=='SOURCE_CONFIRMED':G.add_edge(e['source'],e['target'])
def cycles(g):
 return sorted([sorted(s) for s in nx.strongly_connected_components(g) if len(s)>1 or (len(s)==1 and g.has_edge(next(iter(s)),next(iter(s))))],key=lambda x:(-len(x),x[0]))
scc=cycles(G)
# Activation-specific SCC results must not imply all opt-in providers are active simultaneously.
scenarios={
 'core_only':set(),
 'hydronic_R2C':{'hydronic_R2C'},
 'solar_lighting':{'solar_lighting_controls'},
 'people_J2':{'human_J2','stage_J'},
 'all_potential_opt_in':{'hydronic_R2C','solar_lighting_controls','human_J2','stage_J'}
}
scenario_scc={}
for name,features in scenarios.items():
 sg=nx.DiGraph();sg.add_nodes_from(byid)
 for e in edges:
  allowed={'core','coupled_candidate_iteration','shared_interzone'}|features
  if name=='core_only': allowed={'core','shared_interzone'}
  if e['temporal']=='same_hour' and e['confidence']=='SOURCE_CONFIRMED' and e['feature'] in allowed:sg.add_edge(e['source'],e['target'])
 scenario_scc[name]=[{'members':c,'size':len(c)} for c in cycles(sg)]
# static call graph evidence: syntax-only, opt-out from being treated as thermodynamic graph.
T=nx.DiGraph();T.add_nodes_from(d['Id'] for d in Rdata['types']);
for c in Rdata['calls']:
 if c['Confidence']=='unique_type_qualifier' and c['Target'] and c['Target']!=c['Caller']:
  T.add_edge(c['Caller'],c['Target'])
t_scc=sorted([sorted(s) for s in nx.strongly_connected_components(T) if len(s)>1],key=lambda x:(-len(x),x[0]))
# Build L0 domain links, aggregate group dependencies, excluding open gaps.
G0=nx.DiGraph();G0.add_nodes_from(set(n['group'] for n in nodes))
for e in edges:
 if e['confidence']=='SOURCE_CONFIRMED':
  a,b=byid[e['source']]['group'],byid[e['target']]['group'];
  if a!=b:G0.add_edge(a,b)
archive_candidates=list(Path('/mnt/data').glob('WP21_R2_STAGE_E_R1_FULL_SOURCE_CANDIDATE_20261117.zip'))
archive_sha=sha(archive_candidates[0]) if archive_candidates else None
report={'schema':'WP22-R1-physical-dependency-graph-1.0','source_archive_sha256':archive_sha,
 'source_contract':'single-hour physical dependencies are separate from syntax-only method calls and from lagged edges',
 'qualification':'STATIC_SOURCE_REVIEW_ONLY; runtime instrumentation not executed',
 'nodes':nodes,'edges':edges,
 'same_hour_scc':[{'id':f'WP22-SCC-{i+1:02d}','members':c,'size':len(c),'note':'Strongly connected in curated, source-anchored same-hour graph; exact solver scheduling must be checked against the owning runtime.'} for i,c in enumerate(scc)],
 'type_call_scc':[{'members':x,'size':len(x)} for x in t_scc], 'conditional_solver_scc':scenario_scc,
 'summary':{'physical_nodes':len(nodes),'physical_edges':len(edges),'same_hour_scc':len(scc),'syntax_files':Rdata['file_count'],'declared_types':Rdata['type_count'],'methods':Rdata['method_count'],'contract_surface_entries':Rdata['contract_surface_count'],'type_call_edges':T.number_of_edges(),'type_call_scc':len(t_scc),'linked_anchor_evidence':sum(bool(x['evidence']) for x in edges)}}
(out/'WP22_R1_MASTER_GRAPH.json').write_text(json.dumps(report,ensure_ascii=False,indent=2))
# L2 syntax file separate; preserve original (no reserialization)
import shutil
shutil.copyfile(args.roslyn,out/'WP22_R1_ROSLYN_SYNTAX_GRAPH.json')
# graphML all physical including status; metadata flattened to GraphML-compatible simple types
H=nx.DiGraph()
for n in nodes:H.add_node(n['id'],label=n['label'],group=n['group'],scope=n['scope'],qualification=n['qualification'])
for i,e in enumerate(edges):
 ref=e['evidence'] or {}
 H.add_edge(e['source'],e['target'],kind=e['kind'],temporal=e['temporal'],confidence=e['confidence'],feature=e.get('feature',''),source_file=ref.get('file',''),source_line=int(ref.get('line',0)),note=e['note'])
nx.write_graphml(H,out/'WP22_R1_MASTER_GRAPH.graphml')
with (out/'WP22_R1_CONTRACT_SURFACE.csv').open('w',newline='',encoding='utf-8-sig') as f:
 w=csv.writer(f);w.writerow(['DeclaringType','Member','Type','Kind','File','Line'])
 for c in Rdata['contracts']:w.writerow([c['DeclaringType'],c['Name'],c['Type'],c['Kind'],c['File'],c['Line']])
with (out/'WP22_R1_CODE_TYPE_CALL_EDGES.csv').open('w',newline='',encoding='utf-8-sig') as f:
 w=csv.writer(f);w.writerow(['Caller','CallerMethod','TargetType','CalleeMethod','Receiver','File','Line','Confidence'])
 for c in Rdata['calls']:w.writerow([c['Caller'],c['CallerMethod'],c['Target'],c['CalleeMethod'],c['Qualifier'],c['File'],c['Line'],c['Confidence']])
with (out/'WP22_R1_SCC.csv').open('w',newline='',encoding='utf-8-sig') as f:
 w=csv.writer(f);w.writerow(['SCC_ID','Size','Members','Contexts'])
 for c in report['same_hour_scc']:w.writerow([c['id'],c['size'],';'.join(c['members']),';'.join(sorted(set(byid[k]['group'] for k in c['members'])))])
with (out/'WP22_R1_L0_SUBSYSTEM_EDGES.csv').open('w',newline='',encoding='utf-8-sig') as f:
 w=csv.writer(f);w.writerow(['ProducerSubsystem','ConsumerSubsystem'])
 for a,b in sorted(G0.edges()):w.writerow([a,b])
# Static visual graphviz files with no claims of source completeness
palette={'Envelope':'#c89c58','Climate':'#5d9cb5','Solar':'#d4a44d','Thermal':'#4f90a2','Hydronics':'#7ca99c','Generation':'#7f9d74','Ventilation':'#6486c2','Occupancy':'#a78bbc','Lighting':'#e1bb75','Ledger':'#84a48a','Normative':'#c9969b','Results':'#9aa5b3'}
for name,include in [('L0',False),('L1',True)]:
 dot=['digraph WP22 {','graph [bgcolor="#fffdf9",rankdir=LR,overlap=false,splines=true,pad=0.3,nodesep=0.45,ranksep=0.65];','node [shape=box,style="rounded,filled",fontname="DejaVu Sans",fontsize=10,color="#424d56"];','edge [color="#7a8893",arrowsize=0.6];']
 if include:
  for n in nodes:dot.append(f'"{n["id"]}" [label="{n["label"]}",fillcolor="{palette.get(n["group"],"#ddd")}"];')
  for e in edges:
   color='#abaaa8' if e['temporal']=='lag_one_hour' else ('#c74343' if e['confidence']=='OPEN_GAP' else '#697887')
   style='dashed' if e['confidence']!='SOURCE_CONFIRMED' or e['temporal']=='lag_one_hour' else 'solid'
   dot.append(f'"{e["source"]}" -> "{e["target"]}" [style={style},color="{color}"];')
 else:
  for grp in G0.nodes:dot.append(f'"{grp}" [fillcolor="{palette.get(grp,"#ddd")}"];')
  for a,b in G0.edges:dot.append(f'"{a}" -> "{b}";')
 dot.append('}')
 (out/f'WP22_R1_{name}.dot').write_text('\n'.join(dot))
print(json.dumps(report['summary'],ensure_ascii=False))
print('PHYSICAL SCC:',[(c['id'],c['members']) for c in report['same_hour_scc']])
