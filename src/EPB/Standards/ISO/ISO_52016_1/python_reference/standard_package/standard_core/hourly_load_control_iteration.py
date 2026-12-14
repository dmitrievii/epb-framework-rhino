"""Load-control iteration around the ISO 52016-1 Clause 6.5.6 hourly solver."""

from __future__ import annotations

import copy
import json
import math
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_dynamic_previous_state_reassembly import build_dynamic_reassembled_hourly_step_6_5_6
from .hourly_load_control import (
    insufficient_power_load_control_result,
    select_required_operative_setpoint_c,
    split_combined_load_to_heating_cooling_w,
    sufficient_power_load_control_result,
    unrestricted_load_to_setpoint_w,
    upper_trial_load_w,
)

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.59_hourly_solver_load_control_iteration_clause_6_5_5"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause655_hourly_solver_load_control_iteration.json"


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5.2, 6.5.5.3, 6.5.5.4, 6.5.5.5, and 6.5.6
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative procedure implementation using audited solver-support helpers

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object]
            Unit: mixed JSON-compatible input data
            Meaning: Runner-facing input containing initial previous state, ordered hourly load-control steps, set-points, available power, and v0.54-style full matrix assembly inputs.
            Valid range: Must provide explicit inputs; no hidden defaults or national choices are applied.
            Source: examples/minimal_case_example.json or caller.
        step_input:
            Type: dict[str, object]
            Unit: mixed hourly record
            Meaning: One hourly load-control record with a full matrix assembly input, set-points, available power, useful floor area, and element surface areas.
            Valid range: Must contain one v0.54-compatible full_matrix_assembly_input and finite set-point/power values.
            Source: caller.
        full_matrix_input:
            Type: dict[str, object]
            Unit: mixed Matrix A / Vector B coefficient input
            Meaning: Matrix assembly input to be modified with a trial combined heating/cooling load before previous-state injection and solving.
            Valid range: Valid input accepted by summarize_hourly_solver_full_matrix_assembly_6_5_6 through dynamic reassembly helper.
            Source: audited helper outputs or caller.
        previous_state_vector_c:
            Type: sequence[float]
            Unit: °C
            Meaning: Solved state vector from the previous time interval, X(t-Δt), used to assemble all trial solves for the current hour.
            Valid range: Length must match the Equation (37) state-vector layout; finite values only.
            Source: previous solved hour or explicit initial condition.
        combined_heating_cooling_load_w:
            Type: float
            Unit: W
            Meaning: Mode-signed trial, unrestricted, or actual load inserted into the matrix input.
            Valid range: finite number; positive heating, negative cooling, zero free-floating.
            Source: Clause 6.5.5.2 load-control procedure.
        residual_tolerance:
            Type: float
            Unit: row residual units
            Meaning: Maximum absolute residual tolerance for the nested Equation (37) linear solve validation.
            Valid range: >= 0.
            Source: caller.
        pivot_tolerance:
            Type: float
            Unit: matrix coefficient units
            Meaning: Pivot tolerance for nested linear-system solution.
            Valid range: > 0.
            Source: caller.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory for generated report files.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: File stem used for JSON and Markdown report files.
            Valid range: Non-empty filename-compatible string.
            Source: caller.
        summary:
            Type: dict[str, object]
            Unit: mixed summary data
            Meaning: Summary returned by summarize_hourly_solver_load_control_iteration_6_5_5.
            Valid range: Mapping returned by this module.
            Source: this module.

    Returns:
        Type: {returns}
        Unit: W, °C, state-vector temperatures, validation flags, or report paths depending on function
        Meaning: Trial matrix-solve records, selected load-control branch, actual load split, actual solved temperature state, state carry-forward, or written report paths.

    Assumptions:
        - Each trial solve uses the same previous state vector for the current time interval.
        - Heating/cooling response between free-floating and upper trial is treated by the linear interpolation already implemented for Equation (27).
        - Final state carry-forward uses the free-floating, unrestricted, or available-power trial state according to the active Clause 6.5.5.2 branch.

    Sign convention:
        - Combined heating/cooling load is positive for heating and negative for cooling.
        - Reported cooling load is a positive magnitude after Equation (34) split.
        - Linear residuals inherited from nested solver use A × X − B.

    Unit convention:
        - Loads are W.
        - Temperatures are °C.
        - Useful floor area is m² and fallback trial-load density is W/m².

    Applicability:
        - Applies to one-zone hourly load-control iteration after Matrix A / Vector B assembly and linear-solution helpers exist.
        - Suitable for controlled multi-hour runs where the final actual state vector is carried to the next hour.

    Limitations:
        - Does not perform annual/monthly energy-need postprocessing.
        - Does not make Clause 7.2 verification cases runnable.
        - Does not check external EPB input-source compliance.

    Raises:
        ValueError: If required input values, set-point ordering, available-power signs, trial solves, or report inputs are invalid.
        OSError: If report file writing fails for filesystem reasons.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _as_list(value: Any, name: str) -> list[Any]:
    if not isinstance(value, list):
        raise ValueError(f"{name} must be a list")
    return value


