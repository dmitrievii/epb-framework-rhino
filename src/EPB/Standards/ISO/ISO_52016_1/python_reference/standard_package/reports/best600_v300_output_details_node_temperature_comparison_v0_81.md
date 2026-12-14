# BESTEST600 v3.00 Output_details node-temperature comparison — v0.81

Package version: `v0.81_best600_v300_output_details_node_temperature_extraction_and_selected_day_comparison`

## Source

- Workbook: `DemoCalc_ISO_52016-1_v3.00_BEST600_DRYCOLD_2026-02-16.xlsm`
- Excel VBA executed in package environment: `False`
- Code.txt used for validation: `False`

## Extracted Output_details periods

- Source sheet: `Output_details`
- Hours compared: 48
- Nodes per hour: 33
- Node-temperature values compared: 1584

## Package selected-node comparison to cached Output_details

- Status: `cached_workbook_Output_details_node_temperature_equivalence_failed_discrepancy_detected`
- Max absolute node-temperature difference: 10.3901555096 K
- Mean absolute node-temperature difference: 1.6437658126 K
- Mean signed node-temperature difference: 0.842620182838 K
- Passed: `False`

## Largest discrepancies

- period_1 hour 10, node 18 (wall E, node 5): -10.3902 K
- period_1 hour 10, node 11 (wall S, node 5): -10.2852 K
- period_1 hour 7, node 2 (adiabatic floor, node 1): 9.98456 K
- period_1 hour 7, node 29 (flat roof, node 1): 9.69303 K
- period_1 hour 10, node 23 (wall W, node 5): -9.64907 K

## Claims

- output_details_cached_values_extracted: `True`
- package_selected_state_vectors_generated: `True`
- compared_to_cached_excel_output_details: `True`
- node_temperature_equivalence_to_cached_excel_output_details_passed: `False`
- output_t_equivalence_from_v080_remains_passed: `True`
- discrepancy_requires_follow_up: `True`
- excel_vba_macro_reexecuted: `False`
- code_txt_used_for_validation: `False`
- final_clause_7_2_validation_claimed: `False`
- legal_certification: `False`

## Limitations

- This version detects a node-temperature discrepancy for BESTEST600 v3.00 Output_details rather than hiding it behind the v0.80 Output_t equivalence pass.
- Excel VBA was not re-executed; cached Output_details values are the comparison target.
- The discrepancy is not yet root-caused; likely candidates are v3.00 layer-derived node-property binding, Output_details node order, or selected-period convention differences.
- Only BESTEST600 v3.00 selected Output_details periods are checked in this version; no final Clause 7.2 multi-case validation is claimed.
