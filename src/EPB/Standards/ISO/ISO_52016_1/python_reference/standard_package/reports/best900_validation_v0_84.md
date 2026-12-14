# BESTEST900 validation — v0.84

Package version: `v0.84_best900_validation`

## Architecture policy

ISO 52016-1 is kept as the hourly zone solver. Other validated standards packages are future preprocessors, not monolithic replacements for the zone solver.

## Source availability

- Input workbook available: `True`
- Calculation workbook available: `False`
- Cached workbook equivalence possible: `False`
- Status: `blocked_no_best900_calculation_workbook`

## Clause 7.2 reference targets registered

- Annual heating: `3360.0` kWh
- Annual cooling: `76.0` kWh
- Annual average operative temperature: `24.2` °C
- Heating peak: `4.067` kW
- Cooling peak: `4.043` kW

## Validation status matrix

| Validation layer | Status | Claim allowed |
|---|---|---:|
| source_availability | input_workbook_available_output_workbook_missing | True |
| cached_Output_t_equivalence | blocked_no_cached_output_t_source | False |
| cached_Output_details_node_temperature_equivalence | blocked_no_output_details_source | False |
| Clause_7_2_reference_target_registration | registered_for_future_solver_comparison | True |
| solver_execution_against_reference_tables | not_executed_in_v0_84 | False |
| multi_case_Clause_7_2_validation | not_claimed | False |

## Claim gates

- BESTEST900 cached-workbook equivalence claim allowed: `False`
- BESTEST900 solver/reference-table pass-fail claim allowed: `False`
- Final multi-case Clause 7.2 validation claim allowed: `False`
- Legal certification claim allowed: `False`

## Next step

`v0.85_best900_v230_input_workbook_to_9504_hour_solver_input_binding_or_provide_best900_xlsm`
