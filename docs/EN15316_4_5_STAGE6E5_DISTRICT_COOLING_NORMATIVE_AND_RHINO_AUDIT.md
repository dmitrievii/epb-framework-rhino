# Stage 6E.5 — EN 15316-4-5 / ÖNORM H 5058 / ÖNORM H 5050 — District Cooling Physical Closure, National HOLD and Integration Verification

Release: 2026-10-31. Baseline: Stage 6E.4 FULL SOURCE, SHA-256 `4baa299978c45daab99bcfd8bcca819d4a60210148249a1f1cf13e1bba681ea7`.

## Decision / authoritative boundary

The **national H5050 district-cooling primary-energy and CO2 posting is ON HOLD**. The published Austrian **OIB-Richtlinie 6, Ausgabe September 2025, section 7** provides factors for electricity, district heat, waste heat and other carriers but no independently enumerated **Fernkälte** / purchased chilled-water factor. The section's `fKT` cooling-technology choices do not create a purchased-district-cooling energy carrier. It is therefore forbidden to derive a primary-energy factor for district cooling from a generic heat-pump, compression, absorption, district heat, or electricity row. Supplier-specific EN 15316-4-5 indicators must be retained separately from nationally prescribed conversion factors.

Authoritative publicly accessible evidence: https://www.oib.or.at/wp-content/uploads/oib-rl_6_september_2025.pdf (Section 7). Original full-text ÖNORM H 5058-1:2025 and H 5050-1:2025 were **not available** as machine-readable/source files for this stage; independently verified national equivalence is **NOT claimed**. A departure based on a national interpretation, approval or documented exception requires an explicit authoritative decision and traceability and must be implemented in a *subsequent* version.

## Critical defect repaired

Before this stage several constructors and converters labelled physical district cooling as `H5050EnergyCarrier.DistrictHeatRenewable`. This was incorrect regardless of whether the energy demand numbers were correct: it could apply district-heating primary energy and CO2 factors to purchased cold and contaminate national results.

The correction is a **new distinct carrier** `H5050EnergyCarrier.DistrictCoolingUnrated` (appended, preserving existing enum numeric IDs). Every identified source mapping now uses it:

- `StageDAdvancedSystemsComponents.cs` maps H5058 DistrictCooling to unclassified purchased chilled energy.
- `Phase43ComponentRuntime.cs` maps Grasshopper DistrictCooling to unclassified purchased chilled energy.
- `Phase46ComponentRuntime.cs` sets the cooling project preset's FinalEnergyCarrier to `DistrictCoolingUnrated` rather than `DistrictHeatRenewable`.
- `H5058CoolingCalculator.ToH5050Transfer` explicitly splits mixed Eq.(61) carrier flows instead of classifying the entire `QKEB` under the zone's single final-energy carrier.
- `EnergyChartsComponent.cs` names the new carrier `District cooling — physical kWh (H5050 factor HOLD)`; no misleading district-heat chart label.

## Physics and energy ownership

The H5058 Eq.(61)-series is split into separately identified streams and checked for monthly energy conservation (12/12):

1. **Purchased chilled energy:** `MonthlyDistrictCoolingEnergy`, `DistrictCoolingUnrated` — this equals the delivery at the building cooling meter only when independently reconciled.
2. **On-site compression electricity:** `MonthlyCompressionMachineElectricity`, normal H5050 electricity.
3. **Absorption heat:** `MonthlyAbsorptionMachineHeat`, its existing source-validated heat carrier — not a purchased-chilled carrier.
4. **Building-side cooling auxiliaries:** heat rejection, RLT pump, static pump and room fan electricity; provenance is preserved.
5. **Cooling-period ventilation air transport:** existing ventilation electricity, not an imported district-cooling input.

`H5058NativeDistrictCoolingBoundary.Reconcile` independently matches each source-closed H5058 cooling zone to **one unique physical meter** and a static EN 15316-4-5 supplier/network identity. Each of the 12 months must have a calendar key `yyyy-MM` in sequential order, matching service owner, scenario, period and supplier indicator energy. The physical source-closed H5058 series must match independent metered deliveries. Multiple meters/zones within a single network are allowed, but neither zone nor meter is duplicated; all physically district-cooled zones must be covered. External network losses/pumps remain owned by the supplier; building-side auxiliaries remain in building electricity. No guessed fractions or exporter credits.

