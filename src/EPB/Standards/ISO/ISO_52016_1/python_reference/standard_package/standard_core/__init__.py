"""Traceable audit package core for ISO 52016-1."""

__version__ = "0.94.0"

from .final_audit import run_final_audit, write_audit_reports

from .hourly_solver_integration_plan import (
    HourlySolverIntegrationStep,
    assess_hourly_solver_integration_readiness,
    build_hourly_solver_module_dependency_graph,
    get_hourly_solver_integration_step,
    list_hourly_solver_integration_steps,
    load_hourly_solver_integration_plan,
    summarize_hourly_solver_integration_plan_clause_6_5,
    write_hourly_solver_integration_plan_report_files,
)


from .hourly_matrix_assembly_scaffold import (
    MatrixAssemblyRowSpec,
    MatrixAssemblyScaffoldStatus,
    assemble_matrix_from_row_specs_37,
    build_element_balance_row_scaffold_39_to_42,
    build_zone_air_balance_row_scaffold_38,
    initialize_empty_matrix_assembly_37,
    load_hourly_matrix_assembly_scaffold_metadata,
    summarize_hourly_solver_matrix_assembly_scaffold_6_5_6_2_6_5_6_3,
    validate_matrix_assembly_scaffold_37,
    write_hourly_matrix_assembly_scaffold_report_files,
)




from .hourly_element_external_surface_coefficients import (
    build_element_external_surface_matrix_row_spec_41,
    evaluate_element_external_surface_matrix_row_residual_41,
    get_element_external_surface_state_vector_indices_41,
    load_hourly_element_external_surface_coefficients_metadata,
    summarize_hourly_solver_element_external_surface_row_coefficients_6_5_6_3,
    write_hourly_element_external_surface_coefficients_report_files,
)

from .hourly_internal_partition_external_surface_override import (
    build_internal_partition_external_surface_override_matrix_row_spec_42,
    evaluate_internal_partition_external_surface_override_residual_42,
    get_internal_partition_external_surface_override_parameters_42,
    get_internal_partition_external_surface_state_vector_indices_42,
    load_internal_partition_external_surface_override_metadata,
    summarize_hourly_solver_internal_partition_external_surface_override_6_5_6_3,
    write_internal_partition_external_surface_override_report_files,
)

from .hourly_complete_element_row_set import (
    assemble_complete_element_matrix_rows_39_to_42,
    build_complete_element_row_specs_39_to_42,
    evaluate_complete_element_row_set_residuals_39_to_42,
    load_hourly_complete_element_row_set_metadata,
    summarize_hourly_solver_complete_element_row_set_6_5_6_3,
    validate_complete_element_row_set_39_to_42,
    write_hourly_complete_element_row_set_report_files,
)

from .hourly_full_matrix_assembly import (
    assemble_full_hourly_matrix_37_38_to_42,
    build_full_hourly_matrix_row_specs_38_to_42,
    evaluate_full_hourly_matrix_residuals_37,
    load_hourly_full_matrix_assembly_metadata,
    summarize_hourly_solver_full_matrix_assembly_6_5_6,
    validate_full_hourly_matrix_assembly_37,
    write_hourly_full_matrix_assembly_report_files,
)

from .hourly_linear_solution import (
    extract_node_temperatures_from_solution_37,
    load_hourly_linear_solution_metadata,
    solve_linear_system_37,
    summarize_hourly_solver_linear_solution_6_5_6_1,
    validate_linear_solution_37,
    write_hourly_linear_solution_report_files,
)

from .hourly_single_step_result_extraction import (
    build_single_step_result_extraction_summary_35_36_37,
    extract_internal_air_temperature_from_solution_37_c,
    extract_internal_surface_temperature_records_36,
    load_hourly_single_step_result_extraction_metadata,
    mean_radiant_temperature_from_surface_records_36_c,
    operative_temperature_from_air_and_radiant_35_c,
    write_hourly_single_step_result_extraction_report_files,
)



from .hourly_load_control_iteration import (
    build_load_control_trial_solution_6_5_5,
    iterate_hourly_load_control_step_6_5_5,
    load_hourly_load_control_iteration_metadata,
    set_combined_load_in_full_matrix_input_6_5_5,
    summarize_hourly_solver_load_control_iteration_6_5_5,
    validate_load_control_iteration_records_6_5_5,
    write_hourly_load_control_iteration_report_files,
)

from .hourly_dynamic_previous_state_reassembly import (
    build_dynamic_reassembled_hourly_step_6_5_6,
    build_previous_state_temperature_lookup_37,
    inject_previous_state_vector_into_full_matrix_input_37,
    load_hourly_dynamic_previous_state_reassembly_metadata,
    summarize_hourly_solver_dynamic_previous_state_matrix_reassembly_6_5_6,
    validate_dynamic_reassembly_step_records_6_5_6,
    write_hourly_dynamic_previous_state_reassembly_report_files,
)

from .hourly_time_loop_scaffold import (
    build_hourly_time_loop_step_record_6_5,
    compare_previous_state_vector_to_expected_c,
    extract_solution_vector_for_time_loop_step_37,
    load_hourly_time_loop_scaffold_metadata,
    summarize_hourly_solver_time_loop_scaffold_6_5_4_6_5_5_6_5_6,
    validate_hourly_time_loop_scaffold_records,
    write_hourly_time_loop_scaffold_report_files,
)

from .hourly_element_inside_node_coefficients import (
    build_element_inside_node_matrix_row_spec_40,
    evaluate_element_inside_node_matrix_row_residual_40,
    get_element_inside_node_state_vector_indices_40,
    load_hourly_element_inside_node_coefficients_metadata,
    summarize_hourly_solver_element_inside_node_row_coefficients_6_5_6_3,
    write_hourly_element_inside_node_coefficients_report_files,
)

from .hourly_element_internal_surface_coefficients import (
    ElementInternalSurfaceRadiativeCoupling,
    build_element_internal_surface_matrix_row_spec_39,
    build_radiative_surface_area_weights_39,
    evaluate_element_internal_surface_matrix_row_residual_39,
    get_element_internal_surface_state_vector_index_39,
    load_hourly_element_internal_surface_coefficients_metadata,
    summarize_hourly_solver_element_internal_surface_row_coefficients_6_5_6_3,
    write_hourly_element_internal_surface_coefficients_report_files,
)

from .hourly_zone_air_balance_coefficients import (
    ZoneAirBalanceElementCoupling,
    ZoneAirBalanceVentilationFlow,
    build_zone_air_balance_matrix_row_spec_38,
    evaluate_zone_air_balance_matrix_row_residual_38,
    get_internal_surface_state_vector_indices_38,
    load_hourly_zone_air_balance_coefficients_metadata,
    summarize_hourly_solver_zone_air_balance_row_coefficients_6_5_6_2,
    write_hourly_zone_air_balance_coefficients_report_files,
)

from .hourly_state_vector import (
    HourlyElementNodeSpec,
    StateVectorIndexEntry,
    build_node_index_entries_37,
    build_state_vector_layout_37,
    get_state_vector_entry_index_37,
    load_hourly_state_vector_metadata,
    summarize_hourly_solver_state_vector_and_node_indexing_6_5_6_1,
    validate_state_vector_layout_37,
    write_hourly_state_vector_report_files,
)

from .table_metadata_closure import (
    TableMetadataClosureRow,
    get_closed_table_metadata,
    list_closed_non_annex_f_g_table_rows,
    load_non_annex_f_g_table_metadata_closure,
    summarize_non_annex_f_g_table_metadata_closure,
)
from .tables import (
    PhysicalConstant,
    TableDataDefinition,
    air_density_at_altitude_kg_m3,
    get_assessed_object_general_data_fields,
    get_geometrical_input_fields,
    get_geometrical_output_fields,
    get_monthly_solar_declination_deg,
    get_physical_constant,
    get_table_b5_default_ventilation_contribution_factor,
    get_spatial_temperature_averaging_choice_tables,
    get_table_b6_spatial_temperature_averaging_defaults,
    get_table_b7_default_thermal_coupling_selection,
    get_table_b8_default_thermal_coupling_properties,
    get_monthly_ventilation_choice_tables,
    get_table_b27_default_monthly_ventilation_method,
    get_table_b28_default_ventilation_dynamics_factor,
    get_thermal_coupling_choice_tables,
    get_unconditioned_zone_choice_tables,
    list_physical_constants,
)
from .unconditioned_zones import (
    adjustment_factor_unconditioned_zone,
    distribution_factors_adjacent_conditioned_zones,
    heat_transfer_to_external_with_default_ventilation_w_k,
    monthly_temperature_unconditioned_zone_c,
    monthly_temperature_unconditioned_zone_from_heat_transfer_c,
    total_heat_transfer_unconditioned_zone_w_k,
)
from .residential_spatial_average import (
    adjusted_heating_setpoint_spatial_average_c,
    adjusted_heating_setpoint_spatial_average_from_heat_transfer_c,
    cooling_setpoint_spatial_average_c,
    heating_setpoint_reduction_spatial_average_c,
    specific_heat_transfer_coefficient_residential_w_m2k,
)

