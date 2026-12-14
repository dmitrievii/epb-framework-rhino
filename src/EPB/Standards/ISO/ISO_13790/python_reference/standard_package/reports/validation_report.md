# ISO 13790:2008 validation report
## Implementation coverage
- Equation inventory rows: 154
- Implemented equation rows / helpers: 153 direct inventory rows plus Annex J helper arithmetic
- Not implemented equation rows: 1

This package is an audit-driven implementation scaffold. It now includes all audited non-header ISO 13790 equation/table inventory rows as implemented or explicitly classified no-code, plus the EN 15265 Case 6 hourly climate-data integration path for Annex J simple-hourly reproduction.

## Clause 6 boundaries, zones and area handling
- Clause 6 equations implemented: 2/2 (1--2)
- Clause 6 tables implemented as Python data: 0/0
- Deterministic Clause 6 checks passing: 7/7

| Check | Pass |
|---|---:|
| eq_1_area_weighted_heating_setpoint | True |
| eq_2_area_weighted_cooling_setpoint | True |
| single_zone_criteria_pass | True |
| decision_single_zone | True |
| area_partition_consistent | True |
| decision_coupled_route_to_annex_b | True |
| uncoupled_zone_sum | True |

## Clause 7 building energy need procedure
- Clause 7 completion equations implemented: 8/8 (4, 6, 10--15)
- Clause 7 tables implemented as Python data: 1/1 (Table 3)
- Deterministic Clause 7 checks passing: 15/15

| Check | Pass |
|---|---:|
| table_3_routes_monthly_to_7_2_1_7_4_7_3 | True |
| continuous_heating_path_uses_transfer_gains_and_utilization | True |
| continuous_cooling_path_uses_gains_transfer_and_utilization | True |
| eq_4_dispatches_intermitent_heating_need | True |
| eq_6_dispatches_intermitent_cooling_need | True |
| eq_11_heating_fraction_method_a | True |
| eq_14_cooling_fraction_method_a | True |
| eq_10_heating_length_sums_fractions | True |
| eq_13_cooling_length_sums_fractions | True |
| eq_12_heating_limit | True |
| eq_15_cooling_inverse_limit | True |
| method_b_heating_fractions_are_valid | True |
| method_b_cooling_fractions_are_valid | True |
| simple_hourly_season_threshold_detects_high_average | True |
| two_step_system_interaction_changes_final_needs | True |

## Clause 8 heat transfer by transmission
- Clause 8 equations implemented: 4/4 (16--19)
- Clause 8 tables implemented as Python data: 1/1 (Table 4)
- Deterministic Clause 8 checks passing: 9/9

| Check | Pass |
|---|---:|
| table_4_monthly_route | True |
| table_4_simple_hourly_no_qtr | True |
| eq_16_mj | True |
| eq_16_kwh_wrapper | True |
| eq_17_sum | True |
| eq_18_terms | True |
| eq_19_weighted_shutter_u | True |
| simple_hourly_shutter_selection | True |
| path_bundle | True |

## Clause 9 heat transfer by ventilation
- Clause 9 equations implemented: 14/14 (20--33)
- Clause 9 tables implemented as Python data: 1/1 (Table 5)
- Deterministic Clause 9 checks passing: 18/18

| Check | Pass |
|---|---:|
| table_5_monthly_route | True |
| table_5_simple_hourly_no_qve | True |
| eq_20_mj | True |
| eq_20_kwh_wrapper | True |
| eq_21_adjusted_hve | True |
| eq_22_time_average_airflow | True |
| eq_23_default_bve | True |
| eq_24_sunspace_bve | True |
| eq_25_eta_from_bve | True |
| eq_26_adjacent_building_bve | True |
| eq_27_hru_bve | True |
| eq_28_hru_efficiency | True |
| eq_29_combined_efficiency | True |
| eq_30_preheat_precool_bve | True |
| eq_31_preheat_energy | True |
| eq_32_precool_energy | True |
| eq_33_extra_airflow | True |
| ventilation_bundle | True |

## Clause 10 internal heat gains
- Clause 10 equations implemented: 6/6 (34--39)
- Clause 10 tables implemented as Python data: 1/1 (Table 6)
- Deterministic Clause 10 checks passing: 14/14

