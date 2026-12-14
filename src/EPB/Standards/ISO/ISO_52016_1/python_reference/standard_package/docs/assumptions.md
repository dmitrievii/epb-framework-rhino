# Assumptions — ISO 52016-1 package

Package version: `v0.27_hourly_building_element_balance_clause_6_5_6_3`

- All user-facing quantities use explicit unit suffixes in variable names where implemented.
- Inputs to implemented monthly helpers are assumed to be traceable upstream quantities from the standard or external EPB modules.
- Annex B default values are exposed as metadata/data only and are not applied silently.
- The v0.19 annual loop assumes each monthly case is explicit and independent.
- No inter-month dynamic carry-over is introduced by the annual loop wrapper.
- Long-unoccupied-period corrections, if required, must be reflected in monthly inputs before calling the annual loop.


## v0.20 raw-zone input-builder assumptions

- Raw monthly zone data are assumed to already contain explicit upstream values: U-values, areas, ground coefficients, airflow rates, supply/adjustment factors, solar irradiation on element planes, shading factors, effective glazing properties, heat-capacity class or detailed areal capacities, and control parameters.
- The builder does not apply national choices, Annex B informative defaults, or external EPB module routes unless the corresponding explicit values are present in the input block.


## v0.21 Annex E assumptions

Annex E helper functions assume that upstream optical properties, shading factors, irradiation/irradiance, and frame/glazing data are supplied explicitly or explicitly selected from stored informative default metadata. No Annex B default is applied silently.


## v0.23 Annex F assumptions

Annex F helpers use explicit input values only. Diffuse radiation is not reduced in Method 1. Negative simple geometric shadow dimensions are clipped to zero before aggregation. No Annex B default is applied unless explicitly requested.


## v0.25_hourly_load_control_clause_6_5_5_start

Hourly scaffold inputs are treated as explicit upstream profiles. Heating/cooling and humidification/dehumidification loads are non-negative mode-specific magnitudes. No national choices or Annex B defaults are applied silently.


## v0.27 hourly zone energy-balance assumptions

Equation (38) assembly assumes all upstream inputs are explicit and unit-consistent. Convective fractions may be selected by the user from Table B.11 metadata, but the code does not apply defaults silently. Equation (37) solving assumes the caller has already assembled a complete, non-singular matrix system.

## v0.28 assumptions

- Tables 13-19 are represented as short metadata: key, table number, clause, symbol, unit, applicable method, topic, source origin, and time-varying flag.
- A source-origin label such as M1-13, M2-5.1, ISO 15099, ISO 52022-3, or M10-1 is treated as an external dependency unless separately implemented elsewhere in the package.
- Annex B defaults and national choices are not applied silently.

## v0.29 assumptions

The Clause 6.5.7 prescribed conversion technique is used only when the caller explicitly supplies the required construction properties and selected class. Informative Annex B classes and categories are available as data but are not applied silently.


## v0.31 — Clause 6.5.8 hourly thermal-transmission properties

Implemented selected Clause 6.5.8 helper equations in `standard_core/hourly_thermal_transmission.py` with tests in `tests/test_hourly_thermal_transmission.py`. The module converts explicit U-values to construction resistance, corrects resistance for Method 2 internal adjacent unconditioned zones, combines surface coefficients, and calculates linear thermal-bridge heat-transfer coefficients. ISO 13789, ISO 13370, and product-property routes remain external/explicit inputs; no national choices or Annex B defaults are applied silently.


## v0.33 Clause 6.5.10 hourly ventilation update

- Implemented Eq. (61) and Eq. (62) as isolated hourly ventilation heat-transfer coefficient helpers.
- Added supply-temperature branch selection for exterior air, external-type adjacent unconditioned-zone air, and explicit system-specific supply air.
- Added explicit dependency marker for supply-air moisture content; moisture balance is not implemented in this version and remains linked to Clause 6.5.14 / EPB M5-M7 routes.


- Clause 6.5.12 specific internal heat-flow rates are assumed to be synchronized to the same hourly time interval and already expressed per useful floor area.
- Negative internal heat-gain terms are allowed where they represent cold sources or heat extraction.

## v0.35 hourly solar gains Clause 6.5.13

Added `standard_core/hourly_solar_gains.py` and `tests/test_hourly_solar_gains.py` for Equations (67)-(70), plus Annex A.18/A.19 and B.18/B.19 metadata in `data/clause6513_hourly_solar_gains.json`. This is a helper/precheck layer only; transparent-element g-values, tilted-plane irradiance, and shading factors remain explicit upstream inputs.


## v0.38 Clause 6.5.14 assumptions

- Upstream EPB-module values are supplied explicitly; the package does not infer humidity schedules, external moisture content, or ventilation system data.
- Positive `G_abs` means moisture absorption by materials; negative `G_abs` means desorption.
- The informative Table B.20 default `G_abs = 0` is exposed as data but is not applied unless the input explicitly uses that value.
- Central system feasibility remains an external system-standard question.

## v0.38 assumptions

- Hourly series passed to Clause 6.5.15 helpers are ordered consistently and refer to the same thermal zone.
- Heating load is positive and cooling load is negative for undersizing diagnostics.
- Cooling need in Equation (86) is supplied as a positive diagnostic energy quantity, as stated in the clause note.

