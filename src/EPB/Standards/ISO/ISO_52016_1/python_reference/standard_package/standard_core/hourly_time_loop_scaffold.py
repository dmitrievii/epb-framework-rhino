"""Hourly time-loop scaffold for ISO 52016-1 Clauses 6.5.4, 6.5.5, and 6.5.6."""

from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_single_step_result_extraction import build_single_step_result_extraction_summary_35_36_37

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.57_hourly_solver_time_loop_scaffold_clause_6_5_4_6_5_5_6_5_6"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause654_655_656_hourly_time_loop_scaffold.json"


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4, 6.5.5, and 6.5.6
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative procedure scaffold for the hourly calculation route

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object]
            Unit: mixed JSON-compatible input data
            Meaning: Time-loop scaffold input with an ordered hourly_steps list and optional initial/previous-state checks.
            Valid range: Must provide explicit hourly step data; no hidden defaults are applied.
            Source: examples/minimal_case_example.json or caller.
        hourly_steps:
            Type: list[dict[str, object]]
            Unit: hourly records
            Meaning: Ordered sequence of one-hour step inputs that can each be passed to the v0.56 single-step extraction helper.
            Valid range: Non-empty list with unique integer time_index values.
            Source: caller.
        step_input:
            Type: dict[str, object]
            Unit: mixed JSON-compatible one-hour input
            Meaning: One step containing either single_step_result_extraction_input or direct v0.56-compatible input fields.
            Valid range: Must contain explicit solved one-hour Equation (37) state-vector data, or data sufficient for the nested v0.56 helper.
            Source: caller.
        previous_state_vector_c:
            Type: sequence[float] | None
            Unit: °C
            Meaning: Previous-hour state vector used only for carry-forward consistency checks in this scaffold.
            Valid range: Finite numeric sequence when provided.
            Source: previous solved hour or explicit initial condition.
        tolerance_c:
            Type: float
            Unit: K
            Meaning: Absolute tolerance for comparing previous_state_vector_c to the preceding hour's solution vector.
            Valid range: non-negative finite number.
            Source: explicit caller input.
        summary:
            Type: dict[str, object]
            Unit: hourly time-loop scaffold metadata and result records
            Meaning: Summary returned by summarize_hourly_solver_time_loop_scaffold_6_5_4_6_5_5_6_5_6.
            Valid range: Mapping returned by this module.
            Source: this module.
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

    Returns:
        Type: {returns}
        Unit: °C, W, status metadata, or report paths depending on function
        Meaning: Metadata, per-hour single-step result summaries, carry-forward records, readiness status, validation diagnostics, or written report file paths.

    Assumptions:
        - Each hourly step is already represented by a solved one-hour Equation (37) state-vector route or by data sufficient for the nested v0.56 helper.
        - The scaffold carries state vectors forward for traceability checks only; it does not yet rebuild the next hour's Matrix A / Vector B from the previous state.
        - Load-control iteration is not performed in this version.

    Sign convention:
        - Heating/cooling signs are inherited from the nested single-step extraction helper: positive is heating and negative is cooling.
        - Previous-state consistency is checked by absolute temperature difference.

    Unit convention:
        - Temperatures are °C.
        - Previous-state tolerance is K.
        - Time step labels are dimensionless indices or ISO-like strings supplied by the caller.

    Applicability:
        - Applies to an ordered sequence of pre-solved one-hour Clause 6.5.6 states for one thermal zone.
        - Suitable for testing time-loop data plumbing before load-control iteration and Clause 7.2 verification are implemented.

    Limitations:
        - Does not implement the final full hourly thermal model.
        - Does not update Matrix A / Vector B based on carried state.
        - Does not perform heating/cooling load-control iteration.
        - Does not make Clause 7.2 verification cases runnable.

    Raises:
        ValueError: If input data, hourly step sequence, state vectors, tolerance, or report inputs are invalid.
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


def _step_payload(step_input: Mapping[str, Any]) -> Mapping[str, Any]:
    if "single_step_result_extraction_input" in step_input:
        return _as_mapping(step_input["single_step_result_extraction_input"], "step_input.single_step_result_extraction_input")
    return step_input


