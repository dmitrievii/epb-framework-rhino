# ISO 52016-1 traceable audit package — v0.91_preprocessor_contract_schema_hardening_and_public_api_stabilization

This package implements a traceable, auditable ISO 52016-1 solver component. The architectural role is now frozen:

```text
ISO 52016-1 = hourly zone solver
Other validated standards packages = preprocessors
```

The package is **not** legal certification and does **not** claim final whole-standard or multi-case Clause 7.2 validation.

## Run

```bash
python main.py
python run_case.py examples/minimal_case_example.json
python -m pytest -q
```

## v0.90 audit conclusion

The audit inventory has zero unresolved equation/table rows. The correct claim is not that every method is integrated internally; the correct claim is:

> All currently inventoried ISO 52016-1 equations, tables, and procedures are classified. The package implements the ISO 52016-1 hourly-zone solver route and monthly helper route, while five rows are intentionally classified as external-reference-required because they depend on external standards, product-property routes, or specialized procedures. These are to be connected through validated preprocessors or explicit input contracts.

## Validation state frozen from v0.89

| Case | Hourly Output_t | Output_details | Monthly method | Claim |
|---|---:|---:|---:|---|
| BEST600 v3.00 | Passed | Passed after 744 h offset correction | Passed | Cached xlsm equivalence only |
| BEST940 v2.93 | Passed | Passed | Passed | Cached xlsm equivalence only |
| BEST900 v2.30 | Failed/unresolved against Clause 7.2 | Not available | Not available | No pass claim |
| BEST640 | Pending | Pending | Pending | No pass claim |

## Main reports

```text
reports/final_audit_report.md
reports/full_standard_audit_and_preprocessor_integration_roadmap_v0_90.md
reports/validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89.md
docs/preprocessor_integration_roadmap.md
```

## Preprocessor integration targets

The roadmap identifies insertion points for:

```text
ISO 52010-1  -> hourly climate and solar
ISO 6946     -> opaque element U/R values
ISO 13786    -> dynamic thermal properties and heat capacity distribution
ISO 13370    -> ground boundary
ISO 10077    -> window/frame thermal properties
ISO 52022    -> glazing/shading solar-optical properties
ISO 52016-3  -> adaptive transparent element control states
EN 16798-1   -> use profiles, gains, ventilation, setpoints
ISO 13789    -> aggregate heat-transfer coefficients where needed
```

## v0.91 public API and schema hardening

Added strict preprocessor contract schemas and stable public API dataclasses for modular integration.

```text
schemas/hourly_climate_and_solar.schema.json
schemas/use_profile.schema.json
schemas/element_thermal_properties.schema.json
schemas/ground_boundary.schema.json
schemas/transparent_element_properties.schema.json
schemas/adaptive_state.schema.json
schemas/solver_settings.schema.json
schemas/solver_result.schema.json
examples/preprocessor_contract_example.json
standard_core/preprocessor_contracts.py
```

## Recommended next step

```text
v0.93_strict_ground_element_node_mapper_and_ground_contract_extension
```

## v0.92 — preprocessor contract examples and orchestrator stub

v0.92 adds explicit preprocessor contract examples and a dependency-free orchestrator stub for the modular ISO 52016-1 hourly zone solver architecture.

Added files:

```text
standard_core/preprocessor_orchestrator_stub.py
examples/preprocessor_contract_orchestrator_minimal_2h.json
examples/preprocessor_contract_orchestrator_bestest_9504_manifest.json
examples/preprocessor_contract_orchestration_chain.json
docs/preprocessor_orchestrator_stub.md
reports/preprocessor_orchestrator_stub_v0_92.*
```

Claim boundary: the orchestrator stub assembles and checks `SolverInputContract` bundles but does not execute the numerical thermal solver and does not claim runtime integration with external packages.


## v0.93 — strict ground element node mapper

v0.93 removes the simplified equivalent-boundary ground route from the public `GroundBoundaryContract` schema. Ground elements must now use `ground_model = strict_iso52016_ground_nodes` and carry the ISO 13370 preprocessed fields required for ISO 52016-1 Eq. 48, Eq. 49, and Eq. 50:

```text
effective_thermal_resistance_m2k_w
ground_layer_thermal_resistance_m2k_w
virtual_ground_layer_thermal_resistance_m2k_w
areal_heat_capacity_j_m2k
ground_areal_heat_capacity_j_m2k
mass_distribution_class
virtual_ground_temperature_c
```

New files:

```text
standard_core/strict_ground_element_node_mapper.py
tests/test_strict_ground_element_node_mapper.py
data/strict_ground_element_node_mapper_v093.json
reports/strict_ground_element_node_mapper_v0_93.*
docs/strict_ground_element_node_mapper.md
```

The package still does not calculate ISO 13370 internally. ISO 13370 remains a preprocessor; ISO 52016-1 maps its outputs through the strict ground-node formulation.


## v0.94 monthly raw-input chain gap audit

`v0.94_monthly_raw_input_chain_gap_audit_and_contract_plan` classifies the monthly method route as a preprocessed-input helper chain. Core monthly equations and cached `.xlsm` monthly-method equivalence for BEST600/BEST940 remain passed, but full raw workbook/preprocessor input to `Output_m` validation is blocked until monthly contracts, a monthly orchestrator, a monthly solver facade, intermittency branch selection, and raw `.xlsm` extraction are implemented.

Key files:

```text
standard_core/monthly_raw_input_chain_gap_audit.py
tests/test_monthly_raw_input_chain_gap_audit.py
data/monthly_raw_input_chain_gap_audit_v094.json
reports/monthly_raw_input_chain_gap_audit_v0_94.*
docs/monthly_raw_input_chain_gap_audit.md
```

## v0.95 monthly preprocessor contracts and facade stub

v0.95 adds explicit monthly-method preprocessor contracts and a facade stub for the ISO 52016-1 Clause 6.6 monthly route. This does not yet execute the raw monthly numerical chain. It stabilizes the interface that future preprocessors must use before the monthly input builder and annual monthly loop can be called from raw contract bundles.

New files:

```text
standard_core/monthly_preprocessor_contracts.py
standard_core/monthly_solver_facade_stub.py
schemas/monthly_*.schema.json
examples/monthly_preprocessor_contract_example_v095.json
reports/monthly_preprocessor_contract_schema_hardening_v0_95.*
reports/monthly_solver_facade_stub_v0_95.*
docs/monthly_preprocessor_contract_schemas_and_facade_stub.md
```

Active claim gate: monthly contract schemas and facade stub are available; raw workbook monthly input to `Output_m` validation remains blocked until v0.96+ binding and intermittency branch selection are implemented.


## v0.96 monthly preprocessor orchestrator

v0.96 adds `standard_core/monthly_preprocessor_orchestrator.py`. It binds the v0.95 `MonthlySolverInputContract` to the existing Clause 6.6 monthly helper chain and executes a twelve-month annual-loop smoke case from preprocessed monthly contract values.

This is still not raw workbook validation. The route does not extract `Method_input`, `Input_c`, `Input_z`, `Input_p`, or `ClimDat_m` from `.xlsm` workbooks, and long-unoccupied-period branches remain blocked until explicitly implemented.
