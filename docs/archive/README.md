# Stage 7.2R14 — Native Direct Generator Source Dispatch (partial)

Latest source revision: `STAGE72R14_FULL_AUDIT.md`. The existing EN 15316 / H 505x physical kernel is **one complementary executable model**; R14 connects the existing Stage H hourly generator solver to the R13 shared physical source graph and to the standard Calculate request where independently sourced hourly duties are available. This release does **not** yet cover shared storage/chiller/CHP, fully automated ISO-to-plant recoupling, or end-to-end H5050 posting; those remain HOLD. New tests 17/17 PASS, R13 19/19, R12 33/33; clean Linux .NET 8 stub build and cold-load PASS. Windows/Rhino 8 not run.

---

# Stage 7.2R13 — shared HVAC source graph audit (PARTIAL, H5050 HOLD)

Added source-fed hourly generator/storage/circuit topology, per-generator and tank first-law verification, and standard Calculate non-posting admission. New R13 tests 19/19 PASS; R12 33/33, R11 15/15, R9 17/17. Clean monolithic stub compilation and cold-load PASS. **Not** automatic full generator/storage dispatch, full Zone Manager graph authoring, cooling production or H5050 closure. See `reports/stage72r13/STAGE72R13_FULL_AUDIT.md`.

---

# EPB Rhino — Stage 7.2R12 (Partial Source)

Actual native emission/delivery and H5056 engineering heating-circuit recalculation for **one-zone-per-circuit space heating only**; automatic baseline ISO 52016 source-hour generation at the new explicit runtime entry, R11 coupling and fail-closed HOLD. **Ordinary Grasshopper Calculate does NOT yet call this entry, and full production H5050 closure remains HOLD.** See `docs/STAGE72R12_PRODUCTION_NATIVE_HEATING_CIRCUIT.md` and `docs/STAGE72R12_FULL_AUDIT.md`. Windows tests: `scripts/RUN_STAGE72R12_NATIVE_HEATING.bat`. The only root BAT files remain `build.bat` and `install.bat`.

---

# EPB Rhino — Stage 7.2R11 (Partial Source)

Source-driven bounded thermal/hydraulic fixed-point execution, with actual ISO 52016 reruns on each iteration and strict R10 convergence checks. **Production H5050 closure remains HOLD**: native emitter/distribution recalculation and normal Calculate automatic iteration are not yet integrated. See `docs/STAGE72R11_FULL_AUDIT.md` and `docs/STAGE72R11_NATIVE_COUPLED_ITERATION.md`. Run `scripts/RUN_STAGE72R11_COUPLED_ITERATION.bat` on Windows; root build/install BAT files remain unchanged.

---

# EPB Rhino — Stage 7.2R9 (Partial Source)

Stage 7.2R9 adds native-hourly circuit generation and conservatively routed pump heat to the existing single EN 15316 + ÖNORM H 505x physical ledger. Full automated source-year generation, ISO 52016 iterative feedback and production H5050 ownership are **HOLD**, not silently inferred. See [R9 technical audit](docs/STAGE72R9_FULL_AUDIT.md) and [R9 physical source contract](docs/STAGE72R9_NATIVE_HOURLY_CIRCUIT_GENERATION.md). The repository root retains only `build.bat` and `install.bat`; run `scripts/RUN_STAGE72R9_NATIVE_HOURLY.bat` on Windows for the partial native gates.

---

# Stage 7.2R8 — Native Hourly Hydraulic Solver (conditional)

This full-source release extends R7 with an explicit variable-speed quadratic hydraulic network model and frozen Zone Manager → Calculate configuration. **Production H5050 remains HOLD:** the ordinary GH Calculate still does not supply independently computed complete hourly thermal circuit plans, source-native identified H5050 electric device components, or fully coupled thermal feedback. See `docs/STAGE72R8_NATIVE_HOURLY_HYDRAULIC_SOLVER.md`.

