from __future__ import annotations

import math
from pathlib import Path

import pytest

from standard_core.hourly_element_internal_surface_coefficients import (
    build_element_internal_surface_matrix_row_spec_39,
    build_radiative_surface_area_weights_39,
    evaluate_element_internal_surface_matrix_row_residual_39,
    get_element_internal_surface_state_vector_index_39,
    load_hourly_element_internal_surface_coefficients_metadata,
    summarize_hourly_solver_element_internal_surface_row_coefficients_6_5_6_3,
    write_hourly_element_internal_surface_coefficients_report_files,
)
from standard_core.hourly_state_vector import build_state_vector_layout_37


def _layout():
    return build_state_vector_layout_37(
        [
            {"element_id": "window_south", "node_count": 2, "element_type": "window"},
            {"element_id": "opaque_wall_south", "node_count": 5, "element_type": "opaque"},
        ],
        zone_id="ZT1",
    )


def _sample_input():
    return {
        "zone_id": "ZT1",
        "element_node_specs": [
            {"element_id": "window_south", "node_count": 2, "element_type": "window"},
            {"element_id": "opaque_wall_south", "node_count": 5, "element_type": "opaque"},
        ],
        "element_id": "opaque_wall_south",
        "radiative_surfaces": [
            {"element_id": "window_south", "area_m2": 5.0},
            {"element_id": "opaque_wall_south", "area_m2": 10.0},
        ],
        "areal_heat_capacity_j_m2k": 7200.0,
        "time_step_s": 3600.0,
        "conductance_to_previous_node_w_m2k": 1.5,
        "internal_convective_heat_transfer_coefficient_w_m2k": 2.0,
        "internal_radiative_heat_transfer_coefficient_w_m2k": 4.0,
        "previous_internal_surface_temperature_c": 19.0,
        "internal_heat_gain_w": 100.0,
        "solar_heat_gain_w": 50.0,
        "heating_cooling_load_w": 200.0,
        "convective_fraction_internal_gains": 0.4,
        "convective_fraction_solar_gains": 0.1,
        "convective_fraction_heating_cooling_system": 0.4,
    }


def test_load_hourly_element_internal_surface_coefficients_metadata():
    metadata = load_hourly_element_internal_surface_coefficients_metadata()
    assert metadata["clause"] == "6.5.6.3.3"
    assert metadata["equation"] == "39"


def test_internal_surface_index_uses_highest_node_number():
    surface = get_element_internal_surface_state_vector_index_39(_layout(), "opaque_wall_south")
    assert surface["node_number"] == 5
    assert surface["index"] == 6


def test_radiative_surface_area_weights_are_explicit():
    rows = build_radiative_surface_area_weights_39(
        _layout(),
        [
            {"element_id": "window_south", "area_m2": 5.0},
            {"element_id": "opaque_wall_south", "area_m2": 10.0},
        ],
    )
    assert math.isclose(rows[0]["area_weight"], 1.0 / 3.0)
    assert math.isclose(rows[1]["area_weight"], 2.0 / 3.0)
    assert rows[0]["state_vector_index"] == 2
    assert rows[1]["state_vector_index"] == 6


def test_build_element_internal_surface_matrix_row_spec_combines_self_radiation():
    data = _sample_input()
    row = build_element_internal_surface_matrix_row_spec_39(
        layout=_layout(),
        element_id=data["element_id"],
        radiative_surfaces=data["radiative_surfaces"],
        areal_heat_capacity_j_m2k=data["areal_heat_capacity_j_m2k"],
        time_step_s=data["time_step_s"],
        conductance_to_previous_node_w_m2k=data["conductance_to_previous_node_w_m2k"],
        internal_convective_heat_transfer_coefficient_w_m2k=data["internal_convective_heat_transfer_coefficient_w_m2k"],
        internal_radiative_heat_transfer_coefficient_w_m2k=data["internal_radiative_heat_transfer_coefficient_w_m2k"],
        previous_internal_surface_temperature_c=data["previous_internal_surface_temperature_c"],
        internal_heat_gain_w=data["internal_heat_gain_w"],
        solar_heat_gain_w=data["solar_heat_gain_w"],
        heating_cooling_load_w=data["heating_cooling_load_w"],
        convective_fraction_internal_gains=data["convective_fraction_internal_gains"],
        convective_fraction_solar_gains=data["convective_fraction_solar_gains"],
        convective_fraction_heating_cooling_system=data["convective_fraction_heating_cooling_system"],
    )
    assert row.equation_reference == "39"
    assert row.row_kind == "element_internal_surface"
    assert row.row_index == 6
    assert math.isclose(row.coefficient_by_index[5], -1.5)
    assert math.isclose(row.coefficient_by_index[7], -2.0)
    assert math.isclose(row.coefficient_by_index[2], -4.0 / 3.0)
    assert math.isclose(row.coefficient_by_index[6], 9.5 - 8.0 / 3.0)
    assert math.isclose(row.rhs_value, 53.0)