def load_hourly_time_loop_scaffold_metadata() -> dict[str, Any]:
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in hourly time-loop scaffold metadata")
    return data


load_hourly_time_loop_scaffold_metadata.__doc__ = _doc(
    "Load concise metadata for the Clause 6.5.4 / 6.5.5 / 6.5.6 hourly time-loop scaffold.",
    "Clause 6.5.4 / 6.5.5 / 6.5.6 time-loop scaffold metadata",
    "ISO52016_PROC_6_5_4_6_5_5_6_5_6_TIME_LOOP_SCAFFOLD_METADATA",
    "Read-only JSON metadata lookup; no thermal result is calculated by the metadata lookup.",
    "dict[str, object]",
    "tests/test_hourly_time_loop_scaffold.py::test_load_hourly_time_loop_scaffold_metadata",
    "load_hourly_time_loop_scaffold_metadata()['package_version'].startswith('v0.57')",
    "True",
)


def extract_solution_vector_for_time_loop_step_37(step_input: Mapping[str, Any]) -> list[float]:
    payload = _step_payload(_as_mapping(step_input, "step_input"))
    if "solution_vector_c" in payload:
        return _finite_vector(payload["solution_vector_c"], "step_input.solution_vector_c")
    if "state_vector_temperatures_c" in payload:
        return _finite_vector(payload["state_vector_temperatures_c"], "step_input.state_vector_temperatures_c")
    if isinstance(payload.get("linear_solution_summary"), Mapping):
        linear_summary = _as_mapping(payload["linear_solution_summary"], "step_input.linear_solution_summary")
        if "solution_vector_c" in linear_summary:
            return _finite_vector(linear_summary["solution_vector_c"], "step_input.linear_solution_summary.solution_vector_c")
    raise ValueError("step_input must provide solution_vector_c, state_vector_temperatures_c, or linear_solution_summary.solution_vector_c")


extract_solution_vector_for_time_loop_step_37.__doc__ = _doc(
    "Extract the solved Equation (37) state vector from a one-hour time-loop step input.",
    "Equation (37) state-vector carry-forward support",
    "ISO52016_PROC_6_5_6_1_TIME_LOOP_STEP_SOLUTION_VECTOR_EXTRACTION",
    "X_t = explicit step solution vector used as carry-forward state for the next scaffold hour.",
    "list[float]",
    "tests/test_hourly_time_loop_scaffold.py::test_extract_solution_vector_for_time_loop_step_37_prefers_solution_vector",
    "extract_solution_vector_for_time_loop_step_37({'solution_vector_c':[20.0]})",
    "[20.0]",
)


def compare_previous_state_vector_to_expected_c(
    previous_state_vector_c: Sequence[Any] | None,
    expected_previous_state_vector_c: Sequence[Any] | None,
    tolerance_c: float,
) -> dict[str, Any]:
    tolerance = _finite_float(tolerance_c, "tolerance_c")
    if tolerance < 0.0:
        raise ValueError("tolerance_c must be non-negative")
    if previous_state_vector_c is None:
        return {
            "checked": False,
            "matches_expected_previous_state": None,
            "max_abs_difference_c": None,
            "message": "previous_state_vector_c not provided; carry-forward consistency not checked",
        }
    previous = _finite_vector(previous_state_vector_c, "previous_state_vector_c")
    if expected_previous_state_vector_c is None:
        return {
            "checked": False,
            "matches_expected_previous_state": None,
            "max_abs_difference_c": None,
            "message": "no expected previous state is available for the first hour",
            "provided_previous_state_vector_c": previous,
        }
    expected = _finite_vector(expected_previous_state_vector_c, "expected_previous_state_vector_c")
    if len(previous) != len(expected):
        raise ValueError("previous_state_vector_c length must match expected_previous_state_vector_c length")
    differences = [abs(a - b) for a, b in zip(previous, expected)]
    max_diff = max(differences) if differences else 0.0
    return {
        "checked": True,
        "matches_expected_previous_state": max_diff <= tolerance,
        "max_abs_difference_c": max_diff,
        "tolerance_c": tolerance,
        "message": "previous_state_vector_c matches expected carry-forward state" if max_diff <= tolerance else "previous_state_vector_c does not match expected carry-forward state",
    }


