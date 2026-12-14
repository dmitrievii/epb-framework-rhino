from __future__ import annotations

from pathlib import Path
import argparse
import json

from standard_core.control import environmental_property_linear_hysteresis
from standard_core.daylight import (
    daylight_glare_probability,
    external_illuminance_from_irradiance,
    internal_desk_illuminance,
)
from standard_core.schema_validation import load_json_file, validate_minimal_case
from standard_core.control_tables import (
    get_control_condition_event,
    get_control_sensor,
    get_control_type,
    get_reference_control_parameter,
)
from standard_core.annex_c import (
    corrected_extended_fraction,
    get_annex_c_radiation_threshold_klux,
    get_annex_c_state_position,
    resolve_annex_c_state_table,
)
from standard_core.control_modes import (
    day_mode_from_fixed_hours,
    day_mode_from_irradiance_threshold,
    day_mode_from_solar_height,
    day_mode_from_sunrise_sunset,
    daylight_mode_from_internal_desk_illuminance,
    glare_mode_from_external_illuminance,
    hc_mode_from_previous_day_needs,
    hc_mode_from_previous_day_outdoor_temperature,
    occ_mode_from_schedule,
    heat_flow_direction_simplified,
    rad_mode_from_annex_c_illuminance,
    rad_mode_from_annex_c_irradiance,
    rad_mode_with_hysteresis,
    tint_mode_from_operative_temperature,
)
from standard_core.reference_scenarios import lookup_reference_control_state
from standard_core.time_history import (
    run_reference_control_time_history,
    summarize_reference_control_time_history,
)

from standard_core.ventilated_cavity import (
    build_combined_state_id_with_ventilation,
    define_ventilation_state,
    lookup_avf_default_rule,
    select_avf_mode_from_table34,
    validate_ventilation_state_registry,
)
from standard_core.performance import (
    energy_need_difference,
    temperature_exceedance_difference,
    temperature_exceedance_kh,
    weighted_mean_daylight_transmittance,
    weighted_mean_solar_transmittance,
    weighted_mean_thermal_transmittance,
)
from standard_core.input_metadata import (
    get_input_data_metadata,
    get_ventilation_mode,
    get_ventilation_type,
    list_input_data_metadata,
    list_method_selection_template,
    validate_input_value_against_metadata,
)

from standard_core.state_dimensions import (
    build_unique_state_id_from_dimensions,
    describe_annex_c_state_position_dimensions,
    get_annex_c_state_extension_mapping,
    get_shading_state_dimension,
    list_shading_state_dimensions,
    validate_shading_state_registry,
)

from standard_core.time_aggregation import (
    aggregate_hourly_outputs,
    count_hours_by_period,
    validate_hourly_timestamp_sequence,
    validate_hourly_time_step,
)
from standard_core.classification import classify_adaptive_element_model
from standard_core.solver import check_property_convergence

PACKAGE_VERSION = "v1.0_final_audit_validated"


def _run_core_equation_demo(core_inputs: dict) -> dict:
    results: dict[str, float] = {}
    f2 = core_inputs.get("formula_2", {})
    if f2:
        results["formula_2_external_illuminance_lx"] = external_illuminance_from_irradiance(
            solar_irradiance_w_m2=float(f2["solar_irradiance_w_m2"]),
            global_luminous_efficacy_lm_w=float(f2.get("global_luminous_efficacy_lm_w", 115.0)),
        )
    f3 = core_inputs.get("formula_3", {})
    if f3:
        results["formula_3_daylight_glare_probability"] = daylight_glare_probability(
            external_illuminance_lx=float(f3["external_illuminance_lx"]),
        )
    f4 = core_inputs.get("formula_4", {})
    if f4:
        results["formula_4_internal_desk_illuminance_lx"] = internal_desk_illuminance(
            external_illuminance_lx=float(f4["external_illuminance_lx"]),
            daylight_transmittance_tau_v=float(f4["daylight_transmittance_tau_v"]),
            height_above_1m_m=float(f4["height_above_1m_m"]),
            a_dayl_1_m=float(f4["a_dayl_1_m"]),
            b_dayl_lx=float(f4["b_dayl_lx"]),
        )
    f1 = core_inputs.get("formula_1", {})
    if f1:
        results["formula_1_environmental_property_dimensionless"] = environmental_property_linear_hysteresis(
            environmental_parameter_current_x_unit=float(f1["environmental_parameter_current_x_unit"]),
            environmental_parameter_previous_x_unit=float(f1["environmental_parameter_previous_x_unit"]),
            environmental_parameter_min_x_unit=float(f1["environmental_parameter_min_x_unit"]),
            environmental_parameter_max_x_unit=float(f1["environmental_parameter_max_x_unit"]),
            property_min_dimensionless=float(f1["property_min_dimensionless"]),
            property_max_dimensionless=float(f1["property_max_dimensionless"]),
            hysteresis_difference_x_unit=float(f1.get("hysteresis_difference_x_unit", 0.0)),
            clamp_to_property_range=bool(f1.get("clamp_to_property_range", False)),
        )
    return results


