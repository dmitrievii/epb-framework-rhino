# Implementation status — ISO 52016-1 package

Status after `v0.14_monthly_utilization_factors_clause_6_6_10`.

Implemented traceability rows include:

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_EQ_1 | 6.4.5 / Formula (1) / PDF page 64 | standard_core/unconditioned_zones.py::monthly_temperature_unconditioned_zone_c | tests/test_unconditioned_zones.py | not_reproducible_from_standard_alone | implemented | v0.4 implemented and unit-tested; no worked validation example in Clause 6.4.5. |
| ISO52016_EQ_2 | 6.4.5 / Formula (2) / PDF page 64 | standard_core/unconditioned_zones.py::adjustment_factor_unconditioned_zone | tests/test_unconditioned_zones.py | not_reproducible_from_standard_alone | implemented | v0.4 implemented and unit-tested; no worked validation example in Clause 6.4.5. |
| ISO52016_EQ_3 | 6.4.5 / Formula (3) / PDF page 64 | standard_core/unconditioned_zones.py::total_heat_transfer_unconditioned_zone_w_k | tests/test_unconditioned_zones.py | not_reproducible_from_standard_alone | implemented | v0.4 implemented and unit-tested; no worked validation example in Clause 6.4.5. |
| ISO52016_EQ_4 | 6.4.5 / Formula (4) / PDF page 64 | standard_core/unconditioned_zones.py::distribution_factors_adjacent_conditioned_zones | tests/test_unconditioned_zones.py | not_reproducible_from_standard_alone | implemented | v0.4 implemented and unit-tested; no worked validation example in Clause 6.4.5. |
| ISO52016_EQ_5 | 6.4.5 / Formula (5) / PDF page 64 | standard_core/unconditioned_zones.py::distribution_factors_adjacent_conditioned_zones | tests/test_unconditioned_zones.py | not_reproducible_from_standard_alone | implemented | v0.4 implemented and unit-tested; no worked validation example in Clause 6.4.5. |
| ISO52016_EQ_6 | 6.4.5 / Formula (6) / PDF page 65 | standard_core/unconditioned_zones.py::heat_transfer_to_external_with_default_ventilation_w_k | tests/test_unconditioned_zones.py | not_reproducible_from_standard_alone | implemented | v0.4 implemented and unit-tested; no worked validation example in Clause 6.4.5. |
| ISO52016_EQ_7 | 6.4.6 / Formula (7) / PDF page 66 | standard_core/residential_spatial_average.py::heating_setpoint_reduction_spatial_average_c | tests/test_residential_spatial_average.py | not_reproducible_from_standard_alone | implemented | v0.5 implemented and unit-tested; no worked validation example in Clause 6.4.6. |
| ISO52016_EQ_8 | 6.4.6 / Formula (8) / PDF page 66 | standard_core/residential_spatial_average.py::specific_heat_transfer_coefficient_residential_w_m2k | tests/test_residential_spatial_average.py | not_reproducible_from_standard_alone | implemented | v0.5 implemented and unit-tested; no worked validation example in Clause 6.4.6. |
| ISO52016_EQ_95 | 6.6.4 / Formula (95) / PDF page 110 | standard_core/monthly_energy.py::annual_heating_need_kwh | tests/test_monthly_energy.py | none_in_v0_8_standard_worked_example_not_available_for_partial_formula_block | implemented | Implemented and unit tested in v0.8. This partial monthly core accepts upstream terms explicitly; full monthly calculation dependencies remain unresolved. |
| ISO52016_EQ_96 | 6.6.4 / Formula (96) / PDF page 111 | standard_core/monthly_energy.py::monthly_heating_need_no_long_unoccupied_period_kwh | tests/test_monthly_energy.py | none_in_v0_8_standard_worked_example_not_available_for_partial_formula_block | implemented | Implemented and unit tested in v0.8. This partial monthly core accepts upstream terms explicitly; full monthly calculation dependencies remain unresolved. |
| ISO52016_EQ_97 | 6.6.4 / Formula (97) / PDF page 111 | standard_core/monthly_energy.py::monthly_heating_need_no_long_unoccupied_period_kwh | tests/test_monthly_energy.py | none_in_v0_8_standard_worked_example_not_available_for_partial_formula_block | implemented | Implemented and unit tested in v0.8. This partial monthly core accepts upstream terms explicitly; full monthly calculation dependencies remain unresolved. |
| ISO52016_EQ_98 | 6.6.4 / Formula (98) / PDF page 111 | standard_core/monthly_energy.py::monthly_heating_need_no_long_unoccupied_period_kwh | tests/test_monthly_energy.py | none_in_v0_8_standard_worked_example_not_available_for_partial_formula_block | implemented | Implemented and unit tested in v0.8. This partial monthly core accepts upstream terms explicitly; full monthly calculation dependencies remain unresolved. |
| ISO52016_EQ_99 | 6.6.4 / Formula (99) / PDF page 111 | standard_core/monthly_energy.py::annual_cooling_need_kwh | tests/test_monthly_energy.py | none_in_v0_8_standard_worked_example_not_available_for_partial_formula_block | implemented | Implemented and unit tested in v0.8. This partial monthly core accepts upstream terms explicitly; full monthly calculation dependencies remain unresolved. |
| ISO52016_EQ_100 | 6.6.4 / Formula (100) / PDF page 111 | standard_core/monthly_energy.py::monthly_cooling_need_no_long_unoccupied_period_kwh | tests/test_monthly_energy.py | none_in_v0_8_standard_worked_example_not_available_for_partial_formula_block | implemented | Implemented and unit tested in v0.8. This partial monthly core accepts upstream terms explicitly; full monthly calculation dependencies remain unresolved. |
| ISO52016_EQ_101 | 6.6.4 / Formula (101) / PDF page 111 | standard_core/monthly_energy.py::monthly_cooling_need_no_long_unoccupied_period_kwh | tests/test_monthly_energy.py | none_in_v0_8_standard_worked_example_not_available_for_partial_formula_block | implemented | Implemented and unit tested in v0.8. This partial monthly core accepts upstream terms explicitly; full monthly calculation dependencies remain unresolved. |
| ISO52016_EQ_102 | 6.6.4 / Formula (102) / PDF page 112 | standard_core/monthly_energy.py::total_heat_transfer_heating_kwh | tests/test_monthly_energy.py | none_in_v0_8_standard_worked_example_not_available_for_partial_formula_block | implemented | Implemented and unit tested in v0.8. This partial monthly core accepts upstream terms explicitly; full monthly calculation dependencies remain unresolved. |
| ISO52016_EQ_103 | 6.6.4 / Formula (103) / PDF page 112 | standard_core/monthly_energy.py::total_heat_transfer_cooling_kwh | tests/test_monthly_energy.py | none_in_v0_8_standard_worked_example_not_available_for_partial_formula_block | implemented | Implemented and unit tested in v0.8. This partial monthly core accepts upstream terms explicitly; full monthly calculation dependencies remain unresolved. |
| ISO52016_EQ_104 | 6.6.4 / Formula (104) / PDF page 112 | standard_core/monthly_energy.py::total_heat_gains_heating_kwh | tests/test_monthly_energy.py | none_in_v0_8_standard_worked_example_not_available_for_partial_formula_block | implemented | Implemented and unit tested in v0.8. This partial monthly core accepts upstream terms explicitly; full monthly calculation dependencies remain unresolved. |
| ISO52016_EQ_105 | 6.6.4 / Formula (105) / PDF page 112 | standard_core/monthly_energy.py::total_heat_gains_cooling_kwh | tests/test_monthly_energy.py | none_in_v0_8_standard_worked_example_not_available_for_partial_formula_block | implemented | Implemented and unit tested in v0.8. This partial monthly core accepts upstream terms explicitly; full monthly calculation dependencies remain unresolved. |
| ISO52016_EQ_113 | 6.6.6 / Formula (113) / ISO page 99 | standard_core/monthly_ventilation.py::monthly_ventilation_heat_transfer_kwh | tests/test_monthly_ventilation.py::test_monthly_ventilation_heat_transfer_equation_113_normal_boundary_and_sign | not_reproducible_from_standard_alone | implemented | v0.10 implemented and unit-tested; explicit W*h-to-kWh conversion documented. |
| ISO52016_EQ_114 | 6.6.6 / Formula (114) / ISO page 100 | standard_core/monthly_ventilation.py::ventilation_heat_transfer_coefficient_method_a_w_k | tests/test_monthly_ventilation.py::test_ventilation_heat_transfer_coefficient_method_a_equation_114 | not_reproducible_from_standard_alone | implemented | v0.10 implements Method A only; Method B remains external-reference-required. |
| ISO52016_EQ_115 | 6.6.6 / Formula (115) / ISO page 101 | standard_core/monthly_ventilation.py::temperature_adjustment_factor_ventilation | tests/test_monthly_ventilation.py::test_temperature_adjustment_factor_equation_115 | not_reproducible_from_standard_alone | implemented | v0.10 implemented and unit-tested, including undefined zero-denominator case. |
| ISO52016_EQ_116 | 6.6.6 / Formula (116) / ISO page 101 | standard_core/monthly_ventilation.py::temperature_adjustment_factor_unconditioned_zone_ventilation | tests/test_monthly_ventilation.py::test_unconditioned_zone_temperature_adjustment_factor_equation_116 | not_reproducible_from_standard_alone | implemented | v0.10 implemented and unit-tested; b_ztu input must come from Clause 6.4.5.4. |
| ISO52016_EQ_117 | 6.6.7 / Formula (117) / PDF page 118 | standard_core/monthly_internal_gains.py::overall_internal_heat_gains_without_unconditioned_zones_kwh | tests/test_monthly_internal_gains.py | none_in_v0_11 | implemented | Overall monthly internal gains without adjacent thermally unconditioned-zone contribution. |
| ISO52016_EQ_118 | 6.6.7 / Formula (118) / PDF page 118 | standard_core/monthly_internal_gains.py::overall_internal_heat_gains_with_unconditioned_zones_kwh | tests/test_monthly_internal_gains.py | none_in_v0_11 | implemented | Overall monthly internal gains including attributed adjacent unconditioned-zone gains. |
| ISO52016_EQ_119 | 6.6.7 / Formula (119) / PDF page 118 | standard_core/monthly_internal_gains.py::direct_internal_heat_gains_kwh | tests/test_monthly_internal_gains.py | none_in_v0_11 | implemented | Direct monthly internal gains from six specific gain source groups and useful floor area. |
| ISO52016_TBL_3 | 6.1.2 / Table 3 / PDF page 36 | data/table3_geometrical_output_data.json; standard_core/tables.py::get_geometrical_output_fields; standard_core/zoning.py::aggregate_thermal_zone_geometry | tests/test_tables.py; tests/test_zoning_geometry.py | none_in_v0_3 | implemented_as_data | Implemented geometry output metadata and aggregation precheck; no heat balance. |
| ISO52016_TBL_11 | 6.3.2 / Table 11 / PDF page 42 | data/table11_general_data_on_assessed_object_and_application.json; standard_core/tables.py::get_assessed_object_general_data_fields | tests/test_tables.py; tests/test_schemas.py | none_in_v0_3 | implemented_as_data | Implemented assessed-object/application identifiers as metadata. ISO 52000-1 lists are external. |
| ISO52016_TBL_12 | 6.3.3 / Table 12 / PDF page 42 | data/table12_geometrical_data_list.json; standard_core/tables.py::get_geometrical_input_fields; standard_core/zoning.py::SpaceGeometryInput | tests/test_tables.py; tests/test_zoning_geometry.py; tests/test_schemas.py | none_in_v0_3 | implemented_as_data | Implemented elementary-space area/volume metadata and geometry validation. |
| ISO52016_TBL_20 | 6.3.6 / Table 20 / PDF page 56 | standard_core/tables.py; data/table20_constants_and_physical_data.json | tests/test_tables.py::test_table20_constants_lookup; tests/test_tables.py::test_monthly_solar_declination_lookup | none_in_v0_2 | implemented_as_data | v0.2 implemented constants and monthly declination data as traceable package data. |
| ISO52016_TBL_A_4 | Annex A / Table A.4 / PDF page 153 | standard_core/tables.py::get_unconditioned_zone_choice_tables; data/annex_a_b_unconditioned_zone_choices.json | tests/test_tables.py | not_reproducible_from_standard_alone | implemented_as_data | v0.4 implemented as short metadata/default-choice data; defaults are not applied silently. |
| ISO52016_TBL_A_5 | Annex A / Table A.5 / PDF page 154 | standard_core/tables.py::get_unconditioned_zone_choice_tables; data/annex_a_b_unconditioned_zone_choices.json | tests/test_tables.py | not_reproducible_from_standard_alone | implemented_as_data | v0.4 implemented as short metadata/default-choice data; defaults are not applied silently. |
| ISO52016_TBL_A_6 | Annex A / Table A.6 / PDF page 154 | standard_core/tables.py::get_spatial_temperature_averaging_choice_tables; data/annex_a_b_spatial_temperature_averaging_choices.json | tests/test_tables.py | not_reproducible_from_standard_alone | implemented_as_data | v0.5 implemented as normalized Annex A/B choice/default metadata. Informative defaults are exposed but not applied silently. |
| ISO52016_TBL_A_7 | Annex A / Table A.7 / PDF page 154 | standard_core/tables.py; standard_core/thermal_coupling.py; data/annex_a_b_thermal_coupling_choices.json | tests/test_tables.py; tests/test_thermal_coupling.py | not_assigned_yet | implemented_as_data | Choice metadata and selection validation implemented; no silent national/default choice. |
| ISO52016_TBL_A_8 | Annex A / Table A.8 / PDF page 155 | standard_core/tables.py; standard_core/thermal_coupling.py; data/annex_a_b_thermal_coupling_choices.json | tests/test_tables.py; tests/test_thermal_coupling.py | not_assigned_yet | implemented_as_data | Coupling-property metadata and input validation implemented; Annex D solver not implemented. |
| ISO52016_TBL_A_27 | Annex A / Table A.27 / see 6.6.6.2 | data/annex_a_b_monthly_ventilation_choices.json; standard_core/tables.py::get_monthly_ventilation_choice_tables | tests/test_monthly_ventilation.py::test_monthly_ventilation_choice_tables | not_applicable | implemented_as_data | v0.10 compact method-choice metadata. |
| ISO52016_TBL_A_28 | Annex A / Table A.28 / see 6.6.6.2 | data/annex_a_b_monthly_ventilation_choices.json; standard_core/tables.py::get_monthly_ventilation_choice_tables | tests/test_monthly_ventilation.py::test_monthly_ventilation_choice_tables | not_applicable | implemented_as_data | v0.10 compact dynamics-factor template metadata. |
| ISO52016_TBL_B_4 | Annex B / Table B.4 / PDF page 170 | standard_core/tables.py::get_unconditioned_zone_choice_tables; data/annex_a_b_unconditioned_zone_choices.json | tests/test_tables.py | not_reproducible_from_standard_alone | implemented_as_data | v0.4 implemented as short metadata/default-choice data; defaults are not applied silently. |
| ISO52016_TBL_B_5 | Annex B / Table B.5 / PDF page 171 | standard_core/tables.py::get_unconditioned_zone_choice_tables; data/annex_a_b_unconditioned_zone_choices.json; standard_core/tables.py::get_table_b5_default_ventilation_contribution_factor | tests/test_tables.py | not_reproducible_from_standard_alone | implemented_as_data | v0.4 implemented as short metadata/default-choice data; defaults are not applied silently. |
| ISO52016_TBL_B_6 | Annex B / Table B.6 / PDF page 171 | standard_core/tables.py::get_spatial_temperature_averaging_choice_tables; data/annex_a_b_spatial_temperature_averaging_choices.json | tests/test_tables.py | not_reproducible_from_standard_alone | implemented_as_data | v0.5 implemented as normalized Annex A/B choice/default metadata. Informative defaults are exposed but not applied silently. |
| ISO52016_TBL_B_7 | Annex B / Table B.7 / PDF page 171 | standard_core/tables.py; data/annex_a_b_thermal_coupling_choices.json | tests/test_tables.py; tests/test_thermal_coupling.py | not_assigned_yet | implemented_as_data | Informative default selection exposed as data only. |
| ISO52016_TBL_B_8 | Annex B / Table B.8 / PDF page 172 | standard_core/tables.py; data/annex_a_b_thermal_coupling_choices.json | tests/test_tables.py; tests/test_thermal_coupling.py | not_assigned_yet | implemented_as_data | Metadata records that numeric default coupling properties are not available. |
| ISO52016_TBL_B_27 | Annex B / Table B.27 / see 6.6.6.2 | standard_core/tables.py::get_table_b27_default_monthly_ventilation_method | tests/test_monthly_ventilation.py::test_monthly_ventilation_choice_tables | not_applicable | implemented_as_data | v0.10 exposes informative Method A default; not applied silently. |
| ISO52016_TBL_B_28 | Annex B / Table B.28 / see 6.6.6.2 | standard_core/tables.py::get_table_b28_default_ventilation_dynamics_factor | tests/test_monthly_ventilation.py::test_monthly_ventilation_choice_tables | not_applicable | implemented_as_data | v0.10 exposes f_ve_dyn=1.0 informative default; not applied silently. |
| ISO52016_EQ_T20_AIR_DENSITY_ALTITUDE | 6.3.6 / Table 20 footnote b / PDF page 56 | standard_core/tables.py::air_density_at_altitude_kg_m3 | tests/test_tables.py::test_air_density_altitude_zero_boundary; tests/test_tables.py::test_air_density_altitude_normal_value; tests/test_tables.py::test_air_density_altitude_unit_sign_convention | not_reproducible_from_standard_alone | implemented | v0.2 implements the altitude-adjustment formula for air density from Table 20 footnote b. |
| ISO52016_PROC_6422_HIGHLY_VENTILATED_SPACE | 6.4.2.2 / Highly ventilated space criterion / PDF page 59 | standard_core/zoning.py::is_highly_ventilated_space | tests/test_zoning_geometry.py::test_highly_ventilated_space_threshold | none_in_v0_3 | implemented | Threshold helper for 3 dm3/(s*m2) permanent ventilation capacity. |
| ISO52016_PROC_6422_LARGE_OPENING_OUTDOOR | 6.4.2.2 / Large opening to outdoor air criterion / PDF page 59 | standard_core/zoning.py::has_large_opening_to_outdoor | tests/test_zoning_geometry.py::test_large_opening_to_outdoor_threshold | none_in_v0_3 | implemented | Threshold helper for 0.003 m2/m2 permanent outdoor opening ratio. |
| ISO52016_PROC_6424_LARGE_OPENING_BETWEEN_SPACES | 6.4.2.4 / Large openings between spaces / PDF page 59 | standard_core/zoning.py::has_large_opening_between_spaces | tests/test_zoning_geometry.py::test_large_opening_between_spaces_threshold | none_in_v0_3 | implemented | Threshold helper for 0.003 m2/m2 permanent indoor opening ratio. |
| ISO52016_PROC_6426_SIMILAR_THERMAL_CONDITIONS | 6.4.2.6 / Similar thermal conditions / PDF page 60 | standard_core/zoning.py::are_thermal_conditions_similar | tests/test_zoning_geometry.py::test_thermal_conditions_similarity_thresholds | none_in_v0_3 | implemented | Numerical helper for <4 K, <0.2 kg/kg, and <=3 h similarity criteria. |
| ISO52016_PROC_6428_GAIN_HETEROGENEITY_SPLIT | 6.4.2.8 / Gain heterogeneity split criterion / PDF page 61 | standard_core/zoning.py::should_split_for_gain_heterogeneity | tests/test_zoning_geometry.py::test_gain_heterogeneity_split_thresholds | none_in_v0_3 | implemented | Numerical helper for >3 factor split except below 15 W/m2 average. |
| ISO52016_PROC_6428_HEAT_CAPACITY_CLASS_SPLIT | 6.4.2.8 / Heat capacity class split criterion / PDF page 61 | standard_core/zoning.py::should_split_for_heat_capacity_class_difference | tests/test_zoning_geometry.py::test_heat_capacity_class_split_threshold | none_in_v0_3 | implemented | Numerical helper for >2 heat capacity class difference when cooling/temperature calculation is involved. |
| ISO52016_EQ_D_1_TR_INTERZONE_MONTHLY | Annex D.3 / Equation D.1 / PDF page 190 | standard_core/annex_d_thermal_coupling.py::monthly_interzone_transmission_heat_transfer_kwh | tests/test_annex_d_thermal_coupling.py | not_assigned_yet | implemented | Monthly inter-zone transmission term implemented as helper; output kWh. |
| ISO52016_EQ_D_1_VE_INTERZONE_MONTHLY | Annex D.3 / Equation D.1 / PDF page 190 | standard_core/annex_d_thermal_coupling.py::monthly_interzone_ventilation_heat_transfer_kwh | tests/test_annex_d_thermal_coupling.py | not_assigned_yet | implemented | Monthly inter-zone ventilation term implemented as helper; output kWh. |
| ISO52016_EQ_D_2_VENTILATION_COUPLING_Z_TO_Y | Annex D.4 / Equation D.2 / PDF page 191 | standard_core/annex_d_thermal_coupling.py::ventilation_heat_transfer_coefficient_w_k | tests/test_annex_d_thermal_coupling.py | not_assigned_yet | implemented | Directional ventilation coefficient implemented; direction supplied by caller. |
| ISO52016_EQ_D_3_VENTILATION_COUPLING_Y_TO_Z | Annex D.4 / Equation D.3 / PDF page 191 | standard_core/annex_d_thermal_coupling.py::ventilation_heat_transfer_coefficient_w_k | tests/test_annex_d_thermal_coupling.py | not_assigned_yet | implemented | Directional ventilation coefficient implemented; direction supplied by caller. |
| ISO52016_PROC_D_3_ITERATION_HELPERS | Annex D.3 / iterative procedure / PDF page 190 | standard_core/annex_d_thermal_coupling.py::initial_actual_mean_temperatures_from_setpoints_c; standard_core/annex_d_thermal_coupling.py::actual_mean_temperature_iteration_status | tests/test_annex_d_thermal_coupling.py | not_assigned_yet | implemented | Initial actual mean temperature and convergence helper only; no complete energy-need iteration. |
| ISO52016_EQ_106 | 6.6.5 / Formula (106) / ISO pages 97-98 | standard_core/monthly_transmission.py::monthly_transmission_heat_transfer_heating_kwh | tests/test_monthly_transmission.py::test_monthly_transmission_heating_equation_106_normal_boundary_and_sign | not_reproducible_from_standard_alone | implemented | v0.9 implemented and unit-tested; no standard worked example available in package scope. |
| ISO52016_EQ_107 | 6.6.5 / Formula (107) / ISO pages 97-98 | standard_core/monthly_transmission.py::monthly_transmission_heat_transfer_cooling_kwh | tests/test_monthly_transmission.py::test_monthly_transmission_cooling_equation_107_normal_boundary_and_sign | not_reproducible_from_standard_alone | implemented | v0.9 implemented and unit-tested; no standard worked example available in package scope. |
| ISO52016_EQ_108 | 6.6.5 / Formula (108) / ISO pages 97-98 | standard_core/monthly_transmission.py::monthly_transmission_coefficient_excluding_ground_w_k | tests/test_monthly_transmission.py::test_transmission_coefficient_excluding_ground_equation_108 | not_reproducible_from_standard_alone | implemented | v0.9 implemented and unit-tested; no standard worked example available in package scope. |
| ISO52016_EQ_109 | 6.6.5 / Formula (109) / ISO pages 97-98 | standard_core/monthly_transmission.py::element_transmission_to_outdoor_w_k | tests/test_monthly_transmission.py::test_element_transmission_to_outdoor_equation_109 | not_reproducible_from_standard_alone | implemented | v0.9 implemented and unit-tested; no standard worked example available in package scope. |
| ISO52016_EQ_110 | 6.6.5 / Formula (110) / ISO pages 97-98 | standard_core/monthly_transmission.py::element_transmission_to_external_unconditioned_w_k | tests/test_monthly_transmission.py::test_element_transmission_to_external_unconditioned_equation_110 | not_reproducible_from_standard_alone | implemented | v0.9 implemented and unit-tested; no standard worked example available in package scope. |
| ISO52016_EQ_111 | 6.6.5 / Formula (111) / ISO pages 97-98 | standard_core/monthly_transmission.py::element_transmission_to_internal_unconditioned_w_k | tests/test_monthly_transmission.py::test_element_transmission_to_internal_unconditioned_equation_111 | not_reproducible_from_standard_alone | implemented | v0.9 implemented and unit-tested; no standard worked example available in package scope. |
| ISO52016_EQ_112 | 6.6.5 / Formula (112) / ISO pages 97-98 | standard_core/monthly_transmission.py::thermal_bridges_heat_transfer_coefficient_w_k | tests/test_monthly_transmission.py::test_thermal_bridges_equation_112 | not_reproducible_from_standard_alone | implemented | v0.9 implemented and unit-tested; no standard worked example available in package scope. |
| ISO52016_PROC_667_AGGREGATED_MONTHLY_INPUT_DATA | 6.6.7.2 / Aggregated monthly input data procedure / PDF page 119 | standard_core/monthly_internal_gains.py::scale_repeating_subperiod_gain_kwh_m2 | tests/test_monthly_internal_gains.py | none_in_v0_11 | implemented | Scaling helper for repeated subperiod cumulative gain values; does not infer schedules. |

