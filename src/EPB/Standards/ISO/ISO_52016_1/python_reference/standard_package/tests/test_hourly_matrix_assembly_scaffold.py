from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.hourly_matrix_assembly_scaffold import (
    MatrixAssemblyRowSpec,
    assemble_matrix_from_row_specs_37,
    build_element_balance_row_scaffold_39_to_42,
    build_zone_air_balance_row_scaffold_38,
    initialize_empty_matrix_assembly_37,
    load_hourly_matrix_assembly_scaffold_metadata,
    summarize_hourly_solver_matrix_assembly_scaffold_6_5_6_2_6_5_6_3,
    validate_matrix_assembly_scaffold_37,
    write_hourly_matrix_assembly_scaffold_report_files,
)
from standard_core.hourly_state_vector import build_state_vector_layout_37


def _layout():
    return build_state_vector_layout_37(
        [
            {"element_id": "wall_south", "node_count": 3},
            {"element_id": "window_south", "node_count": 2, "element_type": "window"},
        ],
        zone_id="ztc_1",
    )


def test_load_hourly_matrix_assembly_scaffold_metadata():
    data = load_hourly_matrix_assembly_scaffold_metadata()
    assert data["package_version"] == "v0.47_hourly_solver_matrix_assembly_scaffold_clause_6_5_6_2_6_5_6_3"
    assert data["clause"] == "6.5.6.2/6.5.6.3"
    assert {row["equation"] for row in data["implemented_equation_route"]} >= {"37", "38", "39", "40", "41", "42"}


def test_initialize_empty_matrix_assembly_uses_layout_size():
    layout = _layout()
    assembly = initialize_empty_matrix_assembly_37(layout)
    assert assembly["matrix_size"] == layout["state_vector_length"]
    assert len(assembly["matrix_a"]) == layout["state_vector_length"]
    assert len(assembly["matrix_a"][0]) == layout["state_vector_length"]
    assert assembly["vector_b"] == [0.0] * layout["state_vector_length"]
    assert assembly["inserted_rows"] == []


def test_build_specialized_row_scaffolds_validate_equation_and_kind():
    layout = _layout()
    zone_row = build_zone_air_balance_row_scaffold_38(
        layout,
        {
            "row_id": "zone_air",
            "row_index": layout["internal_air_temperature_index"],
            "equation_reference": "38",
            "row_kind": "zone_air_balance",
            "coefficient_by_index": {layout["internal_air_temperature_index"]: 1.0},
            "rhs_value": 20.0,
        },
    )
    assert isinstance(zone_row, MatrixAssemblyRowSpec)
    assert zone_row.row_kind == "zone_air_balance"

    element_row = build_element_balance_row_scaffold_39_to_42(
        layout,
        {
            "row_id": "wall_ext",
            "row_index": 0,
            "equation_reference": "41",
            "row_kind": "element_external_surface",
            "coefficient_by_index": {0: 2.0, 2: -1.0},
            "rhs_value": 4.0,
        },
    )
    assert element_row.equation_reference == "41"

    with pytest.raises(ValueError):
        build_zone_air_balance_row_scaffold_38(layout, {**zone_row.__dict__, "equation_reference": "39"})
    with pytest.raises(ValueError):
        build_element_balance_row_scaffold_39_to_42(layout, {**element_row.__dict__, "row_kind": "element_internal_node"})


def test_assemble_matrix_from_row_specs_inserts_coefficients_and_rhs():
    layout = _layout()
    assembly = assemble_matrix_from_row_specs_37(
        layout,
        [
            {
                "row_id": "external_surface_wall",
                "row_index": 0,
                "equation_reference": "41",
                "row_kind": "element_external_surface",
                "coefficient_by_index": {0: 2.0, 2: -1.0},
                "rhs_value": 4.0,
            },
            {
                "row_id": "zone_air",
                "row_index": layout["internal_air_temperature_index"],
                "equation_reference": "38",
                "row_kind": "zone_air_balance",
                "coefficient_by_index": {layout["internal_air_temperature_index"]: 5.0, 4: -3.0},
                "rhs_value": 10.0,
            },
        ],
    )
    assert assembly["matrix_a"][0][0] == 2.0
    assert assembly["matrix_a"][0][2] == -1.0
    assert assembly["vector_b"][0] == 4.0
    assert assembly["vector_b"][layout["internal_air_temperature_index"]] == 10.0
    assert assembly["inserted_row_count"] == 2
    assert assembly["complete_square_system_rows_inserted"] is False


