# Case run report - minimal_bestest_validation_interface_case

Model: `bestest_validation_interface_demo`

Status: `completed_bestest_validation_interface_demo`

Overall validation-interface status: `external_reference_required`

# BESTEST validation interface report - minimal_bestest_validation_interface_case

Validation case: `VAL-52017-BESTEST-PLACEHOLDER-001`
Standard reference: `ISO 52017-1:2017 Clause 7.2; external BESTEST / ANSI ASHRAE 140 case data required`
External suite: `BESTEST / ANSI ASHRAE 140`
Input file: `None`
Overall status: `external_reference_required`

| target_id | quantity | unit | calculated | reference | abs_error | rel_error | tolerance_abs | tolerance_rel | pass_fail |
|---|---|---|---:|---:|---:|---:|---:|---:|---|
| annual_sensible_heating_load | Annual sensible heating load | kWh | - | - | - | - | - | - | external_reference_required |
| annual_sensible_cooling_load | Annual sensible cooling load | kWh | - | - | - | - | - | - | external_reference_required |

## Audit note

ISO 52017-1 Clause 7.2 refers validation to external BESTEST / ANSI ASHRAE 140 material. This interface records supplied external references and comparisons; it does not invent missing reference data.

## Case comments

Placeholder interface case. Supply external BESTEST input data, reference results and tolerances to convert this from external_reference_required to pass/fail comparison.


This v0.17 interface records external BESTEST / ANSI ASHRAE 140 validation metadata, calculated values, externally supplied references, tolerances and pass/fail status. It does not invent BESTEST inputs, reference results or tolerances.
