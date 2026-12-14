from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.hourly_time_loop_scaffold import (
    build_hourly_time_loop_step_record_6_5,
    compare_previous_state_vector_to_expected_c,
    extract_solution_vector_for_time_loop_step_37,
    load_hourly_time_loop_scaffold_metadata,
    summarize_hourly_solver_time_loop_scaffold_6_5_4_6_5_5_6_5_6,
    validate_hourly_time_loop_scaffold_records,
    write_hourly_time_loop_scaffold_report_files,
)


def _single_step_input() -> dict:
    root = Path(__file__).resolve().parents[1]
    example = json.loads((root / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    return example["hourly_solver_single_step_result_extraction_clause_6_5_5_6_5_6"]


def _time_loop_input() -> dict:
    step0 = _single_step_input()
    step1 = json.loads(json.dumps(step0))
    step1["state_vector_temperatures_c"] = [value + 0.5 for value in step0["state_vector_temperatures_c"]]
    return {
        "previous_state_tolerance_c": 0.0,
        "hourly_steps": [
            {
                "time_index": 0,
                "timestamp": "2026-01-01T00:00:00",
                "single_step_result_extraction_input": step0,
            },
            {
                "time_index": 1,
                "timestamp": "2026-01-01T01:00:00",
                "previous_state_vector_c": step0["state_vector_temperatures_c"],
                "single_step_result_extraction_input": step1,
            },
        ],
    }


def test_load_hourly_time_loop_scaffold_metadata():
    metadata = load_hourly_time_loop_scaffold_metadata()
    assert metadata["package_version"].startswith("v0.57")
    assert "6.5.4" in metadata["clauses"]


def test_extract_solution_vector_for_time_loop_step_37_prefers_solution_vector():
    assert extract_solution_vector_for_time_loop_step_37({"solution_vector_c": [20.0]}) == [20.0]


def test_extract_solution_vector_accepts_nested_single_step_input():
    step = {"single_step_result_extraction_input": _single_step_input()}
    vector = extract_solution_vector_for_time_loop_step_37(step)
    assert vector == _single_step_input()["state_vector_temperatures_c"]


def test_extract_solution_vector_rejects_missing_vector():
    with pytest.raises(ValueError):
        extract_solution_vector_for_time_loop_step_37({"time_index": 0})


def test_compare_previous_state_vector_to_expected_c_detects_match():
    check = compare_previous_state_vector_to_expected_c([20.0, 21.0], [20.0, 21.0], 0.0)
    assert check["checked"] is True
    assert check["matches_expected_previous_state"] is True
    assert check["max_abs_difference_c"] == 0.0


def test_compare_previous_state_vector_to_expected_c_detects_mismatch():
    check = compare_previous_state_vector_to_expected_c([20.2], [20.0], 0.1)
    assert check["checked"] is True
    assert check["matches_expected_previous_state"] is False
    assert check["max_abs_difference_c"] > 0.1


def test_compare_previous_state_vector_to_expected_c_allows_missing_first_hour():
    check = compare_previous_state_vector_to_expected_c(None, None, 0.0)
    assert check["checked"] is False
    assert check["matches_expected_previous_state"] is None


def test_build_hourly_time_loop_step_record_6_5():
    step_input = {
        "time_index": 0,
        "timestamp": "2026-01-01T00:00:00",
        "single_step_result_extraction_input": _single_step_input(),
    }
    record = build_hourly_time_loop_step_record_6_5(step_input, None, 0.0)
    assert record["ready_for_state_carry_forward"] is True
    assert record["time_index"] == 0
    assert record["single_step_summary"]["ready_for_single_step_temperature_reporting"] is True


def test_build_hourly_time_loop_step_record_rejects_non_integer_time_index():
    with pytest.raises(ValueError):
        build_hourly_time_loop_step_record_6_5({"time_index": "0"}, None, 0.0)


def test_validate_hourly_time_loop_scaffold_records():
    record = {
        "time_index": 0,
        "previous_state_carry_forward_check": {"checked": False, "matches_expected_previous_state": None},
    }
    validation = validate_hourly_time_loop_scaffold_records([record])
    assert validation["valid"] is True
    assert validation["record_count"] == 1


def test_validate_hourly_time_loop_scaffold_records_detects_gap():
    records = [
        {"time_index": 0, "previous_state_carry_forward_check": {"checked": False}},
        {"time_index": 2, "previous_state_carry_forward_check": {"checked": False}},
    ]
    validation = validate_hourly_time_loop_scaffold_records(records)
    assert validation["valid"] is False
    assert validation["contiguous_time_indices"] is False


def test_summarize_hourly_solver_time_loop_scaffold_uses_two_hours_and_carry_forward():
    summary = summarize_hourly_solver_time_loop_scaffold_6_5_4_6_5_5_6_5_6(_time_loop_input())
    assert summary["time_step_count"] == 2
    assert summary["complete_hourly_time_loop_scaffold"] is True
    assert summary["full_hourly_thermal_model"] is False
    assert summary["load_control_iteration_complete"] is False
    assert summary["hourly_records"][1]["previous_state_carry_forward_check"]["matches_expected_previous_state"] is True
    assert len(summary["operative_temperature_series_c"]) == 2


def test_summarize_hourly_solver_time_loop_scaffold_detects_failed_carry_forward():
    data = _time_loop_input()
    data["hourly_steps"][1]["previous_state_vector_c"] = [999.0] * len(data["hourly_steps"][1]["previous_state_vector_c"])
    summary = summarize_hourly_solver_time_loop_scaffold_6_5_4_6_5_5_6_5_6(data)
    assert summary["time_loop_validation"]["valid"] is False
    assert summary["complete_hourly_time_loop_scaffold"] is False


def test_summarize_hourly_solver_time_loop_scaffold_rejects_empty_steps():
    with pytest.raises(ValueError):
        summarize_hourly_solver_time_loop_scaffold_6_5_4_6_5_5_6_5_6({"hourly_steps": []})


def test_write_hourly_time_loop_scaffold_report_files(tmp_path):
    summary = summarize_hourly_solver_time_loop_scaffold_6_5_4_6_5_5_6_5_6(_time_loop_input())
    paths = write_hourly_time_loop_scaffold_report_files(summary, tmp_path, "case")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    assert Path(paths["json"]).read_text(encoding="utf-8")
    assert "time-loop scaffold" in Path(paths["markdown"]).read_text(encoding="utf-8")
