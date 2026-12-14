from __future__ import annotations

from pathlib import Path

import pytest

from standard_core.hourly_full_matrix_assembly import (
    assemble_full_hourly_matrix_37_38_to_42,
    build_full_hourly_matrix_row_specs_38_to_42,
    evaluate_full_hourly_matrix_residuals_37,
    load_hourly_full_matrix_assembly_metadata,
    summarize_hourly_solver_full_matrix_assembly_6_5_6,
    validate_full_hourly_matrix_assembly_37,
    write_hourly_full_matrix_assembly_report_files,
)
from standard_core.hourly_matrix_assembly_scaffold import MatrixAssemblyRowSpec, assemble_matrix_from_row_specs_37
from standard_core.hourly_state_vector import build_state_vector_layout_37


def _element_node_specs() -> list[dict]:
    return [
        {"element_id": "wall", "node_count": 3, "element_type": "opaque"},
        {"element_id": "window", "node_count": 2, "element_type": "window"},
    ]


def _layout() -> dict:
    return build_state_vector_layout_37(_element_node_specs(), zone_id="ZT1")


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
        "state_vector_temperatures_c": [5.0, 6.0, 18.0, 19.0, 20.0, 21.0],
    }


def test_load_hourly_full_matrix_assembly_metadata():
    metadata = load_hourly_full_matrix_assembly_metadata()
    assert metadata["clause"] == "6.5.6"
    assert metadata["equation_route"] == "37 with rows 38-42"
    assert "Linear solution" in metadata["not_implemented_scope"][0]


def test_build_full_hourly_matrix_row_specs_covers_air_and_element_rows():
    rows = build_full_hourly_matrix_row_specs_38_to_42(
        _layout(),
        _zone_air_input(),
        [_opaque_wall_input(), _window_input()],
        [{"element_id": "wall", "area_m2": 10.0}, {"element_id": "window", "area_m2": 2.0}],
        _common_terms(),
    )
    assert len(rows) == 6
    assert [row.row_index for row in rows] == list(range(6))
    assert [row.equation_reference for row in rows] == ["41", "41", "40", "39", "39", "38"]


def test_assemble_full_hourly_matrix_requires_all_rows_and_marks_not_solved():
    layout = _layout()
    rows = build_full_hourly_matrix_row_specs_38_to_42(
        layout,
        _zone_air_input(),
        [_opaque_wall_input(), _window_input()],
        [{"element_id": "wall", "area_m2": 10.0}, {"element_id": "window", "area_m2": 2.0}],
        _common_terms(),
    )
    assembly = assemble_full_hourly_matrix_37_38_to_42(layout, rows)
    assert assembly["inserted_row_count"] == 6
    assert assembly["full_matrix_validation"]["ready_for_linear_solution_step"] is True
    assert assembly["full_matrix_validation"]["complete_hourly_time_loop"] is False
    assert assembly["matrix_a"][5][5] > 0.0


def test_validate_full_hourly_matrix_assembly_reports_ready_for_linear_solution_step():
    layout = _layout()
    rows = build_full_hourly_matrix_row_specs_38_to_42(
        layout,
        _zone_air_input(),
        [_opaque_wall_input(), _window_input()],
        [{"element_id": "wall", "area_m2": 10.0}, {"element_id": "window", "area_m2": 2.0}],
        _common_terms(),
    )
    assembly = assemble_full_hourly_matrix_37_38_to_42(layout, rows)
    status = validate_full_hourly_matrix_assembly_37(assembly, layout)
    assert status["valid"] is True
    assert status["has_equation_38_zone_air_row"] is True
    assert status["equation_38_row_matches_internal_air_index"] is True
    assert status["clause_7_2_verified"] is False


