from __future__ import annotations

import copy
import json
from pathlib import Path

import pytest

from standard_core.hourly_dynamic_previous_state_reassembly import (
    build_dynamic_reassembled_hourly_step_6_5_6,
    build_previous_state_temperature_lookup_37,
    inject_previous_state_vector_into_full_matrix_input_37,
    load_hourly_dynamic_previous_state_reassembly_metadata,
    summarize_hourly_solver_dynamic_previous_state_matrix_reassembly_6_5_6,
    validate_dynamic_reassembly_step_records_6_5_6,
    write_hourly_dynamic_previous_state_reassembly_report_files,
)
from standard_core.hourly_state_vector import build_state_vector_layout_37


def _full_matrix_input() -> dict:
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    return copy.deepcopy(example["hourly_solver_full_matrix_assembly_clause_6_5_6"])


def _layout() -> dict:
    data = _full_matrix_input()
    return build_state_vector_layout_37(data["element_node_specs"], zone_id=data["zone_id"])


def _previous_vector() -> list[float]:
    return [11.0, 12.0, 13.0, 14.0, 15.0, 21.0]


def _reassembly_input() -> dict:
    base = _full_matrix_input()
    return {
        "initial_previous_state_vector_c": _previous_vector(),
        "solve_reassembled_system": True,
        "residual_tolerance": 1e-7,
        "pivot_tolerance": 1e-12,
        "hourly_assembly_steps": [
            {
                "time_index": 0,
                "timestamp": "2026-01-01T00:00:00",
                "full_matrix_assembly_input": copy.deepcopy(base),
                "element_surface_areas_m2": base["radiative_surfaces"],
                "combined_heating_cooling_load_w": base["zone_air_input"]["heating_cooling_load_w"],
            },
            {
                "time_index": 1,
                "timestamp": "2026-01-01T01:00:00",
                "full_matrix_assembly_input": copy.deepcopy(base),
                "element_surface_areas_m2": base["radiative_surfaces"],
                "combined_heating_cooling_load_w": base["zone_air_input"]["heating_cooling_load_w"],
            },
        ],
    }


def test_load_hourly_dynamic_previous_state_reassembly_metadata():
    metadata = load_hourly_dynamic_previous_state_reassembly_metadata()
    assert metadata["package_version"].startswith("v0.58")
    assert metadata["clause"] == "6.5.6"


def test_build_previous_state_temperature_lookup_37():
    lookup = build_previous_state_temperature_lookup_37(_layout(), _previous_vector())
    assert lookup["state_vector_length"] == 6
    assert lookup["internal_air_temperature_previous_c"] == 21.0
    assert lookup["element_node_previous_temperatures_c"]["wall_1::1"] == 11.0
    assert lookup["element_node_previous_temperatures_c"]["wall_1::3"] == 15.0


def test_build_previous_state_temperature_lookup_rejects_wrong_length():
    with pytest.raises(ValueError):
        build_previous_state_temperature_lookup_37(_layout(), [1.0])


def test_inject_previous_state_vector_into_full_matrix_input_37_updates_all_previous_terms():
    injected = inject_previous_state_vector_into_full_matrix_input_37(_full_matrix_input(), _previous_vector())
    updated = injected["updated_full_matrix_input"]
    assert injected["previous_state_injected"] is True
    assert updated["zone_air_input"]["previous_internal_air_temperature_c"] == 21.0
    assert updated["element_row_inputs"][0]["external_surface"]["previous_external_surface_temperature_c"] == 11.0
    assert updated["element_row_inputs"][0]["inside_nodes"][0]["previous_inside_node_temperature_c"] == 13.0
    assert updated["element_row_inputs"][0]["internal_surface"]["previous_internal_surface_temperature_c"] == 15.0
    assert updated["element_row_inputs"][1]["internal_surface"]["previous_internal_surface_temperature_c"] == 14.0
    assert updated["include_matrix_values"] is True


def test_inject_previous_state_vector_rejects_missing_inside_node():
    data = _full_matrix_input()
    data["element_row_inputs"][0]["inside_nodes"] = []
    with pytest.raises(ValueError):
        inject_previous_state_vector_into_full_matrix_input_37(data, _previous_vector())


def test_build_dynamic_reassembled_hourly_step_6_5_6_solves_and_carries_state():
    step = _reassembly_input()["hourly_assembly_steps"][0]
    record = build_dynamic_reassembled_hourly_step_6_5_6(step, _previous_vector(), residual_tolerance=1e-7)
    assert record["matrix_reassembled_from_previous_state"] is True
    assert record["solution_summary"]["linear_solution_validation"]["valid"] is True
    assert record["ready_for_next_hour_reassembly"] is True
    assert len(record["next_previous_state_vector_c"]) == 6
    assert record["single_step_result_summary"]["ready_for_single_step_temperature_reporting"] is True


def test_validate_dynamic_reassembly_step_records_6_5_6():
    step = _reassembly_input()["hourly_assembly_steps"][0]
    record = build_dynamic_reassembled_hourly_step_6_5_6(step, _previous_vector(), residual_tolerance=1e-7)
    validation = validate_dynamic_reassembly_step_records_6_5_6([record])
    assert validation["valid"] is True
    assert validation["record_count"] == 1


def test_validate_dynamic_reassembly_step_records_detects_gap():
    records = [
        {"time_index": 0, "matrix_reassembled_from_previous_state": True, "ready_for_next_hour_reassembly": True},
        {"time_index": 2, "matrix_reassembled_from_previous_state": True, "ready_for_next_hour_reassembly": True},
    ]
    validation = validate_dynamic_reassembly_step_records_6_5_6(records)
    assert validation["valid"] is False
    assert validation["contiguous_time_indices"] is False


def test_summarize_hourly_solver_dynamic_previous_state_matrix_reassembly_6_5_6():
    summary = summarize_hourly_solver_dynamic_previous_state_matrix_reassembly_6_5_6(_reassembly_input())
    assert summary["time_step_count"] == 2
    assert summary["matrix_reassembled_from_previous_state"] is True
    assert summary["solved_reassembled_system_each_step"] is True
    assert summary["load_control_iteration_complete"] is False
    assert summary["clause_7_2_verified"] is False
    assert len(summary["internal_air_temperature_series_c"]) == 2


def test_summarize_rejects_empty_steps():
    with pytest.raises(ValueError):
        summarize_hourly_solver_dynamic_previous_state_matrix_reassembly_6_5_6({"initial_previous_state_vector_c": _previous_vector(), "hourly_assembly_steps": []})


def test_write_hourly_dynamic_previous_state_reassembly_report_files(tmp_path):
    summary = summarize_hourly_solver_dynamic_previous_state_matrix_reassembly_6_5_6(_reassembly_input())
    paths = write_hourly_dynamic_previous_state_reassembly_report_files(summary, tmp_path, "case")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    assert "dynamic previous-state" in Path(paths["markdown"]).read_text(encoding="utf-8")