def _run_control_table_demo(control_lookup: dict) -> dict:
    results: dict[str, dict[str, str]] = {}
    if control_lookup.get("control_type_identifier"):
        results["table_21_control_type"] = get_control_type(str(control_lookup["control_type_identifier"]))
    if control_lookup.get("condition_mode_identifier"):
        results["table_22_condition_event"] = get_control_condition_event(str(control_lookup["condition_mode_identifier"]))
    if control_lookup.get("sensor_symbol"):
        results["table_23_sensor"] = get_control_sensor(str(control_lookup["sensor_symbol"]))
    if control_lookup.get("parameter_id"):
        results["table_33_reference_control_parameter"] = get_reference_control_parameter(str(control_lookup["parameter_id"]))
    return results


def _run_annex_c_demo(annex_lookup: dict) -> dict:
    results: dict[str, object] = {}
    if not annex_lookup:
        return results
    if annex_lookup.get("radiation_scenario_id"):
        results["annex_c_table_c1_threshold_klux"] = get_annex_c_radiation_threshold_klux(
            scenario_id=str(annex_lookup["radiation_scenario_id"]),
            hc_mode=str(annex_lookup["hc_mode"]),
            tint_mode=str(annex_lookup["tint_mode"]),
            rad_mode=str(annex_lookup["rad_mode"]),
        )
    if annex_lookup.get("element_family"):
        table_number = resolve_annex_c_state_table(
            element_family=str(annex_lookup["element_family"]),
            space_category=str(annex_lookup["space_category"]),
        )
        row = get_annex_c_state_position(
            table_number=table_number,
            control_mode=str(annex_lookup["control_mode"]),
            state_number=int(annex_lookup["state_number"]),
        )
        results["annex_c_state_table_number"] = table_number
        results["annex_c_state_position"] = row
        results["annex_c_corrected_extended_fraction"] = corrected_extended_fraction(
            float(row["fraction_extended_by_rule"]),
            float(row["occupant_correction_fraction"]),
        )
    return results