def test_build_element_internal_surface_matrix_row_spec_zero_boundary_case():
    layout = build_state_vector_layout_37([{"element_id": "wall", "node_count": 2}], zone_id="ZT1")
    row = build_element_internal_surface_matrix_row_spec_39(
        layout=layout,
        element_id="wall",
        radiative_surfaces=[{"element_id": "wall", "area_m2": 1.0}],
        areal_heat_capacity_j_m2k=0.0,
        time_step_s=3600.0,
        conductance_to_previous_node_w_m2k=0.0,
        internal_convective_heat_transfer_coefficient_w_m2k=0.0,
        internal_radiative_heat_transfer_coefficient_w_m2k=0.0,
        previous_internal_surface_temperature_c=20.0,
        internal_heat_gain_w=0.0,
        solar_heat_gain_w=0.0,
        heating_cooling_load_w=0.0,
        convective_fraction_internal_gains=0.0,
        convective_fraction_solar_gains=0.0,
        convective_fraction_heating_cooling_system=0.0,
    )
    assert row.coefficient_by_index[0] == 0.0
    assert row.coefficient_by_index[2] == 0.0
    assert row.coefficient_by_index[2] == 0.0
    assert row.rhs_value == 0.0


def test_build_element_internal_surface_matrix_row_spec_preserves_cooling_sign():
    layout = build_state_vector_layout_37([{"element_id": "wall", "node_count": 2}], zone_id="ZT1")
    row = build_element_internal_surface_matrix_row_spec_39(
        layout=layout,
        element_id="wall",
        radiative_surfaces=[{"element_id": "wall", "area_m2": 10.0}],
        areal_heat_capacity_j_m2k=0.0,
        time_step_s=3600.0,
        conductance_to_previous_node_w_m2k=0.0,
        internal_convective_heat_transfer_coefficient_w_m2k=0.0,
        internal_radiative_heat_transfer_coefficient_w_m2k=0.0,
        previous_internal_surface_temperature_c=20.0,
        internal_heat_gain_w=0.0,
        solar_heat_gain_w=0.0,
        heating_cooling_load_w=-100.0,
        convective_fraction_internal_gains=0.0,
        convective_fraction_solar_gains=0.0,
        convective_fraction_heating_cooling_system=0.4,
    )
    assert math.isclose(row.rhs_value, -6.0)


def test_build_element_internal_surface_matrix_row_spec_rejects_wrong_row_index():
    data = _sample_input()
    with pytest.raises(ValueError, match="row_index"):
        build_element_internal_surface_matrix_row_spec_39(
            layout=_layout(),
            element_id=data["element_id"],
            radiative_surfaces=data["radiative_surfaces"],
            areal_heat_capacity_j_m2k=data["areal_heat_capacity_j_m2k"],
            time_step_s=data["time_step_s"],
            conductance_to_previous_node_w_m2k=data["conductance_to_previous_node_w_m2k"],
            internal_convective_heat_transfer_coefficient_w_m2k=data["internal_convective_heat_transfer_coefficient_w_m2k"],
            internal_radiative_heat_transfer_coefficient_w_m2k=data["internal_radiative_heat_transfer_coefficient_w_m2k"],
            previous_internal_surface_temperature_c=data["previous_internal_surface_temperature_c"],
            internal_heat_gain_w=data["internal_heat_gain_w"],
            solar_heat_gain_w=data["solar_heat_gain_w"],
            heating_cooling_load_w=data["heating_cooling_load_w"],
            convective_fraction_internal_gains=data["convective_fraction_internal_gains"],
            convective_fraction_solar_gains=data["convective_fraction_solar_gains"],
            convective_fraction_heating_cooling_system=data["convective_fraction_heating_cooling_system"],
            row_index=0,
        )


