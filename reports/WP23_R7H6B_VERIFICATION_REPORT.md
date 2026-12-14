# WP-23 R7H6 B — Verification report

Baseline: R7H6 A, parent source fingerprint verified. .NET SDK 8.0.423, Linux with Grasshopper API stubs. Research source candidate.

## Focused numerical and regression verification

| Suite | Assertions | Status |
|---|---:|---|
| R7C generation | 130/130 | PASS |
| R7E storage | 113/113 | PASS |
| R7H coupled topology | 182/182 | PASS |
| WP05 R5 multizone | 63/63 | PASS |
| Total | 488/488 | PASS |

19 new checks (164–182): supply compensation and return losses, heating and cooling first-law closure, quadratic pressure and electrical power, physical motor-heat sign, cold pipe safety, design flow, generator outlet limit, gross dispatch request, thermal and operating-point receipts, zone gain routing, two-hour actual matrix feedback, immutable prior state, idle behavior, missing ambient zone, conflicting device ID, stable equipment identity, instantaneous overload, storage-fed rejection, direct cooling feedback. The initial no-storage test exposed the inherited R7E registry restriction; the final candidate uses the existing R7H4 joint route for a storage-free building. R7E registry validation itself was not relaxed.

## Actual test values

A synthetic heating case with 0.200000000 kWh of emitter demand resolves a compensated generator supply of 35.150753 °C, generator return 32.949826 °C, and 0.171969 m³/h on-flow. Generator heat: 0.228962293 kWh. Pump electricity: 0.000367406 kWh. Combined signed pipe and direct pump ambient heat is 0.029329699 kWh, obtained by first-law closure. This is a separate fixture from the two-hour matrix trial; the latter reports first-hour zone gains of 0.057511541 kWh and a maximum matrix residual of 1.0430812835693359e-7 J. These are synthetic qualification values, not real-building validation.

## Physical and architectural scope

# WP-23 R7H6 B — Direct physical distribution and pump feedback
Parent: R7H6 A. Research source candidate; production Calculate unchanged.

## Implementation
- `R7H6Distribution` implements a steady on-flow two-pipe direct branch with explicit supply and return UA, independent ambient destinations, compensated generator supply and actual return, quadratic system resistance and constant declared pump efficiency. The pump hydraulic/electrical calculation reuses `EffectiveEpbDistributionPumpEquations`. Hydraulic work dissipates in the water, motor losses are explicitly split between water and ambient. Pump heat to water is applied after the return pipe. Signed heating and cooling receipts close the first law.
- `R7H4HeatingCoupler` prepares the gross generator-side request before the existing physical dispatcher is called. It preserves the room-side emitter requirement and scales all on-flow energy receipts with actual delivered fraction. Actual generator supply temperature is used for performance evaluation. Rejects instantaneous generator overload even if average hourly capacity appears sufficient. Limits and validation are applied before acceptance. Cooling reuses the same signed physical branch model.
- `R7H4CanonicalInputs.CircuitBoundary.Distribution` is optional, explicit runtime data. `R7H5CanonicalHour` resolves zone temperature per trial and records the accepted pipe and pump receipts alongside storage receipts. `R7H6CoupledHour` feeds signed ambient gains to the thermal matrix with explicit convective/radiative fractions. A building with no authored storage now executes through the existing joint generator/emitter path with an empty tank state, without changing the R7E nonempty registry contract.
- Device IDs are checked for duplication within materialized circuits and against the existing equipment registry. R7H6 requires stable distribution device identities throughout the supplied calendar. No pump energy is consumed by an idle branch. Pump electricity is retained as a separate physical receipt; it is not yet posted into a consolidated production final-energy ledger.

## Qualified domain and limitations
One unmixed emitter per modeled circuit and one dedicated generator with no other service/charging connection, no part-load curves, minimum modulation or separate generator auxiliaries, and no whole-unit-inclusive auxiliary energy boundary. A storage-fed circuit, unprotected cooling pipes, infeasible generator supply temperature, excessive flow, conflicting physical ID or instantaneous generator overload is rejected. Existing circuits with no optional distribution data retain their prior lossless research behavior; the model is not automatically selected based on authored distribution settings. No automatic UA/pressure/pump materialization from Zone Manager, no network head/pump curve intersection, no pump speed or valve solver, no standby or pipe thermal capacitance, no time-resolved pressure transients, and no shared distribution/storage pipes or generator capacity across modeled branches. H4 inverse control optimizes emitter-side temperatures, not overall system energy. All hydraulic schedules remain explicit. Current scope is an incremental physical research route, not complete EN 15316-3 national-method qualification. No production Calculate admission or full-year qualification. The R7H6 A limitations, B3 external charging-control discrepancy and earlier HF1 broader regression blockers remain open. Windows/Rhino runtime untested.

## Build verification
- Ordinary Grasshopper API stub build: PASS, 0 warnings and 0 errors.
- Monolithic stub build: no confirmed successful result within the execution window; treat as unverified.
- Actual Windows/Rhino execution and production qualification: pending.