# Stage 7.2R5 — conditional complete imported-electricity device ownership (source release)

See `docs/EN15316_STAGE72R5_FULL_AUDIT.md` and `scripts/VERIFY_STAGE72R5_TESTS.sh`.
This release extends R4 without changing existing native H505x energy postings. Source-verified physical PumpId and other electrical equipment identities remain required; automatic production Zone Manager authoring is **not yet closed**. Linux .NET 8 GHA API-stub validation does not establish Windows Rhino 8 native execution.

---

# Stage 7.2 — Shared Thermal Service / Dual Normative Profiles (partial closure)

EN 15316 general physical distributions (heating/cooling/DHW) and ÖNORM H 5056/H 5058/H 5050 native national calculations coexist. Stage 7.2 adds a full-year signed common-physical-source audit (one pump owner, one storage port per service, source-exact ISO zone receipts) without replacing either normative engine. See `docs/EN15316_STAGE72_SHARED_THERMAL_SERVICE_DUAL_PROFILE_AUDIT.md`; run `scripts/VERIFY_STAGE72_TESTS.sh` using .NET 8 API stubs. **National mixed heating/DHW service carrier allocation and all-topology H505x parity remain unproven.**

---

# Stage 6G.3R1 — Full Source (physical partial closure)

Implemented: Austrian wind credit source adjudication (no unproven credit); opt-in 8760/8784 Wind+PV+CHP hourly dispatch with optional physically constrained AC battery, independent month-to-H5056 reconciliation, SITE/REFERENCE identity, metered balance and error diagnostics. Native H5056 individual PV/CHP lineage is NOT independently proven; wind credit remains BLOCKED, national H5050 unchanged. Real Rhino 8 not tested.

Audit: `docs/EN15316_4_10_STAGE6G3R1_AUSTRIAN_WIND_LINEAGE_HOURLY_DISPATCH_AUDIT.md`.
New tests: `tests/IVANCALC.Eaw.Stage6G3R1.HourlyElectricalDispatch.Tests`.

---

**Stage 6G.1 (EN 15316-4-10:2017):** Added input-only frozen wind generation contract in EPB Core, monthly weather and bus ownership receipts, 54 C# input tests, immutable Python v1.0 reference, and the normative audit. See `docs/EN15316_4_10_STAGE6G1_NORMATIVE_FROZEN_WIND_AUDIT.md`. This does not activate wind calculation or H5050 posting.

# Stage 6F.4R2 — EN15316-4-8 native H5056 source injection (conditional)

The source-validated, opt-in native EN48 → H5056 → H5050 heating-only transaction is provided in `src/IVANCALC.Eaw.Orchestration/H5056En48Stage6F4R2NativeTransaction.cs`. It fails closed for unknown source owners, missing complete H5056 replay, mismatched H5050 carriers and auxiliaries, and mixed heating/DHW or hydronic/storage/AHU paths. **It is not automatically activated by Zone Manager and is not a completed multi-service H5056/H5050 certification route.** See `docs/STAGE6F4R2_NATIVE_SOURCE_ATOMIC_AUDIT.md`.

## Stage 6F.4R1 — shared EN15316-5 storage (conditional, not certification-ready)

New opt-in EN15316-4-8 water-connected stove → **one existing multi-source heating/DHW tank** physical transaction and native H5056 recomputation interface. The EN48 generator source is **not yet injected into H5056**, so automatic H5056/H5050 final-energy settlement and arbitrary heating/DHW carrier allocation remain blocked. See `docs/STAGE6F4R1_SHARED_STORAGE_NATIVE_REPLAY_AUDIT.md`.

# Stage 6F.1 — EN 15316-4-8:2017 frozen local/air/radiant heating (2026-10-31)

