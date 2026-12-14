# Stage 6F.4 — EN 15316-4-8 / ISO 52016 / H5056–H5050 / EN 15316-5

**Status: PARTIALLY IMPLEMENTED, FAIL-CLOSED integration source release. NOT CERTIFICATION-READY.**

## Proven source baseline

- Source ZIP: `IVANCALC_Eaw_EPB_EN15316_4_8_STAGE6F3_NATIVE_HOURLY_OWNERSHIP_FULL_SOURCE.zip`, SHA-256 `5ba8d4a355f8ae1407922ff3ec5fd6c90f1094a72ba4add65b4a88a10cc27b41`, 2,964 entries, CRC PASS.
- Python v1.1 reference remains unchanged in the baseline. Stage6F2 Python ↔ C# comparisons established earlier; the normative physical methods were not rewritten here.
- Relevant existing code: `EawIso52016HourlyExecutor.ExecuteWithTrace` supports `terminalCapacities` **inside** the hour-by-hour evolving state, not a post-processing clamp; `StageHPhysicalStorageRuntime.Step` implements physically balanced homogeneous research tank transactions; `H5050NativeEn48HeatingCoupling.Apply` verifies source-exact national generator energy and auxiliaries and refuses unilateral H5050 posting.

## Implemented Stage6F4 code

1. `src/IVANCALC.Eaw.Grasshopper/Runtime/Stage6F4ThermalFeedbackRuntime.cs`
   - Opt-in physically constrained **single** ISO 52016 run via existing `ExecuteWithTrace` with `terminalCapacities`; any insufficient capacity changes the evolving hourly operative/air temperature.
   - Requires a full time-axis capability schedule with PRODUCT/Zone Manager provenance for **every** affected zone, all frozen device IDs and true per-room manufacturer-rated direct-room capacity. No rated input→useful heat guess and no implied power supply in uncovered zones.
   - Validates delivered ISO energy equals the *same executed* EN 15316-4-8 room heat; refuses misleading evidence if the generator actually produces less than the modeled terminal delivery.
   - Only the explicit `EawModel.Stage6F4TerminalCapacitySchedules` path runs the constrained solver. Without this data the baseline Stage6F3 behavior remains, and NO thermal-feedback completion is claimed.
2. `src/IVANCALC.Eaw.Grasshopper/Runtime/Stage6F4En48HydronicStorageBridge.cs`
   - Strict single source, single water-heating circuit, single homogeneous physical tank, unique hour/zone/system/calendar/frozen product; consumes the already computed EN48 *water* heat **without re-running generation**.
   - Executes the existing physical Step for the full year with authored tank, supply-temperature, heating-circuit-demand and service-temperature vectors; rejects **all** unaccepted charge in the absence of an explicit dump/return source. Tracks accepted charge, useful circuit delivery, signed ambient exchange, inventory change and unserved heat. Water heat remains disjoint from direct room heat.
   - Supports heating-only ideal direct energy exchange; not a certified EN15316-5 Method A/B, not stratification, not tank-in-tank DHW, not a finite hydraulic exchanger, not mixed plants, no invented back-up and NO national fuel posting.
3. `src/IVANCALC.Eaw.Grasshopper/Runtime/Stage6F4HydronicCalculateRuntime.cs`
   - Opt-in from the *same* EN48 Calculate ledgers (`EawModel.Stage6F4HydronicBindings`). Rejects another independently dispatched storage for the same physical system. Preserves results in `EawCalculationResultData.Stage6F4AcceptedHydronicStorage` as **non-additive** physical evidence.
4. `src/IVANCALC.Eaw.Orchestration/H5056En48Stage6F4AtomicReplay.cs`
   - All-or-nothing transaction coordinator: externally executed **complete native H5056 replay** → new H5050 materialization from **that H5056** → existing Stage6F3 source-exact device and carrier/auxiliary checks → publication of a pair of immutable ledgers. Does not mutate the original ledgers, does not independently create generation fuel, and preserves unowned electricity and services.
   - **Dependency remains OPEN:** native EN48 source-injection into the H5056 normative equations and a verified H5056 full-replay callback are not yet wired from Zone Manager. The transaction cannot be treated as completed H5056 automatic rebase merely because a coordinator exists. Validation is limited to self-consistent supplied source ledgers and ordinary provenance metadata; it cannot independently attest a caller's complete normative replay implementation.
5. `src/IVANCALC.Eaw.Grasshopper/Runtime/StageCCalculateRuntime.cs`: opt-in physical constrained solve, generator consistency proof, storage acceptance and non-additive read-only result plumbing. No parallel ISO simulation or duplicate generator dispatch.

## Tests and quality gates

- Core monolithic Grasshopper Linux/.NET 8 API-stub build: 0 errors, 0 warnings (executed).
- 23/23 Stage6F4 physical tests: positive and negative water-storage exchange and zone-generator conservation (executed).
- Legacy numerical/contract regressions must be reported separately after build/restore; **never claim native Windows Rhino runtime validation**.
- Not yet an E2E test of the opt-in thermal-feedback execution on real authored Grasshopper models and actual Rhino 8.

## OPEN / NOT COMPLETED

- Full production H5056 recalculation with source-owned EN48 fuel, generation losses and generator auxiliary in the same national source model. H5050 is only allowed to follow **successfully recalculated** H5056, never to independently modify a row.
- Coupled thermal feedback for multiple system types, AHU terminal dynamics, water-to-room feedback through distribution/emitters, and transfer between EN48 and non-EN48 zones (guarded by refusal).
- Storage EN15316-5 certified thermodynamics, multiple generators to shared physical tank, water/air coupling when tank cannot accept all water heat, and DHW service allocation.
- Typed full Zone Manager GUI authoring for new optional vectors; Native Windows Rhino 8, GH document roundtrip.
- Source-level independent 2017 numerical examples beyond Python v1.1.

**Conclusion:** Stage6F4 is an honest implementation of bounded physical feedback and exclusive tank acceptance with a safeguarded atomic H5056/H5050 *interface*, not a fully closed certified Stage6F4 end-to-end system. Unsupported paths fail explicitly, rather than allocating energy or fabricating national coefficients.
