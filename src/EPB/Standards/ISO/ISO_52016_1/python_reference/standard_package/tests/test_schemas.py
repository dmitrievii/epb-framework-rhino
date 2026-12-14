from __future__ import annotations

import json
from pathlib import Path


def test_minimal_example_validates_against_required_schema_fields():
    root = Path(__file__).resolve().parents[1]
    schema = json.loads((root / "schemas" / "minimal_case.schema.json").read_text(encoding="utf-8"))
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    for field in schema["required"]:
        assert field in example
    assert example["standard"] == schema["properties"]["standard"]["const"]
    assert example["calculation_method"] in schema["properties"]["calculation_method"]["enum"]
    assert example["audit_mode"] in schema["properties"]["audit_mode"]["enum"]

    assessed_object_required = schema["properties"]["assessed_object"]["required"]
    for field in assessed_object_required:
        assert field in example["assessed_object"]
        assert isinstance(example["assessed_object"][field], str)
        assert example["assessed_object"][field]

    spaces = example["elementary_spaces"]
    assert isinstance(spaces, list) and spaces
    for space in spaces:
        assert space["useful_floor_area_m2"] >= 0
        assert space["air_volume_m3"] >= 0

    zones = example["thermal_zones"]
    assert isinstance(zones, list) and zones
    known_space_ids = {space["space_id"] for space in spaces}
    for zone in zones:
        assert zone["useful_floor_area_m2"] >= 0
        assert zone["air_volume_m3"] >= 0
        assert set(zone["space_ids"]).issubset(known_space_ids)


def test_minimal_example_adjacent_unconditioned_zone_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    adjacent = example.get("adjacent_unconditioned_zones")
    assert isinstance(adjacent, list) and adjacent
    known_zone_ids = {zone["zone_id"] for zone in example["thermal_zones"]}
    for item in adjacent:
        assert item["unconditioned_zone_id"]
        assert set(item["calculation_temperatures_adjacent_conditioned_zones_c"]) == set(item["heat_transfer_conditioned_to_unconditioned_w_k"])
        assert set(item["calculation_temperatures_adjacent_conditioned_zones_c"]).issubset(known_zone_ids)
        assert "heat_transfer_unconditioned_to_external_w_k" in item or "transmission_heat_transfer_unconditioned_to_external_w_k" in item



def test_minimal_example_thermal_coupling_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    thermal_coupling = example.get("thermal_coupling")
    assert isinstance(thermal_coupling, dict)
    assert thermal_coupling["selection"] in {"thermally_uncoupled", "thermally_coupled", "both_methods_allowed"}
    assert isinstance(thermal_coupling.get("use_table_b7_default"), bool)
    assert isinstance(thermal_coupling.get("coupling_properties", []), list)


def test_minimal_example_annex_d_monthly_thermal_coupling_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    annex_d = example.get("annex_d_monthly_thermal_coupling")
    assert isinstance(annex_d, dict)
    known_zone_ids = {zone["zone_id"] for zone in example["thermal_zones"]}
    assert annex_d["source_zone_id"] in known_zone_ids
    assert annex_d["adjacent_zone_id"] in known_zone_ids
    assert annex_d["source_zone_id"] != annex_d["adjacent_zone_id"]
    assert annex_d["transmission_heat_transfer_w_k"] >= 0
    assert annex_d["net_air_flow_z_to_y_m3_s"] >= 0
    assert annex_d["net_air_flow_y_to_z_m3_s"] >= 0
    assert annex_d["air_density_kg_m3"] > 0
    assert annex_d["specific_heat_air_j_kgk"] > 0
    assert annex_d["duration_h"] > 0
    assert annex_d["acceptable_temperature_difference_c"] > 0
    assert set(annex_d["previous_actual_mean_temperatures_c"]) == set(annex_d["updated_actual_mean_temperatures_c"])


