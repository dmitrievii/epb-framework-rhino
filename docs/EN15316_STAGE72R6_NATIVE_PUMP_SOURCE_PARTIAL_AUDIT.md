# Stage 7.2R6 — Native Pump Equipment Authoring and Source-Driven Hourly Receipts

**Classification:** DEVELOPMENT SOURCE RELEASE — SOURCE-VALIDATED, PRODUCTION H5050 OWNERSHIP HOLD.
**Date:** 2026-11-01. **Baseline:** Stage 7.2R5 complete Source ZIP.

## Single physical/normative calculation architecture

EN 15316 and ÖNORM H 505x are implemented as complementary methods within one effective physical calculation. No competing normative executor, no duplicated electricity posting, no fictitious division of a shared pump's electrical energy among heating and DHW. Existing physical operators from R3 remain the single computation point; national inputs and coefficients remain in their applicable H505x interfaces.

## Implemented

1. `Stage72R6NativePumpSourceClosure.FrozenPump`: persistent physical `PumpId`, strict `HYDRAULIC_PUMP:<PumpId>` equipment node, circuit/service links, installation zone, hydraulic design limits, motor-heat location, native H5050 component path, and stable device/topology evidence. Duplicate circuit or component owners rejected. Cooling and heating/DHW mixed service topology rejected pending verified separate architecture.
2. `StageGZoneAssignmentComponents` and `StageGStage5EFrozenTopologyHeatBasisRuntime`: Zone Manager > Systems > Devices & H505x raw pump roster, parse/validate, project serialization and restoration, frozen model fingerprint, and runtime handoff. This is a text-entry authoring surface, **not** an interactive pump catalogue or hydraulic schematic editor.
3. `EawCalculationRequest` / `EawOrchestrationResult`: optional frozen pump registry and actual independent hourly source inputs for both SITE and REFERENCE. Missing inputs are explicitly blocked, not synthesized.
4. `Stage72R6NativePumpSourceClosure.Bind`: 8760/8784 hourly series completeness, source method/year/identity immutability, physical first law, pressure-flow work, design/rated power and operating hours, circuit thermal split exactness, and **monthly kWh equality with independently identified native H5050 components**. No post/rebase of H5050 numbers.
5. Orchestration: automatically feeds source-matched device receipts into Stage 7, R4 and R5, checks all imported H5050 electrical devices when native source evidence is present, and exposes a production electrical closure property that requires successful R4 and R5 audits. If a pump is authored but source evidence or ownership is absent, H5050 module status is **Partial** and a specific R6 diagnostic is emitted, while already computed national numerical totals remain unchanged.

## Crucial distinction between completed implementation and missing integration

The current `Phase44ComponentRuntime` passes `NativeFrozenPumps` from Zone Manager, **but does not automatically produce `NativePumpHourlySources` or `NativeSharedThermalServicePlansByClimate`** from the ordinary production solver. Its populated pump registry therefore triggers a source-missing HOLD. A user or integration calling the orchestration request directly can supply independent source hour records, with full fixture-backed numerical validation.

The ordinary production H5056/H5058 calculators currently do **not** expose a proven one-physical-pump/hour source for the full range of systems. Converting H5056/H5058 **monthly** aggregates to hourly individual-pump receipts is forbidden. Native H5050 components are likewise frequently aggregates and not independently identified devices. Therefore neither the R6 pump-match test nor the R5 synthetic complete-electricity test constitutes a certificate of automatic H5050 closure in real projects. The `ProductionH5050Closed` property of the narrow R6 ingress result is deliberately false; the orchestrator's higher-level `Stage72R6ProductionElectricalOwnershipClosed` requires R6 source match, R4 pump replay and R5 whole-electricity source-device audit.

No new generator fuel or auxiliary kWh is posted. No new independent ledger has been created. No arbitrary heat/electricity shares introduced.

## Validation

| Executed check | Observed result |
|---|---:|
| Stage 7.2R6 native pump source | 27/27 PASS (8760 & 8784; 2 scenarios; negative tests) |
| Stage 7.2R5 whole electrical ownership | 33/33 PASS |
| Stage 7.2R4 physical pump ownership | 21/21 PASS |
| Stage 7.2R3 clauses/pump/distribution | 1357/1357 PASS |
| Stage 7.2R2 effective equations | 398/398 PASS |
| Shared thermal services | 22/22 PASS |
| Stage 7 integrated physical audit | 26/26 PASS |
| EN 15316-3 | 28/28 PASS |
| H5057/H5058 | 105 checks, no failures |
| EN 15316-5 Stage 6C9 shared plant | 31/31 PASS |
| .NET 8 Grasshopper monolithic strict stubs | 0 errors / 0 warnings |
| Stub monolithic cold-load | 135 GH components; 2427 source-defined types; 0 external IVANCALC DLL |

The source-hour positives are **synthetic fixture validations**, NOT measured operational data or independent normative reference cases. Full H5050 dynamic pump production behavior, UI in actual Rhino 8 on Windows, certification and a cross-zone annual building reference example remain unverified.

## Follow-on implementation needed for real source admission

1. Extend Zone Manager to a strongly typed physical pump and circuit editor with persisted `PumpId` and actual linkage to canonical distribution topologies.
2. Generate true per-hour pressure/flow/operating-mode/electricity/thermal-zone receipts from each physical pump in the native solver (or validated interval meter) for both climates. The source must be the existing unified EN/H505x method; no parallel runner. No national coefficient may be guessed.
3. Independently resolve original native H5056/H5058/H5057/other H5050 electricity components to physical equipment; run exact 12-month comparison and R4/R5 disjointness check. For shared devices with no national assignment law, preserve the physical device's undivided electricity and keep H5050 national disaggregation blocked.
4. Test actual Windows/Rhino 8 Grasshopper Project → Zone Manager → EPB Model → Calculate, saved model restoration, annual/regression and multi-device/multi-zone systems.

## Developer replay

On Windows: use `scripts/RUN_STAGE72R6_NATIVE_PUMP.bat`, then original root `build.bat` and `install.bat` (only when native Rhino 8 dependencies are available). On Linux: `scripts/RUN_STAGE72R6_NATIVE_PUMP.sh`, with .NET 8 and access to locally cached required restore assets. The Linux stub build is NOT a replacement for native Rhino testing.
