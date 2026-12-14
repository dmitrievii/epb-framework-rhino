from __future__ import annotations

import json
import sys
from pathlib import Path

from standard_core.tables import (
    get_table_b5_default_ventilation_contribution_factor,
    get_table_b6_spatial_temperature_averaging_defaults,
    get_table_b7_default_thermal_coupling_selection,
)
from standard_core.residential_spatial_average import (
    adjusted_heating_setpoint_spatial_average_from_heat_transfer_c,
    cooling_setpoint_spatial_average_c,
)
from standard_core.unconditioned_zones import (
    heat_transfer_to_external_with_default_ventilation_w_k,
    monthly_temperature_unconditioned_zone_from_heat_transfer_c,
)
from standard_core.zoning import SpaceGeometryInput, aggregate_thermal_zone_geometry
from standard_core.thermal_coupling import summarize_thermal_coupling_input

from standard_core.monthly_energy import summarize_monthly_energy_need_core_6_6_4
from standard_core.monthly_transmission import summarize_monthly_transmission_heat_transfer_6_6_5
from standard_core.monthly_ventilation import summarize_monthly_ventilation_heat_transfer_6_6_6
from standard_core.monthly_internal_gains import summarize_monthly_internal_heat_gains_6_6_7
from standard_core.monthly_solar_heat_gains import summarize_monthly_solar_heat_gains_6_6_8
from standard_core.monthly_heat_capacity import summarize_monthly_internal_effective_heat_capacity_6_6_9
from standard_core.monthly_utilization_factors import summarize_monthly_utilization_factors_6_6_10
from standard_core.monthly_intermittency import summarize_monthly_calculation_temperature_and_intermittency_6_6_11
from standard_core.monthly_overheating_indicator import summarize_monthly_overheating_indicator_6_6_12
from standard_core.monthly_season_length_and_humidification import summarize_monthly_season_length_and_humidification_6_6_13_6_6_14
from standard_core.monthly_wrapper import summarize_monthly_wrapper_6_6_integrated_precheck
from standard_core.monthly_annual_loop import summarize_monthly_annual_loop_6_6
from standard_core.monthly_input_builder import (
    summarize_annual_raw_zone_input_builder,
    summarize_monthly_raw_zone_input_builder,
)
from standard_core.annex_e_windows import summarize_annex_e_windows_and_special_elements_start
from standard_core.annex_f_shading import summarize_annex_f_solar_shading_reduction_factors_start
from standard_core.annex_g_dynamic import summarize_annex_g_dynamic_transparent_building_elements_start
from standard_core.hourly_method import summarize_hourly_method_scaffold_6_5
from standard_core.hourly_load_control import summarize_hourly_load_control_6_5_5_start
from standard_core.hourly_zone_energy_balance import summarize_hourly_zone_energy_balance_6_5_6_start
from standard_core.hourly_building_element_balance import summarize_hourly_building_element_balance_6_5_6_3
from standard_core.materials_boundary_conditions import summarize_material_boundary_condition_input_tables
from standard_core.hourly_node_properties import summarize_hourly_node_properties_6_5_7
from standard_core.hourly_thermal_transmission import summarize_hourly_thermal_transmission_properties_6_5_8
from standard_core.hourly_adjacent_unconditioned_temperature import summarize_hourly_adjacent_unconditioned_zone_temperature_6_5_9
from standard_core.hourly_ventilation import summarize_hourly_ventilation_heat_transfer_supply_moisture_6_5_10
from standard_core.hourly_internal_environment_capacity import summarize_hourly_internal_environment_capacity_6_5_11
from standard_core.hourly_internal_heat_gains import summarize_hourly_internal_heat_gains_6_5_12
from standard_core.hourly_solar_gains import summarize_hourly_solar_gains_6_5_13
from standard_core.hourly_moisture import summarize_hourly_moisture_content_and_latent_heat_load_6_5_14
from standard_core.hourly_key_monthly_data import summarize_hourly_key_monthly_data_from_hourly_output_6_5_15
from standard_core.quality_control_report import (
    summarize_quality_control_calculation_report_7_1,
    write_quality_control_report_files,
)
from standard_core.hourly_verification_cases import (
    summarize_hourly_method_verification_cases_7_2_scaffold,
    write_verification_scaffold_report_files,
)
from standard_core.hourly_alternative_validation import (
    summarize_hourly_method_validation_alternative_procedures_7_3,
    write_alternative_validation_report_files,
)
from standard_core.compliance_check import (
    summarize_compliance_check_clause_8,
    write_compliance_check_report_files,
)
from standard_core.table_metadata_closure import summarize_non_annex_f_g_table_metadata_closure
from standard_core.hourly_solver_integration_plan import (
    summarize_hourly_solver_integration_plan_clause_6_5,
    write_hourly_solver_integration_plan_report_files,
)
from standard_core.hourly_state_vector import (
    summarize_hourly_solver_state_vector_and_node_indexing_6_5_6_1,
    write_hourly_state_vector_report_files,
)
from standard_core.hourly_matrix_assembly_scaffold import (
    summarize_hourly_solver_matrix_assembly_scaffold_6_5_6_2_6_5_6_3,
    write_hourly_matrix_assembly_scaffold_report_files,
)
from standard_core.hourly_zone_air_balance_coefficients import (
    summarize_hourly_solver_zone_air_balance_row_coefficients_6_5_6_2,
    write_hourly_zone_air_balance_coefficients_report_files,
)
from standard_core.hourly_element_internal_surface_coefficients import (
    summarize_hourly_solver_element_internal_surface_row_coefficients_6_5_6_3,
    write_hourly_element_internal_surface_coefficients_report_files,
)
from standard_core.hourly_element_inside_node_coefficients import (
    summarize_hourly_solver_element_inside_node_row_coefficients_6_5_6_3,
    write_hourly_element_inside_node_coefficients_report_files,
)
from standard_core.hourly_element_external_surface_coefficients import (
    summarize_hourly_solver_element_external_surface_row_coefficients_6_5_6_3,
    write_hourly_element_external_surface_coefficients_report_files,
)
from standard_core.hourly_internal_partition_external_surface_override import (
    summarize_hourly_solver_internal_partition_external_surface_override_6_5_6_3,
    write_internal_partition_external_surface_override_report_files,
)
from standard_core.hourly_complete_element_row_set import (
    summarize_hourly_solver_complete_element_row_set_6_5_6_3,
    write_hourly_complete_element_row_set_report_files,
)
from standard_core.hourly_full_matrix_assembly import (
    summarize_hourly_solver_full_matrix_assembly_6_5_6,
    write_hourly_full_matrix_assembly_report_files,
)
from standard_core.hourly_linear_solution import (
    summarize_hourly_solver_linear_solution_6_5_6_1,
    write_hourly_linear_solution_report_files,
)
from standard_core.hourly_single_step_result_extraction import (
    build_single_step_result_extraction_summary_35_36_37,
    write_hourly_single_step_result_extraction_report_files,
)
from standard_core.hourly_time_loop_scaffold import (
    summarize_hourly_solver_time_loop_scaffold_6_5_4_6_5_5_6_5_6,
    write_hourly_time_loop_scaffold_report_files,
)
from standard_core.hourly_dynamic_previous_state_reassembly import (
    summarize_hourly_solver_dynamic_previous_state_matrix_reassembly_6_5_6,
    write_hourly_dynamic_previous_state_reassembly_report_files,
)
from standard_core.hourly_load_control_iteration import (
    summarize_hourly_solver_load_control_iteration_6_5_5,
    write_hourly_load_control_iteration_report_files,
)
from standard_core.hourly_energy_need_postprocessing import (
    summarize_hourly_energy_need_postprocessing_6_5_4_2_6_5_15,
    write_hourly_energy_need_postprocessing_report_files,
)
from standard_core.hourly_verification_input_package import (
    summarize_hourly_method_verification_case_input_package_7_2,
    write_hourly_verification_input_package_report_files,
)
from standard_core.hourly_verification_reference_digitization import (
    summarize_hourly_method_verification_reference_tables_23_26_and_28_34_digitization,
    write_hourly_verification_reference_digitization_report_files,
)
from standard_core.hourly_verification_runner_check import (
    summarize_hourly_method_verification_runner_clause_7_2_check,
    write_hourly_verification_runner_check_report_files,
)
from standard_core.hourly_verification_case600_execution_trial import (
    summarize_clause72_case600_execution_trial,
    write_case600_execution_trial_report_files,
)
from standard_core.hourly_verification_case600_solver_binding import (
    summarize_clause72_case600_solver_generated_execution_binding,
    write_case600_solver_binding_report_files,
)
from standard_core.hourly_verification_case600_full_year_input_route import (
    summarize_clause72_case600_full_year_hourly_input_route,
    write_case600_full_year_input_route_report_files,
)
from standard_core.external_validation_intake import (
    summarize_external_validation_intake_v0_67,
    write_external_validation_intake_report_files,
)
from standard_core.external_code_case600_adapter import (
    summarize_external_code_case600_adapter_7_2,
    write_external_code_case600_adapter_report_files,
)
from standard_core.external_code_case600_reference_comparison import (
    summarize_external_code_case600_reference_comparison_v0_69,
    write_external_code_case600_reference_comparison_report_files,
)
from standard_core.external_code_case600_official_input_or_excel_macro_output_details import (
    summarize_external_code_case600_official_input_or_excel_macro_output_details_v0_70,
    write_external_code_case600_official_input_or_excel_macro_output_details_report_files,
)
from standard_core.external_code_case600_excel_v3_exact_input_mapping import (
    summarize_case600_excel_v3_to_external_code_exact_input_mapping_v0_71,
    write_case600_excel_v3_to_external_code_exact_input_mapping_report_files,
)
from standard_core.excel_only_validation_policy import (
    summarize_excel_only_validation_policy_v0_72,
    write_excel_only_validation_policy_report_files,
)
from standard_core.best940_v293_neutral_input_extraction import (
    summarize_best940_v293_neutral_input_extraction_v0_74,
    write_best940_v293_neutral_input_extraction_report_files,
)
from standard_core.best940_v293_full_time_loop_execution import summarize_best940_v293_full_time_loop_execution_v0_76, write_best940_v293_full_time_loop_execution_report_files
from standard_core.best600_v300_full_time_loop_execution import summarize_best600_v300_full_time_loop_execution_v0_80
from standard_core.best600_v300_output_details_node_temperature_comparison import summarize_best600_v300_output_details_node_temperature_comparison_v0_81
from standard_core.best940_v293_full_solver_binding import (
    summarize_best940_v293_full_solver_binding_v0_75,
    write_best940_v293_full_solver_binding_report_files,
)
from standard_core.annex_d_thermal_coupling import (
    actual_mean_temperature_iteration_status,
    initial_actual_mean_temperatures_from_setpoints_c,
    monthly_interzone_coupling_terms_kwh,
)