def _finite_float(value: Any, name: str) -> float:
    if not isinstance(value, (int, float)) or isinstance(value, bool):
        raise ValueError(f"{name} must be a finite numeric value")
    result = float(value)
    if not math.isfinite(result):
        raise ValueError(f"{name} must be finite")
    return result


def _finite_vector(value: Any, name: str) -> list[float]:
    if isinstance(value, (str, bytes)) or not isinstance(value, Sequence):
        raise ValueError(f"{name} must be a numeric sequence")
    return [_finite_float(item, f"{name}[{index}]") for index, item in enumerate(value)]


def _operative_temperature_from_trial(trial_record: Mapping[str, Any]) -> float:
    result = _as_mapping(trial_record.get("single_step_result_summary"), "trial_record.single_step_result_summary")
    operative = _as_mapping(result.get("operative_temperature"), "single_step_result_summary.operative_temperature")
    return _finite_float(operative.get("operative_temperature_c"), "operative_temperature_c")


def _solution_vector_from_trial(trial_record: Mapping[str, Any]) -> list[float]:
    solution = _as_mapping(trial_record.get("solution_summary"), "trial_record.solution_summary")
    return _finite_vector(solution.get("solution_vector_c"), "solution_summary.solution_vector_c")


def _load_mode_from_combined(combined_load_w: float) -> str:
    if combined_load_w > 0.0:
        return "heating"
    if combined_load_w < 0.0:
        return "cooling"
    return "free_floating"


def load_hourly_load_control_iteration_metadata() -> dict[str, Any]:
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in load-control iteration metadata")
    return data


load_hourly_load_control_iteration_metadata.__doc__ = _doc(
    "Load concise metadata for the Clause 6.5.5 hourly solver load-control iteration module.",
    "Clause 6.5.5 load-control iteration metadata",
    "ISO52016_PROC_6_5_5_LOAD_CONTROL_ITERATION_METADATA",
    "Read-only JSON metadata lookup for the load-control iteration release gate.",
    "dict[str, object]",
    "tests/test_hourly_load_control_iteration.py::test_load_hourly_load_control_iteration_metadata",
    "load_hourly_load_control_iteration_metadata()['package_version'].startswith('v0.59')",
    "True",
)


def set_combined_load_in_full_matrix_input_6_5_5(full_matrix_input: Mapping[str, Any], combined_heating_cooling_load_w: float) -> dict[str, Any]:
    source = copy.deepcopy(dict(_as_mapping(full_matrix_input, "full_matrix_input")))
    combined = _finite_float(combined_heating_cooling_load_w, "combined_heating_cooling_load_w")
    zone_air_input = dict(_as_mapping(source.get("zone_air_input"), "full_matrix_input.zone_air_input"))
    zone_air_input["heating_cooling_load_w"] = combined
    source["zone_air_input"] = zone_air_input
    common_terms = dict(_as_mapping(source.get("common_terms", {}), "full_matrix_input.common_terms"))
    common_terms["heating_cooling_load_w"] = combined
    source["common_terms"] = common_terms
    source["include_matrix_values"] = True
    return source


