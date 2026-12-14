#!/usr/bin/env python3
"""Create auditable WP-22 R1 report and GAP/contracts tables from source graph."""
import csv,json,sys,collections
from pathlib import Path
import networkx as nx
out=Path(sys.argv[1]);data=json.loads((out/'WP22_R1_MASTER_GRAPH.json').read_text());raw=json.loads((out/'WP22_R1_ROSLYN_SYNTAX_GRAPH.json').read_text());root=Path(sys.argv[2]);
# Verified examples of physical units from explicit source identifiers, NOT semantic units for all 22,933 fields.
contracts=[
 ('MAT-λ','mat','ThermalConductivityWattsPerMetreKelvin','W/(m K)','static','layer physical properties','EpbConstructionContracts.cs'),
 ('MAT-ρ','mat','DensityKilogramsPerCubicMetre','kg/m³','static','finite volume heat capacity','Iso52016LayeredWallDiscretization.cs'),
 ('MAT-c','mat','SpecificHeatCapacityJoulesPerKilogramKelvin','J/(kg K)','static','finite volume heat capacity','Iso52016LayeredWallDiscretization.cs'),
 ('LAYER-d','lay','ThicknessMetres','m','static','opaque layer, node count','EpbConstructionContracts.cs'),
 ('CON-R','res','ComponentResistanceSquareMetreKelvinPerWatt','m² K/W','static','surface/ISO layer mapping','EpbConstructionContracts.cs'),
 ('CON-U','res','ThermalTransmittanceWattsPerSquareMetreKelvin','W/(m² K)','static','national envelope diagnostics','EpbConstructionContracts.cs'),
 ('NODE-C','fw','NodeArealCapacitiesJoulesPerSquareMetreKelvin','J/(m² K)','static','global wall matrix','Iso52016LayeredWallDiscretization.cs'),
 ('NODE-G','fw','InterNodeConductancesWattsPerSquareMetreKelvin','W/(m² K)','static','global wall matrix','Iso52016LayeredWallDiscretization.cs'),
 ('SURFACE-A','face','AreaSquareMetres','m²','static','multi-zone matrix','Iso52016UnifiedMultizoneMatrix.cs'),
 ('SURFACE-hci','face','InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin','W/(m² K)','static default or authored','internal surface heat transfer','Iso52016HourlyMaterializer.cs'),
 ('SURFACE-hri','face','InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin','W/(m² K)','static default or authored','radiant heat exchange','Iso52016HourlyMaterializer.cs'),
 ('WALL-PairId','pair','PairId','ID','static','one physical shared-wall ownership','EawIso52016SharedInterzoneMapper.cs'),
 ('CLIMATE-T','clim','OutdoorAirTemperatureCelsius','°C','hour_input','global ISO; generation capacity','Iso52016HourlyMaterializer.cs'),
 ('SOLAR-G','solar','IncidentSolarIrradianceByOrientationWattsPerSquareMetre','W/m²','hour_input','blinds, solar gains','Iso52016UnifiedMultizoneMatrix.cs'),
 ('THERM-Ta','air','AirTemperatureCelsius','°C','hour_iteration','ISO / C4 / human / shading','Iso52016UnifiedMultizoneMatrix.cs'),
 ('THERM-MRT','mrt','MeanRadiantTemperatureCelsius','°C','hour_iteration','person, blinds, lighting','Iso52016UnifiedMultizoneMatrix.cs'),
 ('THERM-Q','load','DeliveredHvacWatts','W','accepted_hour','generation request / emission proof','FixedSpeedSingleBranchHydronicHourSource.cs'),
 ('HYD-Vdot','hydro','TotalFlowM3h','m³/h','hour_iteration','C4 water heat / pump duty','FixedSpeedSingleBranchHydronicHourSource.cs'),
 ('HYD-Δp','hydro','PumpHeadKpa','kPa','hour_iteration','pump energy','FixedSpeedSingleBranchHydronicHourSource.cs'),
 ('HYD-SUP','emit','SupplyC','°C','hour_iteration','emitter C4','FixedSpeedSingleBranchHydronicHourSource.cs'),
 ('HYD-RET','emit','ReturnC','°C','hour_iteration','generator/thermal water balance','FixedSpeedSingleBranchHydronicHourSource.cs'),
 ('GEN-CAR','gencommit','GeneratorCarrierKwh','kWh','accepted_hour','monthly physical generator energy','PhysicalDeviceEnergyMonthlyProjector.cs'),
 ('PUMP-E','pumpcommit','PumpElectricityKwh','kWh','accepted_hour','monthly pump energy','PhysicalDeviceEnergyMonthlyProjector.cs'),
 ('VENT-FAN','fanenergy','FanElectricKwh','kWh','accepted_hour','AHU fan ledger','VentilationHourlyCouplingAdapter.cs'),
 ('VENT-CO2','co2','OutdoorCo2Ppm','ppm','hour_input','J2 CO2 transport','En16798Part51ClosedLoop.cs'),
 ('VENT-x','humidity','EndHumidityRatio','kg/kg','hour_iteration','person vapor transport','EawIso52016HumanJ2CoupledSource.cs'),
 ('LIGHT-lux','daylight','LastDeskIlluminanceLux','lx','hour_iteration','lighting control','EawIso52016GlobalNativeControls.cs'),
 ('LIGHT-P','lightheat','RatedElectricalInputWatts','W','hour_input','lighting heat and energy','EawIso52016GlobalNativeControls.cs'),
 ('MONTH-E','month','MonthsKwh','kWh','month','physical monthly carrier view','PhysicalDeviceEnergyMonthlyProjector.cs'),
]
byfile={}
for p in root.glob('src/**/*.cs'):byfile.setdefault(p.name,[]).append(p)
with (out/'WP22_R1_PHYSICAL_CONTRACTS.csv').open('w',newline='',encoding='utf-8-sig') as f:
 w=csv.writer(f);w.writerow(['ContractId','PhysicalNode','SourceMember','Unit','TemporalScope','ConsumerPurpose','File','Line','EvidenceStatus'])
 for id,node,member,unit,scope,consume,file in contracts:
  p=byfile[file][0];lines=p.read_text(encoding='utf-8-sig').splitlines();matches=[i+1 for i,line in enumerate(lines) if member in line]
  w.writerow([id,node,member,unit,scope,consume,str(p.relative_to(root)).replace('\\','/'),matches[0] if matches else '', 'VERIFIED_SOURCE_MEMBER' if matches else 'REQUIRES_SOURCE_MEMBER_REVIEW'])
