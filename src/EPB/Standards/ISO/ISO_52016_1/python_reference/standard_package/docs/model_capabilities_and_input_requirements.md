# Model capabilities and input requirements — ISO 52016-1 package

Package version: `v0.20_monthly_input_builder_from_raw_zone_data_start`

## 1. What models are available?

Available calculation blocks:

- Table 20 constants and physical data lookup.
- Table 3/11/12 geometry and assessed-object metadata lookup.
- Selected Clause 6.4 zoning and geometry helper checks.
- Clause 6.4.5 adjacent thermally unconditioned-zone helper equations.
- Clause 6.4.6 residential spatial-average temperature helper equations.
- Clause 6.4.7 thermal-coupling choice/input prechecks.
- Annex D monthly thermal-coupling helper equations/procedures.
- Clause 6.6.4 monthly energy-need core equations using explicit upstream terms.
- Clause 6.6.5 monthly transmission heat-transfer helper equations.
- Clause 6.6.6 monthly ventilation heat-transfer helper equations, Method A.
- Clause 6.6.7 monthly internal heat-gain helper equations.
- Clause 6.6.8 monthly solar heat-gain helper equations.
- Clause 6.6.9 internal effective heat-capacity helpers and Table 21 data.
- Clause 6.6.10 monthly utilization-factor helpers.
- Clause 6.6.11 calculation-temperature and intermittency helpers.
- Clause 6.6.12 overheating-indicator helpers.
- Clause 6.6.13 season-length helpers.
- Clause 6.6.14 monthly latent humidification/dehumidification helpers.
- Clause 6.6 one-month integrated precheck wrapper.
- v0.19 twelve-month annual monthly-loop precheck.

No complete monthly or hourly ISO 52016-1 solver is implemented yet.

## 2. What results can each model deliver?

- Constants: value/unit/source metadata.
- Geometry: aggregated useful floor area and air volume per thermal zone.
- Adjacent unconditioned zones: monthly unconditioned-zone temperature and related factors from explicit heat-transfer coefficients.
- Residential spatial averaging: adjusted heating set-point for the implemented Option B helper route.
- Thermal coupling: method-selection precheck and Annex D monthly helper terms.
- Monthly transmission: monthly heat-transfer terms in kWh from explicit coefficients, areas, and temperatures.
- Monthly ventilation: monthly ventilation heat-transfer terms in kWh from explicit Method A air-flow inputs.
- Monthly internal gains: direct and overall monthly internal heat gains in kWh from explicit specific gain components and adjacent unconditioned-zone factors.
- Monthly solar gains: direct and overall monthly solar gains in kWh from explicit element-level solar inputs.
- Monthly heat capacity: internal effective heat capacity in J/K from explicit element areal capacities or selected simple class.
- Monthly utilization: heat-balance ratios, time constants, numerical utilization parameters, and utilization factors.
- Monthly annual loop: twelve monthly heating/cooling needs plus annual heating/cooling needs in kWh.

## 3. What input data are required?

Use `examples/minimal_case_example.json` and `schemas/minimal_case.schema.json` as the current user-facing input reference.

The v0.19 annual loop requires:

- `monthly_annual_precheck.zone_id`
- exactly twelve `monthly_annual_precheck.months` objects with `month_index` values `1..12`
- for each month, explicit sub-results accepted by `run_monthly_integrated_precheck_6_6`:
  - `control_parameters`
  - `monthly_transmission_heat_transfer`
  - `monthly_ventilation_heat_transfer`
  - `monthly_internal_heat_gains`
  - `monthly_solar_heat_gains`
  - `monthly_internal_effective_heat_capacity`

## 4. What is not yet implemented?

- Full Clause 6.5 hourly method.
- Full Clause 6.6 automatic monthly solver from raw building, weather, and schedule data.
- EPB M1-6 use schedules.
- EPB M1-13 climate preprocessing.
- ISO 13789 ground/transmission procedures.
- Annex E transparent-element procedures.
- Annex F shading procedures.
- Coupled-zone annual/monthly iteration.
- Clause 7.2 verification cases.

## 5. What validation examples are available?

No standard worked validation example is runnable yet. Current checks are unit tests and runner prechecks only.


## v0.20 raw-zone input-builder capability

Available model/precheck:

- `monthly_raw_zone_input_builder`: builds one monthly integrated Clause 6.6 precheck from explicit raw zone blocks.
- `annual_raw_zone_input_builder`: builds twelve monthly integrated prechecks from twelve raw monthly blocks and aggregates annual heating/cooling needs.

