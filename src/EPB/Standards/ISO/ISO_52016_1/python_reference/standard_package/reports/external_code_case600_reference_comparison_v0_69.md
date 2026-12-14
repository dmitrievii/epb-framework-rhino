# v0.69 external Code.txt case-600 reference-table comparison

Package version: `v0.69_external_code_case600_reference_table_comparison_and_tolerance_draft`
Case identifier: `600`
Status: `screening_comparison_only_input_basis_not_compatible`
Input basis compatible with reference tables: `False`
Final Clause 7.2 validation claimed: `False`

## Headline screening deltas

| Metric | Calculated | Reference | Abs. error | Rel. error % | Status |
|---|---:|---:|---:|---:|---|
| `annual_heating_need_kwh` | 3591.615 | 5133.000 | 1541.385 | -30.03 | `not_applicable_screening_only` |
| `annual_cooling_need_kwh` | 2322.968 | 7503.000 | 5180.032 | -69.04 | `not_applicable_screening_only` |

## Draft tolerance policy status

- Approval status: `draft_not_approved_for_final_validation`
- Final validation use allowed: `False`

## Release blockers

- official DRYCOLD/BESTEST hourly weather and element-indexed solar input not yet used in the external-code run
- monthly, peak, hourly January 4, and operative-temperature outputs are not yet extracted from Code.txt
- draft tolerance policy is not approved for final validation
- cases 640, 900, 940, 600FF, and 900FF are not yet compared
- Excel macro workbook outputs are not yet executed/extracted

## Next step

`v0.70_external_code_case600_official_input_extraction_or_excel_macro_case600_output_details`