Remaining rows are explicitly tracked in the audit inventory as `not_yet_implemented` unless otherwise classified.

## v0.12 monthly solar heat gains

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_EQ_120 | 6.6.8 | `standard_core/monthly_solar_heat_gains.py::overall_solar_heat_gains_without_unconditioned_zones_kwh` | `tests/test_monthly_solar_heat_gains.py` | not_reproducible_from_standard_alone | implemented | Clause 6.6.8 solar helper equation implemented in v0.12. |
| ISO52016_EQ_121 | 6.6.8 | `standard_core/monthly_solar_heat_gains.py::overall_solar_heat_gains_with_unconditioned_zones_kwh` | `tests/test_monthly_solar_heat_gains.py` | not_reproducible_from_standard_alone | implemented | Clause 6.6.8 solar helper equation implemented in v0.12. |
| ISO52016_EQ_122 | 6.6.8 | `standard_core/monthly_solar_heat_gains.py::direct_solar_heat_gains_kwh` | `tests/test_monthly_solar_heat_gains.py` | not_reproducible_from_standard_alone | implemented | Clause 6.6.8 solar helper equation implemented in v0.12. |
| ISO52016_EQ_123 | 6.6.8 | `standard_core/monthly_solar_heat_gains.py::window_solar_heat_gain_kwh` | `tests/test_monthly_solar_heat_gains.py` | not_reproducible_from_standard_alone | implemented | Clause 6.6.8 solar helper equation implemented in v0.12. |
| ISO52016_EQ_124 | 6.6.8 | `standard_core/monthly_solar_heat_gains.py::opaque_solar_heat_gain_kwh` | `tests/test_monthly_solar_heat_gains.py` | not_reproducible_from_standard_alone | implemented | Clause 6.6.8 solar helper equation implemented in v0.12. |
| ISO52016_EQ_125 | 6.6.8 | `standard_core/monthly_solar_heat_gains.py::sky_radiation_heat_flow_kwh` | `tests/test_monthly_solar_heat_gains.py` | not_reproducible_from_standard_alone | implemented | Clause 6.6.8 solar helper equation implemented in v0.12. |
| ISO52016_TBL_A_29 | Annex A/B | `standard_core/monthly_solar_heat_gains.py` | `tests/test_monthly_solar_heat_gains.py` | not_applicable_table_data | implemented_as_data | Solar-gain data-sheet/default metadata exposed; no silent default application. |
| ISO52016_TBL_A_30 | Annex A/B | `standard_core/monthly_solar_heat_gains.py` | `tests/test_monthly_solar_heat_gains.py` | not_applicable_table_data | implemented_as_data | Solar-gain data-sheet/default metadata exposed; no silent default application. |
| ISO52016_TBL_A_31 | Annex A/B | `standard_core/monthly_solar_heat_gains.py` | `tests/test_monthly_solar_heat_gains.py` | not_applicable_table_data | implemented_as_data | Solar-gain data-sheet/default metadata exposed; no silent default application. |
| ISO52016_TBL_B_29 | Annex A/B | `standard_core/monthly_solar_heat_gains.py` | `tests/test_monthly_solar_heat_gains.py` | not_applicable_table_data | implemented_as_data | Solar-gain data-sheet/default metadata exposed; no silent default application. |
| ISO52016_TBL_B_30 | Annex A/B | `standard_core/monthly_solar_heat_gains.py` | `tests/test_monthly_solar_heat_gains.py` | not_applicable_table_data | implemented_as_data | Solar-gain data-sheet/default metadata exposed; no silent default application. |
| ISO52016_TBL_B_31 | Annex A/B | `standard_core/monthly_solar_heat_gains.py` | `tests/test_monthly_solar_heat_gains.py` | not_applicable_table_data | implemented_as_data | Solar-gain data-sheet/default metadata exposed; no silent default application. |