def _validate_minimal_case(data: dict, schema: dict) -> list[str]:
    errors: list[str] = []
    for key in schema.get("required", []):
        if key not in data:
            errors.append(f"Missing required field: {key}")
    if data.get("standard") != schema["properties"]["standard"]["const"]:
        errors.append("standard does not match schema const")
    if data.get("calculation_method") not in schema["properties"]["calculation_method"]["enum"]:
        errors.append("calculation_method is not allowed")
    if data.get("audit_mode") not in schema["properties"]["audit_mode"]["enum"]:
        errors.append("audit_mode is not allowed")
    assessed = data.get("assessed_object")
    if not isinstance(assessed, dict):
        errors.append("assessed_object must be an object")
    else:
        for key in schema["properties"]["assessed_object"]["required"]:
            if not isinstance(assessed.get(key), str) or not assessed.get(key):
                errors.append(f"assessed_object.{key} must be a non-empty string")
    spaces = data.get("elementary_spaces")
    if not isinstance(spaces, list) or not spaces:
        errors.append("elementary_spaces must be a non-empty list")
    else:
        for i, space in enumerate(spaces):
            for key in ["space_id", "space_category", "useful_floor_area_m2", "air_volume_m3"]:
                if key not in space:
                    errors.append(f"elementary_spaces[{i}] missing {key}")
            for key in ["useful_floor_area_m2", "air_volume_m3"]:
                value = space.get(key)
                if not isinstance(value, (int, float)) or value < 0:
                    errors.append(f"elementary_spaces[{i}].{key} must be a non-negative number")
    zones = data.get("thermal_zones")
    known_zone_ids = set()
    if not isinstance(zones, list) or not zones:
        errors.append("thermal_zones must be a non-empty list")
    else:
        known_space_ids = {space.get("space_id") for space in spaces or [] if isinstance(space, dict)}
        for i, zone in enumerate(zones):
            for key in ["zone_id", "space_ids", "useful_floor_area_m2", "air_volume_m3"]:
                if key not in zone:
                    errors.append(f"thermal_zones[{i}] missing {key}")
            if isinstance(zone.get("zone_id"), str) and zone.get("zone_id"):
                known_zone_ids.add(zone["zone_id"])
            if not isinstance(zone.get("space_ids"), list) or not zone.get("space_ids"):
                errors.append(f"thermal_zones[{i}].space_ids must be a non-empty list")
            else:
                missing = set(zone["space_ids"]) - known_space_ids
                if missing:
                    errors.append(f"thermal_zones[{i}].space_ids contains unknown ids: {sorted(missing)}")
            for key in ["useful_floor_area_m2", "air_volume_m3"]:
                value = zone.get(key)
                if not isinstance(value, (int, float)) or value < 0:
                    errors.append(f"thermal_zones[{i}].{key} must be a non-negative number")


    residential = data.get("residential_spatial_temperature_averaging")
    if residential is not None:
        if not isinstance(residential, dict):
            errors.append("residential_spatial_temperature_averaging must be an object when provided")
        else:
            required_keys = [
                "option",
                "transmission_heat_transfer_w_k",
                "ventilation_heat_transfer_w_k",
                "useful_floor_area_m2",
                "full_conditioning_heating_setpoint_c",
                "monthly_external_air_temperature_c",
                "full_conditioning_cooling_setpoint_c",
            ]
            for key in required_keys:
                if key not in residential:
                    errors.append(f"residential_spatial_temperature_averaging missing {key}")
            if residential.get("option") not in {"B_single_zone_adjustment"}:
                errors.append("residential_spatial_temperature_averaging.option must be B_single_zone_adjustment in v0.5")
            for key in [
                "transmission_heat_transfer_w_k",
                "ventilation_heat_transfer_w_k",
                "useful_floor_area_m2",
                "full_conditioning_heating_setpoint_c",
                "monthly_external_air_temperature_c",
                "full_conditioning_cooling_setpoint_c",
            ]:
                if key in residential and not isinstance(residential.get(key), (int, float)):
                    errors.append(f"residential_spatial_temperature_averaging.{key} must be numeric")
            if not residential.get("use_table_b6_defaults", False):
                for key in ["fraction_time_moderate_conditioning", "fraction_space_moderate_conditioning", "internal_heat_transfer_coefficient_w_m2k"]:
                    if key not in residential:
                        errors.append(f"residential_spatial_temperature_averaging missing {key} because use_table_b6_defaults is false")
                    elif not isinstance(residential.get(key), (int, float)):
                        errors.append(f"residential_spatial_temperature_averaging.{key} must be numeric")

    adjacent = data.get("adjacent_unconditioned_zones", [])
    if adjacent is not None:
        if not isinstance(adjacent, list):
            errors.append("adjacent_unconditioned_zones must be a list when provided")
        else:
            for i, item in enumerate(adjacent):
                if not isinstance(item, dict):
                    errors.append(f"adjacent_unconditioned_zones[{i}] must be an object")
                    continue
                for key in ["unconditioned_zone_id", "external_air_temperature_c", "calculation_temperatures_adjacent_conditioned_zones_c", "heat_transfer_conditioned_to_unconditioned_w_k"]:
                    if key not in item:
                        errors.append(f"adjacent_unconditioned_zones[{i}] missing {key}")
                if not isinstance(item.get("unconditioned_zone_id"), str) or not item.get("unconditioned_zone_id"):
                    errors.append(f"adjacent_unconditioned_zones[{i}].unconditioned_zone_id must be a non-empty string")
                for key in ["external_air_temperature_c", "heat_transfer_unconditioned_to_external_w_k", "transmission_heat_transfer_unconditioned_to_external_w_k", "ventilation_contribution_factor"]:
                    if key in item and not isinstance(item.get(key), (int, float)):
                        errors.append(f"adjacent_unconditioned_zones[{i}].{key} must be numeric")
                if "heat_transfer_unconditioned_to_external_w_k" not in item and "transmission_heat_transfer_unconditioned_to_external_w_k" not in item:
                    errors.append(f"adjacent_unconditioned_zones[{i}] must provide either direct external heat transfer or transmission heat transfer")
                temps = item.get("calculation_temperatures_adjacent_conditioned_zones_c")
                coeffs = item.get("heat_transfer_conditioned_to_unconditioned_w_k")
                if not isinstance(temps, dict) or not temps:
                    errors.append(f"adjacent_unconditioned_zones[{i}].calculation_temperatures_adjacent_conditioned_zones_c must be a non-empty object")
                if not isinstance(coeffs, dict) or not coeffs:
                    errors.append(f"adjacent_unconditioned_zones[{i}].heat_transfer_conditioned_to_unconditioned_w_k must be a non-empty object")
                if isinstance(temps, dict) and isinstance(coeffs, dict):
                    if set(temps) != set(coeffs):
                        errors.append(f"adjacent_unconditioned_zones[{i}] temperature and heat-transfer zone ids must match")
                    unknown = set(temps) - known_zone_ids
                    if unknown:
                        errors.append(f"adjacent_unconditioned_zones[{i}] references unknown thermal zone ids: {sorted(unknown)}")
                    for zone_id, value in coeffs.items():
                        if not isinstance(value, (int, float)) or value < 0:
                            errors.append(f"adjacent_unconditioned_zones[{i}].heat_transfer_conditioned_to_unconditioned_w_k[{zone_id}] must be non-negative numeric")


    thermal_coupling = data.get("thermal_coupling")
    if thermal_coupling is not None:
        if not isinstance(thermal_coupling, dict):
            errors.append("thermal_coupling must be an object when provided")
        else:
            selection = thermal_coupling.get("selection")
            if selection not in {"thermally_uncoupled", "thermally_coupled", "both_methods_allowed"}:
                errors.append("thermal_coupling.selection must be thermally_uncoupled, thermally_coupled, or both_methods_allowed")
            if "use_table_b7_default" in thermal_coupling and not isinstance(thermal_coupling.get("use_table_b7_default"), bool):
                errors.append("thermal_coupling.use_table_b7_default must be boolean")
            props = thermal_coupling.get("coupling_properties", [])
            if props is not None and not isinstance(props, list):
                errors.append("thermal_coupling.coupling_properties must be a list when provided")
            elif isinstance(props, list):
                for i, prop in enumerate(props):
                    if not isinstance(prop, dict):
                        errors.append(f"thermal_coupling.coupling_properties[{i}] must be an object")
                        continue
                    for key in ["zone_from_id", "zone_to_id", "transmission_heat_transfer_w_k", "ventilation_heat_transfer_from_to_w_k", "ventilation_heat_transfer_to_from_w_k"]:
                        if key not in prop:
                            errors.append(f"thermal_coupling.coupling_properties[{i}] missing {key}")
                    for key in ["zone_from_id", "zone_to_id"]:
                        if key in prop and (not isinstance(prop.get(key), str) or not prop.get(key)):
                            errors.append(f"thermal_coupling.coupling_properties[{i}].{key} must be a non-empty string")
                    for key in ["transmission_heat_transfer_w_k", "ventilation_heat_transfer_from_to_w_k", "ventilation_heat_transfer_to_from_w_k"]:
                        if key in prop and (not isinstance(prop.get(key), (int, float)) or prop.get(key) < 0):
                            errors.append(f"thermal_coupling.coupling_properties[{i}].{key} must be a non-negative number")
                    if isinstance(prop.get("zone_from_id"), str) and prop.get("zone_from_id") not in known_zone_ids:
                        errors.append(f"thermal_coupling.coupling_properties[{i}].zone_from_id references an unknown thermal zone")
                    if isinstance(prop.get("zone_to_id"), str) and prop.get("zone_to_id") not in known_zone_ids:
                        errors.append(f"thermal_coupling.coupling_properties[{i}].zone_to_id references an unknown thermal zone")


    monthly_transmission = data.get("monthly_transmission_heat_transfer")
    if monthly_transmission is not None:
        if not isinstance(monthly_transmission, dict):
            errors.append("monthly_transmission_heat_transfer must be an object when provided")
        else:
            required_keys = [
                "zone_id",
                "ground_heat_transfer_coefficient_w_k",
                "calculation_temperature_heating_c",
                "calculation_temperature_cooling_c",
                "monthly_external_air_temperature_c",
                "annual_external_air_temperature_c",
                "duration_h",
            ]
            for key in required_keys:
                if key not in monthly_transmission:
                    errors.append(f"monthly_transmission_heat_transfer missing {key}")
            if monthly_transmission.get("zone_id") not in known_zone_ids:
                errors.append("monthly_transmission_heat_transfer.zone_id references an unknown thermal zone")
            for key in ["ground_heat_transfer_coefficient_w_k", "duration_h"]:
                if key in monthly_transmission and (not isinstance(monthly_transmission.get(key), (int, float)) or monthly_transmission.get(key) < 0):
                    errors.append(f"monthly_transmission_heat_transfer.{key} must be a non-negative number")
            if "duration_h" in monthly_transmission and isinstance(monthly_transmission.get("duration_h"), (int, float)) and monthly_transmission.get("duration_h") <= 0:
                errors.append("monthly_transmission_heat_transfer.duration_h must be positive")
            for key in ["calculation_temperature_heating_c", "calculation_temperature_cooling_c", "monthly_external_air_temperature_c", "annual_external_air_temperature_c"]:
                if key in monthly_transmission and not isinstance(monthly_transmission.get(key), (int, float)):
                    errors.append(f"monthly_transmission_heat_transfer.{key} must be numeric")
            has_elements = "elements" in monthly_transmission
            has_direct_coeffs = "element_heat_transfer_coefficients_heating_w_k" in monthly_transmission and "element_heat_transfer_coefficients_cooling_w_k" in monthly_transmission
            if not has_elements and not has_direct_coeffs:
                errors.append("monthly_transmission_heat_transfer must provide either elements or both heating/cooling element coefficient lists")
            if has_elements:
                elements = monthly_transmission.get("elements")
                if not isinstance(elements, list) or not elements:
                    errors.append("monthly_transmission_heat_transfer.elements must be a non-empty list")
                else:
                    for i, element in enumerate(elements):
                        if not isinstance(element, dict):
                            errors.append(f"monthly_transmission_heat_transfer.elements[{i}] must be an object")
                            continue
                        for key in ["element_id", "connection_type", "area_m2"]:
                            if key not in element:
                                errors.append(f"monthly_transmission_heat_transfer.elements[{i}] missing {key}")
                        if element.get("connection_type") not in {"outdoor", "external_unconditioned", "internal_unconditioned"}:
                            errors.append(f"monthly_transmission_heat_transfer.elements[{i}].connection_type is unsupported")
                        if "area_m2" in element and (not isinstance(element.get("area_m2"), (int, float)) or element.get("area_m2") < 0):
                            errors.append(f"monthly_transmission_heat_transfer.elements[{i}].area_m2 must be non-negative numeric")
                        if not any(key in element for key in ["u_value_w_m2k", "u_value_heating_w_m2k"]):
                            errors.append(f"monthly_transmission_heat_transfer.elements[{i}] missing u_value_w_m2k or u_value_heating_w_m2k")
                        if not any(key in element for key in ["u_value_w_m2k", "u_value_cooling_w_m2k"]):
                            errors.append(f"monthly_transmission_heat_transfer.elements[{i}] missing u_value_w_m2k or u_value_cooling_w_m2k")
                        for key in ["u_value_w_m2k", "u_value_heating_w_m2k", "u_value_cooling_w_m2k"]:
                            if key in element and (not isinstance(element.get(key), (int, float)) or element.get(key) < 0):
                                errors.append(f"monthly_transmission_heat_transfer.elements[{i}].{key} must be non-negative numeric")
                        if element.get("connection_type") in {"external_unconditioned", "internal_unconditioned"}:
                            b_val = element.get("adjustment_factor_unconditioned_zone")
                            if not isinstance(b_val, (int, float)) or not 0 <= b_val <= 1:
                                errors.append(f"monthly_transmission_heat_transfer.elements[{i}].adjustment_factor_unconditioned_zone must be between 0 and 1")
            if has_direct_coeffs:
                for key in ["element_heat_transfer_coefficients_heating_w_k", "element_heat_transfer_coefficients_cooling_w_k"]:
                    values = monthly_transmission.get(key)
                    if not isinstance(values, list):
                        errors.append(f"monthly_transmission_heat_transfer.{key} must be a list")
                    elif any((not isinstance(value, (int, float)) or value < 0) for value in values):
                        errors.append(f"monthly_transmission_heat_transfer.{key} must contain only non-negative numbers")
            thermal_bridges = monthly_transmission.get("thermal_bridges", [])
            if not isinstance(thermal_bridges, list):
                errors.append("monthly_transmission_heat_transfer.thermal_bridges must be a list")
            else:
                for i, bridge in enumerate(thermal_bridges):
                    if not isinstance(bridge, dict):
                        errors.append(f"monthly_transmission_heat_transfer.thermal_bridges[{i}] must be an object")
                        continue
                    for key in ["length_m", "linear_thermal_transmittance_w_mk"]:
                        if key not in bridge:
                            errors.append(f"monthly_transmission_heat_transfer.thermal_bridges[{i}] missing {key}")
                        elif not isinstance(bridge.get(key), (int, float)) or bridge.get(key) < 0:
                            errors.append(f"monthly_transmission_heat_transfer.thermal_bridges[{i}].{key} must be non-negative numeric")


    monthly_core = data.get("monthly_core_energy_need")
    if monthly_core is not None:
        if not isinstance(monthly_core, dict):
            errors.append("monthly_core_energy_need must be an object when provided")
        else:
            required_keys = [
                "zone_id",
                "q_h_tr_kwh",
                "q_h_ve_kwh",
                "q_h_int_kwh",
                "q_h_sol_kwh",
                "gamma_h",
                "eta_h_gn",
                "q_c_tr_kwh",
                "q_c_ve_kwh",
                "q_c_int_kwh",
                "q_c_sol_kwh",
                "gamma_c",
                "eta_c_ht",
                "a_c_red",
            ]
            for key in required_keys:
                if key not in monthly_core:
                    errors.append(f"monthly_core_energy_need missing {key}")
            if monthly_core.get("zone_id") not in known_zone_ids:
                errors.append("monthly_core_energy_need.zone_id references an unknown thermal zone")
            for key in [
                "q_h_tr_kwh",
                "q_h_ve_kwh",
                "q_h_int_kwh",
                "q_h_sol_kwh",
                "q_c_tr_kwh",
                "q_c_ve_kwh",
                "q_c_int_kwh",
                "q_c_sol_kwh",
            ]:
                if key in monthly_core and (not isinstance(monthly_core.get(key), (int, float)) or monthly_core.get(key) < 0):
                    errors.append(f"monthly_core_energy_need.{key} must be a non-negative number")
            for key in ["gamma_h", "gamma_c"]:
                if key in monthly_core and not isinstance(monthly_core.get(key), (int, float)):
                    errors.append(f"monthly_core_energy_need.{key} must be numeric")
            for key in ["eta_h_gn", "eta_c_ht"]:
                if key in monthly_core and (not isinstance(monthly_core.get(key), (int, float)) or not -1 <= monthly_core.get(key) <= 1):
                    errors.append(f"monthly_core_energy_need.{key} must be numeric and between -1 and 1")
            if "a_c_red" in monthly_core and (not isinstance(monthly_core.get("a_c_red"), (int, float)) or not 0 <= monthly_core.get("a_c_red") <= 1):
                errors.append("monthly_core_energy_need.a_c_red must be numeric and between 0 and 1")
            for key in ["monthly_heating_needs_kwh", "monthly_cooling_needs_kwh"]:
                if key in monthly_core:
                    values = monthly_core.get(key)
                    if not isinstance(values, list) or len(values) != 12:
                        errors.append(f"monthly_core_energy_need.{key} must contain exactly 12 values")
                    elif any((not isinstance(value, (int, float)) or value < 0) for value in values):
                        errors.append(f"monthly_core_energy_need.{key} must contain only non-negative numbers")


    annex_d = data.get("annex_d_monthly_thermal_coupling")
    if annex_d is not None:
        if not isinstance(annex_d, dict):
            errors.append("annex_d_monthly_thermal_coupling must be an object when provided")
        else:
            required_keys = [
                "source_zone_id",
                "adjacent_zone_id",
                "transmission_heat_transfer_w_k",
                "net_air_flow_z_to_y_m3_s",
                "net_air_flow_y_to_z_m3_s",
                "air_density_kg_m3",
                "specific_heat_air_j_kgk",
                "source_zone_setpoint_temperature_c",
                "adjacent_zone_actual_mean_temperature_c",
                "duration_h",
                "zone_setpoint_temperatures_c",
                "previous_actual_mean_temperatures_c",
                "updated_actual_mean_temperatures_c",
                "acceptable_temperature_difference_c",
            ]
            for key in required_keys:
                if key not in annex_d:
                    errors.append(f"annex_d_monthly_thermal_coupling missing {key}")
            for key in ["source_zone_id", "adjacent_zone_id"]:
                if key in annex_d and (not isinstance(annex_d.get(key), str) or not annex_d.get(key)):
                    errors.append(f"annex_d_monthly_thermal_coupling.{key} must be a non-empty string")
                elif key in annex_d and annex_d.get(key) not in known_zone_ids:
                    errors.append(f"annex_d_monthly_thermal_coupling.{key} references an unknown thermal zone")
            if annex_d.get("source_zone_id") == annex_d.get("adjacent_zone_id") and annex_d.get("source_zone_id") is not None:
                errors.append("annex_d_monthly_thermal_coupling source and adjacent zones must differ")
            for key in [
                "transmission_heat_transfer_w_k",
                "net_air_flow_z_to_y_m3_s",
                "net_air_flow_y_to_z_m3_s",
                "air_density_kg_m3",
                "specific_heat_air_j_kgk",
                "duration_h",
                "acceptable_temperature_difference_c",
            ]:
                if key in annex_d and (not isinstance(annex_d.get(key), (int, float)) or annex_d.get(key) < 0):
                    errors.append(f"annex_d_monthly_thermal_coupling.{key} must be a non-negative number")
            for key in ["air_density_kg_m3", "specific_heat_air_j_kgk", "duration_h", "acceptable_temperature_difference_c"]:
                if key in annex_d and isinstance(annex_d.get(key), (int, float)) and annex_d.get(key) <= 0:
                    errors.append(f"annex_d_monthly_thermal_coupling.{key} must be positive")
            for key in ["source_zone_setpoint_temperature_c", "adjacent_zone_actual_mean_temperature_c"]:
                if key in annex_d and not isinstance(annex_d.get(key), (int, float)):
                    errors.append(f"annex_d_monthly_thermal_coupling.{key} must be numeric")
            for key in ["zone_setpoint_temperatures_c", "previous_actual_mean_temperatures_c", "updated_actual_mean_temperatures_c"]:
                mapping = annex_d.get(key)
                if not isinstance(mapping, dict) or not mapping:
                    errors.append(f"annex_d_monthly_thermal_coupling.{key} must be a non-empty object")
                else:
                    unknown = set(mapping) - known_zone_ids
                    if unknown:
                        errors.append(f"annex_d_monthly_thermal_coupling.{key} references unknown thermal zone ids: {sorted(unknown)}")
                    for zone_id, value in mapping.items():
                        if not isinstance(value, (int, float)):
                            errors.append(f"annex_d_monthly_thermal_coupling.{key}[{zone_id}] must be numeric")
            if isinstance(annex_d.get("previous_actual_mean_temperatures_c"), dict) and isinstance(annex_d.get("updated_actual_mean_temperatures_c"), dict):
                if set(annex_d["previous_actual_mean_temperatures_c"]) != set(annex_d["updated_actual_mean_temperatures_c"]):
                    errors.append("annex_d_monthly_thermal_coupling previous and updated actual mean temperature zone ids must match")


    monthly_ventilation = data.get("monthly_ventilation_heat_transfer")
    if monthly_ventilation is not None:
        if not isinstance(monthly_ventilation, dict):
            errors.append("monthly_ventilation_heat_transfer must be an object when provided")
        else:
            required_mv = [
                "zone_id",
                "method",
                "calculation_temperature_heating_c",
                "calculation_temperature_cooling_c",
                "monthly_external_air_temperature_c",
                "duration_h",
                "heating_airflow_elements",
                "cooling_airflow_elements",
            ]
            for key in required_mv:
                if key not in monthly_ventilation:
                    errors.append(f"monthly_ventilation_heat_transfer missing {key}")
            if monthly_ventilation.get("zone_id") not in known_zone_ids:
                errors.append("monthly_ventilation_heat_transfer.zone_id references an unknown thermal zone")
            if monthly_ventilation.get("method") not in {"method_a", "method_b", "both_methods"}:
                errors.append("monthly_ventilation_heat_transfer.method must be method_a, method_b, or both_methods")
            for key in ["air_density_kg_m3", "specific_heat_air_j_kgk", "duration_h", "table_b28_default_dynamics_factor"]:
                if key in monthly_ventilation and (not isinstance(monthly_ventilation.get(key), (int, float)) or monthly_ventilation.get(key) <= 0):
                    errors.append(f"monthly_ventilation_heat_transfer.{key} must be positive numeric")
            for key in ["calculation_temperature_heating_c", "calculation_temperature_cooling_c", "monthly_external_air_temperature_c"]:
                if key in monthly_ventilation and not isinstance(monthly_ventilation.get(key), (int, float)):
                    errors.append(f"monthly_ventilation_heat_transfer.{key} must be numeric")
            for list_key in ["heating_airflow_elements", "cooling_airflow_elements"]:
                values = monthly_ventilation.get(list_key)
                if values is not None:
                    if not isinstance(values, list) or not values:
                        errors.append(f"monthly_ventilation_heat_transfer.{list_key} must be a non-empty list")
                    else:
                        for i, element in enumerate(values):
                            if not isinstance(element, dict):
                                errors.append(f"monthly_ventilation_heat_transfer.{list_key}[{i}] must be an object")
                                continue
                            if "airflow_rate_m3_s" not in element or not isinstance(element.get("airflow_rate_m3_s"), (int, float)) or element.get("airflow_rate_m3_s") < 0:
                                errors.append(f"monthly_ventilation_heat_transfer.{list_key}[{i}].airflow_rate_m3_s must be non-negative numeric")
                            if not any(k in element for k in ["temperature_adjustment_factor", "supply_temperature_c", "adjustment_factor_unconditioned_zone"]):
                                errors.append(f"monthly_ventilation_heat_transfer.{list_key}[{i}] must provide a temperature adjustment route")
                            if "adjustment_factor_unconditioned_zone" in element and not 0 <= element.get("adjustment_factor_unconditioned_zone") <= 1:
                                errors.append(f"monthly_ventilation_heat_transfer.{list_key}[{i}].adjustment_factor_unconditioned_zone must be between 0 and 1")
                            if "dynamics_correction_factor" in element and (not isinstance(element.get("dynamics_correction_factor"), (int, float)) or element.get("dynamics_correction_factor") < 0):
                                errors.append(f"monthly_ventilation_heat_transfer.{list_key}[{i}].dynamics_correction_factor must be non-negative numeric")



    monthly_internal = data.get("monthly_internal_heat_gains")
    if monthly_internal is not None:
        if not isinstance(monthly_internal, dict):
            errors.append("monthly_internal_heat_gains must be an object when provided")
        else:
            required_mi = ["zone_id", "useful_floor_area_m2", "specific_gains_heating_kwh_m2", "specific_gains_cooling_kwh_m2"]
            for key in required_mi:
                if key not in monthly_internal:
                    errors.append(f"monthly_internal_heat_gains missing {key}")
            if monthly_internal.get("zone_id") not in known_zone_ids:
                errors.append("monthly_internal_heat_gains.zone_id references an unknown thermal zone")
            if "useful_floor_area_m2" in monthly_internal and (not isinstance(monthly_internal.get("useful_floor_area_m2"), (int, float)) or monthly_internal.get("useful_floor_area_m2") < 0):
                errors.append("monthly_internal_heat_gains.useful_floor_area_m2 must be non-negative numeric")
            for gain_key in ["specific_gains_heating_kwh_m2", "specific_gains_cooling_kwh_m2"]:
                mapping = monthly_internal.get(gain_key)
                if mapping is not None:
                    if not isinstance(mapping, dict):
                        errors.append(f"monthly_internal_heat_gains.{gain_key} must be an object")
                    else:
                        for component in ["occupants", "appliances", "lighting", "hot_water", "hvac", "processes"]:
                            if component not in mapping:
                                errors.append(f"monthly_internal_heat_gains.{gain_key} missing {component}")
                            elif not isinstance(mapping.get(component), (int, float)):
                                errors.append(f"monthly_internal_heat_gains.{gain_key}.{component} must be numeric")
            for terms_key in ["adjacent_unconditioned_zone_gain_terms_heating", "adjacent_unconditioned_zone_gain_terms_cooling"]:
                terms = monthly_internal.get(terms_key, [])
                if terms is not None:
                    if not isinstance(terms, list):
                        errors.append(f"monthly_internal_heat_gains.{terms_key} must be a list")
                    else:
                        for i, term in enumerate(terms):
                            if not isinstance(term, dict):
                                errors.append(f"monthly_internal_heat_gains.{terms_key}[{i}] must be an object")
                                continue
                            for key in ["adjustment_factor_unconditioned_zone", "distribution_factor", "max_gain_reduction_factor", "direct_internal_heat_gains_unconditioned_zone_kwh"]:
                                if key not in term:
                                    errors.append(f"monthly_internal_heat_gains.{terms_key}[{i}] missing {key}")
                            for key in ["adjustment_factor_unconditioned_zone", "distribution_factor", "max_gain_reduction_factor"]:
                                if key in term and (not isinstance(term.get(key), (int, float)) or not 0 <= term.get(key) <= 1):
                                    errors.append(f"monthly_internal_heat_gains.{terms_key}[{i}].{key} must be between 0 and 1")
                            if "direct_internal_heat_gains_unconditioned_zone_kwh" in term and not isinstance(term.get("direct_internal_heat_gains_unconditioned_zone_kwh"), (int, float)):
                                errors.append(f"monthly_internal_heat_gains.{terms_key}[{i}].direct_internal_heat_gains_unconditioned_zone_kwh must be numeric")
            scaling = monthly_internal.get("subperiod_scaling_example")
            if scaling is not None:
                if not isinstance(scaling, dict):
                    errors.append("monthly_internal_heat_gains.subperiod_scaling_example must be an object")
                else:
                    for key in ["subperiod_cumulative_gain_kwh_m2", "subperiod_duration_days", "month_duration_days"]:
                        if key not in scaling:
                            errors.append(f"monthly_internal_heat_gains.subperiod_scaling_example missing {key}")
                        elif not isinstance(scaling.get(key), (int, float)):
                            errors.append(f"monthly_internal_heat_gains.subperiod_scaling_example.{key} must be numeric")
                    for key in ["subperiod_duration_days", "month_duration_days"]:
                        if key in scaling and isinstance(scaling.get(key), (int, float)) and scaling.get(key) <= 0:
                            errors.append(f"monthly_internal_heat_gains.subperiod_scaling_example.{key} must be positive")


    monthly_solar = data.get("monthly_solar_heat_gains")
    if monthly_solar is not None:
        if not isinstance(monthly_solar, dict):
            errors.append("monthly_solar_heat_gains must be an object when provided")
        else:
            if monthly_solar.get("zone_id") not in known_zone_ids:
                errors.append("monthly_solar_heat_gains.zone_id references an unknown thermal zone")
            for list_key in ["window_elements", "opaque_elements"]:
                values = monthly_solar.get(list_key, [])
                if values is not None and not isinstance(values, list):
                    errors.append(f"monthly_solar_heat_gains.{list_key} must be a list")
                elif isinstance(values, list):
                    for i, element in enumerate(values):
                        if not isinstance(element, dict):
                            errors.append(f"monthly_solar_heat_gains.{list_key}[{i}] must be an object")
                            continue
                        required = [
                            "effective_total_solar_energy_transmittance", "window_area_m2", "frame_area_fraction",
                            "external_obstacle_shading_reduction_factor", "solar_irradiation_kwh_m2"
                        ] if list_key == "window_elements" else [
                            "solar_absorption_coefficient", "external_surface_heat_resistance_m2k_w", "thermal_transmittance_w_m2k",
                            "projected_area_m2", "external_obstacle_shading_reduction_factor", "solar_irradiation_kwh_m2"
                        ]
                        for key in required:
                            if key not in element:
                                errors.append(f"monthly_solar_heat_gains.{list_key}[{i}] missing {key}")
                            elif not isinstance(element.get(key), (int, float)):
                                errors.append(f"monthly_solar_heat_gains.{list_key}[{i}].{key} must be numeric")
                        for key in ["effective_total_solar_energy_transmittance", "frame_area_fraction", "external_obstacle_shading_reduction_factor", "solar_absorption_coefficient"]:
                            if key in element and isinstance(element.get(key), (int, float)) and not 0 <= element.get(key) <= 1:
                                errors.append(f"monthly_solar_heat_gains.{list_key}[{i}].{key} must be between 0 and 1")
                        for key in ["window_area_m2", "solar_irradiation_kwh_m2", "external_surface_heat_resistance_m2k_w", "thermal_transmittance_w_m2k", "projected_area_m2"]:
                            if key in element and isinstance(element.get(key), (int, float)) and element.get(key) < 0:
                                errors.append(f"monthly_solar_heat_gains.{list_key}[{i}].{key} must be non-negative")
            for terms_key in ["adjacent_unconditioned_zone_solar_gain_terms_heating", "adjacent_unconditioned_zone_solar_gain_terms_cooling"]:
                terms = monthly_solar.get(terms_key, [])
                if terms is not None:
                    if not isinstance(terms, list):
                        errors.append(f"monthly_solar_heat_gains.{terms_key} must be a list")
                    else:
                        for i, term in enumerate(terms):
                            if not isinstance(term, dict):
                                errors.append(f"monthly_solar_heat_gains.{terms_key}[{i}] must be an object")
                                continue
                            for key in ["adjustment_factor_unconditioned_zone", "distribution_factor", "max_gain_reduction_factor", "direct_solar_heat_gains_unconditioned_zone_kwh"]:
                                if key not in term:
                                    errors.append(f"monthly_solar_heat_gains.{terms_key}[{i}] missing {key}")
                            for key in ["adjustment_factor_unconditioned_zone", "distribution_factor", "max_gain_reduction_factor"]:
                                if key in term and (not isinstance(term.get(key), (int, float)) or not 0 <= term.get(key) <= 1):
                                    errors.append(f"monthly_solar_heat_gains.{terms_key}[{i}].{key} must be between 0 and 1")
                            if "direct_solar_heat_gains_unconditioned_zone_kwh" in term and not isinstance(term.get("direct_solar_heat_gains_unconditioned_zone_kwh"), (int, float)):
                                errors.append(f"monthly_solar_heat_gains.{terms_key}[{i}].direct_solar_heat_gains_unconditioned_zone_kwh must be numeric")
            sky = monthly_solar.get("sky_radiation_example")
            if sky is not None:
                if not isinstance(sky, dict):
                    errors.append("monthly_solar_heat_gains.sky_radiation_example must be an object")
                else:
                    for key in ["sky_view_factor", "external_surface_heat_resistance_m2k_w", "thermal_transmittance_w_m2k", "projected_area_m2", "external_longwave_radiative_heat_transfer_coefficient_w_m2k", "sky_air_temperature_difference_k", "duration_h"]:
                        if key not in sky:
                            errors.append(f"monthly_solar_heat_gains.sky_radiation_example missing {key}")
                        elif not isinstance(sky.get(key), (int, float)):
                            errors.append(f"monthly_solar_heat_gains.sky_radiation_example.{key} must be numeric")
                    if "sky_view_factor" in sky and isinstance(sky.get("sky_view_factor"), (int, float)) and not 0 <= sky.get("sky_view_factor") <= 1:
                        errors.append("monthly_solar_heat_gains.sky_radiation_example.sky_view_factor must be between 0 and 1")
                    for key in ["external_surface_heat_resistance_m2k_w", "thermal_transmittance_w_m2k", "projected_area_m2", "external_longwave_radiative_heat_transfer_coefficient_w_m2k", "duration_h"]:
                        if key in sky and isinstance(sky.get(key), (int, float)) and sky.get(key) < 0:
                            errors.append(f"monthly_solar_heat_gains.sky_radiation_example.{key} must be non-negative")

    monthly_heat_capacity = data.get("monthly_internal_effective_heat_capacity")
    if monthly_heat_capacity is not None:
        if not isinstance(monthly_heat_capacity, dict):
            errors.append("monthly_internal_effective_heat_capacity must be an object when provided")
        else:
            if monthly_heat_capacity.get("zone_id") not in known_zone_ids:
                errors.append("monthly_internal_effective_heat_capacity.zone_id references an unknown thermal zone")
            method = monthly_heat_capacity.get("method")
            if method not in {"simple", "detailed"}:
                errors.append("monthly_internal_effective_heat_capacity.method must be simple or detailed")
            if method == "simple":
                for key in ["construction_class", "useful_floor_area_m2"]:
                    if key not in monthly_heat_capacity:
                        errors.append(f"monthly_internal_effective_heat_capacity missing {key}")
                if "useful_floor_area_m2" in monthly_heat_capacity and (not isinstance(monthly_heat_capacity.get("useful_floor_area_m2"), (int, float)) or monthly_heat_capacity.get("useful_floor_area_m2") < 0):
                    errors.append("monthly_internal_effective_heat_capacity.useful_floor_area_m2 must be non-negative numeric")
            if method == "detailed":
                elements = monthly_heat_capacity.get("elements", [])
                if not isinstance(elements, list):
                    errors.append("monthly_internal_effective_heat_capacity.elements must be a list for detailed method")
                else:
                    for i, element in enumerate(elements):
                        if not isinstance(element, dict):
                            errors.append(f"monthly_internal_effective_heat_capacity.elements[{i}] must be an object")
                            continue
                        for key in ["internal_areal_heat_capacity_j_m2k", "area_m2"]:
                            if key not in element:
                                errors.append(f"monthly_internal_effective_heat_capacity.elements[{i}] missing {key}")
                            elif not isinstance(element.get(key), (int, float)) or element.get(key) < 0:
                                errors.append(f"monthly_internal_effective_heat_capacity.elements[{i}].{key} must be non-negative numeric")


    monthly_utilization = data.get("monthly_utilization_factors")
    if monthly_utilization is not None:
        if not isinstance(monthly_utilization, dict):
            errors.append("monthly_utilization_factors must be an object when provided")
        else:
            if monthly_utilization.get("zone_id") not in known_zone_ids:
                errors.append("monthly_utilization_factors.zone_id references an unknown thermal zone")
            required_util = ["q_h_ht_kwh", "q_h_gn_kwh", "q_c_ht_kwh", "q_c_gn_kwh", "internal_effective_heat_capacity_j_k", "heating_transmission_excluding_ground_w_k", "heating_ground_heat_transfer_adjusted_w_k", "heating_ventilation_heat_transfer_w_k", "cooling_transmission_excluding_ground_w_k", "cooling_ground_heat_transfer_adjusted_w_k", "cooling_ventilation_heat_transfer_w_k"]
            for key in required_util:
                if key not in monthly_utilization:
                    errors.append(f"monthly_utilization_factors missing {key}")
                elif not isinstance(monthly_utilization.get(key), (int, float)):
                    errors.append(f"monthly_utilization_factors.{key} must be numeric")
            for key in ["q_h_ht_kwh", "q_c_ht_kwh"]:
                if key in monthly_utilization and isinstance(monthly_utilization.get(key), (int, float)) and monthly_utilization.get(key) <= 0:
                    errors.append(f"monthly_utilization_factors.{key} must be positive")
            for key in ["internal_effective_heat_capacity_j_k", "heating_transmission_excluding_ground_w_k", "heating_ground_heat_transfer_adjusted_w_k", "heating_ventilation_heat_transfer_w_k", "cooling_transmission_excluding_ground_w_k", "cooling_ground_heat_transfer_adjusted_w_k", "cooling_ventilation_heat_transfer_w_k"]:
                if key in monthly_utilization and isinstance(monthly_utilization.get(key), (int, float)) and monthly_utilization.get(key) < 0:
                    errors.append(f"monthly_utilization_factors.{key} must be non-negative")
            if not monthly_utilization.get("use_table_b34_b35_defaults", False):
                for key in ["a_h_0", "tau_h_0_h", "a_c_0", "tau_c_0_h"]:
                    if key not in monthly_utilization:
                        errors.append(f"monthly_utilization_factors missing {key} because use_table_b34_b35_defaults is false")
                    elif not isinstance(monthly_utilization.get(key), (int, float)):
                        errors.append(f"monthly_utilization_factors.{key} must be numeric")
                for key in ["tau_h_0_h", "tau_c_0_h"]:
                    if key in monthly_utilization and isinstance(monthly_utilization.get(key), (int, float)) and monthly_utilization.get(key) <= 0:
                        errors.append(f"monthly_utilization_factors.{key} must be positive")


    monthly_intermittency = data.get("monthly_calculation_temperature_and_intermittency")
    if monthly_intermittency is not None:
        if not isinstance(monthly_intermittency, dict):
            errors.append("monthly_calculation_temperature_and_intermittency must be an object when provided")
        else:
            if monthly_intermittency.get("zone_id") not in known_zone_ids:
                errors.append("monthly_calculation_temperature_and_intermittency.zone_id references an unknown thermal zone")
            required_inter = ["zone_id", "normal_heating_setpoint_c", "cooling_setpoint_c", "external_air_temperature_c", "duration_h", "q_h_gn_kwh", "h_h_tr_w_k", "h_h_ve_w_k", "tau_h_h"]
            for key in required_inter:
                if key not in monthly_intermittency:
                    errors.append(f"monthly_calculation_temperature_and_intermittency missing {key}")
                elif key != "zone_id" and not isinstance(monthly_intermittency.get(key), (int, float)):
                    errors.append(f"monthly_calculation_temperature_and_intermittency.{key} must be numeric")
            for key in ["duration_h", "tau_h_h"]:
                if key in monthly_intermittency and isinstance(monthly_intermittency.get(key), (int, float)) and monthly_intermittency.get(key) <= 0:
                    errors.append(f"monthly_calculation_temperature_and_intermittency.{key} must be positive")
            for key in ["h_h_tr_w_k", "h_h_ve_w_k"]:
                if key in monthly_intermittency and isinstance(monthly_intermittency.get(key), (int, float)) and monthly_intermittency.get(key) < 0:
                    errors.append(f"monthly_calculation_temperature_and_intermittency.{key} must be non-negative")
            for period in monthly_intermittency.get("heating_reduction_periods", []) or []:
                if not isinstance(period, dict):
                    errors.append("monthly_calculation_temperature_and_intermittency.heating_reduction_periods items must be objects")
                    continue
                if period.get("period") not in {"day", "night", "weekend"}:
                    errors.append("monthly_calculation_temperature_and_intermittency heating period must be day, night, or weekend")
                for key in ["duration_reduced_h", "repetitions_per_week", "reduced_heating_setpoint_c"]:
                    if key not in period:
                        errors.append(f"monthly_calculation_temperature_and_intermittency heating period missing {key}")
                    elif not isinstance(period.get(key), (int, float)):
                        errors.append(f"monthly_calculation_temperature_and_intermittency heating period {key} must be numeric")



    monthly_overheating = data.get("monthly_overheating_indicator")
    if monthly_overheating is not None:
        if not isinstance(monthly_overheating, dict):
            errors.append("monthly_overheating_indicator must be an object when provided")
        else:
            if monthly_overheating.get("zone_id") not in known_zone_ids:
                errors.append("monthly_overheating_indicator.zone_id references an unknown thermal zone")
            required_overheating = ["zone_id", "boundary_condition_method", "ventilation_heat_transfer_coefficient_overheating_w_k", "total_heat_gains_overheating_kwh", "total_heat_transfer_overheating_kwh"]
            for key in required_overheating:
                if key not in monthly_overheating:
                    errors.append(f"monthly_overheating_indicator missing {key}")
            if monthly_overheating.get("boundary_condition_method") not in {"method_a", "method_b"}:
                errors.append("monthly_overheating_indicator.boundary_condition_method must be method_a or method_b")
            if monthly_overheating.get("boundary_condition_method") == "method_b" and not monthly_overheating.get("method_b_details_or_reference"):
                errors.append("monthly_overheating_indicator.method_b_details_or_reference is required when boundary_condition_method is method_b")
            if "transmission_heat_transfer_coefficient_overheating_w_k" not in monthly_overheating and "cooling_transmission_heat_transfer_coefficient_w_k" not in monthly_overheating:
                errors.append("monthly_overheating_indicator requires transmission_heat_transfer_coefficient_overheating_w_k or cooling_transmission_heat_transfer_coefficient_w_k")
            for key in ["ventilation_heat_transfer_coefficient_overheating_w_k", "total_heat_gains_overheating_kwh", "total_heat_transfer_overheating_kwh", "transmission_heat_transfer_coefficient_overheating_w_k", "cooling_transmission_heat_transfer_coefficient_w_k"]:
                if key in monthly_overheating and (not isinstance(monthly_overheating.get(key), (int, float)) or monthly_overheating.get(key) < 0):
                    errors.append(f"monthly_overheating_indicator.{key} must be a non-negative number")
            values = monthly_overheating.get("monthly_accumulated_overtemperatures_kh")
            if values is not None and (not isinstance(values, list) or len(values) != 12 or not all(isinstance(v, (int, float)) for v in values)):
                errors.append("monthly_overheating_indicator.monthly_accumulated_overtemperatures_kh must contain exactly 12 numeric values")


    monthly_integrated = data.get("monthly_integrated_precheck")
    if monthly_integrated is not None:
        if not isinstance(monthly_integrated, dict):
            errors.append("monthly_integrated_precheck must be an object when provided")
        else:
            if monthly_integrated.get("zone_id") not in known_zone_ids:
                errors.append("monthly_integrated_precheck.zone_id references an unknown thermal zone")
            control = monthly_integrated.get("control_parameters")
            if not isinstance(control, dict):
                errors.append("monthly_integrated_precheck.control_parameters must be an object")
            else:
                for key in ["a_h_0", "tau_h_0_h", "a_c_0", "tau_c_0_h", "heating_ground_heat_transfer_adjusted_w_k", "cooling_ground_heat_transfer_adjusted_w_k"]:
                    if key not in control:
                        errors.append(f"monthly_integrated_precheck.control_parameters missing {key}")
                    elif not isinstance(control.get(key), (int, float)) or control.get(key) < 0:
                        errors.append(f"monthly_integrated_precheck.control_parameters.{key} must be non-negative numeric")
                for key in ["tau_h_0_h", "tau_c_0_h"]:
                    if key in control and isinstance(control.get(key), (int, float)) and control.get(key) <= 0:
                        errors.append(f"monthly_integrated_precheck.control_parameters.{key} must be positive")
                if "intermittent_cooling_reduction_factor" in control and (not isinstance(control.get("intermittent_cooling_reduction_factor"), (int, float)) or not 0 <= control.get("intermittent_cooling_reduction_factor") <= 1):
                    errors.append("monthly_integrated_precheck.control_parameters.intermittent_cooling_reduction_factor must be between 0 and 1")

    monthly_annual = data.get("monthly_annual_precheck")
    if monthly_annual is not None:
        if not isinstance(monthly_annual, dict):
            errors.append("monthly_annual_precheck must be an object when provided")
        else:
            if monthly_annual.get("zone_id") not in known_zone_ids:
                errors.append("monthly_annual_precheck.zone_id references an unknown thermal zone")
            months = monthly_annual.get("months")
            if not isinstance(months, list) or len(months) != 12:
                errors.append("monthly_annual_precheck.months must contain exactly 12 monthly objects")
            else:
                seen_months = set()
                for i, month in enumerate(months):
                    if not isinstance(month, dict):
                        errors.append(f"monthly_annual_precheck.months[{i}] must be an object")
                        continue
                    month_index = month.get("month_index")
                    if not isinstance(month_index, int) or isinstance(month_index, bool) or not 1 <= month_index <= 12:
                        errors.append(f"monthly_annual_precheck.months[{i}].month_index must be an integer from 1 to 12")
                    elif month_index in seen_months:
                        errors.append(f"monthly_annual_precheck.months contains duplicate month_index {month_index}")
                    else:
                        seen_months.add(month_index)
                    if month.get("zone_id") not in known_zone_ids:
                        errors.append(f"monthly_annual_precheck.months[{i}].zone_id references an unknown thermal zone")
                    if month.get("zone_id") != monthly_annual.get("zone_id"):
                        errors.append(f"monthly_annual_precheck.months[{i}].zone_id must match monthly_annual_precheck.zone_id")
                    for key in ["control_parameters", "monthly_transmission_heat_transfer", "monthly_ventilation_heat_transfer", "monthly_internal_heat_gains", "monthly_solar_heat_gains", "monthly_internal_effective_heat_capacity"]:
                        if not isinstance(month.get(key), dict):
                            errors.append(f"monthly_annual_precheck.months[{i}].{key} must be an object")
                if seen_months and seen_months != set(range(1, 13)):
                    errors.append("monthly_annual_precheck.months must provide month_index values 1 through 12")

    return errors


