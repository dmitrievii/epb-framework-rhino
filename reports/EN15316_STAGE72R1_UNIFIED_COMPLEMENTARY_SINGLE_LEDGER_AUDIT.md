# Stage 7.2R1 — Unified EN 15316 + ÖNORM H 505x Complementary Calculation & Single Energy Ledger

## Release verdict: PARTIAL METHOD UNIFICATION (not full normative physical closure)

**User requirement:** There must NOT be two independent European and Austrian engines, duplicate carrier ledgers, or a switch between competing general/national results. EN 15316 provides the common physical method; applicable H 505x requirements supplement or supersede particular operations under an *audited clause-by-clause* precedence. One physical equipment identity, source dispatch, storage state, system heat flow and final carrier owner must remain unique.

This release corrects the Stage 7.2 dual-profile architectural abstraction and introduces a typed unified reconciliation boundary executed in the existing Calculate graph. It does **not** claim that all currently separate native H5056/H5058 mathematical implementations have been refactored into a single effective equation per operation.

## Baseline and sources

- Stage 7.2 full source ZIP: `IVANCALC_Eaw_EPB_EN15316_STAGE72_SHARED_THERMAL_DUAL_PROFILE_PARTIAL_FULL_SOURCE.zip`; SHA-256 `128a9b0a85a218d55a98881b6e5fa79746665e39308af1115ce4630af8342094`; 3,069 ZIP members; ZIP CRC PASS.
- EN 15316-3:2017 §6 defines the common water-based heating/cooling/DHW distribution heat losses and pump auxiliary energy; verified from the actual original 42-page document in Project Library. Annex A/B choices must be national-source-qualified. The present code does NOT represent all §6 equations or Annex B categories as fully verified.
- Existing native H5056/H5058/H5050 calculation source is retained. Existing H505x source tests demonstrate numerical operation, **not** equivalence of all effective clauses.

## Implemented source changes

1. `src/IVANCALC.Eaw.Orchestration/Stage72SharedThermalServiceLedger.cs`: removes `Profile`, `DualProfileEvidence`, and the two-route `View()` selector; the first-law thermal substrate is executed once and has no alternative national counterpart.
2. `src/IVANCALC.Eaw.Orchestration/Stage7IntegratedPhysicalClosureAudit.cs`: exposes the already-calculated scenario-specific thermal ledger via `ThermalScenarios`, allowing subsequent normative binding to reuse the same physical results without another invocation of the thermal audit. Historical `GENERAL_EN15316_AND_AUSTRIAN_H505X_NATIONAL_METHOD_PARITY_UNPROVEN` blocker is replaced with the actual unified-method rule-adjudication blocker.
3. `src/IVANCALC.Eaw.Orchestration/Stage72R1UnifiedComplementaryCalculation.cs`: typed operation registry with EN physical origin and H505x supplementary source scope; ONE set of 12-month physical service receipts. Existing H5056 useful heating/DHW and H5058 useful cooling are joined by service, physical zone, calendar and only the CURRENT native climate as **non-additive indicators**. Mismatched or absent boundaries are explicitly blocked, never adjusted by arbitrary percentages, coefficients or ratios. H5050 is a single existing aggregation source; Wind PV/CHP and storage source owners are untouched.
4. `src/IVANCALC.Eaw.Orchestration/At2025EawCalculationOrchestrator.cs`: executes unified binding after prior Stage 7 audit and existing real H5056/H5058/H5050 calculations, before assigning the H5050 result. It receives the CURRENT request's `ClimateBasis`; SITE H505x outcomes must never be copied into REFERENCE.
5. `src/IVANCALC.Eaw.Orchestration/EawOrchestrationResult.cs`: exposes `UnifiedComplementaryEnergyLedger` without creating a second energy carrier line.
6. `src/IVANCALC.Eaw.Orchestration/EawCalculationRequest.cs`: replaces incorrect dual-profile commentary with single-method contract.
7. `tests/IVANCALC.Eaw.Stage72.SharedThermalServices.Tests`: retains 22/22 original physical checks, replacing the old dual-profile positive test with a check that the duplicate normative path has been removed.
8. `tests/IVANCALC.Eaw.Stage72R1.UnifiedComplementary.Tests`: 24 new tests with paired 8,760-hour SITE/REFERENCE physical evidence, annual heating/cooling/DHW single-count conservation, missing native blockers, unique effective-operation registry, missing/mismatched useful boundaries, immutable identities, invalid input rejection, and no climate leakage.
9. `specification/phase7_23/phase7_23_12_stage72r1_unified_complementary_ledger_monolithic_component_snapshot.json`: updated strictly audited Grasshopper monolithic type roster.