| Check | Pass |
|---|---:|
| table_6_monthly_route | True |
| table_6_simple_hourly_route | True |
| table_6_detailed_no_overall | True |
| clause_10_3_categories | True |
| eq_34_monthly_mj | True |
| eq_34_kwh_wrapper | True |
| eq_35_hourly_phi | True |
| eq_36_average_phi | True |
| unconditioned_source_floor_area_split | True |
| bundle_q_int | True |
| negative_heat_sink_allowed | True |
| eq_38_hot_water_circulation | True |
| eq_37_water_and_sewage_losses | True |
| eq_39_hvac_recoverable_losses | True |

## Clause 11 solar heat gains
- Clause 11 equations implemented: 12/12 (40--51)
- Clause 11 tables implemented as Python data: 1/1 (Table 7)
- Deterministic Clause 11 checks passing: 21/21

| Check | Pass |
|---|---:|
| table_7_monthly_route | True |
| table_7_simple_hourly_route | True |
| table_7_detailed_no_overall | True |
| eq_40_monthly_mj | True |
| eq_40_kwh_wrapper | True |
| eq_41_hourly_phi | True |
| eq_42_average_phi | True |
| eq_43_element_phi | True |
| eq_44_glazed_area | True |
| eq_45_opaque_area | True |
| eq_46_sky_radiation | True |
| eq_47_non_scattering_g | True |
| eq_48_weighted_g | True |
| eq_49_movable_shading_factor | True |
| eq_50_external_shading_factor | True |
| eq_51_radiative_coefficient | True |
| clause_11_4_6_approx_hr | True |
| unconditioned_solar_source_floor_area_split | True |
| bundle_q_sol | True |
| element_bundle_phi | True |
| negative_solar_net_allowed | True |

## Clause 12 dynamic parameters
- Clause 12 equations implemented: 15/15 (52--66)
- Clause 12 tables implemented as Python data: 5/5 (Tables 8--12)
- Deterministic Clause 12 checks passing: 11/11

| Check | Pass |
|---|---:|
| table_8_dynamic_procedure_present | True |
| table_9_heating_monthly_defaults | True |
| table_10_cooling_seasonal_defaults | True |
| table_11_max_thickness | True |
| table_12_heavy_defaults | True |
| eq_55_56_and_heating_eta | True |
| eq_60_61_and_cooling_eta | True |
| eq_62_time_constant | True |
| table_12_to_5r1c_bundle | True |
| monthly_heating_path | True |
| monthly_cooling_path | True |

## Clause 13 indoor conditions
- Clause 13 equations implemented: 6/6 (67--72)
- Clause 13 tables implemented as Python data: 1/1 (Table 13)
- Deterministic Clause 13 checks passing: 16/16

| Check | Pass |
|---|---:|
| table_13_monthly_unoccupied_route | True |
| table_13_simple_hourly_complicated_route | True |
| time_average_setpoint_mode_a | True |
| quasi_continuous_mode_a_by_temperature | True |
| quasi_continuous_mode_a_by_time_constant | True |
| quasi_continuous_mode_b_by_time_constant | True |
| eq_68_heating_reduction_factor | True |
| eq_67_heating_need_intermittent | True |
| eq_70_cooling_reduction_factor | True |
| eq_69_cooling_need_intermittent | True |
| eq_71_unoccupied_heating_linear_interpolation | True |
| eq_72_unoccupied_cooling_linear_interpolation | True |
| intermittency_lower_bound_heating | True |
| intermittency_upper_bound_heating | True |
| intermittency_lower_bound_cooling | True |
| setpoint_choice_source | True |

## Clause 14 energy use for space heating and cooling
- Clause 14 equations implemented: 6/6 (73--78)
- Clause 14 tables implemented as Python data: 1/1 (Table 14)
- Deterministic Clause 14 checks passing: 12/12

| Check | Pass |
|---|---:|
| eq_73_zone_annual_sums | True |
| eq_74_cluster_sums | True |
| eq_75_system_efficiency | True |
| eq_76_pre_heating | True |
| eq_77_pre_cooling | True |
| eq_78_preferential_split | True |
| operation_period_auxiliary_energy | True |
| option_b_system_energy_use | True |
| option_a_thermal_loss_difference | True |
| seasonal_fixed_to_actual_ratio | True |
| table_14_rows_and_carriers | True |
| table_14_merge_clusters | True |

## Clause 15 report
- Clause 15 equations implemented: 0/0 (Clause 15 has no numbered equations)
- Clause 15 tables implemented as Python data: 0/0
- Deterministic Clause 15 checks passing: 7/7

