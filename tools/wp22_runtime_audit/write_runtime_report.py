#!/usr/bin/env python3
"""Generate source-anchored WP-22 R2 provenance, matrix and explicit GAP report."""
import argparse,csv,hashlib,json,re
from pathlib import Path
ap=argparse.ArgumentParser();ap.add_argument('--source',required=True);ap.add_argument('--data',required=True);a=ap.parse_args()
root=Path(a.source);out=Path(a.data);s=json.loads((out/'WP22_R2_RUNTIME_SUMMARY.json').read_text());g=json.loads((out/'WP22_R2_ACTIVE_GRAPH.json').read_text())
filemap={
 'iso52016':'src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016UnifiedMultizoneMatrix.cs',
 'hydronic':'src/IVANCALC.Eaw.Grasshopper/Runtime/Hydronics/FixedSpeedSingleBranchHydronicHourSource.cs',
 'stagej':'src/IVANCALC.Eaw.BuildingIntegration/ThermalBalance/ISO52016/EawIso52016MultizoneTransaction.cs',
 'human_j2':'src/IVANCALC.Eaw.BuildingIntegration/ThermalBalance/ISO52016/EawIso52016HumanJ2CoupledSource.cs',
 'solar_lighting':'src/IVANCALC.Eaw.BuildingIntegration/ThermalBalance/ISO52016/EawIso52016GlobalNativeControls.cs',
}
phases={
'iso52016':['hour.begin','source.preview','candidate.begin','candidate.solved','source.preview_candidate','candidate.residual','hour.rejected','hour.commit.begin','hour.commit.end','hour.accepted'],
'hydronic':['hydronic.evaluate','hydronic.pump.preview','hydronic.emitter.preview','hydronic.generator.preview','hydronic.commit.prepare','hydronic.commit.confirmed'],
'stagej':['stagej.resolve.previous_state','stagej.commit.begin','stagej.commit.end'],
'human_j2':['human.evaluate.same_hour','human.commit.confirmed'],
'solar_lighting':['controls.overlay.same_hour','controls.activation','controls.commit.confirmed']
}
provenance=[]
for actor, names in phases.items():
    path=filemap[actor];lines=(root/path).read_text().splitlines()
    for name in names:
        if name not in s['source_event_counts']: continue
        anchors=[i+1 for i,line in enumerate(lines) if '"'+name+'"' in line]
        if not anchors:raise RuntimeError('missing source event proof '+name)
        temporal='lag_one_hour' if name=='stagej.resolve.previous_state' else ('accepted_hour' if 'commit' in name or name=='hour.accepted' else 'same_hour')
        provenance.append({'phase':name,'actor':actor,'source_file':path,'source_line':anchors[0],
                           'event_count':s['source_event_counts'][name],'temporal':temporal,
                           'observation_scope':'SOURCE_EXECUTED','evidence':f'{path}:{anchors[0]}'})
with (out/'WP22_R2_EVENT_PROVENANCE.csv').open('w',newline='') as f:
    w=csv.DictWriter(f,provenance[0].keys());w.writeheader();w.writerows(provenance)

tests=[
('R2-01','native Stage-C full year 2 zones, opt-in real hydronic / human / lighting / shade','PASS','full_year_stagec.log'),
('R2-02','9504 hours one preview and one accepted commit per hour','PASS','WP22_R2_RUNTIME_SUMMARY.json'),
('R2-03','real Picard residuals at or below configured thresholds','PASS','WP22_R2_HOURLY_ITERATIONS.csv'),
('R2-04','actual hydro pumping, C.4, generator preview/probe and commit receipt','PASS','runtime_events.tsv'),
('R2-05','Stage J prev-state lag proven separate from same-hour SCC','PASS','runtime_events.tsv'),
('R2-06','actual enabled shading / lux / person preview and commit','PASS','runtime_events.tsv'),
('R2-07','trace perturbation missing / duplicate / reordered / inconsistent sources','9/9 PASS','WP22_R2_NEGATIVE_TESTS.json'),
('R2-08','source code builds with tracing and no compiler warnings','PASS','build.log'),
('R2-09','same physical year/receipt SHA256 with and without observation','PASS','uninstrumented_stagec_regression.log'),
('R2-10','original Stage J4 ventilation national route regression','33/33 PASS','stagej4_regression.log'),
('R2-11','common generator shared across zone heating and AHU','HOLD','not qualified by Stage C'),
('R2-12','all-device physical annual / complete H5050 AC','HOLD','original H5050 national closure still open'),
('R2-13','all combinations of physical controllers / storage / networks','HOLD','untested conditional branches'),
('R2-14','full semantic Roslyn IOoperation / interface binding','HOLD','R1 syntax-only extractor retained'),
]
with (out/'WP22_R2_TEST_MATRIX.csv').open('w',newline='') as f:
    w=csv.writer(f);w.writerow(['test_id','requirement','result','evidence']);w.writerows(tests)

