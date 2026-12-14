# v0.94 Monthly raw-input chain gap audit and contract plan

Package version: `v0.94_monthly_raw_input_chain_gap_audit_and_contract_plan`

Status: `monthly_raw_input_chain_gap_audit_completed`

## Current classification

- Current monthly input builder: `monthly_preprocessed_input_builder`
- Full raw workbook input claim allowed: `False`

## Implemented monthly chain

- `standard_core/monthly_energy.py` — implemented_core_monthly_heating_cooling_need_helpers
- `standard_core/monthly_transmission.py` — implemented_preprocessed_monthly_transmission_helpers
- `standard_core/monthly_ventilation.py` — implemented_method_a_method_b_external_reference
- `standard_core/monthly_internal_gains.py` — implemented_preprocessed_monthly_internal_gain_helpers
- `standard_core/monthly_solar_heat_gains.py` — implemented_preprocessed_monthly_solar_gain_helpers
- `standard_core/monthly_heat_capacity.py` — implemented_simple_and_preprocessed_capacity_helpers
- `standard_core/monthly_utilization_factors.py` — implemented_utilization_and_time_constant_helpers
- `standard_core/monthly_intermittency.py` — implemented_helper_functions_not_yet_auto_selected_by_facade
- `standard_core/monthly_wrapper.py` — implemented_one_month_integrated_precheck_no_long_unoccupied_period_default
- `standard_core/monthly_annual_loop.py` — implemented_twelve_month_precheck_loop
- `standard_core/monthly_input_builder.py` — implemented_preprocessed_input_builder_requires_upstream_terms

## Missing implementation matrix

| Block | Target files | Claim impact |
|---|---|---|
| `monthly_contract_schemas` | `schemas/monthly_climate_and_solar.schema.json, schemas/monthly_use_profile.schema.json, schemas/monthly_element_thermal_properties.schema.json, schemas/monthly_ground_boundary.schema.json, schemas/monthly_transparent_element_properties.schema.json, schemas/monthly_control.schema.json, schemas/monthly_solver_input.schema.json, schemas/monthly_solver_result.schema.json` | Blocks full monthly preprocessor-contract claim. |
| `monthly_public_api_dataclasses` | `standard_core/monthly_preprocessor_contracts.py` | Blocks stable external package interface for Clause 6.6. |
| `monthly_orchestrator` | `standard_core/monthly_preprocessor_orchestrator.py` | Blocks controlled assembly of monthly contracts into solver input. |
| `monthly_solver_facade` | `standard_core/monthly_solver_facade.py` | Blocks public raw monthly method execution route. |
| `monthly_climate_solar_aggregation` | `standard_core/monthly_preprocessor_orchestrator.py, monthly ISO 52010-1 adapter` | Blocks raw climate/solar to monthly method validation. |
| `monthly_transmission_ground_transparent_binding` | `standard_core/monthly_preprocessor_orchestrator.py, monthly element adapters` | Blocks full monthly envelope/ground/transparent-element route. |
| `monthly_intermittency_branch_selection` | `standard_core/monthly_wrapper.py, standard_core/monthly_input_builder.py, standard_core/monthly_annual_loop.py` | Blocks claims for intermittent or long-unoccupied monthly operation. |
| `best600_best940_raw_xlsm_monthly_input_validation` | `standard_core/best600_best940_monthly_raw_input_validation.py, tests/test_best600_best940_monthly_raw_input_validation.py` | Blocks raw xlsm input to Output_m monthly validation claim. |

## Roadmap

- **v0.95** — monthly_preprocessor_contract_schemas_and_facade_stub: monthly JSON schemas, contract dataclasses, and no-execution facade stub
- **v0.96** — monthly_preprocessor_orchestrator_and_contract_to_helper_binding: contract validation, twelve-month assembly, and bridge into existing monthly helpers
- **v0.97** — best600_best940_xlsm_raw_monthly_input_extraction_to_monthly_contracts: extract workbook monthly inputs from Method_input/Input_c/Input_z/Input_p/ClimDat_m into monthly contracts
- **v0.98** — best600_best940_raw_monthly_contract_to_output_m_validation: execute monthly facade from extracted contracts and compare against Calc_H_m/Calc_C_m/Output_m

## Claim gates

- `monthly_core_equation_claim_allowed` = `True`
- `monthly_cached_xlsm_equivalence_claim_allowed` = `True`
- `monthly_preprocessed_input_builder_claim_allowed` = `True`
- `raw_workbook_input_to_monthly_method_claim_allowed` = `False`
- `monthly_solver_facade_claim_allowed` = `False`
- `monthly_intermitency_auto_selection_claim_allowed` = `False`
- `full_clause66_monthly_raw_chain_validation_claim_allowed` = `False`
- `legal_certification_claim_allowed` = `False`
