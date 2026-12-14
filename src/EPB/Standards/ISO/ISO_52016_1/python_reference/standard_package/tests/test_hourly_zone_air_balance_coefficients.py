from __future__ import annotations

import math
from pathlib import Path

import pytest

from standard_core.hourly_state_vector import build_state_vector_layout_37
from standard_core.hourly_zone_air_balance_coefficients import (
    build_zone_air_balance_matrix_row_spec_38,
    evaluate_zone_air_balance_matrix_row_residual_38,
    get_internal_surface_state_vector_indices_38,
    load_hourly_zone_air_balance_coefficients_metadata,
    summarize_hourly_solver_zone_air_balance_row_coefficients_6_5_6_2,
    write_hourly_zone_air_balance_coefficients_report_files,
)


def _layout():
    return build_state_vector_layout_37(
        [
            {"element_id": "wall", "node_count": 5},
            {"element_id": "window", "node_count": 2},
        ],
        zone_id="ZT1",
    )


def _sample_input():
    return {
        "zone_id": "ZT1",
        "element_node_specs": [
            {"element_id": "wall", "node_count": 5},
            {"element_id": "window", "node_count": 2},
        ],
        "element_couplings": [
            {"element_id": "wall", "area_m2": 10.0, "internal_convective_heat_transfer_coefficient_w_m2k": 2.0},
            {"element_id": "window", "area_m2": 5.0, "internal_convective_heat_transfer_coefficient_w_m2k": 3.0},
        ],
        "ventilation_flows": [
            {"flow_id": "vent", "heat_transfer_coefficient_w_k": 30.0, "supply_temperature_c": 18.0},
        ],
        "internal_thermal_capacity_j_k": 360000.0,
        "time_step_s": 3600.0,
        "thermal_bridge_heat_transfer_coefficient_w_k": 5.0,
        "previous_internal_air_temperature_c": 20.0,
        "external_air_temperature_c": 0.0,
        "internal_heat_gain_w": 100.0,
        "solar_heat_gain_w": 50.0,
        "heating_cooling_load_w": 200.0,
        "convective_fraction_internal_gains": 0.4,
        "convective_fraction_solar_gains": 0.1,
        "convective_fraction_heating_cooling_system": 0.4,
    }


def test_load_hourly_zone_air_balance_coefficients_metadata():
    metadata = load_hourly_zone_air_balance_coefficients_metadata()
    assert metadata["clause"] == "6.5.6.2"
    assert metadata["equation"] == "38"


def test_internal_surface_indices_use_highest_node_number():
    indices = get_internal_surface_state_vector_indices_38(_layout())
    assert indices["wall"]["node_number"] == 5
    assert indices["wall"]["index"] == 6
    assert indices["window"]["node_number"] == 2
    assert indices["window"]["index"] == 3


def test_build_zone_air_balance_matrix_row_spec_maps_coefficients_to_state_vector_indices():
    data = _sample_input()
    row = build_zone_air_balance_matrix_row_spec_38(
        layout=_layout(),
        internal_thermal_capacity_j_k=data["internal_thermal_capacity_j_k"],
        time_step_s=data["time_step_s"],
        element_couplings=data["element_couplings"],
        ventilation_flows=data["ventilation_flows"],
        thermal_bridge_heat_transfer_coefficient_w_k=data["thermal_bridge_heat_transfer_coefficient_w_k"],
        previous_internal_air_temperature_c=data["previous_internal_air_temperature_c"],
        external_air_temperature_c=data["external_air_temperature_c"],
        internal_heat_gain_w=data["internal_heat_gain_w"],
        solar_heat_gain_w=data["solar_heat_gain_w"],
        heating_cooling_load_w=data["heating_cooling_load_w"],
        convective_fraction_internal_gains=data["convective_fraction_internal_gains"],
        convective_fraction_solar_gains=data["convective_fraction_solar_gains"],
        convective_fraction_heating_cooling_system=data["convective_fraction_heating_cooling_system"],
    )
    assert row.equation_reference == "38"
    assert row.row_kind == "zone_air_balance"
    assert row.row_index == 7
    assert row.coefficient_by_index[7] == 170.0
    assert row.coefficient_by_index[6] == -20.0
    assert row.coefficient_by_index[3] == -15.0
    assert row.rhs_value == 2665.0