def test_assemble_matrix_rejects_duplicate_and_out_of_range_rows():
    layout = _layout()
    row = {
        "row_id": "r0",
        "row_index": 0,
        "equation_reference": "41",
        "row_kind": "element_external_surface",
        "coefficient_by_index": {0: 1.0},
        "rhs_value": 0.0,
    }
    with pytest.raises(ValueError):
        assemble_matrix_from_row_specs_37(layout, [row, {**row, "row_id": "r0_duplicate"}])
    with pytest.raises(ValueError):
        assemble_matrix_from_row_specs_37(layout, [{**row, "row_index": 999}])
    with pytest.raises(ValueError):
        assemble_matrix_from_row_specs_37(layout, [{**row, "coefficient_by_index": {999: 1.0}}])


def test_require_all_rows_gate_blocks_partial_assembly():
    layout = _layout()
    with pytest.raises(ValueError):
        assemble_matrix_from_row_specs_37(layout, [], require_all_rows=True)


def test_validate_matrix_assembly_scaffold_reports_missing_rows():
    layout = _layout()
    assembly = assemble_matrix_from_row_specs_37(layout, [])
    status = validate_matrix_assembly_scaffold_37(assembly)
    assert status["valid"] is True
    assert status["complete_square_system_rows_inserted"] is False
    assert len(status["missing_row_indices"]) == layout["state_vector_length"]
    assert validate_matrix_assembly_scaffold_37(assembly, require_all_rows=True)["valid"] is False


def test_complete_row_container_is_marked_complete_but_not_a_solved_model():
    layout = build_state_vector_layout_37([{"element_id": "wall", "node_count": 2}])
    rows = [
        {"row_id": "r0", "row_index": 0, "equation_reference": "41", "row_kind": "element_external_surface", "coefficient_by_index": {0: 1.0}, "rhs_value": 1.0},
        {"row_id": "r1", "row_index": 1, "equation_reference": "39", "row_kind": "element_internal_surface", "coefficient_by_index": {1: 1.0}, "rhs_value": 2.0},
        {"row_id": "r2", "row_index": 2, "equation_reference": "38", "row_kind": "zone_air_balance", "coefficient_by_index": {2: 1.0}, "rhs_value": 3.0},
    ]
    assembly = assemble_matrix_from_row_specs_37(layout, rows, require_all_rows=True)
    status = validate_matrix_assembly_scaffold_37(assembly, require_all_rows=True)
    assert status["valid"] is True
    assert status["complete_square_system_rows_inserted"] is True
    assert "blocked" in status["blocker"]


def test_summary_uses_example_block_and_keeps_solver_blocked():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    block = example["hourly_solver_matrix_assembly_scaffold_clause_6_5_6_2_6_5_6_3"]
    summary = summarize_hourly_solver_matrix_assembly_scaffold_6_5_6_2_6_5_6_3(block)
    assert summary["package_version"] == "v0.47_hourly_solver_matrix_assembly_scaffold_clause_6_5_6_2_6_5_6_3"
    assert summary["state_vector_length"] == 8
    assert summary["inserted_row_count"] == 2
    assert summary["complete_square_system_rows_inserted"] is False
    assert summary["release_gate"] == "matrix_assembly_scaffold_only_no_hourly_temperature_or_load_solution_no_clause_7_2_verification"


def test_summary_can_include_matrix_values():
    summary = summarize_hourly_solver_matrix_assembly_scaffold_6_5_6_2_6_5_6_3(
        {
            "element_node_specs": [{"element_id": "wall", "node_count": 2}],
            "row_specs": [],
            "include_matrix_values": True,
        }
    )
    assert "matrix_a" in summary
    assert "vector_b" in summary
    assert summary["matrix_a"] == [[0.0, 0.0, 0.0], [0.0, 0.0, 0.0], [0.0, 0.0, 0.0]]


def test_write_hourly_matrix_assembly_scaffold_report_files(tmp_path: Path):
    summary = summarize_hourly_solver_matrix_assembly_scaffold_6_5_6_2_6_5_6_3(
        {"element_node_specs": [{"element_id": "wall", "node_count": 2}], "row_specs": []}
    )
    paths = write_hourly_matrix_assembly_scaffold_report_files(summary, tmp_path, "matrix_scaffold")
    assert Path(paths["json_report_path"]).exists()
    assert Path(paths["markdown_report_path"]).exists()
    data = json.loads(Path(paths["json_report_path"]).read_text(encoding="utf-8"))
    assert data["state_vector_length"] == 3