# Priority and meaning: open GAP, qualification boundary, modelling review are NOT automatically defects.
gaps=[
 ('WP22-001','CRITICAL','IMPLEMENTATION_GAP','Shared HP/boiler plant with AHU + zones is not qualified in single source owner','FixedSpeedSingleBranchHydronicHourSource.cs','NO_SHARED_AHU_GENERATOR','Introduce shared generation ownership/dispatch, then annual all-device conservation test'),
 ('WP22-002','HIGH','SCOPE_LIMIT','R2C hydronics accepts one branch/fixed speed and excludes mixing/storage/shared distribution UA','FixedSpeedSingleBranchHydronicHourSource.cs','ONE_BRANCH_PER_PUMP','General network SCC and simultaneous energy test without double pump ownership'),
 ('WP22-003','HIGH','GATED_FEATURE','Native shared interzone layered wall executes only with source-authored PairId layer stack and direction','Iso52016HourlyMaterializer.cs','if(approvedSharedWallLayers is not null)','Contract inventory must show legacy zone-side and source-approved shared matrix branches separately'),
 ('WP22-004','MEDIUM','SEMANTICS_REVIEW','Stage J CO2/temperature demand uses previously accepted state, not simultaneous same-hour CO2 control','VentilationHourlyCouplingAdapter.cs','PREVIOUS calculated zone temperatures','Document lag policy and compare with intended controller hysteresis semantics'),
 ('WP22-005','CRITICAL','OWNERSHIP_GAP','Physical annual device roster incomplete: fan identities and second-zone lighting','PhysicalDeviceEnergyMonthlyProjector.cs','VENTILATION:NO_UNIQUE_ACCEPTED_FAN_MONTHS','Author full device IDs in frozen systems and verify hour/carrier uniqueness'),
 ('WP22-006','CRITICAL','INTEGRATION_GAP','Physical monthly ledger not admitted as complete H5050/AC; original H5056/H5059 methods remain separate assessment','PhysicalDeviceEnergyMonthlyProjector.cs','Not a second carrier ledger','Qualified EN-to-ÖNORM method mapping with method-specific provenance and no duplicate physical posting'),
 ('WP22-007','HIGH','COMBINATORIAL_GAP','Individual R2C/J2/global solar+lighting SCC contracts exist but all opt-in configurations are not annually qualified together','EawIso52016UnifiedMultizoneDispatcher.cs','WP05-R6-HOLD: same-hour native lux/shading','Create combined-mode annual fixture and per-mode SCC residual/commit probes'),
 ('WP22-008','MEDIUM','NUMERICAL_REVIEW','Materializer uses fixed Hci/Hri fallbacks; applicability to temperature-varying boundary must be reviewed','Iso52016HourlyMaterializer.cs','private static double Hci','Test authored/default surface heat-transfer coefficients and conditional iterative updates if required'),
 ('WP22-009','MEDIUM','MODEL_POLICY_REVIEW','AUTO mass distribution heuristic and explicit physical finite-volume wall are distinct constructions','ConstructionAuthoringProperties.cs','Layers are interpreted in the existing authoring order','Trace assigned construction through automatic class and source-directed ZoneA-to-ZoneB FVM; do not infer equivalence'),
 ('WP22-010','HIGH','AUDITOR_COVERAGE','Roslyn extractor resolves explicit unique type-qualified receivers, not semantic interface/virtual call targets','Iso52016HourlyMaterializer.cs','ExecuteWithTrace','Add compilation-bound Roslyn SymbolFinder/IOperation graph, measure unresolved precision on fixtures'),
 ('WP22-011','HIGH','RUNTIME_EVIDENCE_GAP','Static graph edges are source anchored, but no instrumented runtime edge trace or activation coverage has been collected','Iso52016UnifiedMultizoneMatrix.cs','PreviewCandidate(h,previousAir','Add opt-in runtime producer/consumer edge receipts with hour/iteration/commit and SCC residual'),
 ('WP22-012','MEDIUM','CODE_SCC_REVIEW','Type-call SCC contains Phase44, StageC and Phase44CalculationWorker; validate guards against reentrant national projection','BuildingEnergyCalculationCoordinator.cs','Phase44ComponentRuntime.ExecuteComplete','Trace actual route guard and verify no recursion/double-posting under opt-in modes'),
 ('WP22-013','MEDIUM','CLIMATE_SOLAR_REVIEW','Explicit source mapping of all external solar, climate and window inputs has not been exhaustively checked','Iso52016HourlyMaterializer.cs','ISO52010SharedSkyHourlyBatch','Source-lineage matrix including irradiation, solar shading, dynamic windows and loss ownership'),
]
with (out/'WP22_R1_GAP_REGISTER.csv').open('w',newline='',encoding='utf-8-sig') as f:
 w=csv.writer(f);w.writerow(['Id','Priority','Classification','Observation','SourceFile','CodeAnchor','RequiredAction','Status'])
 for id,priority,kind,obs,file,anchor,action in gaps:
  matches=byfile.get(file,[]);assert len(matches)==1,(file,matches)
  assert anchor in matches[0].read_text(encoding='utf-8-sig'),(file,anchor)
  w.writerow([id,priority,kind,obs,str(matches[0].relative_to(root)).replace('\\','/'),anchor,action,'OPEN'])
