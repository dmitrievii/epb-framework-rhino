# Limitations — ISO 52016-1 package

Package version: `v0.27_hourly_building_element_balance_clause_6_5_6_3`

- This is not a full ISO 52016-1 implementation.
- This is not legal certification.
- The package implements selected equations, table data, and helper procedures only.
- v0.19 adds a twelve-month annual loop over explicit monthly precheck cases; it does not infer missing EPB inputs.
- No full Clause 6.5 hourly thermal balance is implemented.
- No full automatic Clause 6.6 monthly solver from raw weather/schedule/product data is implemented.
- External EPB modules remain outside the implemented scope unless explicitly added later.
- National choices and Annex B defaults are not applied silently.
- Clause 7.2 verification cases are not runnable yet.


## v0.20 raw-zone input-builder limitations

- The raw-zone input builder is an orchestration layer, not an additional ISO 52016-1 equation.
- It does not calculate weather, schedules, U-values, ground heat transfer, solar position/irradiation, external shading factors, dynamic window states, or coupled-zone iteration.
- It only normalizes explicit raw monthly inputs into already implemented helper functions.


## v0.21 Annex E limitations

Annex F shading calculations, Annex G dynamic transparent element operation, ISO 15099 optical-property calculations, ISO 52022-3 solar-protection-device calculations, and Annex E.3.5 special-element procedures are not implemented. Special elements remain classified as `external_reference_required`; no normative procedure was invented.


## v0.23 Annex F limitations

Method 2 direct-and-diffuse shading is not implemented. Monthly empirical simple-overhang and simple-fin correlations F.7/F.8/F.9 are implemented in v0.43 with explicit coefficients and no silent defaults. EPB M1-13 solar/weather preprocessing remains external.

## v0.23 Annex G limitations

- Annex G is implemented as selected monthly helper equations only.
- No hourly state generator, predictive controller, hysteresis, time delay, minimum-duration logic, or BACS control model is implemented.
- Table B.44 default fractions are not reproduced as a full copyrighted table and are not applied silently.
- Product-property derivation remains external-reference-required.


## v0.25_hourly_load_control_clause_6_5_5_start

The v0.24 hourly method scaffold does not assemble the ISO 52016-1 Clause 6.5.5 matrix equations, calculate node temperatures, generate hourly loads, generate schedules, preprocess climate files, or reproduce Clause 7.2 verification cases.

## v0.25 additional limitation

The new hourly load-control functions do not solve the Clause 6.5.6 matrix. They require the free-floating and upper-trial operative temperatures as explicit upstream inputs. Therefore the implementation is a control-logic/helper layer, not a complete hourly thermal-balance model.


## v0.27 hourly zone energy-balance limitations

The package now assembles the Clause 6.5.6.2 zone air-node row and can solve an explicitly supplied square matrix. It still does not assemble Clause 6.5.6.3 building-element node rows, does not generate a full hourly matrix automatically, does not calculate free-floating or upper-trial temperatures, and does not reproduce Clause 7.2 verification cases.

## v0.27 limitation note

The Clause 6.5.6.3 implementation returns local building-element row coefficients. It does not yet create the full global hourly matrix, decide external boundary-condition routes, or derive node properties from Clause 6.5.7.

## v0.28 limitations

- Tables 13-19 are implemented as metadata only, not as automatic input-value generators.
- The module does not infer schedules, weather data, material properties, construction U-values, solar optical properties, ventilation-system data, or dynamic-control decisions.
- Full Clause 6.5 hourly calculation and Clause 7.2 verification reproduction remain unresolved.

## v0.29 limitations

Clause 6.5.7 is implemented as isolated node-property helpers only. The package still does not calculate ISO 13789 surface coefficients, U-values, ground coefficients, or construction classes from layer definitions. Full Equation (37) matrix assembly and hourly simulation remain unresolved.


## v0.31 — Clause 6.5.8 hourly thermal-transmission properties

Implemented selected Clause 6.5.8 helper equations in `standard_core/hourly_thermal_transmission.py` with tests in `tests/test_hourly_thermal_transmission.py`. The module converts explicit U-values to construction resistance, corrects resistance for Method 2 internal adjacent unconditioned zones, combines surface coefficients, and calculates linear thermal-bridge heat-transfer coefficients. ISO 13789, ISO 13370, and product-property routes remain external/explicit inputs; no national choices or Annex B defaults are applied silently.

## v0.31 limitation note

Clause 6.5.9 is implemented as isolated helper equations only. The package does not yet perform full hourly matrix assembly or solve the complete hourly thermal balance. The previous operative temperature, b_ztu,m, H_ztu,tot,m, and Annex E.3 gains must be supplied explicitly or by other audited helper routes.


## v0.33 Clause 6.5.10 hourly ventilation update

- Implemented Eq. (61) and Eq. (62) as isolated hourly ventilation heat-transfer coefficient helpers.
- Added supply-temperature branch selection for exterior air, external-type adjacent unconditioned-zone air, and explicit system-specific supply air.
- Added explicit dependency marker for supply-air moisture content; moisture balance is not implemented in this version and remains linked to Clause 6.5.14 / EPB M5-M7 routes.