| ISO52016_EQ_126 | 6.6.9 Eq. (126) | standard_core/monthly_heat_capacity.py::detailed_internal_effective_heat_capacity_j_k | tests/test_monthly_heat_capacity.py | none_in_v0_13 | implemented | Detailed heat-capacity summation; ISO 13786 kappa input external. |
| ISO52016_TBL_21 | 6.6.9 Table 21 | standard_core/monthly_heat_capacity.py / data/clause669_monthly_internal_effective_heat_capacity.json | tests/test_monthly_heat_capacity.py | not_applicable_table_lookup | implemented_as_data | Simple method class values. |
| ISO52016_TBL_A_32/A_33/B_32/B_33 | Annex A/B heat-capacity choices | standard_core/monthly_heat_capacity.py / data/clause669_monthly_internal_effective_heat_capacity.json | tests/test_monthly_heat_capacity.py | not_applicable_metadata | implemented_as_data | Method choice and class specification metadata. |


## v0.14_monthly_utilization_factors_clause_6_6_10

- Added Clause 6.6.10 monthly utilization-factor helpers: heating gain utilization, cooling heat-transfer utilization, heat-balance ratios, numerical inertia parameters, zone time constants, and Annex A/B parameter metadata.
- This remains a precheck-level monthly implementation, not a complete ISO 52016-1 monthly model.


## v0.18_monthly_wrapper_clause_6_6_integrated_precheck

- Added Clause 6.6.11 monthly calculation-temperature and intermittency helpers.
- Implemented Equations (140)-(156) as isolated auditable functions where explicit upstream inputs are supplied.
- Added Annex A/B Tables A.36, A.37, B.36, and B.37 as method-choice metadata.
- No full monthly solver or M1-6/M1-13 schedule/weather preprocessing is implemented.