compare_previous_state_vector_to_expected_c.__doc__ = _doc(
    "Compare an explicit previous-state vector against the expected carry-forward state from the preceding solved hour.",
    "Clause 6.5.4 time-sequence state carry-forward support",
    "ISO52016_PROC_6_5_4_PREVIOUS_STATE_CARRY_FORWARD_CHECK",
    "max(abs(previous_state_vector_c - expected_previous_state_vector_c)) <= tolerance_c.",
    "dict[str, object]",
    "tests/test_hourly_time_loop_scaffold.py::test_compare_previous_state_vector_to_expected_c_detects_match",
    "compare_previous_state_vector_to_expected_c([20.0], [20.0], 0.0)['matches_expected_previous_state']",
    "True",
)


def build_hourly_time_loop_step_record_6_5(
    step_input: Mapping[str, Any],
    expected_previous_state_vector_c: Sequence[Any] | None,
    tolerance_c: float,
) -> dict[str, Any]:
    step = _as_mapping(step_input, "step_input")
    time_index = step.get("time_index")
    if not isinstance(time_index, int) or isinstance(time_index, bool):
        raise ValueError("step_input.time_index must be an integer")
    timestamp = step.get("timestamp", f"hour_{time_index}")
    if not isinstance(timestamp, str) or not timestamp:
        raise ValueError("step_input.timestamp must be a non-empty string when provided")
    payload = _step_payload(step)
    single_step_summary = build_single_step_result_extraction_summary_35_36_37(payload)
    solution_vector = extract_solution_vector_for_time_loop_step_37(step)
    previous_state = step.get("previous_state_vector_c")
    carry_check = compare_previous_state_vector_to_expected_c(previous_state, expected_previous_state_vector_c, tolerance_c)
    return {
        "audit_id": "ISO52016_PROC_6_5_4_6_5_5_6_5_6_TIME_LOOP_STEP_RECORD",
        "standard_reference": "Clauses 6.5.4, 6.5.5, and 6.5.6 / Equation (37) result route",
        "time_index": time_index,
        "timestamp": timestamp,
        "zone_id": str(single_step_summary.get("zone_id", "")),
        "single_step_summary": single_step_summary,
        "previous_state_carry_forward_check": carry_check,
        "solution_vector_c": solution_vector,
        "next_previous_state_vector_c": solution_vector,
        "ready_for_state_carry_forward": True,
        "matrix_reassembled_from_previous_state": False,
        "load_control_iteration_complete": False,
        "status": "one_hour_result_extracted_and_state_vector_available_for_next_hour_scaffold",
    }


build_hourly_time_loop_step_record_6_5.__doc__ = _doc(
    "Build one hourly time-loop scaffold record from a solved one-hour result-extraction input.",
    "Clauses 6.5.4, 6.5.5, and 6.5.6 / Equation (37)",
    "ISO52016_PROC_6_5_4_6_5_5_6_5_6_TIME_LOOP_STEP_RECORD",
    "step_record_t = single_step_summary_t + carry_forward(X_t) + optional check(previous_state_t == X_{t-1}).",
    "dict[str, object]",
    "tests/test_hourly_time_loop_scaffold.py::test_build_hourly_time_loop_step_record_6_5",
    "build_hourly_time_loop_step_record_6_5(step, None, 0.0)['ready_for_state_carry_forward']",
    "True",
)