- Immutable EPB Core contract for warm-air heating, overhead radiant systems, local stoves and stoves with coupled water output. Clause 6/7/8 routing, auxiliary-energy ownership, unique heater/room/service identities and provenance are validated, **without any new energy numbers or H5056/H5050 posting**.
- Source hierarchy: original BS EN 15316-4-8:2017 (Library), PD CEN/TR 15316-6-9:2017 (informative), user Python v1.1 (bundled separately under `references/`). Original licensed PDFs are not included in the source ZIP.
- Audited 81 numbered equations + 18 informative Annex C mappings, 60 tables, 21 procedures and 23 external Annex A dependencies. The **Python** package has 526 passing tests; C# Stage 6F.1 is a contract-only implementation with 72 tests.
- The submitted v1.1 spreadsheet was a duplicate pre-2017 workbook; no final-2017 spreadsheet validation authority is claimed.
- Zone Manager GUI, hourly numerical source coupling, Rhino Windows native execution and H5056/H5050 posting are future stages.
- See `docs/EN15316_4_8_STAGE6F1_NORMATIVE_AUDIT_AND_FROZEN_CONTRACT.md`; launch `scripts\RUN_STAGE6F1_EN15316_4_8_CONTRACT.bat` on Windows.

---

# Stage 6E.5R1 (2026-10-31) — authorized district cooling, conditional H5050 PEB/CO₂

- Original licensed ÖNORM H 5058-1:2025 §9.6 Eq.(25) and H 5050-1:2025 §§9.1–9.3 were found and audited. They are not redistributed.
- The H5058 1.04 factor is mandatory. Physical imported chilled energy remains a separate carrier; building-side electricity remains independently counted.
- H5050 can now compute Fernkälte PEB/CO₂ *only* with a `H5050DistrictCoolingConversionApproval` carrying an externally reviewed and applicable authority decision. An arbitrary callback, supplier EN15316-4-5 indicator or old Wien example is not a national factor authorization.
- Multi-zone meters can share one approved network when ownership and monthly energy close. Measured and normative modeled quantities can be retained separately.
- Native Rhino8/Windows GH integration and dedicated document-approval UI remain untested/unimplemented. This is a full source package, not a certified deployment binary.
- See `docs/EN15316_4_5_STAGE6E5R1_AUTHORIZED_DISTRICT_COOLING_AUDIT.md`. Run `scripts\RUN_STAGE6E5R1_DISTRICT_COOLING.bat` on Windows to rerun key tests after installing SDK .NET8. Root `build.bat` and `install.bat` remain unchanged.

# Stage 6E.5 (2026-10-31) — District Cooling physical ownership / national H5050 HOLD

This release preserves purchased district chilled energy as `DistrictCoolingUnrated`, eliminates misclassification as renewable district heat, performs 12-month independent H5058–supplier-meter physical reconciliation and explicitly blocks unjustified national PEB/CO₂ conversion. Linux .NET 8 Grasshopper API-stub build and cold-load are verified; **Windows/Rhino 8 native integration not tested**. Full original H5058/H5050 national standards not available for this pass. See `docs/EN15316_4_5_STAGE6E5_DISTRICT_COOLING_NORMATIVE_AND_RHINO_AUDIT.md`.

# Stage 6E.4 — District Energy: Zone Manager + Multi-Zone Meter Closure (2026-10-31)

- **Implemented (opt-in)**: Zone Manager `District` tab (persistent validated JSON authoring), additional `District Networks` input/output, `District Energy Network Authoring` and `District Energy Monthly Receipt` GH components, typed `EPB Model → District Receipts` and source-complete frozen networks from Zone Manager all the way into Calculate.
- Multiple zones sharing **one external network** are accepted when each has a *different physical delivery meter* and twelve independent monthly receipts for both Site and Reference scenarios. H5050 energy is reconciled with H5056; supplier indicators remain non-additive evidence. The original H5050 kWh and national conversion factors are not overwritten.
- **Source limitations**: District cooling H5050/H5058 posting is HOLD (no verified national cooling carrier/factor or cooling handoff); mixed national carrier classifications or unmetered energy allocation HOLD. Native Windows Rhino/Grasshopper UI was not tested, only Linux .NET8 API-stub build.
- Full details and verification instructions: `docs/EN15316_4_5_STAGE6E4_AUTHORING_MULTIZONE_COOLING_AUDIT.md`. Baseline source is Stage6E3 (SHA-256 `7ace4fcce252ad0d63235afe57f033c835ad2a9464d0b44977fe6349ffda3a93`).

