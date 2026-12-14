# Stage 6G.3 — EN 15316-4-10 / Wind + PV + CHP Unified Electrical Bus

## Release status

**PARTIAL PHYSICAL ELECTRICAL OWNERSHIP CLOSURE; AUSTRIAN H5050 WIND NATIONAL CREDIT HELD**.

This stage implements a strictly opt-in, non-additive **native calculation adapter** at the existing `At2025EawCalculationOrchestrator` H5050 result boundary. Wind is recalculated from frozen EN15316-4-10 turbine configuration and twelve provenance-bearing weather receipts. **PV and CHP are read only from H5056-origin H5050 §16 electrical production**: CHP is not dispatched a second time, and no generator fuel/auxiliary row is created or replaced.

It does **not** assert that a generic European wind-yield calculation determines the Austrian national energy-certificate electricity credit. The installed OIB/H5056 PV-specific legal allocation (`PhotovoltaicSolargebotGeneration`, `PhotovoltaicCompensationGeneration`, `PhotovoltaicOptimizationGeneration`) is not repurposed for wind. The physical wind output never becomes an invented PV entry, nor does it arbitrarily reduce primary energy or CO2. **An explicit error diagnostic makes national certification fail closed when wind has been activated**.

## Source references and scope

- EN 15316-4-10:2017 §§5.1–5.8, Table 4–6, equations (1)–(8); numerical engine Stage 6G.2, Python v1.0 reference retained unchanged.
- ÖNORM H 5056-1:2025 §16 equations (311)–(316): **existing** CHP+PV electricity allocation. The expression does not automatically create a third legally creditable technology category.
- ÖNORM H 5056-1:2025 PV §12 equations (197)–(222): PV-specific legal partitions remain untouched.
- ÖNORM H 5050-1:2025 and OIB-Richtlinie 6:2025: national conversion and certification require an authoritative documented method; no unverified wind credit coefficient or netting method has been introduced.

Official public context: https://www.oib.or.at/kernaufgaben/oib-richtlinien1/richtlinien/oib-richtlinien-2025/ . An authoritative, clause-exact wind-credit determination in the Austrian 2025 national framework is **still a source blocker**, not treated as implicitly permitted.

## Pipeline

```
Zone Manager frozen Wind contract + measured/referenced SITE and REFERENCE weather
  -> EN15316Part410NumericalWind.CalculateYear (Stage 6G.2)
  -> per-source wind annual/monthly receipts and frozen bus identity
H5056/H5050 original CHP gross + PV gross + all electricity demand
  -> Stage6G3UnifiedWindPvChpElectricalBus.Calculate
  -> non-additive H5050ScenarioResult.UnifiedWindPvChpPhysicalBus
     (turbine IDs, PV IDs, CHP IDs, month-by-month engineering balance)
  -> H5050 national final energy / primary energy / CO2 **UNCHANGED**
  -> H5050 national certification HOLD until national wind method is verified
```

Native `At2025EawCalculationOrchestrator` calls `Stage6G3UnifiedWindPvChpElectricalBus.Apply` immediately following complete H5050 materialization. Zero optional wind candidates retains the old H5050 object by reference, preserving backward behavior. Non-zero candidates require **one physical SITE and one distinct REFERENCE climate receipt set**, with an identical frozen static turbine/bus topology. Benchmarks/allowable states are not changed.

## Ownership and physical invariants