| ISO52016_EQ_157 | 6.6.12 Eq. (157) | `standard_core/monthly_overheating_indicator.py::annual_overheating_indicator_kh` | `tests/test_monthly_overheating_indicator.py` | none | implemented | v0.16 annual overheating indicator. |
| ISO52016_EQ_158 | 6.6.12 Eq. (158) | `standard_core/monthly_overheating_indicator.py::monthly_accumulated_overtemperature_kh` | `tests/test_monthly_overheating_indicator.py` | none | implemented | v0.16 monthly accumulated overtemperature. |


## v0.18 update — monthly season length and humidification/dehumidification

Implemented Clause 6.6.13 season-length helper procedures and Clause 6.6.14 Equations (159)–(161) as isolated monthly latent humidity helpers. Tables A.39–A.41 and B.39–B.41 are exposed as metadata/default lookup data. EPB M5-5, M7-1, M1-6, and M1-13 upstream routes remain outside the implemented scope.

| ISO52016_PROC_66_MONTHLY_INTEGRATED_PRECHECK | Clause 6.6.4-6.6.14 package wrapper | standard_core/monthly_wrapper.py::run_monthly_integrated_precheck_6_6 | tests/test_monthly_wrapper.py | none_in_v0_18 | implemented | One-month integrated precheck; no full monthly compliance claim. |

## v0.19_monthly_annual_loop_and_case_schema

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_PROC_66_MONTHLY_ANNUAL_LOOP_PRECHECK | Clause 6.6 package annual monthly-loop wrapper | `standard_core/monthly_annual_loop.py::run_monthly_annual_loop_6_6`; `data/clause66_monthly_annual_loop_case_schema.json` | `tests/test_monthly_annual_loop.py` | none_in_v0_19 | implemented | Twelve-month explicit monthly case runner; no full monthly compliance claim. |


## v0.20_monthly_input_builder_from_raw_zone_data_start

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_PROC_66_MONTHLY_RAW_ZONE_INPUT_BUILDER | Clause 6.6 package-level raw-zone input builder | `standard_core/monthly_input_builder.py::build_monthly_subresults_from_raw_zone_data`; `standard_core/monthly_input_builder.py::build_annual_monthly_subresults_from_raw_zone_data`; `data/clause66_monthly_raw_zone_input_builder.json` | `tests/test_monthly_input_builder.py` | none_in_v0_20 | implemented | Starts conversion from explicit raw monthly zone data to implemented Clause 6.6 helper-input dictionaries. No external EPB values or national choices are inferred. |


## v0.21 Annex E windows and special elements start

Added `standard_core/annex_e_windows.py` and `data/annex_e_windows_and_special_elements_start.json`. Implemented Equations E.1-E.11 and the E.3.4 conservative approximation as isolated helper functions. E.3.5 special elements are classified as `external_reference_required` because ISO 52016-1 does not provide normative procedures for these elements.


### v0.21 Annex E traceability additions

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_EQ_E1 | Annex E E.2.1 / Eq. E.1 | standard_core/annex_e_windows.py::window_frame_area_fraction | tests/test_annex_e_windows.py | not_reproducible_from_standard_alone | implemented | Frame area fraction from explicit areas. |
| ISO52016_EQ_E2 | Annex E E.2.1 / Eq. E.2 | standard_core/annex_e_windows.py::window_glazed_area_from_frame_fraction_m2 | tests/test_annex_e_windows.py | not_reproducible_from_standard_alone | implemented | Glazed area from explicit or explicitly selected frame fraction. |
| ISO52016_EQ_E3 | Annex E E.2.2.1 / Eq. E.3 | standard_core/annex_e_windows.py::corrected_g_value_non_scattering | tests/test_annex_e_windows.py | not_reproducible_from_standard_alone | implemented | Non-scattering g-value correction. |
| ISO52016_EQ_E4 | Annex E E.2.2.1 / Eq. E.4 | standard_core/annex_e_windows.py::corrected_g_value_scattering_or_blinds | tests/test_annex_e_windows.py | not_reproducible_from_standard_alone | implemented | Scattering/blind weighted g-value. |
| ISO52016_EQ_E5_E7 | Annex E E.3.2 / Eq. E.5/E.7 | standard_core/annex_e_windows.py::solar_reduction_factor_external_partition | tests/test_annex_e_windows.py | not_reproducible_from_standard_alone | implemented | Shared algebra for hourly/monthly reduction factor. |
| ISO52016_EQ_E6 | Annex E E.3.2.1 / Eq. E.6 | standard_core/annex_e_windows.py::hourly_solar_gain_unconditioned_zone_w | tests/test_annex_e_windows.py | not_reproducible_from_standard_alone | implemented | Hourly unconditioned-zone solar gain. |
| ISO52016_EQ_E8 | Annex E E.3.2.2 / Eq. E.8 | standard_core/annex_e_windows.py::monthly_solar_gain_unconditioned_zone_kwh | tests/test_annex_e_windows.py | not_reproducible_from_standard_alone | implemented | Monthly unconditioned-zone solar gain. |
| ISO52016_EQ_E9 | Annex E E.3.3 / Eq. E.9 | standard_core/annex_e_windows.py::gain_overestimation_reduction_factor_external_unconditioned_single | tests/test_annex_e_windows.py | not_reproducible_from_standard_alone | implemented | Gain overestimation factor for one adjacent conditioned zone. |
| ISO52016_EQ_E10 | Annex E E.3.3 / Eq. E.10 | standard_core/annex_e_windows.py::gain_overestimation_reduction_factor_external_unconditioned_multiple | tests/test_annex_e_windows.py | not_reproducible_from_standard_alone | implemented | Gain overestimation factor for multiple adjacent conditioned zones. |
| ISO52016_EQ_E11 | Annex E E.3.3 / Eq. E.11 | standard_core/annex_e_windows.py::gain_overestimation_reduction_factor_internal_unconditioned | tests/test_annex_e_windows.py | not_reproducible_from_standard_alone | implemented | Internal unconditioned-zone factor. |
| ISO52016_PROC_E34_CONSERVATIVE_APPROXIMATION | Annex E E.3.4 | standard_core/annex_e_windows.py::conservative_sunspace_monthly_solar_gains_kwh | tests/test_annex_e_windows.py | not_reproducible_from_standard_alone | implemented | Conservative approximation setting additional sunspace gains to zero. |
| ISO52016_PROC_E35_SPECIAL_ELEMENTS | Annex E E.3.5 | docs/limitations.md | reports/final_audit_report.md | not_reproducible_from_standard_alone | external_reference_required | ISO 52016-1 provides no normative calculation procedures for these special elements. |


## v0.23 Annex F solar shading reduction factors start

Implemented selected Annex F Method 1 helpers in `standard_core/annex_f_shading.py`; metadata in `data/annex_f_solar_shading_reduction_factors_start.json`; tests in `tests/test_annex_f_shading.py`. Method 2 is `external_reference_required`; F.7/F.8/F.9 monthly simple-shading correlations are implemented in v0.43 with explicit coefficient inputs; Method 2 remains `external_reference_required`.

## v0.23 Annex G dynamic transparent building-elements start

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_EQ_G1 | Annex G / Equation G.1 | standard_core/annex_g_dynamic.py::dynamic_u_value_monthly_weighted_w_m2k | tests/test_annex_g_dynamic.py | not_reproducible_from_standard_alone | implemented | Monthly dynamic U-value weighted by temperature difference. |
| ISO52016_EQ_G2 | Annex G / Equation G.2 | standard_core/annex_g_dynamic.py::dynamic_g_value_monthly_weighted | tests/test_annex_g_dynamic.py | not_reproducible_from_standard_alone | implemented | Monthly dynamic g-value weighted by total solar irradiance. |
| ISO52016_EQ_G3 | Annex G / Equation G.3 | standard_core/annex_g_dynamic.py::dynamic_solar_transmittance_monthly_weighted | tests/test_annex_g_dynamic.py | not_reproducible_from_standard_alone | implemented | Monthly dynamic solar transmittance weighted by total solar irradiance. |
| ISO52016_EQ_G4 | Annex G / Equation G.4 | standard_core/annex_g_dynamic.py::dynamic_visual_transmittance_monthly_weighted | tests/test_annex_g_dynamic.py | not_reproducible_from_standard_alone | implemented | Monthly dynamic visual transmittance weighted by daylight illuminance. |
| ISO52016_EQ_G5 | Annex G / Equation G.5 | standard_core/annex_g_dynamic.py::monthly_effective_u_value_window_with_shutter_w_m2k | tests/test_annex_g_dynamic.py | not_reproducible_from_standard_alone | implemented | Monthly effective U-value for a window with movable shutter. |
| ISO52016_EQ_G6 | Annex G / Equation G.6 | standard_core/annex_g_dynamic.py::monthly_effective_g_value_with_movable_shading | tests/test_annex_g_dynamic.py | not_reproducible_from_standard_alone | implemented | Monthly effective g-value for glazing with movable solar shading. |
| ISO52016_PROC_G_PRODUCT_PROPERTY_ROUTES | Annex G / G.2.1 | external standards | data/annex_g_dynamic_transparent_building_elements_start.json | external_reference_required | external_reference_required | Dynamic product properties remain external to this ISO 52016-1 package. |


## v0.25_hourly_load_control_clause_6_5_5_start

Added `standard_core/hourly_method.py` and `tests/test_hourly_method.py`. Implemented Clause 6.5 scaffold helpers for Equations (9)–(24), node-count precheck, hourly-to-monthly aggregation, annual aggregation, design load maxima, design supply-air moisture-content delta, state carry-forward, and the zero-load set-point branch. The full Clause 6.5.5 matrix solver remains not implemented.

