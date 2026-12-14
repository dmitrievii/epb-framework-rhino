# Phase 4.4 calculation and results runtime contract

## Execution contract

`EAW Complete Calculation` exposes only:

1. `Model : EawModel`;
2. `Run : Boolean`.

The component does not expose normative profiles, target-compatibility modes, numerical tolerances, thread counts or individual RK/SK switches. Those remain internal to the certified orchestration layer.

When `Run=false`, no calculation is performed and a typed `NotRun` result is returned. Invalid authoring input returns `Failed`. A valid calculation returns `Completed` at the task level even when its source-closure state is `Partial`; the result's `IsComplete` flag remains false in that case.

## Task, cache and cancellation

The runtime uses a deterministic SHA-256 calculation fingerprint based on release, model fingerprint, calculation profile and climate basis. Completed or partial immutable results are cached. Concurrent identical requests share one active task. Each consumer can cancel its wait. When the last consumer cancels, the shared cancellation token is propagated through the orchestrator's staged pipeline. Cancelled results are never cached.

## Result container

One `EawCalculationResultData` contains six scenarios:

- `Real_RK`, `Real_SK`;
- `Reference_RK`, `Reference_SK`;
- `Allowable_RK`, `Allowable_SK`.

Each scenario contains monthly metrics, final-energy carrier rows, technical-energy state, requirement checks and scenario completeness. Result serialization uses `GH_IO_CHUNK_V1` with the frozen core contract fingerprint.

## Completeness

`IsComplete=true` requires:

- six H 5050 scenarios;
- all scenarios complete;
- no error diagnostic;
- every applicable normative module source-closed.

Numerically available but source-open results are retained as `Partial`. Missing required H 5056/H 5058/H 5059 assignments fail authoring validation before the calculation starts.

## Result views

The result components are projections only; they do not recalculate normative equations. Annual specific indicators are derived from the stored monthly totals and scenario gross floor area. Carrier-ledger filtering does not alter the underlying result.

## Export boundary

Phase 4.4 `EAW Export` writes ordinary result data. Phase 4.5 `EAW Evidence Export` will add audit replay, formal identity certificates and validation evidence.