with (out/'WP22_R1_TYPE_CALL_SCC.csv').open('w',newline='',encoding='utf-8-sig') as f:
 w=csv.writer(f);w.writerow(['SCC_ID','Size','Types','Interpretation'])
 for i,x in enumerate(data['type_call_scc']):w.writerow([f'CALL-SCC-{i+1:02d}',x['size'],';'.join(x['members']),'Static type-call SCC only; not a physical feedback SCC'])
summary=data['summary'];scenarios=data['conditional_solver_scc']
lines=['# WP-22 R1 — Unified Calculation Dependency Graph, Contract Lineage & Solver SCC Audit',
 '**Date:** 2026-11-17  ·  **Basis:** full WP21 R2 Stage E-R1 source archive  ·  **Qualification:** STATIC SOURCE-AUDIT PASS / RUNTIME ACTIVATION HOLD',
 '', '## 1. Source provenance',
 f'- Full archive SHA-256: `{data["source_archive_sha256"]}`.',
 f'- Parsed with Roslyn syntax trees: **{summary["syntax_files"]}** production `.cs` files; **{summary["declared_types"]}** type declarations; **{summary["methods"]}** methods; **{summary["contract_surface_entries"]}** method parameters, return types, and properties.',
 f'- **{summary["type_call_edges"]}** unique explicitly type-qualified caller → callee type edges; **{summary["type_call_scc"]}** syntax-only type-call cycles. These are not physical solver SCCs. Interface/virtual calls and generic binding require a semantic compilation pass.',
 f'- Reviewed physical L1 comprises **{summary["physical_nodes"]} nodes**, **{summary["physical_edges"]} edges** with **{summary["linked_anchor_evidence"]} verified file:line anchors. Every confirmed edge is source-anchored; none is independently runtime-instrumented in WP22 R1.',
 '', '## 2. Temporal semantics and solver SCC',
 'The ISO 52016 global matrix solves all zones from the same previously accepted state and calls `PreviewCandidate` within a Picard iteration, then `CommitAcceptedHour` once after convergence. See `src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016UnifiedMultizoneMatrix.cs:197-426`.',
 'Only edges tagged `temporal=same_hour` enter physical SCC. `lag_one_hour`, `hour_preparation`, `accepted_hour`, `aggregation` and `future` edges are excluded. Physical cycles depend on which opt-in providers are enabled.', '',
 '| Hypothetical activated configuration | SCC count | Largest SCC (nodes) | Interpretation |', '|---|---:|---:|---|']