- A turbine ID is unique on a bus, and cannot collide with any stated PV or CHP device ID.
- Every wind turbine freezes its own owner and the exact roster of *other* devices on the same electrical bus; any difference rejects the entire calculation.
- Every wind year contains exactly January–December for one year and one weather scenario; no invented missing month, and no mixing of source climates.
- The CHP and PV energy appears once, from the **existing** H5050 §16 allocation. No new CHP fuel or PV electrical carrier flows are created. Wind generation is calculated exclusively from EN15316-4-10 numerical functions.
- Wind turbine auxiliary equipment is blocked if it still belongs to generator/shared electrical infrastructure and has no separately quantified and owned load. This avoids silently discarding or double counting it.
- An existing PV battery blocks this simplified bus: SOC, charge, discharge and curtailment are not reconstructed from monthly data.
- For each month let `G=Gwind+Gpv+Gchp`, `D=building electricity`. Without metered evidence the model publishes **bounds only**: `DirectUse <= min(G,D)`, `GridImport >= max(0,D-G)`, `GridExport >= max(0,G-D)`. The bounds do not assert hourly simultaneity or actual self-consumption.
- Optional externally sourced meter evidence for a bus and month permits observed direct-use under the explicit no-storage/no-curtailment condition: `G+GridImport=D+GridExport`; `DirectUse=G-GridExport=D-GridImport`, and `0<=DirectUse<=min(G,D)`. The provided `METER:` reference is a provenance contract, **not an independent authentication or meter-data ingestion service**.
- When mixed generation operates, individual PV/CHP/wind contributions to import/export are **not** invented. The physical boundary result is aggregate, with per-technology **gross** generation only.

## Tests performed in the working source tree

- Stage 6G.3 new test program: **29/29 PASS** (two wind turbines sharing one bus; both physical modes; invariants, climate pairing, anti-double-counting, national hold, negative scenarios).
- Stage 6G.2 numerical parity: **419/419 PASS** including 402 independent Python reference fixtures.
- Stage 6G.1 frozen contract: **54/54 PASS**.
- Stage 6F.4R3 native H5056/H5050 scenario: **18/18 PASS**.
- Stage 6F.2 Python parity: **749/749 PASS**.
- Stage 6E.1: **46/46 PASS**.
- .NET8 Orchestration Release: **0 warnings, 0 errors**.
- Grasshopper monolithic API-stub Release: **0 warnings, 0 errors**.
- Grasshopper monolithic cold-load: **135 components, 2,381 source-defined types**, source-type SHA-256 `d9d7617a997dfbef83dce687ac7a9482b5cff735971181ff6da1202c22376867`, **0 external IVANCALC DLL**.

Note: This is a controlled **synthetic positive meter fixture**, not an actual measured building. Native Windows Rhino8, Zone Manager UI wind authoring, actual utility meter verification, full H5050 wind credit and device-level PV/CHP lineage are **not tested / not integrated**.

## Source-specific unresolved blockers

1. **National wind credit**: no verified Austrian H5056/H5050/OIB rule to allocate this EN15316-4-10 production to national HEB/PEB/CO2. The result explicitly holds national certification whenever activated.
2. **PV/CHP physical device identity**: pre-existing H5050 gives aggregate CHP and PV totals; explicit bus device rosters are cross-checked for uniqueness but are not yet independently proven against every producer's native H5056 device lineage. Do not call this device-level source ownership fully closed.
3. **Time resolution**: monthly weather/production cannot determine hourly direct use, export or import; a real meter or full hourly dispatch is required. The synthetic meter-fixture demonstrates mathematics, not real-world proof.
4. **Storage and curtailment**: any existing PV battery is blocked; turbine/shared-grid auxiliaries also block when not accounted elsewhere.
5. **UI**: `EawCalculationRequest.NativeWindElectricalCandidates` and `NativeElectricalBusEvidence` activate the native graph only when injected as explicit evidence. Standard GH Zone Manager has no complete wind-turbine authoring UI in this stage.
6. **Annex C**: inherited Stage 6G.2 independent Python audit has unresolved differences between simplified/product curve methods and printed Annex C; no formula alteration for calibration.
7. **Native Rhino**: no runtime Windows/Rhino8 file opening or serialisation test was executed here.

## Suggested next target

Stage 6G.3R1 — Austrian H5050 Wind Credit Source Adjudication + Native PV/CHP Generator Identity Lineage + Hourly/Metered Electrical Dispatch. **Do not assume a positive legal method exists**; if none is authorized, retain the non-additive physical bus and national hold.