def test_build_zone_air_balance_matrix_row_spec_zero_boundary_case():
    layout = build_state_vector_layout_37([{"element_id": "wall", "node_count": 2}], zone_id="ZT1")
    row = build_zone_air_balance_matrix_row_spec_38(
        layout=layout,
        internal_thermal_capacity_j_k=0.0,
        time_step_s=3600.0,
        element_couplings=[{"element_id": "wall", "area_m2": 0.0, "internal_convective_heat_transfer_coefficient_w_m2k": 0.0}],
        ventilation_flows=[],
        thermal_bridge_heat_transfer_coefficient_w_k=0.0,
        previous_internal_air_temperature_c=20.0,
        external_air_temperature_c=0.0,
        internal_heat_gain_w=0.0,
        solar_heat_gain_w=0.0,
        heating_cooling_load_w=0.0,
        convective_fraction_internal_gains=0.0,
        convective_fraction_solar_gains=0.0,
        convective_fraction_heating_cooling_system=0.0,
    )
    assert row.coefficient_by_index[2] == 0.0
    assert row.coefficient_by_index[1] == -0.0
    assert row.rhs_value == 0.0


def test_build_zone_air_balance_matrix_row_spec_preserves_cooling_sign():
    layout = build_state_vector_layout_37([{"element_id": "wall", "node_count": 2}], zone_id="ZT1")
    row = build_zone_air_balance_matrix_row_spec_38(
        layout=layout,
        internal_thermal_capacity_j_k=0.0,
        time_step_s=3600.0,
        element_couplings=[{"element_id": "wall", "area_m2": 0.0, "internal_convective_heat_transfer_coefficient_w_m2k": 0.0}],
        ventilation_flows=[],
        thermal_bridge_heat_transfer_coefficient_w_k=0.0,
        previous_internal_air_temperature_c=20.0,
        external_air_temperature_c=0.0,
        internal_heat_gain_w=0.0,
        solar_heat_gain_w=0.0,
        heating_cooling_load_w=-100.0,
        convective_fraction_internal_gains=0.0,
        convective_fraction_solar_gains=0.0,
        convective_fraction_heating_cooling_system=0.4,
    )
    assert row.rhs_value == -40.0


def test_build_zone_air_balance_matrix_row_spec_rejects_unknown_element():
    data = _sample_input()
    data["element_couplings"] = [{"element_id": "unknown", "area_m2": 10.0, "internal_convective_heat_transfer_coefficient_w_m2k": 2.0}]
    with pytest.raises(ValueError, match="missing from state-vector layout"):
        build_zone_air_balance_matrix_row_spec_38(
            layout=_layout(),
            internal_thermal_capacity_j_k=data["internal_thermal_capacity_j_k"],
            time_step_s=data["time_step_s"],
            element_couplings=data["element_couplings"],
            ventilation_flows=data["ventilation_flows"],
            thermal_bridge_heat_transfer_coefficient_w_k=data["thermal_bridge_heat_transfer_coefficient_w_k"],
            previous_internal_air_temperature_c=data["previous_internal_air_temperature_c"],
            external_air_temperature_c=data["external_air_temperature_c"],
            internal_heat_gain_w=data["internal_heat_gain_w"],
            solar_heat_gain_w=data["solar_heat_gain_w"],
            heating_cooling_load_w=data["heating_cooling_load_w"],
            convective_fraction_internal_gains=data["convective_fraction_internal_gains"],
            convective_fraction_solar_gains=data["convective_fraction_solar_gains"],
            convective_fraction_heating_cooling_system=data["convective_fraction_heating_cooling_system"],
        )


