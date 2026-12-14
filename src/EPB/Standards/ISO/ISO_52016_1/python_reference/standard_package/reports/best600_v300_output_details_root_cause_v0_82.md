# BESTEST600 v3.00 Output_details root-cause diagnostic — v0.82

Package version: `v0.82_best600_v300_output_details_discrepancy_root_cause_layer_capacity_and_node_mapping`

## Source

- Workbook: `DemoCalc_ISO_52016-1_v3.00_BEST600_DRYCOLD_2026-02-16.xlsm`
- Excel VBA executed in package environment: `False`
- Code.txt used for validation: `False`

## Root cause

- Primary root cause: Output_details selected-period timestep index was interpreted as full 9504-hour index instead of annual-period index.
- Corrective action: Apply 744 h initialization offset to Output_details column B timesteps before extracting package state vectors.
- Corrected formula: `zero_based_9504_index = initialization_offset_hours + (Output_details_timestep_1_based - 1)`

## Candidate checks

- Node mapping: Node order E:AK is correct for the package state vector after time-index correction.
- Layer capacity: Layer-capacity distribution is not the primary cause of v0.81 discrepancy.
- Reversed-within-element node order was tested and rejected because it made the error larger.

## Corrected Output_details comparison

- Status: `cached_workbook_Output_details_node_temperature_equivalence_passed_after_744h_initialization_offset_correction`
- Hours compared: 48
- Nodes per hour: 33
- Values compared: 1584
- Max absolute node-temperature difference: 4.27205399944e-08 K
- Mean absolute node-temperature difference: 4.71360401577e-09 K
- Passed: `True` at 1e-06 K tolerance

## Claim gates

- v081_discrepancy_root_cause_identified: `True`
- corrected_selected_node_comparison_passed: `True`
- layer_capacity_primary_cause: `False`
- node_mapping_primary_cause: `False`
- time_index_offset_primary_cause: `True`
- excel_vba_executed: `False`
- legal_certification_claimed: `False`
- final_multi_case_clause_7_2_validation_claimed: `False`

## Limitations

- Single BESTEST600 v3.00 workbook only.
- Excel VBA was not re-executed in the package environment.
- Corrected comparison uses cached Output_details values as reference.
- Final multi-case Clause 7.2 validation remains pending.