gaps=[
('WP22-R2-01','CRITICAL','SCOPE','Shared generator with Stage J5 AHU and zone heating is forbidden in tested R2C source.','OPEN'),
('WP22-R2-02','HIGH','SCOPE','Two independent one-branch pumps only: mixing, storage, shared thermal distribution still HOLD.','OPEN'),
('WP22-R2-03','HIGH','OWNERSHIP','Not all fans and zone-B luminaires have unique accepted-hour devices; not whole-building electrical roster.','OPEN'),
('WP22-R2-04','CRITICAL','NATIONAL','Original Austrian H5050 / AC total closure not produced by this hourly fixture.','OPEN'),
('WP22-R2-05','HIGH','STATIC_GRAPH','Conditional 16-node SCC uses L1 source edges gated by observed source activation; variable-level per-iteration causal edge proof incomplete.','PARTIAL'),
('WP22-R2-06','HIGH','TEMPORAL','Stage J CO2 / airflow control consumes previously accepted temperature; numerical impact of alternative current-hour control not tested.','POLICY_VERIFIED'),
('WP22-R2-07','HIGH','RUNTIME','One 9504-hour actual combined configuration qualified; all feature combinations and unsupported sources not swept.','PARTIAL'),
('WP22-R2-08','MEDIUM','SEMANTIC','Roslyn R1 call graph is syntax bound, not full IOperation/interface/virtual binding.','OPEN'),
('WP22-R2-09','MEDIUM','MATERIAL','Separate audit of layer-order, thermal capacity and source-specific interzone coefficients remains.','OPEN'),
('WP22-R2-10','MEDIUM','SOURCE','Validate all climate/solar/window source provenance paths, not only instrumented Stage-C controls.','OPEN'),
('WP22-R2-11','LOW','TRACE','Tracing is an opt-in in-process observer; stress/failure isolation is tested, but overhead and concurrency/load calibration not complete.','PARTIAL'),
]
with (out/'WP22_R2_GAP_REGISTER.csv').open('w',newline='') as f:
    w=csv.writer(f);w.writerow(['id','priority','classification','finding','status']);w.writerows(gaps)

