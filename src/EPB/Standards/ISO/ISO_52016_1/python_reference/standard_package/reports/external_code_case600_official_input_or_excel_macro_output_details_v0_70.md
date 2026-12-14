# v0.70_external_code_case600_official_input_extraction_or_excel_macro_case600_output_details

Status: `case600_official_input_identified_excel_output_details_cached_values_extracted_no_final_validation_claim`
Case identifier: `600`
Final Clause 7.2 validation claimed: `False`

## Source manifest
- Archive: `Demo_XLS_on_ISO_52016-1_v3.00_2026-02-16.zip`
- Workbook member: `Demo calculated cases/DemoCalc_ISO_52016-1_v3.00_BEST600_DRYCOLD_2026-02-16.xlsm`
- Input file: `Input_ISO_52016-1_v2.40_BESTEST600_2026-02-12.xlsx`
- Climate file: `Demo_ISO_52010-1_Output_DRYCOLD_TMY_2019-11-19_8_planes.xlsx`
- Climate ID: `DRYCOLD`
- Macro execution status: `not_executed_in_package_environment_cached_values_extracted_from_precalculated_xlsm`

## Cached Output_details metrics
- Annual heating: `5384.667145430414` kWh
- Annual cooling: `8041.145969271346` kWh
- Peak heating: `4303.91652415609` kW at `{'month': 'Jan', 'day': 4, 'hour': 2}`
- Peak cooling: `6743.040730614226` kW at `{'month': 'Oct', 'day': 16, 'hour': 13}`

## Clause 7.2 reference screening
| Metric | Excel cached | ISO 2017 reference | Difference | Relative % | Classification |
|---|---:|---:|---:|---:|---|
| annual_heating_need_kwh | 5384.667 | 5133.000 | 251.667 | 4.903 | EXCEL_REFERENCE_VERSION_OR_INPUT_BASIS_DIFFERENCE |
| annual_cooling_need_kwh | 8041.146 | 7503.000 | 538.146 | 7.172 | EXCEL_REFERENCE_VERSION_OR_INPUT_BASIS_DIFFERENCE |

## Release blockers
- execute or reproduce the Excel macro calculation in an Excel-enabled environment, or prove cached workbook values are current after input import
- map Input_ISO_52016-1_v2.40_BESTEST600 and DRYCOLD climatic data into the neutral case schema without lossy direct/diffuse solar collapse
- rerun external Code.txt with the exact workbook input basis
- decide whether validation target is ISO 52016-1:2017 Tables 28-34 or EPB Center v3.00 corrected workbook outputs
- extend the same pipeline to cases 640, 900, 940, 600FF, and 900FF
