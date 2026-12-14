# Stage 7.2R11 — Native Coupled Hourly Thermal–Hydraulic Iteration (partial)

## Executable boundary

The iterative runtime is `src/IVANCALC.Eaw.Grasshopper/Runtime/Stage72R11NativeCoupledIterationRuntime.cs`.
It re-evaluates the existing R9 fluid network and pump physical operations and calls
`Stage72R10PostPumpIsoExecutionRuntime.Observe`, which **really executes** ISO 52016
with the current system-heat boundary. An unverified ISO pass is not a final receipt.
The final `R10.ValidateExecutedRun` is authoritative: the full-year signed terminal
energy must match the actual ISO delivery for every hour/zone within its strict tolerance.

Iterative execution for both *separate* `ClimateBasis.Site` and `ClimateBasis.Reference`:

1. Use a frozen, independently calculated year of hourly emitter/distribution
   circuits (`R9.SourceYear`) and unchanged Zone Manager pumps / controls / routing.
2. Execute R9 → R8 hydraulic evaluation, producing source heat and per-pump operation.
3. Inject in-room pipe/pump heat into the ISO 52016 boundary via R10 and
   re-execute actual thermodynamics. Record pointwise terminal delivery residuals.
4. If both climate years match exactly to R10 acceptance, attach verified ISO receipts
   to the physical plans. These are **not** fuel/electricity postings.
5. If unmatched, invoke a caller-supplied **native emitter/distribution recalculator**.
   Demand/distribution/pipe loss must be solved again using the actual ISO output;
   the source, service, circuit, storage identity and year must remain frozen.
6. Reject unchanged nonconverged sources, topology changes, absent recalculator,
   missing SITE/REFERENCE data, or iteration cap. Return HOLD (no certified plans).

The interface `INativeCircuitRecalculator` is deliberately required when the delivered
power diverges. The project does **not** yet supply a production implementation of
this native callback in standard `Phase44ComponentRuntime.Calculate`. There is no
non-physical proportional scaling, no fabricated hours from monthly H505x and no
second electricity owner. A caller-supplied callback is not itself normative proof
of having executed the physical emitter/distribution solver.

## Tests and scope

`tests/IVANCALC.Eaw.Stage72R11.NativeCoupledIteration.Tests`: actual stateful ISO
execution twice per iteration (SITE and REFERENCE), 8760-hour fixture; initial
convergence, mismatch HOLD, fixture-native recomputation and convergence, immutable
circuit topology, missing climate, unchanged source and iteration-limit gates.
The deliberately simple native recalculation used in the test is a FIXTURE only;
it does not implement real mixed-service/distribution/storage physics or proof of
independently sourced reference-climate weather.

R10's previous public `Execute` contract remains strict. `Observe` is a separate
non-certifying access path used by R11, and never creates a national H5050 entry.
The old R2–R10 physics and EN/H505x method precedence are not modified.

## Outstanding production blockers (mandatory)

- Add the native emitter/distribution re-execution adapter to the frozen Zone Manager
  topology and normal Calculate entrypoint; source exact heating, cooling and DHW.
- Supply independently climate-specific ISO 52016 materializations and terminal
  capacities and explicitly authored zone gain partition evidence.
- Integrate generator/storage dispatch and part-load control into EACH fixed-point
  iteration; prove energy closure and convergence for mixed heating/cooling/DHW.
- Bind finished results through the existing R7→R6→R4/R5 identity path and
  independently reconcile all H5050 electrical components and national H5056/H5058
  service rows, without double posting or allocating shared fuel by assumption.
- Verify a complete real Rhino8/Windows Calculate, site and reference years.

**Release status: partial source, production H5050 HOLD.** A passing R11 ISO fixture
or Linux API-stub build does not establish full national compliance.
