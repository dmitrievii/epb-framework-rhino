# v0.92 preprocessor contract examples and orchestrator stub

This document records the v0.92 integration scaffold for the modular ISO 52016-1 package.

## Architectural rule

ISO 52016-1 remains the hourly zone solver. Other validated standards packages are preprocessors. They must supply explicit, traceable contract blocks rather than being merged into the ISO 52016-1 calculation core.

## Added examples

- `examples/preprocessor_contract_orchestrator_minimal_2h.json` — explicit short smoke example.
- `examples/preprocessor_contract_orchestrator_bestest_9504_manifest.json` — BESTEST-style 9504-hour handoff manifest without embedding large vectors.
- `examples/preprocessor_contract_orchestration_chain.json` — package chain from preprocessors to solver input.

## Orchestrator stub

The stub is implemented in:

```text
standard_core/preprocessor_orchestrator_stub.py
```

Main entrypoint:

```text
run_iso52016_hourly_solver_orchestrator_stub_v0_92
```

The stub checks required contract blocks, traceability, time-axis consistency, and orientation references. It assembles the stable `SolverInputContract` dataclass and returns a solver-call plan.

It does not execute the thermal solver in v0.92.

## Conservative claim gates

Allowed:

- contract examples are available;
- orchestrator stub is available;
- `SolverInputContract` assembly is allowed.

Not allowed:

- external package runtime integration claim;
- numerical solver validation from the stub;
- whole-standard fully validated claim;
- legal/certification claim.

## Next step

`v0.93_solver_facade_binding_from_contracts_to_existing_hourly_time_loop_without_external_package_runtime_dependency`