def test_minimal_example_monthly_core_energy_need_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    monthly_core = example.get("monthly_core_energy_need")
    assert isinstance(monthly_core, dict)
    known_zone_ids = {zone["zone_id"] for zone in example["thermal_zones"]}
    assert monthly_core["zone_id"] in known_zone_ids
    for key in ["q_h_tr_kwh", "q_h_ve_kwh", "q_h_int_kwh", "q_h_sol_kwh", "q_c_tr_kwh", "q_c_ve_kwh", "q_c_int_kwh", "q_c_sol_kwh"]:
        assert monthly_core[key] >= 0
    assert -1 <= monthly_core["eta_h_gn"] <= 1
    assert -1 <= monthly_core["eta_c_ht"] <= 1
    assert 0 <= monthly_core["a_c_red"] <= 1
    assert len(monthly_core["monthly_heating_needs_kwh"]) == 12
    assert len(monthly_core["monthly_cooling_needs_kwh"]) == 12


def test_minimal_example_monthly_transmission_heat_transfer_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    monthly_transmission = example.get("monthly_transmission_heat_transfer")
    assert isinstance(monthly_transmission, dict)
    known_zone_ids = {zone["zone_id"] for zone in example["thermal_zones"]}
    assert monthly_transmission["zone_id"] in known_zone_ids
    assert monthly_transmission["ground_heat_transfer_coefficient_w_k"] >= 0
    assert monthly_transmission["duration_h"] > 0
    assert "elements" in monthly_transmission or ("element_heat_transfer_coefficients_heating_w_k" in monthly_transmission and "element_heat_transfer_coefficients_cooling_w_k" in monthly_transmission)
    for element in monthly_transmission.get("elements", []):
        assert element["connection_type"] in {"outdoor", "external_unconditioned", "internal_unconditioned"}
        assert element["area_m2"] >= 0
        if element["connection_type"] in {"external_unconditioned", "internal_unconditioned"}:
            assert 0 <= element["adjustment_factor_unconditioned_zone"] <= 1
    for bridge in monthly_transmission.get("thermal_bridges", []):
        assert bridge["length_m"] >= 0
        assert bridge["linear_thermal_transmittance_w_mk"] >= 0



def test_minimal_example_monthly_solar_heat_gains_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    monthly_solar = example.get("monthly_solar_heat_gains")
    assert isinstance(monthly_solar, dict)
    known_zone_ids = {zone["zone_id"] for zone in example["thermal_zones"]}
    assert monthly_solar["zone_id"] in known_zone_ids
    for element in monthly_solar.get("window_elements", []):
        assert 0 <= element["effective_total_solar_energy_transmittance"] <= 1
        assert element["window_area_m2"] >= 0
        assert 0 <= element["frame_area_fraction"] <= 1
        assert 0 <= element["external_obstacle_shading_reduction_factor"] <= 1
        assert element["solar_irradiation_kwh_m2"] >= 0
    for element in monthly_solar.get("opaque_elements", []):
        assert 0 <= element["solar_absorption_coefficient"] <= 1
        assert element["external_surface_heat_resistance_m2k_w"] >= 0
        assert element["thermal_transmittance_w_m2k"] >= 0
        assert element["projected_area_m2"] >= 0
        assert 0 <= element["external_obstacle_shading_reduction_factor"] <= 1
        assert element["solar_irradiation_kwh_m2"] >= 0



def test_minimal_example_monthly_internal_effective_heat_capacity_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    heat_capacity = example.get("monthly_internal_effective_heat_capacity")
    assert isinstance(heat_capacity, dict)
    known_zone_ids = {zone["zone_id"] for zone in example["thermal_zones"]}
    assert heat_capacity["zone_id"] in known_zone_ids
    assert heat_capacity["method"] in {"simple", "detailed"}
    if heat_capacity["method"] == "simple":
        assert heat_capacity["construction_class"] in {"very_light", "light", "medium", "heavy", "very_heavy"}
        assert heat_capacity["useful_floor_area_m2"] >= 0
    for element in heat_capacity.get("elements", []):
        assert element["internal_areal_heat_capacity_j_m2k"] >= 0
        assert element["area_m2"] >= 0



