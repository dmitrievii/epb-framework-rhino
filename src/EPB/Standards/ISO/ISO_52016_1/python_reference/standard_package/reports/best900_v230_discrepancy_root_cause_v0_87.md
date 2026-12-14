# BESTEST900 v2.30 discrepancy root-cause diagnostic — v0.87

Package version: `v0.87_best900_reference_discrepancy_root_cause_solar_mass_or_reference_mapping`
Validation status: `root_cause_diagnostic_completed_no_validation_pass_claim`

## Main finding

Primary classification: `dominant_reference_energy_category_or_load_direction_mapping_issue_detected`

The v0.86 package execution remains a failed Clause 7.2 comparison. v0.87 identifies the dominant mismatch pattern but applies no correction and claims no validation pass.

## Assigned reference comparison

| Metric | Difference |
|---|---:|
| Annual heating vs assigned heating reference, kWh | -1634.773258 |
| Annual cooling vs assigned cooling reference, kWh | 3221.177703 |
| Monthly heating MAE, kWh | 332.861679 |
| Monthly cooling MAE, kWh | 268.431475 |

## Swapped-category diagnostic

| Diagnostic | Value |
|---|---:|
| Package cooling minus reference heating, kWh | -62.822297 |
| Monthly MAE: package cooling vs reference heating, kWh | 16.138051 |
| Package heating minus reference cooling, kWh | 1649.226742 |

## Candidate classification

| Candidate | Classification |
|---|---|
| reference_energy_category_or_load_direction_mapping | `dominant_cause_detected_not_auto_corrected` |
| solar_gain_magnitude_or_orientation_mapping | `not_primary_from_available_evidence_secondary_check_required` |
| heavy_mass_areal_capacity_or_node_distribution | `not_primary_from_available_evidence_secondary_check_required` |
| hidden_calculation_workbook_transformation_missing | `open_secondary_blocker` |

## Claim gates

- input_binding_claim_allowed: `True`
- package_solver_execution_claim_allowed: `True`
- root_cause_diagnostic_claim_allowed: `True`
- best900_clause72_pass_claim_allowed: `False`
- corrected_reference_mapping_claim_allowed: `False`
- final_multi_case_validation_claim_allowed: `False`
- legal_certification_claim_allowed: `False`

## Limitations

- No BESTEST900 .xlsm workbook with cached Output_t/Output_m/Output_details is available.
- v0.87 does not change the solver or apply a corrected reference mapping.
- The dominant evidence points to heating/cooling reference category or load-direction interpretation, but manual source-table review is still required before any correction is accepted.
- BESTEST900 validation pass remains blocked.