---

# Stage 6E.3 — EN 15316-4-5 District Energy Native Integration

Stage6E3 connects frozen supplier/network selections and independent monthly building-delivery and indicator receipts to the H5056/H5050 energy ownership and reporting boundary. **Source-closed opt-in:** no automatic source generation, no replacement of national conversion factors, no extra energy postings. District cooling and multi-zone sharing are explicitly held where no normative source route exists. The Zone Manager graphical editor is not yet connected. See `docs/EN15316_4_5_STAGE6E3_NATIVE_INTEGRATION_AUDIT.md` and `tests/IVANCALC.Eaw.EN15316Part45Stage6E3.NativeCoupling.Tests`.

---

# Stage 6E.1 — EN 15316-4-5:2017 Normative Audit & Frozen District Energy Contract

- Based on the **full Stage 6D.3 Source ZIP** with all existing GH components, build/install launchers and numeric CHP/storage calculations preserved.
- New immutable, validated EPB Core district-utility supply boundary: external network ID, independent building delivery meter, supplier, selected weighting/allocation method, explicit M1-7/M3-6 sources, period provenance and device ownership.
- Primary original EN 15316-4-5:2017 reviewed; 22 equation entries, 26 tables, nine method options, eight integration interfaces and documented source blockers in `audit_inventory/en15316_4_5/`.
- New tests: `tests/IVANCALC.Epb.EN15316Part45Stage6E1.Tests`. Run on Windows with `scripts\RUN_STAGE6E1_EN15316_4_5_CONTRACT.bat`.
- Full audit: `docs/EN15316_4_5_STAGE6E1_NORMATIVE_AUDIT_AND_FROZEN_DISTRICT_CONTRACT.md`.
- **Stage 6E.1 is frozen authoring ONLY**. No new fP, CO2, RER, WHR, CHR equations are executed and no H5056/H5050 row is replaced. Numerical implementation and national approval are future stages.
- The Python v1.0 ZIP is identified in Library, but raw bytes were inaccessible in this run; no Python verification or parity is claimed.

---

## Stage 6D.2 — EN 15316-4-4:2017 numerical load-profile CHP (2026-10-31)

Native .NET 8 numerical equation kernel, standard Eqs. (1)-(29) including (7a), frozen Stage6D1 manufacturer/M10-8 contract, 112 Python v0.9 parity fixtures and 8760 hourly checks. Native H5056/H5050 and electrical export posting **not enabled**. 133 historical GH component GUIDs preserved. See `docs/EN15316_4_4_STAGE6D2_NORMATIVE_NUMERICAL_LOAD_PROFILE_AUDIT.md`. Run `scripts/RUN_STAGE6D2_CHP_NUMERICAL.bat`. No changes to root `build.bat` or `install.bat`.

## Stage 6C.9 — shared physical heating+DHW plant accounting (2026-10-31)

An opt-in `SharedHeatingDhwPlant` H5050 ledger can now account exact per-generator final energy and separate heating/DHW thermal delivery from the same storage **without inventing service fuel shares**. The H5050 scenario remains source-open for H5056's unverified service-specific generation HEB/HTEB. It is **not** an automatically enabled or legally certified Energieausweis path. See `docs/EN15316_5_STAGE6C9_UNDIVIDED_SHARED_HEATING_DHW_PLANT_AUDIT.md` for limits, tests and exact implementation files.

# Stage 6C.8 — Atomic Multi-Source Heating Storage H5056/H5050 Posting