def test_minimal_example_monthly_calculation_temperature_and_intermittency_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    intermittency = example.get("monthly_calculation_temperature_and_intermittency")
    assert isinstance(intermittency, dict)
    known_zone_ids = {zone["zone_id"] for zone in example["thermal_zones"]}
    assert intermittency["zone_id"] in known_zone_ids
    assert intermittency["duration_h"] > 0
    assert intermittency["tau_h_h"] > 0
    assert intermittency["h_h_tr_w_k"] >= 0
    assert intermittency["h_h_ve_w_k"] >= 0
    for period in intermittency.get("heating_reduction_periods", []):
        assert period["period"] in {"day", "night", "weekend"}
        assert period["duration_reduced_h"] > 0
        assert period["repetitions_per_week"] >= 0
    assert 0 <= intermittency["fraction_heating_unoccupied"] <= 1
    assert 0 <= intermittency["fraction_cooling_unoccupied"] <= 1


def test_minimal_example_monthly_overheating_indicator_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    overheating = example.get("monthly_overheating_indicator")
    assert isinstance(overheating, dict)
    known_zone_ids = {zone["zone_id"] for zone in example["thermal_zones"]}
    assert overheating["zone_id"] in known_zone_ids
    assert overheating["boundary_condition_method"] in {"method_a", "method_b"}
    assert overheating["ventilation_heat_transfer_coefficient_overheating_w_k"] >= 0
    assert overheating["total_heat_gains_overheating_kwh"] >= 0
    assert overheating["total_heat_transfer_overheating_kwh"] >= 0
    assert ("cooling_transmission_heat_transfer_coefficient_w_k" in overheating) or ("transmission_heat_transfer_coefficient_overheating_w_k" in overheating)
    assert len(overheating["monthly_accumulated_overtemperatures_kh"]) == 12



def test_minimal_example_monthly_season_length_and_humidification_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    season_humidity = example.get("monthly_season_length_and_humidification")
    assert isinstance(season_humidity, dict)
    known_zone_ids = {zone["zone_id"] for zone in example["thermal_zones"]}
    assert season_humidity["zone_id"] in known_zone_ids
    assert len(season_humidity["monthly_heating_needs_kwh"]) == 12
    assert len(season_humidity["monthly_cooling_needs_kwh"]) == 12
    assert all(value >= 0 for value in season_humidity["monthly_heating_needs_kwh"])
    assert all(value >= 0 for value in season_humidity["monthly_cooling_needs_kwh"])
    humidification = season_humidity["humidification"]
    assert humidification["monthly_fraction_source"] in {"table_b39_from_heating_needs", "explicit"}
    assert humidification["latent_heat_vaporization_j_kg"] >= 0
    assert humidification["air_density_kg_m3"] >= 0
    assert humidification["mechanical_supply_airflow_m3_s"] >= 0
    dehumidification = season_humidity["dehumidification"]
    assert dehumidification["fraction_sensible_cooling_need_for_dehumidification"] >= 0



def test_minimal_example_monthly_integrated_precheck_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    integrated = example.get("monthly_integrated_precheck")
    assert isinstance(integrated, dict)
    known_zone_ids = {zone["zone_id"] for zone in example["thermal_zones"]}
    assert integrated["zone_id"] in known_zone_ids
    control = integrated["control_parameters"]
    for key in ["a_h_0", "a_c_0", "heating_ground_heat_transfer_adjusted_w_k", "cooling_ground_heat_transfer_adjusted_w_k"]:
        assert control[key] >= 0
    assert control["tau_h_0_h"] > 0
    assert control["tau_c_0_h"] > 0
    assert 0 <= control.get("intermittent_cooling_reduction_factor", 1.0) <= 1


