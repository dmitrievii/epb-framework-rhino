# BESTEST900 v2.30 input-workbook to 9504-hour solver-input binding — v0.85_best900_v230_input_workbook_to_9504_hour_solver_input_binding

Case: `BESTEST900`
Status: `passed_input_to_9504_hour_solver_input_binding_no_numeric_validation_claim`

## Source policy

ISO 52016-1 remains the hourly zone solver. Other validated standards packages are treated as preprocessors. Code.txt is not used for validation.

## Extracted binding

- Profile rows: 9504
- Climate rows: 9504
- Initialization hours: 744
- Annual output hours: 8760
- Useful floor area: 48.0 m²
- Air volume: 129.6 m³
- Active elements: 7
- Required solar orientation keys: EV, HOR, NV, SV, WV

## Claim gates

- `input_binding_claim_allowed`: `True`
- `solver_execution_claim_allowed`: `False`
- `cached_workbook_equivalence_claim_allowed`: `False`
- `clause72_pass_fail_claim_allowed`: `False`
- `final_multi_case_validation_claim_allowed`: `False`
- `legal_certification_claim_allowed`: `False`

## Interpretation

The input binding is complete enough for the next package-side BESTEST900 solver execution against digitized Clause 7.2 reference targets. It is not a numerical validation result and it is not cached-workbook equivalence because no BESTEST900 .xlsm workbook is available.
