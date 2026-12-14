# v0.95 monthly preprocessor contract schemas and facade stub

Status: `monthly_contract_schemas_and_facade_stub_available_no_numeric_monthly_raw_input_claim`

## Contract blocks

- `monthly_climate_and_solar` → ISO 52010-1 → `schemas/monthly_climate_and_solar.schema.json`
- `monthly_use_profile` → EN 16798-1 → `schemas/monthly_use_profile.schema.json`
- `monthly_element_thermal_properties` → ISO 6946 / ISO 13786 / ISO 13789 → `schemas/monthly_element_thermal_properties.schema.json`
- `monthly_ground_boundary` → ISO 13370 → `schemas/monthly_ground_boundary.schema.json`
- `monthly_transparent_element_properties` → ISO 10077 / ISO 52022 / shading preprocessor → `schemas/monthly_transparent_element_properties.schema.json`
- `monthly_control` → project settings / EN 16798-1 operation profile → `schemas/monthly_control.schema.json`

## Claim gates

- `monthly_contract_schemas_available` = `True`
- `monthly_public_api_dataclasses_available` = `True`
- `monthly_facade_stub_available` = `True`
- `monthly_contract_example_available` = `True`
- `monthly_contract_to_helper_binding_claim_allowed` = `False`
- `monthly_numeric_execution_claim_allowed` = `False`
- `raw_workbook_monthly_validation_claim_allowed` = `False`
- `legal_certification_claim_allowed` = `False`

## Facade status

- Example validation: `monthly_solver_input_contract_structurally_ready_for_facade_stub`
- Numeric execution allowed: `False`

## Next steps

- Implement v0.96 monthly preprocessor orchestrator and contract-to-helper binding.
- Implement explicit intermittency and long-unoccupied-period branch selection before allowing numerical monthly facade execution.
- Extract BEST600/BEST940 xlsm raw monthly inputs into monthly contracts and compare generated monthly results to Output_m.
- Keep the v0.88 cached monthly xlsm validation as passed evidence but do not relabel it as raw-input validation.
