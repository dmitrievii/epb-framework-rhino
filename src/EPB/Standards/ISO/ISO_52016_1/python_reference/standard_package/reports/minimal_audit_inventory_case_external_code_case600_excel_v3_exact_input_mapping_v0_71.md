# v0.71_case600_excel_v3_cached_output_to_external_code_exact_input_mapping

Status: `excel_v3_input_basis_extracted_external_code_exact_mapping_blocked_by_input_contract_mismatches`
Case identifier: `600`
Final Clause 7.2 validation claimed: `False`

## Source manifest
- Input workbook: `Input data files/Input_ISO_52016-1_v2.40_BESTEST600_2026-02-12.xlsx`
- Climate workbook: `Climatic data files/Demo_ISO_52010-1_Output_DRYCOLD_TMY_2019-11-19_8_planes.xlsx`
- Calculated workbook: `Demo calculated cases/DemoCalc_ISO_52016-1_v3.00_BEST600_DRYCOLD_2026-02-16.xlsm`
- Input SHA-256: `f5959c4967760b945ba92395bf839219ea88f5bcbc104eab2fc7d8c583b41dcb`
- Climate SHA-256: `e0fc0ec74d4628cc82137b0e21cc61bfd06089ab4515b85a98f1f7fce10c5ddf`

## Extracted basis
- Useful floor area: `48` m²
- Air volume: `129.6` m³
- Hourly profile rows: `8760`
- Hourly climate rows: `8760`
- Internal gains average: `4.166666666666667` W/m²
- External temperature average: `9.705696347031962` °C

## Cached Excel v3.00 target output
- Annual heating: `5384.667145430414` kWh
- Annual cooling: `8041.145969271346` kWh

## Exactness assessment
- Direct external-code rerun allowed: `False`
- Blocking mismatch count: `8`
- Reason: Code.txt input contract does not currently expose exact Excel v3.00 window g-value and layer-derived construction capacity parameters.

| Field | Excel value | External-code value | Classification |
|---|---:|---|---|
| window_g_value | 0.71 | hard-coded 0.50 in Code.txt _process_element_properties | EXTERNAL_CODE_INPUT_CONTRACT_MISMATCH |
| areal_heat_capacity:GrFl_SFH | 162635.0 | class-based kappa_m_op from heat_cap_class_op, ignores direct layer-derived kappa in Code.txt | EXTERNAL_CODE_INPUT_CONTRACT_MISMATCH |
| areal_heat_capacity:AdFl_BSTLW | 19500.0 | class-based kappa_m_op from heat_cap_class_op, ignores direct layer-derived kappa in Code.txt | EXTERNAL_CODE_INPUT_CONTRACT_MISMATCH |
| areal_heat_capacity:OP_BSTLW | 14534.279999999999 | class-based kappa_m_op from heat_cap_class_op, ignores direct layer-derived kappa in Code.txt | EXTERNAL_CODE_INPUT_CONTRACT_MISMATCH |
| areal_heat_capacity:OP_BSTLW | 14534.279999999999 | class-based kappa_m_op from heat_cap_class_op, ignores direct layer-derived kappa in Code.txt | EXTERNAL_CODE_INPUT_CONTRACT_MISMATCH |
| areal_heat_capacity:OP_BSTLW | 14534.279999999999 | class-based kappa_m_op from heat_cap_class_op, ignores direct layer-derived kappa in Code.txt | EXTERNAL_CODE_INPUT_CONTRACT_MISMATCH |
| areal_heat_capacity:OP_BSTLW | 14534.279999999999 | class-based kappa_m_op from heat_cap_class_op, ignores direct layer-derived kappa in Code.txt | EXTERNAL_CODE_INPUT_CONTRACT_MISMATCH |
| areal_heat_capacity:RF_BSTLW | 18169.944 | class-based kappa_m_op from heat_cap_class_op, ignores direct layer-derived kappa in Code.txt | EXTERNAL_CODE_INPUT_CONTRACT_MISMATCH |

## Next step
`v0.72_patch_external_code_contract_for_excel_v3_exact_parameters_then_rerun_case600`
