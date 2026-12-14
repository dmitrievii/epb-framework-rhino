from __future__ import annotations

from pathlib import Path

import pytest

from standard_core.hourly_complete_element_row_set import (
    assemble_complete_element_matrix_rows_39_to_42,
    build_complete_element_row_specs_39_to_42,
    evaluate_complete_element_row_set_residuals_39_to_42,
    load_hourly_complete_element_row_set_metadata,
    summarize_hourly_solver_complete_element_row_set_6_5_6_3,
    validate_complete_element_row_set_39_to_42,
    write_hourly_complete_element_row_set_report_files,
)
from standard_core.hourly_matrix_assembly_scaffold import MatrixAssemblyRowSpec
from standard_core.hourly_state_vector import build_state_vector_layout_37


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


def _internal_partition_input(element_id: str = "partition") -> dict:
    data = _opaque_wall_input(element_id=element_id, nodes=3)
    data["use_internal_partition_external_surface_override"] = True
    data["external_surface"] = {
        "areal_heat_capacity_j_m2k": 5000.0,
        "conductance_to_next_node_w_m2k": 2.2,
        "previous_external_surface_temperature_c": 19.0,
        "external_environment_temperature_c": 0.0,
        "use_internal_partition_external_surface_override": True,
    }
    return data


def test_load_hourly_complete_element_row_set_metadata():
    metadata = load_hourly_complete_element_row_set_metadata()
    assert metadata["clause"] == "6.5.6.3"
    assert "39" in metadata["equations"]
    assert metadata["release_gate"] == "complete_element_rows_only_zone_air_row_and_solver_still_required"


def test_build_complete_element_row_specs_for_opaque_element_covers_all_nodes():
    layout = build_state_vector_layout_37([{"element_id": "wall", "node_count": 3}])
    rows = build_complete_element_row_specs_39_to_42(
        layout,
        [_opaque_wall_input()],
        [{"element_id": "wall", "area_m2": 10.0}],
        _common_terms(),
    )
    assert len(rows) == 3
    assert [row.equation_reference for row in rows] == ["41", "40", "39"]
    assert [row.row_index for row in rows] == [0, 1, 2]


def test_two_node_window_gets_external_and_internal_surface_rows_without_inside_node():
    layout = build_state_vector_layout_37([{"element_id": "window", "node_count": 2, "element_type": "window"}])
    rows = build_complete_element_row_specs_39_to_42(
        layout,
        [_window_input()],
        [{"element_id": "window", "area_m2": 2.0}],
        _common_terms(),
    )
    assert [row.equation_reference for row in rows] == ["41", "39"]


def test_internal_partition_uses_equation_42_for_external_side():
    layout = build_state_vector_layout_37([{"element_id": "partition", "node_count": 3, "element_type": "internal_partition"}])
    rows = build_complete_element_row_specs_39_to_42(
        layout,
        [_internal_partition_input()],
        [{"element_id": "partition", "area_m2": 8.0}],
        _common_terms(),
    )
    assert [row.equation_reference for row in rows] == ["42", "40", "39"]
    assert rows[0].row_kind == "internal_partition_external_surface_override"


def test_assemble_complete_element_matrix_rows_marks_element_set_complete_but_solver_incomplete():
    layout = build_state_vector_layout_37([{"element_id": "wall", "node_count": 3}])
    rows = build_complete_element_row_specs_39_to_42(layout, [_opaque_wall_input()], [{"element_id": "wall", "area_m2": 10.0}], _common_terms())
    assembly = assemble_complete_element_matrix_rows_39_to_42(layout, rows)
    status = assembly["complete_element_row_set_status"]
    assert status["complete_element_row_set"] is True
    assert status["complete_hourly_solver"] is False
    assert status["internal_air_row_indices_not_part_of_element_row_set"] == [3]
    assert assembly["inserted_row_count"] == 3


def test_validate_complete_element_row_set_reports_missing_row():
    layout = build_state_vector_layout_37([{"element_id": "wall", "node_count": 3}])
    partial = assemble_complete_element_matrix_rows_39_to_42(layout, [MatrixAssemblyRowSpec("r0", 0, "41", "element_external_surface", {0: 1.0}, 0.0)])
    status = validate_complete_element_row_set_39_to_42(layout, partial)
    assert status["complete_element_row_set"] is False
    assert status["missing_element_node_indices"] == [1, 2]


def test_evaluate_complete_element_row_set_residuals_returns_one_result_per_row():
    row = MatrixAssemblyRowSpec("r0", 0, "40", "element_internal_node", {0: 2.0}, 3.0)
    residuals = evaluate_complete_element_row_set_residuals_39_to_42([row], [2.0])
    assert residuals[0]["residual_lhs_minus_rhs"] == pytest.approx(1.0)


def test_build_complete_element_row_specs_rejects_missing_inside_node_data():
    layout = build_state_vector_layout_37([{"element_id": "wall", "node_count": 4}])
    data = _opaque_wall_input(nodes=4)
    data["inside_nodes"] = [data["inside_nodes"][0]]
    with pytest.raises(ValueError, match="missing inside_nodes"):
        build_complete_element_row_specs_39_to_42(layout, [data], [{"element_id": "wall", "area_m2": 10.0}], _common_terms())


def test_build_complete_element_row_specs_rejects_extra_element():
    layout = build_state_vector_layout_37([{"element_id": "wall", "node_count": 3}])
    with pytest.raises(ValueError, match="not present in layout"):
        build_complete_element_row_specs_39_to_42(
            layout,
            [_opaque_wall_input(), _window_input("extra")],
            [{"element_id": "wall", "area_m2": 10.0}],
            _common_terms(),
        )


def _summary_input() -> dict:
    return {
        "zone_id": "ztc_1",
        "element_node_specs": [
            {"element_id": "wall", "node_count": 3, "element_type": "opaque"},
            {"element_id": "window", "node_count": 2, "element_type": "window"},
        ],
        "radiative_surfaces": [
            {"element_id": "wall", "area_m2": 10.0},
            {"element_id": "window", "area_m2": 2.0},
        ],
        "common_terms": _common_terms(),
        "element_row_inputs": [_opaque_wall_input(), _window_input()],
        "state_vector_temperatures_c": [5.0, 6.0, 18.0, 19.0, 20.0, 21.0],
    }


def test_summary_reports_complete_element_rows_and_incomplete_full_solver():
    summary = summarize_hourly_solver_complete_element_row_set_6_5_6_3(_summary_input())
    assert summary["complete_element_row_set_status"]["complete_element_row_set"] is True
    assert summary["complete_element_row_set_status"]["complete_hourly_solver"] is False
    assert summary["equation_reference_counts"] == {"39": 2, "40": 1, "41": 2, "42": 0}
    assert len(summary["residuals"]) == 5


def test_write_hourly_complete_element_row_set_report_files(tmp_path: Path):
    summary = summarize_hourly_solver_complete_element_row_set_6_5_6_3(_summary_input())
    paths = write_hourly_complete_element_row_set_report_files(summary, tmp_path, "case")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    assert "complete element row set" in Path(paths["markdown"]).read_text(encoding="utf-8")