## v0.25 hourly load-control Clause 6.5.5 start

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_EQ_25 | Clause 6.5.5.2 / Eq. (25) | `standard_core/hourly_load_control.py::select_required_operative_setpoint_c` | `tests/test_hourly_load_control.py` | not_reproducible_from_standard_alone | implemented | Selects heating/cooling operative set-point after free-floating branch. |
| ISO52016_EQ_26 | Clause 6.5.5.2 / Eq. (26) | `standard_core/hourly_load_control.py::upper_trial_load_w` | `tests/test_hourly_load_control.py` | not_reproducible_from_standard_alone | implemented | Uses explicit available power or explicit fallback specific load. |
| ISO52016_EQ_27 | Clause 6.5.5.2 / Eq. (27) | `standard_core/hourly_load_control.py::unrestricted_load_to_setpoint_w` | `tests/test_hourly_load_control.py` | not_reproducible_from_standard_alone | implemented | Interpolates unrestricted load from free-floating and upper-trial operative temperatures. |
| ISO52016_EQ_28-ISO52016_EQ_32 | Clause 6.5.5.2 / Eq. (28)-(32) | `standard_core/hourly_load_control.py` | `tests/test_hourly_load_control.py` | not_reproducible_from_standard_alone | implemented | Sufficient/insufficient available-power branches; node-state carry-forward is still delegated to the v0.24 helper. |
| ISO52016_EQ_33-ISO52016_EQ_34 | Clause 6.5.5.2 / Eq. (33)-(34) | `standard_core/hourly_load_control.py::split_combined_load_to_heating_cooling_w` | `tests/test_hourly_load_control.py` | not_reproducible_from_standard_alone | implemented | Splits combined signed load into non-negative heating/cooling output magnitudes. |
| ISO52016_EQ_35-ISO52016_EQ_36 | Clause 6.5.5.3 / Eq. (35)-(36) | `standard_core/hourly_load_control.py` | `tests/test_hourly_load_control.py` | not_reproducible_from_standard_alone | implemented | Operative and area-weighted mean radiant temperature helpers. |
| ISO52016_TBL_A_10 / ISO52016_TBL_B_10 | Annex A/B modelling choices | `data/clause655_hourly_load_control_start.json` | `tests/test_hourly_load_control.py` | not_applicable | implemented_as_data | Stored as short metadata only; no full copyrighted table body reproduced. |


## v0.27 hourly zone energy balance Clause 6.5.6

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_EQ_37 | Clause 6.5.6.1 / Eq. (37) | `standard_core/hourly_zone_energy_balance.py::validate_matrix_system_37; solve_matrix_system_37` | `tests/test_hourly_zone_energy_balance.py` | not_reproducible_from_standard_alone | implemented | Square matrix structural validation and dense solver for explicit assembled systems. |
| ISO52016_EQ_38 | Clause 6.5.6.2 / Eq. (38) | `standard_core/hourly_zone_energy_balance.py::assemble_zone_air_balance_equation_38; evaluate_zone_air_balance_residual_w` | `tests/test_hourly_zone_energy_balance.py` | not_reproducible_from_standard_alone | implemented | Thermal-zone air-node balance row assembly and residual evaluation. |
| ISO52016_PROC_HOURLY_ZONE_BALANCE_656_START | Clause 6.5.6 | `standard_core/hourly_zone_energy_balance.py::summarize_hourly_zone_energy_balance_6_5_6_start` | `tests/test_hourly_zone_energy_balance.py` | not_reproducible_from_standard_alone | implemented | Precheck wrapper; not a complete hourly solver. |
| ISO52016_TBL_A_11 / ISO52016_TBL_B_11 | Annex A/B convective fractions | `data/clause656_hourly_zone_energy_balance.json` | `tests/test_hourly_zone_energy_balance.py` | not_applicable | implemented_as_data | Exposed as short metadata/default values; defaults are not applied silently. |

## v0.27 — Clause 6.5.6.3 hourly building-element balance helpers

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_EQ_39 | 6.5.6.3.3 / Equation (39) | `standard_core/hourly_building_element_balance.py::assemble_internal_surface_node_balance_39` | `tests/test_hourly_building_element_balance.py` | not_reproducible_from_standard_alone | implemented | Local internal surface-node row assembly; full global matrix assembly remains future work. |
| ISO52016_EQ_40 | 6.5.6.3.4 / Equation (40) | `standard_core/hourly_building_element_balance.py::assemble_inside_node_balance_40` | `tests/test_hourly_building_element_balance.py` | not_reproducible_from_standard_alone | implemented | Local inside-node row assembly for opaque elements. |
| ISO52016_EQ_41 | 6.5.6.3.5 / Equation (41) | `standard_core/hourly_building_element_balance.py::assemble_external_surface_node_balance_41` | `tests/test_hourly_building_element_balance.py` | not_reproducible_from_standard_alone | implemented | Local external surface-node row assembly with explicit boundary, solar, and sky-radiation inputs. |
| ISO52016_EQ_42 | 6.5.6.3.6 / Equation (42) | `standard_core/hourly_building_element_balance.py::internal_partition_external_surface_parameters_42` | `tests/test_hourly_building_element_balance.py` | not_reproducible_from_standard_alone | implemented | Internal-partition external-side adiabatic parameter substitution. |
| ISO52016_TBL_A_12 | Annex A / Table A.12 | `data/clause6563_hourly_building_element_balance.json` | `tests/test_hourly_building_element_balance.py` | not_applicable | implemented_as_data | Metadata only; no choice is applied silently. |
| ISO52016_TBL_B_12 | Annex B / Table B.12 | `data/clause6563_hourly_building_element_balance.json` | `tests/test_hourly_building_element_balance.py` | not_applicable | implemented_as_data | Informative defaults exposed as metadata only. |

## v0.28 materials and boundary-condition input metadata

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_TBL_13 | Clause 6.3.4 / Table 13 | standard_core/materials_boundary_conditions.py; data/materials_and_boundary_conditions_tables_13_19.json | tests/test_materials_boundary_conditions.py | not_reproducible_from_standard_alone | implemented_as_data | Thermal-zone thermophysical input metadata only. |
| ISO52016_TBL_14 | Clause 6.3.4 / Table 14 | standard_core/materials_boundary_conditions.py; data/materials_and_boundary_conditions_tables_13_19.json | tests/test_materials_boundary_conditions.py | not_reproducible_from_standard_alone | implemented_as_data | Building-element input metadata only; product-property standards remain external unless separately implemented. |
| ISO52016_TBL_15 | Clause 6.3.4 / Table 15 | standard_core/materials_boundary_conditions.py; data/materials_and_boundary_conditions_tables_13_19.json | tests/test_materials_boundary_conditions.py | not_reproducible_from_standard_alone | implemented_as_data | External solar-shading input metadata only. |
| ISO52016_TBL_16 | Clause 6.3.5 / Table 16 | standard_core/materials_boundary_conditions.py; data/materials_and_boundary_conditions_tables_13_19.json | tests/test_materials_boundary_conditions.py | not_reproducible_from_standard_alone | implemented_as_data | Operating/use and system input metadata only. |
| ISO52016_TBL_17 | Clause 6.3.5 / Table 17 | standard_core/materials_boundary_conditions.py; data/materials_and_boundary_conditions_tables_13_19.json | tests/test_materials_boundary_conditions.py | not_reproducible_from_standard_alone | implemented_as_data | Climatic input metadata only. |
| ISO52016_TBL_18 | Clause 6.3.5 / Table 18 | standard_core/materials_boundary_conditions.py; data/materials_and_boundary_conditions_tables_13_19.json | tests/test_materials_boundary_conditions.py | not_reproducible_from_standard_alone | implemented_as_data | Internal gains and moisture-production input metadata only. |
| ISO52016_TBL_19 | Clause 6.3.5 / Table 19 | standard_core/materials_boundary_conditions.py; data/materials_and_boundary_conditions_tables_13_19.json | tests/test_materials_boundary_conditions.py | not_reproducible_from_standard_alone | implemented_as_data | Dynamic-element operating/boundary-condition metadata only. |

## v0.29 — Clause 6.5.7 hourly node properties

Implemented selected Clause 6.5.7 helpers in `standard_core/hourly_node_properties.py`:

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_EQ_43 | 6.5.7.2 / Eq. 43 | `opaque_node_conductances_43` | `tests/test_hourly_node_properties.py` | not_reproducible_from_standard_alone | implemented | Opaque node conductances from explicit thermal resistance. |
| ISO52016_EQ_44_TO_47B | 6.5.7.2 / Eq. 44-47b | `opaque_node_heat_capacities_44_to_47_j_m2k` | `tests/test_hourly_node_properties.py` | not_reproducible_from_standard_alone | implemented | Opaque node heat-capacity distribution for classes I/E/IE/D/M. |
| ISO52016_EQ_48 | 6.5.7.3 / Eq. 48 | `ground_node_conductances_48` | `tests/test_hourly_node_properties.py` | not_reproducible_from_standard_alone | implemented | Ground-coupled node conductances from explicit ground properties. |
| ISO52016_EQ_49 | 6.5.7.3 / Eq. 49 | `virtual_ground_combined_surface_conductance_49_w_m2k` | `tests/test_hourly_node_properties.py` | not_reproducible_from_standard_alone | implemented | Virtual ground layer combined conductance. |
| ISO52016_EQ_50A_TO_50F | 6.5.7.3 / Eq. 50a-50f | `ground_node_heat_capacities_50_j_m2k` | `tests/test_hourly_node_properties.py` | not_reproducible_from_standard_alone | implemented | Ground-coupled node heat-capacity distribution. |
| ISO52016_EQ_51 | 6.5.7.4 / Eq. 51 | `transparent_node_conductance_51_w_m2k` | `tests/test_hourly_node_properties.py` | not_reproducible_from_standard_alone | implemented | Transparent element node conductance. |
| ISO52016_EQ_52 | 6.5.7.4 / Eq. 52 | `transparent_node_heat_capacities_52_j_m2k` | `tests/test_hourly_node_properties.py` | not_reproducible_from_standard_alone | implemented | Transparent element node heat capacities. |
| ISO52016_TBL_A_13_TO_B_15 | Annex A/B Tables A.13-A.15 and B.13-B.15 | `data/clause657_hourly_node_properties.json` | `tests/test_hourly_node_properties.py` | not_reproducible_from_standard_alone | implemented_as_data | Class and category metadata exposed; defaults are not applied silently. |


## v0.31 — Clause 6.5.8 hourly thermal-transmission properties

Implemented selected Clause 6.5.8 helper equations in `standard_core/hourly_thermal_transmission.py` with tests in `tests/test_hourly_thermal_transmission.py`. The module converts explicit U-values to construction resistance, corrects resistance for Method 2 internal adjacent unconditioned zones, combines surface coefficients, and calculates linear thermal-bridge heat-transfer coefficients. ISO 13789, ISO 13370, and product-property routes remain external/explicit inputs; no national choices or Annex B defaults are applied silently.

