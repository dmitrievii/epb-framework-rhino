# v0.73 BESTEST940 v2.93 single-workbook cached validation source

Package version: `v0.73_best940_v293_single_workbook_cached_input_output_validation_source`

## Source policy

- Workbook: `Demo_ISO_52016-1_v2.93_BEST940_2025-08-12.xlsm`
- Case: `BESTEST940`
- Workbook version: `v2.93`
- Macro execution status: `not_executed_in_package_environment_cached_values_only`
- Validation source: same `.xlsm` workbook for inputs and cached outputs.
- `Code.txt` is not used for validation.

## Cached Excel outputs

- Annual heating: `1289.189470` kWh
- Annual cooling: `3216.775573` kWh
- Annual average operative temperature: `23.864184` °C
- Peak heating equivalent: `8.954455` kW
- Peak cooling equivalent magnitude: `3.866390` kW
- January 4 hourly load rows: `24`

## Screening against digitized Clause 7.2 case 940 references

This is a cached-workbook screening comparison, not a package solver validation.

| Metric | Excel cached | Clause 7.2 reference | Difference | Relative difference |
|---|---:|---:|---:|---:|
| Annual heating | 1289.189 kWh | 1303.000 kWh | -13.811 kWh | -1.060 % |
| Annual cooling | 3216.776 kWh | 3261.000 kWh | -44.224 kWh | -1.356 % |
| Peak heating | 8.954 kW | 9.793 kW | -0.839 kW | n/a |
| Peak cooling | 3.866 kW | 4.047 kW | -0.181 kW | n/a |

## Claims

- Excel VBA macro executed in package environment: `False`
- Python solver compared to Excel: `False`
- Final Clause 7.2 validation claimed: `False`

Next step: `v0.74_best940_v293_neutral_input_extraction_and_package_solver_cached_excel_comparison`
