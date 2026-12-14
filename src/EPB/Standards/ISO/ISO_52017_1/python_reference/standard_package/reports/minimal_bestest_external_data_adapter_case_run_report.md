# Case run report - minimal_bestest_external_data_adapter_case

Model: `bestest_case_template_external_data_adapter_demo`

Status: `completed_bestest_case_template_external_data_adapter_demo`

## BESTEST external-data adapter - minimal_bestest_external_data_adapter_case

- Validation case: `VAL-52017-BESTEST-TEMPLATE-001`
- External suite: `BESTEST / ANSI ASHRAE 140`
- External reference file: `/mnt/data/phase715_work/src/EPB/Standards/ISO/ISO_52017_1/python_reference/standard_package/data/bestest_external_reference_template.json`
- Loaded reference targets: `2`
- Adapter status: `external_reference_required`
- Missing or incomplete reference targets: `annual_sensible_heating_load, annual_sensible_cooling_load`

| target_id | quantity | unit | calculated | reference | tolerance_abs | tolerance_rel | status | source |
|---|---:|---|---:|---:|---:|---:|---|---|
| annual_sensible_heating_load | Annual sensible heating load | kWh | None | None | None | None | external_reference_required | Template target; no reference value is embedded in this package. Supply an authorized external BESTEST reference value and tolerance here. Calculated value is not supplied. |
| annual_sensible_cooling_load | Annual sensible cooling load | kWh | None | None | None | None | external_reference_required | Template target; no reference value is embedded in this package. Supply an authorized external BESTEST reference value and tolerance here. Calculated value is not supplied. |

External BESTEST reference data loaded from user-supplied file. Missing or incomplete target references remain external_reference_required.

This v0.17 adapter loads a user-supplied BESTEST case template and optional external reference-result JSON/CSV file. The package includes only a fillable null-reference template and does not embed official BESTEST inputs, reference results, tolerances or acceptance criteria.