**Development source release, opt-in and fail-closed.** Adds a transactional, source-exact H5056+H5050 candidate rebase for **a verified heating-only single-zone storage plant** with independently proven EN15316-4-1/4-2 generator inputs. Physical solar energy is not assigned an imaginary share of tank discharge. Both climate basis and per-device carrier receipts are checked. Shared heating+DHW plants and unknown physical owners are held; this is **not** an automatic Zone Manager or fully compliant all-topology Energieausweis release. See `docs/EN15316_5_STAGE6C8_ATOMIC_H5056_H5050_AUDIT.md`.

Original Windows launchers `build.bat` and `install.bat` are preserved. A Linux .NET8 monolithic stub build and cold-load passed; native Windows Rhino validation remains outstanding.

# Stage 6C.7 — Unified Multi-Source Storage Physical Ledger and H5050 Audit

**Development source release.** Adds climate-specific unified physical storage ledger, complete 8760/8784-hour aggregation, separate generator carrier inputs, independent H5050 monthly evidence, and anti-double-posting guards. **Does not yet atomically replace existing H5056/H5050 national generator carrier rows.** Method A/B still require complete independent normative validation. See `docs/EN15316_5_STAGE6C7_UNIFIED_MULTISOURCE_STORAGE_H505X_AUDIT.md`.

Original Windows launchers `build.bat` and `install.bat` are retained. Production build must still pass its original Windows/Rhino tests; Linux strict-stub testing is not native Rhino validation.

# Stage 6C.5 — Hourly Solar ↔ Physical Storage Coupling (source-level, guarded)

Latest audit: `docs/EN15316_4_3_STAGE6C5_REAL_STORAGE_HOURLY_COUPLING_AUDIT.md`. Includes transactionally coupled Method 3 collector + isolated homogeneous store, complete calendar-year/12-month source receipts, plus explicit source blockers. No claim of complete EN 15316-5 Method A/B conformity or native H5056 Calculate deployment. Use `build.bat` and `install.bat` on Windows; both previous PV factor options remain.

# Stage 6C.3 — Unified H5056 / EN 15316-4-3 Solar + PV (source release)

The physical PV generation equation is now shared between Austrian H5056 and EN15316-4-3; the national H5056 simplified solar path also delegates a common collector equation. The C# national adapter maps H5056 Table50/53 coefficients with explicit provenance and prevents double counting when combining detailed EN Methods 2/3 with thermal storage. See `docs/EN15316_4_3_STAGE6C3_UNIFIED_H5056_NORMATIVE_ADJUDICATION.md`.

**This is not yet a live EN Method2/3 H5056/H5050 posting release.** No detailed solar values are injected into Austrian energy ledgers without a correct storage/service topology. Native Rhino8 execution is pending. Windows launchers remain exactly `build.bat` and `install.bat`.

# EN 15316-4-3 Stage 6C.2 — Numerical Solar Thermal and PV (2026-10-30)

C# numerical kernels for Methods 1–6 are now in EPB Core, with source-backed tests; H5056/H5050 posting is deliberately held pending exclusive ownership decision. Original calculation source, Performance P2 profiler and active build scripts are retained. See `docs/EN15316_4_3_STAGE6C2_NUMERICAL_AND_OWNERSHIP_AUDIT.md`. Root launchers remain `build.bat` and `install.bat`.

# IVANCALC EPB Rhino — Clean Development Source (Stage 6B.6)

**Rhino 8 / Grasshopper / target .NET 8**

## Windows — two actions

1. Run **`build.bat`** and confirm the final success message. The GHA is written to `dist/`; build logs to `artifacts/`.
2. Close Rhino/Grasshopper, then run **`install.bat`**. Restart Rhino after installing.

There are exactly **two root BAT launchers**. The calculation source, normative resources, tests, cold-load and EPW Rose hotfix are retained unchanged from the validated Stage6B6 source release. The Stage6B6 DHW/shared-generation limitations and pending native Rhino8 verification also remain unchanged.