def validate_hourly_time_loop_scaffold_records(records: Sequence[Mapping[str, Any]]) -> dict[str, Any]:
    if isinstance(records, (str, bytes)) or not isinstance(records, Sequence):
        raise ValueError("records must be a sequence")
    checked_records = [_as_mapping(record, f"records[{index}]") for index, record in enumerate(records)]
    if not checked_records:
        raise ValueError("records must not be empty")
    time_indices = [record.get("time_index") for record in checked_records]
    if any(not isinstance(index, int) or isinstance(index, bool) for index in time_indices):
        raise ValueError("all records must have integer time_index values")
    unique = len(set(time_indices)) == len(time_indices)
    sorted_indices = sorted(int(index) for index in time_indices)
    contiguous = sorted_indices == list(range(sorted_indices[0], sorted_indices[0] + len(sorted_indices)))
    carry_checks = [_as_mapping(record.get("previous_state_carry_forward_check", {}), f"records[{index}].previous_state_carry_forward_check") for index, record in enumerate(checked_records)]
    failed_carry_checks = [record["time_index"] for record, check in zip(checked_records, carry_checks) if check.get("checked") and not check.get("matches_expected_previous_state")]
    return {
        "valid": unique and contiguous and not failed_carry_checks,
        "record_count": len(checked_records),
        "unique_time_indices": unique,
        "contiguous_time_indices": contiguous,
        "time_index_start": sorted_indices[0],
        "time_index_end": sorted_indices[-1],
        "failed_carry_forward_time_indices": failed_carry_checks,
        "message": "time-loop scaffold records are ordered and carry-forward checks passed" if unique and contiguous and not failed_carry_checks else "time-loop scaffold records have sequence or carry-forward issues",
    }


validate_hourly_time_loop_scaffold_records.__doc__ = _doc(
    "Validate sequence and carry-forward consistency for hourly time-loop scaffold records.",
    "Clause 6.5.4 hourly sequence validation support",
    "ISO52016_PROC_6_5_4_TIME_LOOP_RECORD_VALIDATION",
    "valid = unique_time_indices and contiguous_time_indices and no failed checked carry-forward comparisons.",
    "dict[str, object]",
    "tests/test_hourly_time_loop_scaffold.py::test_validate_hourly_time_loop_scaffold_records",
    "validate_hourly_time_loop_scaffold_records([record])['valid']",
    "True",
)


def summarize_hourly_solver_time_loop_scaffold_6_5_4_6_5_5_6_5_6(input_data: Mapping[str, Any]) -> dict[str, Any]:
    data = _as_mapping(input_data, "input_data")
    steps = _as_list(data.get("hourly_steps"), "input_data.hourly_steps")
    if not steps:
        raise ValueError("input_data.hourly_steps must not be empty")
    tolerance = _finite_float(data.get("previous_state_tolerance_c", 1e-9), "input_data.previous_state_tolerance_c")
    if tolerance < 0.0:
        raise ValueError("input_data.previous_state_tolerance_c must be non-negative")
    initial_previous_state = data.get("initial_previous_state_vector_c")
    expected_previous_state: list[float] | None = None
    if initial_previous_state is not None:
        expected_previous_state = _finite_vector(initial_previous_state, "input_data.initial_previous_state_vector_c")
    records: list[dict[str, Any]] = []
    for step_index, raw_step in enumerate(steps):
        step_record = build_hourly_time_loop_step_record_6_5(_as_mapping(raw_step, f"input_data.hourly_steps[{step_index}]"), expected_previous_state, tolerance)
        records.append(step_record)
        expected_previous_state = list(step_record["next_previous_state_vector_c"])
    validation = validate_hourly_time_loop_scaffold_records(records)
    operative_temperatures = [
        _as_mapping(_as_mapping(record["single_step_summary"], "record.single_step_summary").get("operative_temperature"), "operative_temperature").get("operative_temperature_c")
        for record in records
    ]
    internal_air_temperatures = [
        _as_mapping(_as_mapping(record["single_step_summary"], "record.single_step_summary").get("internal_air_temperature"), "internal_air_temperature").get("internal_air_temperature_c")
        for record in records
    ]
    return {
        "audit_id": "ISO52016_PROC_6_5_4_6_5_5_6_5_6_TIME_LOOP_SCAFFOLD_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clauses": ["6.5.4", "6.5.5", "6.5.6"],
        "equation_references": ["35", "36", "37"],
        "time_step_count": len(records),
        "hourly_records": records,
        "internal_air_temperature_series_c": internal_air_temperatures,
        "operative_temperature_series_c": operative_temperatures,
        "time_loop_validation": validation,
        "ready_for_hourly_scaffold_reporting": bool(validation.get("valid")),
        "complete_hourly_time_loop_scaffold": bool(validation.get("valid")),
        "full_hourly_thermal_model": False,
        "matrix_reassembled_from_previous_state": False,
        "load_control_iteration_complete": False,
        "clause_7_2_verified": False,
        "status": "ordered_hourly_scaffold_records_created_from_pre_solved_one_hour_states_no_load_control_no_clause_7_2_verification",
        "release_gate": "dynamic_matrix_reassembly_load_control_iteration_annual_driver_and_clause_7_2_verification_still_required",
    }


