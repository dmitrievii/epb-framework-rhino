# Model capabilities and input requirements

Package version: `v1.0_final_audit_validated`

## 1. What models are available?

### Core equation kernels
Traceable public functions implement ISO 52017-1 Formulae (1)-(34) as algebraic kernels, residual equations, linear-system helpers and reference-data accessors.

### Formula (10) global-balance assembly
`standard_core.global_balance` assembles and solves a labelled Formula (10) temperature system from explicit coefficient rows. This is useful when another preprocessor has already converted Formulae (3), (4), (7), (8) or (9) into matrix terms.

### Surface, conduction, radiation and air-term builders
The package includes separate builders for surface-air Formula (10) rows, one-dimensional transient conduction, external-surface boundary terms, tangent-linear internal long-wave radiosity, internal short-wave distribution, and derived Formula (3) air-balance terms.

### Sensible load-control and time-series post-processing
`standard_core.load_control`, `standard_core.hourly_driver`, and `standard_core.time_series_aggregation` provide a transparent linear response-factor sensible load solver, hourly/subhourly sequencing with explicit previous-state air-capacity handling, and W-to-kWh sensible-load aggregation.

### Latent moisture time-series driver
`standard_core.latent_moisture_driver` handles ISO 52017-1 Formulae (33)-(34) over a constant hourly/subhourly sequence. It can solve the humidification/dehumidification moisture load required to hold an internal moisture-content setpoint, or solve current internal moisture content from a prescribed moisture load. It reports Formula (33) ventilation latent heat flow, Formula (34) residuals, kg/s moisture loads, latent W loads, kg mass totals, and kWh latent-energy equivalents.


### BESTEST validation interface
`standard_core.bestest_validation_interface` records external BESTEST / ANSI ASHRAE 140 validation metadata and compares calculated values to externally supplied reference values and tolerances. Missing reference inputs, reference results or tolerances remain explicitly classified as `external_reference_required`.

### Calculation-procedure scaffold
`standard_core.calculation_procedure` classifies hourly/subhourly time steps, initialization-period handling and boundary-condition status according to the generic calculation-procedure clauses. It is not a complete ISO 52016-1 application solver.

## 2. What results can each model deliver?

| Model | Main output | Status |
|---|---:|---|
| Core equation kernels | Formula-level values and residuals | implemented |
| Global-balance assembly | labelled unknown temperatures, residuals, assembled matrix | implemented |
| Surface/conduction/radiation/air builders | generated Formula (10) rows and optional solution | implemented |
| Sensible load-control solver | applied sensible load, solved temperatures, residuals | implemented |
| Hourly sensible driver and aggregation | time-step sensible loads, W-to-kWh heating/cooling energy, peak loads | implemented |
| Latent moisture driver and aggregation | moisture contents, humidification/dehumidification kg/s, latent W, kg and kWh totals | implemented |
| Calculation-procedure scaffold | initialization/boundary status and per-step selected kernel results | implemented scaffold |
| BESTEST validation interface | target-level calculated/reference/tolerance comparison or external-reference-required classification | external_reference_required until external reference data are supplied |

## 3. What input data are required?

Minimum runner input is defined by `schemas/minimal_case.schema.json`. For the v1.0 minimal BESTEST validation-interface case, the required input groups are:

- `validation_cases[]`: one or more external validation case records;
- `validation_case_id`, `standard_reference`, `external_suite`, and `input_file`;
- `targets[]`: one or more target quantities;
- per target: `target_id`, `quantity_name`, `unit`, `calculated_value`, `reference_value`, `tolerance_abs`, `tolerance_rel`, `source_reference`, and `comments`.

If `calculated_value`, `reference_value`, or tolerance data are unavailable, the target remains explicitly classified as `external_reference_required`. The retained supplementary example `examples/latent_moisture_time_series_driver_example.json` documents the v0.15 latent/moisture input structure.

## 4. What is not yet implemented?

- Full geometry-to-surface generation.
- Solar projection, solar position, obstruction and shading geometry.
- Distribution-factor derivation for internal short-wave radiation.
- Sky-temperature and convective-coefficient model selection.
- Nonlinear long-wave radiosity iteration for internal surfaces.
- HVAC equipment behavior, thermostat deadbands and automatic convective/radiative split selection.
- Relative humidity, vapour pressure and saturation-limit conversion for the latent/moisture model.
- Hygroscopic material buffering; absorption/desorption remains explicit input or external-reference-required.
- Airflow-rate derivation from pressure, infiltration or ventilation system models.
- Internal-gain and moisture-production schedule generation.
- ISO 13370 ground coupling inside this package.
- Multi-zone simultaneous thermal or moisture coupling.
- BESTEST / ANSI/ASHRAE 140 validation runner.
- Monthly, seasonal or calendar-grouped aggregation.

## 5. What validation examples are available?

ISO 52017-1 does not provide internal worked validation cases. Clause 7.2 points to BESTEST / ANSI/ASHRAE 140 and application-standard validation. Therefore this package contains runnable consistency examples and classifies full external validation as `external_reference_required`.

## v1.0 BESTEST validation interface

`standard_core.bestest_validation_interface` provides an external-reference validation interface for Clause 7.2. It accepts explicit validation-case metadata, target quantities, calculated values, external reference values and external tolerances. If the reference values or tolerances are missing, the result remains `external_reference_required`. This is intentional: ISO 52017-1 does not contain internal worked validation examples and points to BESTEST / ANSI ASHRAE 140 material.

Required input groups for `bestest_validation_interface_demo` are:

- `validation_cases[]`
- `validation_case_id`, `standard_reference`, `external_suite`, `input_file`
- `targets[]` with `target_id`, `quantity_name`, `unit`, `calculated_value`, `reference_value`, `tolerance_abs`, `tolerance_rel`, `source_reference`, and `comments`

## v1.0 BESTEST case template and external-data adapter

Available model: `bestest_case_template_external_data_adapter_demo`.

Required input groups:
- `case_template`: validation-case metadata and target templates keyed by `target_id`.
- `calculated_values_by_target`: calculated values keyed by `target_id`; null values are allowed and keep targets external-reference-required.
- `external_reference_file`: optional JSON/CSV file path with `target_id`, `reference_value`, `tolerance_abs`, `tolerance_rel`, `source_reference`, and `comments` fields.

The included `data/bestest_external_reference_template.json` is a fillable null-reference template only. It is not an official BESTEST dataset.

## v1.0 external model-output adapter

Available model: `bestest_external_model_output_adapter_demo`.

Required inputs:
- `case_template` with BESTEST target identifiers, units and optional `result_key` values.
- `external_model_output_file`, a user-supplied JSON/CSV file with `result_key` or `target_id`, `calculated_value` or `value`, optional `unit`, `source_reference`, and `comments`.
- `external_reference_file`, a user-supplied JSON/CSV file with reference values and tolerances.

Outputs:
- mapped calculated values by BESTEST target;
- missing calculated-output target identifiers;
- unused model-output keys;
- downstream validation pass/fail/external-reference-required status.

No official BESTEST inputs, calculated results, reference results, tolerances, or acceptance criteria are embedded in this package.
