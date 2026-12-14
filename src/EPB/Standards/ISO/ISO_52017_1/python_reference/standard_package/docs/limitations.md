# Limitations

Package version: `v1.0_final_audit_validated`

- No full ISO 52016-1 application-standard solver is implemented in this package.
- A BESTEST / ANSI/ASHRAE 140 comparison interface is implemented, but the package does not include or generate external BESTEST input data, reference results, tolerances or certification criteria; missing validation data remain `external_reference_required`.
- The latent-moisture driver does not calculate relative humidity, vapour pressure, saturation limits or condensation risk.
- Hygroscopic buffering is not modelled; absorption/desorption must be explicit input or external-reference-required.
- Airflow rates, internal gains, moisture production schedules and HVAC system behaviour are not generated.
- No thermostat deadband, hysteresis, part-load equipment model, system sizing, heat recovery or distribution loss model is included.
- Solar geometry, shading, sky temperature, view-factor generation and nonlinear radiosity iteration are outside the current package scope.
- ISO 13370 ground coupling and multi-zone thermal/moisture coupling are not implemented.
- Aggregation is constant-time-step only and does not yet group by month, season, calendar or occupancy category.
- The package is not legal certification and does not claim full compliance with ISO 52017-1.

## v1.0 validation-interface limitations

The BESTEST interface is a comparison and traceability layer only. It does not generate BESTEST geometry, weather files, schedules, reference results, acceptance ranges, or ANSI/ASHRAE 140 certification statements. Missing external data remain explicitly classified as `external_reference_required`.

## v1.0 adapter limitations

- The package does not include official BESTEST geometry, weather data, schedules, reference results, tolerances or acceptance criteria.
- The external data adapter loads user-supplied JSON/CSV files and does not verify that they are official ANSI ASHRAE 140 sources.
- Units are checked as metadata only; no unit conversion is performed.

## v1.0 external model-output adapter limitations

- The adapter does not run or verify an external simulation model.
- It does not verify that a user-supplied result file comes from an official ANSI/ASHRAE 140 workflow.
- It performs no unit conversion; unit labels must match the target template.
- Missing calculated values, reference values, or tolerances remain `external_reference_required`.