from .annex_d_thermal_coupling import (
    MonthlyInterzoneCouplingTerms,
    actual_mean_temperature_iteration_status,
    initial_actual_mean_temperatures_from_setpoints_c,
    monthly_interzone_coupling_terms_kwh,
    monthly_interzone_transmission_heat_transfer_kwh,
    monthly_interzone_ventilation_heat_transfer_kwh,
    ventilation_heat_transfer_coefficient_w_k,
)



from .monthly_transmission import (
    element_transmission_to_external_unconditioned_w_k,
    element_transmission_to_internal_unconditioned_w_k,
    element_transmission_to_outdoor_w_k,
    monthly_transmission_coefficient_excluding_ground_w_k,
    monthly_transmission_heat_transfer_cooling_kwh,
    monthly_transmission_heat_transfer_heating_kwh,
    summarize_monthly_transmission_heat_transfer_6_6_5,
    thermal_bridges_heat_transfer_coefficient_w_k,
)


from .monthly_ventilation import (
    monthly_ventilation_heat_transfer_kwh,
    summarize_monthly_ventilation_heat_transfer_6_6_6,
    temperature_adjustment_factor_unconditioned_zone_ventilation,
    temperature_adjustment_factor_ventilation,
    ventilation_heat_transfer_coefficient_method_a_w_k,
)



from .monthly_solar_heat_gains import (
    direct_solar_heat_gains_kwh,
    get_monthly_solar_gain_choice_tables,
    get_table_b29_default_solar_absorption_coefficients,
    get_table_b30_default_sky_view_factors,
    get_table_b31_default_sky_temperature_differences_k,
    opaque_solar_heat_gain_kwh,
    overall_solar_heat_gains_with_unconditioned_zones_kwh,
    overall_solar_heat_gains_without_unconditioned_zones_kwh,
    sky_radiation_heat_flow_kwh,
    summarize_monthly_solar_heat_gains_6_6_8,
    window_solar_heat_gain_kwh,
)


from .monthly_heat_capacity import (
    detailed_internal_effective_heat_capacity_j_k,
    get_internal_heat_capacity_choice_tables,
    get_table21_default_internal_effective_heat_capacity_classes,
    get_table_b32_default_internal_heat_capacity_method_choice,
    get_table_b33_internal_heat_capacity_class_specifications,
    simple_internal_effective_heat_capacity_j_k,
    summarize_monthly_internal_effective_heat_capacity_6_6_9,
    table21_specific_internal_effective_heat_capacity_j_m2k,
)

from .monthly_internal_gains import (
    direct_internal_heat_gains_kwh,
    overall_internal_heat_gains_with_unconditioned_zones_kwh,
    overall_internal_heat_gains_without_unconditioned_zones_kwh,
    scale_repeating_subperiod_gain_kwh_m2,
    summarize_monthly_internal_heat_gains_6_6_7,
)


from .monthly_utilization_factors import (
    cooling_heat_balance_ratio,
    cooling_utilization_numerical_parameter,
    gain_utilization_factor_heating,
    get_monthly_utilization_factor_choice_tables,
    get_table_b34_default_gain_utilization_parameters,
    get_table_b35_default_loss_utilization_parameters,
    heat_transfer_utilization_factor_cooling,
    heating_heat_balance_ratio,
    heating_utilization_numerical_parameter,
    summarize_monthly_utilization_factors_6_6_10,
    zone_time_constant_cooling_h,
    zone_time_constant_heating_h,
)


from .monthly_intermittency import (
    average_relative_heating_reduction_if_setpoint_not_reached,
    average_relative_heating_reduction_if_setpoint_reached,
    combined_heating_reduction_factor,
    constant_cooling_calculation_temperature_c,
    constant_heating_calculation_temperature_c,
    cooling_heat_transfer_coefficient_from_monthly_heat_transfer_w_k,
    cooling_need_with_unoccupied_period_kwh,
    free_float_relative_temperature_reduction,
    get_intermittency_choice_tables,
    get_table_b36_default_heating_intermittency_method_choice,
    get_table_b37_default_cooling_intermittency_parameters,
    heating_need_with_unoccupied_period_kwh,
    heating_reduction_factor_for_period,
    intermittent_cooling_reduction_factor,
    intermittent_heating_calculation_temperature_c,
    monthly_mean_cooling_oper_temperature_c,
    relative_length_until_reduced_setpoint_reached,
    relative_setpoint_reduction_heating,
    relative_time_with_intermittent_cooling_weekend,
    relative_time_with_reduced_heating,
    summarize_monthly_calculation_temperature_and_intermittency_6_6_11,
    time_until_reduced_setpoint_reached_h,
    weighted_mean_temperature_for_heating_and_cooling_c,
)


from .monthly_overheating_indicator import (
    annual_overheating_indicator_kh,
    get_overheating_indicator_choice_tables,
    monthly_accumulated_overtemperature_kh,
    overheating_default_cooling_setpoint_c,
    overheating_transmission_coefficient_option_a_w_k,
    summarize_monthly_overheating_indicator_6_6_12,
    validate_overheating_boundary_condition_selection,
)

from .monthly_season_length_and_humidification import (
    annual_latent_energy_need_kwh,
    cooling_season_length_months,
    get_humidification_choice_tables,
    get_table_b40_default_latent_heat_recovery_efficiency,
    get_table_b41_default_accumulated_moisture_supply_kg_h_per_kg,
    heating_season_length_months,
    humidification_monthly_fractions_from_heating_needs,
    monthly_dehumidification_need_kwh,
    monthly_dehumidification_needs_kwh,
    monthly_humidification_need_kwh,
    monthly_humidification_needs_kwh,
    summarize_monthly_season_length_and_humidification_6_6_13_6_6_14,
    validate_monthly_humidification_fractions,
)

from .monthly_energy import (
    annual_cooling_need_kwh,
    annual_heating_need_kwh,
    monthly_cooling_need_no_long_unoccupied_period_kwh,
    monthly_heating_need_no_long_unoccupied_period_kwh,
    summarize_monthly_energy_need_core_6_6_4,
    total_heat_gains_cooling_kwh,
    total_heat_gains_heating_kwh,
    total_heat_transfer_cooling_kwh,
    total_heat_transfer_heating_kwh,
)

from .monthly_wrapper import (
    run_monthly_integrated_precheck_6_6,
    summarize_monthly_wrapper_6_6_integrated_precheck,
)

from .monthly_annual_loop import (
    MONTH_LABELS,
    run_monthly_annual_loop_6_6,
    summarize_monthly_annual_loop_6_6,
)

from .monthly_input_builder import (
    build_annual_monthly_subresults_from_raw_zone_data,
    build_monthly_subresults_from_raw_zone_data,
    summarize_annual_raw_zone_input_builder,
    summarize_monthly_raw_zone_input_builder,
)

from .annex_e_windows import (
    conservative_sunspace_monthly_solar_gains_kwh,
    corrected_g_value_non_scattering,
    corrected_g_value_scattering_or_blinds,
    gain_overestimation_reduction_factor_external_unconditioned_multiple,
    gain_overestimation_reduction_factor_external_unconditioned_single,
    gain_overestimation_reduction_factor_internal_unconditioned,
    get_annex_e_choice_and_default_tables,
    get_table_b42_default_frame_fraction,
    get_table_b43_default_g_value_parameters,
    hourly_solar_gain_unconditioned_zone_w,
    monthly_solar_gain_unconditioned_zone_kwh,
    solar_reduction_factor_external_partition,
    summarize_annex_e_windows_and_special_elements_start,
    window_frame_area_fraction,
    window_glazed_area_from_frame_fraction_m2,
)