The reconciled evidence has status `PHYSICALLY_RECONCILED_NATIONAL_H5050_HOLD`. It **does not post** unclassified purchased cold to the H5050 national factors and is an API-level evidence path, not an end-to-end Windows Rhino 8 UI integration.

## Fail-closed national scenario

- `H5050ConversionFactorCatalog.Resolve(DistrictCoolingUnrated)` throws `EN45-6E5-COOLING_CARRIER_HOLD`.
- `H5050MonthlyConversionFactorCatalog.Resolve(...)` propagates the same prohibition.
- `H5050ScenarioCalculator.Calculate` detects any unrated district cooling ledger entry **before** invoking even a user-provided factor resolver. This prevents an arbitrary custom callback from bypassing the national hold.
- Valid district heat, existing compression, and absorption paths remain unchanged.

## Test evidence (net8.0, Linux, with Grasshopper stubs)

| Suite | Clean source status |
|---|---|
| New Stage 6E.5 cooling source, carrier, and refusal tests | 32/32 PASS |
| Stage 6E.4 multizone + Stage 6E.3 regression bundle | 134/134 PASS |
| Stage 6E.3 native coupling standalone | 87/87 PASS |
| Stage 6E.2R1 Python parity / TR replay | 276/276 PASS |
| Stage 6E.1 frozen source boundary | 46/46 PASS |
| Stage 6C.9 shared plant tests | 31/31 PASS |
| Grasshopper monolithic build, API-stubs | 0 errors, 0 warnings |
| Grasshopper cold-load, strict stub assembly | PASS; 135 GH components, 2304 source-defined types, 3854 assembly types, 0 external IVANCALC references |

The older Stage 6E.4 **134-test suite contains** Stage 6E.3 tests. Do not total these counts as independent unique test cases.

Cold-load source-defined type SHA-256: `c57b35237b8081eecdcad6bd74bfc43c8ed81e176cd816c6572e124a1645f044`. A **new immutable Stage 6E.5 monolithic census** is checked in; previous Stage 6E.1 census remains unchanged. This validates stub component inventory and assembly boundaries **only**, not Windows Rhino 8 native loading.

## Unverified / blocking

- Genuine Rhino 8 / Grasshopper on Windows (UI persistence, loading, component wiring and native geometry) **NOT TESTED**, because the execution environment is Linux without Rhino.
- Full authorized ÖNORM H 5058-1 and H 5050-1 provisions, national exceptions and actual public authority rules are **not in the supplied primary-source set**. No final legal conversion of imported chilled energy.
- Full solution `IVANCALC.Eaw.sln` all-project build not a passing acceptance criterion here; older CS0433 type-collision tests were reported previously. Only the stated monolithic build and listed test projects are evidence.
- The evidence reconciliation is exposed as a typed orchestration API, **not yet a graphical receipt editor automating this call from Calculate**. Do not claim UI-end-to-end H5058 meter matching is active.
- Exact H5058 default factors and example acceptance were not independently cross-replayed against the unavailable original PDF in this stage; the existing H5058 physics code was retained.

## Required native Rhino verification when a Windows session is available

1. Open Rhino 8 and Grasshopper from an empty session with the produced GHA; check assembly resolution, all 135 components (including the Stage 6E4 district authoring nodes), unchanged GUIDs, and absence of duplicates.
2. Instantiate District Energy configuration and monthly receipt components, enter a source-closed 12-month cooling provider and separate on-site cooling auxiliaries. Save `.gh` and reopen.
3. Verify physical Zone/Network/Meter IDs and distinct source owner, scenario, and months survive serialization.
4. Run H5058 for a district-cooled zone; review physical kWh and building auxiliary electric kWh. If source evidence is complete, run the new reconciliation and inspect the `PHYSICALLY_RECONCILED_NATIONAL_H5050_HOLD` result.
5. Attempt H5050 for the purchased-chilled carrier. Confirm explicit `EN45-6E5-COOLING_CARRIER_HOLD` with **no national PEB or CO2 total**. Confirm district heating and compression-only comparison cases continue to run.
6. Repeat with changed meter, duplicate meter, missing month, different climate scenario and source-open cooling result; each must refuse the physical evidence or national posting as defined.

## Next decision gate

Obtain and independently audit the complete ÖNORM H 5058-1:2025 and H 5050-1:2025 originals and any authoritative Austrian mapping of Fernkälte. If no permitted national mapping exists, physical reporting remains separate and H5050 must remain held. Only after a documented regulatory choice and native Windows/Rhino 8 tests can national posting be activated.
