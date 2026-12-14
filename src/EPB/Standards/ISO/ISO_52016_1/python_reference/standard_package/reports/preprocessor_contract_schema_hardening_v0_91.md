# v0.91 preprocessor contract schema hardening and public API stabilization

## Headline conclusion

The ISO 52016-1 package now exposes hardened preprocessor contract schemas and stable public API dataclasses. ISO 52016-1 remains the hourly zone solver; external standards packages must provide validated preprocessed inputs through explicit schema-checked contracts.

## Contract blocks

| Contract block | Preprocessor | Schema | Public API | Target code |
|---|---|---|---|---|
| `hourly_climate_and_solar` | ISO 52010-1 | `schemas/hourly_climate_and_solar.schema.json` | `HourlyClimateAndSolarContract` | standard_core/hourly_solar_gains.py, standard_core/hourly_time_loop_scaffold.py |
| `use_profile` | EN 16798-1 | `schemas/use_profile.schema.json` | `UseProfileContract` | standard_core/hourly_internal_heat_gains.py, standard_core/hourly_ventilation.py, standard_core/hourly_load_control.py |
| `element_thermal_properties` | ISO 6946 / ISO 13786 / ISO 13789 | `schemas/element_thermal_properties.schema.json` | `ElementThermalPropertiesContract` | standard_core/hourly_node_properties.py, standard_core/hourly_thermal_transmission.py, standard_core/hourly_state_vector.py |
| `ground_boundary` | ISO 13370 | `schemas/ground_boundary.schema.json` | `GroundBoundaryContract` | standard_core/strict_ground_element_node_mapper.py, standard_core/hourly_node_properties.py, future hourly matrix facade |
| `transparent_element_properties` | ISO 10077 / ISO 52022 | `schemas/transparent_element_properties.schema.json` | `TransparentElementContract` | standard_core/annex_e_windows.py, standard_core/annex_f_shading.py, standard_core/hourly_solar_gains.py |
| `adaptive_state` | ISO 52016-3 | `schemas/adaptive_state.schema.json` | `AdaptiveStateContract` | standard_core/annex_g_dynamic.py, standard_core/hourly_time_loop_scaffold.py |
| `solver_settings` | orchestration layer | `schemas/solver_settings.schema.json` | `SolverSettingsContract` | standard_core/hourly_time_loop_scaffold.py, standard_core/hourly_load_control_iteration.py |
| `solver_result` | ISO 52016-1 solver output | `schemas/solver_result.schema.json` | `SolverResultContract` | standard_core/hourly_energy_need_postprocessing.py, standard_core/hourly_single_step_result_extraction.py |

## Claim gates

| Claim | Allowed |
|---|---:|
| `preprocessor_contract_schema_hardened` | True |
| `public_api_stabilized_for_modular_integration` | True |
| `preprocessor_numeric_validation_claim_allowed` | False |
| `external_package_integration_claim_allowed` | False |
| `whole_standard_fully_validated_claim_allowed` | False |
| `legal_certification_claim_allowed` | False |

## Next recommended step

`v0.92_preprocessor_contract_examples_and_orchestrator_stub_for_iso52016_hourly_solver`