## Operation registry and factual boundary

| Unified operation | General physical basis | National supplement | Status |
|---|---|---|---|
| Heating distribution | EN 15316-3:2017 §6 | H 5056-1:2025 | Physical single ledger; national equivalent equation audit OPEN |
| Cooling distribution | EN 15316-3:2017 §6 | H 5058-1:2025 | Physical single ledger; national equivalent equation audit OPEN |
| DHW distribution | EN 15316-3:2017 §6 | H 5056-1:2025 | Physical single ledger; national equivalent equation audit OPEN |
| Shared thermal storage | EN 15316-5:2017 | H 5056-1:2025 | One tank, no synthetic fuel split; national service allocation OPEN |
| Final/primary energy and CO₂ | General EPB energy balance | H 5050-1:2025 | Existing native one-time national aggregation; unchanged |

The registry records **applicability and precedence scope**, not an unproven assertion that all numerical substitutions have been completed. Every `IsNumericalReplacementVerified` flag is `false` pending clause-level comparison and independent examples.

## Actual validations executed in source tree

| Test | Verified result |
|---|---|
| Stage 7.2R1 unified method/ledger | 24 / 24 PASS |
| Stage 7.2 shared thermal service | 22 / 22 PASS |
| Stage 7 integrated physical audit | 26 / 26 PASS |
| Stage 7.1 cross-zone integrated suite | 343 / 343 cumulative PASS (requires Grasshopper API-stub restore) |
| EN 15316-5 Stage 6C.9 shared plant | 31 / 31 PASS |
| Stage 6F.4R3 native EN48 → H5056 → H5050 | 18 / 18 PASS (previous fixture has `EAW-H5050-LEDGER-CARRIER-001` diagnostic that must remain classified) |
| Stage 6G.3R1 electrical hourly dispatch | 34 / 34 PASS |
| .NET 8 Grasshopper API-stub monolith | 0 errors, 0 warnings |
| Grasshopper cold-load | 135 components; 2,405 source-defined types; 0 external IVANCALC DLL; PASS |

## Mandatory open blockers

- **Full numerical merge not yet complete.** Existing H5056/H5058 routines still calculate their national outputs; this release binds them non-additively into ONE physical report but does not replace all internal duplicated formula logic or integrate every effective national clause at its execution point.
- Native H505x result for current climate cannot be used to certify the other physical climate. Only a matching native scenario is compared. Cross-zone terminal-to-national zoning needs source-confirmed identity; DHW-TAP cannot be silently mapped to an arbitrary room.
- Useful room energy, source inlet and system distribution energy may have different normative boundaries. If amounts differ the discrepancy is recorded, not force-matched.
- The H5050 carrier ledger remains produced by the existing native one-time calculation; it is not recalculated from the physical receipts by the Stage7.2R1 metadata layer. Mixed-generator heating+DHW carrier attribution is not automatically solved.
- Full source-to-equation traceability and independently validated national numerical replacements for EN 15316-2/-3/-5 and H5056/H5058 need additional audit, plus OIB/H5050 wind credit decisions.
- Production Zone Manager automatic hourly service plans, full-site/reference ISO 52016 proofs and Windows/Rhino 8 acceptance are not verified.

## Next implementation gate

Stage 7.2R2 should migrate the physical EN 15316-3 distribution/emission operations and H5056/H5058 effective national choices into the **same executable step**, supported by a clause-level matrix: general formula, supplementary national clause, applicable conditions, precedence, physical dimensions and independent numerical tests. The native H505x calculations should consume the corresponding shared canonical receipts rather than constructing second distribution losses or pump-energy values. Work must proceed from source-approved clauses and cannot invent absent national values.