- v0.34 does not derive hourly internal heat-gain source terms from schedules or external EPB modules; all Clause 6.5.12 source terms are explicit inputs.
- v0.34 does not classify adjacent thermally unconditioned zones for Equation (65); b, F, and unconditioned-zone direct gains must be supplied explicitly.

## v0.35 hourly solar gains Clause 6.5.13

Added `standard_core/hourly_solar_gains.py` and `tests/test_hourly_solar_gains.py` for Equations (67)-(70), plus Annex A.18/A.19 and B.18/B.19 metadata in `data/clause6513_hourly_solar_gains.json`. This is a helper/precheck layer only; transparent-element g-values, tilted-plane irradiance, and shading factors remain explicit upstream inputs.


## v0.38 Clause 6.5.14 limitations

- Full multi-hour moisture-state simulation loop integration is not implemented in this step.
- No full hourly moisture-state simulation loop is assembled.
- No material moisture-buffering model is implemented beyond explicit `G_abs` input.
- No EPB M6-5/M7-5 system feasibility or energy-use calculation is implemented.

## v0.38 limitations

- Clause 6.5.15 helpers consume explicit hourly load, set-point, and operative-temperature series. They do not generate these series.
- No full hourly matrix solver is implemented.
- No Clause 7.2 verification case is runnable in this version.
- The no-set-point placeholder policies described in Clause 6.5.15 are not inserted silently; they must be represented explicitly by the caller.

## v0.39 limitations — Clause 7.1 calculation report

- The quality-control report helpers do not calculate the ISO 52016-1 hourly or monthly thermal model.
- The helpers do not evaluate numerical plausibility or legal compliance of reported values.
- The helpers do not implement Clause 7.2 verification cases.


## v0.40 limitations — Clause 7.2 verification cases

- Clause 7.2 verification cases are scaffolded but not runnable.
- Complete Tables 23–26 and Tables 28–34 are not fully digitized in this package.
- The full Clause 6.5 hourly matrix solver is still not implemented.
- No validation success is claimed for BESTEST-derived cases 600, 640, 900, 940, 600FF, or 900FF.

## v0.41 limitation

Clause 7.3 is implemented only as an audit/reporting scaffold. The package can declare alternative hourly modelling choices and report explicit deviations, but it cannot validate an alternative method until Clause 7.2 can be run with a complete full-year hourly solver and complete reference input/output data.


## v0.42 Clause 8 compliance-check scaffold

Added `standard_core/compliance_check.py` and `data/clause8_compliance_check.json`. Clause 8 is implemented as metadata and reporting hooks for checking calculation-procedure applicability, correct application, assumptions, input-data correctness, and delegated EPB-standard checks. This is not legal certification and does not claim full implementation of ISO 52016-1.


## v0.43 Annex F/G unresolved-row closure

Implemented Annex F F.7a/F.7b monthly simple-overhang correlation, F.8/F.9 monthly simple side-fin correlation, Table F.1 right/left side-fin split lookup, and Annex G Method B approximation-route scaffold. These helpers use explicit inputs and do not silently apply Annex B defaults or national choices.


## v0.45_hourly_solver_integration_plan_clause_6_5

Closed the remaining non-Annex-F/G unresolved table metadata rows as concise metadata/routing records in `standard_core/table_metadata_closure.py` and `data/non_annex_f_g_table_metadata_closure.json`. This closure does not reproduce full table bodies, does not silently apply default/national choices, and does not convert the package into a full hourly solver.


## v0.45 Clause 6.5 hourly solver integration plan

Added a non-numerical integration plan for the future full hourly matrix solver. Existing helper equations remain isolated. Full solver execution, automatic hourly loads/temperatures, and Clause 7.2 verification remain blocked until the required solver artifacts are implemented.


## v0.46 limitations

- State-vector indexing is implemented, but Equation (37) is not solved.
- Matrix A and vector B assembly are not implemented in this version.
- Clause 6.5.6.2 and 6.5.6.3 row assembly remains future work.
- Clause 7.2 verification remains non-runnable.

## v0.47 limitations

The Matrix A / Vector B scaffold stores explicit row specifications and validates matrix-container completeness, but it does not derive the physical coefficients of Equations (38) to (42), does not solve Equation (37), and does not make Clause 7.2 verification cases runnable.
\n## v0.48 hourly solver zone-air balance row coefficients\n\nAdded Clause 6.5.6.2 Equation (38) state-vector-indexed zone-air balance row coefficient mapping. The helper inserts the air-node row into the existing Matrix A / Vector B scaffold using explicit inputs only. It does not assemble Equations (39)-(42), solve the hourly matrix, or run Clause 7.2 verification cases.\n

## v0.52 limitation note

Equation (42) is implemented only as an internal-partition external-side row-coefficient override. The package still does not decide whether a partition must be modelled, ignored, or replaced by default data, and it still does not solve the complete hourly matrix system.


