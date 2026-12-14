# EPB Rhino — Stage 7.2R9 Full Technical & Normative Audit

Date: 2026-11-01. Baseline: Stage 7.2R8 Full Source ZIP, SHA-256 `205d769b2048acb93c7e2b3ce55b21dd79b43ae56c2bc053055985edd7ae1fac` (verified locally). Release class: **PARTIAL SOURCE / PRODUCTION H5050 HOLD**.

## Scope and executed implementation

1. `Stage72R9NativeHourlyCircuitGenerator.cs` introduces independently supplied source-hour thermal circuit receipts and solves one full physical hourly pump-network operating point for each declared circuit and physical pump, both climate scenarios, 8760/8784 hours.
2. Explicit hydraulic / thermal source equations are internally checked by replay through **unchanged R8**, then **R7 → R6 → physical R4/R5 electrical ownership audits**. One pump electricity receipt is owned once per hour; neither pump electricity nor shared generator fuel is distributed to services based on thermal energy ratios. H5050 is not mutated.
3. Shared-header thermal flux mixing requires declared independent evidence. Motor losses to `FLUID`, `ZONE`, `AMBIENT` follow physical location. A zone motor heat event must be attached to an explicitly named circuit whose distribution zone equals installation zone.
4. `EawCalculationRequest` and orchestrator accept both climate source years, reject concurrent producer owners, and route the true source into R9 and downstream. Missing source data return HOLD and leave H5050 numerical totals unchanged.
5. `EawModel` transient source-year contract plus Zone Manager persistent R9 common-header routing: editor, source parser, frozen system fingerprint, Rhino document writer/reader, request propagation. Static configuration is NOT an hourly solver or time-series source.
6. H5050 R9 approval now requires independently audited R6/R4/R5 electrical ownership, an externally re-solved ISO 52016 zone feedback trace and independent reconciliation of national service postings. No automatic certification from synthetic annual tests.
7. Source-defined type census, exact component roster, cold-load and monolithic no-external-IVANCALC-DLL tests were updated and passed.

## Normative boundary

EN 15316 provides effective physical operations; ÖNORM H 5056/H 5058 supply national method coefficients and classifications. This release adds no new normative replacement, no second executable national engine, no synthetic monthly-to-hour synthesis, and no new carrier-energy posting. Positive heating/DHW supply is `Qsource = Quseful + Qdistribution - QpumpFluid`; positive cooling source removal is `Qsource = Quseful + Qdistribution + QpumpFluid`. Hydraulics are restricted to the frozen variable-speed quadratic pressure-flow characteristic and full active hours. Unit operations are rechecked with existing R8/R7/R3. Evidence prefixes mark claimed provenance and are **not** independent field or normative validation.

## Actual executable checks

| Gate | Outcome |
|---|---|
| Stage 7.2R9 synthetic 8760/8784 h, mixed H/DHW/cooling, strict rejections | **17/17 PASS** |
| Stage 7.2R8 | **18/18 PASS** |
| Stage 7.2R7 | **23/23 PASS** |
| Stage 7.2R6 | **27/27 PASS** |
| Stage 7.2R5 | **33/33 PASS** |
| Stage 7.2R4 | **21/21 PASS** |
| Stage 7.2R3 | **1357/1357 PASS** |
| Stage 7.2R2 | **398/398 PASS** |
| Stage72 Shared Thermal | **22/22 PASS** |
| Stage7 Integrated Physical | **26/26 PASS** |
| EN15316-3 Physics | **28/28 PASS** |
| H5057/H5058 validation | **105 scalar checks, 0 failures** |
| EN15316-5 Stage6C9 | **31/31 PASS** |
| .NET8 Orchestration Release build | **0 errors, 0 warnings** |
| .NET8 GH strict-stub monolithic Release build | **0 errors, 0 warnings** |
| GH strict-stub cold-load | **PASS: 135 components, 2439 source-defined types, 0 external IVANCALC DLL** |
| R9 **from cleanly extracted source ZIP** | **17/17 PASS** |
| .NET 8 monolithic **from cleanly extracted source ZIP**, single MSBuild worker, offline restore | **0 errors, 0 warnings** |
| Grasshopper stub cold-load **from cleanly extracted source ZIP** | **PASS: 135 components, 2439 source-defined types, 0 external IVANCALC DLL** |
| Real Windows/Rhino 8 | **NOT RUN** |
| Full production ISO52016 dynamic pump feedback with hourwise zone re-simulation | **NOT IMPLEMENTED / HOLD** |
| Full automatic source-year production in native Calculate | **NOT IMPLEMENTED / HOLD** |
| Full EN 15316 + H505x end-to-end national service posting / H5050 ownership | **NOT PROVEN / HOLD** |

## Blocking source dependencies

- Production Calculate in the source tree still lacks a unified source that produces complete independently solved `OriginalCircuitHour` series for SITE and REFERENCE from actual ISO 52016 emitter loads, cooling, DHW, hydronic distribution, storage and generation. This contract is typed and accepted, but no 8760-hour series is fabricated.
- True ISO 52016 re-simulation with pump and pipe zone heat is not implemented; optional records must carry `ISO52016:POST_PUMP_FEEDBACK:` and pass the complete actual-zone-hour audit. Mere equality of source thermal terms is insufficient proof of an iterative dynamic zone calculation.
- Real hydronic networks require manufacturer pump curves, valve/control topology, part-hour duty and pressure curves not represented by the restricted equivalent-quadratic physical operator.
- H5056/H5058 normative source-specific pump coefficients, other auxiliaries and exact H5050 owner mappings must be admitted with independent manufacturer/native national component identity. R9 does not alter H5050.
- Storage / mixed-source system conservation must be reconciled using actual physical device state; no arbitrary source split by heating/DHW demand. Production Windows/Rhino must be exercised independently.

## Acceptance decision

**Stage 7.2R9 physical generator and conditional native wiring: verified as a partial source milestone. Production H5050 normative closure: HOLD.** Do not describe this as an end-to-end production release or a final Austrian compliance result. See `docs/STAGE72R9_NATIVE_HOURLY_CIRCUIT_GENERATION.md` for contracts and limits.