## Where to find things

- `src/` — complete C# and normative-reference source
- `tests/`, `validation/`, `specification/`, `normative-data/` — tests, normative datasets and contracts
- `scripts/` — production helpers and retained developer/regression scripts
- `tools/` — development and validation tools
- `docs/REPOSITORY_CLEANUP_AUDIT_2026-10-30.md` — exact cleanup scope and verification
- `docs/BUILD_INFRASTRUCTURE_SUPPORTED_PATH.md` — supported build chain
- `docs/BUILD_SCRIPT_CLASSIFICATION.csv` — full script classification
- `docs/BASELINE_FILE_SHA256.csv` — SHA256 of every original source-package member

## Historical files

The 964 files from `history/` and 94 scripts from `scripts/legacy-root/` are in the **separate historical evidence archive**, not this daily development ZIP. For old Phase 5 source-gate replay, extract that archive into this project directory first. The archive also carries the original pre-cleanup README so that overlay restores the entire original package byte-for-byte, including documentation.

Prefer a stable .NET 8 SDK for the native Windows build. Merely having the .NET 8 runtime is not sufficient.

## Stage 6C.4 — Explicit EN 15316-4-3 solar-storage posting

The numerical renewable source is **not automatically enabled** in existing GH models. Native C# callers can supply climate-specific, physically settled source/storage/service receipts through `EawCalculationRequest.NativeSolarThermalPostingsByClimate` (Reference and Site). Receipts are validated and passed to H5056 before generator/auxiliary/carrier calculation. Existing H5056 solar results are replaced, not added. Overlapping H5056 storage losses are rejected pending real EN15316-5 attribution, not guessed away. See `docs/EN15316_4_3_STAGE6C4_NATIVE_STORAGE_POSTING_AUDIT.md`. All previous explicit PV 0.82/1.00 choices remain.

## Stage 6C.5.1 — Approved physical Method 3 correction and storage-loss owner closure

The user-approved final collector request is limited by the accepted energy on the previous **within-hour** storage preview, rather than previous calendar hour. The annual zero-to-positive solar restart now works; do not silently revert this interpretation. H5056 legacy storage losses can be reconciled only by complete, single-device physical identity; different devices retain their national losses, identical devices are not charged twice. Nonzero storage heat recovery requires authored fraction and location provenance; storage pump independence requires authoring evidence when relevant.

See `docs/EN15316_4_3_STAGE6C5_1_HOURLY_SOLAR_PHYSICAL_FINALIZATION_AUDIT.md` for numerical tests, known unsupported EN15316-5 configurations and native Rhino limitations. Both PV coefficients 0.82 and 1.00 remain selectable.

### Stage 6C.6 — EN 15316-5 Method A/B physical research integration
Source-level stratified/homogeneous storage, mixed source and HX transaction tests, and stable physical storage identities in Zone Manager are included. Full normative conformity and H5056/H5050 automatic posting remain explicitly blocked pending clause-by-clause validation and source-to-service allocation. See `docs/EN15316_5_STAGE6C6_METHOD_A_B_AND_OWNERSHIP_AUDIT.md`.

## Stage 6D.1 — EN 15316-4-4 CHP frozen contract (2026-10-31)

- New typed EN 15316-4-4:2017 product, provenance and dispatch contract in `src/EPB/Core/IVANCALC.Epb.Core/TechnicalSystems/En15316Part44FrozenChpContract.cs`.
- New standalone .NET 8 contract tests under `tests/IVANCALC.Epb.EN15316Part44Stage6D1.Tests`.
- EN 15316-4-4 Python v0.9 audited reference ZIP included under `validation/EN15316_4_4_2017/`.
- Full source crosswalk, source conflicts and non-compliance boundaries in `docs/EN15316_4_4_STAGE6D1_NORMATIVE_AUDIT_AND_FROZEN_CHP_CONTRACT.md`.
- Does **not** modify CHP numerical generators, H5056/H5050 energy posting, old frozen source contracts, or GH component GUIDs. No official numeric validation claim.