def test_minimal_example_monthly_annual_precheck_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    annual = example.get("monthly_annual_precheck")
    assert isinstance(annual, dict)
    known_zone_ids = {zone["zone_id"] for zone in example["thermal_zones"]}
    assert annual["zone_id"] in known_zone_ids
    months = annual.get("months")
    assert isinstance(months, list) and len(months) == 12
    assert {month["month_index"] for month in months} == set(range(1, 13))
    for month in months:
        assert month["zone_id"] == annual["zone_id"]
        assert isinstance(month["control_parameters"], dict)
        assert isinstance(month["monthly_transmission_heat_transfer"], dict)
        assert isinstance(month["monthly_ventilation_heat_transfer"], dict)
        assert isinstance(month["monthly_internal_heat_gains"], dict)
        assert isinstance(month["monthly_solar_heat_gains"], dict)
        assert isinstance(month["monthly_internal_effective_heat_capacity"], dict)


def test_minimal_example_v020_raw_zone_input_builder_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    raw = example.get("monthly_raw_zone_input_builder")
    assert isinstance(raw, dict)
    assert raw["zone_id"] in {zone["zone_id"] for zone in example["thermal_zones"]}
    assert 1 <= raw["month_index"] <= 12
    assert raw["useful_floor_area_m2"] >= 0
    assert raw["duration_h"] > 0
    assert "monthly_transmission_raw" in raw
    assert "monthly_ventilation_raw" in raw
    assert "monthly_internal_gains_raw" in raw
    assert "monthly_solar_gains_raw" in raw
    assert "monthly_heat_capacity_raw" in raw
    assert "control_parameters" in raw
    annual_raw = example.get("annual_raw_zone_input_builder")
    assert isinstance(annual_raw, dict)
    assert len(annual_raw["months"]) == 12
    assert {month["month_index"] for month in annual_raw["months"]} == set(range(1, 13))


def test_minimal_example_annex_e_windows_special_elements_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    annex_e = example.get("annex_e_windows_special_elements_start")
    assert isinstance(annex_e, dict)
    assert annex_e["window_area_method_a"]["glazed_area_m2"] >= 0
    assert annex_e["window_area_method_a"]["window_area_m2"] > 0
    assert annex_e["window_area_method_b"]["window_area_m2"] >= 0
    assert isinstance(annex_e["window_area_method_b"].get("use_table_b42_default_frame_fraction"), bool)
    assert 0 <= annex_e["g_value_non_scattering"]["normal_incidence_g_value"] <= 1
    assert 0 <= annex_e["g_value_scattering_or_blinds"]["altitude_g_value"] <= 1
    assert 0 <= annex_e["g_value_scattering_or_blinds"]["diffuse_g_value"] <= 1
    assert 0 <= annex_e["solar_reduction_factor_external_partition"]["effective_g_value"] <= 1
    assert 0 <= annex_e["solar_reduction_factor_external_partition"]["frame_area_fraction"] <= 1
    assert annex_e["hourly_unconditioned_zone_solar_gain"]["opaque_surfaces"]
    assert annex_e["monthly_unconditioned_zone_solar_gain"]["opaque_surfaces"]
    assert annex_e["gain_overestimation_single"]["duration_h"] > 0
    assert annex_e["gain_overestimation_multiple"]["duration_h"] > 0


def test_minimal_example_annex_f_solar_shading_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    annex_f = example.get("annex_f_solar_shading_reduction_factors_start")
    assert isinstance(annex_f, dict)
    hourly = annex_f["hourly_method1_factor"]
    assert 0 <= hourly["direct_shading_reduction_factor"] <= 1
    assert hourly["direct_solar_irradiance_w_m2"] >= 0
    assert hourly["diffuse_solar_irradiance_w_m2"] >= 0
    monthly = annex_f["monthly_method1_factor"]
    assert 0 <= monthly["direct_shading_reduction_factor"] <= 1
    assert 0 <= monthly["direct_solar_fraction"] <= 1
    aggregate = annex_f["aggregate_direct_factor"]
    assert aggregate["shaded_surface_height_m"] > 0
    assert aggregate["shaded_surface_width_m"] > 0


