# EPB Rhino — Stage 6C.8 — Atomic H5056/H5050 Source-Exact Storage Posting

Date: 2026-10-31. Status: **numerical source-level closure for strictly defined heating-only configurations; not a general automatic mixed-service Energieausweis integration**.

## Scope and origin

Baseline: `IVANCALC_Eaw_EPB_EN15316_5_STAGE6C7_UNIFIED_MULTISOURCE_STORAGE_H505X_SOURCE.zip`.

New source-level transactional posting is implemented in:
- `src/IVANCALC.Eaw.Orchestration/H5056UnifiedStorageAtomicClosure.cs`.
- `src/IVANCALC.Eaw.Orchestration/H5050ScenarioMaterializer.cs`.
- `src/IVANCALC.Eaw.Orchestration/EawCalculationRequest.cs`.
- `src/IVANCALC.Eaw.Orchestration/EawUnifiedStoragePhysicalEvidence.cs`.
- `src/IVANCALC.Eaw.Grasshopper/Runtime/Stage6C7UnifiedStorageLedgerRuntime.cs`.

New tests: `tests/IVANCALC.Eaw.EN15316Part5Stage6C8.Atomic.Tests`. Historical Stage6C7 tests expanded. Frozen new monolithic type census; historical census retained.

## Physical and regulatory design

A solar collector, heat pump and backup boiler can supply the same physical tank. There is **no invented fuel-to-discharge apportionment**. The collector's accepted heat is not posted again as a separate delivered service. Generator purchased carrier, environmental extraction and generation conversion losses are independently accounted **per device** (12 monthly receipts). The tank records total accepted heat, service delivery, storage energy change, heat losses, pump input and its physical ID. All annual and per-month conservation conditions remain binding.

In a single heating-service plant, the existing H5056 heating generator and tank lines are replaced **together**, only when all evidence and source IDs close. The H5056 monthly heating component and heating auxiliary energy are recomputed with the native §15 and §320 accounting kernels; H5050 is then replayed from this fresh candidate. The candidate replaces the old H5056 and H5050 only after independent checks of carrier, auxiliary and unchanged unrelated H5050 flows. An incomplete or contradictory record throws without partial posting.

Actual numerically verified native EN15316-4-2 heat pump and EN15316-4-1 boiler candidates are required; user-supplied text is *not* an alternative to physical source verification. The new interface `EawCalculationRequest.NativeUnifiedStorageAtomicBindingsByClimate` is optional and must come from a frozen, confirmed authoring topology; no automatic invented sources. Climate and zone are explicitly part of the binding. Site Climate does not reuse Reference Climate production.

## Supported posting domain (strict)

- One authoritatively matched heating-only physical tank, zone and H5056 system, with single physical storage owner and frozen topology evidence.
- Source-exact legacy H5056 source/carrier rows, reconcilable H5050 generation auxiliary component and uniquely identified generator candidates.
- Independently verified HP/backup boiler device thermal and purchased-carrier receipts matching the physical ledger in all twelve months.
- Physical solar receipt within the same tank balance; neither solar heat nor loss is additionally posted outside the tank.
- Existing energy balance is rebuilt atomically; no duplicate parallel Stage6B posting and no change to lighting/other service carrier rows.

## Fail-closed cases and limitations

- **Combined heating + DHW served by one mixed tank:** the national H5056/H5050 carrier outputs are service-specific. A physical tank cannot prove an individual generator's allocation to each service by mass/energy conservation alone. No proportional assignment is allowed. The source-level transaction currently refuses this case; it does not satisfy full mixed-service automatic integration.
- Multiple zones sharing an undivided generator or tank, unidentified old carrier rows, nontrivial separate storage/solar pump ownership, district heating not represented by the exact physical rebase, or mismatched climate/device IDs are blocked.
- `NativeUnifiedStorageAtomicBindingsByClimate` is currently a **typed opt-in C# input**, not yet automatically authored by the Zone Manager UI. No new GH component is introduced. Existing projects keep the old physical ledger audit path by default. Persisted physical IDs alone do not establish generator ownership or settlement receipts.
- Method A/B physical solver is inherited from Stage6C6. Full independent equation-by-equation normative EN15316-5 A/B validation remains open; passing conservation tests does not establish complete normative conformity.
- Native Windows/Rhino 8 runs, full multi-service end-to-end Energieausweis calculations and regression on actual buildings are not verified here.

## Tests from current source

| Check | Result |
| --- | --- |
| Stage6C8 atomic tests (native HP + boiler proof, negative evidence, independent H5050 replay) | 17/17 PASS |
| Stage6C7 / physical source receipts (includes 2× 8,760 hours) | 37/37 PASS |
| Stage6C6 Methods A/B (contains repeated hourly first-law assertions) | 8,984/8,984 PASS |
| Stage-H integrated | 114/114 PASS |
| Stage6B6 shared topology | 30/30 PASS (existing test binary; project rebuild timeout) |
| Orchestration .NET 8 compilation | 0 errors / 0 warnings |
| Grasshopper .NET 8 stubs, monolithic compile | 0 errors / 0 warnings |
| Monolithic cold-load | PASS; 133 components, 2,248 source-defined types; zero external IVANCALC DLLs |
| Windows Rhino 8 | Not executed |

These are development checks, not a certification of ÖNORM H 5056-1:2025, EN15316-4-3 or EN15316-5 under all configurations.

## Remaining exact closure work

1. Author actual device-to-storage-source topology from Zone Manager to the new frozen binding with truthful source receipts; do not infer identity from matching loads.
2. For combined heating+DHW tanks, establish a normative method for carrier accounting by service or a valid H5050 interface that retains undivided plant input without fictitious attribution; use no arbitrary percentages.
3. Complete independent EN15316-5 Method A/B exact normative validation and physical regression involving shared hydraulics, tank-in-tank exchanger, auxiliary heat and controls.
4. Run Windows Rhino build/install, UI control checks, full native runtime and monthly + hourly end-to-end H5050 on real projects.

## Release integrity

The Windows release launchers `build.bat`, `install.bat` and pre-existing solar/PV choices (`0.82`/`1.0`) are retained unchanged. The baseline source ZIP is reconstructed with exactly enumerated replacements/new files; all remaining ZIP entries are byte-for-byte preserved.