def _run_reference_control_state_demo(reference_inputs: dict) -> dict:
    results: dict[str, object] = {}
    derived_modes: dict[str, str] = {}
    if not reference_inputs:
        return results
    if reference_inputs.get("derive_hc_mode_from_previous_day_needs") and reference_inputs.get("derive_hc_mode_from_previous_day_outdoor_temperature"):
        raise ValueError("Provide only one HC-MODE derivation block for a single run-case state selection")
    if reference_inputs.get("derive_hc_mode_from_previous_day_needs"):
        hc_case = reference_inputs["derive_hc_mode_from_previous_day_needs"]
        derived_modes["hc_mode"] = hc_mode_from_previous_day_needs(
            previous_day_heating_need_kwh=float(hc_case["previous_day_heating_need_kwh"]),
            previous_day_cooling_need_kwh=float(hc_case["previous_day_cooling_need_kwh"]),
            previous_day_operative_temperature_c=float(hc_case["previous_day_operative_temperature_c"]),
            operative_temperature_low_limit_heating_c=float(hc_case.get("operative_temperature_low_limit_heating_c", 20.0)),
            operative_temperature_high_limit_cooling_c=float(hc_case.get("operative_temperature_high_limit_cooling_c", 23.0)),
        )
        results["derived_hc_mode_from_previous_day_needs"] = derived_modes["hc_mode"]
    if reference_inputs.get("derive_hc_mode_from_previous_day_outdoor_temperature"):
        hc_outdoor_case = reference_inputs["derive_hc_mode_from_previous_day_outdoor_temperature"]
        derived_modes["hc_mode"] = hc_mode_from_previous_day_outdoor_temperature(
            previous_day_outdoor_air_temperature_c=float(hc_outdoor_case["previous_day_outdoor_air_temperature_c"]),
            outdoor_temperature_low_limit_heating_c=float(hc_outdoor_case.get("outdoor_temperature_low_limit_heating_c", 12.0)),
            outdoor_temperature_high_limit_cooling_c=float(hc_outdoor_case.get("outdoor_temperature_high_limit_cooling_c", 16.0)),
        )
        results["derived_hc_mode_from_previous_day_outdoor_temperature"] = derived_modes["hc_mode"]
    if reference_inputs.get("derive_occ_mode_from_schedule"):
        occ_case = reference_inputs["derive_occ_mode_from_schedule"]
        derived_modes["occupancy_mode"] = occ_mode_from_schedule(
            occupied_awake=bool(occ_case.get("occupied_awake", False)),
            occupied_sleeping=bool(occ_case.get("occupied_sleeping", False)),
            fixed_absence=bool(occ_case.get("fixed_absence", False)),
        )
        results["derived_occupancy_mode"] = derived_modes["occupancy_mode"]
    if reference_inputs.get("derive_tint_mode_from_temperature"):
        tint_case = reference_inputs["derive_tint_mode_from_temperature"]
        results["derived_tint_mode"] = tint_mode_from_operative_temperature(
            operative_temperature_c=float(tint_case["operative_temperature_c"]),
            limit_fine_to_high_c=float(tint_case.get("limit_fine_to_high_c", 22.0)),
            limit_high_to_very_high_c=float(tint_case.get("limit_high_to_very_high_c", 24.0)),
        )
    if reference_inputs.get("derive_rad_mode_from_thresholds"):
        rad_case = reference_inputs["derive_rad_mode_from_thresholds"]
        results["derived_rad_mode"] = rad_mode_with_hysteresis(
            illuminance_or_irradiance_value=float(rad_case["illuminance_or_irradiance_value"]),
            low_limit_value=float(rad_case["low_limit_value"]),
            high_limit_value=float(rad_case["high_limit_value"]),
            previous_rad_mode=rad_case.get("previous_rad_mode"),
        )
    if reference_inputs.get("derive_heat_flow_direction"):
        hflow_case = reference_inputs["derive_heat_flow_direction"]
        results["derived_heat_flow_direction"] = heat_flow_direction_simplified(
            indoor_operative_temperature_c=float(hflow_case["indoor_operative_temperature_c"]),
            outdoor_air_temperature_c=float(hflow_case["outdoor_air_temperature_c"]),
        )
    state_case = reference_inputs.get("state_selection", {})
    if state_case:
        hc_mode = str(state_case.get("hc_mode", ""))
        occupancy_mode = str(state_case.get("occupancy_mode", "OCC-AW"))
        if bool(state_case.get("use_derived_hc_mode", False)):
            if "hc_mode" not in derived_modes:
                raise KeyError("use_derived_hc_mode is true, but no HC-MODE derivation block was provided")
            hc_mode = derived_modes["hc_mode"]
        if bool(state_case.get("use_derived_occupancy_mode", False)):
            if "occupancy_mode" not in derived_modes:
                raise KeyError("use_derived_occupancy_mode is true, but no OCC-MODE derivation block was provided")
            occupancy_mode = derived_modes["occupancy_mode"]
        results["reference_control_state"] = lookup_reference_control_state(
            element_family=str(state_case["element_family"]),
            space_category=str(state_case["space_category"]),
            control_mode=str(state_case["control_mode"]),
            day_mode=str(state_case["day_mode"]),
            hc_mode=hc_mode,
            tint_mode=str(state_case["tint_mode"]),
            rad_mode=str(state_case["rad_mode"]),
            glare_mode=str(state_case["glare_mode"]),
            daylight_mode=str(state_case["daylight_mode"]),
            occupancy_mode=occupancy_mode,
            previous_state_number=state_case.get("previous_state_number"),
            apply_occupant_correction=bool(state_case.get("apply_occupant_correction", True)),
        )
    return results


def _run_time_history_control_demo(time_history_inputs: dict) -> dict:
    results: dict[str, object] = {}
    if not time_history_inputs:
        return results
    hourly_results = run_reference_control_time_history(
        element_family=str(time_history_inputs["element_family"]),
        space_category=str(time_history_inputs["space_category"]),
        control_mode=str(time_history_inputs["control_mode"]),
        hourly_control_modes=list(time_history_inputs["hourly_control_modes"]),
        initial_previous_state_number=time_history_inputs.get("initial_previous_state_number"),
        apply_occupant_correction=bool(time_history_inputs.get("apply_occupant_correction", True)),
    )
    results["time_history_control_hourly_results"] = hourly_results
    results["time_history_control_summary"] = summarize_reference_control_time_history(hourly_results)
    return results