## v0.53 — Clause 6.5.6.3 complete element-row-set assembly

Added `standard_core/hourly_complete_element_row_set.py` to assemble one Matrix A / Vector B row for every building-element node using the existing Equation (39), Equation (40), Equation (41), and Equation (42) row builders. The module validates complete element-node row coverage while explicitly keeping the internal-air row, Equation (37) solution, hourly time loop, and Clause 7.2 verification as unresolved release gates.

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_PROC_6_5_6_3_COMPLETE_ELEMENT_ROW_SPECS | Clause 6.5.6.3 / Eq. 39-42 | `standard_core/hourly_complete_element_row_set.py::build_complete_element_row_specs_39_to_42` | `tests/test_hourly_complete_element_row_set.py` | not_reproducible_from_standard_alone | implemented | Complete element-node row set only; no full hourly solver claim. |
| ISO52016_PROC_6_5_6_3_COMPLETE_ELEMENT_MATRIX_ASSEMBLY | Clause 6.5.6.3 / Eq. 39-42 into Eq. 37 scaffold | `standard_core/hourly_complete_element_row_set.py::assemble_complete_element_matrix_rows_39_to_42` | `tests/test_hourly_complete_element_row_set.py` | not_reproducible_from_standard_alone | implemented | Matrix A / Vector B element rows inserted; zone-air row remains separate. |
| ISO52016_DATA_6_5_6_3_COMPLETE_ELEMENT_ROW_SET_METADATA | Clause 6.5.6.3 metadata | `data/clause6563_complete_element_row_set.json` | `tests/test_hourly_complete_element_row_set.py` | not_reproducible_from_standard_alone | implemented_as_data | Concise metadata only; no copyrighted formula body reproduced. |

## v0.54 — Clause 6.5.6 full Matrix A / Vector B assembly

The package now assembles a complete Matrix A / Vector B row container for one thermal zone and one hourly time interval, using Equation (38) and Equations (39)-(42). This is still not a full hourly solver. The package does not solve the linear system, does not step through a calculation period, does not perform load-control iteration, and does not execute Clause 7.2 verification cases.

## v0.55 additional limitation

The package can solve one already assembled Equation (37) linear system for one hourly interval. It still does not run a calculation-period time loop, does not perform heating/cooling load-control iteration, and does not execute Clause 7.2 verification cases.

## v0.56 additional limitation

The package can extract internal air temperature, internal surface temperatures, mean radiant temperature, and operative temperature for one solved hourly state vector. It still does not run a calculation-period time loop, does not iterate heating/cooling load control, and does not execute Clause 7.2 verification cases.


## v0.57 limitation

The hourly time-loop is still a scaffold. It orders already solved one-hour states and checks carry-forward metadata. It is not yet the final ISO 52016-1 hourly thermal model because the next-hour Matrix A / Vector B is not rebuilt from the carried previous state, and heating/cooling load-control iteration is not implemented.


## v0.58 limitation

Dynamic previous-state matrix reassembly is available as a solver-support route only. It does not perform heating/cooling load-control iteration, annual/monthly energy-need postprocessing, or Clause 7.2 verification.


## v0.59 hourly solver load-control iteration

Added Clause 6.5.5 load-control iteration around the dynamic Equation (37) one-hour matrix solve. The module performs free-floating, upper-trial, unrestricted-load, sufficient/insufficient-power, final actual-state, and state-carry-forward branches. Annual/monthly energy-need postprocessing and Clause 7.2 verification remain separate release gates.


## v0.60 hourly energy-need postprocessing

Added `standard_core/hourly_energy_need_postprocessing.py` for Clause 6.5.4.2 / 6.5.15 postprocessing of controlled hourly sensible heating and cooling load outputs into hourly, monthly, and annual sensible energy needs. The module uses explicit W × h / 1000 conversion, explicit `month_index_series`, and does not infer calendars or apply national/default choices silently. Clause 7.2 verification remains a separate release gate.

## v0.61 Clause 7.2 verification-case input package

Added a structured input/reference manifest for the Clause 7.2 hourly verification cases. It prepares case manifests, source-status flags, reference-output requirements, explicit tolerance-policy handling, readiness blockers, and report writing. It does not reproduce full copyrighted tables and does not claim runnable Clause 7.2 verification until all external reference data and solver execution gates are satisfied.

## v0.62 limitation

Tables 23-26 and 28-34 are digitized as numerical verification support data. This does not by itself execute the six Clause 7.2 cases and does not prove BESTEST-style verification. Full hourly climate/solar input import, solver execution, and explicit tolerances remain required.


## v0.63 update

Added `standard_core/hourly_verification_runner_check.py` to compare supplied Clause 7.2 solver outputs against digitized Tables 28-34 with explicit tolerances. This is a runner check, not a final all-case verification claim or legal certification.


## v0.66 note

Added Clause 7.2 case 600 full-year hourly input-route checks. This validates explicit 8760-hour input availability and verification-day slicing only; final Clause 7.2 verification is not claimed.