from .annex_f_shading import (
    aggregate_direct_shading_reduction_factor,
    detailed_obstacle_shadow_height_hourly_m,
    detailed_obstacle_shadow_height_monthly_sector_m,
    detailed_overhang_shadow_height_hourly_m,
    detailed_overhang_shadow_height_monthly_sector_m,
    direct_shading_factor_from_view_field,
    get_annex_f_choice_and_default_tables,
    get_table_b26_default_skyline_segments,
    get_table_b46_default_overhang_correlation_coefficients,
    get_table_b47_default_side_fin_correlation_coefficients,
    get_table_b48_default_monthly_obstacle_parameters,
    hourly_obstacle_shading_reduction_factor_method1,
    is_surface_outside_solar_beam_view,
    monthly_obstacle_shading_reduction_factor_method1,
    monthly_simple_overhang_shadow_height_m,
    monthly_simple_side_fins_shadow_width_m,
    monthly_weighted_shadow_height_m,
    simple_left_fin_shadow_width_hourly_m,
    simple_overhang_shadow_height_hourly_m,
    simple_right_fin_shadow_width_hourly_m,
    summarize_annex_f_solar_shading_reduction_factors_start,
    table_f1_side_fin_shadow_width_split_m,
)


from .annex_g_dynamic import (
    build_dynamic_transparent_method_b_approximation_route,
    dynamic_g_value_monthly_weighted,
    dynamic_solar_transmittance_monthly_weighted,
    dynamic_u_value_monthly_weighted_w_m2k,
    dynamic_visual_transmittance_monthly_weighted,
    get_annex_g_choice_and_default_tables,
    monthly_effective_g_value_with_movable_shading,
    monthly_effective_u_value_window_with_shutter_w_m2k,
    summarize_annex_g_dynamic_transparent_building_elements_start,
    validate_dynamic_state_property,
)


from .hourly_method import (
    carry_forward_hourly_temperature_state_c,
    design_dehumidification_moisture_load_kg_s,
    design_humidification_moisture_load_kg_s,
    design_latent_dehumidification_load_w,
    design_latent_humidification_load_w,
    design_subsystem_load_w,
    design_supply_air_moisture_content_delta_kg_kg,
    design_zone_cooling_load_w,
    design_zone_heating_load_w,
    free_floating_within_setpoints_result,
    get_hourly_method_scaffold_metadata,
    hourly_energy_need_annual_kwh,
    hourly_latent_energy_need_month_kwh,
    hourly_node_count,
    hourly_sensible_energy_need_month_kwh,
    summarize_hourly_method_scaffold_6_5,
)

from .hourly_load_control import (
    get_hourly_load_control_metadata,
    insufficient_power_load_control_result,
    mean_radiant_temperature_c,
    operative_temperature_c,
    select_required_operative_setpoint_c,
    split_combined_load_to_heating_cooling_w,
    sufficient_power_load_control_result,
    summarize_hourly_load_control_6_5_5_start,
    unrestricted_load_to_setpoint_w,
    upper_trial_load_w,
)


from .hourly_zone_energy_balance import (
    assemble_zone_air_balance_equation_38,
    evaluate_zone_air_balance_residual_w,
    load_hourly_zone_energy_balance_metadata,
    solve_matrix_system_37,
    summarize_hourly_zone_energy_balance_6_5_6_start,
    validate_matrix_system_37,
)

from .thermal_coupling import (
    ThermalCouplingProperties,
    is_thermally_uncoupled_selection,
    summarize_thermal_coupling_input,
    validate_thermal_coupling_properties,
    validate_thermal_coupling_selection,
)
from .zoning import (
    SpaceGeometryInput,
    ThermalZoneGeometry,
    aggregate_thermal_zone_geometry,
    are_thermal_conditions_similar,
    has_large_opening_between_spaces,
    has_large_opening_to_outdoor,
    is_highly_ventilated_space,
    should_split_for_gain_heterogeneity,
    should_split_for_heat_capacity_class_difference,
    validate_space_geometry_input,
)