def _run_ventilated_cavity_table34_demo(ventilated_cavity_inputs: dict) -> dict:
    results: dict[str, object] = {}
    if not ventilated_cavity_inputs:
        return results
    rule = lookup_avf_default_rule(
        day_mode=str(ventilated_cavity_inputs["day_mode"]),
        hc_mode=str(ventilated_cavity_inputs["hc_mode"]),
        rad_mode=ventilated_cavity_inputs.get("rad_mode"),
        heat_flow_mode=ventilated_cavity_inputs.get("heat_flow_mode"),
    )
    selection = select_avf_mode_from_table34(
        day_mode=str(ventilated_cavity_inputs["day_mode"]),
        hc_mode=str(ventilated_cavity_inputs["hc_mode"]),
        rad_mode=ventilated_cavity_inputs.get("rad_mode"),
        heat_flow_mode=ventilated_cavity_inputs.get("heat_flow_mode"),
        preferred_avf_mode=ventilated_cavity_inputs.get("preferred_avf_mode"),
    )
    results["ventilated_cavity_table34_rule"] = rule
    results["ventilated_cavity_table34_selection"] = selection
    return results



def _run_ventilated_cavity_state_setup_demo(state_setup_inputs: dict) -> dict:
    results: dict[str, object] = {}
    if not state_setup_inputs:
        return results
    states = []
    for item in state_setup_inputs.get("states", []):
        states.append(
            define_ventilation_state(
                state_number=int(item["state_number"]),
                description=str(item["description"]),
                ventilation_type_identifier=str(item["ventilation_type_identifier"]),
                ventilation_mode_identifier=str(item["ventilation_mode_identifier"]),
                mechanical_air_flow_rate_m3_s=item.get("mechanical_air_flow_rate_m3_s"),
                inner_opening_area_m2=item.get("inner_opening_area_m2"),
                outer_opening_area_m2=item.get("outer_opening_area_m2"),
                natural_opening_description=item.get("natural_opening_description"),
            )
        )
    results["ventilated_cavity_states"] = states
    results["ventilated_cavity_state_registry"] = validate_ventilation_state_registry(
        states,
        expected_number_of_ventilation_states=state_setup_inputs.get("expected_number_of_ventilation_states"),
    )
    if state_setup_inputs.get("base_state_id"):
        results["combined_state_ids"] = [
            build_combined_state_id_with_ventilation(str(state_setup_inputs["base_state_id"]), state["ventilation_state_id"])
            for state in states
        ]
    return results


def _run_performance_indicator_demo(performance_inputs: dict) -> dict:
    results: dict[str, object] = {}
    if not performance_inputs:
        return results
    energy_needs = performance_inputs.get("energy_needs", {})
    if energy_needs:
        results["energy_need_differences"] = {
            service: energy_need_difference(
                case_energy_need_kwh_m2a=float(values["case_energy_need_kwh_m2a"]),
                reference_energy_need_kwh_m2a=float(values["reference_energy_need_kwh_m2a"]),
            )
            for service, values in energy_needs.items()
        }
    temperature_case = performance_inputs.get("temperature_exceedance", {})
    if temperature_case:
        low_threshold_c = float(temperature_case.get("low_threshold_c", 20.0))
        high_threshold_c = float(temperature_case.get("high_threshold_c", 25.0))
        time_step_h = float(temperature_case.get("time_step_h", 1.0))
        occupancy_flags = list(temperature_case["occupancy_flags"])
        case_temperatures_c = list(temperature_case["case_operative_temperatures_c"])
        reference_temperatures_c = list(temperature_case["reference_operative_temperatures_c"])
        case_low_kh = temperature_exceedance_kh(case_temperatures_c, occupancy_flags, low_threshold_c, "below", time_step_h)
        reference_low_kh = temperature_exceedance_kh(reference_temperatures_c, occupancy_flags, low_threshold_c, "below", time_step_h)
        case_high_kh = temperature_exceedance_kh(case_temperatures_c, occupancy_flags, high_threshold_c, "above", time_step_h)
        reference_high_kh = temperature_exceedance_kh(reference_temperatures_c, occupancy_flags, high_threshold_c, "above", time_step_h)
        results["temperature_exceedance"] = {
            "case_low_kh": case_low_kh,
            "reference_low_kh": reference_low_kh,
            "low_difference": temperature_exceedance_difference(case_low_kh, reference_low_kh) if reference_low_kh > 0 else "relative_difference_undefined_reference_zero",
            "case_high_kh": case_high_kh,
            "reference_high_kh": reference_high_kh,
            "high_difference": temperature_exceedance_difference(case_high_kh, reference_high_kh) if reference_high_kh > 0 else "relative_difference_undefined_reference_zero",
        }
    weighted = performance_inputs.get("weighted_properties", {})
    if weighted:
        weighted_results: dict[str, float] = {}
        if "u_value" in weighted:
            data = weighted["u_value"]
            weighted_results["mean_u_value_w_m2k"] = weighted_mean_thermal_transmittance(
                u_values_w_m2k=list(data["u_values_w_m2k"]),
                temperature_difference_weights_k=list(data["temperature_difference_weights_k"]),
            )
        if "g_value" in weighted:
            data = weighted["g_value"]
            weighted_results["mean_g_value_dimensionless"] = weighted_mean_solar_transmittance(
                g_values_dimensionless=list(data["g_values_dimensionless"]),
                incident_irradiance_w_m2=list(data["incident_irradiance_w_m2"]),
            )
        if "tau_v" in weighted:
            data = weighted["tau_v"]
            weighted_results["mean_tau_v_dimensionless"] = weighted_mean_daylight_transmittance(
                tau_v_values_dimensionless=list(data["tau_v_values_dimensionless"]),
                incident_illuminance_lx=list(data["incident_illuminance_lx"]),
            )
        results["weighted_properties"] = weighted_results
    return results


