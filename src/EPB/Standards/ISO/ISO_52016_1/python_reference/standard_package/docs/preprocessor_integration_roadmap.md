# Full standard audit and preprocessor integration roadmap — ISO 52016-1 v0.90

Audit ID: `v0.90_full_standard_audit_and_preprocessor_integration_roadmap`

## Headline conclusion

The package has a complete classified audit inventory with zero unresolved rows. It has not integrated every method internally; five procedure/dependency rows are intentionally external-reference-required and should be supplied by validated preprocessors. BEST600/BEST940 hourly and monthly cached xlsm equivalence is passed, but final whole-standard/Clause 7.2 multi-case validation remains blocked.

## Inventory status

- Equation/formula/procedure rows: 573
- Implemented: 563
- Implemented as data: 5
- External-reference-required: 5
- Unresolved: 0

- Table rows: 151
- Implemented/reference data: 138
- Validation-reference tables: 13
- Unresolved tables: 0

## Direct answer: did we integrate all equations and methods?

No, not every method is integrated internally into the ISO 52016-1 core. The correct audit statement is:

> All currently inventoried ISO 52016-1 equations/tables/procedures are classified. The package implements the ISO 52016-1 hourly-zone solver route and monthly helper route, while five rows are intentionally classified as external-reference-required because they depend on external standards/product-property routes or specialized procedures. These must be connected through validated preprocessors, not reimplemented silently inside ISO 52016-1.

## Coverage matrix

| Standard part | Status | Code area | Audit conclusion |
|---|---|---|---|
| Clauses 1-5 | context/informative; not calculation code | `audit_inventory/clause_register.csv, docs/*` | No solver equations required; retained as context/traceability. |
| Clause 6.1-6.3 input/output/interface data | implemented as metadata/data/schema scaffolds | `standard_core/tables.py, data/table*_*.json, schemas/minimal_case.schema.json` | Input/output fields are inventoried and represented; raw EPB preprocessors should feed strict contracts before final integration. |
| Clause 6.4 calculation objects, zones, assumptions | implemented as helpers and prechecks; multi-zone coupling not a monolithic solver | `standard_core/zoning.py, unconditioned_zones.py, residential_spatial_average.py, thermal_coupling.py` | Core single-zone route is usable; multi-zone coupling should be an orchestration layer around repeated zone-solver calls. |
| Clause 6.5 hourly method | implemented as hourly matrix/time-loop/load-control/postprocessing route | `standard_core/hourly_*.py plus BEST600/BEST940 validation modules` | Strongest implemented area. Cached xlsm equivalence passed for BEST600 and BEST940; BEST640/BEST900 remain pending for final Clause 7.2 matrix. |
| Clause 6.6 monthly method | implemented as monthly helper/formula route and cached workbook monthly validation | `standard_core/monthly_*.py, best600_best940_monthly_method_cached_validation.py` | BEST600/BEST940 Calc_H_m/Calc_C_m cached equivalence passed. Full raw monthly input-to-output workflow should be hardened if monthly method is a public claim. |
| Clause 7.1 reporting | implemented as report/checklist structures | `standard_core/quality_control_report.py` | Suitable for audit output, not a legal certification engine. |
| Clause 7.2 verification cases | partially validated; reference data and some runnable cases; full matrix not complete | `hourly_verification_*.py, best600/best940/best900 validation modules` | BEST600/BEST940 xlsm equivalence passed; BEST900 input-only route unresolved; BEST640 pending. Final Clause 7.2 pass must remain blocked. |
| Clause 7.3 alternative hourly procedures | implemented as declaration/deviation-reporting hooks | `standard_core/hourly_alternative_validation.py` | No alternative method validation is claimed until Clause 7.2 multi-case validation is closed. |
| Clause 8 compliance check | implemented as metadata/reporting scaffold | `standard_core/compliance_check.py` | Not legal compliance/certification; provides structured applicability and assumptions checks. |
| Annex A/B input and default choices | implemented as data/choice metadata, not silently auto-applied | `data/annex_a_b_*.json, standard_core/tables.py` | Acceptable for auditable software: national/default choices must be explicit in input config. |
| Annex C regional references | implemented as reference metadata/data | `audit_inventory/table_inventory.csv, data/table metadata` | No calculation code required. |
| Annex D multi-zone thermal coupling | selected helper equations/procedures implemented; full coupled-zone orchestration pending | `standard_core/annex_d_thermal_coupling.py, thermal_coupling.py` | For modular tool, implement multi-zone as external orchestration calling the zone solver iteratively. |
| Annex E windows/special elements | selected helpers implemented; special elements/product-property routes external | `standard_core/annex_e_windows.py` | Connect ISO 10077 and ISO 52022 preprocessors here; do not embed detailed product-property solvers inside ISO 52016-1. |
| Annex F solar shading | Method 1/simple correlations and metadata implemented; Method 2 full direct/diffuse route external-reference-required | `standard_core/annex_f_shading.py` | Connect ISO 52010-1 and shading/geometry preprocessors; keep direct/diffuse irradiance and obstruction logic upstream. |
| Annex G dynamic transparent elements | selected helpers/route metadata implemented; dynamic product-property/control route external | `standard_core/annex_g_dynamic.py` | Connect ISO 52016-3/ISO 52022/EN 16798-1 controls as preprocessors producing explicit hourly states/properties. |

