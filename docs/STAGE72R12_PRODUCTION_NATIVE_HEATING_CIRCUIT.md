# Stage 7.2R12 — Native heating-circuit recalculation (limited physical scope)

## Objective and architecture

The single EN 15316 + ÖNORM H 505x executable physical model is retained. There are no second independent normative engines or duplicated final-energy postings. This revision replaces the R11 *fixture-only* circuit recalculator, **for the supported heating-only subset**, with invocations of two existing native executable physical subsystems:

1. `StageGEn15316Part2HourlyDeliveryRuntime.Reconcile`: physical terminal heat bounded by **independent, hourly available terminal heat**, with no power inferred from the current ISO demand.
2. `StageHHourlyHeatingCircuitRuntime.Evaluate`: frozen H5056 §5.3 heating curve and explicitly nonrecoverable external distribution UA. This is an engineering hourly interpretation; it is **not** a replacement for national monthly H5056.
3. `Stage72R9NativeHourlyCircuitGenerator` → R8/R7/R6: conserved pump hydraulics and one pump electricity owner.
4. `Stage72R10PostPumpIsoExecutionRuntime` + `Stage72R11NativeCoupledIterationRuntime`: actual post-pump ISO52016 re-execution and strict independent terminal-delivery fixed-point verification.

The automatic entry `Stage72R12AutomaticHeatingCalculateRuntime.Execute` executes a baseline ISO model with the same source-confirmed terminal capacities, constructs the source year's first-pass heating circuit hours using the native R12 recalculator, then calls R11. No user-filled `R9.SourceYear` is necessary **at this entry point**.

### Scope constraints (strict, fail-closed)

- Both SITE and REFERENCE climate cases have complete, independently identified 8,760/8,784-hour source vectors.
- One identified heating circuit per terminal zone, one Zone Manager heating curve per circuit, separately authored frozen PumpId topology.
- No common mixing header requiring unverified inter-branch enthalpy allocation; no unverified storage inside the circuit boundary.
- Explicit source-confirmed hourly terminal heat availability, and identical capacity/time/weather vectors in both the R12 and ISO executors. Climate and capability *labels alone are insufficient*.
- Frozen nonrecoverable distribution UA and corresponding environmental temperature. Recoverable room pipe gains require another native solver and are NOT approximated by this UA.
- Cooling and DHW, shared terminal zones/circuits, unverified generator/storage dispatch, zero/negative heating demands, and incomplete energy-owner identities are not silently accepted. Unsupported inputs produce a blocking condition.
- The automatic route is currently an explicit runtime API, **not** activated automatically inside the ordinary Grasshopper `Calculate` component. The ordinary production H5050 gate remains HOLD.

### Source identity and thermal/electrical ownership

The emission calculation uses independent available heat and provides actual terminal heat, bounded by availability. The nonrecoverable distribution model runs for delivered heat only. Pump motor/hydraulic heat is owned once by R9/R6; circuit entries never gain extra pump electricity. Returned heat is reconciled with real post-pump ISO execution. No H5050 or generator-fuel amounts are derived from these physical receipts.

### Numeric source constraints and tests

Test project: `tests/IVANCALC.Eaw.Stage72R12.ProductionNativeCircuit.Tests`.
Covers actual year-long ISO fixture, real native source re-execution, 8,784 leap hours, capacity clipping, zero-operation heat, negative service and topology blockers, temperature and capacity cross-axis verification, explicit HOLD, non-certification of H5050. Synthetic climate and product capacities are **test fixtures**, not certificates of validation against field measurements.

### Remaining scope for Stage 7.2R13+

Implement production hourly circuit graph with physical emission, supply/return pipe heat, zone recoverability, real heating/cooling/DHW branch allocation and storage/generator dispatch; connect both climates to standard Calculate and national H5056/H5058/H5050 ownership without second energy posting; validate on full two-zone complex cases and actual Rhino 8 Windows.