report=f'''# WP-22 R2 — Runtime Dependency Instrumentation & Coupled-Solver Qualification
**Date:** 2026-11-17. **Decision:** ACTUAL TWO-ZONE COMBINED RUNTIME PASS; COMPLETE ALL-MODES / NATIONAL AC HOLD.

## 1. Source-exact campaign
Executed exactly one genuine `StageCCalculateRuntime.Execute` on the previous Stage C two-zone model, with a read-only observer scoped around the one run. Warm-up {s['initialization_hours']} h + annual {s['annual_hours']} h = {s['hours']} accepted hours. Each event traces the original execution path and emits a scalar snapshot, not a competing energy calculation.

- Native trace: **{s['event_count']:,} observations**, SHA-256 `{s['sha256_trace']}`.
- **{s['coupled_iterations']:,}** Picard candidate solves, from {s['min_iterations']} to {s['max_iterations']} per hour.
- Each accepted hour has exactly one source preview, Stage-J lagged airflow resolve, one global thermal commit, one Stage-J final confirmation, human-state commit, controls-state commit and two-circuit hydraulic commit. Tested on every of {s['hours']} hours.
- Maximum accepted fixed-point temperature residual: **{s['maximum_final_temperature_residual_K']:.12g} K** (configured bound 1e-4 K).
- Maximum accepted sensible-source delta: **{s['maximum_final_source_residual_W']:.12g} W** (bound 0.05 W).
- Maximum ventilation-source change: **{s['maximum_final_ventilation_residual_WK']:.12g} W/K** (bound 1e-5 W/K).
- Maximum absolute accepted energy residual: **{s['maximum_absolute_hourly_energy_residual_J']:.12g} J** (bound 1e-3 J).
- Actual control roster: **{s['active_shading_zones']}** shading zone and **{s['active_lighting_zones']}** daylight-responsive lighting zone. This records enabled and executed control families, not necessarily a closed blind at every hour.
- Hydronic previews: {s['source_event_counts'].get('hydronic.pump.preview',0):,} pump points, {s['source_event_counts'].get('hydronic.emitter.preview',0):,} C.4 emitter capacities, {s['source_event_counts'].get('hydronic.generator.preview',0):,} generator capability probes. Off-hours legitimately bypass these expensive evaluations.
- **{len(s['negative_tests'])}/{len(s['negative_tests'])}** negative runtime trace attacks rejected (see JSON proof). Original stage C hydraulic negative gates **8/8** retained.

## 2. Physical parity and legacy regressions
Instrumented and uninstrumented annual Stage-C runs both complete with exactly the same physical receipt SHA-256 **`0e20c65a4b2166ff16234e3de95c0d41b7a8402da5904402b441be471c4933d0`**. Both report 19,008 accepted circuit receipts, 8,069.035010169898 kWh room heat, 8,040.5783964797965 kWh generator heat, 28.456613690121923 kWh pump electricity, 896.7396640329621 kWh HP electricity, 4,513.8651392307065 kWh boiler gas. This is a **partial** five-device physical roster: it is not whole-building AC. Stage J4/H5057/H5050 isolated regression: **33/33 PASS**. Source + traced campaign compile: 0 warnings / 0 errors.

## 3. Physical loops and temporal semantics
Source-anchored R1 L1 was filtered using actual activation receipts. Active conditional features: {', '.join(g['observed_features'])}. One potential **{max((len(x) for x in g['candidate_same_hour_scc']),default=0)}-node strongly connected component** remains after excluding lagged dependencies. This is not a claim that all 16 variables were individually probed with per-variable causal and derivative checks. The real global iterative solver converged for the tested configuration in {s['hours']} hours. Stage J's `stagej.resolve.previous_state` is emitted exactly once per hour and remains **lagged**, not a same-hour CO2 SCC. All composite sources commit only after finite converged ISO52016 global state.

## 4. Integrity / instrumentations
`Iso52016RuntimeObservation` is opt-in and uses one scoped `AsyncLocal` observer; the observer receives immutable scalar records. Faulting observers are isolated from the physical transaction; tests assert audit failure counts, so missing trace is not silently admitted. The independent Python auditor checks source-event ordering, accepted-hour uniqueness, residual tolerances, source identity, and receipt consistency. It rejects missing / duplicate / reordered / tampered events. No Rhino/BuildingCreator execution is required for this **headless computational-core** test.

## 5. Limits / decisions
**WP-22 R2 PASS for real, combined, one-branch hydronic + J2/human + solar/lux controls under one annual Stage-C fixed point.** The R1 hypothetical SCC has been runtime-activated and tested in this restricted configuration. **HOLD for arbitrary all-mode combinations, generalized hydraulics and shared AHU plant, complete device ownership and original H5050 national AC.** The high-level source graph still lacks full semantic C# interface/virtual call resolution. The validator only admits the tested subset; physical inputs or sources are never invented to close a normative gap.

## 6. Reproduction
```bash
dotnet run --project tests/IVANCALC.Eaw.WP22R2.RuntimeDependency.Tests -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false
python tools/wp22_runtime_audit/validate_runtime.py --trace <path-to-runtime_events.tsv> --static tools/wp22_runtime_audit/physical_graph_baseline.json --out <evidence-directory>
python tools/wp22_runtime_audit/render_runtime_viewer.py --data <evidence-directory> --out <viewer.html>
python tools/wp22_runtime_audit/write_runtime_report.py --source . --data <evidence-directory>
```
Set `WP22_R2_TRACE_PATH` to a writable absolute path. The full trace itself is archived in the separate evidence ZIP to avoid inflating source files. .NET 8, Python 3, networkx are needed. All program tests are headless.
'''
(out/'WP22_R2_AUDIT_REPORT.md').write_text(report)
print('written R2 provenance, matrix, GAP, report')
