# Stage 7.2R13 — Native HVAC Circuit Graph (partial)

**Status: PHYSICAL SOURCE-HOURLY GRAPH VALIDATED / END-TO-END PRODUCTION H5050 HOLD.**

Baseline: `IVANCALC_Eaw_EPB_EN15316_STAGE72R12_PRODUCTION_NATIVE_HEATING_PARTIAL_FULL_SOURCE.zip`.

## Implemented

1. `Stage72R13NativeHvacGraph` in Orchestration: canonical immutable nodes for physical generators, a common storage unit and end-use circuits. Permitted directed edges: generator-to-storage, generator-to-circuit, storage-to-circuit. Each end-use edge carries a matching service identity. Heating/DHW are admitted; **cooling chiller physics is not admitted**.
2. Each physical generator owns one source-supplied hourly receipt (fuel or electricity, ambient heat, accepted output, internal loss, coproduct). Hourly conservation is validated; no allocation of fuel by heating/DHW demand.
3. Common physical storage: hourly state-of-charge continuity, nonnegative bounds, nameplate capacity and energy closure, including independently supplied tank loss.
4. Cross-check of independently supplied graph transfers against `Stage72SharedThermalServiceLedger.Plan.Circuits[].SourceThermalKwh` by (hour, CircuitId), preserving one thermal and electric ledger rather than posting another.
5. SITE and REFERENCE years must both have exact source chronology (8,760 / 8,784) and one immutable topology signature. Duplicates, missing records, unowned devices, changing topology, source mismatches and missing independent receipts are blockers.
6. Orchestrator `At2025EawCalculationOrchestrator.Calculate` conditionally evaluates R13 on `EawCalculationRequest` native graph/source years using existing physical circuit plans. `EawModel` to standard `Phase44ComponentRuntime.Calculate` passes these optional fields. Native H5050 original totals are preserved. Result carries `NativeR13HvacGraphAudit` and warning/HOLD without claiming national compliance.

## Tests and builds (current session)

- R13 own 19 positive/negative test cases: **19/19 PASS**, includes 8,760h and 8,784h for both SITE/REFERENCE.
- R12 regression **33/33 PASS**; R11 **15/15 PASS**; R9 **17/17 PASS**.
- .NET 8 monolithic Grasshopper stub compile: **0 errors, 0 warnings**.
- Strict monolithic cold-load: **PASS**; 135 GH components; 2,465 non-compiler-generated source types; 0 external IVANCALC assembly references.
- These tests are a *source-fed numerical validation*, not a full standard-Calculate real-project numerical run.
- Windows/Rhino 8 native runtime and full system execution were **not** tested.

## Normative physics and limitations

| Operation | Physics owner / closure | Boundary |
|---|---|---|
| Generator | Fuel/electric plus environmental input equals useful heat plus losses and electrical coproduct | Source hours provided externally; no source solver automatically dispatched |
| Shared tank | Start + accepted heat = end + withdrawn heat + loss | No synthetic storage history or arbitrary generator/DHW split |
| Heating/DHW distribution | Graph edge to circuit equals physical `SourceThermalKwh` of same hour and circuit ID | Physical Plan must exist independently (R9/R12 etc.) |
| Cooling generator | **HOLD** | Chiller electricity, waste heat rejection, heat extraction are not equated to heating-generator physics |
| H5050 | Non-posting source audit and diagnostic | Requires independent national posting and R4/R5 electric identities; no duplicates |
| Zone Manager static authoring | Not added for complete HVAC generator/storage graph | R13 graph is optional typed input; automatic Zone Manager full graph construction remains open |
| ISO52016 and R11 iteration | Existing tools unchanged | R13 does not itself execute coupled ISO reruns |

**Fundamental limitation:** `IndependentSourceEvidence` is a required label and **not cryptographic or source-native proof**. The physical generator hour is treated as supplied input; its identity and values are not automatically verified against EN 15316-4-x native generator output. This evidence is insufficient for final H5050 certification. No invention or imputation of hourly generation or consumption is permitted.

## Next closure tasks

1. Freeze a shared Zone Manager graph for pumps, generators, storage, end-use, including multiple heating/cooling/DHW systems and heat exchangers.
2. Connect actual hourly generator and storage methods and source-exact IDs to graph receipts; implement real dispatch, startup/part-load, bivalent operation, and heat rejection for cooling.
3. Connect standard Calculate to native R12→R11→R10 ISO52016 feedback; ensure all service-specific physics and controls are iterated, not fixture-fed.
4. Verify exact national H5056/H5058/H5050 source rows and physical auxiliary electricity without additional postings.
5. Independent year-long reference numerics and actual Windows/Rhino 8 end-to-end tests.

### Architecture decision

Exactly ONE executable physical calculation per operation, EN 15316 generally complemented/superseded where applicable by ÖNORM H 505x. No parallel profiles, no proportional fuel allocation, no double-ledger accounting.