summarize_hourly_solver_time_loop_scaffold_6_5_4_6_5_5_6_5_6.__doc__ = _doc(
    "Build an ordered hourly time-loop scaffold from pre-solved one-hour Equation (37) states and single-step result extraction.",
    "Clauses 6.5.4, 6.5.5, and 6.5.6 / Equations (35), (36), and (37)",
    "ISO52016_PROC_6_5_4_6_5_5_6_5_6_TIME_LOOP_SCAFFOLD_SUMMARY",
    "for each hour t: solve/extract one-hour result -> report theta_int,a,t and theta_int,op,t -> carry X_t to the next hour as previous-state metadata.",
    "dict[str, object]",
    "tests/test_hourly_time_loop_scaffold.py::test_summarize_hourly_solver_time_loop_scaffold_uses_two_hours_and_carry_forward",
    "summarize_hourly_solver_time_loop_scaffold_6_5_4_6_5_5_6_5_6(input_data)['time_step_count']",
    "2",
)


def write_hourly_time_loop_scaffold_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    if not isinstance(summary, Mapping):
        raise ValueError("summary must be an object")
    output_path = Path(output_dir)
    output_path.mkdir(parents=True, exist_ok=True)
    stem = str(file_stem).strip()
    if not stem:
        raise ValueError("file_stem must be non-empty")
    json_path = output_path / f"{stem}.json"
    md_path = output_path / f"{stem}.md"
    json_path.write_text(json.dumps(summary, indent=2, ensure_ascii=False), encoding="utf-8")
    validation = _as_mapping(summary.get("time_loop_validation", {}), "summary.time_loop_validation")
    md_path.write_text(
        "# Clause 6.5.4 / 6.5.5 / 6.5.6 hourly time-loop scaffold\n\n"
        f"Package version: `{PACKAGE_VERSION}`\n\n"
        f"Status: `{summary.get('status')}`\n\n"
        f"Time steps: `{summary.get('time_step_count')}`\n\n"
        f"Validation status: `{validation.get('valid')}`\n\n"
        f"Internal air temperature series: `{summary.get('internal_air_temperature_series_c')}` °C\n\n"
        f"Operative temperature series: `{summary.get('operative_temperature_series_c')}` °C\n\n"
        f"Complete hourly time-loop scaffold: `{summary.get('complete_hourly_time_loop_scaffold')}`\n\n"
        f"Full hourly thermal model: `{summary.get('full_hourly_thermal_model')}`\n\n"
        f"Load-control iteration complete: `{summary.get('load_control_iteration_complete')}`\n\n"
        f"Clause 7.2 verified: `{summary.get('clause_7_2_verified')}`\n\n"
        f"Release gate: `{summary.get('release_gate')}`\n\n"
        "This report connects pre-solved one-hour Equation (37) states into an ordered scaffold. It does not yet reassemble the matrix from carried state, iterate heating/cooling loads, or validate Clause 7.2 cases.\n",
        encoding="utf-8",
    )
    return {"json": str(json_path), "markdown": str(md_path)}


write_hourly_time_loop_scaffold_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the Clause 6.5.4 / 6.5.5 / 6.5.6 hourly time-loop scaffold.",
    "Clauses 6.5.4, 6.5.5, and 6.5.6 time-loop scaffold report",
    "ISO52016_PROC_6_5_4_6_5_5_6_5_6_TIME_LOOP_SCAFFOLD_WRITE_REPORT",
    "report files = JSON(summary) + concise Markdown release-gate report.",
    "dict[str, str]",
    "tests/test_hourly_time_loop_scaffold.py::test_write_hourly_time_loop_scaffold_report_files",
    "write_hourly_time_loop_scaffold_report_files(summary, tmp_path, 'case')['json'].endswith('.json')",
    "True",
)