interpret={ 'core_only':'Common matrix and potential shared wall; not a nonlinear control mode', 'hydronic_R2C':'Zone temperature ↔ C.4 capacity ↔ available heat ↔ ISO matrix; limited one-branch/fixed pump', 'solar_lighting':'Blinds ↔ solar gains and desk lighting heat ↔ zone temperature', 'people_J2':'Person dry heat ↔ zone temperatures and person vapor ↔ humidity', 'all_potential_opt_in':'Union of conditional connections; not proof that all modes execute together'}
for name,x in scenarios.items():lines.append(f'| `{name}` | {len(x)} | {max((a["size"] for a in x),default=0)} | {interpret[name]} |')
lines+=['', 'The unconditional all-edges L1 graph produces one broad 16-variable SCC because different optional loops share the ISO 52016 matrix. Its size is NOT an execution claim: each `feature` needs runtime activation and a same-hour convergence test.', '',
 '## 3. Major code-backed findings',
 '1. **Materials and shared walls.** `EpbOpaqueConstruction` contains ordered layers; `EawConstructionAuthoringProperties` calculates mass-class heuristics and aggregate properties. `Iso52016LayeredWallDiscretization.FromLayers` creates physical thermal cells. `EawIso52016SharedInterzoneMapper.BuildLayered` maps one source-authored layer order from Zone A to Zone B. The latter is opt-in (`Iso52016HourlyMaterializer.cs`, `approvedSharedWallLayers`). The legacy branch remains; these two routes must be shown separately.',
 '2. **Global iteration.** `Iso52016UnifiedMultizoneMatrix` owns coupled trials and commits only accepted hours; this is a valid transactional boundary for any admitted physical source. It checks energy and fixed-point convergence.',
 '3. **Hydronic C.4.** `WP21R2CSameHourHydronicSource.Evaluate` calls actual `StageGEn15316C3SharedHydraulicsRuntime.Solve`, `StageGEn15316AnnexC4PhysicalRuntime.EvaluateOnCapacity` and `StageHUniversalHourlyGenerationRuntime.Step`. CommitAcceptedHour then accepts actual room heat, generator carrier and pump electricity. Explicit hard restrictions exclude shared AHU generators, multi-branch mixing, storage and external distribution UA.',
 '4. **Solar + blinds + lighting.** `EawIso52016GlobalNativeControls.Overlay` uses provisional air/MRT to resolve blinds and window tau, then desk illuminance and lighting sensible heat. It updates irreversible controller history only in `CommitAcceptedHour`.',
 '5. **People + humidity.** `EawIso52016HumanJ2CoupledSource` uses provisional temperature/MRT and a nested humidity fixed point for EAW physiological vapor. The code explicitly identifies human moisture emission as a research model, not an ISO 7730 normative moisture formula.',
 '6. **Stage J temporal delay.** `En16798Part51StageJCalculateBridge.ResolveHour` is called with PREVIOUS accepted temperatures; `En16798Part51StageJ2ClosedLoop.RequiredOutdoorFractions` checks already accepted CO2 state. These are deliberate time-lagged links, not additional instantaneous SCC edges.',
 '7. **Monthly energy.** `WP21R2E1UnifiedPhysicalMonth.Project` aggregates accepted source receipts by month without a second dispatch and excludes initialization hours. As previously qualified, this is a five-device partial physical roster, not whole-building national H 5050/AC.',
 '', '## 4. Most important unresolved questions',
 '- Is the combined activation of Stage J2, solar shading, closed-loop lighting and the R2C hydronic decorator qualified for at least one full year? **Not established** by this static audit.',
 '- Is every fan, lamp, generator and auxiliary assigned an exclusive frozen device ID and an accepted-hour owner? **No** in the previous five-device physical evidence.',
 '- Are dynamic internal convection and radiation models required by the selected construction methodology, versus current configured/fallback coefficients? **Method review needed**, not automatically a mathematical defect.',
 '- Are all desired general-purpose C# call edges extracted? **No**. The Roslyn pass is syntax-only; semantic `IOperation` analysis and runtime instrumentation are recommended for WP-22 R2.',
 '- Is a complete Austrian national method legally certified by this graph? **No**. Physical source lineage and normative method qualification remain distinct.',
 '', '## 5. Deliverables',
 '`WP22_R1_MASTER_GRAPH.json`, `WP22_R1_MASTER_GRAPH.graphml`, `WP22_R1_L0.svg`, `WP22_R1_L1.svg`, `WP22_R1_INTERACTIVE_GRAPH.html`, `WP22_R1_PHYSICAL_CONTRACTS.csv`, `WP22_R1_CONTRACT_SURFACE.csv`, `WP22_R1_CODE_TYPE_CALL_EDGES.csv`, `WP22_R1_TYPE_CALL_SCC.csv`, `WP22_R1_SCC.csv`, and `WP22_R1_GAP_REGISTER.csv`.',
 '', '## 6. How to reproduce',
 '```bash',
 'dotnet run --project tools/wp22_dependency_audit/RoslynExtractor/RoslynExtractor.csproj -c Release -- . /tmp/wp22_roslyn.json',
 'python tools/wp22_dependency_audit/build_graph.py --source . --roslyn /tmp/wp22_roslyn.json --out /tmp/wp22_results',
 'python tools/wp22_dependency_audit/build_viewer.py /tmp/wp22_results',
 'python tools/wp22_dependency_audit/validate_graph.py . /tmp/wp22_results',
 'dot -Tsvg /tmp/wp22_results/WP22_R1_L0.dot -o /tmp/wp22_results/WP22_R1_L0.svg',
 'sfdp -Tsvg /tmp/wp22_results/WP22_R1_L1.dot -o /tmp/wp22_results/WP22_R1_L1.svg',
 '```',
 'Requires .NET 8 SDK with bundled Roslyn compiler assemblies, Python 3 + networkx, and Graphviz for SVG. No Rhino required. The Roslyn extractor does not compile project references or verify runtime routes.',
 '', '## 7. Admission and next audit',
 '**WP-22 R1 STATIC PASS. Full physical/normative architecture qualification: HOLD.** Next WP-22 R2: semantic type binding, runtime edge instrumentation, full device roster and combined annual SCC acceptance.', '']
report='\n'.join(lines)
(out/'WP22_R1_AUDIT_REPORT.md').write_text(report,encoding='utf-8')
print('physical contracts',len(contracts),'gaps',len(gaps),'report bytes',len(report))