def _run_input_metadata_demo(input_metadata: dict) -> dict:
    results: dict[str, object] = {}
    if not input_metadata:
        return results
    if input_metadata.get("table_number"):
        results["input_metadata_rows"] = list_input_data_metadata(str(input_metadata["table_number"]))
    if input_metadata.get("variable_id"):
        variable_id = str(input_metadata["variable_id"])
        results["input_metadata_variable"] = get_input_data_metadata(variable_id)
        if "value" in input_metadata:
            results["input_metadata_value_check"] = validate_input_value_against_metadata(
                variable_id,
                input_metadata["value"],
            )
    if input_metadata.get("ventilation_mode_identifier"):
        results["ventilation_mode"] = get_ventilation_mode(str(input_metadata["ventilation_mode_identifier"]))
    if input_metadata.get("ventilation_type_identifier"):
        results["ventilation_type"] = get_ventilation_type(str(input_metadata["ventilation_type_identifier"]))
    if bool(input_metadata.get("include_method_selection_template", False)):
        results["method_selection_template"] = list_method_selection_template()
    return results




def _run_mode_derivation_demo(mode_derivation_inputs: dict) -> dict:
    results: dict[str, object] = {}
    if not mode_derivation_inputs:
        return results
    if mode_derivation_inputs.get("day_mode_from_solar_height"):
        block = mode_derivation_inputs["day_mode_from_solar_height"]
        results["day_mode_from_solar_height"] = day_mode_from_solar_height(
            solar_height_deg=float(block["solar_height_deg"]),
        )
    if mode_derivation_inputs.get("day_mode_from_sunrise_sunset"):
        block = mode_derivation_inputs["day_mode_from_sunrise_sunset"]
        results["day_mode_from_sunrise_sunset"] = day_mode_from_sunrise_sunset(
            hour_of_day_h=float(block["hour_of_day_h"]),
            sunrise_hour_h=float(block["sunrise_hour_h"]),
            sunset_hour_h=float(block["sunset_hour_h"]),
        )
    if mode_derivation_inputs.get("day_mode_from_fixed_hours"):
        block = mode_derivation_inputs["day_mode_from_fixed_hours"]
        results["day_mode_from_fixed_hours"] = day_mode_from_fixed_hours(
            hour_of_day_h=float(block["hour_of_day_h"]),
            daytime_start_hour_h=float(block["daytime_start_hour_h"]),
            daytime_end_hour_h=float(block["daytime_end_hour_h"]),
        )
    if mode_derivation_inputs.get("day_mode_from_irradiance_threshold"):
        block = mode_derivation_inputs["day_mode_from_irradiance_threshold"]
        results["day_mode_from_irradiance_threshold"] = day_mode_from_irradiance_threshold(
            external_irradiance_w_m2=float(block["external_irradiance_w_m2"]),
            daylight_indicator_threshold_w_m2=float(block.get("daylight_indicator_threshold_w_m2", 1.0)),
        )
    if mode_derivation_inputs.get("rad_mode_from_annex_c_illuminance"):
        block = mode_derivation_inputs["rad_mode_from_annex_c_illuminance"]
        results["rad_mode_from_annex_c_illuminance"] = rad_mode_from_annex_c_illuminance(
            scenario_id=str(block["scenario_id"]),
            hc_mode=str(block["hc_mode"]),
            tint_mode=str(block["tint_mode"]),
            external_illuminance_lx=float(block["external_illuminance_lx"]),
            previous_rad_mode=block.get("previous_rad_mode"),
        )
    if mode_derivation_inputs.get("rad_mode_from_annex_c_irradiance"):
        block = mode_derivation_inputs["rad_mode_from_annex_c_irradiance"]
        results["rad_mode_from_annex_c_irradiance"] = rad_mode_from_annex_c_irradiance(
            scenario_id=str(block["scenario_id"]),
            hc_mode=str(block["hc_mode"]),
            tint_mode=str(block["tint_mode"]),
            solar_irradiance_w_m2=float(block["solar_irradiance_w_m2"]),
            global_luminous_efficacy_lm_w=float(block.get("global_luminous_efficacy_lm_w", 115.0)),
            previous_rad_mode=block.get("previous_rad_mode"),
        )
    if mode_derivation_inputs.get("glare_mode_from_external_illuminance"):
        block = mode_derivation_inputs["glare_mode_from_external_illuminance"]
        results["glare_mode_from_external_illuminance"] = glare_mode_from_external_illuminance(
            external_illuminance_lx=float(block["external_illuminance_lx"]),
            glare_probability_limit=float(block.get("glare_probability_limit", 0.45)),
        )
    if mode_derivation_inputs.get("daylight_mode_from_internal_desk_illuminance"):
        block = mode_derivation_inputs["daylight_mode_from_internal_desk_illuminance"]
        results["daylight_mode_from_internal_desk_illuminance"] = daylight_mode_from_internal_desk_illuminance(
            external_illuminance_lx=float(block["external_illuminance_lx"]),
            daylight_transmittance_tau_v=float(block["daylight_transmittance_tau_v"]),
            height_above_1m_m=float(block["height_above_1m_m"]),
            a_dayl_1_m=float(block["a_dayl_1_m"]),
            b_dayl_lx=float(block["b_dayl_lx"]),
            low_daylight_limit_lx=float(block.get("low_daylight_limit_lx", 300.0)),
        )
    return results

