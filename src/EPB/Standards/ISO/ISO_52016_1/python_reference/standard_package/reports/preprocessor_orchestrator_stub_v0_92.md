# v0.92 preprocessor contract examples and orchestrator stub

## Headline conclusion
Preprocessor contract examples and a dependency-free orchestrator stub are added for ISO 52016-1 as hourly zone solver. The stub assembles and validates SolverInputContract bundles but does not claim numerical solver validation or external-package integration.

## Example files
- `examples/preprocessor_contract_orchestrator_minimal_2h.json` — Small dependency-free smoke example with explicit arrays for every hourly contract block. (schema_and_orchestrator_binding_smoke_only)
- `examples/preprocessor_contract_orchestrator_bestest_9504_manifest.json` — BESTEST-style 9504-hour integration manifest showing the future package handoff without embedding large arrays. (manifest_contract_planning_only)
- `examples/preprocessor_contract_orchestration_chain.json` — Traceable multi-standard package chain from external preprocessors into ISO 52016-1 solver input blocks. (integration_chain_documentation_only)

## Orchestrator stub
- Module: `standard_core/preprocessor_orchestrator_stub.py`
- Entrypoint: `run_iso52016_hourly_solver_orchestrator_stub_v0_92`
- Actual solver execution performed: `False`

## Steps
1. `load_contract_bundle`
2. `check_required_contract_blocks`
3. `check_traceability_for_each_block`
4. `check_hourly_time_axis_consistency`
5. `check_orientation_references_against_solar_vectors`
6. `assemble_solver_input_contract_dataclasses`
7. `return_solver_call_plan_without_numerical_execution`

## Stub run result
- Validation passed: `True`
- Solver execution status: `not_executed_stub_only`
- Assembled contract type: `SolverInputContract`
- Total hours: `2`

## Claim gates
- `orchestrator_stub_available`: `True`
- `contract_examples_available`: `True`
- `solver_input_contract_assembly_allowed`: `True`
- `preprocessor_numeric_validation_claim_allowed`: `False`
- `external_package_runtime_integration_claim_allowed`: `False`
- `hourly_solver_numerical_execution_claim_allowed`: `False`
- `whole_standard_fully_validated_claim_allowed`: `False`
- `legal_certification_claim_allowed`: `False`

## Next step
`v0.93_solver_facade_binding_from_contracts_to_existing_hourly_time_loop_without_external_package_runtime_dependency`