## External-reference-required rows

| Audit ID | Clause/Annex | Topic | Target module | Audit conclusion |
|---|---|---|---|---|
| `ISO52016_PROC_E35_SPECIAL_ELEMENTS` | E.3.5 / Annex E | Annex E special elements | `standard_core.annex_e_windows` | Must be supplied by external validated preprocessor or explicit input. |
| `ISO52016_PROC_F4_METHOD2` | F.4 / Annex F | Shading of direct and diffuse radiation; full formula set referenced to ISO/TR 52016-2 | `standard_core.annex_f_shading` | Must be supplied by external validated preprocessor or explicit input. |
| `ISO52016_PROC_G_PRODUCT_PROPERTY_ROUTES` | G.2.1 / Annex G | Dynamic transparent building elements | `standard_core/annex_g_dynamic.py` | Must be supplied by external validated preprocessor or explicit input. |
| `ISO52016_PROC_G_METHOD_A_STEP2_CORRECTION_FACTORS` | G.2.2.2.1 / Annex G | Dynamic transparent building elements | `standard_core/annex_g_dynamic.py` | Must be supplied by external validated preprocessor or explicit input. |
| `ISO52016_PROC_6510_SUPPLY_MOISTURE_DEPENDENCY` | 6.5.10 | Ventilation heat transfer coefficient, supply temperature and moisture content | `standard_core/hourly_ventilation.py` | Must be supplied by external validated preprocessor or explicit input. |

## Validation evidence freeze

| Case | Hourly Output_t | Output_details | Monthly method | Claim |
|---|---|---|---|---|
| BEST600 v3.00 | passed | passed_after_744h_offset_correction | passed_cached_Calc_H_m_Calc_C_m | cached_xlsm_equivalence_only |
| BEST940 v2.93 | passed | passed | passed_cached_Calc_H_m_Calc_C_m | cached_xlsm_equivalence_only |
| BEST900 v2.30 | failed_or_unresolved_against_clause72 | not_available | not_available | no_pass_claim |
| BEST640 | pending | pending | pending | no_pass_claim |

## Preprocessor insertion points

