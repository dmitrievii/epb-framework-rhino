# ISO 52017-1 audit package

Package version: `v1.0_final_audit_validated`

Implemented and tested the selected equations, tables, procedures, schemas, runners, and external-validation interfaces from ISO 52017-1 / ÖNORM EN ISO 52017-1:2018-02, with traceability and validation status documented in the audit report.

This package is not legal certification and does not claim full compliance with the standard.

## Run

```bash
python main.py
python run_case.py examples/minimal_case_example.json
python -m pytest -q
```

Supplementary examples:

```bash
python run_case.py examples/bestest_case_template_external_data_adapter_example.json
python run_case.py examples/bestest_validation_interface_example.json
python run_case.py examples/hourly_load_control_aggregation_report_example.json
python run_case.py examples/hourly_load_control_time_series_driver_example.json
python run_case.py examples/latent_moisture_time_series_driver_example.json
python run_case.py examples/surface_air_load_control_setpoint_solver_example.json
python run_case.py examples/surface_air_derived_air_balance_terms_builder_example.json
python run_case.py examples/surface_air_internal_shortwave_distribution_builder_example.json
python run_case.py examples/surface_air_internal_longwave_radiosity_builder_example.json
python run_case.py examples/surface_air_external_boundary_builder_example.json
python run_case.py examples/surface_air_transient_conduction_builder_example.json
python run_case.py examples/surface_air_coefficient_builder_example.json
python run_case.py examples/calculation_procedure_scaffold_example.json
python run_case.py examples/global_balance_assembly_example.json
```

## Implemented scope

- Formulae (1)-(34) as traceable equation kernels, residual functions, or generic solvers.
- Table/reference metadata as structured JSON and lookup functions.
- Clause 6.4.7/6.4.8 calculation-procedure scaffold.
- Clause 6.4.4 Formula (10) global balance assembly.
- Surface-air coefficient builders for Formulae (3), (4), (10), and (13).
- One-dimensional backward-Euler transient-conduction operator builder for Formulae (11)-(12).
- External-surface boundary-term builder for Formulae (9), (13), (19), and (26)-(28).
- Internal long-wave radiosity tangent-linear builder for Formulae (29)-(30).
- Internal short-wave distribution builder for Formulae (21)-(25).
- Derived air-balance term builder for Formula (3) from ventilation, thermal bridges, internal gains, solar-to-air flow and explicit prescribed-load splits.
- Sensible load-control setpoint solver for explicit air or operative-temperature setpoints.
- Hourly/subhourly sensible-load time-series driver and W-to-kWh aggregation/reporting.
- Latent/moisture Formulae (33)-(34) time-series driver and kg/kWh aggregation.
- BESTEST / ANSI ASHRAE 140 external-reference validation interface.
- External reference-result and external calculated-output JSON/CSV adapters.

## Scope boundary

The package provides a generic calculation core and audited interfaces. It does not generate BESTEST inputs, official reference values, acceptance ranges, geometry, weather data, schedules, ISO 13370 ground coupling, multi-zone coupling, national choices, or certification statements.

## Validation status

ISO 52017-1 does not provide internal worked validation examples for the generic method. Clause 7.2 points validation to BESTEST / ANSI ASHRAE 140. The package therefore classifies BESTEST validation as `external_reference_required` until authorized external case inputs, model outputs, reference values, and tolerances are supplied.
