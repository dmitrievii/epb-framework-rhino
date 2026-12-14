# Stage 7.2 — Shared Thermal Systems, Cooling/DHW Distribution and Dual Normative Profiles

**Release classification: PARTIAL PHYSICAL/SERVICE CLOSURE.** This release introduces an independently checked shared physical service receipt substrate and connects its opt-in verification to Calculate before H5050 publication. It does **not** prove full EN 15316-3 coverage, equivalent national H5056/H5058 numerical results for all system topologies, or automatic mixed-source fuel allocation.

## Architectural requirement: both methods must run

The immutable physical topology and device identity are common, but calculation profiles are not interchangeable:

- **General EN 15316**: source-specific generation, storage, service distribution, emission, auxiliary energy, hourly room exchange. The new Stage72 physical service layer records heating, cooling and DHW independently with no Austrian factor embedded.
- **Austrian ÖNORM H 505x**: the *existing separately executable* H5056 heating/DHW, H5058 cooling and H5050 aggregation compute national quantities with their own input rules and source provenance. Stage72 deliberately does not rewrite their equations or post an EN-derived carrier amount to them.
- A national adaptation can be a specialization at the architectural interface, **but mathematical equivalence of the whole EN and H505x algorithms is a testable claim, not an assumed identity**. National regulatory choices, aggregation rules and different boundaries must be resolved by an explicit method mapping and numerical benchmark.

## Source inputs and limits

- Baseline: `IVANCALC_Eaw_EPB_EN15316_STAGE71_CROSS_ZONE_PHYSICAL_CLOSURE_PARTIAL_FULL_SOURCE.zip`, 3,062 source members, checksum `9e9a40c4240ed4ee1c92695757984420a964edefe666b23738c8f54009777c84`.
- Original `BS EN 15316-3-2017.pdf`, 42 pages, accessible in Project Library, identifies heating, cooling, DHW water-based distribution heat flux and pump electricity, hourly/monthly/yearly time steps, Annex A/B national/default parameter decisions. The new Stage72 ledger is a physically derived conservation and provenance gate, **not a new claim of implementing every formula in §6 or Annex B**.
- Existing H5056/H5058/H5050 native source calculators retained unchanged; their original normative validation packages are not wholly re-audited in this stage.

## Implemented

| File | Purpose |
|---|---|
| `src/IVANCALC.Eaw.Orchestration/Stage72SharedThermalServiceLedger.cs` | Hourly signed heating/cooling/DHW circuit and pump ownership, full-year calendar, two independent ISO 52016 zone traces, monthly output, exact storage port replay, dual normative view without automatic national posting |
| `src/IVANCALC.Eaw.Orchestration/EawCalculationRequest.cs` | Opt-in SITE and REFERENCE frozen thermal service plans |
| `src/IVANCALC.Eaw.Orchestration/Stage7IntegratedPhysicalClosureAudit.cs` | Re-audit of source receipts with exact existing storage ledger and SITE/REFERENCE topology; explicit blockers for missing ISO/national parity |
| `src/IVANCALC.Eaw.Orchestration/At2025EawCalculationOrchestrator.cs` | Execute additional physical service audit before publishing H5050 (but never post unverified service fuel) |
| `tests/IVANCALC.Eaw.Stage72.SharedThermalServices.Tests` | Full-year and leap-year fixtures, zone/pump/storage invariants and mandatory-failure tests |

### Signed energy conventions (physical, not new normative equations)

For delivered thermal energy to a heating/DHW terminal, the boundary balance is

`input_from_generator_or_tank + pump_heat_to_fluid = terminal_heat + distribution_heat_loss`.

For a cooling circuit, input is **heat removed by the cold source**:

`cooling_source_heat_removed = terminal_zone_cooling + distribution_heat_gain + pump_heat_to_fluid`.

The room-system heat convention is `+` for heating, `-` for cooling. Positive chilled-pipe heat gain from a conditioned room means a **negative** room-system heat transfer. Pipe and pump losses are credited to their *physical* zone, not their terminal's zone. DHW hot-water tapping is not itself a room heater. Recovered zone heat cannot exceed the associated pipe heat loss; pump fluid and zone heat cannot exceed electrical input.

The shared tank's monthly *heating port* and *DHW port* deliveries must each equal the sum of physically linked service receipts for the same storage ID, year and climate. The generator's fuel/carrier ledger remains separate and is **never split artificially by service**.

A circuit must have a complete 8,760 or 8,784-hour series with one frozen identity; a second owner for the same circuit/hour or pump/hour is rejected. Separate independent signed ISO 52016 zone-hour evidence is needed to mark the actual room feedback independently verified. Failing evidence is not silently synthesized from the EN service result.

## Executed test evidence

| Test | Result / scope |
|---|---|
| Stage 7.2 shared service full-year / leap-year physical validation | 22/22 PASS |
| Stage 7.1 hydronic cross-zone coupled suite | 343/343 cumulative PASS |
| Stage 7 integrated physical audit | 26/26 PASS |
| EN 15316-5 shared heating+DHW physical plant | 31/31 PASS |
| Existing national H5057/H5058 validation fixture | 105 scalar checks, 0 failed |
| Native EN 15316-4-8 → H5056/H5050 numerical case | 18/18 PASS |
| Linux .NET 8 Grasshopper monolithic API-stub | 0 errors, 0 warnings |
| Grasshopper monolithic cold-load | 135 GH components, 2,401 source types, zero external IVANCALC DLL |

The Stage 7.2 result does not claim 343 entirely new test scenarios. The H505x tests establish that their **existing runnable pathways are not removed**; they do not establish numerical equality with the new EN shared distribution model on a common full-system fixture.

## Open blockers for FULL Stage 7.2 closure

1. Native Zone Manager still does not produce full 8,760/8,784-hour heating/cooling/DHW shared-circuit receipts with immutable device identity for every possible system topology. The new runtime is opt-in and source-checked at request boundary.
2. Independent ISO 52016 room-system energy proofs are required for cross-zone feedback. The new test fixture supplies them; production receipt sourcing remains topology-dependent.
3. Original EN 15316-3 §6 methods including all cooling, circulation, plant/return-water and Annex A national choices are not fully mapped and independently verified here. The new first-law boundary is necessary but not sufficient for normative coverage.
4. H5056/H5058/H5050 remain separate authoritative national engines. No side-by-side EN vs Austrian full-year calculation of the *same authored system* has been validated across all methods, especially reversible cooling and shared DHW systems.
5. National final-energy allocation for multiple generators feeding one mixed heating/DHW tank is not inferred from output heat proportions. H5056 and H5050 posting is held pending source-exact normative rules and independently documented service attribution.
6. Real Windows/Rhino 8 UI, document persistence, deployment and full-system site/reference acceptance remain untested.

### Verdict

**Implemented and tested**: physical shared-service receipt validation; unique circuit/pump owners; complete hourly cooling/heating/DHW distribution balances; independent zone feedback replay; mixed tank heating/DHW port replay; frozen SITE/REFERENCE; no automatic national posting. **Not claimed**: complete normative EN 15316-3 and H505x comparative closure or all-topology native Calculate activation.
