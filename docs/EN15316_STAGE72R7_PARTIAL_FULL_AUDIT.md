# EPB Rhino — Stage 7.2R7 Native Hourly Hydraulic Producer & Conditional H5050 Audit

**Date:** 2026-11-01  
**Baseline:** Stage 7.2R6 source ZIP, SHA256 `78feb4c7cdb4918acaac5e8b735d0bf56999d5f5205403f1b039f3ec0e8145cf`  
**Release classification:** verified SOURCE CODE milestone, **NOT** fully integrated production H5050 closure.

## Implemented and test-proven

- Added `Stage72R7NativeHourlyHydraulicAdapter.cs`, accepting genuine per-hour hydrodynamic states and normative method evidence, for physical `PumpId`s in two independent SITE/REFERENCE annual circuits. No national coefficients or operating times are inferred from H505x monthly kWh.
- Reuses the R3 shared pressure × volume-flow hydraulic power and electrical work operator. The national normative factor is an already-resolved immutable native-source input; R7 never substitutes a parallel EN vs H505x calculation.
- Explicit first-law check includes physical hydraulic work **at least** entering the fluid, correct electric-to-fluid/room/ambient split, and separate rating, pressure, flow, operating-hour and topology constraints.
- `EawCalculationRequest.NativeHourlyPumpOperatingPoints` is mutually exclusive with R6 `NativePumpHourlySources`; `At2025EawCalculationOrchestrator` feeds native R7 receipts through R6/R4/R5 to reconcile original H5050 individual device components. The native H5050 entries are **never reposted**; absence or mismatch remains a blocker.
- `EawOrchestrationResult.NativeHourlyPumpHydraulicAudit` makes source lineage visible. Additional `H5050 Partial` holding logic now also covers a request that supplies source points without a valid frozen pump roster.
- Numerical tests include 8760-hour and leap-year 8784-hour SITE/REFERENCE scenarios; common physical heating/DHW pump plus separate cooling pump; full R7→R6→R4→R5 synthetic fixture; missing hours, conflicting IDs, incorrect original H5050 energy, impossible hydraulic states, and provenance failures.

## Confirmed test evidence (current source)

| Test | Result |
|---|---:|
| R7 native hydraulic producer, synthetic 8760/8784 and negative cases | **23/23 PASS** |
| R6 native source | **27/27 PASS** |
| R5 whole electrical device audit | **33/33 PASS** |
| R4 shared pump ownership | **21/21 PASS** |
| R3 distribution/pump equations | **1357/1357 PASS** |
| R2 effective equations | **398/398 PASS** |
| Shared thermal services | **22/22 PASS** |
| Stage 7 integrated audit | **26/26 PASS** |
| EN 15316-3 physical tests | **28/28 PASS** |
| H5057/H5058 | **105 scalar checks, 0 failures** |
| EN 15316-5 Stage6C9 shared plant | **31/31 PASS** |
| Grasshopper .NET8 strict-stub monolithic | **0 errors, 0 warnings** (successfully built before final packaging; final rebuild separately reported) |
| Monolithic cold-load | **PASS — 135 GH components; 2430 source-defined types; 0 external IVANCALC DLL** |

## Evidence boundary (unresolved)

1. **No ordinary GH production flow/pressure solver:** `StageHHourlyHeatingCircuitRuntime` computes temperatures and thermal demand, **not** the physically individual pump-hour pressure, flow, switching/operating duration, national expenditure factor or motor heat split. H5058 pump output is monthly. R7 cannot fabricate them from those aggregates. The currently routed production `Phase44ComponentRuntime` still sends only frozen Zone Manager pumps, not a validated R7 operating-point array.
2. The `FrozenPump` Zone Manager authoring interface remains text-field equipment roster; full strongly typed interactive pump/hydraulic circuit authoring, source-generated IDs and native H505x source component provenance have not been demonstrated for ordinary projects.
3. `NativeCoefficientEvidence` is declared by the supplied solver. Independent correctness of each national procedure is not established by a prefix; that requires a real source-specific solver plus clause/independent reference tests.
4. Native H5050 categories without source-verified single-device identities **cannot** be reconciled to individual pumps by naming conventions or energy proportions. Whole-electricity closure depends on R5 checking every other device too.
5. No Windows/Rhino 8 native installation/Calculate/graph reopen, and no independent measured/field annual reference case was executed.

**Conclusion:** R7 closes the *validated physical operating-point-to-audited H5050 connection* when a true native hourly hydraulic source and independently identified national components are supplied. **Automatic production H5050 closure remains HOLD**. Future work: first-party source to calculate actual native per-pump pressure/flow/control, direct Zone Manager topology linkage, native device-level H505x component identity, annual multi-zone source tests and Rhino 8 run.