| Check | Pass |
|---|---:|
| valid_example_payload_passes | True |
| invalid_input_payload_fails | True |
| monthly_required_heating_fields_count | True |
| dynamic_required_fields_count | True |
| dynamic_heat_transfer_case1_decomposition | True |
| dynamic_gains_case2_case3_decomposition | True |
| markdown_renderer_contains_clause_15_title | True |

## Annex A parallel routes in normative references
- Annex A equations implemented: 0/0 (Annex A has no numbered equations)
- Annex A tables implemented as Python data: 1/1 (Table A.1)
- Deterministic Annex A checks passing: 8/8

| Check | Pass |
|---|---:|
| table_a1_has_expected_route_count | True |
| glazing_cen_route_en_673 | True |
| glazing_elsewhere_route_iso_10292 | True |
| solar_non_scattering_cen_route_en_410 | True |
| cen_route_map_contains_14_3_system_loss_rows | True |
| cen_indispensable_document_list_complete | True |
| en_iso_variant_rule_prefers_en_iso_in_cen | True |
| en_iso_variant_rule_returns_iso_elsewhere | True |

## Annex B multi-zone calculation with thermal coupling
- Annex B equations implemented: 4/4 (B.1--B.4)
- Annex B tables implemented as Python data: 0/0
- Deterministic Annex B checks passing: 10/10

| Check | Pass |
|---|---:|
| annex_b2_equivalent_surface_temperature | True |
| annex_b2_equivalent_mass_temperature | True |
| annex_b2_augmented_conductances | True |
| annex_b_airflow_instruction_one_way | True |
| annex_b_airflow_instruction_merge | True |
| eq_b1_heating_actual_mean_temperature | True |
| eq_b2_cooling_actual_mean_temperature | True |
| interzone_monthly_transfer | True |
| eq_b3_b4_ventilation_coefficients | True |
| annex_b_monthly_iteration_controller | True |

## Annex D alternative monthly cooling formulation
- Annex D equations implemented: 2/2 (D.1--D.2)
- Annex D tables implemented as Python data: 0/0
- Deterministic Annex D checks passing: 6/6

| Check | Pass |
|---|---:|
| eq_d1_non_negative_cooling_need | True |
| eq_d2_loss_to_gain_conversion | True |
| inverse_gain_to_loss_conversion | True |
| alternative_equals_loss_formulation | True |
| annex_d4_analogue_of_heating_gain_factor | True |
| complete_annex_d_path | True |

## Annex E heat transfer and solar heat gains of special elements
- Annex E equations implemented: 21/21 (E.1--E.21)
- Annex E tables implemented as Python data: 2/2 (Tables E.1--E.2)
- Deterministic Annex E checks passing: 13/13

| Check | Pass |
|---|---:|
| table_e1_coefficient_s_january | True |
| table_e2_heavy_shielding | True |
| eq_e1_e2_e3_sunspace_path | True |
| eq_e4_frame_fraction | True |
| eq_e5_transmittances | True |
| eq_e6_e7_g_values | True |
| eq_e8_collecting_area | True |
| eq_e9_to_e14_solar_wall_heat_transfer | True |
| eq_e16_e17 | True |
| eq_e15_e18_solar_wall_collecting_areas | True |
| eq_e19_efficiency | True |
| eq_e20_e21_ventilated_envelope_collecting_areas | True |
| bundle_consistency | True |

## Annex F climate-related data
- Annex F equations implemented: 0/0 (Annex F has no numbered equations)
- Annex F tables implemented as Python data: 1/1 (Table F.1)
- Deterministic Annex F checks passing: 9/9

| Check | Pass |
|---|---:|
| table_f1_january_period | True |
| table_f1_february_period | True |
| table_f1_30_day_month_period | True |
| table_f1_year_period | True |
| season_period_from_days | True |
| month_slices_sum_to_8760 | True |
| monthly_means_from_hourly | True |
| hourly_record_validation_and_monthly_aggregation | True |
| required_data_contracts_present | True |

## Annex G simplified methods and standard input data
- Annex G equations implemented: 7/7 (G.1--G.7)
- Annex G tables implemented as Python data: 12/12 (Tables G.1--G.12)
- Deterministic Annex G checks passing: 19/19

