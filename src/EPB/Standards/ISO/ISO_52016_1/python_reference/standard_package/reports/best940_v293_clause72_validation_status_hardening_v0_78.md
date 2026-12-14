# BESTEST940 v2.93 Clause 7.2 validation-status hardening — v0.78

Package version: `v0.78_best940_v293_clause72_reference_tables_report_and_validation_status_hardening`

BESTEST940 v2.93 cached-workbook equivalence is passed for Output_t and selected Output_details node temperatures. The comparison to digitized ISO 52016-1 Clause 7.2 reference tables is screening-only and is not a pass/fail validation claim. Final multi-case Clause 7.2 validation remains blocked until all required cases are executed with an approved tolerance policy.

## Source policy

- Workbook: `Demo_ISO_52016-1_v2.93_BEST940_2025-08-12.xlsm`
- Code.txt used for validation: `False`
- Excel VBA re-executed: `False`

## Cached workbook equivalence

- Output_t equivalence passed: `True`
- Output_details node-temperature equivalence passed: `True`

## Clause 7.2 reference-table screening

- Status: `screening_only_not_final_pass_fail_validation`
- Annual heating difference: -13.8105 kWh
- Annual cooling difference: -44.2244 kWh
- Peak heating difference: -0.838545 kW-equivalent
- Peak cooling difference: -0.18061 kW-equivalent

## Validation matrix

| Layer | Status | Claim allowed |
|---|---:|---:|
| source_policy | `locked` | `True` |
| cached_Output_t_equivalence | `passed_single_case_cached_workbook_equivalence` | `True` |
| cached_Output_details_node_temperature_equivalence | `passed_single_case_cached_workbook_equivalence` | `True` |
| Clause_7_2_reference_table_screening | `screening_only_no_pass_fail_claim` | `False` |
| Excel_VBA_macro_execution | `not_executed` | `False` |
| multi_case_Clause_7_2_validation | `blocked_pending_cases_and_tolerance_policy` | `False` |
| legal_or_compliance_certification | `not_claimed` | `False` |

## Claim gates

- Cached workbook equivalence claim allowed: `True`
- Clause 7.2 reference-table pass/fail claim allowed: `False`
- Final multi-case Clause 7.2 validation claim allowed: `False`
- Legal certification claim allowed: `False`

## Known limitations

- Only BESTEST940 v2.93 has package time-loop equivalence evidence in this version.
- Excel VBA was not re-executed; cached workbook outputs are used as reference targets.
- Clause 7.2 reference-table comparison is screening-only, not final pass/fail validation.
- Remaining Clause 7.2 cases are not yet executed in the same hardened route.
- No legal compliance/certification is claimed.

## Next step

`v0.79_best600_v293_single_workbook_or_v230_input_plus_calculation_workbook_route`
