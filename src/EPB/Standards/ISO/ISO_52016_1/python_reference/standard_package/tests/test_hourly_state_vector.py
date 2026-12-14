from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.hourly_state_vector import (
    HourlyElementNodeSpec,
    StateVectorIndexEntry,
    build_node_index_entries_37,
    build_state_vector_layout_37,
    get_state_vector_entry_index_37,
    load_hourly_state_vector_metadata,
    summarize_hourly_solver_state_vector_and_node_indexing_6_5_6_1,
    validate_state_vector_layout_37,
    write_hourly_state_vector_report_files,
)


def test_load_hourly_state_vector_metadata():
    data = load_hourly_state_vector_metadata()
    assert data["package_version"] == "v0.46_hourly_solver_state_vector_and_node_indexing_clause_6_5_6_1"
    assert data["clause"] == "6.5.6.1"
    assert data["equation"] == "37"
    assert data["index_base"] == "zero_based_python_indexing"


def test_build_node_index_entries_uses_node_major_order_and_air_last():
    entries = build_node_index_entries_37(
        [
            {"element_id": "wall_south", "node_count": 3},
            {"element_id": "window_south", "node_count": 2, "element_type": "window"},
        ],
        zone_id="ztc_1",
    )
    assert all(isinstance(entry, StateVectorIndexEntry) for entry in entries)
    assert [(entry.index, entry.element_id, entry.node_number) for entry in entries[:-1]] == [
        (0, "wall_south", 1),
        (1, "window_south", 1),
        (2, "wall_south", 2),
        (3, "window_south", 2),
        (4, "wall_south", 3),
    ]
    assert entries[-1].variable_kind == "internal_air_temperature"
    assert entries[-1].index == 5


def test_build_state_vector_layout_reports_square_matrix_shape():
    layout = build_state_vector_layout_37(
        [
            HourlyElementNodeSpec(element_id="wall", node_count=4),
            HourlyElementNodeSpec(element_id="door", node_count=2, element_type="door"),
        ],
        zone_id="ztc_demo",
    )
    assert layout["state_vector_length"] == 7
    assert layout["matrix_required_shape"] == [7, 7]
    assert layout["internal_air_temperature_index"] == 6
    assert layout["node_numbering_rule"] == "construction-element nodes are numbered from outside to inside"


def test_get_state_vector_entry_index_returns_expected_indices():
    layout = build_state_vector_layout_37(
        [
            {"element_id": "wall", "node_count": 3},
            {"element_id": "window", "node_count": 2},
        ]
    )
    assert get_state_vector_entry_index_37(layout, {"element_id": "window", "node_number": 2}) == 3
    assert get_state_vector_entry_index_37(layout, {"variable_kind": "internal_air_temperature"}) == 5
    with pytest.raises(ValueError):
        get_state_vector_entry_index_37(layout, {"element_id": "window", "node_number": 3})


def test_validate_state_vector_layout_detects_consistency():
    layout = build_state_vector_layout_37([{"element_id": "wall", "node_count": 2}])
    status = validate_state_vector_layout_37(layout)
    assert status["valid"] is True
    assert status["indices_are_contiguous_zero_based"] is True
    assert status["internal_air_temperature_is_last"] is True
    broken = dict(layout)
    broken["matrix_required_shape"] = [2, 3]
    assert validate_state_vector_layout_37(broken)["valid"] is False


def test_invalid_state_vector_inputs_are_rejected():
    with pytest.raises(ValueError):
        build_state_vector_layout_37([])
    with pytest.raises(ValueError):
        build_state_vector_layout_37([{"element_id": "wall", "node_count": 1}])
    with pytest.raises(ValueError):
        build_state_vector_layout_37([{"element_id": "wall", "node_count": 2}, {"element_id": "wall", "node_count": 2}])
    with pytest.raises(ValueError):
        build_state_vector_layout_37([{"element_id": "wall", "node_count": 2}], include_internal_air_temperature=False)


def test_summary_uses_example_block_and_keeps_solver_blocked():
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    block = example["hourly_solver_state_vector_and_node_indexing_clause_6_5_6_1"]
    summary = summarize_hourly_solver_state_vector_and_node_indexing_6_5_6_1(block)
    assert summary["package_version"] == "v0.46_hourly_solver_state_vector_and_node_indexing_clause_6_5_6_1"
    assert summary["state_vector_length"] == 8
    assert summary["matrix_required_shape"] == [8, 8]
    assert summary["validation"]["valid"] is True
    assert summary["release_gate"] == "indexing_only_no_matrix_a_or_vector_b_assembly_no_hourly_solution"


def test_summary_can_hide_entries():
    summary = summarize_hourly_solver_state_vector_and_node_indexing_6_5_6_1(
        {"element_node_specs": [{"element_id": "wall", "node_count": 2}], "include_entries": False}
    )
    assert summary["state_vector_length"] == 3
    assert "entries" not in summary


def test_write_hourly_state_vector_report_files(tmp_path: Path):
    summary = summarize_hourly_solver_state_vector_and_node_indexing_6_5_6_1(
        {"element_node_specs": [{"element_id": "wall", "node_count": 2}]}
    )
    paths = write_hourly_state_vector_report_files(summary, tmp_path, "state_vector")
    assert Path(paths["json_report_path"]).exists()
    assert Path(paths["markdown_report_path"]).exists()
    data = json.loads(Path(paths["json_report_path"]).read_text(encoding="utf-8"))
    assert data["state_vector_length"] == 3
