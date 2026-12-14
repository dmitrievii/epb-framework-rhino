# v0.88 BEST600/BEST940 monthly calculation method cached xlsm validation

Status: `passed_cached_monthly_method_validation_for_selected_workbooks`

## Claim gates

- `monthly_method_cached_workbook_equivalence_claim_allowed`: `True`
- `raw_input_to_monthly_solver_validation_claim_allowed`: `False`
- `excel_vba_reexecution_claim_allowed`: `False`
- `final_multi_case_clause72_validation_claim_allowed`: `False`
- `legal_certification_claim_allowed`: `False`

## Case results

| Case | Workbook | Annual heating diff kWh | Annual cooling diff kWh | Max monthly heating diff kWh | Max monthly cooling diff kWh | Status |
|---|---|---:|---:|---:|---:|---|
| BEST600_v300 | DemoCalc_ISO_52016-1_v3.00_BEST600_DRYCOLD_2026-02-16.xlsm | 0 | 0 | 0 | 0 | `passed_cached_monthly_method_core_equation_and_output_m_consistency_check` |
| BEST940_v293 | Demo_ISO_52016-1_v2.93_BEST940_2025-08-12.xlsm | -2.27373675443e-13 | 0 | 0 | 0 | `passed_cached_monthly_method_core_equation_and_output_m_consistency_check` |

## Scope note

This validates the monthly calculation method core equations using cached `Calc_H_m`, `Calc_C_m`, and `Output_m` values. It does not execute Excel VBA and does not yet validate the full raw monthly input chain.