def main(argv: list[str] | None = None) -> int:
    argv = list(sys.argv[1:] if argv is None else argv)
    if len(argv) != 1:
        print("Usage: python run_case.py examples/minimal_case_example.json")
        return 2
    root = Path(__file__).resolve().parent
    case_path = (Path.cwd() / argv[0]).resolve() if not Path(argv[0]).is_absolute() else Path(argv[0])
    schema_path = root / "schemas" / "minimal_case.schema.json"
    data = json.loads(case_path.read_text(encoding="utf-8"))
    schema = json.loads(schema_path.read_text(encoding="utf-8"))
    errors = _validate_minimal_case(data, schema)
    if errors:
        for error in errors:
            print(f"ERROR: {error}")
        return 1

    space_map = {
        item["space_id"]: SpaceGeometryInput(
            item["space_id"],
            float(item["useful_floor_area_m2"]),
            float(item["air_volume_m3"]),
        )
        for item in data["elementary_spaces"]
    }
    zone_geometry = []
    for zone in data["thermal_zones"]:
        calculated = aggregate_thermal_zone_geometry(zone["zone_id"], [space_map[sid] for sid in zone["space_ids"]])
        zone_geometry.append({
            "zone_id": calculated.thermal_zone_id,
            "space_ids": list(calculated.space_ids),
            "calculated_useful_floor_area_m2": calculated.useful_floor_area_m2,
            "input_useful_floor_area_m2": zone["useful_floor_area_m2"],
            "area_difference_m2": calculated.useful_floor_area_m2 - zone["useful_floor_area_m2"],
            "calculated_air_volume_m3": calculated.air_volume_m3,
            "input_air_volume_m3": zone["air_volume_m3"],
            "volume_difference_m3": calculated.air_volume_m3 - zone["air_volume_m3"],
        })

    unconditioned_results = []
    for item in data.get("adjacent_unconditioned_zones", []) or []:
        if "heat_transfer_unconditioned_to_external_w_k" in item:
            h_external = float(item["heat_transfer_unconditioned_to_external_w_k"])
            h_external_source = "direct_input"
        else:
            if item.get("use_table_b5_default_ventilation_contribution_factor"):
                c_factor = get_table_b5_default_ventilation_contribution_factor()
                h_external_source = "equation_6_with_table_b5_informative_default"
            else:
                c_factor = float(item.get("ventilation_contribution_factor", 0.0))
                h_external_source = "equation_6_with_explicit_input_factor"
            h_external = heat_transfer_to_external_with_default_ventilation_w_k(
                float(item["transmission_heat_transfer_unconditioned_to_external_w_k"]),
                c_factor,
            )
        result = monthly_temperature_unconditioned_zone_from_heat_transfer_c(
            external_air_temperature_c=float(item["external_air_temperature_c"]),
            calculation_temperatures_adjacent_conditioned_zones_c={k: float(v) for k, v in item["calculation_temperatures_adjacent_conditioned_zones_c"].items()},
            heat_transfer_conditioned_to_unconditioned_w_k={k: float(v) for k, v in item["heat_transfer_conditioned_to_unconditioned_w_k"].items()},
            heat_transfer_unconditioned_to_external_w_k=h_external,
        )
        result["unconditioned_zone_id"] = item["unconditioned_zone_id"]
        result["heat_transfer_unconditioned_to_external_w_k"] = h_external
        result["heat_transfer_unconditioned_to_external_source"] = h_external_source
        unconditioned_results.append(result)


    residential_result = None
    residential = data.get("residential_spatial_temperature_averaging")
    if isinstance(residential, dict):
        if residential.get("use_table_b6_defaults"):
            defaults = get_table_b6_spatial_temperature_averaging_defaults()
            f_time = defaults["fmod_t"]
            f_space = defaults["fmod_sp"]
            h_internal = defaults["h_int_spec_w_m2k"]
            defaults_source = "table_b6_informative_defaults_explicitly_selected"
        else:
            f_time = float(residential["fraction_time_moderate_conditioning"])
            f_space = float(residential["fraction_space_moderate_conditioning"])
            h_internal = float(residential["internal_heat_transfer_coefficient_w_m2k"])
            defaults_source = "explicit_input_values"
        heating = adjusted_heating_setpoint_spatial_average_from_heat_transfer_c(
            transmission_heat_transfer_w_k=float(residential["transmission_heat_transfer_w_k"]),
            ventilation_heat_transfer_w_k=float(residential["ventilation_heat_transfer_w_k"]),
            useful_floor_area_m2=float(residential["useful_floor_area_m2"]),
            fraction_time_moderate_conditioning=f_time,
            fraction_space_moderate_conditioning=f_space,
            internal_heat_transfer_coefficient_w_m2k=h_internal,
            full_conditioning_heating_setpoint_c=float(residential["full_conditioning_heating_setpoint_c"]),
            monthly_external_air_temperature_c=float(residential["monthly_external_air_temperature_c"]),
        )
        residential_result = {
            "option": residential["option"],
            "parameter_source": defaults_source,
            "fraction_time_moderate_conditioning": f_time,
            "fraction_space_moderate_conditioning": f_space,
            "internal_heat_transfer_coefficient_w_m2k": h_internal,
            **heating,
            "cooling_setpoint_c": cooling_setpoint_spatial_average_c(float(residential["full_conditioning_cooling_setpoint_c"])),
        }



    thermal_coupling_result = None
    thermal_coupling = data.get("thermal_coupling")
    if isinstance(thermal_coupling, dict):
        if thermal_coupling.get("use_table_b7_default"):
            coupling_selection = get_table_b7_default_thermal_coupling_selection()
            coupling_selection_source = "table_b7_informative_default_explicitly_selected"
        else:
            coupling_selection = thermal_coupling["selection"]
            coupling_selection_source = "explicit_input_selection"
        thermal_coupling_result = summarize_thermal_coupling_input(
            selection=coupling_selection,
            zone_ids=[zone["zone_id"] for zone in data["thermal_zones"]],
            coupling_properties=thermal_coupling.get("coupling_properties", []),
        )
        thermal_coupling_result["selection_source"] = coupling_selection_source

    annex_d_result = None
    annex_d = data.get("annex_d_monthly_thermal_coupling")
    if isinstance(annex_d, dict):
        terms = monthly_interzone_coupling_terms_kwh(
            source_zone_id=annex_d["source_zone_id"],
            adjacent_zone_id=annex_d["adjacent_zone_id"],
            transmission_heat_transfer_w_k=float(annex_d["transmission_heat_transfer_w_k"]),
            net_air_flow_z_to_y_m3_s=float(annex_d["net_air_flow_z_to_y_m3_s"]),
            net_air_flow_y_to_z_m3_s=float(annex_d["net_air_flow_y_to_z_m3_s"]),
            air_density_kg_m3=float(annex_d["air_density_kg_m3"]),
            specific_heat_air_j_kgk=float(annex_d["specific_heat_air_j_kgk"]),
            source_zone_setpoint_temperature_c=float(annex_d["source_zone_setpoint_temperature_c"]),
            adjacent_zone_actual_mean_temperature_c=float(annex_d["adjacent_zone_actual_mean_temperature_c"]),
            duration_h=float(annex_d["duration_h"]),
        )
        initial_temperatures = initial_actual_mean_temperatures_from_setpoints_c({
            k: float(v) for k, v in annex_d["zone_setpoint_temperatures_c"].items()
        })
        convergence = actual_mean_temperature_iteration_status(
            previous_actual_mean_temperatures_c={k: float(v) for k, v in annex_d["previous_actual_mean_temperatures_c"].items()},
            updated_actual_mean_temperatures_c={k: float(v) for k, v in annex_d["updated_actual_mean_temperatures_c"].items()},
            acceptable_temperature_difference_c=float(annex_d["acceptable_temperature_difference_c"]),
        )
        annex_d_result = {
            "source_zone_id": terms.source_zone_id,
            "adjacent_zone_id": terms.adjacent_zone_id,
            "transmission_heat_transfer_kwh": terms.transmission_heat_transfer_kwh,
            "ventilation_heat_transfer_z_to_y_kwh": terms.ventilation_heat_transfer_z_to_y_kwh,
            "ventilation_heat_transfer_y_to_z_kwh": terms.ventilation_heat_transfer_y_to_z_kwh,
            "ventilation_heat_transfer_z_to_y_w_k": terms.ventilation_heat_transfer_z_to_y_w_k,
            "ventilation_heat_transfer_y_to_z_w_k": terms.ventilation_heat_transfer_y_to_z_w_k,
            "initial_actual_mean_temperatures_c": initial_temperatures,
            "iteration_convergence": convergence,
            "status": "annex_d_helper_terms_calculated_full_coupled_zone_solver_not_implemented",
        }

    monthly_ventilation_result = None
    monthly_ventilation = data.get("monthly_ventilation_heat_transfer")
    if isinstance(monthly_ventilation, dict):
        monthly_ventilation_result = summarize_monthly_ventilation_heat_transfer_6_6_6(monthly_ventilation)


    monthly_internal_result = None
    monthly_internal = data.get("monthly_internal_heat_gains")
    if isinstance(monthly_internal, dict):
        monthly_internal_result = summarize_monthly_internal_heat_gains_6_6_7(monthly_internal)

    monthly_solar_result = None
    monthly_solar = data.get("monthly_solar_heat_gains")
    if isinstance(monthly_solar, dict):
        monthly_solar_result = summarize_monthly_solar_heat_gains_6_6_8(monthly_solar)

    monthly_transmission_result = None
    monthly_transmission = data.get("monthly_transmission_heat_transfer")
    if isinstance(monthly_transmission, dict):
        monthly_transmission_result = summarize_monthly_transmission_heat_transfer_6_6_5(monthly_transmission)


    monthly_heat_capacity_result = None
    monthly_heat_capacity = data.get("monthly_internal_effective_heat_capacity")
    if isinstance(monthly_heat_capacity, dict):
        monthly_heat_capacity_result = summarize_monthly_internal_effective_heat_capacity_6_6_9(monthly_heat_capacity)


    monthly_utilization_result = None
    monthly_utilization = data.get("monthly_utilization_factors")
    if isinstance(monthly_utilization, dict):
        monthly_utilization_result = summarize_monthly_utilization_factors_6_6_10(monthly_utilization)


    monthly_intermittency_result = None
    monthly_intermittency = data.get("monthly_calculation_temperature_and_intermittency")
    if isinstance(monthly_intermittency, dict):
        monthly_intermittency_result = summarize_monthly_calculation_temperature_and_intermittency_6_6_11(monthly_intermittency)



    monthly_overheating_result = None
    monthly_overheating = data.get("monthly_overheating_indicator")
    if isinstance(monthly_overheating, dict):
        monthly_overheating_result = summarize_monthly_overheating_indicator_6_6_12(monthly_overheating)



    monthly_season_humidity_result = None
    monthly_season_humidity = data.get("monthly_season_length_and_humidification")
    if isinstance(monthly_season_humidity, dict):
        monthly_season_humidity_result = summarize_monthly_season_length_and_humidification_6_6_13_6_6_14(monthly_season_humidity)

    monthly_core_result = None
    monthly_core = data.get("monthly_core_energy_need")
    if isinstance(monthly_core, dict):
        monthly_core_result = summarize_monthly_energy_need_core_6_6_4(monthly_core)
        monthly_core_result["zone_id"] = monthly_core["zone_id"]
        monthly_core_result["status"] = "clause_6_6_4_monthly_core_calculated_from_explicit_upstream_terms_full_monthly_model_not_implemented"



    monthly_integrated_result = None
    monthly_integrated = data.get("monthly_integrated_precheck")
    if isinstance(monthly_integrated, dict):
        monthly_integrated_result = summarize_monthly_wrapper_6_6_integrated_precheck({
            "zone_id": monthly_integrated["zone_id"],
            "month_label": monthly_integrated.get("month_label"),
            "control_parameters": monthly_integrated["control_parameters"],
            "monthly_transmission_heat_transfer": monthly_transmission_result,
            "monthly_ventilation_heat_transfer": monthly_ventilation_result,
            "monthly_internal_heat_gains": monthly_internal_result,
            "monthly_solar_heat_gains": monthly_solar_result,
            "monthly_internal_effective_heat_capacity": monthly_heat_capacity_result,
        })

    monthly_annual_result = None
    monthly_annual = data.get("monthly_annual_precheck")
    if isinstance(monthly_annual, dict):
        monthly_annual_result = summarize_monthly_annual_loop_6_6(monthly_annual)

    monthly_raw_input_builder_result = None
    monthly_raw_input_builder = data.get("monthly_raw_zone_input_builder")
    if isinstance(monthly_raw_input_builder, dict):
        monthly_raw_input_builder_result = summarize_monthly_raw_zone_input_builder(monthly_raw_input_builder)

    annual_raw_input_builder_result = None
    annual_raw_input_builder = data.get("annual_raw_zone_input_builder")
    if isinstance(annual_raw_input_builder, dict):
        annual_raw_input_builder_result = summarize_annual_raw_zone_input_builder(annual_raw_input_builder)

    annex_e_result = None
    annex_e_input = data.get("annex_e_windows_special_elements_start")
    if isinstance(annex_e_input, dict):
        annex_e_result = summarize_annex_e_windows_and_special_elements_start(annex_e_input)

    annex_f_result = None
    annex_f_input = data.get("annex_f_solar_shading_reduction_factors_start")
    if isinstance(annex_f_input, dict):
        annex_f_result = summarize_annex_f_solar_shading_reduction_factors_start(annex_f_input)

    annex_g_result = None
    annex_g_input = data.get("annex_g_dynamic_transparent_building_elements_start")
    if isinstance(annex_g_input, dict):
        annex_g_result = summarize_annex_g_dynamic_transparent_building_elements_start(annex_g_input)

    hourly_method_result = None
    hourly_method_input = data.get("hourly_method_scaffold_clause_6_5")
    if isinstance(hourly_method_input, dict):
        hourly_method_result = summarize_hourly_method_scaffold_6_5(hourly_method_input)

    hourly_load_control_result = None
    hourly_load_control_input = data.get("hourly_load_control_clause_6_5_5_start")
    if isinstance(hourly_load_control_input, dict):
        hourly_load_control_result = summarize_hourly_load_control_6_5_5_start(hourly_load_control_input)

    hourly_zone_energy_balance_result = None
    hourly_zone_energy_balance_input = data.get("hourly_zone_energy_balance_clause_6_5_6")
    if isinstance(hourly_zone_energy_balance_input, dict):
        hourly_zone_energy_balance_result = summarize_hourly_zone_energy_balance_6_5_6_start(hourly_zone_energy_balance_input)

    hourly_building_element_balance_result = None
    hourly_building_element_balance_input = data.get("hourly_building_element_balance_clause_6_5_6_3")
    if isinstance(hourly_building_element_balance_input, dict):
        hourly_building_element_balance_result = summarize_hourly_building_element_balance_6_5_6_3(hourly_building_element_balance_input)

    materials_boundary_result = None
    materials_boundary_input = data.get("materials_boundary_condition_tables")
    if isinstance(materials_boundary_input, dict) and materials_boundary_input.get("include_summary", False):
        materials_boundary_result = summarize_material_boundary_condition_input_tables()

    hourly_node_properties_result = None
    hourly_node_properties_input = data.get("hourly_node_properties_clause_6_5_7")
    if isinstance(hourly_node_properties_input, dict):
        hourly_node_properties_result = summarize_hourly_node_properties_6_5_7(hourly_node_properties_input)

    hourly_thermal_transmission_result = None
    hourly_thermal_transmission_input = data.get("hourly_thermal_transmission_properties_clause_6_5_8")
    if isinstance(hourly_thermal_transmission_input, dict):
        hourly_thermal_transmission_result = summarize_hourly_thermal_transmission_properties_6_5_8(hourly_thermal_transmission_input)

    hourly_adjacent_unconditioned_temp_result = None
    hourly_adjacent_unconditioned_temp_input = data.get("hourly_adjacent_unconditioned_zone_temperature_clause_6_5_9")
    if isinstance(hourly_adjacent_unconditioned_temp_input, dict):
        hourly_adjacent_unconditioned_temp_result = summarize_hourly_adjacent_unconditioned_zone_temperature_6_5_9(hourly_adjacent_unconditioned_temp_input)

    hourly_ventilation_result = None
    hourly_ventilation_input = data.get("hourly_ventilation_heat_transfer_supply_moisture_clause_6_5_10")
    if isinstance(hourly_ventilation_input, dict):
        hourly_ventilation_result = summarize_hourly_ventilation_heat_transfer_supply_moisture_6_5_10(hourly_ventilation_input)

    hourly_internal_env_capacity_result = None
    hourly_internal_env_capacity_input = data.get("hourly_internal_environment_capacity_clause_6_5_11")
    if isinstance(hourly_internal_env_capacity_input, dict):
        hourly_internal_env_capacity_result = summarize_hourly_internal_environment_capacity_6_5_11(hourly_internal_env_capacity_input)

    hourly_internal_heat_gains_result = None
    hourly_internal_heat_gains_input = data.get("hourly_internal_heat_gains_clause_6_5_12")
    if isinstance(hourly_internal_heat_gains_input, dict):
        hourly_internal_heat_gains_result = summarize_hourly_internal_heat_gains_6_5_12(hourly_internal_heat_gains_input)

    hourly_solar_gains_result = None
    hourly_solar_gains_input = data.get("hourly_solar_gains_clause_6_5_13")
    if isinstance(hourly_solar_gains_input, dict):
        hourly_solar_gains_result = summarize_hourly_solar_gains_6_5_13(hourly_solar_gains_input)

    hourly_moisture_result = None
    hourly_moisture_input = data.get("hourly_moisture_content_and_latent_heat_load_clause_6_5_14")
    if isinstance(hourly_moisture_input, dict):
        hourly_moisture_result = summarize_hourly_moisture_content_and_latent_heat_load_6_5_14(hourly_moisture_input)

    hourly_key_monthly_result = None
    hourly_key_monthly_input = data.get("hourly_key_monthly_data_from_hourly_output_clause_6_5_15")
    if isinstance(hourly_key_monthly_input, dict):
        hourly_key_monthly_result = summarize_hourly_key_monthly_data_from_hourly_output_6_5_15(hourly_key_monthly_input)


    quality_control_report_result = None
    quality_control_report_input = data.get("quality_control_calculation_report_clause_7_1")
    if isinstance(quality_control_report_input, dict):
        quality_control_report_result = summarize_quality_control_calculation_report_7_1(quality_control_report_input)

    hourly_verification_result = None
    hourly_verification_input = data.get("hourly_method_verification_cases_clause_7_2_scaffold")
    if isinstance(hourly_verification_input, dict):
        hourly_verification_result = summarize_hourly_method_verification_cases_7_2_scaffold(hourly_verification_input)

    hourly_alternative_validation_result = None
    hourly_alternative_validation_input = data.get("hourly_method_validation_alternative_procedures_clause_7_3")
    if isinstance(hourly_alternative_validation_input, dict):
        hourly_alternative_validation_result = summarize_hourly_method_validation_alternative_procedures_7_3(hourly_alternative_validation_input)

    compliance_check_result = None
    compliance_check_input = data.get("compliance_check_clause_8")
    if isinstance(compliance_check_input, dict):
        compliance_check_result = summarize_compliance_check_clause_8(compliance_check_input)

    non_annex_f_g_table_metadata_closure_result = None
    non_annex_f_g_input = data.get("non_annex_f_g_table_metadata_closure")
    if isinstance(non_annex_f_g_input, dict) and non_annex_f_g_input.get("include_summary", False):
        non_annex_f_g_table_metadata_closure_result = summarize_non_annex_f_g_table_metadata_closure(
            include_rows=bool(non_annex_f_g_input.get("include_rows", True))
        )

    hourly_solver_integration_plan_result = None
    hourly_solver_integration_plan_input = data.get("hourly_solver_integration_plan_clause_6_5")
    if isinstance(hourly_solver_integration_plan_input, dict):
        hourly_solver_integration_plan_result = summarize_hourly_solver_integration_plan_clause_6_5(hourly_solver_integration_plan_input)

    hourly_state_vector_result = None
    hourly_state_vector_input = data.get("hourly_solver_state_vector_and_node_indexing_clause_6_5_6_1")
    if isinstance(hourly_state_vector_input, dict):
        hourly_state_vector_result = summarize_hourly_solver_state_vector_and_node_indexing_6_5_6_1(hourly_state_vector_input)

    hourly_matrix_assembly_result = None
    hourly_matrix_assembly_input = data.get("hourly_solver_matrix_assembly_scaffold_clause_6_5_6_2_6_5_6_3")
    if isinstance(hourly_matrix_assembly_input, dict):
        hourly_matrix_assembly_result = summarize_hourly_solver_matrix_assembly_scaffold_6_5_6_2_6_5_6_3(hourly_matrix_assembly_input)

    hourly_zone_air_balance_coefficients_result = None
    hourly_zone_air_balance_coefficients_input = data.get("hourly_solver_zone_air_balance_row_coefficients_clause_6_5_6_2")
    if isinstance(hourly_zone_air_balance_coefficients_input, dict):
        hourly_zone_air_balance_coefficients_result = summarize_hourly_solver_zone_air_balance_row_coefficients_6_5_6_2(hourly_zone_air_balance_coefficients_input)

    hourly_element_internal_surface_coefficients_result = None
    hourly_element_internal_surface_coefficients_input = data.get("hourly_solver_element_internal_surface_row_coefficients_clause_6_5_6_3")
    if isinstance(hourly_element_internal_surface_coefficients_input, dict):
        hourly_element_internal_surface_coefficients_result = summarize_hourly_solver_element_internal_surface_row_coefficients_6_5_6_3(hourly_element_internal_surface_coefficients_input)

    hourly_element_inside_node_coefficients_result = None
    hourly_element_inside_node_coefficients_input = data.get("hourly_solver_element_inside_node_row_coefficients_clause_6_5_6_3")
    if isinstance(hourly_element_inside_node_coefficients_input, dict):
        hourly_element_inside_node_coefficients_result = summarize_hourly_solver_element_inside_node_row_coefficients_6_5_6_3(hourly_element_inside_node_coefficients_input)

    hourly_element_external_surface_coefficients_result = None
    hourly_element_external_surface_coefficients_input = data.get("hourly_solver_element_external_surface_row_coefficients_clause_6_5_6_3")
    if isinstance(hourly_element_external_surface_coefficients_input, dict):
        hourly_element_external_surface_coefficients_result = summarize_hourly_solver_element_external_surface_row_coefficients_6_5_6_3(hourly_element_external_surface_coefficients_input)

    hourly_internal_partition_external_surface_override_result = None
    hourly_internal_partition_external_surface_override_input = data.get("hourly_solver_internal_partition_external_surface_override_clause_6_5_6_3")
    if isinstance(hourly_internal_partition_external_surface_override_input, dict):
        hourly_internal_partition_external_surface_override_result = summarize_hourly_solver_internal_partition_external_surface_override_6_5_6_3(hourly_internal_partition_external_surface_override_input)

    hourly_complete_element_row_set_result = None
    hourly_complete_element_row_set_input = data.get("hourly_solver_complete_element_row_set_clause_6_5_6_3")
    if isinstance(hourly_complete_element_row_set_input, dict):
        hourly_complete_element_row_set_result = summarize_hourly_solver_complete_element_row_set_6_5_6_3(hourly_complete_element_row_set_input)

    hourly_full_matrix_assembly_result = None
    hourly_full_matrix_assembly_input = data.get("hourly_solver_full_matrix_assembly_clause_6_5_6")
    if isinstance(hourly_full_matrix_assembly_input, dict):
        hourly_full_matrix_assembly_result = summarize_hourly_solver_full_matrix_assembly_6_5_6(hourly_full_matrix_assembly_input)

    hourly_linear_solution_result = None
    hourly_linear_solution_input = data.get("hourly_solver_linear_solution_clause_6_5_6_1")
    if isinstance(hourly_linear_solution_input, dict):
        hourly_linear_solution_result = summarize_hourly_solver_linear_solution_6_5_6_1(hourly_linear_solution_input)

    hourly_single_step_result_extraction_result = None
    hourly_single_step_result_extraction_input = data.get("hourly_solver_single_step_result_extraction_clause_6_5_5_6_5_6")
    if isinstance(hourly_single_step_result_extraction_input, dict):
        hourly_single_step_result_extraction_result = build_single_step_result_extraction_summary_35_36_37(hourly_single_step_result_extraction_input)

    hourly_time_loop_scaffold_result = None
    hourly_time_loop_scaffold_input = data.get("hourly_solver_time_loop_scaffold_clause_6_5_4_6_5_5_6_5_6")
    if isinstance(hourly_time_loop_scaffold_input, dict):
        hourly_time_loop_scaffold_result = summarize_hourly_solver_time_loop_scaffold_6_5_4_6_5_5_6_5_6(hourly_time_loop_scaffold_input)

    hourly_dynamic_previous_state_reassembly_result = None
    hourly_dynamic_previous_state_reassembly_input = data.get("hourly_solver_dynamic_previous_state_matrix_reassembly_clause_6_5_6")
    if isinstance(hourly_dynamic_previous_state_reassembly_input, dict):
        hourly_dynamic_previous_state_reassembly_result = summarize_hourly_solver_dynamic_previous_state_matrix_reassembly_6_5_6(hourly_dynamic_previous_state_reassembly_input)

    hourly_load_control_iteration_result = None
    hourly_load_control_iteration_input = data.get("hourly_solver_load_control_iteration_clause_6_5_5")
    if isinstance(hourly_load_control_iteration_input, dict):
        hourly_load_control_iteration_result = summarize_hourly_solver_load_control_iteration_6_5_5(hourly_load_control_iteration_input)

    hourly_energy_need_postprocessing_result = None
    hourly_energy_need_postprocessing_input = data.get("hourly_energy_need_postprocessing_clause_6_5_4_2_6_5_15")
    if isinstance(hourly_energy_need_postprocessing_input, dict):
        if hourly_energy_need_postprocessing_input.get("use_hourly_load_control_iteration_result") is True:
            if hourly_load_control_iteration_result is None:
                raise ValueError("hourly_energy_need_postprocessing requires hourly_solver_load_control_iteration result when use_hourly_load_control_iteration_result is true")
            hourly_energy_need_postprocessing_input = dict(hourly_energy_need_postprocessing_input)
            hourly_energy_need_postprocessing_input["hourly_load_control_summary"] = hourly_load_control_iteration_result
        hourly_energy_need_postprocessing_result = summarize_hourly_energy_need_postprocessing_6_5_4_2_6_5_15(hourly_energy_need_postprocessing_input)

    hourly_verification_input_package_result = None
    hourly_verification_input_package_input = data.get("hourly_method_verification_case_input_package_clause_7_2")
    if isinstance(hourly_verification_input_package_input, dict):
        hourly_verification_input_package_result = summarize_hourly_method_verification_case_input_package_7_2(hourly_verification_input_package_input)

    hourly_verification_reference_digitization_result = None
    hourly_verification_reference_digitization_input = data.get("hourly_method_verification_reference_tables_23_26_and_28_34_digitization")
    if isinstance(hourly_verification_reference_digitization_input, dict):
        hourly_verification_reference_digitization_result = summarize_hourly_method_verification_reference_tables_23_26_and_28_34_digitization(hourly_verification_reference_digitization_input)

    hourly_verification_runner_check_result = None
    hourly_verification_runner_check_input = data.get("hourly_method_verification_runner_clause_7_2_check")
    if isinstance(hourly_verification_runner_check_input, dict):
        hourly_verification_runner_check_result = summarize_hourly_method_verification_runner_clause_7_2_check(hourly_verification_runner_check_input)

    hourly_verification_case600_trial_result = None
    hourly_verification_case600_trial_input = data.get("clause_7_2_end_to_end_case_600_execution_trial")
    if isinstance(hourly_verification_case600_trial_input, dict):
        hourly_verification_case600_trial_result = summarize_clause72_case600_execution_trial(hourly_verification_case600_trial_input)

    hourly_verification_case600_solver_binding_result = None
    hourly_verification_case600_solver_binding_input = data.get("clause_7_2_case_600_solver_generated_execution_binding")
    if isinstance(hourly_verification_case600_solver_binding_input, dict):
        hourly_verification_case600_solver_binding_result = summarize_clause72_case600_solver_generated_execution_binding(hourly_verification_case600_solver_binding_input)

    hourly_verification_case600_full_year_input_route_result = None
    hourly_verification_case600_full_year_input_route_input = data.get("clause_7_2_case_600_full_year_hourly_input_route")
    if isinstance(hourly_verification_case600_full_year_input_route_input, dict):
        hourly_verification_case600_full_year_input_route_result = summarize_clause72_case600_full_year_hourly_input_route(hourly_verification_case600_full_year_input_route_input)

    external_validation_intake_result = None
    external_validation_intake_input = data.get("external_detailed_solver_and_excel_validation_intake_v0_67")
    if isinstance(external_validation_intake_input, dict):
        external_validation_intake_result = summarize_external_validation_intake_v0_67(external_validation_intake_input)

    external_code_case600_adapter_result = None
    external_code_case600_adapter_input = data.get("external_code_case600_adapter_v0_68")
    if isinstance(external_code_case600_adapter_input, dict):
        external_code_case600_adapter_result = summarize_external_code_case600_adapter_7_2(external_code_case600_adapter_input)

    external_code_case600_reference_comparison_result = None
    external_code_case600_reference_comparison_input = data.get("external_code_case600_reference_comparison_v0_69")
    if isinstance(external_code_case600_reference_comparison_input, dict):
        external_code_case600_reference_comparison_result = summarize_external_code_case600_reference_comparison_v0_69(external_code_case600_reference_comparison_input)

    external_code_case600_v070_result = None
    external_code_case600_v070_input = data.get("external_code_case600_official_input_or_excel_macro_output_details_v0_70")
    if isinstance(external_code_case600_v070_input, dict):
        external_code_case600_v070_result = summarize_external_code_case600_official_input_or_excel_macro_output_details_v0_70(external_code_case600_v070_input)

    external_code_case600_v071_result = None
    external_code_case600_v071_input = data.get("external_code_case600_excel_v3_exact_input_mapping_v0_71")
    if isinstance(external_code_case600_v071_input, dict):
        external_code_case600_v071_result = summarize_case600_excel_v3_to_external_code_exact_input_mapping_v0_71(external_code_case600_v071_input)

    excel_only_validation_policy_result = None
    excel_only_validation_policy_input = data.get("excel_only_validation_policy_v0_72")
    if isinstance(excel_only_validation_policy_input, dict):
        excel_only_validation_policy_result = summarize_excel_only_validation_policy_v0_72(excel_only_validation_policy_input)

    best940_v293_neutral_input_extraction_result = None
    best940_v293_full_solver_binding_result = None
    best940_v293_neutral_input_extraction_input = data.get("best940_v293_neutral_input_extraction_v0_74")
    if isinstance(best940_v293_neutral_input_extraction_input, dict):
        best940_v293_neutral_input_extraction_result = summarize_best940_v293_neutral_input_extraction_v0_74(best940_v293_neutral_input_extraction_input)
    best940_v293_full_time_loop_execution_result = None
    if isinstance(data.get("best940_v293_full_time_loop_execution_v0_76"), dict):
        best940_v293_full_time_loop_execution_result = summarize_best940_v293_full_time_loop_execution_v0_76()
    best600_v300_full_time_loop_execution_result = None
    if isinstance(data.get("best600_v300_full_time_loop_execution_v0_80"), dict):
        best600_v300_full_time_loop_execution_result = summarize_best600_v300_full_time_loop_execution_v0_80()
    best600_v300_output_details_node_temperature_result = None
    if isinstance(data.get("best600_v300_output_details_node_temperature_comparison_v0_81"), dict):
        best600_v300_output_details_node_temperature_result = summarize_best600_v300_output_details_node_temperature_comparison_v0_81()

    best940_v293_full_solver_binding_input = data.get("best940_v293_full_solver_binding_v0_75")
    if isinstance(best940_v293_full_solver_binding_input, dict):
        best940_v293_full_solver_binding_result = summarize_best940_v293_full_solver_binding_v0_75(best940_v293_full_solver_binding_input)

    root.joinpath("outputs").mkdir(exist_ok=True)
    root.joinpath("reports").mkdir(exist_ok=True)
    result = {
        "case_id": data["case_id"],
        "status": "schema_valid_geometry_adjacent_unconditioned_residential_spatial_average_thermal_coupling_annex_d_monthly_transmission_monthly_ventilation_monthly_internal_gains_monthly_solar_heat_gains_monthly_heat_capacity_monthly_utilization_monthly_intermittency_monthly_overheating_monthly_season_humidity_monthly_core_monthly_integrated_precheck_annual_loop_and_raw_input_builder_annex_e_annex_f_annex_g_and_hourly_scaffold_zone_balance_helpers_material_boundary_metadata_hourly_node_properties_hourly_thermal_transmission_hourly_adjacent_unconditioned_temperature_hourly_ventilation_heat_transfer_supply_temperature_hourly_internal_environment_capacity_hourly_internal_heat_gains_hourly_solar_gains_hourly_moisture_eq84_hourly_key_monthly_data_clause6515_and_clause71_quality_control_report_clause72_verification_scaffold_clause73_alternative_validation_hooks_clause8_compliance_check_scaffold_hourly_solver_integration_plan_state_vector_indexing_matrix_assembly_scaffold_zone_air_row_coefficients_element_internal_surface_row_coefficients_and_element_inside_node_row_coefficients_element_external_surface_row_coefficients_internal_partition_external_surface_override_complete_element_row_set_full_matrix_assembly_linear_solution_single_step_result_extraction_time_loop_scaffold_dynamic_previous_state_reassembly_load_control_iteration_energy_need_postprocessing_clause72_input_package_clause72_reference_digitization_case600_execution_trial_case600_solver_binding_no_final_clause72_verification",
        "calculation_method": data["calculation_method"],
        "zone_geometry": zone_geometry,
        "adjacent_unconditioned_zones": unconditioned_results,
        "residential_spatial_temperature_averaging": residential_result,
        "thermal_coupling": thermal_coupling_result,
        "annex_d_monthly_thermal_coupling": annex_d_result,
        "monthly_ventilation_heat_transfer": monthly_ventilation_result,
        "monthly_internal_heat_gains": monthly_internal_result,
        "monthly_solar_heat_gains": monthly_solar_result,
        "monthly_internal_effective_heat_capacity": monthly_heat_capacity_result,
        "monthly_utilization_factors": monthly_utilization_result,
        "monthly_calculation_temperature_and_intermittency": monthly_intermittency_result,
        "monthly_overheating_indicator": monthly_overheating_result,
        "monthly_season_length_and_humidification": monthly_season_humidity_result,
        "monthly_transmission_heat_transfer": monthly_transmission_result,
        "monthly_core_energy_need": monthly_core_result,
        "monthly_integrated_precheck": monthly_integrated_result,
        "monthly_annual_precheck": monthly_annual_result,
        "monthly_raw_zone_input_builder": monthly_raw_input_builder_result,
        "annual_raw_zone_input_builder": annual_raw_input_builder_result,
        "annex_e_windows_special_elements_start": annex_e_result,
        "annex_f_solar_shading_reduction_factors_start": annex_f_result,
        "annex_g_dynamic_transparent_building_elements_start": annex_g_result,
        "hourly_method_scaffold_clause_6_5": hourly_method_result,
        "hourly_load_control_clause_6_5_5_start": hourly_load_control_result,
        "hourly_zone_energy_balance_clause_6_5_6": hourly_zone_energy_balance_result,
        "hourly_building_element_balance_clause_6_5_6_3": hourly_building_element_balance_result,
        "materials_boundary_condition_tables": materials_boundary_result,
        "hourly_node_properties_clause_6_5_7": hourly_node_properties_result,
        "hourly_thermal_transmission_properties_clause_6_5_8": hourly_thermal_transmission_result,
        "hourly_adjacent_unconditioned_zone_temperature_clause_6_5_9": hourly_adjacent_unconditioned_temp_result,
        "hourly_ventilation_heat_transfer_supply_moisture_clause_6_5_10": hourly_ventilation_result,
        "hourly_internal_environment_capacity_clause_6_5_11": hourly_internal_env_capacity_result,
        "hourly_internal_heat_gains_clause_6_5_12": hourly_internal_heat_gains_result,
        "hourly_solar_gains_clause_6_5_13": hourly_solar_gains_result,
        "hourly_moisture_content_and_latent_heat_load_clause_6_5_14": hourly_moisture_result,
        "hourly_key_monthly_data_from_hourly_output_clause_6_5_15": hourly_key_monthly_result,
        "quality_control_calculation_report_clause_7_1": quality_control_report_result,
        "hourly_method_verification_cases_clause_7_2_scaffold": hourly_verification_result,
        "hourly_method_validation_alternative_procedures_clause_7_3": hourly_alternative_validation_result,
        "compliance_check_clause_8": compliance_check_result,
        "non_annex_f_g_table_metadata_closure": non_annex_f_g_table_metadata_closure_result,
        "hourly_solver_integration_plan_clause_6_5": hourly_solver_integration_plan_result,
        "hourly_solver_state_vector_and_node_indexing_clause_6_5_6_1": hourly_state_vector_result,
        "hourly_solver_matrix_assembly_scaffold_clause_6_5_6_2_6_5_6_3": hourly_matrix_assembly_result,
        "hourly_solver_zone_air_balance_row_coefficients_clause_6_5_6_2": hourly_zone_air_balance_coefficients_result,
        "hourly_solver_element_internal_surface_row_coefficients_clause_6_5_6_3": hourly_element_internal_surface_coefficients_result,
        "hourly_solver_element_inside_node_row_coefficients_clause_6_5_6_3": hourly_element_inside_node_coefficients_result,
        "hourly_solver_element_external_surface_row_coefficients_clause_6_5_6_3": hourly_element_external_surface_coefficients_result,
        "hourly_solver_internal_partition_external_surface_override_clause_6_5_6_3": hourly_internal_partition_external_surface_override_result,
        "hourly_solver_complete_element_row_set_clause_6_5_6_3": hourly_complete_element_row_set_result,
        "hourly_solver_full_matrix_assembly_clause_6_5_6": hourly_full_matrix_assembly_result,
        "hourly_solver_linear_solution_clause_6_5_6_1": hourly_linear_solution_result,
        "hourly_solver_single_step_result_extraction_clause_6_5_5_6_5_6": hourly_single_step_result_extraction_result,
        "hourly_solver_time_loop_scaffold_clause_6_5_4_6_5_5_6_5_6": hourly_time_loop_scaffold_result,
        "hourly_solver_dynamic_previous_state_matrix_reassembly_clause_6_5_6": hourly_dynamic_previous_state_reassembly_result,
        "hourly_solver_load_control_iteration_clause_6_5_5": hourly_load_control_iteration_result,
        "hourly_energy_need_postprocessing_clause_6_5_4_2_6_5_15": hourly_energy_need_postprocessing_result,
        "hourly_method_verification_case_input_package_clause_7_2": hourly_verification_input_package_result,
        "hourly_method_verification_reference_tables_23_26_and_28_34_digitization": hourly_verification_reference_digitization_result,
        "hourly_method_verification_runner_clause_7_2_check": hourly_verification_runner_check_result,
        "clause_7_2_end_to_end_case_600_execution_trial": hourly_verification_case600_trial_result,
        "clause_7_2_case_600_solver_generated_execution_binding": hourly_verification_case600_solver_binding_result,
        "clause_7_2_case_600_full_year_hourly_input_route": hourly_verification_case600_full_year_input_route_result,
        "external_detailed_solver_and_excel_validation_intake_v0_67": external_validation_intake_result,
        "external_code_case600_adapter_v0_68": external_code_case600_adapter_result,
        "external_code_case600_reference_comparison_v0_69": external_code_case600_reference_comparison_result,
        "external_code_case600_official_input_or_excel_macro_output_details_v0_70": external_code_case600_v070_result,
        "external_code_case600_excel_v3_exact_input_mapping_v0_71": external_code_case600_v071_result,
        "excel_only_validation_policy_v0_72": excel_only_validation_policy_result,
        "best940_v293_neutral_input_extraction_v0_74": best940_v293_neutral_input_extraction_result,
        "best940_v293_full_solver_binding_v0_75": best940_v293_full_solver_binding_result,
        "best940_v293_full_time_loop_execution_v0_76": best940_v293_full_time_loop_execution_result,
        "best600_v300_full_time_loop_execution_v0_80": best600_v300_full_time_loop_execution_result,
        "best600_v300_output_details_node_temperature_comparison_v0_81": best600_v300_output_details_node_temperature_result,
        "message": "The input schema is valid, thermal-zone geometry aggregation has been checked, Clause 6.4.5 adjacent unconditioned-zone monthly helper calculations have run, Clause 6.6 monthly helper blocks have run when provided, the v0.19 annual monthly-loop precheck has run when provided, the v0.20 raw-zone monthly input builder has run when provided, the v0.21 Annex E window/sunspace helper precheck, v0.22 Annex F solar-shading helper precheck, v0.23 Annex G dynamic transparent-element helper precheck, v0.24 Clause 6.5 hourly-method scaffold precheck, and v0.25 Clause 6.5.5 hourly load-control precheck, and v0.27 Clause 6.5.6 zone energy-balance precheck and v0.27 Clause 6.5.6.3 building-element balance precheck and v0.29 Clause 6.5.7 hourly node-property precheck and v0.30 Clause 6.5.8 hourly thermal-transmission property precheck and v0.31 Clause 6.5.9 hourly adjacent unconditioned-zone temperature precheck and v0.32 Clause 6.5.10 hourly ventilation heat-transfer/supply-temperature precheck and v0.33 Clause 6.5.11 hourly internal-environment capacity precheck and v0.34 Clause 6.5.12 hourly internal heat-gain precheck and v0.35 Clause 6.5.13 hourly solar-gain precheck and v0.37 Clause 6.5.14 hourly moisture/latent-load precheck including Eq. (84) and v0.38 Clause 6.5.15 hourly key-monthly-data precheck and v0.39 Clause 7.1 quality-control calculation-report precheck and v0.40 Clause 7.2 hourly verification-case scaffold and v0.41 Clause 7.3 alternative hourly-method validation hooks and v0.42 Clause 8 compliance-check scaffold and v0.45 Clause 6.5 hourly-solver integration plan and v0.46 Clause 6.5.6.1 state-vector/node-indexing scaffold and v0.47 Clause 6.5.6.2/6.5.6.3 Matrix A / Vector B assembly scaffold and v0.48 Clause 6.5.6.2 Equation (38) zone-air row coefficient mapper and v0.49 Clause 6.5.6.3 Equation (39) element internal-surface row coefficient mapper and v0.50 Clause 6.5.6.3 Equation (40) element inside-node row coefficient mapper and v0.51 Clause 6.5.6.3 Equation (41) element external-surface row coefficient mapper and v0.52 Clause 6.5.6.3 Equation (42) internal-partition external-side override row mapper and v0.53 Clause 6.5.6.3 complete element-row-set assembler and v0.54 Clause 6.5.6 full Matrix A / Vector B assembly and v0.55 one-hour Equation (37) linear solution and v0.56 single-step temperature/result extraction and v0.57 hourly time-loop scaffold and v0.58 dynamic previous-state matrix reassembly and v0.59 Clause 6.5.5 load-control iteration and v0.60 Clause 6.5.4.2/6.5.15 hourly energy-need postprocessing and v0.61 Clause 7.2 verification-case input/reference package and v0.62 Clause 7.2 Tables 23-26 and 28-34 digitized reference package and v0.63 Clause 7.2 verification-runner check and v0.64 Clause 7.2 case 600 execution trial and v0.65 Clause 7.2 case 600 solver-generated execution binding and v0.66 Clause 7.2 case 600 full-year hourly input route and v0.67 external detailed-solver / Excel validation intake have run when provided. Clause 7.2 final verification is not claimed unless all six cases, all required metrics, and explicit tolerances pass; no legal compliance certification is claimed in v0.70_external_code_case600_official_input_extraction_or_excel_macro_case600_output_details."
    }
    if quality_control_report_result is not None:
        quality_control_paths = write_quality_control_report_files(
            quality_control_report_result,
            root / "reports",
            f"{data['case_id']}_quality_control_calculation_report_clause_7_1",
        )
        result["quality_control_calculation_report_files"] = quality_control_paths
    if hourly_verification_result is not None:
        hourly_verification_paths = write_verification_scaffold_report_files(
            hourly_verification_result,
            root / "reports",
            f"{data['case_id']}_hourly_method_verification_cases_clause_7_2_scaffold",
        )
        result["hourly_method_verification_cases_clause_7_2_scaffold_files"] = hourly_verification_paths
    if hourly_alternative_validation_result is not None:
        hourly_alternative_validation_paths = write_alternative_validation_report_files(
            hourly_alternative_validation_result,
            root / "reports",
            f"{data['case_id']}_hourly_method_validation_alternative_procedures_clause_7_3",
        )
        result["hourly_method_validation_alternative_procedures_clause_7_3_files"] = hourly_alternative_validation_paths
    if compliance_check_result is not None:
        compliance_check_paths = write_compliance_check_report_files(
            compliance_check_result,
            root / "reports",
            f"{data['case_id']}_compliance_check_clause_8",
        )
        result["compliance_check_clause_8_files"] = compliance_check_paths
    if hourly_solver_integration_plan_result is not None:
        hourly_solver_integration_plan_paths = write_hourly_solver_integration_plan_report_files(
            hourly_solver_integration_plan_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_integration_plan_clause_6_5",
        )
        result["hourly_solver_integration_plan_clause_6_5_files"] = hourly_solver_integration_plan_paths
    if hourly_state_vector_result is not None:
        hourly_state_vector_paths = write_hourly_state_vector_report_files(
            hourly_state_vector_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_state_vector_and_node_indexing_clause_6_5_6_1",
        )
        result["hourly_solver_state_vector_and_node_indexing_clause_6_5_6_1_files"] = hourly_state_vector_paths
    if hourly_matrix_assembly_result is not None:
        hourly_matrix_assembly_paths = write_hourly_matrix_assembly_scaffold_report_files(
            hourly_matrix_assembly_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_matrix_assembly_scaffold_clause_6_5_6_2_6_5_6_3",
        )
        result["hourly_solver_matrix_assembly_scaffold_clause_6_5_6_2_6_5_6_3_files"] = hourly_matrix_assembly_paths

    if hourly_zone_air_balance_coefficients_result is not None:
        hourly_zone_air_balance_coefficients_paths = write_hourly_zone_air_balance_coefficients_report_files(
            hourly_zone_air_balance_coefficients_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_zone_air_balance_row_coefficients_clause_6_5_6_2",
        )
        result["hourly_solver_zone_air_balance_row_coefficients_clause_6_5_6_2_files"] = hourly_zone_air_balance_coefficients_paths

    if hourly_element_internal_surface_coefficients_result is not None:
        hourly_element_internal_surface_coefficients_paths = write_hourly_element_internal_surface_coefficients_report_files(
            hourly_element_internal_surface_coefficients_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_element_internal_surface_row_coefficients_clause_6_5_6_3",
        )
        result["hourly_solver_element_internal_surface_row_coefficients_clause_6_5_6_3_files"] = hourly_element_internal_surface_coefficients_paths

    if hourly_element_inside_node_coefficients_result is not None:
        hourly_element_inside_node_coefficients_paths = write_hourly_element_inside_node_coefficients_report_files(
            hourly_element_inside_node_coefficients_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_element_inside_node_row_coefficients_clause_6_5_6_3",
        )
        result["hourly_solver_element_inside_node_row_coefficients_clause_6_5_6_3_files"] = hourly_element_inside_node_coefficients_paths

    if hourly_element_external_surface_coefficients_result is not None:
        hourly_element_external_surface_coefficients_paths = write_hourly_element_external_surface_coefficients_report_files(
            hourly_element_external_surface_coefficients_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_element_external_surface_row_coefficients_clause_6_5_6_3",
        )
        result["hourly_solver_element_external_surface_row_coefficients_clause_6_5_6_3_files"] = hourly_element_external_surface_coefficients_paths

    if hourly_internal_partition_external_surface_override_result is not None:
        hourly_internal_partition_external_surface_override_paths = write_internal_partition_external_surface_override_report_files(
            hourly_internal_partition_external_surface_override_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_internal_partition_external_surface_override_clause_6_5_6_3",
        )
        result["hourly_solver_internal_partition_external_surface_override_clause_6_5_6_3_files"] = hourly_internal_partition_external_surface_override_paths

    if hourly_complete_element_row_set_result is not None:
        hourly_complete_element_row_set_paths = write_hourly_complete_element_row_set_report_files(
            hourly_complete_element_row_set_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_complete_element_row_set_clause_6_5_6_3",
        )
        result["hourly_solver_complete_element_row_set_clause_6_5_6_3_files"] = hourly_complete_element_row_set_paths

    if hourly_full_matrix_assembly_result is not None:
        hourly_full_matrix_assembly_paths = write_hourly_full_matrix_assembly_report_files(
            hourly_full_matrix_assembly_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_full_matrix_assembly_clause_6_5_6",
        )
        result["hourly_solver_full_matrix_assembly_clause_6_5_6_files"] = hourly_full_matrix_assembly_paths

    if hourly_linear_solution_result is not None:
        hourly_linear_solution_paths = write_hourly_linear_solution_report_files(
            hourly_linear_solution_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_linear_solution_clause_6_5_6_1",
        )
        result["hourly_solver_linear_solution_clause_6_5_6_1_files"] = hourly_linear_solution_paths

    if hourly_single_step_result_extraction_result is not None:
        hourly_single_step_result_extraction_paths = write_hourly_single_step_result_extraction_report_files(
            hourly_single_step_result_extraction_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_single_step_result_extraction_clause_6_5_5_6_5_6",
        )
        result["hourly_solver_single_step_result_extraction_clause_6_5_5_6_5_6_files"] = hourly_single_step_result_extraction_paths

    if hourly_time_loop_scaffold_result is not None:
        hourly_time_loop_scaffold_paths = write_hourly_time_loop_scaffold_report_files(
            hourly_time_loop_scaffold_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_time_loop_scaffold_clause_6_5_4_6_5_5_6_5_6",
        )
        result["hourly_solver_time_loop_scaffold_clause_6_5_4_6_5_5_6_5_6_files"] = hourly_time_loop_scaffold_paths

    if hourly_dynamic_previous_state_reassembly_result is not None:
        hourly_dynamic_previous_state_reassembly_paths = write_hourly_dynamic_previous_state_reassembly_report_files(
            hourly_dynamic_previous_state_reassembly_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_dynamic_previous_state_matrix_reassembly_clause_6_5_6",
        )
        result["hourly_solver_dynamic_previous_state_matrix_reassembly_clause_6_5_6_files"] = hourly_dynamic_previous_state_reassembly_paths

    if hourly_load_control_iteration_result is not None:
        hourly_load_control_iteration_paths = write_hourly_load_control_iteration_report_files(
            hourly_load_control_iteration_result,
            root / "reports",
            f"{data['case_id']}_hourly_solver_load_control_iteration_clause_6_5_5",
        )
        result["hourly_solver_load_control_iteration_clause_6_5_5_files"] = hourly_load_control_iteration_paths

    if hourly_energy_need_postprocessing_result is not None:
        hourly_energy_need_postprocessing_paths = write_hourly_energy_need_postprocessing_report_files(
            hourly_energy_need_postprocessing_result,
            root / "reports",
            f"{data['case_id']}_hourly_energy_need_postprocessing_clause_6_5_4_2_6_5_15",
        )
        result["hourly_energy_need_postprocessing_clause_6_5_4_2_6_5_15_files"] = hourly_energy_need_postprocessing_paths

    if hourly_verification_input_package_result is not None:
        hourly_verification_input_package_paths = write_hourly_verification_input_package_report_files(
            hourly_verification_input_package_result,
            root / "reports",
            f"{data['case_id']}_hourly_method_verification_case_input_package_clause_7_2",
        )
        result["hourly_method_verification_case_input_package_clause_7_2_files"] = hourly_verification_input_package_paths

    if hourly_verification_reference_digitization_result is not None:
        hourly_verification_reference_digitization_paths = write_hourly_verification_reference_digitization_report_files(
            hourly_verification_reference_digitization_result,
            root / "reports",
            f"{data['case_id']}_hourly_method_verification_reference_tables_23_26_and_28_34_digitization",
        )
        result["hourly_method_verification_reference_tables_23_26_and_28_34_digitization_files"] = hourly_verification_reference_digitization_paths

    if hourly_verification_runner_check_result is not None:
        hourly_verification_runner_check_paths = write_hourly_verification_runner_check_report_files(
            hourly_verification_runner_check_result,
            root / "reports",
            f"{data['case_id']}_hourly_method_verification_runner_clause_7_2_check",
        )
        result["hourly_method_verification_runner_clause_7_2_check_files"] = hourly_verification_runner_check_paths

    if hourly_verification_case600_trial_result is not None:
        hourly_verification_case600_trial_paths = write_case600_execution_trial_report_files(
            hourly_verification_case600_trial_result,
            root / "reports",
            f"{data['case_id']}_clause_7_2_end_to_end_case_600_execution_trial",
        )
        result["clause_7_2_end_to_end_case_600_execution_trial_files"] = hourly_verification_case600_trial_paths

    if hourly_verification_case600_solver_binding_result is not None:
        hourly_verification_case600_solver_binding_paths = write_case600_solver_binding_report_files(
            hourly_verification_case600_solver_binding_result,
            root / "reports",
            f"{data['case_id']}_clause_7_2_case_600_solver_generated_execution_binding",
        )
        result["clause_7_2_case_600_solver_generated_execution_binding_files"] = hourly_verification_case600_solver_binding_paths

    if hourly_verification_case600_full_year_input_route_result is not None:
        hourly_verification_case600_full_year_input_route_paths = write_case600_full_year_input_route_report_files(
            hourly_verification_case600_full_year_input_route_result,
            root / "reports",
            f"{data['case_id']}_clause_7_2_case_600_full_year_hourly_input_route",
        )
        result["clause_7_2_case_600_full_year_hourly_input_route_files"] = hourly_verification_case600_full_year_input_route_paths

    if external_validation_intake_result is not None:
        external_validation_intake_paths = write_external_validation_intake_report_files(
            external_validation_intake_result,
            root / "reports",
            f"{data['case_id']}_external_validation_intake_v0_67",
        )
        result["external_detailed_solver_and_excel_validation_intake_v0_67_files"] = external_validation_intake_paths

    if external_code_case600_adapter_result is not None:
        external_code_case600_adapter_paths = write_external_code_case600_adapter_report_files(
            external_code_case600_adapter_result,
            root / "reports",
            f"{data['case_id']}_external_code_case600_adapter_v0_68",
        )
        result["external_code_case600_adapter_v0_68_files"] = external_code_case600_adapter_paths

    if external_code_case600_reference_comparison_result is not None:
        external_code_case600_reference_comparison_paths = write_external_code_case600_reference_comparison_report_files(
            external_code_case600_reference_comparison_result,
            root / "reports",
            f"{data['case_id']}_external_code_case600_reference_comparison_v0_69",
        )
        result["external_code_case600_reference_comparison_v0_69_files"] = external_code_case600_reference_comparison_paths

    if external_code_case600_v070_result is not None:
        external_code_case600_v070_paths = write_external_code_case600_official_input_or_excel_macro_output_details_report_files(
            external_code_case600_v070_result,
            root / "reports",
            f"{data['case_id']}_external_code_case600_official_input_or_excel_macro_output_details_v0_70",
        )
        result["external_code_case600_official_input_or_excel_macro_output_details_v0_70_files"] = external_code_case600_v070_paths

    if external_code_case600_v071_result is not None:
        external_code_case600_v071_paths = write_case600_excel_v3_to_external_code_exact_input_mapping_report_files(
            external_code_case600_v071_result,
            root / "reports",
            f"{data['case_id']}_external_code_case600_excel_v3_exact_input_mapping_v0_71",
        )
        result["external_code_case600_excel_v3_exact_input_mapping_v0_71_files"] = external_code_case600_v071_paths

    if excel_only_validation_policy_result is not None:
        excel_only_validation_policy_paths = write_excel_only_validation_policy_report_files(
            excel_only_validation_policy_result,
            root / "reports",
            f"{data['case_id']}_excel_only_validation_policy_v0_72",
        )
        result["excel_only_validation_policy_v0_72_files"] = excel_only_validation_policy_paths

    if best940_v293_neutral_input_extraction_result is not None:
        best940_v293_neutral_input_extraction_paths = write_best940_v293_neutral_input_extraction_report_files(
            best940_v293_neutral_input_extraction_result,
            root / "reports",
            f"{data['case_id']}_best940_v293_neutral_input_extraction_v0_74",
        )
        result["best940_v293_neutral_input_extraction_v0_74_files"] = best940_v293_neutral_input_extraction_paths

    if best940_v293_full_solver_binding_result is not None:
        best940_v293_full_solver_binding_paths = write_best940_v293_full_solver_binding_report_files(
            best940_v293_full_solver_binding_result,
            root / "reports",
            f"{data['case_id']}_best940_v293_full_solver_binding_v0_75",
        )
        result["best940_v293_full_solver_binding_v0_75_files"] = best940_v293_full_solver_binding_paths

    (root / "outputs" / f"{data['case_id']}_outputs.json").write_text(json.dumps(result, indent=2, ensure_ascii=False), encoding="utf-8")
    (root / "reports" / f"{data['case_id']}_case_report.md").write_text(
        f"# Case report: {data['case_id']}\n\n"
        "Status: `schema_valid_geometry_adjacent_unconditioned_residential_spatial_average_thermal_coupling_annex_d_monthly_transmission_monthly_ventilation_monthly_internal_gains_monthly_solar_heat_gains_monthly_heat_capacity_monthly_utilization_monthly_intermittency_monthly_overheating_monthly_season_humidity_monthly_core_and_monthly_integrated_precheck_annex_e_annex_f_annex_g_and_hourly_scaffold_zone_balance_helpers_material_boundary_metadata_hourly_node_properties_hourly_thermal_transmission_hourly_adjacent_unconditioned_temperature_hourly_ventilation_heat_transfer_supply_temperature_hourly_internal_environment_capacity_hourly_internal_heat_gains_hourly_solar_gains_hourly_moisture_eq84_hourly_key_monthly_data_clause6515_and_clause71_quality_control_report_clause72_verification_scaffold_clause73_alternative_validation_hooks_clause8_compliance_check_scaffold_hourly_solver_integration_plan_state_vector_indexing_matrix_assembly_scaffold_zone_air_row_coefficients_element_internal_surface_row_coefficients_and_element_inside_node_row_coefficients_element_external_surface_row_coefficients_internal_partition_external_surface_override_complete_element_row_set_full_matrix_assembly_linear_solution_single_step_result_extraction_time_loop_scaffold_dynamic_previous_state_reassembly_load_control_iteration_energy_need_postprocessing_clause72_input_package_clause72_reference_digitization_case600_execution_trial_case600_solver_binding_no_final_clause72_verification`\n\n"
        "The input file validates against the minimal schema. Thermal-zone geometry was aggregated from elementary spaces. "
        "Clause 6.4.5 adjacent thermally unconditioned-zone monthly helper equations, Annex D helpers, Clause 6.6.5 monthly transmission helpers, Clause 6.6.8 monthly solar heat-gain helpers, Clause 6.6.9 monthly internal effective heat-capacity helpers, Clause 6.6.10 monthly utilization-factor helpers, selected Clause 6.6.4 monthly core equations, Annex E helpers, Annex F helpers, and Annex G helpers, Clause 6.5 hourly-method scaffold helpers, Clause 6.5.5 hourly load-control helpers, Clause 6.5.8 thermal-transmission helpers, and Clause 6.5.9 adjacent unconditioned-zone temperature helpers, Clause 6.5.12 internal heat-gain helpers, Clause 6.5.13 hourly solar-gain helpers, and Clause 6.5.14 hourly moisture/latent-load helpers were evaluated for the provided precheck case. "
        "Clause 7.2 verification-case input/reference package, runner-check comparisons, and the case 600 execution trial were prepared when supplied. Final Clause 7.2 verification is not claimed unless all six cases and all required metrics pass with explicit tolerances; no legal compliance certification is claimed in v0.70_external_code_case600_official_input_extraction_or_excel_macro_case600_output_details.\n",
        encoding="utf-8"
    )
    print(json.dumps(result, indent=2, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