set_combined_load_in_full_matrix_input_6_5_5.__doc__ = _doc(
    "Insert a mode-signed combined heating/cooling load into the zone and element common-term parts of a full matrix input.",
    "Clause 6.5.5.2 trial load insertion for Equation (38) and Equation (39)",
    "ISO52016_PROC_6_5_5_LOAD_INSERTION",
    "full_matrix_input(Phi_HC) = full_matrix_input with zone_air_input.heating_cooling_load_w and common_terms.heating_cooling_load_w set to Phi_HC.",
    "dict[str, object]",
    "tests/test_hourly_load_control_iteration.py::test_set_combined_load_in_full_matrix_input_6_5_5_sets_zone_and_common_terms",
    "set_combined_load_in_full_matrix_input_6_5_5(input_data, 0.0)['zone_air_input']['heating_cooling_load_w']",
    "0.0",
)


def build_load_control_trial_solution_6_5_5(
    step_input: Mapping[str, Any],
    previous_state_vector_c: Sequence[Any],
    combined_heating_cooling_load_w: float,
    *,
    residual_tolerance: float = 1.0e-8,
    pivot_tolerance: float = 1.0e-12,
) -> dict[str, Any]:
    step = _as_mapping(step_input, "step_input")
    time_index = step.get("time_index")
    if not isinstance(time_index, int) or isinstance(time_index, bool):
        raise ValueError("step_input.time_index must be an integer")
    timestamp = step.get("timestamp", f"hour_{time_index}")
    if not isinstance(timestamp, str) or not timestamp:
        raise ValueError("step_input.timestamp must be a non-empty string when provided")
    full_matrix_input = _as_mapping(step.get("full_matrix_assembly_input"), "step_input.full_matrix_assembly_input")
    combined = _finite_float(combined_heating_cooling_load_w, "combined_heating_cooling_load_w")
    trial_full_matrix_input = set_combined_load_in_full_matrix_input_6_5_5(full_matrix_input, combined)
    trial_step: dict[str, Any] = {
        "time_index": time_index,
        "timestamp": timestamp,
        "full_matrix_assembly_input": trial_full_matrix_input,
        "combined_heating_cooling_load_w": combined,
    }
    if "element_surface_areas_m2" in step:
        trial_step["element_surface_areas_m2"] = copy.deepcopy(step["element_surface_areas_m2"])
    elif "radiative_surfaces" in trial_full_matrix_input:
        trial_step["element_surface_areas_m2"] = copy.deepcopy(trial_full_matrix_input["radiative_surfaces"])
    record = build_dynamic_reassembled_hourly_step_6_5_6(
        trial_step,
        previous_state_vector_c,
        solve_reassembled_system=True,
        residual_tolerance=residual_tolerance,
        pivot_tolerance=pivot_tolerance,
    )
    record["trial_combined_heating_cooling_load_w"] = combined
    record["trial_mode"] = _load_mode_from_combined(combined)
    record["trial_operative_temperature_c"] = _operative_temperature_from_trial(record)
    record["trial_ready_for_load_control"] = bool(_as_mapping(record.get("solution_summary"), "solution_summary").get("ready_for_result_extraction"))
    return record


build_load_control_trial_solution_6_5_5.__doc__ = _doc(
    "Solve one load-control trial by inserting a trial load, reassembling Matrix A / Vector B from the previous state, solving Equation (37), and extracting operative temperature.",
    "Clause 6.5.5.2 trial solve using Equation (37)",
    "ISO52016_PROC_6_5_5_LOAD_CONTROL_TRIAL_SOLVE",
    "For a selected Phi_HC: inject X(t-Δt), assemble A(Phi_HC),B(Phi_HC), solve A X = B, then compute theta_op from Equations (35)-(36).",
    "dict[str, object]",
    "tests/test_hourly_load_control_iteration.py::test_build_load_control_trial_solution_6_5_5_free_floating",
    "build_load_control_trial_solution_6_5_5(step, prev, 0.0)['trial_mode']",
    "'free_floating'",
)