__all__ = [
    "TableMetadataClosureRow",
    "get_closed_table_metadata",
    "list_closed_non_annex_f_g_table_rows",
    "load_non_annex_f_g_table_metadata_closure",
    "summarize_non_annex_f_g_table_metadata_closure",

    "direct_solar_heat_gains_windows_69_w",
    "get_hourly_solar_gain_choice_tables",
    "get_table_b18_default_view_factors_to_sky",
    "get_table_b19_default_sky_air_temperature_differences_k",
    "load_hourly_solar_gains_metadata",
    "overall_solar_heat_gains_with_unconditioned_zones_68_w",
    "overall_solar_heat_gains_without_unconditioned_zones_67_w",
    "sky_radiation_heat_flow_density_70_w_m2",
    "summarize_hourly_solar_gains_6_5_13",
    "dehumidification_moisture_load_72_kg_s",
    "get_moisture_absorption_desorption_choice_tables",
    "humidification_moisture_load_71_kg_s",
    "latent_heat_load_dehumidification_74_w",
    "latent_heat_load_humidification_73_w",
    "local_or_no_humidification_zone_moisture_content_84_kg_kg",
    "load_hourly_moisture_metadata",
    "maximum_moisture_content_setpoint_76_kg_kg",
    "minimum_moisture_content_setpoint_75_kg_kg",
    "required_central_dehumidification_supply_moisture_content_79_kg_kg",
    "required_central_humidification_supply_moisture_content_78_kg_kg",
    "saturation_pressure_zone_air_77_pa",
    "summarize_hourly_moisture_content_and_latent_heat_load_6_5_14",
    "system_specific_latent_heat_load_dehumidification_83_w",
    "system_specific_latent_heat_load_humidification_82_w",
    "system_specific_moisture_loads_81_kg_s",
    "system_specific_zone_moisture_content_80_kg_kg",

    "carry_forward_hourly_temperature_state_c",
    "design_dehumidification_moisture_load_kg_s",
    "design_humidification_moisture_load_kg_s",
    "design_latent_dehumidification_load_w",
    "design_latent_humidification_load_w",
    "design_subsystem_load_w",
    "design_supply_air_moisture_content_delta_kg_kg",
    "design_zone_cooling_load_w",
    "design_zone_heating_load_w",
    "free_floating_within_setpoints_result",
    "get_hourly_method_scaffold_metadata",
    "hourly_energy_need_annual_kwh",
    "hourly_latent_energy_need_month_kwh",
    "hourly_node_count",
    "hourly_sensible_energy_need_month_kwh",
    "summarize_hourly_method_scaffold_6_5",
    "get_hourly_load_control_metadata",
    "insufficient_power_load_control_result",
    "mean_radiant_temperature_c",
    "operative_temperature_c",
    "select_required_operative_setpoint_c",
    "split_combined_load_to_heating_cooling_w",
    "sufficient_power_load_control_result",
    "summarize_hourly_load_control_6_5_5_start",
    "unrestricted_load_to_setpoint_w",
    "upper_trial_load_w",


    "assemble_zone_air_balance_equation_38",
    "evaluate_zone_air_balance_residual_w",
    "load_hourly_zone_energy_balance_metadata",
    "solve_matrix_system_37",
    "summarize_hourly_zone_energy_balance_6_5_6_start",
    "validate_matrix_system_37",

    "ZoneAirBalanceElementCoupling",
    "ZoneAirBalanceVentilationFlow",
    "build_zone_air_balance_matrix_row_spec_38",
    "evaluate_zone_air_balance_matrix_row_residual_38",
    "get_internal_surface_state_vector_indices_38",
    "load_hourly_zone_air_balance_coefficients_metadata",
    "summarize_hourly_solver_zone_air_balance_row_coefficients_6_5_6_2",
    "write_hourly_zone_air_balance_coefficients_report_files",

    "dynamic_g_value_monthly_weighted",
    "dynamic_solar_transmittance_monthly_weighted",
    "dynamic_u_value_monthly_weighted_w_m2k",
    "dynamic_visual_transmittance_monthly_weighted",
    "get_annex_g_choice_and_default_tables",
    "monthly_effective_g_value_with_movable_shading",
    "monthly_effective_u_value_window_with_shutter_w_m2k",
    "summarize_annex_g_dynamic_transparent_building_elements_start",
    "validate_dynamic_state_property",

    "run_monthly_integrated_precheck_6_6",
    "summarize_monthly_wrapper_6_6_integrated_precheck",
    "MONTH_LABELS",
    "run_monthly_annual_loop_6_6",
    "summarize_monthly_annual_loop_6_6",
    "build_monthly_subresults_from_raw_zone_data",
    "build_annual_monthly_subresults_from_raw_zone_data",
    "summarize_monthly_raw_zone_input_builder",
    "summarize_annual_raw_zone_input_builder",


    "aggregate_direct_shading_reduction_factor",
    "detailed_obstacle_shadow_height_hourly_m",
    "detailed_obstacle_shadow_height_monthly_sector_m",
    "detailed_overhang_shadow_height_hourly_m",
    "detailed_overhang_shadow_height_monthly_sector_m",
    "direct_shading_factor_from_view_field",
    "get_annex_f_choice_and_default_tables",
    "get_table_b26_default_skyline_segments",
    "get_table_b48_default_monthly_obstacle_parameters",
    "hourly_obstacle_shading_reduction_factor_method1",
    "is_surface_outside_solar_beam_view",
    "monthly_obstacle_shading_reduction_factor_method1",
    "monthly_weighted_shadow_height_m",
    "simple_left_fin_shadow_width_hourly_m",
    "simple_overhang_shadow_height_hourly_m",
    "simple_right_fin_shadow_width_hourly_m",
    "summarize_annex_f_solar_shading_reduction_factors_start",

    "conservative_sunspace_monthly_solar_gains_kwh",
    "corrected_g_value_non_scattering",
    "corrected_g_value_scattering_or_blinds",
    "gain_overestimation_reduction_factor_external_unconditioned_multiple",
    "gain_overestimation_reduction_factor_external_unconditioned_single",
    "gain_overestimation_reduction_factor_internal_unconditioned",
    "get_annex_e_choice_and_default_tables",
    "get_table_b42_default_frame_fraction",
    "get_table_b43_default_g_value_parameters",
    "hourly_solar_gain_unconditioned_zone_w",
    "monthly_solar_gain_unconditioned_zone_kwh",
    "solar_reduction_factor_external_partition",
    "summarize_annex_e_windows_and_special_elements_start",
    "window_frame_area_fraction",
    "window_glazed_area_from_frame_fraction_m2",

    "annual_overheating_indicator_kh",
    "get_overheating_indicator_choice_tables",
    "monthly_accumulated_overtemperature_kh",
    "overheating_default_cooling_setpoint_c",
    "overheating_transmission_coefficient_option_a_w_k",
    "summarize_monthly_overheating_indicator_6_6_12",
    "validate_overheating_boundary_condition_selection",

    "annual_latent_energy_need_kwh",
    "cooling_season_length_months",
    "get_humidification_choice_tables",
    "get_table_b40_default_latent_heat_recovery_efficiency",
    "get_table_b41_default_accumulated_moisture_supply_kg_h_per_kg",
    "heating_season_length_months",
    "humidification_monthly_fractions_from_heating_needs",
    "monthly_dehumidification_need_kwh",
    "monthly_dehumidification_needs_kwh",
    "monthly_humidification_need_kwh",
    "monthly_humidification_needs_kwh",
    "summarize_monthly_season_length_and_humidification_6_6_13_6_6_14",
    "validate_monthly_humidification_fractions",
    "run_final_audit",
    "write_audit_reports",
    "PhysicalConstant",
    "TableDataDefinition",
    "air_density_at_altitude_kg_m3",
    "get_assessed_object_general_data_fields",
    "get_geometrical_input_fields",
    "get_geometrical_output_fields",
    "get_monthly_solar_declination_deg",
    "get_physical_constant",
    "get_table_b5_default_ventilation_contribution_factor",
    "get_spatial_temperature_averaging_choice_tables",
    "get_table_b6_spatial_temperature_averaging_defaults",
    "get_unconditioned_zone_choice_tables",
    "list_physical_constants",
    "MonthlyInterzoneCouplingTerms",
    "actual_mean_temperature_iteration_status",
    "initial_actual_mean_temperatures_from_setpoints_c",
    "monthly_interzone_coupling_terms_kwh",
    "monthly_interzone_transmission_heat_transfer_kwh",
    "monthly_interzone_ventilation_heat_transfer_kwh",
    "ventilation_heat_transfer_coefficient_w_k",


    "element_transmission_to_external_unconditioned_w_k",
    "element_transmission_to_internal_unconditioned_w_k",
    "element_transmission_to_outdoor_w_k",
    "monthly_transmission_coefficient_excluding_ground_w_k",
    "monthly_transmission_heat_transfer_cooling_kwh",
    "monthly_transmission_heat_transfer_heating_kwh",
    "summarize_monthly_transmission_heat_transfer_6_6_5",
    "thermal_bridges_heat_transfer_coefficient_w_k",
    "monthly_ventilation_heat_transfer_kwh",
    "ventilation_heat_transfer_coefficient_method_a_w_k",
    "temperature_adjustment_factor_ventilation",
    "temperature_adjustment_factor_unconditioned_zone_ventilation",
    "summarize_monthly_ventilation_heat_transfer_6_6_6",
    "direct_solar_heat_gains_kwh",
    "get_monthly_solar_gain_choice_tables",
    "get_table_b29_default_solar_absorption_coefficients",
    "get_table_b30_default_sky_view_factors",
    "get_table_b31_default_sky_temperature_differences_k",
    "opaque_solar_heat_gain_kwh",
    "overall_solar_heat_gains_with_unconditioned_zones_kwh",
    "overall_solar_heat_gains_without_unconditioned_zones_kwh",
    "sky_radiation_heat_flow_kwh",
    "summarize_monthly_solar_heat_gains_6_6_8",
    "window_solar_heat_gain_kwh",
    "detailed_internal_effective_heat_capacity_j_k",
    "get_internal_heat_capacity_choice_tables",
    "get_table21_default_internal_effective_heat_capacity_classes",
    "get_table_b32_default_internal_heat_capacity_method_choice",
    "get_table_b33_internal_heat_capacity_class_specifications",
    "simple_internal_effective_heat_capacity_j_k",
    "summarize_monthly_internal_effective_heat_capacity_6_6_9",
    "table21_specific_internal_effective_heat_capacity_j_m2k",
    "direct_internal_heat_gains_kwh",
    "overall_internal_heat_gains_with_unconditioned_zones_kwh",
    "overall_internal_heat_gains_without_unconditioned_zones_kwh",
    "scale_repeating_subperiod_gain_kwh_m2",
    "summarize_monthly_internal_heat_gains_6_6_7",

    "average_relative_heating_reduction_if_setpoint_not_reached",
    "average_relative_heating_reduction_if_setpoint_reached",
    "combined_heating_reduction_factor",
    "constant_cooling_calculation_temperature_c",
    "constant_heating_calculation_temperature_c",
    "cooling_heat_transfer_coefficient_from_monthly_heat_transfer_w_k",
    "cooling_need_with_unoccupied_period_kwh",
    "free_float_relative_temperature_reduction",
    "get_intermittency_choice_tables",
    "get_table_b36_default_heating_intermittency_method_choice",
    "get_table_b37_default_cooling_intermittency_parameters",
    "heating_need_with_unoccupied_period_kwh",
    "heating_reduction_factor_for_period",
    "intermittent_cooling_reduction_factor",
    "intermittent_heating_calculation_temperature_c",
    "monthly_mean_cooling_oper_temperature_c",
    "relative_length_until_reduced_setpoint_reached",
    "relative_setpoint_reduction_heating",
    "relative_time_with_intermittent_cooling_weekend",
    "relative_time_with_reduced_heating",
    "summarize_monthly_calculation_temperature_and_intermittency_6_6_11",
    "time_until_reduced_setpoint_reached_h",
    "weighted_mean_temperature_for_heating_and_cooling_c",
    "annual_cooling_need_kwh",
    "annual_heating_need_kwh",
    "monthly_cooling_need_no_long_unoccupied_period_kwh",
    "monthly_heating_need_no_long_unoccupied_period_kwh",
    "summarize_monthly_energy_need_core_6_6_4",
    "total_heat_gains_cooling_kwh",
    "total_heat_gains_heating_kwh",
    "total_heat_transfer_cooling_kwh",
    "total_heat_transfer_heating_kwh",
    "cooling_heat_balance_ratio",
    "cooling_utilization_numerical_parameter",
    "gain_utilization_factor_heating",
    "get_monthly_utilization_factor_choice_tables",
    "get_table_b34_default_gain_utilization_parameters",
    "get_table_b35_default_loss_utilization_parameters",
    "heat_transfer_utilization_factor_cooling",
    "heating_heat_balance_ratio",
    "heating_utilization_numerical_parameter",
    "summarize_monthly_utilization_factors_6_6_10",
    "zone_time_constant_cooling_h",
    "zone_time_constant_heating_h",
    "validate_thermal_coupling_selection",
    "validate_thermal_coupling_properties",
    "summarize_thermal_coupling_input",
    "is_thermally_uncoupled_selection",
    "ThermalCouplingProperties",
    "get_thermal_coupling_choice_tables",
    "get_table_b8_default_thermal_coupling_properties",
    "get_monthly_ventilation_choice_tables",
    "get_table_b27_default_monthly_ventilation_method",
    "get_table_b28_default_ventilation_dynamics_factor",
    "get_table_b7_default_thermal_coupling_selection",
    "adjustment_factor_unconditioned_zone",
    "distribution_factors_adjacent_conditioned_zones",
    "heat_transfer_to_external_with_default_ventilation_w_k",
    "monthly_temperature_unconditioned_zone_c",
    "monthly_temperature_unconditioned_zone_from_heat_transfer_c",
    "total_heat_transfer_unconditioned_zone_w_k",
    "adjusted_heating_setpoint_spatial_average_c",
    "adjusted_heating_setpoint_spatial_average_from_heat_transfer_c",
    "cooling_setpoint_spatial_average_c",
    "heating_setpoint_reduction_spatial_average_c",
    "specific_heat_transfer_coefficient_residential_w_m2k",
    "SpaceGeometryInput",
    "ThermalZoneGeometry",
    "aggregate_thermal_zone_geometry",
    "are_thermal_conditions_similar",
    "has_large_opening_between_spaces",
    "has_large_opening_to_outdoor",
    "is_highly_ventilated_space",
    "should_split_for_gain_heterogeneity",
    "should_split_for_heat_capacity_class_difference",
    "validate_space_geometry_input",
    "assemble_external_surface_node_balance_41",
    "assemble_inside_node_balance_40",
    "assemble_internal_surface_node_balance_39",
    "evaluate_local_node_balance_residual_w_m2",
    "internal_partition_external_surface_parameters_42",
    "load_hourly_building_element_balance_metadata",
    "summarize_hourly_building_element_balance_6_5_6_3",
    "MaterialBoundaryInputField",
    "get_material_boundary_input_field",
    "get_material_boundary_input_fields",
    "list_material_boundary_input_tables",
    "summarize_material_boundary_condition_input_tables",
    "build_design_load_calculation_report_7_1_4",
    "build_energy_need_calculation_report_7_1_2",
    "build_internal_temperature_calculation_report_7_1_3",
    "check_report_completeness_7_1",
    "get_clause71_report_requirements",
    "load_quality_control_report_metadata",
    "summarize_quality_control_calculation_report_7_1",
    "write_quality_control_report_files",
]

