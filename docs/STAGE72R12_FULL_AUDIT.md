# Stage 7.2R12 — Full technical audit (partial normative closure)

## Release status

**PARTIAL FULL SOURCE.** Native one-zone-per-circuit **space-heating** emission + nonrecoverable pipe distribution recalculation and source-linked ISO 52016 fixed-point execution are implemented. **Ordinary Grasshopper Calculate integration, cooling/DHW/generator/storage coupling, and H5050 production closure: HOLD.** This is neither a full national normative compliance certificate nor a real Windows/Rhino 8 acceptance test.

## Source baseline

R11 source archive `IVANCALC_Eaw_EPB_EN15316_STAGE72R11_NATIVE_COUPLED_ITERATION_PARTIAL_FULL_SOURCE.zip`, exact SHA-256 logged in release manifest. No dual normative profiles or parallel energy ledgers introduced. Root installation scripts (`build.bat`, `install.bat`) preserved.

## New executable files

- `src/IVANCALC.Eaw.Grasshopper/Runtime/Stage72R12ProductionNativeCircuitRecalculator.cs`: `INativeCircuitRecalculator` **production implementation for the documented heating-only scope**, calls existing `StageGEn15316Part2HourlyDeliveryRuntime.Reconcile` and `StageHHourlyHeatingCircuitRuntime.Evaluate` on each source hour. Demand remains bounded by independently sourced available heat. Pipe heat is sourced from a frozen nonrecoverable UA; zero heat delivery gives zero assumed operation. Physical source evidence, topology, climate, hour axes and exclusivity are checked.
- `src/IVANCALC.Eaw.Grasshopper/Runtime/Stage72R12AutomaticHeatingCalculateRuntime.cs`: automatically creates first-pass *hourly* heating circuits from a **real baseline ISO 52016 execution** and calls R11/R10 ISO thermal–hydraulic iteration. Checks that each source circuit has identical terminal capacities and outdoor weather as its own ISO climate axis. `TryExecute` returns diagnostic HOLD on expected validation failure. **The class is an explicit runtime API and is not yet called by ordinary GH Calculate.**
- `tests/IVANCALC.Eaw.Stage72R12.ProductionNativeCircuit.Tests`: full annual ISO fixture and source-guard tests; the R11 fixture is retained for independent regression.
- `specification/phase7_23/phase7_23_12_stage72r12_production_heating_circuit_partial_monolithic_component_snapshot.json`: strict assembly type inventory.

## Effective physical operators and normative boundaries

| Operation | Executed by | Qualification |
|---|---|---|
| Independently bounded hourly terminal delivery | Existing EN15316-2 physical `Reconcile` | Sourced available heat, physical limiter; **not** universal Annex B national performance |
| Heating circulation curve and nonrecoverable pipe UA | Existing Stage H H5056 §5.3 heating curve | Limited hourly engineering interpretation, **not** monthly national final-energy calculation |
| Pump hydraulic / electric physics | R9→R8→R7→R6, original R3 equation operator | Only separately frozen hydraulic and device inputs; no duplicate pump electrical posting |
| Thermal zone response | Actual `EawIso52016HourlyExecutor` through R10/R11 | Verified re-execution; strict independent pointwise closure and HOLD on failed convergence |
| H5056/H5058/H5050 monthly final energy | Existing national calculation only | **No new electric, generator-fuel or monthly final energy postings** |

Not admitted: cooling, DHW, multiple physical circuits per zone, unverified shared mixing headers, implicit storage/gen dispatch, internal recoverable pipe heat, missing user-authored available terminal capacity, climate vector mismatches, nonconverged original thermal/hydraulic feedback. Missing electrical provenance remains HOLD.

## Test matrix (Linux .NET8 + Grasshopper stubs)

| Test | Result |
|---|---|
| Stage 7.2R12 production heating source + ISO integration | **33/33 PASS** |
| Stage 7.2R11 actual ISO fixed-point | 15/15 PASS |
| Stage 7.2R10 actual ISO feedback | 9/9 PASS |
| Stage 7.2R10 physical thermal checks | 12/12 PASS |
| Stage 7.2R9 | 17/17 PASS |
| Stage 7.2R8 | 18/18 PASS |
| Stage 7.2R7 | 23/23 PASS |
| Stage 7.2R6 | 27/27 PASS |
| Stage 7.2R5 | 33/33 PASS |
| Stage 7.2R4 | 21/21 PASS |
| Stage 7.2R3 | 1,357/1,357 PASS |
| Stage 7.2R2 | 398/398 PASS |
| Stage 7.2 shared thermal | 22/22 PASS |
| Stage 7 integrated physical | 26/26 PASS |
| EN15316-3 selected physics | 28/28 PASS |
| H5057/H5058 national coefficient checks | 105 checks, 0 failures |
| EN15316-5 Stage6C9 shared plant | 31/31 PASS |
| Grasshopper monolithic stub .NET 8 build | 0 errors, 0 warnings |
| Monolithic cold-load | 135 GH components, 2,455 source-defined types, 0 external IVANCALC assemblies |

The project includes original reference/validation data. Tests use engineered fixture model/source capacities; they do **not** prove real equipment measurements, complete EN15316 applicability, or physical comfort performance of all services.

## Blockers for full R12 requested scope

1. Ordinary Calculate remains split into monthly national calculation and hourly building calculation; it does **not** automatically invoke `Stage72R12AutomaticHeatingCalculateRuntime` with both SITE/REFERENCE climates and physical available terminal capacities. The new entry is callable, not default-wired.
2. Zone Manager does not author complete per-hour independent generation/storage dispatch for all services. Available terminal capacities can be authored for the supported path only; no monthly-to-hourly disaggregation is allowed.
3. No native complete emission–distribution *network graph* with recoverable losses, cooling/dehumidification and DHW recirculation; existing H5056 heating curve applies only to narrow scope.
4. Generator, storage, shared-source fuel/electricity, H5050 electrical device identity and national scenario ownership remain outside the R12 automatic path. No H5050 ledger replacement implemented.
5. Real Rhino 8/Windows .gha installation and end-to-end GH UI use not tested here.

**Decision: R12 partially implemented and numerically/build validated. Production H5050 Closure = HOLD. Do not label full normative integration COMPLETE.**