### Stage 6D.3 — EN 15316-4-4 CHP + EN 15316-5 + H5056/H5050

New typed, guarded CHP M10-8 → physical tank source → validated H5050 CHP/fuel/auxiliary receipt coupling, including independent SITE/REFERENCE scenarios, exact device ownership and replacement of the old CHP electric-generation row. Stage6D3 source does **not** introduce an independent GH component or change existing GUIDs; no hidden late resolution of static authoring. The combined-service H5056 HEB/HTEB legal allocation remains unresolved, and production compliance is held rather than fabricated. Read `docs/EN15316_4_4_STAGE6D3_CHP_STORAGE_H505X_COUPLING_AUDIT.md`. On Windows run `scripts\RUN_STAGE6D3_CHP_STORAGE_H505X.bat` (requires .NET 8 SDK).


## Stage 6F.2 (2026-10-31)

EN 15316-4-8 Clauses 6/7/8 numerical heating core with independent Python v1.1 fixture parity. See `docs/EN15316_4_8_STAGE6F2_NUMERICAL_HEATING_PYTHON_PARITY_AUDIT.md`; execute `scripts/RUN_STAGE6F2_EN15316_4_8_NUMERICAL_PARITY.bat`. Results are *not* posted to H5056/H5050 and native Rhino has not been checked.

## Stage 6F.4 — Physical feedback, hydronic acceptance, atomic national replay gate

This source release includes conditional ISO52016 terminal-capacity feedback,
source-exclusive homogeneous hydronic acceptance for EN15316-4-8 wet stoves,
and an atomic H5056→H5050 replay gate. **See `docs/STAGE6F4_ATOMIC_FEEDBACK_STORAGE_AUDIT.md` for hard limitations.**
Full national EN48 rebase, EN15316-5 certified shared storage and native Rhino
acceptance are **not complete**. In the absence of explicit frozen product
capacities the default calculation preserves Stage6F3 non-additive evidence.

## EN 15316-4-10 Stage 6G.2 numerical wind generation

Numerical C# methods for Equations (1)-(8) are now available via
`IVANCALC.Epb.Core.TechnicalSystems.En15316Part410NumericalWind`.
The stage provides monthly generation receipts only; no new H5050 or PV/CHP accounting is activated.
See `docs/EN15316_4_10_STAGE6G2_NUMERICAL_PYTHON_PARITY_AUDIT.md` for the independent 402-case Python comparison, classified Annex C discrepancy, and exact test commands.

## Stage 6G.3 — Unified Wind / PV / CHP Physical Electrical Bus (2026-10-31)

- New native, **opt-in** `Stage6G3UnifiedWindPvChpElectricalBus` invoked from `At2025EawCalculationOrchestrator` after H5050 scenario materialization.
- `EawCalculationRequest.NativeWindElectricalCandidates` and `.NativeElectricalBusEvidence` accept a frozen contract, source weather and unique electrical bus ownership. No automatic user input/default wind power is assumed.
- Wind is evaluated using Stage 6G.2, while existing H5056 PV/CHP production is reused, without a second fuel or electricity posting.
- Provides a non-additive monthly physical result (`H5050ScenarioResult.UnifiedWindPvChpPhysicalBus`) with measured import/export only if authenticated external month receipts are supplied; otherwise only physical upper/lower bounds.
- National H5050 energy, PEB, and CO2 **remain untouched**. When wind evidence is present, certification is explicitly fail-closed pending an authoritative Austrian wind-electricity credit method.
- Evidence contracts reject duplicate devices, mixed monthly climates, inconsistent SITE/REFERENCE static topology, incorrectly assigned auxiliaries, PV-battery inference and meter conservation violations.
- Tests: `dotnet run --project tests/IVANCALC.Eaw.Stage6G3.UnifiedElectricalBus.Tests/IVANCALC.Eaw.Stage6G3.UnifiedElectricalBus.Tests.csproj -c Release`.
- Full limitations, prior normative references and test results: `docs/EN15316_4_10_STAGE6G3_UNIFIED_WIND_PV_CHP_AUDIT.md`.