from .hourly_building_element_balance import (
    assemble_external_surface_node_balance_41,
    assemble_inside_node_balance_40,
    assemble_internal_surface_node_balance_39,
    evaluate_local_node_balance_residual_w_m2,
    internal_partition_external_surface_parameters_42,
    load_hourly_building_element_balance_metadata,
    summarize_hourly_building_element_balance_6_5_6_3,
)

from .materials_boundary_conditions import (
    MaterialBoundaryInputField,
    get_material_boundary_input_field,
    get_material_boundary_input_fields,
    list_material_boundary_input_tables,
    summarize_material_boundary_condition_input_tables,
)

from .hourly_node_properties import (
    get_table_b14_opaque_ground_areal_heat_capacity_classes,
    get_table_b15_solar_absorption_categories,
    ground_node_conductances_48,
    ground_node_heat_capacities_50_j_m2k,
    load_hourly_node_properties_metadata,
    opaque_node_conductances_43,
    opaque_node_heat_capacities_44_to_47_j_m2k,
    summarize_hourly_node_properties_6_5_7,
    transparent_node_conductance_51_w_m2k,
    transparent_node_heat_capacities_52_j_m2k,
    virtual_ground_combined_surface_conductance_49_w_m2k,
)

from .hourly_thermal_transmission import (
    combined_external_surface_coefficient_56_w_m2k,
    combined_internal_surface_coefficient_55_w_m2k,
    corrected_thermal_resistance_internal_unconditioned_zone_54_m2k_w,
    load_hourly_thermal_transmission_metadata,
    summarize_hourly_thermal_transmission_properties_6_5_8,
    thermal_bridge_heat_transfer_coefficient_57_w_k,
    transparent_element_thermal_resistance_53_m2k_w,
)

from .hourly_adjacent_unconditioned_temperature import (
    direct_gains_unconditioned_zone_60_w,
    get_table_b16_default_temperature_limit_coefficient,
    hourly_temperature_unconditioned_zone_58_59_c,
    hourly_temperature_unconditioned_zone_cap_59_c,
    hourly_temperature_unconditioned_zone_limited_59_c,
    hourly_temperature_unconditioned_zone_unlimited_58_c,
    load_hourly_adjacent_unconditioned_temperature_metadata,
    summarize_hourly_adjacent_unconditioned_zone_temperature_6_5_9,
    weighted_previous_operative_temperature_c,
)

from .hourly_ventilation import (
    adjacent_thermally_conditioned_airflow_policy,
    air_heat_capacity_per_volume_j_m3k,
    load_hourly_ventilation_metadata,
    select_supply_temperature_6_5_10_c,
    supply_moisture_content_dependency_6_5_10,
    supply_temperature_exterior_c,
    supply_temperature_external_unconditioned_zone_c,
    summarize_hourly_ventilation_heat_transfer_supply_moisture_6_5_10,
    total_ventilation_heat_transfer_coefficient_w_k,
    ventilation_heat_transfer_coefficient_61_w_k,
    ventilation_heat_transfer_coefficient_internal_unconditioned_62_w_k,
)

from .hourly_internal_environment_capacity import (
    get_hourly_internal_environment_capacity_choice_tables,
    get_table_b17_default_areal_heat_capacity_air_furniture_j_m2k,
    internal_environment_thermal_capacity_63_j_k,
    load_hourly_internal_environment_capacity_metadata,
    summarize_hourly_internal_environment_capacity_6_5_11,
)

from .hourly_internal_heat_gains import (
    direct_internal_heat_gain_sources_66_w,
    load_hourly_internal_heat_gains_metadata,
    overall_internal_heat_gains_with_unconditioned_zones_65_w,
    overall_internal_heat_gains_without_unconditioned_zones_64_w,
    summarize_hourly_internal_heat_gains_6_5_12,
)

from .hourly_solar_gains import (
    direct_solar_heat_gains_windows_69_w,
    get_hourly_solar_gain_choice_tables,
    get_table_b18_default_view_factors_to_sky,
    get_table_b19_default_sky_air_temperature_differences_k,
    load_hourly_solar_gains_metadata,
    overall_solar_heat_gains_with_unconditioned_zones_68_w,
    overall_solar_heat_gains_without_unconditioned_zones_67_w,
    sky_radiation_heat_flow_density_70_w_m2,
    summarize_hourly_solar_gains_6_5_13,
)

from .hourly_moisture import (
    dehumidification_moisture_load_72_kg_s,
    get_moisture_absorption_desorption_choice_tables,
    humidification_moisture_load_71_kg_s,
    latent_heat_load_dehumidification_74_w,
    latent_heat_load_humidification_73_w,
    local_or_no_humidification_zone_moisture_content_84_kg_kg,
    load_hourly_moisture_metadata,
    maximum_moisture_content_setpoint_76_kg_kg,
    minimum_moisture_content_setpoint_75_kg_kg,
    required_central_dehumidification_supply_moisture_content_79_kg_kg,
    required_central_humidification_supply_moisture_content_78_kg_kg,
    saturation_pressure_zone_air_77_pa,
    summarize_hourly_moisture_content_and_latent_heat_load_6_5_14,
    system_specific_latent_heat_load_dehumidification_83_w,
    system_specific_latent_heat_load_humidification_82_w,
    system_specific_moisture_loads_81_kg_s,
    system_specific_zone_moisture_content_80_kg_kg,
)


from .hourly_key_monthly_data import (
    annual_accumulated_overheating_93_kh,
    annual_accumulated_underheating_91_kh,
    annual_cooling_undersizing_89_kwh,
    annual_heating_undersizing_87_kwh,
    cooling_undersizing_condition_90,
    get_clause6515_output_data_tables,
    heating_undersizing_condition_88,
    load_hourly_key_monthly_data_metadata,
    monthly_gain_utilization_factor_from_hourly_85,
    monthly_loss_utilization_factor_from_hourly_86,
    overheating_condition_94,
    summarize_hourly_key_monthly_data_from_hourly_output_6_5_15,
    underheating_condition_92,
)

from .quality_control_report import (
    build_design_load_calculation_report_7_1_4,
    build_energy_need_calculation_report_7_1_2,
    build_internal_temperature_calculation_report_7_1_3,
    check_report_completeness_7_1,
    get_clause71_report_requirements,
    load_quality_control_report_metadata,
    summarize_quality_control_calculation_report_7_1,
    write_quality_control_report_files,
)

from .hourly_verification_cases import (
    build_hourly_verification_case_scaffold_7_2,
    build_hourly_verification_execution_status_7_2,
    compare_verification_scalar_result_7_2,
    get_clause72_reference_table_status,
    get_clause72_scope_and_limitations,
    get_clause72_test_case_register,
    load_hourly_verification_cases_metadata,
    summarize_hourly_method_verification_cases_7_2_scaffold,
    write_verification_scaffold_report_files,
)

