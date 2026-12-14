# v0.72_excel_tables_only_validation_source_policy_and_neutral_schema

Status: `excel_tables_are_primary_validation_source_code_txt_ignored`
Final Clause 7.2 validation claimed: `False`

## Validation source policy
- Excel tables used for validation: `True`
- Code.txt used for validation: `False`
- External code adapter active: `False`

## Source manifest
- Active source count: `11`
- Ignored source count: `1`

| Role | Count |
|---|---:|
| input_dataset | 6 |
| macro_enabled_calculation_workbook | 2 |
| calculation_and_input_workbook_archive | 1 |
| multizone_calculation_and_input_workbook_archive | 1 |
| method_and_workbook_usage_documentation | 1 |

## Neutral extraction schema
- Schema ID: `excel_table_validation_neutral_case_schema_v0_72`
- Status: `schema_ready`
- Missing required sections: `[]`
- Reference output sheets: `Output_t, Output_m, Method_output, Output_details`

## Case 600 cached Excel target retained for screening
- Source: `v3.00 cached calculated workbook from prior v0.70 extraction`
- Annual heating: `5384.667` kWh
- Annual cooling: `8041.146` kWh

## Workflow
- Next-step count: `3`
- Blocked-step count: `2`
- Next version: `v0.73_case600_excel_table_neutral_schema_extraction_and_cached_output_comparison`

## Next step
`v0.73_case600_excel_table_neutral_schema_extraction_and_cached_output_comparison`
