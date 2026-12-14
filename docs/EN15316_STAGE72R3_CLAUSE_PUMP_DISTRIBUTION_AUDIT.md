# Stage 7.2R3 — Clause-level EN 15316-3 / H5056 / H5058 distribution and pump migration

**Classification: PARTIAL EXECUTABLE NORMATIVE INTEGRATION — NOT COMPLETE STANDARD CLOSURE.**

## Source authority and approach
- EN 15316-3:2017 source read from original 42-page Library PDF; §6.4.3 (pipes Eq 1-19), §6.4.5 (pumps Eq 20-30), §6.4.7 (recoverability Eq 32-35).
- ÖNORM H 5056-1:2025-10-15 original 114-page Library PDF inspected; §13.2-13.3 Eq 225-245, national coefficients and Table 56. H5056 pipe Eq 29,32-34,66-70 remain subject to their own national parameterisation.
- ÖNORM H 5058-1:2025-10-15 original 46-page Library PDF inspected; §10.2 Eq 32-60, Table 14, Table 15, national pump control and efficiency choices.
- Original normative PDFs are not reproduced in this source archive. Their available source extracts were reviewed; retain source licensing restrictions.

### One calculation engine, not parallel profiles
Native H5056/H5058 equation entrypoints now call shared *dimensional* operators in `src/IVANCALC.Eaw.Core/TechnicalSystems/EffectiveEpbDistributionPumpEquations.cs`. This does NOT change the public national entrypoint contracts or create independent calculation results. The source's national factors and operating-time rules are evaluated at their original caller. The Stage 7.2R1 non-additive energy ledger remains the sole posting boundary. Independent standard-specific tests are reference oracles only.

## Implemented calculation migrations
1. **EN 15316-3 Eq (20) vs H5058 Eq (38)/(39)**: Hydraulic power, SI Pa·m³/s/1000 and European kPa·m³/h/3600; strictly reconciled units. Both produce kW.
2. **EN Eq (22) vs H5058 (36)/(37)**: Hydraulic energy = power × time × part-load × specified correction. National balancing factors remain at H5058 source (e.g. 1.0 / 1.25 where the original conditions apply), not hardcoded in the shared operator.
3. **EN Eq (23) vs H5058 (34)/(35)**: Electrical pump work = hydraulic energy × expenditure factor. Only the original H5058 entrypoints post this work.
4. **H5058 (43)/(44)**: Design coolant volume flow dimensionally in m³/s. Heat-capacity/density defaults remain from H5058 native caller; input unit mismatch in published table handled explicitly without assuming all EN data equal national data.
5. **H5058 (55)/(56), (57)/(58), (59)/(60)**: Common finite and dimensionally valid operators; national curve and pump-adaptation coefficients retained. **No substitution** of EN 15316-3 (24) EEI/control law.
6. **H5056 (243)**: Heating hydronic distribution pump rated electricity from kW × hours, same operator as the physical pump-energy closure.
7. **H5056 (226),(227),(229),(245)**: National pump power coefficients based on floor area, one common watts-to-kW and hour integration. Catalog coefficients retained unchanged. DHW / storage / heating pump device identities still must be unique in the system ledger.
8. **H5056 (29),(34),(32)/(33),(67)/(68)**: The sum of physical pipe conductances, signed physical segment energy and W·h→kWh now uses common core, preserving the national correction factors, heating duration, DHW branch term and conditioned/unconditioned distinctions. H5056 (66) was migrated previously.
9. **EN Eq (7)**: A *signed* pipe segment heat-flow operator is exposed for heating/cooling. H5056's nonnegative temperature-difference clamp is preserved in its own callers. The two are not conflated.
10. **EN Eq (32)-(35)**: A non-posting auxiliary recoverability calculator returns zone and fluid portions, with sign-dependent cooling. Source-specific recovery fractions and owners are caller responsibilities; not automatically posted to ISO 52016 or H5050.

## Source and numerical issues expressly NOT resolved
- **EN §6.4.1** is a steady-state procedure applicable at hour/month/year steps; it explicitly states it is not suitable for dynamic simulation. Applying hourly distribution results within dynamic ISO 52016 is an engineering hybrid and requires independently audited coupling; it is not a claim EN 15316-3 itself provides a dynamic pipe solver.
- **National H5058 (55)-(60)** and EN (24)-(28) differ in EEI/control and default selection. A numerical identity for the energy operator does *not* prove normative equivalence of their pump-energy methods. Source selection and provenance must remain explicit.
- **H5058 (40)-(42),(45)-(54)** retain national formulas, losses, capacity allocation and operating schedules. They are not automatically replaced by EN defaults. Multiple separate pump circuits (§10.2) cannot be merged as one unnamed device.
- **H5056 distribution and DHW** source coefficients, pipe insulation and topology tables, full native auxiliary posting and all nonmigrated entries still need independent cross-clause review. H5056 (246) run-time and generation auxiliaries remain original native implementation.
- Actual electricity ownership across a shared heating/DHW pump and a cooling circuit requires canonical device-level posting into the full Calculate service topology, not just scalar equality.
- Shared storage cannot allocate generator fuel between heating and DHW by artificial energy shares. H5056 multiple-system weighted approximations are not a substitute for the physical multi-source state.
- H5050 national final energy/CO2 and temperature feedback require complete end-to-end national numerical validation, not only current scalar checks.
- Native Windows Rhino8/Zone Manager UI and real Grasshopper document were not executed in this environment; Linux API stubs are distinct.

## Test results
| Verification | Status |
|---|---|
| New Stage 7.2R3 clause/pump numerical and negative tests | **1,357/1,357 PASS** |
| Stage 7.2R2 effective equation migrations | 398/398 PASS |
| National H5057/H5058 | 105 checks / 0 failed |
| H5056 base chain | 4/4 PASS |
| EN 15316-3 physics | 28/28 PASS |
| Stage 7.2R1 unified ledger | 24/24 PASS |
| Stage 7 integrated audit | 26/26 PASS |
| Stage 7.2 shared thermal service | 22/22 PASS |
| Monolithic GH .NET8 API-stub build | 0 errors / 0 warnings |
| Cold-load | PASS; 135 GH components; 2410 source types; 0 external IVANCALC DLL |

This is a **partial executable clause migration**, NOT full verification of every distribution/pump and all auxiliary-energy methods. The migration is deliberately fail-closed for invalid dimensional inputs and preserves the original national method selection.