## v0.31 hourly adjacent unconditioned-zone temperature helpers

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_EQ_58 | Clause 6.5.9, Eq. (58) | standard_core/hourly_adjacent_unconditioned_temperature.py::hourly_temperature_unconditioned_zone_unlimited_58_c | tests/test_hourly_adjacent_unconditioned_temperature.py | not_reproducible_from_standard_alone | implemented | Preliminary hourly adjacent unconditioned-zone temperature; upstream b, H and gains are explicit. |
| ISO52016_EQ_59 | Clause 6.5.9, Eq. (59) | standard_core/hourly_adjacent_unconditioned_temperature.py::hourly_temperature_unconditioned_zone_limited_59_c | tests/test_hourly_adjacent_unconditioned_temperature.py | not_reproducible_from_standard_alone | implemented | Applies the maximum-temperature cap using explicit c_ztu,h,max. |
| ISO52016_EQ_60 | Clause 6.5.9, Eq. (60) | standard_core/hourly_adjacent_unconditioned_temperature.py::direct_gains_unconditioned_zone_60_w | tests/test_hourly_adjacent_unconditioned_temperature.py | not_reproducible_from_standard_alone | implemented | Sums explicit internal and solar gains in the unconditioned zone. |
| ISO52016_TBL_A_16 | Annex A, Table A.16 | data/clause659_hourly_adjacent_unconditioned_zone_temperature.json | tests/test_hourly_adjacent_unconditioned_temperature.py | not_reproducible_from_standard_alone | implemented_as_data | Normative template metadata only. |
| ISO52016_TBL_B_16 | Annex B, Table B.16 | data/clause659_hourly_adjacent_unconditioned_zone_temperature.json | tests/test_hourly_adjacent_unconditioned_temperature.py | not_reproducible_from_standard_alone | implemented_as_data | Informative default exposed as data and not applied silently. |


## v0.33 Clause 6.5.10 hourly ventilation update

- Implemented Eq. (61) and Eq. (62) as isolated hourly ventilation heat-transfer coefficient helpers.
- Added supply-temperature branch selection for exterior air, external-type adjacent unconditioned-zone air, and explicit system-specific supply air.
- Added explicit dependency marker for supply-air moisture content; moisture balance is not implemented in this version and remains linked to Clause 6.5.14 / EPB M5-M7 routes.


| ISO52016_EQ_64 | Clause 6.5.12 / Equation (64) | `standard_core/hourly_internal_heat_gains.py::overall_internal_heat_gains_without_unconditioned_zones_64_w` | `tests/test_hourly_internal_heat_gains.py` | not_reproducible_from_standard_alone | implemented | Hourly internal gains without adjacent internal unconditioned-zone attribution. |
| ISO52016_EQ_65 | Clause 6.5.12 / Equation (65) | `standard_core/hourly_internal_heat_gains.py::overall_internal_heat_gains_with_unconditioned_zones_65_w` | `tests/test_hourly_internal_heat_gains.py` | not_reproducible_from_standard_alone | implemented | Adjacent-zone b/F/gain inputs remain explicit. |
| ISO52016_EQ_66 | Clause 6.5.12 / Equation (66) | `standard_core/hourly_internal_heat_gains.py::direct_internal_heat_gain_sources_66_w` | `tests/test_hourly_internal_heat_gains.py` | not_reproducible_from_standard_alone | implemented | Source terms from external EPB modules are not generated. |

## v0.35 hourly solar gains Clause 6.5.13

Added `standard_core/hourly_solar_gains.py` and `tests/test_hourly_solar_gains.py` for Equations (67)-(70), plus Annex A.18/A.19 and B.18/B.19 metadata in `data/clause6513_hourly_solar_gains.json`. This is a helper/precheck layer only; transparent-element g-values, tilted-plane irradiance, and shading factors remain explicit upstream inputs.


## v0.38 Clause 6.5.14 hourly moisture-content and latent-load helpers

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_EQ_71 | Clause 6.5.14 Eq. (71) | standard_core/hourly_moisture.py::humidification_moisture_load_71_kg_s | tests/test_hourly_moisture.py | not_reproducible_from_standard_alone | implemented | Explicit-input humidification load helper. |
| ISO52016_EQ_72 | Clause 6.5.14 Eq. (72) | standard_core/hourly_moisture.py::dehumidification_moisture_load_72_kg_s | tests/test_hourly_moisture.py | not_reproducible_from_standard_alone | implemented | Explicit-input dehumidification load helper. |
| ISO52016_EQ_73-83 | Clause 6.5.14 Eqs. (73)-(83) | standard_core/hourly_moisture.py | tests/test_hourly_moisture.py | not_reproducible_from_standard_alone | implemented | Set-point, saturation pressure, central supply-air, system-specific moisture, and latent-load helpers. |
| ISO52016_EQ_84 | Clause 6.5.14.3 Eq. (84) | standard_core/hourly_moisture.py::local_or_no_humidification_zone_moisture_content_84_kg_kg | tests/test_hourly_moisture.py | not_reproducible_from_standard_alone | implemented | Local/no humidification-dehumidification zone moisture-content helper with explicit local source/removal term. |
| ISO52016_TBL_A_20 / ISO52016_TBL_B_20 | Annex A/B Tables A.20/B.20 | data/clause6514_hourly_moisture_content_and_latent_heat_load.json | tests/test_hourly_moisture.py | not_reproducible_from_standard_alone | implemented_as_data | Short metadata only; no automatic default application. |

## v0.38 update — Clause 6.5.15 hourly key monthly data from hourly output

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_EQ_85 | 6.5.15 / Eq. (85) | standard_core/hourly_key_monthly_data.py::monthly_gain_utilization_factor_from_hourly_85 | tests/test_hourly_key_monthly_data.py | not_reproducible_from_standard_alone | implemented | Monthly heating gain utilization factor from upstream monthly heat quantities. |
| ISO52016_EQ_86 | 6.5.15 / Eq. (86) | standard_core/hourly_key_monthly_data.py::monthly_loss_utilization_factor_from_hourly_86 | tests/test_hourly_key_monthly_data.py | not_reproducible_from_standard_alone | implemented | Monthly cooling loss/heat-transfer utilization factor from upstream monthly heat quantities. |
| ISO52016_EQ_87 | 6.5.15 / Eq. (87) | standard_core/hourly_key_monthly_data.py::annual_heating_undersizing_87_kwh | tests/test_hourly_key_monthly_data.py | not_reproducible_from_standard_alone | implemented | Annual heating undersizing from explicit limited/unlimited hourly load series. |
| ISO52016_EQ_88 | 6.5.15 / Eq. (88) | standard_core/hourly_key_monthly_data.py::heating_undersizing_condition_88 | tests/test_hourly_key_monthly_data.py | not_reproducible_from_standard_alone | implemented | Heating undersizing threshold condition. |
| ISO52016_EQ_89 | 6.5.15 / Eq. (89) | standard_core/hourly_key_monthly_data.py::annual_cooling_undersizing_89_kwh | tests/test_hourly_key_monthly_data.py | not_reproducible_from_standard_alone | implemented | Annual cooling undersizing from explicit limited/unlimited hourly load series. |
| ISO52016_EQ_90 | 6.5.15 / Eq. (90) | standard_core/hourly_key_monthly_data.py::cooling_undersizing_condition_90 | tests/test_hourly_key_monthly_data.py | not_reproducible_from_standard_alone | implemented | Cooling undersizing threshold condition. |
| ISO52016_EQ_91 | 6.5.15 / Eq. (91) | standard_core/hourly_key_monthly_data.py::annual_accumulated_underheating_91_kh | tests/test_hourly_key_monthly_data.py | not_reproducible_from_standard_alone | implemented | Annual accumulated underheating from explicit hourly set-point and operative-temperature series. |
| ISO52016_EQ_92 | 6.5.15 / Eq. (92) | standard_core/hourly_key_monthly_data.py::underheating_condition_92 | tests/test_hourly_key_monthly_data.py | not_reproducible_from_standard_alone | implemented | Underheating threshold condition. |
| ISO52016_EQ_93 | 6.5.15 / Eq. (93) | standard_core/hourly_key_monthly_data.py::annual_accumulated_overheating_93_kh | tests/test_hourly_key_monthly_data.py | not_reproducible_from_standard_alone | implemented | Annual accumulated overheating from explicit hourly operative-temperature and cooling-set-point series. |
| ISO52016_EQ_94 | 6.5.15 / Eq. (94) | standard_core/hourly_key_monthly_data.py::overheating_condition_94 | tests/test_hourly_key_monthly_data.py | not_reproducible_from_standard_alone | implemented | Overheating threshold condition. |
| ISO52016_TBL_8 | 6.1.2 / Table 8 | data/clause6515_hourly_key_monthly_data_from_hourly_output.json | tests/test_hourly_key_monthly_data.py | not_reproducible_from_standard_alone | implemented_as_data | Short output metadata only; full copyrighted table text is not reproduced. |
| ISO52016_TBL_9 | 6.1.2 / Table 9 | data/clause6515_hourly_key_monthly_data_from_hourly_output.json | tests/test_hourly_key_monthly_data.py | not_reproducible_from_standard_alone | implemented_as_data | Short output metadata only; full copyrighted table text is not reproduced. |

## v0.39 update — Clause 7.1 quality-control calculation report

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_PROC_7_1_QUALITY_CONTROL_CALCULATION_REPORT | Clause 7.1 | `standard_core/quality_control_report.py::summarize_quality_control_calculation_report_7_1` | `tests/test_quality_control_report.py` | not_reproducible_from_standard_alone | implemented | Structural calculation-report wrapper and completeness summary. |
| ISO52016_PROC_7_1_2_ENERGY_NEED_REPORT | Clause 7.1.2 | `standard_core/quality_control_report.py::build_energy_need_calculation_report_7_1_2` | `tests/test_quality_control_report.py` | not_reproducible_from_standard_alone | implemented | Report/checklist structure for hourly/monthly energy-need reports from explicit supplied results. |
| ISO52016_PROC_7_1_3_INTERNAL_TEMPERATURE_REPORT | Clause 7.1.3 | `standard_core/quality_control_report.py::build_internal_temperature_calculation_report_7_1_3` | `tests/test_quality_control_report.py` | not_reproducible_from_standard_alone | implemented | Report/checklist structure for internal-temperature calculation inputs, time convention, and output availability. |
| ISO52016_PROC_7_1_4_DESIGN_LOAD_REPORT | Clause 7.1.4 | `standard_core/quality_control_report.py::build_design_load_calculation_report_7_1_4` | `tests/test_quality_control_report.py` | not_reproducible_from_standard_alone | implemented | Report/checklist structure for design heating/cooling load reporting. |