def iterate_hourly_load_control_step_6_5_5(
    step_input: Mapping[str, Any],
    previous_state_vector_c: Sequence[Any],
    *,
    residual_tolerance: float = 1.0e-8,
    pivot_tolerance: float = 1.0e-12,
) -> dict[str, Any]:
    step = _as_mapping(step_input, "step_input")
    heating_setpoint_c = _finite_float(step.get("heating_setpoint_c"), "step_input.heating_setpoint_c")
    cooling_setpoint_c = _finite_float(step.get("cooling_setpoint_c"), "step_input.cooling_setpoint_c")
    available_heating_power_w = _finite_float(step.get("available_heating_power_w"), "step_input.available_heating_power_w")
    available_cooling_power_w = _finite_float(step.get("available_cooling_power_w"), "step_input.available_cooling_power_w")
    useful_floor_area_m2 = _finite_float(step.get("useful_floor_area_m2"), "step_input.useful_floor_area_m2")
    if useful_floor_area_m2 < 0.0:
        raise ValueError("step_input.useful_floor_area_m2 must be non-negative")
    fallback_specific_load_w_m2 = _finite_float(step.get("fallback_specific_load_w_m2", 10.0), "step_input.fallback_specific_load_w_m2")
    if fallback_specific_load_w_m2 < 0.0:
        raise ValueError("step_input.fallback_specific_load_w_m2 must be non-negative")
    residual_tolerance = _finite_float(residual_tolerance, "residual_tolerance")
    pivot_tolerance = _finite_float(pivot_tolerance, "pivot_tolerance")
    if residual_tolerance < 0.0:
        raise ValueError("residual_tolerance must be non-negative")
    if pivot_tolerance <= 0.0:
        raise ValueError("pivot_tolerance must be positive")

    free_trial = build_load_control_trial_solution_6_5_5(
        step,
        previous_state_vector_c,
        0.0,
        residual_tolerance=residual_tolerance,
        pivot_tolerance=pivot_tolerance,
    )
    free_operative_c = _finite_float(free_trial["trial_operative_temperature_c"], "free_trial.trial_operative_temperature_c")
    setpoint_selection = select_required_operative_setpoint_c(free_operative_c, heating_setpoint_c, cooling_setpoint_c)

    if not setpoint_selection["equation_25_applies"]:
        actual_combined_load_w = 0.0
        actual_trial = free_trial
        branch = "free_floating_within_setpoints"
        upper_trial = None
        unrestricted_load_w = 0.0
        actual_operative_temperature_c = free_operative_c
    else:
        mode = str(setpoint_selection["mode"])
        available_power = available_heating_power_w if mode == "heating" else available_cooling_power_w
        upper_load = upper_trial_load_w(
            mode,
            useful_floor_area_m2,
            available_power_w=available_power,
            fallback_specific_load_w_m2=fallback_specific_load_w_m2,
        )
        upper_trial = build_load_control_trial_solution_6_5_5(
            step,
            previous_state_vector_c,
            upper_load,
            residual_tolerance=residual_tolerance,
            pivot_tolerance=pivot_tolerance,
        )
        upper_operative_c = _finite_float(upper_trial["trial_operative_temperature_c"], "upper_trial.trial_operative_temperature_c")
        unrestricted_load_w = unrestricted_load_to_setpoint_w(
            upper_load,
            _finite_float(setpoint_selection["operative_setpoint_c"], "setpoint_selection.operative_setpoint_c"),
            free_operative_c,
            upper_operative_c,
        )
        sufficient = sufficient_power_load_control_result(
            unrestricted_load_w,
            available_heating_power_w,
            available_cooling_power_w,
            _finite_float(setpoint_selection["operative_setpoint_c"], "setpoint_selection.operative_setpoint_c"),
        )
        if sufficient["equation_28_applies"]:
            branch = "sufficient_power"
            actual_combined_load_w = _finite_float(sufficient["combined_heating_cooling_load_w"], "sufficient.combined_heating_cooling_load_w")
            actual_trial = build_load_control_trial_solution_6_5_5(
                step,
                previous_state_vector_c,
                actual_combined_load_w,
                residual_tolerance=residual_tolerance,
                pivot_tolerance=pivot_tolerance,
            )
            actual_operative_temperature_c = _operative_temperature_from_trial(actual_trial)
        else:
            insufficient = insufficient_power_load_control_result(
                unrestricted_load_w,
                available_heating_power_w,
                available_cooling_power_w,
                upper_operative_c,
            )
            branch = "insufficient_power"
            actual_combined_load_w = _finite_float(insufficient["combined_heating_cooling_load_w"], "insufficient.combined_heating_cooling_load_w")
            # If the limiting power equals the upper-trial load, reuse the solved upper trial; otherwise solve the explicit limiting load.
            if abs(actual_combined_load_w - upper_load) <= 1.0e-12:
                actual_trial = upper_trial
            else:
                actual_trial = build_load_control_trial_solution_6_5_5(
                    step,
                    previous_state_vector_c,
                    actual_combined_load_w,
                    residual_tolerance=residual_tolerance,
                    pivot_tolerance=pivot_tolerance,
                )
            actual_operative_temperature_c = _operative_temperature_from_trial(actual_trial)

    actual_solution_vector = _solution_vector_from_trial(actual_trial)
    load_split = split_combined_load_to_heating_cooling_w(actual_combined_load_w)
    record = {
        "audit_id": "ISO52016_PROC_6_5_5_LOAD_CONTROL_ITERATED_STEP",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "time_index": step.get("time_index"),
        "timestamp": step.get("timestamp", f"hour_{step.get('time_index')}"),
        "heating_setpoint_c": heating_setpoint_c,
        "cooling_setpoint_c": cooling_setpoint_c,
        "available_heating_power_w": available_heating_power_w,
        "available_cooling_power_w": available_cooling_power_w,
        "free_floating_trial": free_trial,
        "upper_trial": upper_trial,
        "actual_trial": actual_trial,
        "free_floating_operative_temperature_c": free_operative_c,
        "setpoint_selection": setpoint_selection,
        "unrestricted_load_w": unrestricted_load_w,
        "branch": branch,
        "combined_heating_cooling_load_w": actual_combined_load_w,
        "load_split": load_split,
        "actual_operative_temperature_c": actual_operative_temperature_c,
        "actual_solution_vector_c": actual_solution_vector,
        "next_previous_state_vector_c": actual_solution_vector,
        "ready_for_next_hour_reassembly": True,
        "load_control_iteration_complete": True,
        "annual_monthly_energy_need_postprocessing_complete": False,
        "clause_7_2_verified": False,
        "full_iso52016_hourly_model": False,
        "status": "load_control_iteration_complete_for_one_hour_not_annual_postprocessed_not_clause_7_2_verified",
    }
    return record