def test_minimal_example_hourly_method_scaffold_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    hourly = example.get("hourly_method_scaffold_clause_6_5")
    assert isinstance(hourly, dict)
    assert hourly["number_opaque_elements"] >= 0
    assert hourly["number_windows_and_doors"] >= 0
    assert hourly["time_interval_h"] > 0
    for key in [
        "sensible_hourly_loads_w",
        "latent_hourly_loads_w",
        "hourly_heating_loads_w",
        "hourly_cooling_loads_w",
        "hourly_humidification_moisture_loads_kg_s",
        "hourly_dehumidification_moisture_loads_kg_s",
        "hourly_latent_humidification_loads_w",
        "hourly_latent_dehumidification_loads_w",
    ]:
        assert isinstance(hourly[key], list) and hourly[key]
        assert all(value >= 0 for value in hourly[key])
    assert len(hourly["monthly_sensible_needs_kwh"]) == 12
    assert len(hourly["monthly_latent_needs_kwh"]) == 12
    assert hourly["air_density_kg_m3"] > 0
    assert hourly["mechanical_air_volume_flow_m3_s"] > 0
    assert hourly["heating_setpoint_c"] <= hourly["cooling_setpoint_c"]


def test_minimal_example_hourly_load_control_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    load_control = example.get("hourly_load_control_clause_6_5_5_start")
    assert isinstance(load_control, dict)
    assert load_control["heating_setpoint_c"] <= load_control["cooling_setpoint_c"]
    assert load_control["useful_floor_area_m2"] >= 0
    assert load_control["available_heating_power_w"] >= 0
    assert load_control["available_cooling_power_w"] <= 0
    assert len(load_control["surface_temperatures_c"]) == len(load_control["element_areas_m2"])
    assert sum(load_control["element_areas_m2"]) > 0


def test_minimal_example_hourly_node_properties_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    node_props = example.get("hourly_node_properties_clause_6_5_7")
    assert isinstance(node_props, dict)
    opaque = node_props["opaque_element"]
    assert opaque["thermal_resistance_m2k_w"] > 0
    assert opaque["areal_heat_capacity_j_m2k"] >= 0
    assert opaque["mass_distribution_class"] in {"I", "E", "IE", "D", "M"}
    ground = node_props["ground_element"]
    assert ground["effective_thermal_resistance_m2k_w"] > 0
    assert ground["ground_layer_thermal_resistance_m2k_w"] > 0
    assert ground["virtual_ground_layer_thermal_resistance_m2k_w"] > 0
    assert ground["ground_areal_heat_capacity_j_m2k"] >= 0
    assert ground["mass_distribution_class"] in {"I", "E", "IE", "D", "M"}
    transparent = node_props["transparent_element"]
    assert transparent["thermal_resistance_m2k_w"] > 0


def test_minimal_example_hourly_key_monthly_data_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    block = example.get("hourly_key_monthly_data_from_hourly_output_clause_6_5_15")
    assert isinstance(block, dict)
    monthly = block["monthly_utilization"]
    assert monthly["q_h_gn_kwh"] != 0
    assert monthly["q_c_ht_kwh"] != 0
    for name in ["heating_undersizing", "cooling_undersizing"]:
        sub = block[name]
        assert len(sub["unlimited_loads_w"]) == len(sub["limited_loads_w"])
        assert sub["threshold_w"] >= 0
        assert sub["time_interval_h"] > 0
    assert len(block["underheating"]["heating_setpoints_c"]) == len(block["underheating"]["operative_temperatures_c"])
    assert len(block["overheating"]["operative_temperatures_c"]) == len(block["overheating"]["cooling_setpoints_c"])


def test_minimal_example_quality_control_report_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    quality_control = example.get("quality_control_calculation_report_clause_7_1")
    assert isinstance(quality_control, dict)
    assert quality_control["report_type"] in {"energy_need_hourly", "energy_need_monthly", "internal_temperature", "design_load"}
    assert isinstance(quality_control["calculation_reference"], dict)
    assert quality_control["calculation_reference"]["method"] in {"hourly", "monthly"}
    if quality_control["report_type"] == "energy_need_hourly":
        assert isinstance(quality_control["monthly_zone_results"], list) and quality_control["monthly_zone_results"]
        assert "whole_building_results" in quality_control
        assert "hourly_output_availability" in quality_control


