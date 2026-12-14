# EPB Rhino — Stage 6C.7: Unified multi-source storage and H5056/H5050 boundary

**Source:** Stage 6C.6 ZIP `IVANCALC_Eaw_EPB_EN15316_5_STAGE6C6_METHOD_A_B_MIXED_STORAGE_SOURCE.zip`.
**Status:** Verified *physical* hourly/mensual ledger and climate-specific H5050 audit interface. **Not a fully production-posted H5056/H5050 generator replacement and not independent confirmation of exact EN 15316-5 A/B method conformity.**

## 1. Architectural conclusion

A common physical tank with more than one heat source has **one** temperature/enthalpy state, one loss ledger, and a shared delivery to DHW/heating. No split of discharged tank heat between solar, HP and boiler is mathematically observable after mixing. Consequently no new `solar fraction` control or proportional useful solar attribution is invented.

The required conservation boundaries are:

`initial tank enthalpy + accepted source heat = delivered heating + delivered DHW + ambient exchange + final tank enthalpy`.

At each hour, source identities remain fixed and separate: `collector → tank accepted`, `heat pump → tank accepted`, `boiler → tank accepted`. For non-solar generators a separate independently evidenced carrier input must be supplied. No fuel/electricity is computed by guessing a device efficiency. Collector pumping is owned by EN 15316-4-3, not again by the EN 15316-5 store.

**Critical separation:** an EN 15316-5 storage-service output is NOT automatically an EN 15316-4-3 solar useful-heat output. The old `H5056En15316Part43NativePosting.Prepare()` is a solar-only receipt and would fail or misrepresent mixed-source delivery. Stage 6C.7 deliberately does not call it on mixed tank outputs. Replacing H5056 carrier and generator rows requires an atomic separately reconciled H5056/H5050 ownership contract; that source-line transaction is not yet implemented.

## 2. New native C# files

- `src/IVANCALC.Eaw.Grasshopper/Runtime/Stage6C7UnifiedStorageLedgerRuntime.cs`: complete-calendar step series (8760/8784 hours), stable source/port/HX/pump topology across hours, Method A/B tank stepping, optional EN 15316-4-3 four-pass solar transaction, separate independently evidenced non-solar generator carrier inputs, one physical tank, monthly roll-ups, boundary continuity, first-law residuals, duplicate-solar-posting blocker. Intra-hour source priorities follow the existing Stage 6C.6 numerical controller and are not independently EN 15316-5 certified.
- `src/IVANCALC.Eaw.Orchestration/EawUnifiedStoragePhysicalEvidence.cs`: independent, climate-specific H5050-side 12-month typed evidence with source-by-device provenance and validation.
- `src/IVANCALC.Eaw.Orchestration/EawCalculationRequest.cs`: optional `NativeUnifiedStorageEvidenceByClimate` input; defaults empty and does not change existing Grasshopper calculation semantics.
- `src/IVANCALC.Eaw.Orchestration/H5050ScenarioMaterializer.cs`: validates the physical ledger in both real H5050 climate scenarios; refuses a mixed-tank source-neutral result that is simultaneously posted to the same physical tank as solar-only generation. Refuses the same physical tank independently registered under two zones without shared-plant evidence. Emits explicit `PHYSICAL-AUDIT` diagnostic, with **no independent carrier ledger posting**.
- `tests/IVANCALC.Eaw.EN15316Part5Stage6C7.Tests`: independent .NET8 test executable for two one-year model runs, source/carrier consistency, frozen topology, mixed classification, climate and continuity protections.

## 3. Normative clause coverage vs unresolved work

| Boundary | Present executable coverage | Open normative work |
|---|---|---|
| EN 15316-5:2017 §6.4.3, Method A | Stage6C6 stratified finite-volume implementation, source ports, first law, 8760-hour Stage6C7 repeat | Full independent clause-by-clause validation of formulas (3)-(18), product-specific stratified topology and controls |
| EN 15316-5:2017 §6.4.4, Method B | Existing one-volume implementation, full-calendar state continuity and annual/monthly closure | Original calculation order, setpoint clipping, auxiliary mass flow, backup logic equations (19)-(29) reference validation |
| EN 15316-5:2017 §§6.4.5–6.4.7 | Existing owned standby loss and recovery factors; new calendar aggregation | Independent published normative validation and true thermal zone heat feedback |
| EN 15316-4-3:2017 Method 3 | Four collector↔tank iterations, final pass alone commits, previous iteration *same hour* cap (agreed physical adjudication) | Solar collector multi-device topology not yet supported |
| H5056/H5050 | Typed climate-specific storage evidence; explicit guard against duplicate shared tank/solar-only posting | **Atomic native generator carrier rebase** (boiler/HP/solar, pumps, environmental heat, H5056 monthly service and H5050 carrier ledger), plus per-device active Zone Manager authoring |

## 4. Invariants and intentional fail-closed behavior

1. Twelve distinct monthly records and all consecutive hours are mandatory; site and reference climate evidence cannot be interchanged.
2. Storage physical ID comes from existing Zone Manager persisted identity, never inferred by matching tank volume.
3. Generator source IDs and heat ports, exchanger UA, installed power, pump IDs/powers, demand ports, DHW priority and recovery fractions remain frozen through a run. Hourly offered heat, authorization, operating duration, ambient and supply temperatures are operating data.
4. Each accepted non-solar generator requires an independently evidenced final-carrier receipt, matched against actual accepted heat. The implementation does not infer fuel consumption from a default COP/efficiency.
5. Every hour and every month must conserve heat at the physical storage boundary. All day/night and source changes retain prior state.
6. `HasMultipleHeatSources` is computed from accepted heat of distinct physical devices across the **whole year**, not just simultaneously within one hour. It is independently checked again at the H5050 typed boundary.
7. A mixed tank's *total* delivered heat may not be posted as solar-only useful heat, and a pump cannot be billed both through the collector and storage.
8. Legacy H5056/H5050 accounting remains unchanged when optional physical evidence is absent. When evidence is supplied, it is validated but **not independently monetized or treated as native energy posting**.

## 5. Tests executed in this environment

- Stage 6C.7: **32/32 assertions** plus two 8,760-hour conservation-ledger runs (one homogeneous Method B and one stratified Method A). These are repeated checks, not independent published normative examples.
- Stage 6C.6: **8,984/8,984 PASS**.
- Stage 6C.5: **50/50 PASS**.
- Stage-H: **114/114 PASS**.
- Stage 6B.6: **30/30 PASS** (after project assets restore).
- Strict-stub .NET 8 monolithic build: **0 errors, 0 warnings**.
- Monolithic cold-load (after monolithic rebuild): **133 Grasshopper components**, no external IVANCALC assemblies; 3,735 total CLR types / 2,243 source-defined, exact roster SHA-256 frozen in new Stage6C7 census.
- Native Windows Rhino8 GHA and actual Zone Manager end-to-end dispatch **not tested** in this Linux environment.

## 6. Release decision

**Suitable as source-level physical calculation and native H5050 audit interface. Not yet suitable to enable automatic mixed-source H5056/H5050 final-energy posting.**

Next required implementation is an atomic generator + storage replacement: check that every native source ID corresponds to one existing H5056 generation device and carrier row, replace precisely those H5056 loss/aux/generation entries, recompute the H5050 carrier ledger exactly once, preserve unrelated devices, and rerun independent cross-carrier checks. If an existing national storage row is aggregated or a generator ID is missing, hold rather than allocate a guessed fraction.