Required raw input blocks:

- `climate`: monthly and annual external-air temperatures.
- `calculation_temperatures`: explicit heating and cooling calculation temperatures.
- `monthly_transmission_raw`: element U-values/areas or explicit coefficients, ground coefficient, and thermal bridges.
- `monthly_ventilation_raw`: Method A airflow elements and explicit temperature/dynamics factors or explicitly selected values.
- `monthly_internal_gains_raw`: specific monthly gains per useful floor area.
- `monthly_solar_gains_raw`: transparent and opaque element solar-gain inputs already preprocessed for irradiation and shading.
- `monthly_heat_capacity_raw`: simple class or detailed element capacity inputs.
- `control_parameters`: utilization-factor reference parameters and adjusted ground coefficients.


## v0.21 Annex E helper capability

The package can now calculate selected Annex E helper quantities from explicit inputs: window frame fraction, glazed area from frame fraction, corrected non-scattering and scattering/blind g-values, unconditioned-zone solar reduction factors, hourly/monthly solar gains inside a thermally unconditioned zone, and gain-overestimation reduction factors. Required inputs remain explicit; Annex F, Annex G, ISO 15099, ISO 52022-3, and special-element procedures are not implemented.


## v0.23 added model capability

The package can now calculate selected Annex F Method 1 solar-shading precheck values from explicit geometry, irradiance, and solar-angle inputs. It does not derive solar geometry or irradiance from EPB M1-13 and does not implement Method 2.

## v0.23 Annex G dynamic transparent building elements

Available helper model:

- Monthly weighted dynamic U-value from explicit state U-values and temperature-difference weights.
- Monthly weighted dynamic g-value and solar transmittance from explicit state values and solar-irradiance weights.
- Monthly weighted visual transmittance from explicit state values and daylight-illuminance weights.
- Monthly effective U-value for windows with movable shutters from explicit shutter-use fraction.
- Monthly effective g-value for glazing with movable solar shading from explicit shading-use fraction.

Required inputs remain explicit. Product-property derivation routes from ISO 10077-1, ISO 15099, ISO 10292, ISO 9050 and ISO 52022-3 are not implemented. EPB M10-1 control logic, EPB M9 daylighting interactions and EPB M5 ventilation interactions are not implemented.


## v0.25_hourly_load_control_clause_6_5_5_start

Available model/helper: Clause 6.5 hourly-method scaffold precheck. Inputs are explicit hourly profiles, monthly need vectors, element counts, design moisture/latent profiles, and set-point/free-floating temperatures. Outputs are aggregated monthly/annual needs, design loads, node-count metadata, moisture-content deltas, carried-forward state dictionaries, and zero-load branch status. This is not a full hourly thermal-balance solver.

### v0.25 hourly load-control precheck

The package can now evaluate the Clause 6.5.5 load-control branch for one hourly step when the free-floating operative temperature and the upper-trial operative temperature are provided explicitly. It can select the active heating/cooling set-point, interpolate the unrestricted load, apply available-power limits, split the signed combined load into heating and cooling output magnitudes, and calculate operative/mean-radiant temperature helper values.

Required inputs remain explicit: free-floating operative temperature, upper-trial operative temperature, set-points, useful floor area, available heating power, available cooling power with negative sign, and optional surface temperatures and areas. The Clause 6.5.6 matrix solver that would generate these temperatures is not implemented yet.


## v0.27 hourly zone energy-balance precheck

Available helper/precheck:

- Validate and solve an explicit Equation (37) square matrix system.
- Assemble the Equation (38) thermal-zone air-node balance row from explicit thermal capacity, convective surface couplings, ventilation coefficients, thermal bridges, gains, load, and convective fractions.
- Evaluate the Equation (38) row residual for supplied internal air and internal surface temperatures.

Required inputs remain explicit: `C_int`, time step in seconds, element areas, internal convective coefficients, ventilation heat-transfer coefficients, supply temperatures, thermal bridge coefficient, previous air temperature, external air temperature, internal gains, solar gains, heating/cooling load, and convective fractions. Clause 6.5.6.3 building-element node rows are still required for a complete hourly solver.

## v0.27 addition — hourly building-element balance helper rows

Available model/helper:
- `hourly_building_element_balance_clause_6_5_6_3` precheck.

