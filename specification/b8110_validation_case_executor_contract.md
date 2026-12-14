# B 8110-6-2 validation case executor contract

## Purpose

`IVANCALC.Eaw.B8110.ValidationCaseExecutor` is the only permitted bridge from prepared validation scenario projects to the production B 8110 calculation pipeline. The normative oracle fixtures are never used as calculation inputs.

## Separation of concerns

- `validation/B8110_6_2_2025/*.json` = immutable normative oracle and abbreviated source input evidence.
- `validation/B8110_6_2_2025/execution/...` = prepared scenario-project references used by the solver.
- `candidate-results/*.json` = solver output.
- `ValidationRunner`/`PolicyResolver` = independent comparison; they do not call the solver.

This prevents circular validation.

## Fail-closed rules

A scenario is not executed if its prepared project is absent, strict project validation fails, a required H 5056/H 5059 transfer is absent, or any upstream kernel returns an error. Missing data must never be reconstructed from expected B 8110-6-2 results.

## Scenario project rule

Each heating scenario has its own immutable project because cases 3 and 4 contain recoverable DHW gains while cases 1 and 2 do not. NWG projects must contain the lighting transfer required by the selected H 5059 validation case.