def test_validate_full_hourly_matrix_assembly_rejects_missing_air_row():
    layout = _layout()
    element_rows = build_full_hourly_matrix_row_specs_38_to_42(
        layout,
        _zone_air_input(),
        [_opaque_wall_input(), _window_input()],
        [{"element_id": "wall", "area_m2": 10.0}, {"element_id": "window", "area_m2": 2.0}],
        _common_terms(),
    )[:-1]
    assembly = assemble_matrix_from_row_specs_37(layout, element_rows, require_all_rows=False)
    status = validate_full_hourly_matrix_assembly_37(assembly, layout)
    assert status["valid"] is False
    assert "Equation (38) zone-air row is missing" in status["errors"]


def test_assemble_full_hourly_matrix_rejects_incomplete_row_set():
    layout = _layout()
    row = MatrixAssemblyRowSpec("only_air", 5, "38", "zone_air_balance", {5: 1.0}, 20.0)
    with pytest.raises(ValueError, match="not all matrix rows"):
        assemble_full_hourly_matrix_37_38_to_42(layout, [row])


def test_build_full_hourly_matrix_row_specs_rejects_duplicate_row_index_from_bad_zone_row():
    zone = _zone_air_input()
    zone["row_index"] = 0
    with pytest.raises(ValueError, match="internal air-temperature"):
        build_full_hourly_matrix_row_specs_38_to_42(
            _layout(),
            zone,
            [_opaque_wall_input(), _window_input()],
            [{"element_id": "wall", "area_m2": 10.0}, {"element_id": "window", "area_m2": 2.0}],
            _common_terms(),
        )


def test_evaluate_full_hourly_matrix_residuals_returns_one_result_per_row():
    layout = _layout()
    rows = build_full_hourly_matrix_row_specs_38_to_42(
        layout,
        _zone_air_input(),
        [_opaque_wall_input(), _window_input()],
        [{"element_id": "wall", "area_m2": 10.0}, {"element_id": "window", "area_m2": 2.0}],
        _common_terms(),
    )
    residuals = evaluate_full_hourly_matrix_residuals_37(rows, [5.0, 6.0, 18.0, 19.0, 20.0, 21.0])
    assert len(residuals) == 6
    assert residuals[-1]["equation_reference"] == "38"
    assert residuals[-1]["residual_unit"] == "W"


def test_evaluate_full_hourly_matrix_residuals_rejects_wrong_vector_length():
    row = MatrixAssemblyRowSpec("r0", 0, "40", "element_internal_node", {0: 1.0}, 0.0)
    with pytest.raises(ValueError, match="length"):
        evaluate_full_hourly_matrix_residuals_37([row], [1.0, 2.0])


def test_summary_reports_full_matrix_assembled_but_not_solved():
    summary = summarize_hourly_solver_full_matrix_assembly_6_5_6(_summary_input())
    assert summary["full_matrix_validation"]["complete_square_system_rows_inserted"] is True
    assert summary["ready_for_linear_solution_step"] is True
    assert summary["complete_hourly_time_loop"] is False
    assert summary["clause_7_2_verified"] is False
    assert summary["equation_reference_counts"] == {"38": 1, "39": 2, "40": 1, "41": 2, "42": 0}
    assert len(summary["residuals"]) == 6


def test_summary_can_include_matrix_values():
    data = _summary_input()
    data["include_matrix_values"] = True
    summary = summarize_hourly_solver_full_matrix_assembly_6_5_6(data)
    assert len(summary["matrix_a"]) == 6
    assert len(summary["vector_b"]) == 6


def test_summary_rejects_missing_element_row_input():
    data = _summary_input()
    data["element_row_inputs"] = [_opaque_wall_input()]
    with pytest.raises(ValueError, match="missing element_row_inputs"):
        summarize_hourly_solver_full_matrix_assembly_6_5_6(data)


def test_write_hourly_full_matrix_assembly_report_files(tmp_path: Path):
    summary = summarize_hourly_solver_full_matrix_assembly_6_5_6(_summary_input())
    paths = write_hourly_full_matrix_assembly_report_files(summary, tmp_path, "case")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    assert "full Matrix A" in Path(paths["markdown"]).read_text(encoding="utf-8")