Results delivered:
- local Equation (39) internal surface-node row coefficients and right-hand side;
- local Equation (40) inside-node row coefficients and right-hand side;
- local Equation (41) external surface-node row coefficients and right-hand side;
- Equation (42) adiabatic external-side parameters for the internal-partition route.

Required inputs:
- node areal heat capacities, conductances, previous node temperatures;
- explicit surface heat-transfer coefficients;
- explicit internal/solar/heating-cooling gains and convective fractions;
- explicit external boundary temperature, solar irradiances, shading factor, and sky-radiation heat-flow term where Equation (41) is used.

Not yet implemented:
- automatic complete hourly matrix assembly;
- Clause 6.5.7 derivation of node conductances/capacities;
- Clause 7.2 hourly verification-case reproduction.

## v0.28 materials and boundary-condition input metadata

The package now exposes a normalized registry for Tables 13-19. This helps build user-facing schemas and prechecks for raw zone data. The registry identifies required input groups for thermal-zone properties, building-element properties, external shading geometry, operating conditions, climatic boundary conditions, internal gains, moisture production, and dynamic transparent-element controls.

This layer does not calculate those input values. Data from external EPB modules, product standards, weather processors, schedules, and national choices must still be supplied explicitly or implemented in separate audited modules.

## v0.29 hourly node-property helpers

The package can now convert explicit hourly construction inputs into node properties for the Clause 6.5 matrix method preparation:

- opaque element node conductances and heat-capacity distributions;
- ground-coupled element node conductances and heat-capacity distributions;
- transparent/window/door/curtain-wall node conductance and zero heat-capacity rule;
- explicit lookup metadata for Tables A.13-A.15 and B.13-B.15.

Required inputs remain explicit: thermal resistances, fixed/virtual ground layer properties, areal heat capacity, and selected construction class. The package does not infer these values from material layers and does not yet assemble the full hourly matrix automatically.


## v0.31 — Clause 6.5.8 hourly thermal-transmission properties

Implemented selected Clause 6.5.8 helper equations in `standard_core/hourly_thermal_transmission.py` with tests in `tests/test_hourly_thermal_transmission.py`. The module converts explicit U-values to construction resistance, corrects resistance for Method 2 internal adjacent unconditioned zones, combines surface coefficients, and calculates linear thermal-bridge heat-transfer coefficients. ISO 13789, ISO 13370, and product-property routes remain external/explicit inputs; no national choices or Annex B defaults are applied silently.

## v0.31 added capability: Clause 6.5.9 hourly adjacent unconditioned-zone temperature

The package can now calculate the hourly adjacent thermally unconditioned-zone temperature helper values from explicit upstream inputs: previous operative temperature, adjustment factor, outdoor temperature, internal and solar gains, total heat-transfer coefficient, and the explicitly selected c_ztu,h,max limit coefficient. It does not calculate the upstream Annex E.3 gains or run the full hourly matrix solver.


## v0.33 Clause 6.5.10 hourly ventilation update

- Implemented Eq. (61) and Eq. (62) as isolated hourly ventilation heat-transfer coefficient helpers.
- Added supply-temperature branch selection for exterior air, external-type adjacent unconditioned-zone air, and explicit system-specific supply air.
- Added explicit dependency marker for supply-air moisture content; moisture balance is not implemented in this version and remains linked to Clause 6.5.14 / EPB M5-M7 routes.


### v0.34 hourly internal heat-gain helpers

Available model block: Clause 6.5.12 hourly internal heat-gain precheck. Required inputs are six explicit specific internal heat-flow rates in W/m², useful floor area in m², and optional adjacent internal thermally unconditioned-zone attribution terms. Outputs are direct and overall internal heat gains in W. The package does not derive schedules or source terms from EPB M1-6, M9-1, M3-1, M4-1, M5-1, or M8-1.

## v0.35 hourly solar gains Clause 6.5.13

Added `standard_core/hourly_solar_gains.py` and `tests/test_hourly_solar_gains.py` for Equations (67)-(70), plus Annex A.18/A.19 and B.18/B.19 metadata in `data/clause6513_hourly_solar_gains.json`. This is a helper/precheck layer only; transparent-element g-values, tilted-plane irradiance, and shading factors remain explicit upstream inputs.


## v0.38 additional capability

