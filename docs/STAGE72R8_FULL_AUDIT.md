# Stage 7.2R8 — Technical release audit

**Version:** 7.2R8, 2026-11-01
**Baseline:** R7 native-hourly hydraulic adapter full source (SHA-256 `f3333aac266842d1bbbcfd81771ea4873241405819c78ea7717bf4cac51d00b5`)
**Release class:** SOURCE milestone; physically constrained model; **production H5050 normative closure HOLD**.

## Implemented code

1. `Stage72R8NativeHourlyHydraulicSolver.cs`: pump/circuit source contracts, exact calendar, explicit physical units, shared pump identity, per-hour variable-speed quadratic network solution and first-law/thermal-feedback validation. Explicit year-long SITE and REFERENCE evidence, no monthly-hour interpolation. Source to R7 effective R3 operator to R6 and R4/R5; original H5050 energy unchanged.
2. `EawCalculationRequest`, `At2025EawCalculationOrchestrator`, `EawOrchestrationResult`: conditional automatic invocation from frozen controls. Conflicting producer ownership rejected. A missing true native thermal plan produces a traceable HOLD diagnostic.
3. `EawBuildingSystems`, `StageGStage5EFrozenTopologyHeatBasisRuntime`, `StageGZoneAssignmentComponents`, `Phase44ComponentRuntime`: Zone Manager text editor for explicit *typed* physical network configuration, validation, saved System Set serialization and fingerprinting, automatic request wiring.
4. Exact monolithic concrete-component and source-defined-type inventory snapshot; synthetic tests and Windows test script.

## Numerical model, boundary

All coefficients/sources must be declared, no fallback values. `q = Q*1000 / (rho cp DeltaT)`, `dp = dp_design*(q/q_design)^2`, `E_hyd = dp*q*hours/1000`, `E_el = E_hyd*expenditureFactor`. Hydraulic work enters the heat-transfer fluid. Additional motor loss is explicitly directed to fluid, room or ambient, and validated against *existing* native circuit heat. This constrained physical law does not replace the general H5056/H5058 normative pump control procedures. Source prefix strings and input matching do not establish national numerical validity.

## Tests completed in working tree

| Test | Status |
| --- | --- |
| R8 8760/8784-h + physical/negative fixture | 18/18 PASS |
| R7 regression | 23/23 PASS |
| R6 regression | 27/27 PASS |
| R5 regression | 33/33 PASS |
| R4 regression | 21/21 PASS |
| R3 regression | 1357/1357 PASS |
| R2 regression | 398/398 PASS |
| Stage72 Shared Thermal | 22/22 PASS |
| Stage7 Integrated Physical | 26/26 PASS |
| EN15316-3 Physics | 28/28 PASS |
| H5057/H5058 | 105/105 checks PASS |
| EN15316-5 Stage6C9 | 31/31 PASS |
| .NET8 Orchestration strict compilation (after R8 edits) | 0 errors, 0 warnings |
| Grasshopper monolithic strict-stub build (after R8 wiring) | 0 errors, 0 warnings |
| Grasshopper cold-load, initial R8 model | PASS: 135 GH components, 2434 source-defined types, 0 external IVANCALC assemblies |
| Grasshopper strict-stub monolithic build **from clean ZIP** (final first-law source) | **PASS: 0 errors, 0 warnings** after offline restore |
| Grasshopper monolithic cold-load **from clean ZIP** | **PASS: 135 GH components, 2434 source-defined types, 0 external IVANCALC DLL** |
| R8 tests **from clean ZIP** | **18/18 PASS** |
| Windows Rhino 8 native runtime | NOT RUN |
| Independent field / national exact method validation | NOT RUN |

The R8 positive year fixture *preloads* the pump thermal feedback in the native circuit. It is deliberately not an assertion of automatic retroactive ISO52016 feedback or untested native H5050 posting.

## Production blockers

- Standard Grasshopper Calculate only populates frozen pumps and R8 controls. It does **not** yet produce `NativeSharedThermalServicePlansByClimate` for SITE and REFERENCE from a native distribution/emission/stored-hour topology; without it, R8 returns `NATIVE_TWO_CLIMATE_HOURLY_THERMAL_CIRCUITS_MISSING` and H5050 status remains Partial/HOLD.
- Thermal source solver must own pump-to-fluid/zone feedback and close its first law *before* authoring the R8 source plan. R8 does not apportion heat to circuits, modify ISO52016 or invent allocations.
- Real field-validated pump curve/network model, different control strategies, part-hour duty and pump performance still require source qualification.
- Native H5050 component DeviceId single-hardware evidence is not available automatically for all national electrical components; total device ownership requires R4+R5, not only R8.
- Real Windows/Rhino 8 native install, user UI and save/reopen not run.

**Release claim:** implemented first-party constrained hourly hydraulic calculation, conditional Zone Manager→Calculate source connection, not an all-system normative compliance release.