def _run_state_dimension_table18_demo(state_dimension_inputs: dict) -> dict:
    results: dict[str, object] = {}
    if not state_dimension_inputs:
        return results
    if bool(state_dimension_inputs.get("list_table18_dimensions", False)):
        results["table18_state_dimensions"] = list_shading_state_dimensions()
    if state_dimension_inputs.get("dimension_id"):
        results["table18_dimension"] = get_shading_state_dimension(str(state_dimension_inputs["dimension_id"]))
    if state_dimension_inputs.get("state_registry"):
        results["state_registry_validation"] = validate_shading_state_registry(list(state_dimension_inputs["state_registry"]))
    if state_dimension_inputs.get("build_unique_state_id"):
        block = state_dimension_inputs["build_unique_state_id"]
        results["unique_state_id"] = build_unique_state_id_from_dimensions(
            primary_state_id=str(block["primary_state_id"]),
            secondary_option_1_state_id=block.get("secondary_option_1_state_id"),
            secondary_option_2_state_id=block.get("secondary_option_2_state_id"),
        )
    if state_dimension_inputs.get("annex_c_extension_lookup"):
        block = state_dimension_inputs["annex_c_extension_lookup"]
        results["annex_c_state_extension_mapping"] = get_annex_c_state_extension_mapping(
            element_family=str(block["element_family"]),
            state_extension_number=int(block["state_extension_number"]),
        )
    if state_dimension_inputs.get("annex_c_state_position_dimension_demo"):
        block = state_dimension_inputs["annex_c_state_position_dimension_demo"]
        row = get_annex_c_state_position(
            table_number=str(block["table_number"]),
            control_mode=str(block["control_mode"]),
            state_number=int(block["state_number"]),
        )
        results["annex_c_state_position_with_table18_dimension"] = describe_annex_c_state_position_dimensions(
            row,
            element_family=str(block["element_family"]),
        )
    return results


