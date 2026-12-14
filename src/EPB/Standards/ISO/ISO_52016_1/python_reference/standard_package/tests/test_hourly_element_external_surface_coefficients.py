from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.hourly_element_external_surface_coefficients import (
    build_element_external_surface_matrix_row_spec_41,
    evaluate_element_external_surface_matrix_row_residual_41,
    get_element_external_surface_state_vector_indices_41,
    load_hourly_element_external_surface_coefficients_metadata,
    summarize_hourly_solver_element_external_surface_row_coefficients_6_5_6_3,
    write_hourly_element_external_surface_coefficients_report_files,
)
from standard_core.hourly_state_vector import build_state_vector_layout_37


def _layout():
    return build_state_vector_layout_37([{"element_id": "wall", "node_count": 5}])


def _sample_input() -> dict[str, object]:
    return {
        "element_node_specs": [{"element_id": "wall", "node_count": 5}],
        "element_id": "wall",
        "areal_heat_capacity_j_m2k": 7200.0,
        "time_step_s": 3600.0,
        "conductance_to_next_node_w_m2k": 1.0,
        "external_convective_heat_transfer_coefficient_w_m2k": 3.0,
        "external_radiative_heat_transfer_coefficient_w_m2k": 4.0,
        "previous_external_surface_temperature_c": 20.0,
        "external_environment_temperature_c": 0.0,
        "solar_absorption_coefficient": 0.6,
        "diffuse_solar_irradiance_w_m2": 100.0,
        "direct_solar_irradiance_w_m2": 200.0,
        "obstacle_shading_reduction_factor": 0.5,
        "sky_heat_flow_rate_w_m2": 20.0,
        "state_vector_temperatures_c": [20.0, 20.0, 20.0, 20.0, 20.0, 20.0],
    }


def test_load_hourly_element_external_surface_coefficients_metadata():
    metadata = load_hourly_element_external_surface_coefficients_metadata()
    assert metadata["equation"] == "41"
    assert metadata["clause"] == "6.5.6.3.5"
    assert len(metadata["implemented_functions"]) == 5


def test_external_surface_indices_select_external_and_next_nodes():
    indices = get_element_external_surface_state_vector_indices_41(_layout(), "wall")
    assert indices["external_surface_index"] == 0
    assert indices["next_construction_node_index"] == 1
    assert indices["external_surface_node_number"] == 1


def test_external_surface_indices_allow_explicit_next_node():
    indices = get_element_external_surface_state_vector_indices_41(_layout(), "wall", next_construction_node_number=2)
    assert indices["next_construction_node_number"] == 2


def test_external_surface_indices_reject_non_external_node():
    with pytest.raises(ValueError, match="must be 1"):
        get_element_external_surface_state_vector_indices_41(_layout(), "wall", external_surface_node_number=2)


def test_external_surface_indices_reject_missing_element():
    with pytest.raises(ValueError):
        get_element_external_surface_state_vector_indices_41(_layout(), "roof")


def test_build_element_external_surface_matrix_row_spec_41():
    row = build_element_external_surface_matrix_row_spec_41(
        _layout(),
        "wall",
        areal_heat_capacity_j_m2k=7200.0,
        time_step_s=3600.0,
        conductance_to_next_node_w_m2k=1.0,
        external_convective_heat_transfer_coefficient_w_m2k=3.0,
        external_radiative_heat_transfer_coefficient_w_m2k=4.0,
        previous_external_surface_temperature_c=20.0,
        external_environment_temperature_c=0.0,
        solar_absorption_coefficient=0.6,
        diffuse_solar_irradiance_w_m2=100.0,
        direct_solar_irradiance_w_m2=200.0,
        obstacle_shading_reduction_factor=0.5,
        sky_heat_flow_rate_w_m2=20.0,
    )
    assert row.equation_reference == "41"
    assert row.row_kind == "element_external_surface"
    assert row.row_index == 0
    assert row.coefficient_by_index == {0: 10.0, 1: -1.0}
    assert row.rhs_value == pytest.approx(140.0)


def test_build_element_external_surface_matrix_row_spec_zero_boundary():
    row = build_element_external_surface_matrix_row_spec_41(
        _layout(),
        "wall",
        0.0,
        3600.0,
        0.0,
        0.0,
        0.0,
        20.0,
        0.0,
        0.0,
        0.0,
        0.0,
        0.0,
        0.0,
    )
    assert row.coefficient_by_index == {0: 0.0, 1: -0.0}
    assert row.rhs_value == 0.0


def test_build_element_external_surface_matrix_row_spec_rejects_invalid_shading_factor():
    with pytest.raises(ValueError):
        build_element_external_surface_matrix_row_spec_41(
            _layout(), "wall", 0.0, 3600.0, 0.0, 0.0, 0.0, 20.0, 0.0, 0.0, 0.0, 0.0, 1.5, 0.0
        )


def test_build_element_external_surface_matrix_row_spec_rejects_row_index_mismatch():
    with pytest.raises(ValueError, match="row_index"):
        build_element_external_surface_matrix_row_spec_41(
            _layout(), "wall", 0.0, 3600.0, 0.0, 0.0, 0.0, 20.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, row_index=1
        )


def test_evaluate_element_external_surface_matrix_row_residual_41():
    assert evaluate_element_external_surface_matrix_row_residual_41({"coefficient_by_index": {"0": 2.0}, "rhs_value": 4.0}, [3.0]) == 2.0


def test_evaluate_element_external_surface_matrix_row_residual_rejects_short_vector():
    row = build_element_external_surface_matrix_row_spec_41(
        _layout(), "wall", 0.0, 3600.0, 1.0, 0.0, 0.0, 20.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0
    )
    with pytest.raises(ValueError, match="out of state-vector range"):
        evaluate_element_external_surface_matrix_row_residual_41(row, [20.0])


def test_summary_builds_partial_matrix_with_equation_41_row():
    summary = summarize_hourly_solver_element_external_surface_row_coefficients_6_5_6_3(_sample_input())
    assert summary["equation"] == "41"
    assert summary["inserted_row_count"] == 1
    assert summary["matrix_row_spec"]["coefficient_by_index"]["0"] == pytest.approx(10.0)
    assert "no_equation_42" in summary["release_gate"]


def test_summary_can_include_matrix_values():
    data = _sample_input()
    data["include_matrix_values"] = True
    summary = summarize_hourly_solver_element_external_surface_row_coefficients_6_5_6_3(data)
    assert summary["matrix_a"][0][0] == pytest.approx(10.0)
    assert summary["vector_b"][0] == pytest.approx(140.0)


def test_write_hourly_element_external_surface_coefficients_report_files(tmp_path: Path):
    summary = summarize_hourly_solver_element_external_surface_row_coefficients_6_5_6_3(_sample_input())
    paths = write_hourly_element_external_surface_coefficients_report_files(summary, tmp_path, "eq41")
    assert Path(paths["json_report_path"]).exists()
    assert Path(paths["markdown_report_path"]).exists()
    data = json.loads(Path(paths["json_report_path"]).read_text(encoding="utf-8"))
    assert data["equation"] == "41"