iterate_hourly_load_control_step_6_5_5.__doc__ = _doc(
    "Apply the Clause 6.5.5.2 load-control branch procedure around the dynamic one-hour Equation (37) matrix solver.",
    "Equations (24)-(34) using Equation (37) trial solves",
    "ISO52016_PROC_6_5_5_LOAD_CONTROL_ITERATED_STEP",
    "Solve Phi_HC=0; if outside set-points, solve Phi_HC,upper; interpolate Phi_HC,un; enforce available power; solve final Phi_HC; split with Equations (33)-(34).",
    "dict[str, object]",
    "tests/test_hourly_load_control_iteration.py::test_iterate_hourly_load_control_step_6_5_5_sufficient_heating_branch",
    "iterate_hourly_load_control_step_6_5_5(step, prev)['load_control_iteration_complete']",
    "True",
)


def validate_load_control_iteration_records_6_5_5(records: Sequence[Mapping[str, Any]]) -> dict[str, Any]:
    if isinstance(records, (str, bytes)) or not isinstance(records, Sequence):
        raise ValueError("records must be a sequence")
    checked = [_as_mapping(record, f"records[{index}]") for index, record in enumerate(records)]
    if not checked:
        raise ValueError("records must not be empty")
    time_indices = [record.get("time_index") for record in checked]
    if any(not isinstance(index, int) or isinstance(index, bool) for index in time_indices):
        raise ValueError("all records must have integer time_index values")
    unique = len(set(time_indices)) == len(time_indices)
    sorted_indices = sorted(int(index) for index in time_indices)
    contiguous = sorted_indices == list(range(sorted_indices[0], sorted_indices[0] + len(sorted_indices)))
    incomplete = [record.get("time_index") for record in checked if not record.get("load_control_iteration_complete")]
    not_ready = [record.get("time_index") for record in checked if not record.get("ready_for_next_hour_reassembly")]
    return {
        "valid": unique and contiguous and not incomplete and not not_ready,
        "record_count": len(checked),
        "unique_time_indices": unique,
        "contiguous_time_indices": contiguous,
        "time_index_start": sorted_indices[0],
        "time_index_end": sorted_indices[-1],
        "incomplete_time_indices": incomplete,
        "not_ready_for_next_hour_time_indices": not_ready,
        "message": "load-control iteration records are ordered, complete, and ready for state carry-forward" if unique and contiguous and not incomplete and not not_ready else "load-control iteration records have ordering or readiness issues",
    }


