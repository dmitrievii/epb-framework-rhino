# v0.95 monthly solver facade stub

Status: `monthly_solver_facade_stub_available_numeric_execution_blocked`

## Claim gates

- `monthly_facade_stub_available` = `True`
- `monthly_contract_to_helper_binding_claim_allowed` = `False`
- `monthly_numeric_execution_claim_allowed` = `False`
- `raw_workbook_monthly_validation_claim_allowed` = `False`

## Future call sequence

- `monthly_preprocessor_contracts.validate_monthly_solver_input_contract_v0_95`
- `monthly_contract_to_monthly_input_builder_mapping`
- `monthly_input_builder.build_annual_monthly_subresults_from_raw_zone_data`
- `monthly_annual_loop.run_monthly_annual_loop_6_6`
- `MonthlySolverResultContract assembly`