| Preprocessor | Contract block | Add to code | Expected output | Phase |
|---|---|---|---|---|
| ISO 52010-1 | `hourly_climate_and_solar` | `standard_core/hourly_solar_gains.py; standard_core/hourly_time_loop_scaffold.py; future schemas/hourly_boundary_conditions.schema.json` | Theta_e_air[9504], sky temperature/radiation terms, irradiance by required orientation/tilt, month/day/hour arrays | P1 |
| ISO 6946 | `opaque_element_thermal_resistance` | `standard_core/hourly_thermal_transmission.py; standard_core/monthly_transmission.py; element input schema` | U/R values, layer/element thermal resistance, surface-resistance choices where not solved by ISO 52016-1 | P2 |
| ISO 13786 | `dynamic_thermal_properties` | `standard_core/hourly_node_properties.py; standard_core/monthly_heat_capacity.py; hourly_state_vector.py` | areal heat capacity, layer heat capacity, node capacity/resistance distribution inputs | P2 |
| ISO 13370 | `ground_boundary` | `standard_core/hourly_adjacent_unconditioned_temperature.py; monthly_transmission.py; Input_GrFl/ground schema` | ground heat-transfer coefficients, virtual ground temperature or virtual layer resistance, monthly/hourly ground boundary terms | P2 |
| ISO 10077 | `window_frame_thermal_properties` | `standard_core/annex_e_windows.py; hourly_thermal_transmission.py; element schema` | window/door/frame U-values, frame/glazing split, thermal bridges where required | P3 |
| ISO 52022 | `glazing_shading_solar_optical_properties` | `standard_core/annex_e_windows.py; annex_f_shading.py; annex_g_dynamic.py; hourly_solar_gains.py` | g-values, solar transmittance/absorptance, shading reduction factors, state-dependent transparent properties | P3 |
| ISO 52016-3 | `adaptive_building_envelope_control_states` | `standard_core/annex_g_dynamic.py; hourly_time_loop_scaffold.py; Input_p/Input_t compatible state vectors` | hourly adaptive envelope state, control mode, effective g/U/shading multipliers | P4 |
| EN 16798-1 | `use_profiles_and_setpoints` | `standard_core/hourly_internal_heat_gains.py; hourly_ventilation.py; hourly_load_control.py; monthly_internal_gains.py; schemas/use_profile.schema.json` | occupancy, internal gains, ventilation rates, heating/cooling setpoints, humidification/dehumidification setpoints | P1 |
| ISO 13789 | `aggregate_heat_transfer_coefficients` | `standard_core/monthly_transmission.py; hourly_thermal_transmission.py; compliance_check.py` | transmission/ventilation heat transfer coefficients and aggregation records where relevant | P2 |

## Integration roadmap

| Phase | Goal | Main actions | Exit criteria |
|---|---|---|---|
| P0 audit freeze | Keep v0.89/v0.90 validation claims frozen and conservative | Update final audit statement; Keep Code.txt historical/inactive; Block whole-standard and legal claims | Full audit report and claim gates present. |
| P1 strict boundary/use contracts | Define strict JSON schemas for climate/solar and use profiles | hourly_climate_and_solar.schema.json; use_profile.schema.json; unit/sign convention tests | Minimal case and BEST600/BEST940 can consume contracts without spreadsheet-specific names. |
| P2 opaque/ground/dynamic property contracts | Prepare interfaces for ISO 6946, ISO 13786, ISO 13370, ISO 13789 | element_thermal_properties.schema.json; ground_boundary.schema.json; node_capacity_distribution.schema.json; preprocessor traceability IDs | Matrix assembly accepts preprocessed envelope/ground data only. |
| P3 transparent element and shading contracts | Prepare interfaces for ISO 10077 and ISO 52022 outputs | transparent_element.schema.json; shading_state_or_factor.schema.json; Annex E/F/G bridge tests | Annex E/F/G external-reference-required rows are mapped to concrete preprocessor contracts. |
| P4 adaptive control contract | Prepare ISO 52016-3 adaptive-state input route | hourly adaptive state vector; state-dependent U/g/shading factors; control-state provenance | Hourly solver can run with explicit adaptive states without embedding control algorithms. |
| P5 public API stabilization | Expose stable solver functions and result objects | ZoneInput; HourlyBoundaryConditions; ElementInput; SolverSettings; HourlyResult; AnnualSummary | Other packages can call ISO 52016-1 through stable API only. |
| P6 validation expansion | Resume unresolved hourly validation | BEST640; BEST900 load-sign/reference mapping; multi-case tolerance policy; monthly raw-input chain if needed | Clause 7.2 pass/fail matrix approved or explicitly limited. |
| P7 integrated tool assembly | Connect validated packages through orchestration layer | preprocessor registry; traceable pipeline runner; cross-package validation examples; final integration audit | All standards remain independently reusable; integration adds no hidden monolith. |

## Claim gates

- `all_inventory_rows_classified`: True
- `all_equations_integrated_in_iso52016_core`: False
- `all_equations_implemented_or_explicitly_externalized`: True
- `annexes_inventoried_and_classified`: True
- `cached_xlsm_equivalence_best600_best940_hourly_monthly`: True
- `final_clause72_multi_case_validation_claim_allowed`: False
- `whole_standard_fully_validated_claim_allowed`: False
- `legal_certification_claim_allowed`: False
- `modular_preprocessor_architecture_required`: True

## Recommended next package step

`v0.91_preprocessor_contract_schema_hardening_and_public_api_stabilization`
