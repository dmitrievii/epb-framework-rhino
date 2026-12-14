# BESTEST900 v2.30 package time-loop execution against Clause 7.2 reference tables — v0.86

Package version: `v0.86_best900_v230_execute_package_time_loop_against_clause72_reference_tables`
Validation status: `failed_clause72_reference_table_comparison_discrepancy_detected`

## Source

- Input workbook: `ISO_52016-1_INPUT_v2.30_BESTEST900_2023-11-21.xlsx`
- Calculation workbook: not available
- Excel VBA executed: `False`
- Code.txt used for validation: `False`

## Reference-table comparison

| Metric | Package | Reference | Difference | Tolerance | Passed |
|---|---:|---:|---:|---:|---:|
| Annual heating, kWh | 1725.226742 | 3360.000000 | -1634.773258 | 50.000000 | `False` |
| Annual cooling, kWh | 3297.177703 | 76.000000 | 3221.177703 | 50.000000 | `False` |
| Peak heating, kW | 3.954931 | 4.067000 | -0.112069 | 0.081340 | `False` |
| Peak cooling, kW | 3.865000 | 4.043000 | -0.178000 | 0.080860 | `False` |
| Annual average operative temperature, °C | 24.300313 | 24.200000 | 0.100313 | 0.200000 | `True` |

## Claim gates

- input_binding_claim_allowed: `True`
- package_solver_execution_claim_allowed: `True`
- cached_workbook_equivalence_claim_allowed: `False`
- clause72_pass_fail_claim_allowed: `False`
- final_multi_case_validation_claim_allowed: `False`
- legal_certification_claim_allowed: `False`

## Limitations

- No BESTEST900 .xlsm workbook is available, so cached Output_t equivalence cannot be performed.
- The direct package-vs-Clause-7.2 comparison fails in v0.86 and requires root-cause analysis.
- Code.txt is excluded from validation evidence.
- Final multi-case Clause 7.2 validation remains not claimed.