def test_build_zone_air_balance_matrix_row_spec_rejects_non_air_row_index():
    data = _sample_input()
    with pytest.raises(ValueError, match="internal air-temperature"):
        build_zone_air_balance_matrix_row_spec_38(
            layout=_layout(),
            internal_thermal_capacity_j_k=data["internal_thermal_capacity_j_k"],
            time_step_s=data["time_step_s"],
            element_couplings=data["element_couplings"],
            ventilation_flows=data["ventilation_flows"],
            thermal_bridge_heat_transfer_coefficient_w_k=data["thermal_bridge_heat_transfer_coefficient_w_k"],
            previous_internal_air_temperature_c=data["previous_internal_air_temperature_c"],
            external_air_temperature_c=data["external_air_temperature_c"],
            internal_heat_gain_w=data["internal_heat_gain_w"],
            solar_heat_gain_w=data["solar_heat_gain_w"],
            heating_cooling_load_w=data["heating_cooling_load_w"],
            convective_fraction_internal_gains=data["convective_fraction_internal_gains"],
            convective_fraction_solar_gains=data["convective_fraction_solar_gains"],
            convective_fraction_heating_cooling_system=data["convective_fraction_heating_cooling_system"],
            row_index=0,
        )


def test_evaluate_zone_air_balance_matrix_row_residual_uses_state_vector_order():
    data = _sample_input()
    row = build_zone_air_balance_matrix_row_spec_38(
        layout=_layout(),
        internal_thermal_capacity_j_k=data["internal_thermal_capacity_j_k"],
        time_step_s=data["time_step_s"],
        element_couplings=data["element_couplings"],
        ventilation_flows=data["ventilation_flows"],
        thermal_bridge_heat_transfer_coefficient_w_k=data["thermal_bridge_heat_transfer_coefficient_w_k"],
        previous_internal_air_temperature_c=data["previous_internal_air_temperature_c"],
        external_air_temperature_c=data["external_air_temperature_c"],
        internal_heat_gain_w=data["internal_heat_gain_w"],
        solar_heat_gain_w=data["solar_heat_gain_w"],
        heating_cooling_load_w=data["heating_cooling_load_w"],
        convective_fraction_internal_gains=data["convective_fraction_internal_gains"],
        convective_fraction_solar_gains=data["convective_fraction_solar_gains"],
        convective_fraction_heating_cooling_system=data["convective_fraction_heating_cooling_system"],
    )
    state_vector = [0.0] * 8
    state_vector[7] = 20.0
    state_vector[6] = 19.0
    state_vector[3] = 18.0
    assert math.isclose(evaluate_zone_air_balance_matrix_row_residual_38(row, state_vector), 85.0)


def test_summary_builds_partial_matrix_with_equation_38_row():
    data = _sample_input()
    data["include_matrix_values"] = True
    result = summarize_hourly_solver_zone_air_balance_row_coefficients_6_5_6_2(data)
    assert result["equation"] == "38"
    assert result["matrix_row_spec"]["row_index"] == 7
    assert result["validation"]["valid"] is True
    assert result["validation"]["complete_square_system_rows_inserted"] is False
    assert result["matrix_a"][7][7] == 170.0
    assert result["vector_b"][7] == 2665.0


def test_summary_residual_optional():
    data = _sample_input()
    data["state_vector_temperatures_c"] = [0.0] * 8
    data["state_vector_temperatures_c"][7] = 20.0
    data["state_vector_temperatures_c"][6] = 19.0
    data["state_vector_temperatures_c"][3] = 18.0
    result = summarize_hourly_solver_zone_air_balance_row_coefficients_6_5_6_2(data)
    assert math.isclose(result["residual_w"], 85.0)


def test_write_hourly_zone_air_balance_coefficients_report_files(tmp_path: Path):
    data = _sample_input()
    summary = summarize_hourly_solver_zone_air_balance_row_coefficients_6_5_6_2(data)
    paths = write_hourly_zone_air_balance_coefficients_report_files(summary, tmp_path, "eq38")
    assert Path(paths["json_report_path"]).exists()
    assert Path(paths["markdown_report_path"]).exists()
