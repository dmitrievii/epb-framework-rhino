from __future__ import annotations

import copy
import json
from pathlib import Path

import pytest

from standard_core.hourly_load_control_iteration import (
    build_load_control_trial_solution_6_5_5,
    iterate_hourly_load_control_step_6_5_5,
    load_hourly_load_control_iteration_metadata,
    set_combined_load_in_full_matrix_input_6_5_5,
    summarize_hourly_solver_load_control_iteration_6_5_5,
    validate_load_control_iteration_records_6_5_5,
    write_hourly_load_control_iteration_report_files,
)

ROOT = Path(__file__).resolve().parents[1]


def _base_dynamic_case() -> dict:
    data = json.loads((ROOT / "examples" / "minimal_case_example.json").read_text(encoding="utf-8"))
    return data["hourly_solver_dynamic_previous_state_matrix_reassembly_clause_6_5_6"]


def _base_step() -> dict:
    dynamic = _base_dynamic_case()
    step = copy.deepcopy(dynamic["hourly_assembly_steps"][0])
    step.update(
        {
            "heating_setpoint_c": 18.0,
            "cooling_setpoint_c": 26.0,
            "available_heating_power_w": 500.0,
            "available_cooling_power_w": -500.0,
            "useful_floor_area_m2": 50.0,
            "fallback_specific_load_w_m2": 10.0,
        }
    )
    return step


def _previous_state() -> list[float]:
    return _base_dynamic_case()["initial_previous_state_vector_c"]


def test_load_hourly_load_control_iteration_metadata() -> None:
    metadata = load_hourly_load_control_iteration_metadata()
    assert metadata["package_version"].startswith("v0.59")
    assert metadata["clause"] == "6.5.5"


def test_set_combined_load_in_full_matrix_input_6_5_5_sets_zone_and_common_terms() -> None:
    full_matrix_input = _base_step()["full_matrix_assembly_input"]
    updated = set_combined_load_in_full_matrix_input_6_5_5(full_matrix_input, 123.0)
    assert updated["zone_air_input"]["heating_cooling_load_w"] == 123.0
    assert updated["common_terms"]["heating_cooling_load_w"] == 123.0
    assert full_matrix_input["zone_air_input"]["heating_cooling_load_w"] != 123.0


def test_build_load_control_trial_solution_6_5_5_free_floating() -> None:
    trial = build_load_control_trial_solution_6_5_5(_base_step(), _previous_state(), 0.0)
    assert trial["trial_mode"] == "free_floating"
    assert trial["trial_ready_for_load_control"] is True
    assert isinstance(trial["trial_operative_temperature_c"], float)


def test_iterate_hourly_load_control_step_6_5_5_free_floating_branch() -> None:
    step = _base_step()
    step["heating_setpoint_c"] = 16.0
    result = iterate_hourly_load_control_step_6_5_5(step, _previous_state())
    assert result["branch"] == "free_floating_within_setpoints"
    assert result["combined_heating_cooling_load_w"] == 0.0
    assert result["load_split"] == {"heating_load_w": 0.0, "cooling_load_w": 0.0}


def test_iterate_hourly_load_control_step_6_5_5_sufficient_heating_branch() -> None:
    step = _base_step()
    step["heating_setpoint_c"] = 18.0
    step["available_heating_power_w"] = 1000.0
    result = iterate_hourly_load_control_step_6_5_5(step, _previous_state())
    assert result["branch"] == "sufficient_power"
    assert result["combined_heating_cooling_load_w"] > 0.0
    assert result["load_split"]["heating_load_w"] == pytest.approx(result["combined_heating_cooling_load_w"])
    assert result["actual_operative_temperature_c"] == pytest.approx(18.0, abs=1.0e-8)


def test_iterate_hourly_load_control_step_6_5_5_insufficient_cooling_branch() -> None:
    step = _base_step()
    step["heating_setpoint_c"] = 15.0
    step["cooling_setpoint_c"] = 16.0
    step["available_cooling_power_w"] = -100.0
    result = iterate_hourly_load_control_step_6_5_5(step, _previous_state())
    assert result["branch"] == "insufficient_power"
    assert result["combined_heating_cooling_load_w"] == -100.0
    assert result["load_split"]["cooling_load_w"] == 100.0
    assert result["actual_operative_temperature_c"] > 16.0


def test_iterate_hourly_load_control_step_6_5_5_rejects_invalid_setpoint_band() -> None:
    step = _base_step()
    step["heating_setpoint_c"] = 27.0
    step["cooling_setpoint_c"] = 26.0
    with pytest.raises(ValueError):
        iterate_hourly_load_control_step_6_5_5(step, _previous_state())


def test_validate_load_control_iteration_records_6_5_5() -> None:
    step = _base_step()
    result = iterate_hourly_load_control_step_6_5_5(step, _previous_state())
    validation = validate_load_control_iteration_records_6_5_5([result])
    assert validation["valid"] is True
    assert validation["record_count"] == 1


def test_validate_load_control_iteration_records_6_5_5_detects_gap() -> None:
    step = _base_step()
    result_0 = iterate_hourly_load_control_step_6_5_5(step, _previous_state())
    result_2 = copy.deepcopy(result_0)
    result_2["time_index"] = 2
    validation = validate_load_control_iteration_records_6_5_5([result_0, result_2])
    assert validation["valid"] is False
    assert validation["contiguous_time_indices"] is False


def test_summarize_hourly_solver_load_control_iteration_6_5_5_two_steps() -> None:
    step0 = _base_step()
    step1 = copy.deepcopy(_base_step())
    step1["time_index"] = 1
    step1["timestamp"] = "2026-01-01T01:00:00"
    step1["heating_setpoint_c"] = 16.0
    summary = summarize_hourly_solver_load_control_iteration_6_5_5(
        {
            "initial_previous_state_vector_c": _previous_state(),
            "hourly_load_control_steps": [step0, step1],
            "residual_tolerance": 1.0e-7,
            "pivot_tolerance": 1.0e-12,
        }
    )
    assert summary["time_step_count"] == 2
    assert summary["load_control_iteration_complete"] is True
    assert len(summary["heating_load_series_w"]) == 2
    assert summary["full_iso52016_hourly_model"] is False


def test_summarize_hourly_solver_load_control_iteration_6_5_5_rejects_empty_steps() -> None:
    with pytest.raises(ValueError):
        summarize_hourly_solver_load_control_iteration_6_5_5(
            {"initial_previous_state_vector_c": _previous_state(), "hourly_load_control_steps": []}
        )


def test_write_hourly_load_control_iteration_report_files(tmp_path: Path) -> None:
    summary = summarize_hourly_solver_load_control_iteration_6_5_5(
        {"initial_previous_state_vector_c": _previous_state(), "hourly_load_control_steps": [_base_step()]}
    )
    paths = write_hourly_load_control_iteration_report_files(summary, tmp_path, "load_control_case")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    assert "Clause 6.5.5" in Path(paths["markdown"]).read_text(encoding="utf-8")