| Check | Pass |
|---|---:|
| eq_g_1_and_table_g1_low_u | True |
| eq_g_1_and_table_g1_mid_u | True |
| eq_g_1_and_table_g1_high_u | True |
| nocturnal_fshut_ratio | True |
| g3_extra_ventilation_defaults | True |
| table_g2_glazing | True |
| table_g3_curtain | True |
| movable_shading_threshold | True |
| weighted_fwith | True |
| table_g4_lookup | True |
| eq_g_2 | True |
| eq_g_3 | True |
| eq_g_4_g5 | True |
| eq_g_6 | True |
| tables_g5_g6_g7 | True |
| tables_g8_g9 | True |
| tables_g10_g11 | True |
| table_g12 | True |
| eq_g_7 | True |

## Annex I utilization-factor derivations
- Annex I equations implemented: 28/28 (I.1--I.28)
- Annex I tables implemented as Python data: 0/0
- Deterministic Annex I checks passing: 20/20

| Check | Pass |
|---|---:|
| eq_i1_reduced_heating_need | True |
| eq_i2_reduced_cooling_need | True |
| eq_i3_total_heat_transfer_two_forms | True |
| eq_i4_total_heat_gains | True |
| eq_i5_i6_i7_full_balances | True |
| eq_i8_black_box_heat_transfer | True |
| eq_i9_black_box_heat_gains | True |
| eq_i10_i11_utilization_from_simulation | True |
| eq_i12_heat_balance_ratios | True |
| eq_i13_i14_seasonal_conversion | True |
| eq_i15_heating_season_condition | True |
| eq_i16_cooling_season_condition | True |
| eq_i18_overtemperature | True |
| eq_i19_i20_relative_overtemperature | True |
| eq_i21_eq_i23_extra_heat_transfer_consistency | True |
| eq_i22_real_balance | True |
| eq_i24_i25_relative_overtemperature | True |
| eq_i26_overtemperature_from_non_utilized_gains | True |
| eq_i27_utilization_heating_need | True |
| eq_i28_degree_day_method | True |

## Annex H accuracy of the method
- Annex H equations implemented: 0/0 (Annex H has no numbered equations)
- Annex H tables implemented as Python data: 1/1 (Table H.1)
- Deterministic Annex H checks passing: 12/12

| Check | Pass |
|---|---:|
| quality_aspect_count | True |
| table_h1_heating_paris | True |
| table_h1_cooling_rome | True |
| one_third_error_analysis_trigger | True |
| regulatory_input_suppresses_error_analysis | True |
| gamma_075_uncertainty_range | True |
| measured_energy_ratio_inside_range | True |
| measured_energy_ratio_outside_range | True |
| regulatory_quality_aspects | True |
| monthly_validation_scope_has_table_h1 | True |
| simple_hourly_results_illustrative | True |
| quality_keys_include_transparency | True |

## Annex K flow charts of the calculation procedures
- Annex K equations implemented: 0/0 (Annex K has no numbered equations)
- Annex K tables implemented as Python data: 0/0
- Deterministic Annex K checks passing: 10/10

| Check | Pass |
|---|---:|
| six_flowcharts_present | True |
| four_heating_flowcharts | True |
| two_cooling_flowcharts | True |
| figure_k1_building_heating | True |
| figure_k6_system_cooling | True |
| heating_balance_decomposition | True |
| heating_non_utilized_gains | True |
| cooling_balance_decomposition | True |
| heating_system_requirements | True |
| cooling_system_distinguishes_warm_cold | True |

## Annex C simple-hourly 5R1C implementation
- Annex C equations implemented: 13/13 (C.1--C.13)
- Clause 12 support equations implemented: 4/4 (63--66)
- Deterministic self-checks passing: 3/3

| Check | Pass |
|---|---:|
| unrestricted_heating_reaches_air_setpoint | True |
| unrestricted_cooling_reaches_air_setpoint | True |
| limited_heating_uses_available_power_and_misses_setpoint | True |

## Annex J monthly method validation
Annex J monthly tables are checked with a 2 kWh tolerance because the printed intermediate values are rounded.
- Heating rows passing: 12/12
- Cooling rows passing: 12/12

### Heating monthly method
| Month | Standard QH,nd kWh | Calculated kWh | Error kWh | Pass |
|---|---:|---:|---:|---:|
| Jan | 147 | 145.457 | -1.543 | True |
| Feb | 92 | 92.331 | 0.331 | True |
| Mar | 43 | 42.746 | -0.254 | True |
| Apr | 28 | 27.843 | -0.157 | True |
| May | 1 | 0.654 | -0.346 | True |
| Jun | 0 | 0.096 | 0.096 | True |
| Jul | 0 | 0.031 | 0.031 | True |
| Aug | 0 | 0.096 | 0.096 | True |
| Sep | 0 | 0.207 | 0.207 | True |
| Oct | 24 | 23.726 | -0.274 | True |
| Nov | 104 | 103.170 | -0.830 | True |
| Dec | 132 | 133.411 | 1.411 | True |

