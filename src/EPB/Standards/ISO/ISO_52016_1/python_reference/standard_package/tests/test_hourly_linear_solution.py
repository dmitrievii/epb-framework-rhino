from __future__ import annotations

from pathlib import Path

import pytest

from standard_core.hourly_linear_solution import (
    extract_node_temperatures_from_solution_37,
    load_hourly_linear_solution_metadata,
    solve_linear_system_37,
    summarize_hourly_solver_linear_solution_6_5_6_1,
    validate_linear_solution_37,
    write_hourly_linear_solution_report_files,
)
from standard_core.hourly_state_vector import build_state_vector_layout_37


def _element_node_specs() -> list[dict]:
    return [
        {"element_id": "wall", "node_count": 3, "element_type": "opaque"},
        {"element_id": "window", "node_count": 2, "element_type": "window"},
    ]


def _common_terms() -> dict[str, float]:
    return {
        "time_step_s": 3600.0,
        "internal_heat_gain_w": 120.0,
        "solar_heat_gain_w": 80.0,
        "heating_cooling_load_w": 200.0,
        "convective_fraction_internal_gains": 0.5,
        "convective_fraction_solar_gains": 0.4,
        "convective_fraction_heating_cooling_system": 1.0,
    }


def _opaque_wall_input(element_id: str = "wall", nodes: int = 3) -> dict:
    return {
        "element_id": element_id,
        "external_surface": {
            "areal_heat_capacity_j_m2k": 10000.0,
            "conductance_to_next_node_w_m2k": 1.5,
            "external_convective_heat_transfer_coefficient_w_m2k": 20.0,
            "external_radiative_heat_transfer_coefficient_w_m2k": 5.0,
            "previous_external_surface_temperature_c": 10.0,
            "external_environment_temperature_c": 0.0,
            "solar_absorption_coefficient": 0.6,
            "diffuse_solar_irradiance_w_m2": 40.0,
            "direct_solar_irradiance_w_m2": 100.0,
            "obstacle_shading_reduction_factor": 0.8,
            "sky_heat_flow_rate_w_m2": 15.0,
        },
        "inside_nodes": [
            {
                "node_number": node_number,
                "areal_heat_capacity_j_m2k": 20000.0,
                "conductance_to_previous_node_w_m2k": 1.5,
                "conductance_to_next_node_w_m2k": 2.0,
                "previous_inside_node_temperature_c": 18.0,
            }
            for node_number in range(2, nodes)
        ],
        "internal_surface": {
            "areal_heat_capacity_j_m2k": 10000.0,
            "conductance_to_previous_node_w_m2k": 2.0,
            "internal_convective_heat_transfer_coefficient_w_m2k": 2.5,
            "internal_radiative_heat_transfer_coefficient_w_m2k": 5.0,
            "previous_internal_surface_temperature_c": 20.0,
        },
    }


def _window_input(element_id: str = "window") -> dict:
    return _opaque_wall_input(element_id=element_id, nodes=2)


def _zone_air_input() -> dict:
    return {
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


def _summary_input() -> dict:
    return {
        "zone_id": "ZT1",
        "element_node_specs": _element_node_specs(),
        "zone_air_input": _zone_air_input(),
        "radiative_surfaces": [
            {"element_id": "wall", "area_m2": 10.0},
            {"element_id": "window", "area_m2": 2.0},
        ],
        "common_terms": _common_terms(),
        "element_row_inputs": [_opaque_wall_input(), _window_input()],
        "include_matrix_values": True,
    }


def test_load_hourly_linear_solution_metadata():
    metadata = load_hourly_linear_solution_metadata()
    assert metadata["clause"] == "6.5.6.1"
    assert metadata["equation_reference"] == "37"
    assert "Hourly time loop" in metadata["not_implemented_scope"][0]


def test_solve_linear_system_37_solves_simple_2x2_case():
    solution = solve_linear_system_37([[2.0, 0.0], [0.0, 4.0]], [6.0, 8.0])
    assert solution == [3.0, 2.0]


def test_solve_linear_system_37_handles_row_pivoting():
    solution = solve_linear_system_37([[0.0, 2.0], [3.0, 0.0]], [4.0, 9.0])
    assert solution == [3.0, 2.0]


def test_solve_linear_system_37_rejects_non_square_matrix():
    with pytest.raises(ValueError, match="square"):
        solve_linear_system_37([[1.0, 2.0, 3.0]], [1.0])


def test_solve_linear_system_37_rejects_singular_matrix():
    with pytest.raises(ValueError, match="singular"):
        solve_linear_system_37([[1.0, 1.0], [2.0, 2.0]], [1.0, 2.0])


def test_validate_linear_solution_37_reports_small_residual():
    status = validate_linear_solution_37([[2.0]], [6.0], [3.0])
    assert status["valid"] is True
    assert status["max_abs_residual"] == 0.0
    assert status["complete_hourly_time_loop"] is False


def test_validate_linear_solution_37_flags_bad_solution():
    status = validate_linear_solution_37([[2.0]], [6.0], [2.0], residual_tolerance=1.0e-12)
    assert status["valid"] is False
    assert status["max_abs_residual"] == pytest.approx(2.0)


def test_extract_node_temperatures_from_solution_37_maps_air_temperature():
    layout = build_state_vector_layout_37([{"element_id": "wall", "node_count": 2, "element_type": "opaque"}], zone_id="ZT1")
    records = extract_node_temperatures_from_solution_37(layout, [18.0, 19.0, 20.0])
    assert records[-1]["quantity"] == "internal_air_temperature"
    assert records[-1]["temperature_c"] == 20.0


def test_summary_solves_full_matrix_input_and_keeps_release_gates():
    summary = summarize_hourly_solver_linear_solution_6_5_6_1(_summary_input())
    assert summary["matrix_dimension"] == 6
    assert len(summary["solution_vector_c"]) == 6
    assert summary["linear_solution_validation"]["valid"] is True
    assert summary["complete_hourly_time_loop"] is False
    assert summary["load_control_iteration_complete"] is False
    assert summary["clause_7_2_verified"] is False
    assert summary["node_temperatures"][-1]["quantity"] == "internal_air_temperature"


def test_summary_accepts_direct_matrix_vector_input():
    layout = build_state_vector_layout_37([{"element_id": "wall", "node_count": 2, "element_type": "opaque"}], zone_id="ZT1")
    summary = summarize_hourly_solver_linear_solution_6_5_6_1({
        "matrix_a": [[2.0, 0.0, 0.0], [0.0, 4.0, 0.0], [0.0, 0.0, 5.0]],
        "vector_b": [6.0, 8.0, 50.0],
        "layout": layout,
    })
    assert summary["solution_vector_c"] == [3.0, 2.0, 10.0]
    assert summary["node_temperatures"][-1]["temperature_c"] == 10.0


def test_summary_rejects_incomplete_direct_input():
    with pytest.raises(ValueError, match="matrix_a"):
        summarize_hourly_solver_linear_solution_6_5_6_1({"matrix_a": [[1.0]], "layout": {}})


def test_write_hourly_linear_solution_report_files(tmp_path: Path):
    summary = summarize_hourly_solver_linear_solution_6_5_6_1(_summary_input())
    paths = write_hourly_linear_solution_report_files(summary, tmp_path, "case")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    assert "linear solution" in Path(paths["markdown"]).read_text(encoding="utf-8")