def _run_time_aggregation_and_model_classification_demo(v0_13_inputs: dict) -> dict:
    results: dict[str, object] = {}
    if not v0_13_inputs:
        return results
    aggregation = v0_13_inputs.get("time_aggregation", {})
    if aggregation:
        timestamps_iso = list(aggregation["timestamps_iso"])
        values = [float(value) for value in aggregation["values"]]
        validate_hourly_time_step(float(aggregation.get("time_step_h", 1.0)))
        results["hourly_timestamp_sequence_valid"] = validate_hourly_timestamp_sequence(timestamps_iso)
        results["aggregated_hourly_outputs"] = aggregate_hourly_outputs(
            timestamps_iso=timestamps_iso,
            values=values,
            aggregation_period=str(aggregation.get("aggregation_period", "monthly")),
            aggregation_method=str(aggregation.get("aggregation_method", "mean")),
            require_complete_hourly_sequence=bool(aggregation.get("require_complete_hourly_sequence", True)),
            allow_negative_values=bool(aggregation.get("allow_negative_values", True)),
        )
        results["hour_count_by_period"] = count_hours_by_period(
            timestamps_iso=timestamps_iso,
            aggregation_period=str(aggregation.get("aggregation_period", "monthly")),
            require_complete_hourly_sequence=bool(aggregation.get("require_complete_hourly_sequence", True)),
        )
    classification = v0_13_inputs.get("model_classification", {})
    if classification:
        results["adaptive_element_model_classification"] = classify_adaptive_element_model(
            thermal_solar_daylight_properties_precalculated_by_state=bool(classification["thermal_solar_daylight_properties_precalculated_by_state"]),
            properties_independent_of_environmental_conditions=bool(classification["properties_independent_of_environmental_conditions"]),
            thermal_mass_negligible=bool(classification["thermal_mass_negligible"]),
            secondary_solar_transmission_approximated_as_direct=bool(classification["secondary_solar_transmission_approximated_as_direct"]),
            number_of_model_nodes=int(classification["number_of_model_nodes"]),
            properties_depend_on_environmental_conditions=bool(classification.get("properties_depend_on_environmental_conditions", False)),
            has_more_than_two_layers_not_reducible_to_two_nodes=bool(classification.get("has_more_than_two_layers_not_reducible_to_two_nodes", False)),
            additional_layer_temperature_required=bool(classification.get("additional_layer_temperature_required", False)),
            properties_depend_on_additional_layer_temperature=bool(classification.get("properties_depend_on_additional_layer_temperature", False)),
            contains_significant_thermal_mass_layer=bool(classification.get("contains_significant_thermal_mass_layer", False)),
        )
    return results


def _run_detailed_model_convergence_check_demo(convergence_inputs: dict) -> dict:
    results: dict[str, object] = {}
    if not convergence_inputs:
        return results
    results["detailed_model_convergence_check"] = check_property_convergence(
        previous_property_values_by_id_same_unit=convergence_inputs["previous_property_values_by_id_same_unit"],
        current_property_values_by_id_same_unit=convergence_inputs["current_property_values_by_id_same_unit"],
        convergence_tolerance_same_unit=float(convergence_inputs.get("convergence_tolerance_same_unit", 0.03)),
    )
    return results