def test_minimal_example_compliance_check_clause8_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    compliance = example.get("compliance_check_clause_8")
    assert isinstance(compliance, dict)
    assert isinstance(compliance.get("input_source_checks"), list) and compliance["input_source_checks"]
    assert isinstance(compliance.get("calculation_procedure_checks"), list) and compliance["calculation_procedure_checks"]
    allowed_source_types = {"local_input", "epb_standard", "national_regional_datasheet", "annex_a_b_choice", "external_reference", "calculation_output"}
    allowed_statuses = {"checked", "not_checked", "not_applicable", "external_reference_required"}
    for row in compliance["input_source_checks"]:
        assert row["source_type"] in allowed_source_types
        assert row["check_status"] in allowed_statuses
        assert row["input_source_id"]
        assert row["source_reference"]
    for row in compliance["calculation_procedure_checks"]:
        assert row["procedure_id"]
        assert row["standard_reference"]
        assert isinstance(row["applicable"], bool)
        assert isinstance(row["applied_correctly"], bool)
        assert isinstance(row.get("assumptions_checked", False), bool)
    for row in compliance.get("delegated_epb_checks", []):
        assert row["check_status"] in allowed_statuses


def test_minimal_example_hourly_state_vector_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    block = example.get("hourly_solver_state_vector_and_node_indexing_clause_6_5_6_1")
    assert isinstance(block, dict)
    assert block["zone_id"] in {zone["zone_id"] for zone in example["thermal_zones"]}
    assert isinstance(block["element_node_specs"], list) and block["element_node_specs"]
    for spec in block["element_node_specs"]:
        assert isinstance(spec["element_id"], str) and spec["element_id"]
        assert isinstance(spec["node_count"], int) and spec["node_count"] >= 2
        assert spec.get("zone_id", block["zone_id"]) == block["zone_id"]


def test_minimal_example_hourly_element_internal_surface_row_coefficients_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    block = example.get("hourly_solver_element_internal_surface_row_coefficients_clause_6_5_6_3")
    assert isinstance(block, dict)
    assert block["zone_id"] in {zone["zone_id"] for zone in example["thermal_zones"]}
    assert isinstance(block["element_node_specs"], list) and block["element_node_specs"]
    assert isinstance(block["radiative_surfaces"], list) and block["radiative_surfaces"]
    assert block["element_id"] in {spec["element_id"] for spec in block["element_node_specs"]}
    assert sum(surface["area_m2"] for surface in block["radiative_surfaces"]) > 0
    assert block["areal_heat_capacity_j_m2k"] >= 0
    assert block["time_step_s"] > 0
    assert block["conductance_to_previous_node_w_m2k"] >= 0
    assert block["internal_convective_heat_transfer_coefficient_w_m2k"] >= 0
    assert block["internal_radiative_heat_transfer_coefficient_w_m2k"] >= 0
    for key in ["convective_fraction_internal_gains", "convective_fraction_solar_gains", "convective_fraction_heating_cooling_system"]:
        assert 0 <= block[key] <= 1


def test_minimal_example_hourly_complete_element_row_set_schema_fields():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    block = example.get("hourly_solver_complete_element_row_set_clause_6_5_6_3")
    assert isinstance(block, dict)
    assert isinstance(block["element_node_specs"], list) and block["element_node_specs"]
    assert isinstance(block["element_row_inputs"], list) and block["element_row_inputs"]
    assert isinstance(block["radiative_surfaces"], list) and block["radiative_surfaces"]
    element_ids = {item["element_id"] for item in block["element_node_specs"]}
    assert {item["element_id"] for item in block["element_row_inputs"]} == element_ids
    assert {item["element_id"] for item in block["radiative_surfaces"]}.issubset(element_ids)
    for item in block["element_row_inputs"]:
        assert "external_surface" in item
        assert "internal_surface" in item
        assert isinstance(item.get("inside_nodes", []), list)
