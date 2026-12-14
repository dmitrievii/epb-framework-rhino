# v0.89 validation freeze after hourly and monthly xlsm equivalence

Package version: `v0.89_validation_freeze_after_hourly_and_monthly_xlsm_equivalence`

Overall status: `frozen_partial_validation_checkpoint_not_final_clause72_validation`

## Validation matrix

| Case | Route | Status | Claim allowed | Evidence |
|---|---|---:|---:|---|
| BEST600_v300 | hourly Output_t cached workbook equivalence | passed | True | Annual heating difference +2.3315e-05 kWh; annual cooling difference -2.1277e-05 kWh; max hourly signed-load difference 2.6282e-05 W; max operative-temperature difference 5.3632e-08 K. |
| BEST600_v300 | Output_details selected node-temperature equivalence | passed | True | Passed after corrected 744 h initialization offset; 48 h, 33 nodes/h, 1584 values; max node-temperature difference 4.2721e-08 K. |
| BEST600_v300 | monthly Calc_H_m/Calc_C_m cached workbook equivalence | passed | True | Annual monthly-method heating 3017.291508 kWh and cooling 6338.951820 kWh reproduced with zero reported difference against cached workbook intermediates and Output_m consistency. |
| BEST940_v293 | hourly Output_t cached workbook equivalence | passed | True | Annual heating difference +0.000011 kWh; annual cooling difference -0.000027 kWh; max hourly signed-load difference 0.000047 W; max operative-temperature difference 5.6e-08 K. |
| BEST940_v293 | Output_details selected node-temperature equivalence | passed | True | 48 h, 33 nodes/h, 1584 values; max node-temperature difference 2.3494e-08 K. |
| BEST940_v293 | monthly Calc_H_m/Calc_C_m cached workbook equivalence | passed | True | Annual monthly-method heating 1854.509051 kWh and cooling 4467.274486 kWh reproduced with zero reported difference against cached workbook intermediates and Output_m consistency. |
| BEST900_v230 | input-only package execution against Clause 7.2 reference tables | failed | False | Input binding exists, but no xlsm workbook-equivalence source is available; v0.86 reference-table comparison failed and v0.87 records a reference/load-direction diagnostic. |
| BEST640 | hourly and monthly validation | pending | False | No cached xlsm output route has been validated yet. |
| multi_case_clause72 | final Clause 7.2 multi-case validation | pending | False | BEST600 and BEST940 workbook equivalence passed; BEST640 pending; BEST900 unresolved without xlsm output source. |
| legal_certification | legal/compliance certification | blocked | False | The package is an auditable implementation and validation artifact, not a legal certification. |

## Claim gates

| Claim gate | Allowed |
|---|---:|
| cached_xlsm_equivalence_for_best600_best940_claim_allowed | True |
| monthly_method_cached_xlsm_equivalence_for_best600_best940_claim_allowed | True |
| iso52016_as_hourly_zone_solver_architecture_claim_allowed | True |
| best900_clause72_pass_claim_allowed | False |
| best640_clause72_pass_claim_allowed | False |
| final_multi_case_clause72_validation_claim_allowed | False |
| whole_standard_fully_validated_claim_allowed | False |
| legal_certification_claim_allowed | False |

## Preprocessor contract scaffold

Solver role: `ISO 52016-1 hourly zone solver`

| Input block | Expected preprocessor | Unit basis | Status |
|---|---|---|---|
| hourly_climate | ISO 52010-1 | 8760 h or 9504 h series; degC, W/m2 by plane/orientation | schema_scaffold |
| opaque_element_thermal_properties | ISO 6946 and ISO 13786 | U W/(m2 K), R m2K/W, areal heat capacity J/(m2 K), layer/node properties | schema_scaffold |
| ground_boundary | ISO 13370 | monthly/hourly equivalent boundary temperatures or heat-transfer terms | schema_scaffold |
| transparent_elements | ISO 10077 and ISO 52022 | U W/(m2 K), g-value, frame/glazing/shading properties | schema_scaffold |
| use_profiles | EN 16798-1 and project schedules | hourly occupancy, internal gains W/m2, setpoints degC, ventilation m3/(h m2) | schema_scaffold |
| aggregate_heat_transfer | ISO 13789 where used | H coefficients W/K and audit metadata | schema_scaffold |

## Recommended next steps

- Freeze this validation state before further BEST640/BEST900 work.
- Create strict preprocessor input schemas for climate, envelope, ground, transparent elements, and schedules.
- Quarantine historical Code.txt routes as non-active validation metadata.
- Prepare a user-facing ISO 52016-1 hourly-zone-solver guide.
- Resume full Clause 7.2 multi-case validation later when additional output workbooks or accepted reference routes are available.