No numerical thermal result is generated by Clause 7.1 helpers. All numerical report values must be supplied explicitly from implemented audited functions or from documented external sources.


## v0.40 update — Clause 7.2 hourly method verification-case scaffold

- Added `standard_core/hourly_verification_cases.py`.
- Added `data/clause72_hourly_method_verification_cases_scaffold.json`.
- Added `tests/test_hourly_verification_cases.py`.
- Classified Tables 22–34 as verification-reference scaffold rows.
- Added non-runnable case scaffolds for case identifiers 600, 640, 900, 940, 600FF, and 900FF.
- Full Clause 7.2 execution remains `external_reference_required` until the full hourly solver, complete input tables, climate series, and complete reference outputs are available.

## v0.41 — Clause 7.3 alternative hourly-method validation hooks

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_PROC_7_3_METADATA | 7.3 | `standard_core/hourly_alternative_validation.py::load_hourly_alternative_validation_metadata` | `tests/test_hourly_alternative_validation.py` | external_reference_required_until_clause_7_2_execution | implemented | Metadata only. |
| ISO52016_PROC_7_3_ALLOWED_ALTERNATIVES | 7.3 | `standard_core/hourly_alternative_validation.py::get_allowed_alternative_methods_7_3` | `tests/test_hourly_alternative_validation.py` | external_reference_required_until_clause_7_2_execution | implemented | Lists the three alternative procedure classes. |
| ISO52016_PROC_7_3_ALTERNATIVE_METHOD_DECLARATION | 7.3 / Table A.10/B.10 | `standard_core/hourly_alternative_validation.py::build_alternative_method_declaration_7_3` | `tests/test_hourly_alternative_validation.py` | external_reference_required_until_clause_7_2_execution | implemented | Explicitly records standard vs alternative choices. |
| ISO52016_PROC_7_3_DEVIATION_REPORT_ROW | 7.3 | `standard_core/hourly_alternative_validation.py::report_alternative_method_deviation_7_3` | `tests/test_hourly_alternative_validation.py` | external_reference_required_until_clause_7_2_execution | implemented | Reports deviation from a Clause 7.2 reference value; no tolerance is invented. |
| ISO52016_PROC_7_3_ALTERNATIVE_VALIDATION_SUMMARY | 7.3 | `standard_core/hourly_alternative_validation.py::summarize_hourly_method_validation_alternative_procedures_7_3` | `tests/test_hourly_alternative_validation.py` | external_reference_required_until_clause_7_2_execution | implemented | Links alternatives to Clause 7.2 readiness and deviation rows. |

Clause 7.3 remains a reporting and readiness scaffold. It cannot prove alternative-method validity until the full Clause 6.5 hourly solver and executable Clause 7.2 verification cases are available.


## v0.42 Clause 8 compliance-check scaffold

Added `standard_core/compliance_check.py` and `data/clause8_compliance_check.json`. Clause 8 is implemented as metadata and reporting hooks for checking calculation-procedure applicability, correct application, assumptions, input-data correctness, and delegated EPB-standard checks. This is not legal certification and does not claim full implementation of ISO 52016-1.


## v0.43 Annex F/G unresolved-row closure

Implemented Annex F F.7a/F.7b monthly simple-overhang correlation, F.8/F.9 monthly simple side-fin correlation, Table F.1 right/left side-fin split lookup, and Annex G Method B approximation-route scaffold. These helpers use explicit inputs and do not silently apply Annex B defaults or national choices.


## v0.45_hourly_solver_integration_plan_clause_6_5

Closed the remaining non-Annex-F/G unresolved table metadata rows as concise metadata/routing records in `standard_core/table_metadata_closure.py` and `data/non_annex_f_g_table_metadata_closure.json`. This closure does not reproduce full table bodies, does not silently apply default/national choices, and does not convert the package into a full hourly solver.


## v0.45 Clause 6.5 hourly solver integration plan

Added a non-numerical integration plan for the future full hourly matrix solver. Existing helper equations remain isolated. Full solver execution, automatic hourly loads/temperatures, and Clause 7.2 verification remain blocked until the required solver artifacts are implemented.


## v0.49_hourly_solver_element_internal_surface_row_coefficients_clause_6_5_6_3

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_PROC_6_5_6_1_NODE_INDEX_ENTRIES | Clause 6.5.6.1 / Equation (37) | standard_core/hourly_state_vector.py::build_node_index_entries_37 | tests/test_hourly_state_vector.py | not_applicable_indexing_scaffold_only | implemented | Deterministic element-node and internal-air-temperature indexing. |
| ISO52016_PROC_6_5_6_1_STATE_VECTOR_LAYOUT | Clause 6.5.6.1 / Equation (37) | standard_core/hourly_state_vector.py::build_state_vector_layout_37 | tests/test_hourly_state_vector.py | not_applicable_indexing_scaffold_only | implemented | Defines state-vector length and required square matrix shape. |
| ISO52016_PROC_6_5_6_1_STATE_VECTOR_LAYOUT_VALIDATION | Clause 6.5.6.1 / Equation (37) | standard_core/hourly_state_vector.py::validate_state_vector_layout_37 | tests/test_hourly_state_vector.py | not_applicable_indexing_scaffold_only | implemented | Checks contiguous indices, air-temperature last, and n×n shape consistency. |

## v0.47 Matrix A / Vector B assembly scaffold

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_PROC_6_5_6_2_6_5_6_3_EMPTY_MATRIX | Clause 6.5.6.2/6.5.6.3 / Equation 37 | standard_core/hourly_matrix_assembly_scaffold.py::initialize_empty_matrix_assembly_37 | tests/test_hourly_matrix_assembly_scaffold.py | not_applicable_matrix_scaffold_only | implemented | Initializes Matrix A and Vector B containers from the v0.46 state-vector layout. |
| ISO52016_PROC_6_5_6_2_ZONE_AIR_ROW_SCAFFOLD | Clause 6.5.6.2 / Equation 38 | standard_core/hourly_matrix_assembly_scaffold.py::build_zone_air_balance_row_scaffold_38 | tests/test_hourly_matrix_assembly_scaffold.py | not_applicable_matrix_scaffold_only | implemented | Validates explicit zone-air balance row placeholders; does not derive full coefficients. |
| ISO52016_PROC_6_5_6_3_ELEMENT_ROW_SCAFFOLD | Clause 6.5.6.3 / Equations 39-42 | standard_core/hourly_matrix_assembly_scaffold.py::build_element_balance_row_scaffold_39_to_42 | tests/test_hourly_matrix_assembly_scaffold.py | not_applicable_matrix_scaffold_only | implemented | Validates explicit element row placeholders; does not derive full coefficients. |
| ISO52016_PROC_6_5_6_2_6_5_6_3_ASSEMBLE_ROWS | Clause 6.5.6.2/6.5.6.3 / Equations 37-42 | standard_core/hourly_matrix_assembly_scaffold.py::assemble_matrix_from_row_specs_37 | tests/test_hourly_matrix_assembly_scaffold.py | not_applicable_matrix_scaffold_only | implemented | Inserts caller-supplied rows into Matrix A and Vector B and reports missing rows. |
\n## v0.48 hourly solver zone-air balance row coefficients\n\nAdded Clause 6.5.6.2 Equation (38) state-vector-indexed zone-air balance row coefficient mapping. The helper inserts the air-node row into the existing Matrix A / Vector B scaffold using explicit inputs only. It does not assemble Equations (39)-(42), solve the hourly matrix, or run Clause 7.2 verification cases.\n

## v0.55_hourly_solver_linear_solution_clause_6_5_6_1

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_PROC_6_5_6_3_EQ40_INSIDE_NODE_INDEX_LOOKUP | Clause 6.5.6.3.4 / Equation 40 | standard_core/hourly_element_inside_node_coefficients.py::get_element_inside_node_state_vector_indices_40 | tests/test_hourly_element_inside_node_coefficients.py | not_reproducible_from_standard_alone | implemented | Resolves previous/current/next node indices for an inside construction node. |
| ISO52016_PROC_6_5_6_3_EQ40_BUILD_INSIDE_NODE_ROW_SPEC | Clause 6.5.6.3.4 / Equation 40 | standard_core/hourly_element_inside_node_coefficients.py::build_element_inside_node_matrix_row_spec_40 | tests/test_hourly_element_inside_node_coefficients.py | not_reproducible_from_standard_alone | implemented | Builds one Equation (40) MatrixAssemblyRowSpec. |
| ISO52016_PROC_6_5_6_3_EQ40_MATRIX_ASSEMBLY_SUMMARY | Clause 6.5.6.3.4 / Equation 40 | standard_core/hourly_element_inside_node_coefficients.py::summarize_hourly_solver_element_inside_node_row_coefficients_6_5_6_3 | tests/test_hourly_element_inside_node_coefficients.py | not_reproducible_from_standard_alone | implemented | Inserts one Equation (40) row into the partial Matrix A / Vector B scaffold. |

## v0.52 update — Clause 6.5.6.3 Equation (42)

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_PROC_6_5_6_3_EQ42_BUILD_OVERRIDE_ROW_SPEC | Clause 6.5.6.3.6 / Equation 42 | standard_core/hourly_internal_partition_external_surface_override.py::build_internal_partition_external_surface_override_matrix_row_spec_42 | tests/test_hourly_internal_partition_external_surface_override.py | not_reproducible_from_standard_alone | implemented | Internal-partition external-side override row mapped into the Equation (37) Matrix A / Vector B scaffold. |
| ISO52016_DATA_6_5_6_3_EQ42_OVERRIDE_METADATA | Clause 6.5.6.3.6 / Equation 42 | data/clause6563_internal_partition_external_surface_override.json | tests/test_hourly_internal_partition_external_surface_override.py | not_reproducible_from_standard_alone | implemented_as_data | Concise metadata only; no copyrighted formula body reproduced. |


## v0.53 — Clause 6.5.6.3 complete element-row-set assembly

