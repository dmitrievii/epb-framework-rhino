# ISO 52016-3 traceable audit package — v1.0 final audit validated

Implemented and tested the selected equations, tables, procedures and audit infrastructure from ISO 52016-3, with traceability and validation status documented in the audit report.

Only the final audit states that all extracted inventory rows are either implemented or explicitly classified. This is not legal certification and does not claim full compliance with the standard.

## Run

```bash
python main.py
python run_case.py examples/minimal_case_example.json
python -m pytest -q
```

## Implemented scope

- Audit inventory and implementation map for ISO 52016-3 clauses, equations/procedures, and tables.
- Formulae (1) to (4): environmentally activated property interpolation, irradiance-to-illuminance conversion, glare probability, and internal desk illuminance.
- Control tables and mode derivation helpers: Tables 21 to 33 where applicable.
- Annex C reference-control scenario lookup data: Table C.1 and Tables C.2 to C.5.
- Table 34 default actively ventilated cavity mode-rule lookup.
- Tables 7 to 17 metadata/schema support and Table 18 shading-state dimension metadata.
- Clause 6.2 hourly timestamp validation and aggregation support.
- Clause 6.4.2 simplified-versus-detailed adaptive-envelope model classification.
- Clause 6.4.3.3 ventilated-cavity state setup.
- Clause 6.5.2 detailed-model convergence check with the `<= 0.03` criterion.
- Clause 6.10 performance-indicator post-processing.
- Final audit, schema validation, structured public API docstring audit, and runnable examples.

## Main runner modes

The example file selects `detailed_model_convergence_check_demo`. Other supported modes remain available through `calculation_mode` in `examples/minimal_case_example.json`:

- `core_equations_demo`
- `control_tables_demo`
- `annex_c_lookup_demo`
- `reference_control_state_demo`
- `time_history_control_demo`
- `ventilated_cavity_table34_demo`
- `performance_indicator_demo`
- `input_tables_7_to_17_demo`
- `state_dimension_table18_demo`
- `day_rad_glare_daylight_mode_derivation_demo`
- `time_aggregation_and_model_classification_demo`
- `ventilated_cavity_state_setup_demo`
- `detailed_model_convergence_check_demo`

## Not implemented inside this package

- Full ISO 52016-1 hourly thermal-zone calculation.
- ISO 15099 / ISO 52022-3 detailed thermo-optical and airflow solvers.
- ISO/TR 52016-4 worked-example validation cases.
- Automatic sun-path or tilted-plane solar irradiance calculation.

These items remain explicit external interfaces or external-reference requirements.