## v0.39 assumptions — Clause 7.1 calculation report

- Clause 7.1 helpers assemble report/checklist structures from explicit inputs only.
- The caller is responsible for ensuring that reported numerical values come from implemented audited functions or documented external calculations.
- Missing report fields are reported explicitly; the module does not fill them with defaults.


## v0.40 assumptions — Clause 7.2 verification scaffold

- The scaffold assumes explicit source-status flags from the caller.
- Optional scalar comparisons use caller-supplied reference values and caller-supplied tolerances only.
- Selected annual/reference values stored in data files are used for traceability smoke tests, not for claiming full verification.

## v0.41 assumptions

For Clause 7.3, default choices from Table B.10 are exposed as metadata only. The package treats alternative choices as explicit user/input declarations. No national choice, alternative-method equivalence criterion, or validation tolerance is silently assumed.


## v0.42 Clause 8 compliance-check scaffold

Added `standard_core/compliance_check.py` and `data/clause8_compliance_check.json`. Clause 8 is implemented as metadata and reporting hooks for checking calculation-procedure applicability, correct application, assumptions, input-data correctness, and delegated EPB-standard checks. This is not legal certification and does not claim full implementation of ISO 52016-1.


## v0.43 Annex F/G unresolved-row closure

Implemented Annex F F.7a/F.7b monthly simple-overhang correlation, F.8/F.9 monthly simple side-fin correlation, Table F.1 right/left side-fin split lookup, and Annex G Method B approximation-route scaffold. These helpers use explicit inputs and do not silently apply Annex B defaults or national choices.


## v0.45_hourly_solver_integration_plan_clause_6_5

Closed the remaining non-Annex-F/G unresolved table metadata rows as concise metadata/routing records in `standard_core/table_metadata_closure.py` and `data/non_annex_f_g_table_metadata_closure.json`. This closure does not reproduce full table bodies, does not silently apply default/national choices, and does not convert the package into a full hourly solver.


## v0.45 Clause 6.5 hourly solver integration plan

Added a non-numerical integration plan for the future full hourly matrix solver. Existing helper equations remain isolated. Full solver execution, automatic hourly loads/temperatures, and Clause 7.2 verification remain blocked until the required solver artifacts are implemented.


## v0.46 state-vector indexing assumptions

- Node numbering is interpreted from outside to inside, consistent with the Clause 6.5.5.5 note.
- The implementation uses zero-based Python indices while reporting the standard node number as one-based `node_number`.
- The state vector is ordered node-major across elements and appends the internal air-temperature unknown last.
- Element node counts are explicit inputs; they are not inferred silently.
\n## v0.48 hourly solver zone-air balance row coefficients\n\nAdded Clause 6.5.6.2 Equation (38) state-vector-indexed zone-air balance row coefficient mapping. The helper inserts the air-node row into the existing Matrix A / Vector B scaffold using explicit inputs only. It does not assemble Equations (39)-(42), solve the hourly matrix, or run Clause 7.2 verification cases.\n

## v0.54 — Clause 6.5.6 full Matrix A / Vector B assembly assumptions

All physical row coefficients are supplied explicitly through audited helper inputs. The full matrix assembler does not infer national/default choices, does not generate missing thermal properties, and does not modify sign conventions inherited from the Equation (38) and Equations (39)-(42) row builders.

## v0.56 single-step result-extraction assumptions

- Equation (37) is solved before temperatures are extracted.
- The internal surface temperature of each element is taken from the inside node `pli = pln`.
- Mean radiant temperature uses explicit element surface areas; no areas are inferred silently.
- Optional heating/cooling load reporting uses the existing combined-load convention: positive means heating and negative means cooling.


## v0.57 assumptions

Each hourly step supplied to the time-loop scaffold is assumed to be an explicit, pre-solved one-hour state-vector case or a v0.56-compatible input capable of producing one-hour result extraction. No default previous state, tolerance, load-control mode, or national choice is inferred silently.


## v0.58 assumptions

The previous state vector follows the deterministic v0.46 Equation (37) state-vector layout. All other matrix coefficients are supplied explicitly by the caller or audited helper modules. No load-control iteration is silently inferred.


## v0.59 hourly solver load-control iteration

Added Clause 6.5.5 load-control iteration around the dynamic Equation (37) one-hour matrix solve. The module performs free-floating, upper-trial, unrestricted-load, sufficient/insufficient-power, final actual-state, and state-carry-forward branches. Annual/monthly energy-need postprocessing and Clause 7.2 verification remain separate release gates.


## v0.60 hourly energy-need postprocessing

Added `standard_core/hourly_energy_need_postprocessing.py` for Clause 6.5.4.2 / 6.5.15 postprocessing of controlled hourly sensible heating and cooling load outputs into hourly, monthly, and annual sensible energy needs. The module uses explicit W × h / 1000 conversion, explicit `month_index_series`, and does not infer calendars or apply national/default choices silently. Clause 7.2 verification remains a separate release gate.

## v0.61 Clause 7.2 verification-case input package

Added a structured input/reference manifest for the Clause 7.2 hourly verification cases. It prepares case manifests, source-status flags, reference-output requirements, explicit tolerance-policy handling, readiness blockers, and report writing. It does not reproduce full copyrighted tables and does not claim runnable Clause 7.2 verification until all external reference data and solver execution gates are satisfied.