The package can now run a single-hour Clause 6.5.14 moisture/latent-load precheck from explicit inputs. Required input data include zone air temperature, humidification/dehumidification relative humidity set-points, air-flow elements with volume flow and supply moisture content, moisture production, explicit material absorption/desorption term `G_abs`, indoor air volume, previous internal moisture content, and time interval. Optional inputs allow central mechanical supply-air moisture requirement and actual system-specific supply-air moisture checks.

Outputs include saturation pressure, minimum and maximum moisture-content set-points, humidification and dehumidification moisture loads, latent heat loads, required central supply-air moisture contents, resulting system-specific zone moisture content, and system-specific humidification/dehumidification latent loads.

## v0.38 capability — Clause 6.5.15 key monthly data from hourly output

Available model block: `hourly_key_monthly_data_from_hourly_output_clause_6_5_15`.

It can calculate:

- monthly heating gain utilization factor from explicit monthly diagnostic quantities;
- monthly cooling loss/heat-transfer utilization factor from explicit monthly diagnostic quantities;
- annual heating-system undersizing from limited and unlimited hourly load series;
- annual cooling-system undersizing from limited and unlimited hourly load series;
- annual accumulated underheating from hourly heating set-points and operative temperatures;
- annual accumulated overheating from hourly operative temperatures and cooling set-points.

Required inputs are explicit kWh, W, °C/K, and h values. Upstream hourly loads and temperatures are not generated in this version.

## v0.39 capability — Clause 7.1 calculation-report support

Available model/report block:

- `quality_control_calculation_report_clause_7_1`

Results delivered:

- report-type dispatch for `energy_need_hourly`, `energy_need_monthly`, `internal_temperature`, or `design_load`;
- completeness check against implemented Clause 7.1 checklist keys;
- JSON and Markdown quality-control report files from `run_case.py` when the block is present.

Required input:

- `report_type`;
- explicit `calculation_reference` metadata;
- report-specific result/availability sections.

Not implemented:

- automatic creation of energy-need or temperature values;
- legal/national reporting form generation;
- Clause 7.2 verification-case execution.


## v0.40 capability — Clause 7.2 verification-case scaffold

Available model/report block:

- `hourly_method_verification_cases_clause_7_2_scaffold`

This block prepares metadata, required input/output field lists, source blockers, selected reference values, and optional scalar comparison rows for Clause 7.2. It does not run the full hourly verification cases.

## Added in v0.41 — Clause 7.3 alternative-method validation hooks

Available model/reporting helper: `hourly_method_validation_alternative_procedures_clause_7_3`.

Required input data:

- `alternative_choices`: explicit boolean choices for the three Table A.10/B.10 modelling options.
- `alternative_method_references`: documentation/reference strings for each declared alternative.
- `clause72_execution_status`: explicit readiness/status from the Clause 7.2 verification scaffold or an external validation run.
- `deviation_rows`: optional explicit deviations against Clause 7.2 reference results, with units and optional caller-supplied tolerances.

Outputs:

- alternative-method declaration,
- required Clause 7.2 validation flag,
- deviation rows,
- readiness blockers,
- JSON and Markdown report files.

Not implemented: execution of the full hourly solver or automatic validation of an alternative method.


## v0.42 Clause 8 compliance-check scaffold

Added `standard_core/compliance_check.py` and `data/clause8_compliance_check.json`. Clause 8 is implemented as metadata and reporting hooks for checking calculation-procedure applicability, correct application, assumptions, input-data correctness, and delegated EPB-standard checks. This is not legal certification and does not claim full implementation of ISO 52016-1.


## v0.43 Annex F/G unresolved-row closure

Implemented Annex F F.7a/F.7b monthly simple-overhang correlation, F.8/F.9 monthly simple side-fin correlation, Table F.1 right/left side-fin split lookup, and Annex G Method B approximation-route scaffold. These helpers use explicit inputs and do not silently apply Annex B defaults or national choices.


## v0.45_hourly_solver_integration_plan_clause_6_5

Closed the remaining non-Annex-F/G unresolved table metadata rows as concise metadata/routing records in `standard_core/table_metadata_closure.py` and `data/non_annex_f_g_table_metadata_closure.json`. This closure does not reproduce full table bodies, does not silently apply default/national choices, and does not convert the package into a full hourly solver.


## v0.45 Clause 6.5 hourly solver integration plan

Added a non-numerical integration plan for the future full hourly matrix solver. Existing helper equations remain isolated. Full solver execution, automatic hourly loads/temperatures, and Clause 7.2 verification remain blocked until the required solver artifacts are implemented.