### Cooling monthly method
| Month | Standard QC,nd kWh | Calculated kWh | Error kWh | Pass |
|---|---:|---:|---:|---:|
| Jan | 0 | 0.000 | 0.000 | True |
| Feb | 0 | 0.815 | 0.815 | True |
| Mar | 3 | 2.790 | -0.210 | True |
| Apr | 3 | 3.853 | 0.853 | True |
| May | 20 | 21.000 | 1.000 | True |
| Jun | 44 | 44.189 | 0.189 | True |
| Jul | 77 | 77.958 | 0.958 | True |
| Aug | 45 | 44.363 | -0.637 | True |
| Sep | 17 | 16.874 | -0.126 | True |
| Oct | 2 | 2.356 | 0.356 | True |
| Nov | 0 | 0.781 | 0.781 | True |
| Dec | 0 | 0.282 | 0.282 | True |

## EN 15265 / Annex J simple hourly method
- EN 15265 integration checks passing: 6/6
- Climate data file present: True
- Records: 8760
- Monthly climate aggregation against ISO 13790 Table J.2: True
- Annex C 5R1C run against Table J.3 with tolerance 10.0 kWh: True

### Table J.3 yearly comparison
| Quantity | Calculated kWh | Reference kWh | Error kWh |
|---|---:|---:|---:|
| Heating | 546.389 | 537.000 | 9.389 |
| Cooling | -177.981 | -177.000 | -0.981 |
| Internal gains | 1033.560 | 1034.000 | -0.440 |

### Table J.3 monthly comparison

#### heating
| Month | Calculated kWh | Reference kWh | Error kWh | Pass |
|---:|---:|---:|---:|---:|
| 1 | 139.991 | 137.000 | 2.991 | True |
| 2 | 89.993 | 91.000 | -1.007 | True |
| 3 | 42.879 | 40.000 | 2.879 | True |
| 4 | 28.701 | 25.000 | 3.701 | True |
| 5 | 1.004 | 0.000 | 1.004 | True |
| 6 | 0.000 | 0.000 | 0.000 | True |
| 7 | 0.000 | 0.000 | 0.000 | True |
| 8 | 0.000 | 0.000 | 0.000 | True |
| 9 | 0.000 | 0.000 | 0.000 | True |
| 10 | 23.351 | 20.000 | 3.351 | True |
| 11 | 100.234 | 102.000 | -1.766 | True |
| 12 | 120.236 | 120.000 | 0.236 | True |

#### cooling
| Month | Calculated kWh | Reference kWh | Error kWh | Pass |
|---:|---:|---:|---:|---:|
| 1 | 0.000 | 0.000 | 0.000 | True |
| 2 | 0.000 | 0.000 | 0.000 | True |
| 3 | 0.000 | 0.000 | 0.000 | True |
| 4 | 0.000 | 0.000 | 0.000 | True |
| 5 | -6.911 | -5.000 | -1.911 | True |
| 6 | -38.199 | -37.000 | -1.199 | True |
| 7 | -80.417 | -82.000 | 1.583 | True |
| 8 | -44.350 | -44.000 | -0.350 | True |
| 9 | -8.104 | -8.000 | -0.104 | True |
| 10 | 0.000 | 0.000 | 0.000 | True |
| 11 | 0.000 | 0.000 | 0.000 | True |
| 12 | 0.000 | 0.000 | 0.000 | True |

#### internal_gains
| Month | Calculated kWh | Reference kWh | Error kWh | Pass |
|---:|---:|---:|---:|---:|
| 1 | 91.080 | 91.000 | 0.080 | True |
| 2 | 79.200 | 79.000 | 0.200 | True |
| 3 | 87.120 | 87.000 | 0.120 | True |
| 4 | 83.160 | 83.000 | 0.160 | True |
| 5 | 91.080 | 91.000 | 0.080 | True |
| 6 | 83.160 | 83.000 | 0.160 | True |
| 7 | 87.120 | 87.000 | 0.120 | True |
| 8 | 91.080 | 91.000 | 0.080 | True |
| 9 | 79.200 | 79.000 | 0.200 | True |
| 10 | 91.080 | 91.000 | 0.080 | True |
| 11 | 87.120 | 87.000 | 0.120 | True |
| 12 | 83.160 | 83.000 | 0.160 | True |
