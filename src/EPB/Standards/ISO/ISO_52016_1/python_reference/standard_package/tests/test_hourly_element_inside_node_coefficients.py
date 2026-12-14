from __future__ import annotations

import math
from pathlib import Path

import pytest

from standard_core.hourly_element_inside_node_coefficients import (
    build_element_inside_node_matrix_row_spec_40,
    evaluate_element_inside_node_matrix_row_residual_40,
    get_element_inside_node_state_vector_indices_40,
    load_hourly_element_inside_node_coefficients_metadata,
    summarize_hourly_solver_element_inside_node_row_coefficients_6_5_6_3,
    write_hourly_element_inside_node_coefficients_report_files,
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
        "node_number": 3,
        "areal_heat_capacity_j_m2k": 7200.0,
        "time_step_s": 3600.0,
        "conductance_to_previous_node_w_m2k": 1.5,
        "conductance_to_next_node_w_m2k": 2.5,
        "previous_inside_node_temperature_c": 19.0,
    }


def test_load_hourly_element_inside_node_coefficients_metadata():
    metadata = load_hourly_element_inside_node_coefficients_metadata()
    assert metadata["clause"] == "6.5.6.3.4"
    assert metadata["equation"] == "40"


def test_inside_node_indices_select_neighbouring_nodes():
    indices = get_element_inside_node_state_vector_indices_40(_layout(), "opaque_wall_south", 3)
    assert indices["previous_node_number"] == 2
    assert indices["node_number"] == 3
    assert indices["next_node_number"] == 4
    assert indices["previous_index"] == 3
    assert indices["current_index"] == 4
    assert indices["next_index"] == 5


def test_inside_node_index_rejects_surface_node():
    with pytest.raises(ValueError, match="inside node"):
        get_element_inside_node_state_vector_indices_40(_layout(), "opaque_wall_south", 1)


def test_inside_node_index_rejects_two_node_window():
    with pytest.raises(ValueError, match="inside node"):
        get_element_inside_node_state_vector_indices_40(_layout(), "window_south", 1)


def test_build_element_inside_node_matrix_row_spec_40():
    data = _sample_input()
    row = build_element_inside_node_matrix_row_spec_40(
        layout=_layout(),
        element_id=data["element_id"],
        node_number=data["node_number"],
        areal_heat_capacity_j_m2k=data["areal_heat_capacity_j_m2k"],
        time_step_s=data["time_step_s"],
        conductance_to_previous_node_w_m2k=data["conductance_to_previous_node_w_m2k"],
        conductance_to_next_node_w_m2k=data["conductance_to_next_node_w_m2k"],
        previous_inside_node_temperature_c=data["previous_inside_node_temperature_c"],
    )
    assert row.equation_reference == "40"
    assert row.row_kind == "element_internal_node"
    assert row.row_index == 4
    assert math.isclose(row.coefficient_by_index[3], -1.5)
    assert math.isclose(row.coefficient_by_index[4], 6.0)
    assert math.isclose(row.coefficient_by_index[5], -2.5)
    assert math.isclose(row.rhs_value, 38.0)


def test_build_element_inside_node_matrix_row_spec_zero_boundary_case():
    layout = build_state_vector_layout_37([{"element_id": "wall", "node_count": 5}], zone_id="ZT1")
    row = build_element_inside_node_matrix_row_spec_40(layout, "wall", 3, 0.0, 3600.0, 0.0, 0.0, 20.0)
    assert row.coefficient_by_index[1] == 0.0
    assert row.coefficient_by_index[2] == 0.0
    assert row.coefficient_by_index[3] == 0.0
    assert row.rhs_value == 0.0


def test_build_element_inside_node_matrix_row_spec_rejects_wrong_row_index():
    data = _sample_input()
    with pytest.raises(ValueError, match="row_index"):
        build_element_inside_node_matrix_row_spec_40(
            layout=_layout(),
            element_id=data["element_id"],
            node_number=data["node_number"],
            areal_heat_capacity_j_m2k=data["areal_heat_capacity_j_m2k"],
            time_step_s=data["time_step_s"],
            conductance_to_previous_node_w_m2k=data["conductance_to_previous_node_w_m2k"],
            conductance_to_next_node_w_m2k=data["conductance_to_next_node_w_m2k"],
            previous_inside_node_temperature_c=data["previous_inside_node_temperature_c"],
            row_index=0,
        )


def test_build_element_inside_node_matrix_row_spec_rejects_negative_conductance():
    with pytest.raises(ValueError, match="greater than or equal to zero"):
        build_element_inside_node_matrix_row_spec_40(_layout(), "opaque_wall_south", 3, 7200.0, 3600.0, -1.0, 2.0, 20.0)


def test_evaluate_element_inside_node_matrix_row_residual_40():
    row = build_element_inside_node_matrix_row_spec_40(_layout(), "opaque_wall_south", 3, 7200.0, 3600.0, 1.5, 2.5, 19.0)
    state_vector = [0.0] * 8
    state_vector[3] = 18.0
    state_vector[4] = 19.0
    state_vector[5] = 20.0
    expected_lhs = -1.5 * 18.0 + 6.0 * 19.0 - 2.5 * 20.0
    assert math.isclose(evaluate_element_inside_node_matrix_row_residual_40(row, state_vector), expected_lhs - 38.0)


def test_summary_builds_partial_matrix_with_equation_40_row():
    data = _sample_input()
    data["include_matrix_values"] = True
    result = summarize_hourly_solver_element_inside_node_row_coefficients_6_5_6_3(data)
    assert result["equation"] == "40"
    assert result["matrix_row_spec"]["row_index"] == 4
    assert result["validation"]["valid"] is True
    assert result["validation"]["complete_square_system_rows_inserted"] is False
    assert math.isclose(result["matrix_a"][4][4], 6.0)
    assert math.isclose(result["vector_b"][4], 38.0)


def test_summary_residual_optional():
    data = _sample_input()
    data["state_vector_temperatures_c"] = [0.0] * 8
    data["state_vector_temperatures_c"][3] = 18.0
    data["state_vector_temperatures_c"][4] = 19.0
    data["state_vector_temperatures_c"][5] = 20.0
    result = summarize_hourly_solver_element_inside_node_row_coefficients_6_5_6_3(data)
    assert isinstance(result["residual_w_m2"], float)


def test_write_hourly_element_inside_node_coefficients_report_files(tmp_path: Path):
    summary = summarize_hourly_solver_element_inside_node_row_coefficients_6_5_6_3(_sample_input())
    paths = write_hourly_element_inside_node_coefficients_report_files(summary, tmp_path, "eq40")
    assert Path(paths["json_report_path"]).exists()
    assert Path(paths["markdown_report_path"]).exists()
