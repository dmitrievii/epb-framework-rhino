# BESTEST600 v3.00 corrected validation matrix — v0.83

Package version: `v0.83_best600_v300_harden_corrected_output_details_equivalence_and_add_to_validation_matrix`

## Source

- Workbook: `DemoCalc_ISO_52016-1_v3.00_BEST600_DRYCOLD_2026-02-16.xlsm`
- Excel VBA executed in package environment: `False`
- Code.txt used for validation: `False`

## Cached Output_t equivalence

- Status: `cached_workbook_Output_t_equivalence_passed_single_case`
- Annual heating difference: 2.33150522035e-05 kWh
- Annual cooling difference: -2.12768336496e-05 kWh
- Max hourly signed-load difference: 2.62821444039e-05 W
- Max operative-temperature difference: 5.36319610944e-08 K

## Corrected Output_details equivalence

- Status: `cached_workbook_Output_details_node_temperature_equivalence_passed_after_744h_initialization_offset_correction`
- Hours compared: 48
- Nodes per hour: 33
- Values compared: 1584
- Max absolute node-temperature difference: 4.27205399944e-08 K
- Corrected timestep rule: `zero_based_9504_index = 744 + (Output_details_timestep_1_based - 1)`

## Validation matrix

- `single_xlsm_source_policy`: `active_excel_only_single_workbook_route`; claim allowed = `True`
- `cached_Output_t_equivalence`: `cached_workbook_Output_t_equivalence_passed_single_case`; claim allowed = `True`
- `corrected_cached_Output_details_node_temperature_equivalence`: `cached_workbook_Output_details_node_temperature_equivalence_passed_after_744h_initialization_offset_correction`; claim allowed = `True`
- `v081_discrepancy_regression`: `resolved_and_regression_guarded`; claim allowed = `True`
- `Clause_7_2_reference_table_screening`: `screening_only_not_final_pass_fail_validation`; claim allowed = `False`
- `Excel_VBA_macro_execution`: `not_performed`; claim allowed = `False`
- `multi_case_Clause_7_2_validation`: `not_claimed_pending_remaining_cases_and_tolerance_policy`; claim allowed = `False`
- `legal_or_certification_status`: `not_claimed`; claim allowed = `False`

## Claim gates

- best600_v3_00_single_workbook_cached_source_claim_allowed: `True`
- cached_workbook_output_t_equivalence_claim_allowed: `True`
- corrected_output_details_equivalence_claim_allowed: `True`
- v081_discrepancy_blocker_resolved: `True`
- single_case_BESTEST600_v3_00_cached_workbook_equivalence_claim_allowed: `True`
- Clause_7_2_reference_table_pass_fail_claim_allowed: `False`
- final_multi_case_Clause_7_2_validation_claim_allowed: `False`
- legal_certification_claim_allowed: `False`
- excel_vba_macro_reexecuted: `False`
- code_txt_used_for_validation: `False`

## Blocking items

- Excel VBA macro was not re-executed in the package environment.
- The v3.00 BESTEST600 basis is screening-only against ISO 52016-1:2017 Clause 7.2 tables because documented assumptions changed.
- Remaining BESTEST cases and final tolerance policy are not complete.
- No legal/compliance certification authority is represented by the package.

## Limitations

- Single BESTEST600 v3.00 cached workbook route only.
- Excel VBA was not re-executed; cached workbook Output_t and Output_details are the reference targets.
- The v3.00 BESTEST600 workbook basis contains documented internal-gain and layer-capacity changes and is not used as direct ISO 52016-1:2017 Clause 7.2 pass/fail evidence.
- BESTEST640, BESTEST900, BESTEST940 v3.00, free-floating cases, and final multi-case tolerance acceptance remain pending.
- No legal compliance or certification claim is made.