Added `standard_core/hourly_complete_element_row_set.py` to assemble one Matrix A / Vector B row for every building-element node using the existing Equation (39), Equation (40), Equation (41), and Equation (42) row builders. The module validates complete element-node row coverage while explicitly keeping the internal-air row, Equation (37) solution, hourly time loop, and Clause 7.2 verification as unresolved release gates.

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_PROC_6_5_6_3_COMPLETE_ELEMENT_ROW_SPECS | Clause 6.5.6.3 / Eq. 39-42 | `standard_core/hourly_complete_element_row_set.py::build_complete_element_row_specs_39_to_42` | `tests/test_hourly_complete_element_row_set.py` | not_reproducible_from_standard_alone | implemented | Complete element-node row set only; no full hourly solver claim. |
| ISO52016_PROC_6_5_6_3_COMPLETE_ELEMENT_MATRIX_ASSEMBLY | Clause 6.5.6.3 / Eq. 39-42 into Eq. 37 scaffold | `standard_core/hourly_complete_element_row_set.py::assemble_complete_element_matrix_rows_39_to_42` | `tests/test_hourly_complete_element_row_set.py` | not_reproducible_from_standard_alone | implemented | Matrix A / Vector B element rows inserted; zone-air row remains separate. |
| ISO52016_DATA_6_5_6_3_COMPLETE_ELEMENT_ROW_SET_METADATA | Clause 6.5.6.3 metadata | `data/clause6563_complete_element_row_set.json` | `tests/test_hourly_complete_element_row_set.py` | not_reproducible_from_standard_alone | implemented_as_data | Concise metadata only; no copyrighted formula body reproduced. |

## v0.54 — Clause 6.5.6 full Matrix A / Vector B assembly

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_PROC_6_5_6_FULL_MATRIX_ROW_SPECS | Clause 6.5.6 / Equation 37 with rows 38-42 | standard_core/hourly_full_matrix_assembly.py::build_full_hourly_matrix_row_specs_38_to_42 | tests/test_hourly_full_matrix_assembly.py | not_reproducible_from_standard_alone | implemented | Builds complete row specs by combining Equation (38) with Equations (39)-(42). |
| ISO52016_PROC_6_5_6_FULL_MATRIX_ASSEMBLE | Clause 6.5.6 / Equation 37 | standard_core/hourly_full_matrix_assembly.py::assemble_full_hourly_matrix_37_38_to_42 | tests/test_hourly_full_matrix_assembly.py | not_reproducible_from_standard_alone | implemented | Assembles full Matrix A / Vector B row container for one time interval; no linear solve. |
| ISO52016_PROC_6_5_6_FULL_MATRIX_VALIDATE | Clause 6.5.6 / Equation 37 | standard_core/hourly_full_matrix_assembly.py::validate_full_hourly_matrix_assembly_37 | tests/test_hourly_full_matrix_assembly.py | not_reproducible_from_standard_alone | implemented | Requires complete row coverage and Equation (38) alignment with the internal-air unknown. |
| ISO52016_PROC_6_5_6_FULL_MATRIX_ASSEMBLY_SUMMARY | Clause 6.5.6 / Equation 37 | standard_core/hourly_full_matrix_assembly.py::summarize_hourly_solver_full_matrix_assembly_6_5_6 | tests/test_hourly_full_matrix_assembly.py | not_reproducible_from_standard_alone | implemented | Runner-facing full matrix assembly report; no hourly time loop or Clause 7.2 verification. |

Release gate: v0.54 produces a complete one-hour Matrix A / Vector B row container, but does not solve Equation (37), run the hourly time loop, perform heating/cooling load-control iteration, or execute Clause 7.2 verification cases.

## v0.55 — Clause 6.5.6.1 Equation (37) one-hour linear solution

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_PROC_6_5_6_1_EQ37_LINEAR_SOLVE | Clause 6.5.6.1 / Equation 37 | standard_core/hourly_linear_solution.py::solve_linear_system_37 | tests/test_hourly_linear_solution.py | not_reproducible_from_standard_alone | implemented | Solves one assembled Matrix A × Vector X = Vector B system only. |
| ISO52016_PROC_6_5_6_1_EQ37_LINEAR_VALIDATE | Clause 6.5.6.1 / Equation 37 | standard_core/hourly_linear_solution.py::validate_linear_solution_37 | tests/test_hourly_linear_solution.py | not_reproducible_from_standard_alone | implemented | Checks A × X − B residuals. |
| ISO52016_PROC_6_5_6_1_EQ37_LINEAR_SOLUTION_SUMMARY | Clause 6.5.6.1 / Equation 37 | standard_core/hourly_linear_solution.py::summarize_hourly_solver_linear_solution_6_5_6_1 | tests/test_hourly_linear_solution.py | not_reproducible_from_standard_alone | implemented | Runner-facing summary with explicit release gates. |

## v0.56 — Clause 6.5.5 / 6.5.6 single-step result extraction

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_PROC_6_5_5_4_INTERNAL_AIR_FROM_EQ37_SOLUTION | Clause 6.5.5.4 / Equation 37 solution route | `standard_core/hourly_single_step_result_extraction.py::extract_internal_air_temperature_from_solution_37_c` | `tests/test_hourly_single_step_result_extraction.py` | not_reproducible_from_standard_alone | implemented | Extracts internal air temperature from solved state vector. |
| ISO52016_PROC_6_5_5_5_INTERNAL_SURFACE_FROM_EQ37_SOLUTION | Clause 6.5.5.5 / Equation 37 solution route | `standard_core/hourly_single_step_result_extraction.py::extract_internal_surface_temperature_records_36` | `tests/test_hourly_single_step_result_extraction.py` | not_reproducible_from_standard_alone | implemented | Extracts internal surface node `pli = pln` for each element. |
| ISO52016_EQ_36_FROM_SOLVED_STATE_VECTOR | Clause 6.5.5.3 / Equation 36 | `standard_core/hourly_single_step_result_extraction.py::mean_radiant_temperature_from_surface_records_36_c` | `tests/test_hourly_single_step_result_extraction.py` | not_reproducible_from_standard_alone | implemented | Computes area-weighted mean radiant temperature from solved surface nodes. |
| ISO52016_EQ_35_FROM_SOLVED_STATE_VECTOR | Clause 6.5.5.3 / Equation 35 | `standard_core/hourly_single_step_result_extraction.py::operative_temperature_from_air_and_radiant_35_c` | `tests/test_hourly_single_step_result_extraction.py` | not_reproducible_from_standard_alone | implemented | Computes operative temperature from internal air and mean radiant temperatures. |

Release gate: v0.56 reports one-hour temperatures only. It does not run the hourly time loop, perform load-control iteration, or execute Clause 7.2 verification cases.


## v0.57 hourly time-loop scaffold

Implemented `standard_core/hourly_time_loop_scaffold.py` as a controlled scaffold for Clauses 6.5.4, 6.5.5 and 6.5.6. It connects explicit pre-solved one-hour Equation (37) states to v0.56 single-step result extraction and records state-vector carry-forward checks. It does not reassemble Matrix A / Vector B from carried state, perform load-control iteration, run an annual driver, or verify Clause 7.2 cases.


## v0.58 dynamic previous-state matrix reassembly

Implemented `standard_core/hourly_dynamic_previous_state_reassembly.py` to inject the carried Equation (37) state vector from hour `t-Δt` into next-hour previous-temperature fields, reassemble Matrix A / Vector B, optionally solve Equation (37), and carry the solved state forward. Load-control iteration, annual/monthly postprocessing, and Clause 7.2 verification remain blocked.


## v0.59 hourly solver load-control iteration

Added Clause 6.5.5 load-control iteration around the dynamic Equation (37) one-hour matrix solve. The module performs free-floating, upper-trial, unrestricted-load, sufficient/insufficient-power, final actual-state, and state-carry-forward branches. Annual/monthly energy-need postprocessing and Clause 7.2 verification remain separate release gates.


## v0.60 hourly energy-need postprocessing

Added `standard_core/hourly_energy_need_postprocessing.py` for Clause 6.5.4.2 / 6.5.15 postprocessing of controlled hourly sensible heating and cooling load outputs into hourly, monthly, and annual sensible energy needs. The module uses explicit W × h / 1000 conversion, explicit `month_index_series`, and does not infer calendars or apply national/default choices silently. Clause 7.2 verification remains a separate release gate.

## v0.61 Clause 7.2 verification-case input package

Added a structured input/reference manifest for the Clause 7.2 hourly verification cases. It prepares case manifests, source-status flags, reference-output requirements, explicit tolerance-policy handling, readiness blockers, and report writing. It does not reproduce full copyrighted tables and does not claim runnable Clause 7.2 verification until all external reference data and solver execution gates are satisfied.

## v0.62 — Clause 7.2 verification input/reference table digitization

| audit_id | standard_reference | implemented_function_or_data_file | test_file | validation_case | status | comments |
|---|---|---|---|---|---|---|
| ISO52016_DATA_7_2_TABLES_23_26_28_34_DIGITIZED | Clause 7.2 Tables 23-26 and 28-34 | `data/clause72_reference_tables_23_26_28_34_digitization.json` | `tests/test_hourly_verification_reference_digitization.py` | clause_7_2_digitized_reference_tables_only | implemented_as_data | Numerical input/reference data digitized; no end-to-end verification claim. |
| ISO52016_PROC_7_2_CASE_REFERENCE_DATASET | Clause 7.2 Tables 28-34 | `standard_core/hourly_verification_reference_digitization.py::build_clause72_case_reference_dataset` | `tests/test_hourly_verification_reference_digitization.py` | clause_7_2_digitized_reference_tables_only | implemented | Builds per-case reference-output datasets for 600, 640, 900, 940, 600FF, and 900FF. |
| ISO52016_PROC_7_2_DIGITIZED_REFERENCE_COMPARISON | Clause 7.2 Tables 28-34 | `standard_core/hourly_verification_reference_digitization.py::compare_calculated_metric_to_digitized_reference_7_2` | `tests/test_hourly_verification_reference_digitization.py` | clause_7_2_digitized_reference_tables_only | implemented | Compares one calculated metric to a digitized reference value with explicit tolerance. |


## v0.63 update

Added `standard_core/hourly_verification_runner_check.py` to compare supplied Clause 7.2 solver outputs against digitized Tables 28-34 with explicit tolerances. This is a runner check, not a final all-case verification claim or legal certification.


## v0.66 note

Added Clause 7.2 case 600 full-year hourly input-route checks. This validates explicit 8760-hour input availability and verification-day slicing only; final Clause 7.2 verification is not claimed.