## Clause 6.5.6.1 state-vector indexing — v0.49_hourly_solver_element_internal_surface_row_coefficients_clause_6_5_6_3

Available model artifact: deterministic state-vector layout for the future hourly solver.
Inputs required: one thermal-zone identifier and explicit `element_node_specs` with `element_id` and `node_count` for each building element.
Outputs delivered: state-vector entries, zero-based indices, required square matrix dimensions, and a release gate stating that no matrix or hourly solution is produced.
Not yet implemented: matrix A coefficient assembly, vector B assembly, time-loop solution, and Clause 7.2 verification.

## v0.47 added capability

The package can now build a deterministic Matrix A / Vector B container from the previously implemented state-vector layout and insert explicitly supplied row placeholders. Required inputs are an explicit `element_node_specs` list and optional `row_specs`. This is an assembly scaffold, not a thermal simulation solver.
\n## v0.48 hourly solver zone-air balance row coefficients\n\nAdded Clause 6.5.6.2 Equation (38) state-vector-indexed zone-air balance row coefficient mapping. The helper inserts the air-node row into the existing Matrix A / Vector B scaffold using explicit inputs only. It does not assemble Equations (39)-(42), solve the hourly matrix, or run Clause 7.2 verification cases.\n

## Clause 6.5.6.3 Equation (40) inside-node row coefficients — v0.50

Available model component: a state-vector-indexed Matrix A / Vector B row mapper for one opaque-element inside construction node. Required inputs are the element-node layout, selected inside node number, areal heat capacity, time step, two neighbouring-node conductances, and previous inside-node temperature. The output is a `MatrixAssemblyRowSpec`, optional partial matrix/vector insertion summary, and optional row residual. It does not solve the full hourly system.

## v0.52 capability addition

The package can now create the state-vector-indexed Matrix A / Vector B row for the Clause 6.5.6.3 Equation (42) internal-partition external-side override. This is still a row-level solver artifact, not a complete hourly simulation.

Required input: an Equation (37) element-node layout, an internal-partition element id, explicit areal heat capacity, explicit time step, explicit conductance to the next construction node, and previous external-side surface-node temperature.


## v0.53 — Clause 6.5.6.3 complete element-row-set assembly

Added `standard_core/hourly_complete_element_row_set.py` to assemble one Matrix A / Vector B row for every building-element node using the existing Equation (39), Equation (40), Equation (41), and Equation (42) row builders. The module validates complete element-node row coverage while explicitly keeping the internal-air row, Equation (37) solution, hourly time loop, and Clause 7.2 verification as unresolved release gates.

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_PROC_6_5_6_3_COMPLETE_ELEMENT_ROW_SPECS | Clause 6.5.6.3 / Eq. 39-42 | `standard_core/hourly_complete_element_row_set.py::build_complete_element_row_specs_39_to_42` | `tests/test_hourly_complete_element_row_set.py` | not_reproducible_from_standard_alone | implemented | Complete element-node row set only; no full hourly solver claim. |
| ISO52016_PROC_6_5_6_3_COMPLETE_ELEMENT_MATRIX_ASSEMBLY | Clause 6.5.6.3 / Eq. 39-42 into Eq. 37 scaffold | `standard_core/hourly_complete_element_row_set.py::assemble_complete_element_matrix_rows_39_to_42` | `tests/test_hourly_complete_element_row_set.py` | not_reproducible_from_standard_alone | implemented | Matrix A / Vector B element rows inserted; zone-air row remains separate. |
| ISO52016_DATA_6_5_6_3_COMPLETE_ELEMENT_ROW_SET_METADATA | Clause 6.5.6.3 metadata | `data/clause6563_complete_element_row_set.json` | `tests/test_hourly_complete_element_row_set.py` | not_reproducible_from_standard_alone | implemented_as_data | Concise metadata only; no copyrighted formula body reproduced. |

## v0.54 — Clause 6.5.6 full Matrix A / Vector B assembly

Available model artifact:
- Complete one-hour Matrix A / Vector B assembly for one thermal zone using the existing Equation (38) zone-air row mapper and Equations (39)-(42) element-row mappers.

Required input data:
- `element_node_specs` for the Equation (37) state-vector layout.
- `zone_air_input` for Equation (38), including internal capacity, time step, element convective couplings, ventilation flows, thermal bridge coefficient, previous air temperature, external/supply temperatures, gains, load, and convective fractions.
- `element_row_inputs`, `radiative_surfaces`, and `common_terms` for Equations (39)-(42).