from .hourly_alternative_validation import (
    assess_clause73_validation_readiness,
    build_alternative_method_declaration_7_3,
    get_allowed_alternative_methods_7_3,
    get_table_a10_b10_alternative_choice_metadata,
    load_hourly_alternative_validation_metadata,
    report_alternative_method_deviation_7_3,
    summarize_hourly_method_validation_alternative_procedures_7_3,
    write_alternative_validation_report_files,
)

from .compliance_check import (
    assess_compliance_check_readiness_8,
    build_calculation_procedure_compliance_row_8,
    build_input_source_compliance_row_8,
    get_clause8_compliance_check_requirements,
    load_compliance_check_metadata,
    summarize_compliance_check_clause_8,
    write_compliance_check_report_files,
)


from .hourly_energy_need_postprocessing import (
    aggregate_hourly_energy_needs_by_month_6_5_4_2,
    hourly_load_series_to_energy_series_6_5_4_2_kwh,
    load_hourly_energy_need_postprocessing_metadata,
    split_signed_combined_load_series_6_5_5_w,
    summarize_hourly_energy_need_postprocessing_6_5_4_2_6_5_15,
    write_hourly_energy_need_postprocessing_report_files,
)

from .hourly_verification_input_package import (
    assess_clause72_input_package_readiness,
    build_case_input_manifest_7_2,
    build_clause72_tolerance_policy,
    build_reference_output_manifest_7_2,
    compare_reference_metric_set_7_2,
    get_clause72_required_input_package_sections,
    load_hourly_verification_input_package_metadata,
    summarize_hourly_method_verification_case_input_package_7_2,
    validate_case_input_manifest_7_2,
    write_hourly_verification_input_package_report_files,
)

from .hourly_verification_reference_digitization import (
    build_clause72_case_reference_dataset,
    compare_calculated_metric_to_digitized_reference_7_2,
    get_clause72_digitized_input_table,
    get_clause72_digitized_reference_table,
    get_clause72_monthly_climate_value_26,
    get_clause72_reference_metric_value,
    list_clause72_digitized_reference_metrics,
    load_clause72_digitized_verification_tables,
    summarize_hourly_method_verification_reference_tables_23_26_and_28_34_digitization,
    validate_clause72_digitized_tables,
    write_hourly_verification_reference_digitization_report_files,
)

from .hourly_verification_runner_check import (
    assess_clause72_runner_readiness,
    build_clause72_case_verification_check,
    build_clause72_runner_metric_comparison_row,
    build_clause72_runner_series_comparison_rows,
    load_hourly_method_verification_runner_check_metadata,
    summarize_hourly_method_verification_runner_clause_7_2_check,
    write_hourly_verification_runner_check_report_files,
)

from .hourly_verification_case600_execution_trial import (
    assess_case600_execution_trial_readiness_7_2,
    build_case600_metric_comparison_rows_7_2,
    build_case600_reference_output_template_7_2,
    build_case600_zero_tolerance_policy_for_smoke_test_7_2,
    case600_reference_smoke_solver_outputs_7_2,
    load_clause72_case600_execution_trial_metadata,
    required_case600_digitized_metrics_7_2,
    summarize_clause72_case600_execution_trial,
    write_case600_execution_trial_report_files,
)

from .hourly_verification_case600_solver_binding import (
    assess_case600_solver_binding_readiness_7_2,
    build_case600_solver_binding_manifest_7_2,
    build_case600_solver_generated_output_metrics_7_2,
    case600_reference_shaped_solver_binding_smoke_input_7_2,
    compare_case600_solver_generated_outputs_7_2,
    load_clause72_case600_solver_binding_metadata,
    summarize_clause72_case600_solver_generated_execution_binding,
    write_case600_solver_binding_report_files,
)

from .hourly_verification_case600_full_year_input_route import (
    assess_case600_full_year_input_route_readiness_7_2,
    build_case600_full_year_hourly_input_manifest_7_2,
    case600_full_year_hourly_input_route_smoke_input_7_2,
    extract_case600_hourly_slice_7_2,
    get_case600_required_full_year_hourly_fields_7_2,
    get_case600_verification_day_hour_indices_7_2,
    load_clause72_case600_full_year_hourly_input_route_metadata,
    summarize_clause72_case600_full_year_hourly_input_route,
    validate_case600_full_year_hourly_input_route_7_2,
    write_case600_full_year_input_route_report_files,
)

from .external_validation_intake import (
    assess_external_code_execution_readiness_7_3,
    build_external_code_static_inventory_7_3,
    build_external_excel_source_manifest_7_3,
    build_external_validation_plan_7_3,
    build_validation_discrepancy_taxonomy_7_3,
    load_external_validation_intake_metadata_v0_67,
    normalize_external_code_output_json_7_3,
    sha256_text_7_3,
    summarize_external_validation_intake_v0_67,
    write_external_validation_intake_report_files,
)

__all__.extend([
    "assess_external_code_execution_readiness_7_3",
    "build_external_code_static_inventory_7_3",
    "build_external_excel_source_manifest_7_3",
    "build_external_validation_plan_7_3",
    "build_validation_discrepancy_taxonomy_7_3",
    "load_external_validation_intake_metadata_v0_67",
    "normalize_external_code_output_json_7_3",
    "sha256_text_7_3",
    "summarize_external_validation_intake_v0_67",
    "write_external_validation_intake_report_files",
])

from .external_code_case600_adapter import (
    build_case600_neutral_case_7_2,
    build_case600_neutral_schema_7_2,
    build_external_code_case600_execution_plan_7_2,
    load_external_code_case600_adapter_metadata_v0_68,
    map_case600_neutral_case_to_external_code_inputs_7_2,
    summarize_external_code_case600_adapter_7_2,
    validate_case600_neutral_case_7_2,
    write_external_code_case600_adapter_report_files,
)

from .external_code_case600_reference_comparison import (
    build_clause72_tolerance_policy_draft_7_2,
    compare_external_code_case600_to_reference_tables_7_2,
    extract_v068_external_code_case600_result_7_2,
    load_external_code_case600_reference_comparison_metadata_v0_69,
    normalize_external_code_case600_result_to_reference_metrics_7_2,
    summarize_external_code_case600_reference_comparison_v0_69,
    write_external_code_case600_reference_comparison_report_files,
)
from .external_code_case600_official_input_or_excel_macro_output_details import (
    build_case600_official_input_extraction_manifest_7_2,
    compare_case600_excel_cached_output_to_clause72_reference_7_2,
    extract_case600_excel_output_details_cached_metrics_7_2,
    load_case600_official_input_or_excel_macro_output_details_metadata_v0_70,
    summarize_external_code_case600_official_input_or_excel_macro_output_details_v0_70,
    write_external_code_case600_official_input_or_excel_macro_output_details_report_files,
)

from .external_code_case600_excel_v3_exact_input_mapping import (
    assess_case600_excel_v3_external_code_exactness_7_3,
    build_case600_excel_v3_input_source_manifest_7_2,
    build_case600_excel_v3_to_external_code_payload_contract_7_3,
    load_case600_excel_v3_exact_input_mapping_metadata_v0_71,
    summarize_case600_excel_v3_to_external_code_exact_input_mapping_v0_71,
    write_case600_excel_v3_to_external_code_exact_input_mapping_report_files,
)


from .excel_only_validation_policy import (
    assess_code_txt_deprecation_status_v0_72,
    build_excel_only_neutral_extraction_schema_7_2,
    build_excel_only_source_manifest_7_2,
    build_excel_only_validation_workflow_7_2,
    load_excel_only_validation_policy_metadata_v0_72,
    summarize_excel_only_validation_policy_v0_72,
    write_excel_only_validation_policy_report_files,
)


from .best940_v293_single_workbook_validation import (
    build_best940_v293_neutral_schema_route_7_2,
    build_best940_v293_single_workbook_source_register_7_2,
    compare_best940_v293_cached_outputs_to_clause72_reference_7_2,
    extract_best940_v293_cached_reference_outputs_7_2,
    load_best940_v293_single_workbook_metadata_v0_73,
    summarize_best940_v293_single_workbook_validation_v0_73,
    write_best940_v293_single_workbook_validation_report_files,
)

__all__.extend([
    "build_best940_v293_neutral_schema_route_7_2",
    "build_best940_v293_single_workbook_source_register_7_2",
    "compare_best940_v293_cached_outputs_to_clause72_reference_7_2",
    "extract_best940_v293_cached_reference_outputs_7_2",
    "load_best940_v293_single_workbook_metadata_v0_73",
    "summarize_best940_v293_single_workbook_validation_v0_73",
    "write_best940_v293_single_workbook_validation_report_files",
])

