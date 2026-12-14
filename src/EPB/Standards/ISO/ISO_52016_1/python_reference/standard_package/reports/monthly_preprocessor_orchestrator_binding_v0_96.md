# v0.96 monthly preprocessor orchestrator and contract-to-helper binding

Status: `monthly_contract_to_helper_binding_available_no_raw_workbook_validation_claim`

## Execution smoke result

- Case: `monthly_preprocessor_contract_example_v095`
- Zone: `ZT1`
- Months checked: `12`
- Annual heating need: `494.1466915719919` kWh
- Annual cooling need: `916.9765455977981` kWh

## Binding sequence

- `load or receive MonthlySolverInputContract`
- `validate month count, traceability and branch selectors`
- `map contract monthly arrays to monthly integrated helper subresult mappings`
- `execute monthly_annual_loop.run_monthly_annual_loop_6_6`
- `assemble MonthlySolverResultContract`
- `report conservative claim gates`

## Claim gates

- `monthly_preprocessor_orchestrator_available` = `True`
- `monthly_contract_to_helper_binding_available` = `True`
- `monthly_numeric_execution_from_contracts_claim_allowed` = `True`
- `monthly_raw_workbook_input_validation_claim_allowed` = `False`
- `long_unoccupied_period_branch_claim_allowed` = `False`
- `best600_best940_raw_monthly_xlsm_to_output_m_claim_allowed` = `False`
- `legal_certification_claim_allowed` = `False`

## Remaining blockers

- raw .xlsm Method_input/Input_c/Input_z/Input_p/ClimDat_m extraction to monthly contracts is not implemented
- long-unoccupied-period and intermittent branch execution is not connected to the facade
- monthly contract execution has not yet been compared to BEST600/BEST940 raw workbook monthly input extraction
- external runtime adapters from ISO 52010-1, EN 16798-1, ISO 6946, ISO 13786, ISO 13370, ISO 10077 and ISO 52022 are not executed in-package