validate_load_control_iteration_records_6_5_5.__doc__ = _doc(
    "Validate ordering, branch-completion, and carry-forward readiness for load-control iteration records.",
    "Clause 6.5.5 load-control iteration record validation",
    "ISO52016_PROC_6_5_5_LOAD_CONTROL_RECORD_VALIDATION",
    "valid = unique_time_indices and contiguous_time_indices and all records load_control_iteration_complete and ready_for_next_hour_reassembly.",
    "dict[str, object]",
    "tests/test_hourly_load_control_iteration.py::test_validate_load_control_iteration_records_6_5_5",
    "validate_load_control_iteration_records_6_5_5([record])['valid']",
    "True",
)


def summarize_hourly_solver_load_control_iteration_6_5_5(input_data: Mapping[str, Any]) -> dict[str, Any]:
    data = _as_mapping(input_data, "input_data")
    steps = _as_list(data.get("hourly_load_control_steps"), "input_data.hourly_load_control_steps")
    if not steps:
        raise ValueError("input_data.hourly_load_control_steps must not be empty")
    current_previous_state = _finite_vector(data.get("initial_previous_state_vector_c"), "input_data.initial_previous_state_vector_c")
    residual_tolerance = _finite_float(data.get("residual_tolerance", 1.0e-8), "input_data.residual_tolerance")
    pivot_tolerance = _finite_float(data.get("pivot_tolerance", 1.0e-12), "input_data.pivot_tolerance")
    records: list[dict[str, Any]] = []
    for step_index, raw_step in enumerate(steps):
        record = iterate_hourly_load_control_step_6_5_5(
            _as_mapping(raw_step, f"input_data.hourly_load_control_steps[{step_index}]"),
            current_previous_state,
            residual_tolerance=residual_tolerance,
            pivot_tolerance=pivot_tolerance,
        )
        records.append(record)
        current_previous_state = _finite_vector(record["next_previous_state_vector_c"], "record.next_previous_state_vector_c")
    validation = validate_load_control_iteration_records_6_5_5(records)
    heating_loads = [_as_mapping(record["load_split"], "record.load_split")["heating_load_w"] for record in records]
    cooling_loads = [_as_mapping(record["load_split"], "record.load_split")["cooling_load_w"] for record in records]
    operative_temperatures = [record["actual_operative_temperature_c"] for record in records]
    combined_loads = [record["combined_heating_cooling_load_w"] for record in records]
    return {
        "audit_id": "ISO52016_PROC_6_5_5_LOAD_CONTROL_ITERATION_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "6.5.5",
        "equation_references": ["24", "25", "26", "27", "28", "29", "30", "31", "32", "33", "34", "35", "36", "37"],
        "time_step_count": len(records),
        "hourly_load_control_records": records,
        "load_control_iteration_validation": validation,
        "combined_heating_cooling_load_series_w": combined_loads,
        "heating_load_series_w": heating_loads,
        "cooling_load_series_w": cooling_loads,
        "operative_temperature_series_c": operative_temperatures,
        "load_control_iteration_complete": bool(validation.get("valid")),
        "annual_monthly_energy_need_postprocessing_complete": False,
        "clause_7_2_verified": False,
        "full_iso52016_hourly_model": False,
        "status": "load_control_iteration_complete_without_annual_postprocessing_or_clause_7_2_verification" if validation.get("valid") else "load_control_iteration_has_readiness_issues",
        "release_gate": "annual_monthly_energy_need_postprocessing_and_clause_7_2_verification_still_required",
    }