Delivered results:
- Full row specifications.
- Complete Matrix A and Vector B when requested.
- Full row-coverage validation status.
- Optional row residual diagnostics for a supplied trial state vector.

Not yet implemented:
- Linear solution of Equation (37).
- Hourly time-loop driver.
- Load-control iteration.
- Clause 7.2 verification-case execution.

## v0.56 single-step result extraction

Available model artifact:
- One-hour result extraction from a solved Equation (37) state vector.

Required input data:
- A valid Equation (37) state-vector layout.
- A solved state vector in °C, or explicit inputs that allow the v0.55 one-hour linear solver to produce it.
- Explicit internal surface areas for each building element.
- Optional mode-signed combined heating/cooling load for reporting only.

Delivered results:
- Internal air temperature.
- Internal surface temperature per building element.
- Mean radiant temperature according to Equation (36).
- Operative temperature according to Equation (35).
- Optional split into non-negative heating and cooling load magnitudes.

Not yet implemented:
- Hourly time-loop driver.
- Heating/cooling load-control iteration around the matrix solve.
- Clause 7.2 verification-case execution.


### v0.57 hourly time-loop scaffold

Available model capability: ordered hourly records from explicit one-hour solved states, internal-air and operative-temperature series extraction, and previous-state carry-forward diagnostics. Required input: `hourly_solver_time_loop_scaffold_clause_6_5_4_6_5_5_6_5_6.hourly_steps`, where each step contains v0.56-compatible single-step result-extraction input or explicit solved state-vector data. Not yet implemented: dynamic matrix reassembly from the carried previous state, heating/cooling load-control iteration, annual/monthly energy needs from the time loop, and Clause 7.2 verification.


### v0.58 dynamic previous-state matrix reassembly

Available model-support route: provide an initial previous state vector and ordered v0.54-style full matrix assembly inputs. The module injects previous temperatures into Equation (38) to Equation (42) previous-state terms, reassembles Matrix A / Vector B, optionally solves Equation (37), and carries the result forward.


## v0.59 hourly solver load-control iteration

Added Clause 6.5.5 load-control iteration around the dynamic Equation (37) one-hour matrix solve. The module performs free-floating, upper-trial, unrestricted-load, sufficient/insufficient-power, final actual-state, and state-carry-forward branches. Annual/monthly energy-need postprocessing and Clause 7.2 verification remain separate release gates.


## v0.60 hourly energy-need postprocessing

Added `standard_core/hourly_energy_need_postprocessing.py` for Clause 6.5.4.2 / 6.5.15 postprocessing of controlled hourly sensible heating and cooling load outputs into hourly, monthly, and annual sensible energy needs. The module uses explicit W × h / 1000 conversion, explicit `month_index_series`, and does not infer calendars or apply national/default choices silently. Clause 7.2 verification remains a separate release gate.

## v0.61 Clause 7.2 verification-case input package

Added a structured input/reference manifest for the Clause 7.2 hourly verification cases. It prepares case manifests, source-status flags, reference-output requirements, explicit tolerance-policy handling, readiness blockers, and report writing. It does not reproduce full copyrighted tables and does not claim runnable Clause 7.2 verification until all external reference data and solver execution gates are satisfied.

## v0.62 Clause 7.2 verification reference-table support

Available support artifact:
- Digitized numerical data for Tables 23, 24, 25, 26, and 28-34.
- Case-level reference datasets for 600, 640, 900, 940, 600FF, and 900FF.
- Explicit reference metric getters and explicit-tolerance scalar comparison helper.

Required input for later verification:
- Full solver outputs for the selected Clause 7.2 case.
- Full hourly climate/solar data route where Table 26 monthly data are insufficient.
- Explicit project tolerance policy.

Not yet claimed:
- End-to-end pass/fail verification of the hourly method.


## v0.63 update

Added `standard_core/hourly_verification_runner_check.py` to compare supplied Clause 7.2 solver outputs against digitized Tables 28-34 with explicit tolerances. This is a runner check, not a final all-case verification claim or legal certification.


## v0.66 note

Added Clause 7.2 case 600 full-year hourly input-route checks. This validates explicit 8760-hour input availability and verification-day slicing only; final Clause 7.2 verification is not claimed.
