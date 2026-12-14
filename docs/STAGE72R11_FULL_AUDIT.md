# EPB Rhino Stage 7.2R11 — Full Technical Audit

Date: 2026-11-01. Base: R10 full source (SHA-256 recorded in manifest).

## Result

A bounded source-driven thermal/hydraulic fixed-point loop has been implemented in
`Stage72R11NativeCoupledIterationRuntime`. It combines existing R9 source-hour
network physics and genuine R10 ISO52016 executor reruns. A revised R10 interface
exposes `Observe` for diagnostic pre-verification without relaxing its original
`Execute` / `ValidateExecutedRun` acceptance checks.

Strict source continuity: 8760/8784-hour calendar, both climate scenarios, stable
frozen circuit/service/zone/storage identities, independent yearly native source,
explicit evidence partitions. Feedback proceeds only through a provided native
emission/distribution recalculator; unchanged source or topology mutation is rejected.
Failure and nonconvergence produce HOLD, never a H5050 result.

## Verified tests (new code and selected regression)

- R11 live ISO annual integration: 15/15 PASS, executed SITE and REFERENCE,
  verified known fixed point and native test-fixture reauthoring, negative gates.
- R10 physical ISO feedback: 12/12 PASS; R10 real ISO yearly: 9/9 PASS.
- R9 native circuits: 17/17 PASS. R8 native hydraulics: 18/18 PASS.
- R7 producer: 23/23 PASS. R6 physical source: 27/27 PASS.
- .NET 8 Linux Grasshopper stub compiled: 0 errors, 0 warnings.
- .NET 8 monolithic strict-stub compiled: 0 errors, 0 warnings.
- Monolithic cold-load: 135 GH components; 2451 source-defined types,
  0 external IVANCALC DLL; type inventory SHA-256 in snapshot.

Further prior-stage test status must be described only if independently rerun.
No Windows/Rhino 8 native runtime test was performed.

## Normative constraints

There is one physical EN 15316 + ÖNORM H505x method, not competing energy ledgers.
R11 introduces no additional H5050 electricity, H5056 energy or generator fuel.
This stage implements iteration and ISO source verification, **not** the complete
native emission/distribution/plant closed-loop production entrypoint. Production
H5050 certification is explicitly HOLD; no estimated pump hours or source-year
weather can be substituted for missing physical data.

## Remaining obligations

1. Native source re-execution for actual emitter, pipe, plant and cooling states.
2. Standard Calculate automatic invocation without late static source resolution.
3. Convergence, thermal and carrier cross-ledger validation in realistic multi-zone
   systems; independent reference weather; national device ownership for all electric loads.
4. Windows/Rhino8 end-to-end test and explicit normative crosswalk sign-off.