summarize_hourly_solver_load_control_iteration_6_5_5.__doc__ = _doc(
    "Run ordered hourly load-control iteration records with state carry-forward between hours.",
    "Clause 6.5.5 load-control iteration around Equation (37)",
    "ISO52016_PROC_6_5_5_LOAD_CONTROL_ITERATION_SUMMARY",
    "For each hour: use X(t-Δt), solve free-floating and controlled trials, select actual load/state, and carry X(t) to the next hour.",
    "dict[str, object]",
    "tests/test_hourly_load_control_iteration.py::test_summarize_hourly_solver_load_control_iteration_6_5_5_two_steps",
    "summarize_hourly_solver_load_control_iteration_6_5_5(data)['load_control_iteration_complete']",
    "True",
)


def write_hourly_load_control_iteration_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    checked_summary = _as_mapping(summary, "summary")
    if not isinstance(file_stem, str) or not file_stem:
        raise ValueError("file_stem must be a non-empty string")
    target_dir = Path(output_dir)
    target_dir.mkdir(parents=True, exist_ok=True)
    json_path = target_dir / f"{file_stem}.json"
    md_path = target_dir / f"{file_stem}.md"
    json_path.write_text(json.dumps(checked_summary, indent=2, ensure_ascii=False), encoding="utf-8")
    validation = _as_mapping(checked_summary.get("load_control_iteration_validation", {}), "load_control_iteration_validation")
    md = [
        "# ISO 52016-1 Clause 6.5.5 hourly load-control iteration report",
        "",
        f"Package version: `{checked_summary.get('package_version')}`",
        f"Time steps: `{checked_summary.get('time_step_count')}`",
        f"Load-control iteration complete: `{checked_summary.get('load_control_iteration_complete')}`",
        f"Validation status: `{validation.get('valid')}`",
        f"Status: `{checked_summary.get('status')}`",
        "",
        "This report does not claim annual/monthly energy-need postprocessing, Clause 7.2 verification, or legal compliance certification.",
    ]
    md_path.write_text("\n".join(md) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}


write_hourly_load_control_iteration_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the hourly load-control iteration summary.",
    "Clause 6.5.5 load-control iteration report output",
    "ISO52016_PROC_6_5_5_LOAD_CONTROL_ITERATION_REPORT_WRITER",
    "report_files = serialize(summary) as JSON and Markdown.",
    "dict[str, str]",
    "tests/test_hourly_load_control_iteration.py::test_write_hourly_load_control_iteration_report_files",
    "write_hourly_load_control_iteration_report_files(summary, tmp_path, 'case')['json'].endswith('.json')",
    "True",
)
