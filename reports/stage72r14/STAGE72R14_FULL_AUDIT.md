# Stage 7.2R14 — Native Source-Exact Direct Generator Dispatch (PARTIAL)

**Status:** native direct heating/DHW generator bridge **implemented and numerically validated**; all-service hourly generation/storage and production H5050 **HOLD**. Baseline: Stage 7.2R13 full source ZIP, SHA-256 `0b4629485c11e247366ca009b74027ad1aee4b5a9fb393ab20c377e844539bc6`.

## Implemented physical path

1. New `src/IVANCALC.Eaw.Grasshopper/Runtime/Stage72R14NativeDirectGenerationBridge.cs` calls the existing `StageHUniversalHourlyGenerationRuntime.Step` at every hour, carrying its controller state sequentially. This **does not** implement an independent generator calculation or reinterpret national coefficients.
2. Reads a frozen `EawUniversalGenerationPlant` **only** from Zone Manager's single resolved Heating system at the standard `Phase44ComponentRuntime` path. A direct heating/DHW graph and independently source-solved hourly thermal circuits and climate data must also be provided. No conversion of monthly energy to hourly time series.
3. The bridge generates exactly one generator-owned fuel/environmental-energy/loss receipt per physical generator and hour. Heating and DHW edge flows are taken from that generator's source-native delivered heat; **fuel is never allocated** to services. The same equipment has one shared capacity budget, with the native controller maintaining bivalence and DHW priority.
4. R13 source records are now obtained from actual Stage H outputs (not arbitrary supplied generator values) and checked against independently provided `Stage72SharedThermalServiceLedger.Plan` by identity/hour/service using `Stage72R13NativeHvacGraph.Audit`. SITE and REFERENCE are computed separately (8760 or 8784 hours).
5. Standard `EawCalculationRequest` passes executed receipts to R13 and carries the specific R14 HOLD/dispatch-provenance status. Concurrent R9/R13 and R14 source owners are rejected. H5050 monthly postings are **not** modified by this feature.
6. Unmet generator capacity, missing weather or circuit hours, changed IDs, duplicate edges/rows, unsupported service or generator, and topology discrepancies are blockers, not repaired with guessed parameters.

## Verified tests in this work session

- R14 native direct generator bridge: **17/17 PASS**; full-year 8760 and leap-year 8784, heating and DHW on one source, two-source bivalence, source-owned carrier split, unmet load HOLD, cooling/storage/CHP excluded, corrupted chronology/graph ID/duplicate row negative cases.
- R13 independent first-law graph regression: **19/19 PASS**.
- R12 real ISO 52016 / native heating-circuit integration regression: **33/33 PASS**.
- Strict monolithic Grasshopper .NET 8 stub compilation: **0 errors, 0 warnings**.
- Monolithic stub cold-load: **PASS**; 135 GH components, 2469 source-defined types, zero external IVANCALC DLL references (full source-roster SHA-256 recorded in strict snapshot).
- All statements concern the test project and Linux/.NET 8 stub assembly, not native Windows/Rhino 8.

## Non-negotiable physical limits

- **Storage HOLD:** this direct bridge does not simulate common EN 15316-5 storage, secondary heat exchangers, stratification, charge/discharge or DHW separation. Do not bypass storage by pretending generator-to-consumer direct edges.
- **Cooling HOLD:** positive cooling extraction requires correct chiller input, rejection and controls; a heating generator first-law equation is not a cooling method.
- **CHP/Fuel cell HOLD:** no native co-product hourly receipt in this bridge; do not map fuel cell to boiler.
- **Generation-method limits:** existing Stage H performance is research-grade at the declared full-load point; no unverified cycling/standby/startup/plant part-load physics. Does not replace all EN 15316-4-x requirements.
- **Input provenance:** physical circuit hours, weather and the frozen graph are explicitly required. String evidence is not proof of originating from an executed ISO 52016/R12 calculation, and Zone Manager does not yet automatically construct a complete source-exact graph and yearly circuit plan for every service.
- **H5050 HOLD:** native physical graph output is non-posting; no independent national posting verification of all carriers, device electricity, storage and other auxiliaries. Existing monthly H5050 remains authoritative where applicable; this feature must not add second fuel/electricity totals.
- **No full feedback closure:** R14 does not execute R11 iterations with the source dispatch inside every ISO 52016 pass. No Windows/Rhino 8 execution performed.

## Next required closure

Connect the real EN 15316-5 shared storage and its generator-owned per-hour charge records to R13, including mixed source types, tank-in-tank potable demand, thermal exchanger limits and loss ownership. Then couple source dispatch to R11/R12 iterative ISO 52016 and finish device-exact H5050 reconciliation in native Calculate. No additional parallel normative engine.

## Clean ZIP release gate

- R14 test executed from fresh extracted source ZIP: **17/17 PASS**.
- .NET 8 strict monolithic stub build from fresh extracted ZIP: **0 errors, 0 warnings**.
- Monolithic cold-load from extracted ZIP: **PASS**; 135 GH components, 2469 source types, 0 external IVANCALC assembly references.
- ZIP CRC and inventory are checked again on the final archive.
