# WP-23 R7H5 A — Physical storage coupling

Parent: R7H4 C joint operating-point source candidate. Status: compiled, focused headless research qualification passed. No production Calculate admission.

## Implementation

`R7H5StorageCoupler.Step` prepares heating and cooling demands using the existing R7H4 thermal couplers. Each fully mixed sensible hot/cold buffer receives an explicit previous state and a charging boundary (generator outlet, requested maximum charge, priority). The R7E analytical standby exchange and controller limit admissible charge before a single canonical draft generation dispatch. Storage charging targets use the authored storage-to-generator links, not fabricated distribution circuits. After dispatch, only the actual thermal charge receipt is applied; storage discharge is limited by required delivery temperature, inventory, transfer power and demand. The new finish interface delivers storage-supplied energy to the same terminal calculation used for direct delivery. Previous states are not mutated; the caller commits returned end states. Direct circuit demand and storage charging share generator capacity, service priority, modulation and reversible-mode interlock. Equal outlets are required when one generator supplies positive same-service direct and charging requests, or multiple tanks; the existing dispatcher still enforces its own compatibility restrictions. All draft admission checks remain active.

Signed first law: delta U = sign*(charge - discharge) + ambient gain, where sign = +1 for heating, -1 for cooling. Generator charge and storage discharge are separate transfers, not independently summable end-use energy. Storage discharge equals delivered room energy in the ideal lossless branch boundary. Passive exchange is evaluated using two exact exponential half-steps around sequential ideal charge then discharge. The tank is not guaranteed to deliver at the setpoint for all instantaneous substeps; this is an hourly inventory model, not an independently validated hydraulic simulation.

## Verification

.NET SDK 8.0.423 Linux, Grasshopper API stubs. Actual logs in reports/.

| Suite | Result |
|---|---|
| R7H3/R7H4/R7H5 coupled topology | 63/63 PASS; 17 new assertions |
| R7C generation | 130/130 PASS |
| R7E storage | 113/113 PASS |
| Ordinary Grasshopper stub compilation | PASS, zero warnings and errors |
| Monolithic Grasshopper stub compilation | PASS, zero warnings and errors |

New assertions cover actual receipts, hot/cold signed first-law closure, terminal delivery, immutable previous state, consecutive steps, inadequate delivery temperature, missing/wrong state keys, two tanks sharing 10 kWh generator budget, direct + storage sharing 10 kWh, rejection of different positive direct and charging outlets, full tank preventing charge, analytic idle standby loss, and reversible heating/cooling priority with storage charging. The R7E test project had a stale explicit R7C source list missing R7H3 types; fixed by using the same R7C directory glob as the generation test project. The initial ordinary build had inconsistent dependency metadata after monolithic build; restored with explicit ordinary build flags and then compiled both variants successfully.

## Limits and decisions

- Dedicated one-discharge-circuit-per-tank, fully mixed sensible heating/cooling buffers, ideal direct-series topology only. No direct generator bypass to a storage-fed branch; no shared discharge branch or multiple branch discharge from a tank; no DHW cylinder, tank-in-tank, ice, stratification, four-port or exchanger model in this interface. The R7E model rejects unsupported topologies and requires evidence for vapour-tight chilled storage.
- Caller supplies explicit thermal and humidity boundaries and storage charging request/state; no automatic Zone Manager hourly adapter for this increment. Charging preview is conservative: it does not use future discharge to increase charging headroom; charge then discharge is an ideal within-step sequence, not an optimized simultaneous hydraulic solution. No independently validated instantaneous flow or source-return temperature coupling; no distribution losses, pump loads, recoverable ambient gains to zones or full storage controller optimization.
- Storage ambient gain/loss is recorded in the storage result but not posted to a production zone balance. Generator and storage state results are returned together; the final global ledger is still R7H6. No accepted Calculate changes. R7H2 HF1 broader regression blockers remain unresolved and were not rerun. Windows/Rhino runtime not tested. This is a research source candidate, not a production release.