from .best940_v293_neutral_input_extraction import (
    aggregate_hourly_signed_loads_by_month_v0_74,
    assess_best940_v293_package_thermal_solver_gate_v0_74,
    build_best940_v293_neutral_case_schema_v0_74,
    compare_package_postprocessing_to_cached_output_m_v0_74,
    load_best940_v293_neutral_input_extraction_metadata_v0_74,
    summarize_best940_v293_neutral_input_extraction_v0_74,
    write_best940_v293_neutral_input_extraction_report_files,
)

__all__ += [
    "aggregate_hourly_signed_loads_by_month_v0_74",
    "assess_best940_v293_package_thermal_solver_gate_v0_74",
    "build_best940_v293_neutral_case_schema_v0_74",
    "compare_package_postprocessing_to_cached_output_m_v0_74",
    "load_best940_v293_neutral_input_extraction_metadata_v0_74",
    "summarize_best940_v293_neutral_input_extraction_v0_74",
    "write_best940_v293_neutral_input_extraction_report_files",
]

from .best940_v293_full_solver_binding import (
    build_best940_v293_hourly_solver_binding_manifest_v0_75,
    build_best940_v293_package_solver_input_contract_v0_75,
    compare_best940_v293_package_solver_status_to_cached_excel_v0_75,
    load_best940_v293_full_solver_binding_metadata_v0_75,
    summarize_best940_v293_full_solver_binding_v0_75,
    validate_best940_v293_solver_binding_completeness_v0_75,
    write_best940_v293_full_solver_binding_report_files,
)

__all__ += [
    "build_best940_v293_hourly_solver_binding_manifest_v0_75",
    "build_best940_v293_package_solver_input_contract_v0_75",
    "compare_best940_v293_package_solver_status_to_cached_excel_v0_75",
    "load_best940_v293_full_solver_binding_metadata_v0_75",
    "summarize_best940_v293_full_solver_binding_v0_75",
    "validate_best940_v293_solver_binding_completeness_v0_75",
    "write_best940_v293_full_solver_binding_report_files",
]


from .best940_v293_full_time_loop_execution import (
    compare_best940_v293_package_time_loop_to_cached_excel_v0_76,
    execute_best940_v293_package_time_loop_v0_76,
    extract_best940_v293_9504_hour_input_vectors_v0_76,
    load_best940_v293_full_time_loop_execution_metadata_v0_76,
    summarize_best940_v293_full_time_loop_execution_v0_76,
    write_best940_v293_full_time_loop_execution_report_files,
)

__all__ += [
    "compare_best940_v293_package_time_loop_to_cached_excel_v0_76",
    "execute_best940_v293_package_time_loop_v0_76",
    "extract_best940_v293_9504_hour_input_vectors_v0_76",
    "load_best940_v293_full_time_loop_execution_metadata_v0_76",
    "summarize_best940_v293_full_time_loop_execution_v0_76",
    "write_best940_v293_full_time_loop_execution_report_files",
]

from .best940_v293_output_details_node_temperature_comparison import (
    compare_best940_v293_output_details_node_temperatures_v0_77,
    execute_best940_v293_selected_node_temperature_time_loop_v0_77,
    extract_best940_v293_output_details_node_temperature_reference_v0_77,
    load_best940_v293_output_details_node_temperature_metadata_v0_77,
    summarize_best940_v293_output_details_node_temperature_comparison_v0_77,
    write_best940_v293_output_details_node_temperature_report_files,
)

__all__ += [
    "compare_best940_v293_output_details_node_temperatures_v0_77",
    "execute_best940_v293_selected_node_temperature_time_loop_v0_77",
    "extract_best940_v293_output_details_node_temperature_reference_v0_77",
    "load_best940_v293_output_details_node_temperature_metadata_v0_77",
    "summarize_best940_v293_output_details_node_temperature_comparison_v0_77",
    "write_best940_v293_output_details_node_temperature_report_files",
]

from .best940_v293_validation_status_hardening import (
    assess_best940_v293_final_validation_gate_v0_78,
    build_best940_v293_validation_status_matrix_v0_78,
    compare_best940_v293_clause72_reference_tables_screening_v0_78,
    load_best940_v293_validation_status_hardening_metadata_v0_78,
    summarize_best940_v293_validation_status_hardening_v0_78,
    write_best940_v293_validation_status_hardening_report_files,
)

__all__ += [
    "assess_best940_v293_final_validation_gate_v0_78",
    "build_best940_v293_validation_status_matrix_v0_78",
    "compare_best940_v293_clause72_reference_tables_screening_v0_78",
    "load_best940_v293_validation_status_hardening_metadata_v0_78",
    "summarize_best940_v293_validation_status_hardening_v0_78",
    "write_best940_v293_validation_status_hardening_report_files",
]

from .best600_single_workbook_route import (
    assess_best600_single_workbook_validation_gate_v0_79,
    compare_best600_clause72_reference_tables_screening_v0_79,
    extract_best600_cached_output_targets_v0_79,
    load_best600_single_workbook_route_metadata_v0_79,
    select_best600_single_workbook_source_v0_79,
    summarize_best600_single_workbook_route_v0_79,
    write_best600_single_workbook_route_report_files,
)

__all__ += [
    "assess_best600_single_workbook_validation_gate_v0_79",
    "compare_best600_clause72_reference_tables_screening_v0_79",
    "extract_best600_cached_output_targets_v0_79",
    "load_best600_single_workbook_route_metadata_v0_79",
    "select_best600_single_workbook_source_v0_79",
    "summarize_best600_single_workbook_route_v0_79",
    "write_best600_single_workbook_route_report_files",
]

from .best600_v300_full_time_loop_execution import (
    compare_best600_v300_package_time_loop_to_cached_excel_v0_80,
    execute_best600_v300_package_time_loop_v0_80,
    extract_best600_v300_9504_hour_input_vectors_v0_80,
    load_best600_v300_full_time_loop_execution_metadata_v0_80,
    summarize_best600_v300_full_time_loop_execution_v0_80,
    write_best600_v300_full_time_loop_execution_report_files,
)

__all__ += [
    "compare_best600_v300_package_time_loop_to_cached_excel_v0_80",
    "execute_best600_v300_package_time_loop_v0_80",
    "extract_best600_v300_9504_hour_input_vectors_v0_80",
    "load_best600_v300_full_time_loop_execution_metadata_v0_80",
    "summarize_best600_v300_full_time_loop_execution_v0_80",
    "write_best600_v300_full_time_loop_execution_report_files",
]

from .best600_v300_output_details_node_temperature_comparison import (
    compare_best600_v300_output_details_node_temperatures_v0_81,
    execute_best600_v300_selected_node_temperature_time_loop_v0_81,
    extract_best600_v300_output_details_node_temperature_reference_v0_81,
    load_best600_v300_output_details_node_temperature_metadata_v0_81,
    summarize_best600_v300_output_details_node_temperature_comparison_v0_81,
    write_best600_v300_output_details_node_temperature_report_files,
)

__all__ += [
    "compare_best600_v300_output_details_node_temperatures_v0_81",
    "execute_best600_v300_selected_node_temperature_time_loop_v0_81",
    "extract_best600_v300_output_details_node_temperature_reference_v0_81",
    "load_best600_v300_output_details_node_temperature_metadata_v0_81",
    "summarize_best600_v300_output_details_node_temperature_comparison_v0_81",
    "write_best600_v300_output_details_node_temperature_report_files",
]

from .best600_v300_output_details_root_cause import (
    assess_best600_v300_output_details_layer_capacity_hypothesis_v0_82,
    assess_best600_v300_output_details_node_mapping_hypothesis_v0_82,
    build_best600_v300_output_details_timestep_offset_diagnosis_v0_82,
    compare_best600_v300_output_details_with_corrected_time_index_v0_82,
    load_best600_v300_output_details_root_cause_metadata_v0_82,
    summarize_best600_v300_output_details_root_cause_v0_82,
    write_best600_v300_output_details_root_cause_report_files,
)

__all__ += [
    "assess_best600_v300_output_details_layer_capacity_hypothesis_v0_82",
    "assess_best600_v300_output_details_node_mapping_hypothesis_v0_82",
    "build_best600_v300_output_details_timestep_offset_diagnosis_v0_82",
    "compare_best600_v300_output_details_with_corrected_time_index_v0_82",
    "load_best600_v300_output_details_root_cause_metadata_v0_82",
    "summarize_best600_v300_output_details_root_cause_v0_82",
    "write_best600_v300_output_details_root_cause_report_files",
]

