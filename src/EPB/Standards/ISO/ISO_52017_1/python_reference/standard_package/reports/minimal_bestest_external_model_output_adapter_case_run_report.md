# Case run report - minimal_bestest_external_model_output_adapter_case

Model: `bestest_external_model_output_adapter_demo`

Status: `completed_bestest_external_model_output_adapter_demo`

## BESTEST external model-output adapter - minimal_bestest_external_model_output_adapter_case

Adapter status: `external_reference_required`

External model-output file: `/mnt/data/phase715_work/src/EPB/Standards/ISO/ISO_52017_1/python_reference/standard_package/data/bestest_external_model_output_template.json`

Loaded model-output records: `2`

Missing calculated target IDs: `annual_sensible_heating_load, annual_sensible_cooling_load`

Unused model-output keys: `none`

External calculated model outputs are mapped by target result_key, with target_id as fallback. No missing calculated values, reference values, or tolerances are invented.

## BESTEST external-data adapter - minimal_bestest_external_model_output_adapter_case

- Validation case: `VAL-52017-BESTEST-MODEL-OUTPUT-001`
- External suite: `BESTEST / ANSI ASHRAE 140`
- External reference file: `/mnt/data/phase715_work/src/EPB/Standards/ISO/ISO_52017_1/python_reference/standard_package/data/bestest_external_reference_template.json`
- Loaded reference targets: `2`
- Adapter status: `external_reference_required`
- Missing or incomplete reference targets: `annual_sensible_heating_load, annual_sensible_cooling_load`

| target_id | quantity | unit | calculated | reference | tolerance_abs | tolerance_rel | status | source |
|---|---:|---|---:|---:|---:|---:|---|---|
| annual_sensible_heating_load | Annual sensible heating load | kWh | None | None | None | None | external_reference_required | Template target; no calculated or reference value is embedded in this package. Supply an authorized external BESTEST reference value and tolerance here. Calculated value is not supplied. |
| annual_sensible_cooling_load | Annual sensible cooling load | kWh | None | None | None | None | external_reference_required | Template target; no calculated or reference value is embedded in this package. Supply an authorized external BESTEST reference value and tolerance here. Calculated value is not supplied. |

External BESTEST reference data loaded from user-supplied file. Missing or incomplete target references remain external_reference_required.

This final adapter maps a user-supplied external simulation-output JSON/CSV file into the BESTEST target template before comparison with user-supplied external reference results. The package does not run the external model, verify official BESTEST source status, or invent missing calculated values, reference results or tolerances.