def run_case(input_path: str | Path) -> dict:
    root = Path(__file__).resolve().parent
    data = load_json_file(input_path)
    errors = validate_minimal_case(data)
    outputs = root / "outputs"
    reports = root / "reports"
    outputs.mkdir(exist_ok=True)
    reports.mkdir(exist_ok=True)
    mode = data.get("calculation_mode")
    if errors:
        result = {
            "case_id": data.get("case_id"),
            "package_version": PACKAGE_VERSION,
            "calculation_status": "schema_failed",
            "schema_valid": False,
            "schema_errors": errors,
            "outputs": {},
        }
    else:
        case_outputs: dict[str, object] = {}
        if mode in {"core_equation_demo", "core_equation_and_control_table_demo", "core_equation_control_and_annex_c_demo", "reference_control_state_demo"}:
            case_outputs.update(_run_core_equation_demo(data.get("core_equations", {})))
        if mode in {"control_table_demo", "core_equation_and_control_table_demo", "core_equation_control_and_annex_c_demo", "reference_control_state_demo"}:
            case_outputs.update(_run_control_table_demo(data.get("control_lookup", {})))
        if mode in {"annex_c_lookup_demo", "core_equation_control_and_annex_c_demo", "reference_control_state_demo"}:
            case_outputs.update(_run_annex_c_demo(data.get("annex_c_lookup", {})))
        if mode in {"reference_control_state_demo", "time_history_control_demo"}:
            case_outputs.update(_run_reference_control_state_demo(data.get("reference_control_state", {})))
        if mode == "time_history_control_demo":
            case_outputs.update(_run_time_history_control_demo(data.get("time_history_control", {})))
        if mode == "ventilated_cavity_table34_demo":
            case_outputs.update(_run_ventilated_cavity_table34_demo(data.get("ventilated_cavity_control", {})))
        if mode == "performance_indicator_demo":
            case_outputs.update(_run_performance_indicator_demo(data.get("performance_indicators", {})))
        if mode == "input_tables_7_to_17_demo":
            case_outputs.update(_run_input_metadata_demo(data.get("input_metadata_lookup", {})))
        if mode == "state_dimension_table18_demo":
            case_outputs.update(_run_state_dimension_table18_demo(data.get("state_dimension_table18", {})))
        if mode == "day_rad_glare_daylight_mode_derivation_demo":
            case_outputs.update(_run_mode_derivation_demo(data.get("mode_derivation", {})))
        if mode == "time_aggregation_and_model_classification_demo":
            case_outputs.update(_run_time_aggregation_and_model_classification_demo(data))
        if mode == "ventilated_cavity_state_setup_demo":
            case_outputs.update(_run_ventilated_cavity_state_setup_demo(data.get("ventilated_cavity_state_setup", {})))
        if mode == "detailed_model_convergence_check_demo":
            case_outputs.update(_run_detailed_model_convergence_check_demo(data.get("detailed_model_convergence_check", {})))
        status_by_mode = {
            "audit_inventory_only": "audit_inventory_only",
            "core_equation_demo": "completed_core_equations_only",
            "core_equation_and_control_table_demo": "completed_core_equations_and_control_table_lookups",
            "control_table_demo": "completed_control_table_lookups_only",
            "annex_c_lookup_demo": "completed_annex_c_lookups_only",
            "core_equation_control_and_annex_c_demo": "completed_core_equations_control_tables_and_annex_c_lookups",
            "reference_control_state_demo": "completed_reference_control_state_and_hc_occ_mode_derivation_demo",
            "time_history_control_demo": "completed_time_history_control_engine_demo",
            "ventilated_cavity_table34_demo": "completed_ventilated_cavity_table34_rules_demo",
            "performance_indicator_demo": "completed_performance_indicators_postprocessing_demo",
            "input_tables_7_to_17_demo": "completed_input_tables_7_to_17_metadata_demo",
            "state_dimension_table18_demo": "completed_state_dimension_table18_demo",
            "day_rad_glare_daylight_mode_derivation_demo": "completed_day_rad_glare_daylight_mode_derivation_demo",
            "time_aggregation_and_model_classification_demo": "completed_time_aggregation_and_model_classification_demo",
            "ventilated_cavity_state_setup_demo": "completed_ventilated_cavity_state_setup_demo",
            "detailed_model_convergence_check_demo": "completed_detailed_model_convergence_check_demo",
        }
        result = {
            "case_id": data.get("case_id"),
            "package_version": PACKAGE_VERSION,
            "calculation_status": status_by_mode.get(str(mode), "unsupported_mode"),
            "schema_valid": True,
            "schema_errors": [],
            "outputs": case_outputs,
            "message": "Selected audited ISO 52016-3 equations, table data, control-mode derivations, Annex C reference scenarios, time-history control logic, Table 34 ventilated-cavity rules, Clause 6.10 performance indicators, input metadata/schema support, time aggregation, model classification, ventilated-cavity state setup, and Clause 6.5.2 convergence checking are available. This is not a full ISO 52016-1 hourly zone calculation.",
        }
    output_path = outputs / f"{data.get('case_id','case')}_result.json"
    report_path = reports / f"{data.get('case_id','case')}_report.md"
    output_path.write_text(json.dumps(result, indent=2), encoding="utf-8")
    report_md = [
        f"# Run report - {data.get('case_id','case')}",
        "",
        f"Package version: {result['package_version']}",
        f"Schema valid: {result['schema_valid']}",
        f"Calculation status: {result['calculation_status']}",
        "",
        "## Outputs",
        "",
    ]
    if result["outputs"]:
        for key, value in result["outputs"].items():
            report_md.append(f"- {key}: {value}")
    else:
        report_md.append("- none")
    report_path.write_text("\n".join(report_md) + "\n", encoding="utf-8")
    if errors:
        raise SystemExit("Input schema validation failed: " + "; ".join(errors))
    return result


def main() -> None:
    parser = argparse.ArgumentParser(description="Run an ISO 52016-3 package case.")
    parser.add_argument("input_json", help="Path to a JSON input case.")
    args = parser.parse_args()
    result = run_case(args.input_json)
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