from .best600_v300_corrected_validation_matrix import (
    assess_best600_v300_corrected_validation_claim_gate_v0_83,
    build_best600_v300_corrected_validation_status_matrix_v0_83,
    compare_best600_v300_corrected_output_details_equivalence_v0_83,
    load_best600_v300_corrected_validation_matrix_metadata_v0_83,
    summarize_best600_v300_corrected_validation_matrix_v0_83,
    write_best600_v300_corrected_validation_matrix_report_files,
)

__all__ += [
    "assess_best600_v300_corrected_validation_claim_gate_v0_83",
    "build_best600_v300_corrected_validation_status_matrix_v0_83",
    "compare_best600_v300_corrected_output_details_equivalence_v0_83",
    "load_best600_v300_corrected_validation_matrix_metadata_v0_83",
    "summarize_best600_v300_corrected_validation_matrix_v0_83",
    "write_best600_v300_corrected_validation_matrix_report_files",
]

from .best900_validation import (
    assess_best900_validation_claim_gate_v0_84,
    assess_best900_validation_source_availability_v0_84,
    build_best900_validation_status_matrix_v0_84,
    extract_best900_input_workbook_manifest_v0_84,
    get_best900_clause72_reference_targets_v0_84,
    load_best900_validation_metadata_v0_84,
    summarize_best900_validation_v0_84,
    write_best900_validation_report_files,
)

__all__ += [
    "assess_best900_validation_claim_gate_v0_84",
    "assess_best900_validation_source_availability_v0_84",
    "build_best900_validation_status_matrix_v0_84",
    "extract_best900_input_workbook_manifest_v0_84",
    "get_best900_clause72_reference_targets_v0_84",
    "load_best900_validation_metadata_v0_84",
    "summarize_best900_validation_v0_84",
    "write_best900_validation_report_files",
]

from .best900_v230_input_binding import (
    assess_best900_v230_9504_hour_binding_completeness_v0_85,
    assess_best900_v230_binding_claim_gate_v0_85,
    build_best900_v230_9504_hour_solver_input_binding_v0_85,
    build_best900_v230_binding_status_matrix_v0_85,
    extract_best900_drycold_climate_binding_v0_85,
    extract_best900_v230_9504_hour_profile_vectors_v0_85,
    extract_best900_v230_element_table_binding_v0_85,
    load_best900_v230_input_binding_metadata_v0_85,
    summarize_best900_v230_input_binding_v0_85,
    write_best900_v230_input_binding_report_files,
)

__all__ += [
    "assess_best900_v230_9504_hour_binding_completeness_v0_85",
    "assess_best900_v230_binding_claim_gate_v0_85",
    "build_best900_v230_9504_hour_solver_input_binding_v0_85",
    "build_best900_v230_binding_status_matrix_v0_85",
    "extract_best900_drycold_climate_binding_v0_85",
    "extract_best900_v230_9504_hour_profile_vectors_v0_85",
    "extract_best900_v230_element_table_binding_v0_85",
    "load_best900_v230_input_binding_metadata_v0_85",
    "summarize_best900_v230_input_binding_v0_85",
    "write_best900_v230_input_binding_report_files",
]

from .best900_v230_clause72_time_loop_execution import (
    assess_best900_v230_clause72_claim_gate_v0_86,
    build_best900_v230_clause72_validation_status_matrix_v0_86,
    build_best900_v230_executable_neutral_case_v0_86,
    compare_best900_v230_time_loop_against_clause72_reference_v0_86,
    execute_best900_v230_package_time_loop_v0_86,
    load_best900_v230_clause72_time_loop_metadata_v0_86,
    summarize_best900_v230_clause72_time_loop_execution_v0_86,
    write_best900_v230_clause72_time_loop_execution_report_files,
)

from .best900_v230_discrepancy_root_cause import (
    assess_best900_v230_discrepancy_claim_gate_v0_87,
    build_best900_v230_discrepancy_status_matrix_v0_87,
    evaluate_best900_v230_discrepancy_root_cause_v0_87,
    load_best900_v230_discrepancy_root_cause_metadata_v0_87,
    summarize_best900_v230_discrepancy_root_cause_v0_87,
    write_best900_v230_discrepancy_root_cause_report_files,
)

from .best600_best940_monthly_method_cached_validation import (
    evaluate_best600_best940_monthly_method_cached_validation_v0_88,
    load_best600_best940_monthly_method_cached_data_v0_88,
    summarize_best600_best940_monthly_method_cached_validation_v0_88,
    write_best600_best940_monthly_method_cached_validation_report_files,
)

from .full_standard_audit_and_preprocessor_roadmap import (
    list_integration_roadmap_phases_v0_90,
    list_preprocessor_insertion_points_v0_90,
    load_full_standard_audit_and_preprocessor_roadmap_v0_90,
    summarize_full_standard_audit_v0_90,
    write_full_standard_audit_and_preprocessor_roadmap_report_files,
)

from .preprocessor_contracts import (
    AdaptiveStateContract,
    ElementThermalPropertiesContract,
    GroundBoundaryContract,
    HourlyClimateAndSolarContract,
    PreprocessorTraceabilityReference,
    SolverInputContract,
    SolverResultContract,
    SolverSettingsContract,
    TransparentElementContract,
    UseProfileContract,
    list_preprocessor_contract_blocks_v0_91,
    list_preprocessor_schema_files_v0_91,
    list_public_api_objects_v0_91,
    load_preprocessor_contract_schema_hardening_v0_91,
    summarize_preprocessor_contract_schema_hardening_v0_91,
    validate_preprocessor_contract_example_v0_91,
    write_preprocessor_contract_schema_hardening_report_files,
)

from .preprocessor_orchestrator_stub import (
    build_solver_input_contract_from_example_v0_92,
    load_orchestrator_minimal_example_v0_92,
    load_preprocessor_orchestrator_stub_v0_92,
    run_iso52016_hourly_solver_orchestrator_stub_v0_92,
    summarize_preprocessor_orchestrator_stub_v0_92,
    validate_orchestrator_contract_bundle_v0_92,
    write_preprocessor_orchestrator_stub_report_files,
)

from .strict_ground_element_node_mapper import (
    GroundElementStrictNodeInput,
    build_strict_ground_node_properties_from_contract_v0_93,
    example_strict_ground_element_v0_93,
    load_strict_ground_element_node_mapper_v0_93,
    map_ground_boundary_contract_to_strict_node_properties_v0_93,
    summarize_strict_ground_element_node_mapper_v0_93,
    validate_strict_ground_element_contract_v0_93,
    write_strict_ground_element_node_mapper_report_files,
)

from .monthly_raw_input_chain_gap_audit import (
    assess_monthly_raw_input_claim_gates_v0_94,
    build_monthly_integration_roadmap_v0_94,
    build_monthly_missing_implementation_matrix_v0_94,
    build_monthly_raw_input_chain_status_matrix_v0_94,
    load_monthly_raw_input_chain_gap_audit_v0_94,
    summarize_monthly_raw_input_chain_gap_audit_v0_94,
    write_monthly_raw_input_chain_gap_audit_report_files,
)

from .monthly_preprocessor_contracts import (
    MonthlyClimateAndSolarContract,
    MonthlyControlContract,
    MonthlyElementThermalPropertiesContract,
    MonthlyGroundBoundaryContract,
    MonthlySolverInputContract,
    MonthlySolverResultContract,
    MonthlyTransparentElementContract,
    MonthlyUseProfileContract,
    build_monthly_solver_input_contract_from_example_v0_95,
    list_monthly_contract_blocks_v0_95,
    load_monthly_preprocessor_contract_example_v0_95,
    load_monthly_preprocessor_contract_schema_hardening_v0_95,
    summarize_monthly_preprocessor_contract_schema_hardening_v0_95,
    validate_monthly_solver_input_contract_v0_95,
    write_monthly_preprocessor_contract_schema_hardening_report_files,
)

from .monthly_solver_facade_stub import (
    list_monthly_facade_stub_handoff_fields_v0_95,
    prepare_monthly_solver_facade_stub_v0_95,
    summarize_monthly_solver_facade_stub_v0_95,
    write_monthly_solver_facade_stub_report_files,
)

from .monthly_preprocessor_orchestrator import (
    execute_monthly_contract_to_helper_binding_v0_96,
    load_monthly_preprocessor_orchestrator_binding_v0_96,
    monthly_contract_to_integrated_monthly_cases_v0_96,
    summarize_monthly_preprocessor_orchestrator_binding_v0_96,
    validate_monthly_contract_for_helper_binding_v0_96,
    write_monthly_preprocessor_orchestrator_binding_report_files,
)