def test_radiative_weights_reject_zero_total_area():
    with pytest.raises(ValueError, match="sum of radiative surface areas"):
        build_radiative_surface_area_weights_39(_layout(), [{"element_id": "window_south", "area_m2": 0.0}])


def test_evaluate_element_internal_surface_matrix_row_residual_uses_state_vector_order():
    data = _sample_input()
    row = build_element_internal_surface_matrix_row_spec_39(
        layout=_layout(),
        element_id=data["element_id"],
        radiative_surfaces=data["radiative_surfaces"],
        areal_heat_capacity_j_m2k=data["areal_heat_capacity_j_m2k"],
        time_step_s=data["time_step_s"],
        conductance_to_previous_node_w_m2k=data["conductance_to_previous_node_w_m2k"],
        internal_convective_heat_transfer_coefficient_w_m2k=data["internal_convective_heat_transfer_coefficient_w_m2k"],
        internal_radiative_heat_transfer_coefficient_w_m2k=data["internal_radiative_heat_transfer_coefficient_w_m2k"],
        previous_internal_surface_temperature_c=data["previous_internal_surface_temperature_c"],
        internal_heat_gain_w=data["internal_heat_gain_w"],
        solar_heat_gain_w=data["solar_heat_gain_w"],
        heating_cooling_load_w=data["heating_cooling_load_w"],
        convective_fraction_internal_gains=data["convective_fraction_internal_gains"],
        convective_fraction_solar_gains=data["convective_fraction_solar_gains"],
        convective_fraction_heating_cooling_system=data["convective_fraction_heating_cooling_system"],
    )
    state_vector = [0.0] * 8
    state_vector[2] = 18.0
    state_vector[5] = 17.0
    state_vector[6] = 19.0
    state_vector[7] = 20.0
    expected_lhs = row.coefficient_by_index[2] * 18.0 + row.coefficient_by_index[5] * 17.0 + row.coefficient_by_index[6] * 19.0 + row.coefficient_by_index[7] * 20.0
    assert math.isclose(evaluate_element_internal_surface_matrix_row_residual_39(row, state_vector), expected_lhs - 53.0)


def test_summary_builds_partial_matrix_with_equation_39_row():
    data = _sample_input()
    data["include_matrix_values"] = True
    result = summarize_hourly_solver_element_internal_surface_row_coefficients_6_5_6_3(data)
    assert result["equation"] == "39"
    assert result["matrix_row_spec"]["row_index"] == 6
    assert result["validation"]["valid"] is True
    assert result["validation"]["complete_square_system_rows_inserted"] is False
    assert math.isclose(result["matrix_a"][6][6], 9.5 - 8.0 / 3.0)
    assert math.isclose(result["vector_b"][6], 53.0)


def test_summary_residual_optional():
    data = _sample_input()
    data["state_vector_temperatures_c"] = [0.0] * 8
    data["state_vector_temperatures_c"][1] = 18.0
    data["state_vector_temperatures_c"][5] = 17.0
    data["state_vector_temperatures_c"][6] = 19.0
    data["state_vector_temperatures_c"][7] = 20.0
    result = summarize_hourly_solver_element_internal_surface_row_coefficients_6_5_6_3(data)
    assert isinstance(result["residual_w_m2"], float)


def test_write_hourly_element_internal_surface_coefficients_report_files(tmp_path: Path):
    summary = summarize_hourly_solver_element_internal_surface_row_coefficients_6_5_6_3(_sample_input())
    paths = write_hourly_element_internal_surface_coefficients_report_files(summary, tmp_path, "eq39")
    assert Path(paths["json_report_path"]).exists()
    assert Path(paths["markdown_report_path"]).exists()