This stage is **not** proof of completed Austrian H5050 wind ownership closure. The old PV legal credit and CHP fuel remain unchanged. No native Windows/Rhino validation was performed.

## Stage 7.2R2 — Effective equation migration (partial)

Native H5056 Eq66 and H5058 Eq13/16/15/18 now delegate to the shared
`EffectiveEpbThermalEquations` physical kernel, including the H5056 legacy
pipe fallback. There is still one physical ledger, not dual normative profiles.
See `docs/EN15316_STAGE72R2_EFFECTIVE_EQUATION_NATIVE_MIGRATION.md` and
`audit_inventory/en15316_stage72r2/effective_equation_registry.csv`.
Full EN15316/H505x clause equivalence and the shared heating/DHW national
transaction remain OPEN. Native Windows/Rhino8 not tested.

## Stage 7.2R6 (2026-11-01) — native physical pump source ingress (PARTIAL)

Frozen Zone Manager physical pumps and actual source-hour receipts are now a strict non-posting R6→R4→R5 audit ingress. Source-kWh and native-H5050 monthly-kWh must match for both SITE and REFERENCE. Ordinary Calculate still does **not** generate true physical-pump hour receipts from existing national monthly H505x solvers; with pumps present, the production H5050 device-ownership gate is therefore **HOLD**, and a structured diagnostic/module Partial status is exposed. This is a developer Source ZIP, not a certified native release. See `docs/EN15316_STAGE72R6_NATIVE_PUMP_SOURCE_PARTIAL_AUDIT.md`; run `scripts/RUN_STAGE72R6_NATIVE_PUMP.bat`. Root `build.bat` and `install.bat` remain the only root BAT files.

## Stage 7.2R7 — Native Hourly Hydraulic Source Producer (partial closure)

`Stage72R7NativeHourlyHydraulicAdapter` computes actual device/hour pump electricity from source-supplied hydraulic operating points through the common R3 EN/H505x equations, passes records via R6/R4/R5 without any extra H5050 posting, and blocks absent/unverified sources. It does **not** create hydraulic operation from H5056/H5058 monthly results. The ordinary Calculate lacks real native hydraulic operating-point generation and remains a production H5050 ownership HOLD when physical pumps are authored. Read `docs/STAGE72R7_NATIVE_HOURLY_HYDRAULIC_PRODUCER.md` for contract, tests, and limitations.

## Stage 7.2R10 (2026-11-01) — actual post-pump ISO 52016 re-execution (PARTIAL)

The R10 interface projects independently sourced circuit pipe/motor heat to explicitly authored zone convective/radiant system sources, invokes the real ISO52016 matrix again, and verifies hourly delivered terminal heat against the original physical circuit plan. R9 no longer accepts proof from source-side string labels. Core and live-ISO tests are in `tests/IVANCALC.Eaw.Stage72R10.*`; see `docs/STAGE72R10_POST_PUMP_ISO_FEEDBACK.md`. This is callable/research integration, not an ordinary production auto-wired two-climate thermal/hydraulic fixed-point calculation, and H5050 remains HOLD.

## Stage 7.2R15 — unvalidated shared generator/storage implementation candidate

Adds source-native shared-store hourly dispatch based on the existing Stage H
physical generator and storage implementations, with strict R13 graph audit and
conditional Calculate routing. `reports/stage72r15/STAGE72R15_FULL_AUDIT.md` lists
limits. This revision has **not** been compiled or runtime-tested because the
.NET 8 SDK could not be accessed in the current environment. The new C# test
project is provided for external verification; it does **not** confer H5050
production closure or normative EN 15316-5 compliance.
