# Extraction notes - ISO 52017-1

Package version: `v1.0_final_audit_validated`

The audit inventory was extracted from the uploaded ÖNORM EN ISO 52017-1:2018-02 file, identical to ISO 52017-1:2017.

Copyright handling:

- No large standard text is reproduced.
- The inventory uses short descriptions, equation numbers, clause numbers, table identifiers and implementation metadata.
- The source PDF is not redistributed inside the package.

## v0.1_audit_inventory

Created equation, table/reference, clause-register and implementation-map inventories. Validation was classified as `external_reference_required` because ISO 52017-1 points to BESTEST / ANSI/ASHRAE 140 rather than providing internal worked numerical examples.

## v0.2_core_equations

Formulae (1)-(34) were implemented as equation kernels, residual assemblers or generic solvers. Differential and balance equations are represented as residuals or system helpers rather than a hidden full time-stepping solver.

## v0.3_tables_and_reference_data

The extracted table/reference rows were converted to concise structured metadata. Symbols and subscripts are normalized to ASCII-friendly tokens where necessary. This is a package-level convention for programmatic lookup and not a replacement for the original notation.

## v0.4_calculation_procedure_scaffold

Added a non-monolithic procedure scaffold for hourly/subhourly interval checks, initialization-period classification and boundary-condition status classification.

## v0.5_global_balance_assembly

Formula (10) is supported by an explicit global-balance assembly layer. The package can assemble a dense Pi matrix and Gamma vector from sparse row terms, solve the system, and report residuals and labelled temperatures.

## v0.6_coefficient_builder_surface_air_terms

Added a coefficient-builder layer that converts explicit internal-surface and internal-air terms into Formula (10) rows. The builder handles Formula (13) convective surface-air coupling in Formula (4) surface rows and Formula (3) air rows.

## v0.7_transient_conduction_operator_builder

Added a one-dimensional transient conduction operator builder for Formulae (11) and (12). The builder uses a documented backward-Euler finite-volume numerical choice to condense construction-layer conduction into an internal-surface Formula (4) coefficient and known heat-flux term.

## v0.8_external_surface_boundary_terms

Added an external-surface boundary builder for Formula (9). The builder derives boundary terms from external convection, Formula (19) short-wave solar absorption, and Formulae (26)-(28) long-wave sky exchange. It solves the external surface temperature inside the conduction operator instead of requiring a prescribed outer-boundary temperature.

## v0.13_hourly_time_series_driver

Added an internal long-wave radiosity builder for Formulae (29)-(30). The builder solves radiosities at explicit reference surface temperatures, derives a tangent-linear surface-to-surface coefficient matrix, and inserts those coefficients into Formula (4) surface rows and Formula (10). View-factor generation, nonlinear radiosity iteration, solar projection, shading geometry, sky-temperature selection, exterior convective coefficient models, HVAC control, ISO 13370 ground coupling, multi-zone coupling and BESTEST validation remain outside this package version.

## v0.14_time_series_aggregation_and_reports

Added explicit constant-time-step post-processing for sensible load time series. W-to-kWh conversion, heating/cooling split, peak loads and initialization exclusion are reported in machine-readable and Markdown reports.

## v0.15_latent_moisture_time_series_driver

Added Formulae (33)-(34) latent/moisture time-series handling. The driver supports moisture-content setpoint mode and prescribed moisture-load mode, reports Formula (34) residuals, Formula (33) ventilation latent heat flow, kg/s moisture loads, W latent loads, kg mass aggregation and kWh latent-energy aggregation. Moisture absorption/desorption remains explicit input or external-reference-required.

## v0.16_bestest_validation_interface

Added an external-reference validation interface for ISO 52017-1 Clause 7.2. The standard refers validation to BESTEST / ANSI ASHRAE 140 rather than providing internal worked numerical examples. The interface can record external BESTEST case identifiers, external input-file references, calculated values, externally supplied reference values, externally supplied tolerances, absolute/relative errors and pass/fail/external-reference-required status. Missing BESTEST reference data remain explicitly classified as `external_reference_required`.

## v1.0_final_audit_validated

Added a structured BESTEST / ANSI ASHRAE 140 case-template interface and JSON/CSV external-reference adapter. The package includes only a fillable null-reference template in `data/bestest_external_reference_template.json`; it does not embed or invent BESTEST input data, reference results, tolerances or acceptance criteria.

## v1.0 external model-output adapter

Added a user-supplied calculated-output adapter for Clause 7.2 validation workflows. This is a package workflow component, not a new ISO 52017-1 equation. It maps external JSON/CSV result files to the existing BESTEST target template before external reference comparison. No BESTEST case text, official reference values, tolerances, or calculated outputs are embedded or invented.
