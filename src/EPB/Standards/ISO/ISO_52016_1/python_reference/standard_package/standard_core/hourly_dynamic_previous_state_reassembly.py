"""Dynamic previous-state Matrix A / Vector B reassembly for ISO 52016-1 Clause 6.5.6."""

from __future__ import annotations

import copy
import json
import math
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_full_matrix_assembly import summarize_hourly_solver_full_matrix_assembly_6_5_6
from .hourly_linear_solution import solve_linear_system_37, validate_linear_solution_37
from .hourly_single_step_result_extraction import build_single_step_result_extraction_summary_35_36_37
from .hourly_state_vector import build_state_vector_layout_37, validate_state_vector_layout_37

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.58_hourly_solver_dynamic_previous_state_matrix_reassembly_clause_6_5_6"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause656_dynamic_previous_state_matrix_reassembly.json"


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative solver-support procedure scaffold

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object]
            Unit: mixed JSON-compatible input data
            Meaning: Dynamic reassembly input with an initial previous state and ordered hourly assembly-step records.
            Valid range: Must provide explicit state-vector data and full matrix assembly inputs; no hidden defaults are applied.
            Source: examples/minimal_case_example.json or caller.
        full_matrix_input:
            Type: dict[str, object]
            Unit: mixed coefficient input data
            Meaning: v0.54-compatible full Matrix A / Vector B assembly input before previous-state temperatures are injected.
            Valid range: Must contain zone_id, element_node_specs, zone_air_input, element_row_inputs, radiative_surfaces, and common_terms.
            Source: audited helper outputs or caller.
        layout:
            Type: dict[str, object]
            Unit: state-vector metadata
            Meaning: Equation (37) state-vector layout used to map previous-state temperatures into Equation (38) to Equation (42) previous-temperature terms.
            Valid range: Valid layout returned by build_state_vector_layout_37.
            Source: standard_core.hourly_state_vector.
        previous_state_vector_c:
            Type: sequence[float]
            Unit: °C
            Meaning: Solved state vector from the previous time interval, X(t-Δt), used to update next-hour previous-temperature terms.
            Valid range: Length equal to state-vector length; finite numbers only.
            Source: previous solved hour or explicit initial condition.
        hourly_steps:
            Type: list[dict[str, object]]
            Unit: hourly records
            Meaning: Ordered records containing one v0.54-style assembly input per hour.
            Valid range: Non-empty list with unique integer time_index values.
            Source: caller.
        step_input:
            Type: dict[str, object]
            Unit: mixed JSON-compatible input data
            Meaning: One hourly record containing full_matrix_assembly_input and optional solution/result-extraction controls.
            Valid range: Must include an integer time_index and explicit full_matrix_assembly_input.
            Source: caller.
        summary:
            Type: dict[str, object]
            Unit: metadata and numerical arrays
            Meaning: Summary returned by summarize_hourly_solver_dynamic_previous_state_matrix_reassembly_6_5_6.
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
        Unit: °C, Matrix A coefficients, Vector B values, residuals, or report paths depending on function
        Meaning: Previous-state mapping records, reassembled matrix inputs, per-hour reassembly summaries, solver diagnostics, or generated report file paths.

    Assumptions:
        - The previous state vector follows the deterministic Equation (37) layout from standard_core.hourly_state_vector.
        - Matrix coefficients other than previous-temperature terms are supplied explicitly by the caller or audited helper modules.
        - Heating/cooling load-control iteration is not performed in this version.

    Sign convention:
        - Temperature carry-forward is a direct substitution of X(t-Δt) into previous-temperature terms.
        - Linear residuals use A × X − B; positive residual means the left-hand side is greater than the right-hand side.
        - Heating/cooling load signs are inherited from the supplied full matrix input and are not changed by this module.

    Unit convention:
        - Previous-state temperatures are °C.
        - Matrix A and Vector B units are inherited from Equation (38) zone rows and Equation (39) to Equation (42) element rows.
        - Time-step duration remains seconds where used by the underlying row builders.

    Applicability:
        - Applies after state-vector layout, full matrix assembly, and one-hour linear solution helpers are available.
        - Suitable for controlled multi-hour plumbing where X(t) becomes the previous state for assembling hour t+1.

    Limitations:
        - Does not implement heating/cooling load-control iteration.
        - Does not implement annual/monthly energy-need postprocessing from a final controlled time loop.
        - Does not make Clause 7.2 verification cases runnable.

    Raises:
        ValueError: If input mappings, state-vector lengths, hourly ordering, matrix assembly inputs, or solver inputs are invalid.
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


def _layout_from_full_matrix_input(full_matrix_input: Mapping[str, Any]) -> dict[str, Any]:
    data = _as_mapping(full_matrix_input, "full_matrix_input")
    return build_state_vector_layout_37(
        _as_list(data.get("element_node_specs"), "full_matrix_input.element_node_specs"),
        zone_id=str(data.get("zone_id", "ztc_1")),
    )


def _element_node_counts(full_matrix_input: Mapping[str, Any]) -> dict[str, int]:
    counts: dict[str, int] = {}
    for index, item in enumerate(_as_list(full_matrix_input.get("element_node_specs"), "full_matrix_input.element_node_specs")):
        spec = _as_mapping(item, f"full_matrix_input.element_node_specs[{index}]")
        element_id = str(spec.get("element_id"))
        node_count = int(spec.get("node_count"))
        counts[element_id] = node_count
    return counts


def load_hourly_dynamic_previous_state_reassembly_metadata() -> dict[str, Any]:
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in dynamic previous-state reassembly metadata")
    return data


load_hourly_dynamic_previous_state_reassembly_metadata.__doc__ = _doc(
    "Load concise metadata for the Clause 6.5.6 dynamic previous-state matrix reassembly module.",
    "Equation (37) dynamic previous-state reassembly metadata",
    "ISO52016_PROC_6_5_6_DYNAMIC_PREVIOUS_STATE_METADATA",
    "Read-only JSON metadata lookup for the separate dynamic reassembly step.",
    "dict[str, object]",
    "tests/test_hourly_dynamic_previous_state_reassembly.py::test_load_hourly_dynamic_previous_state_reassembly_metadata",
    "load_hourly_dynamic_previous_state_reassembly_metadata()['package_version'].startswith('v0.58')",
    "True",
)


def build_previous_state_temperature_lookup_37(layout: Mapping[str, Any], previous_state_vector_c: Sequence[Any]) -> dict[str, Any]:
    checked_layout = _as_mapping(layout, "layout")
    validation = validate_state_vector_layout_37(checked_layout)
    if not validation.get("valid"):
        raise ValueError("layout must be a valid Equation (37) state-vector layout")
    vector = _finite_vector(previous_state_vector_c, "previous_state_vector_c")
    expected_length = int(checked_layout["state_vector_length"])
    if len(vector) != expected_length:
        raise ValueError("previous_state_vector_c length must equal layout.state_vector_length")
    records: list[dict[str, Any]] = []
    by_element_node: dict[str, float] = {}
    internal_air_temperature_c: float | None = None
    for raw_entry in _as_list(checked_layout.get("entries"), "layout.entries"):
        entry = _as_mapping(raw_entry, "layout.entries[]")
        index = int(entry["index"])
        value = vector[index]
        variable_kind = str(entry.get("variable_kind"))
        element_id = entry.get("element_id")
        node_number = entry.get("node_number")
        target_field = "unknown"
        if variable_kind == "internal_air_temperature":
            internal_air_temperature_c = value
            target_field = "zone_air_input.previous_internal_air_temperature_c"
        elif variable_kind == "element_node":
            key = f"{element_id}::{int(node_number)}"
            by_element_node[key] = value
            target_field = f"element_row_inputs[{element_id}].node_{int(node_number)}_previous_temperature"
        records.append(
            {
                "index": index,
                "variable_kind": variable_kind,
                "element_id": element_id,
                "node_number": node_number,
                "previous_temperature_c": value,
                "target_field": target_field,
            }
        )
    if internal_air_temperature_c is None:
        raise ValueError("previous state lookup did not contain an internal air-temperature entry")
    return {
        "audit_id": "ISO52016_PROC_6_5_6_DYNAMIC_PREVIOUS_STATE_LOOKUP",
        "state_vector_length": expected_length,
        "internal_air_temperature_previous_c": internal_air_temperature_c,
        "element_node_previous_temperatures_c": by_element_node,
        "records": records,
    }


build_previous_state_temperature_lookup_37.__doc__ = _doc(
    "Map a previous Equation (37) state vector to previous-temperature terms for Equation (38) to Equation (42).",
    "Equation (37) previous-state vector mapping to Equations (38)-(42)",
    "ISO52016_PROC_6_5_6_DYNAMIC_PREVIOUS_STATE_LOOKUP",
    "lookup_tminus1 = map(layout.entries, previous_state_vector_c) for θ_int,a,t-1 and θ_pli,eli,t-1 terms.",
    "dict[str, object]",
    "tests/test_hourly_dynamic_previous_state_reassembly.py::test_build_previous_state_temperature_lookup_37",
    "build_previous_state_temperature_lookup_37(layout, [1, 2, 3])['state_vector_length']",
    "3",
)


def inject_previous_state_vector_into_full_matrix_input_37(
    full_matrix_input: Mapping[str, Any],
    previous_state_vector_c: Sequence[Any],
) -> dict[str, Any]:
    source = copy.deepcopy(dict(_as_mapping(full_matrix_input, "full_matrix_input")))
    layout = _layout_from_full_matrix_input(source)
    lookup = build_previous_state_temperature_lookup_37(layout, previous_state_vector_c)
    node_counts = _element_node_counts(source)

    zone_air_input = dict(_as_mapping(source.get("zone_air_input"), "full_matrix_input.zone_air_input"))
    zone_air_input["previous_internal_air_temperature_c"] = lookup["internal_air_temperature_previous_c"]
    source["zone_air_input"] = zone_air_input

    element_node_temperatures = _as_mapping(lookup["element_node_previous_temperatures_c"], "lookup.element_node_previous_temperatures_c")
    injection_records: list[dict[str, Any]] = [
        {
            "target": "zone_air_input.previous_internal_air_temperature_c",
            "previous_temperature_c": lookup["internal_air_temperature_previous_c"],
            "source": "internal_air_temperature entry in previous_state_vector_c",
        }
    ]
    updated_element_inputs: list[dict[str, Any]] = []
    for element_index, raw_element in enumerate(_as_list(source.get("element_row_inputs"), "full_matrix_input.element_row_inputs")):
        element = dict(_as_mapping(raw_element, f"full_matrix_input.element_row_inputs[{element_index}]"))
        element_id = str(element.get("element_id"))
        node_count = node_counts.get(element_id)
        if node_count is None:
            raise ValueError(f"element_row_inputs[{element_index}].element_id is not present in element_node_specs")
        external = dict(_as_mapping(element.get("external_surface"), f"element_row_inputs[{element_id}].external_surface"))
        external_value = element_node_temperatures.get(f"{element_id}::1")
        if external_value is None:
            raise ValueError(f"previous state vector lacks external node for element {element_id}")
        external["previous_external_surface_temperature_c"] = external_value
        element["external_surface"] = external
        injection_records.append(
            {
                "target": f"element_row_inputs[{element_id}].external_surface.previous_external_surface_temperature_c",
                "previous_temperature_c": external_value,
                "source": f"previous_state_vector_c element {element_id} node 1",
            }
        )

        inside_nodes = []
        supplied_inside = _as_list(element.get("inside_nodes", []), f"element_row_inputs[{element_id}].inside_nodes")
        supplied_by_node = {int(_as_mapping(item, "inside_node").get("node_number")): dict(_as_mapping(item, "inside_node")) for item in supplied_inside}
        for node_number in range(2, node_count):
            node = supplied_by_node.get(node_number)
            if node is None:
                raise ValueError(f"missing inside_nodes entry for element {element_id} node {node_number}")
            previous_value = element_node_temperatures.get(f"{element_id}::{node_number}")
            if previous_value is None:
                raise ValueError(f"previous state vector lacks inside node {node_number} for element {element_id}")
            node["previous_inside_node_temperature_c"] = previous_value
            inside_nodes.append(node)
            injection_records.append(
                {
                    "target": f"element_row_inputs[{element_id}].inside_nodes[node={node_number}].previous_inside_node_temperature_c",
                    "previous_temperature_c": previous_value,
                    "source": f"previous_state_vector_c element {element_id} node {node_number}",
                }
            )
        element["inside_nodes"] = inside_nodes

        internal = dict(_as_mapping(element.get("internal_surface"), f"element_row_inputs[{element_id}].internal_surface"))
        internal_value = element_node_temperatures.get(f"{element_id}::{node_count}")
        if internal_value is None:
            raise ValueError(f"previous state vector lacks internal surface node for element {element_id}")
        internal["previous_internal_surface_temperature_c"] = internal_value
        element["internal_surface"] = internal
        injection_records.append(
            {
                "target": f"element_row_inputs[{element_id}].internal_surface.previous_internal_surface_temperature_c",
                "previous_temperature_c": internal_value,
                "source": f"previous_state_vector_c element {element_id} node {node_count}",
            }
        )
        updated_element_inputs.append(element)
    source["element_row_inputs"] = updated_element_inputs
    source["include_matrix_values"] = True
    return {
        "audit_id": "ISO52016_PROC_6_5_6_DYNAMIC_PREVIOUS_STATE_INJECTION",
        "layout": layout,
        "previous_state_lookup": lookup,
        "updated_full_matrix_input": source,
        "injection_records": injection_records,
        "previous_state_injected": True,
    }


inject_previous_state_vector_into_full_matrix_input_37.__doc__ = _doc(
    "Inject a carried previous state vector into the previous-temperature fields of a v0.54-style full matrix assembly input.",
    "Equation (37) dynamic previous-state injection into Equations (38)-(42)",
    "ISO52016_PROC_6_5_6_DYNAMIC_PREVIOUS_STATE_INJECTION",
    "assembly_input_t = assembly_input_t with θ_int,a,t-1 and θ_pli,eli,t-1 replaced by X_{t-1} values from the layout mapping.",
    "dict[str, object]",
    "tests/test_hourly_dynamic_previous_state_reassembly.py::test_inject_previous_state_vector_into_full_matrix_input_37_updates_all_previous_terms",
    "inject_previous_state_vector_into_full_matrix_input_37(full_matrix_input, vector)['previous_state_injected']",
    "True",
)


def build_dynamic_reassembled_hourly_step_6_5_6(
    step_input: Mapping[str, Any],
    previous_state_vector_c: Sequence[Any],
    *,
    solve_reassembled_system: bool = True,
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
    injection = inject_previous_state_vector_into_full_matrix_input_37(full_matrix_input, previous_state_vector_c)
    updated_input = dict(_as_mapping(injection["updated_full_matrix_input"], "updated_full_matrix_input"))
    assembly_summary = summarize_hourly_solver_full_matrix_assembly_6_5_6(updated_input)
    if "matrix_a" not in assembly_summary or "vector_b" not in assembly_summary:
        raise ValueError("dynamic reassembly requires full matrix assembly summary with matrix_a and vector_b")

    step_record: dict[str, Any] = {
        "audit_id": "ISO52016_PROC_6_5_6_DYNAMIC_PREVIOUS_STATE_REASSEMBLED_STEP",
        "standard_reference": "Clause 6.5.6 / Equation (37) with previous-state terms from X(t-Δt)",
        "time_index": time_index,
        "timestamp": timestamp,
        "zone_id": str(updated_input.get("zone_id", "")),
        "previous_state_vector_c": _finite_vector(previous_state_vector_c, "previous_state_vector_c"),
        "previous_state_injection": injection,
        "full_matrix_assembly_summary": assembly_summary,
        "matrix_reassembled_from_previous_state": True,
        "solution_summary": None,
        "single_step_result_summary": None,
        "next_previous_state_vector_c": _finite_vector(previous_state_vector_c, "previous_state_vector_c"),
        "ready_for_next_hour_reassembly": False,
        "load_control_iteration_complete": False,
        "clause_7_2_verified": False,
    }
    if solve_reassembled_system:
        solution = solve_linear_system_37(
            assembly_summary["matrix_a"],
            assembly_summary["vector_b"],
            pivot_tolerance=pivot_tolerance,
        )
        validation = validate_linear_solution_37(
            assembly_summary["matrix_a"],
            assembly_summary["vector_b"],
            solution,
            residual_tolerance=residual_tolerance,
        )
        step_record["solution_summary"] = {
            "solution_vector_c": solution,
            "linear_solution_validation": validation,
            "ready_for_result_extraction": bool(validation.get("valid")),
        }
        extraction_input = copy.deepcopy(updated_input)
        extraction_input["state_vector_temperatures_c"] = solution
        extraction_input["residual_tolerance"] = residual_tolerance
        extraction_input["pivot_tolerance"] = pivot_tolerance
        if "element_surface_areas_m2" in step:
            extraction_input["element_surface_areas_m2"] = step["element_surface_areas_m2"]
        elif "element_surface_areas_m2" not in extraction_input:
            extraction_input["element_surface_areas_m2"] = extraction_input.get("radiative_surfaces", [])
        if "combined_heating_cooling_load_w" in step:
            extraction_input["combined_heating_cooling_load_w"] = step["combined_heating_cooling_load_w"]
        elif "combined_heating_cooling_load_w" not in extraction_input:
            extraction_input["combined_heating_cooling_load_w"] = _as_mapping(extraction_input["zone_air_input"], "zone_air_input").get("heating_cooling_load_w", 0.0)
        step_record["single_step_result_summary"] = build_single_step_result_extraction_summary_35_36_37(extraction_input)
        step_record["next_previous_state_vector_c"] = solution
        step_record["ready_for_next_hour_reassembly"] = bool(validation.get("valid"))
    step_record["status"] = "matrix_reassembled_from_carried_previous_state_and_solved_no_load_control_no_clause_7_2_verification" if solve_reassembled_system else "matrix_reassembled_from_carried_previous_state_not_solved"
    return step_record


build_dynamic_reassembled_hourly_step_6_5_6.__doc__ = _doc(
    "Build one hourly record by injecting X(t-Δt) into the next-hour matrix input, reassembling Matrix A / Vector B, and optionally solving Equation (37).",
    "Equation (37) dynamic previous-state matrix reassembly step",
    "ISO52016_PROC_6_5_6_DYNAMIC_PREVIOUS_STATE_STEP",
    "X_{t-1} → previous-temperature terms in rows 38-42; assemble A_t,B_t; optionally solve A_t X_t = B_t.",
    "dict[str, object]",
    "tests/test_hourly_dynamic_previous_state_reassembly.py::test_build_dynamic_reassembled_hourly_step_6_5_6_solves_and_carries_state",
    "build_dynamic_reassembled_hourly_step_6_5_6(step, vector)['matrix_reassembled_from_previous_state']",
    "True",
)


def validate_dynamic_reassembly_step_records_6_5_6(records: Sequence[Mapping[str, Any]]) -> dict[str, Any]:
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
    not_reassembled = [record.get("time_index") for record in checked_records if not record.get("matrix_reassembled_from_previous_state")]
    not_ready = [record.get("time_index") for record in checked_records if not record.get("ready_for_next_hour_reassembly")]
    return {
        "valid": unique and contiguous and not not_reassembled and not not_ready,
        "record_count": len(checked_records),
        "unique_time_indices": unique,
        "contiguous_time_indices": contiguous,
        "time_index_start": sorted_indices[0],
        "time_index_end": sorted_indices[-1],
        "not_reassembled_time_indices": not_reassembled,
        "not_ready_for_next_hour_time_indices": not_ready,
        "message": "dynamic previous-state reassembly records are ordered, reassembled, and ready for carry-forward" if unique and contiguous and not not_reassembled and not not_ready else "dynamic previous-state reassembly records have ordering or readiness issues",
    }


validate_dynamic_reassembly_step_records_6_5_6.__doc__ = _doc(
    "Validate ordering and readiness of dynamic previous-state reassembly step records.",
    "Clause 6.5.6 dynamic reassembly record validation",
    "ISO52016_PROC_6_5_6_DYNAMIC_PREVIOUS_STATE_RECORD_VALIDATION",
    "valid = unique_time_indices and contiguous_time_indices and all records reassembled and ready for next-hour carry-forward.",
    "dict[str, object]",
    "tests/test_hourly_dynamic_previous_state_reassembly.py::test_validate_dynamic_reassembly_step_records_6_5_6",
    "validate_dynamic_reassembly_step_records_6_5_6([record])['valid']",
    "True",
)


def summarize_hourly_solver_dynamic_previous_state_matrix_reassembly_6_5_6(input_data: Mapping[str, Any]) -> dict[str, Any]:
    data = _as_mapping(input_data, "input_data")
    steps = _as_list(data.get("hourly_assembly_steps"), "input_data.hourly_assembly_steps")
    if not steps:
        raise ValueError("input_data.hourly_assembly_steps must not be empty")
    current_previous_state = _finite_vector(data.get("initial_previous_state_vector_c"), "input_data.initial_previous_state_vector_c")
    solve_each_step = bool(data.get("solve_reassembled_system", True))
    residual_tolerance = _finite_float(data.get("residual_tolerance", 1.0e-8), "input_data.residual_tolerance")
    pivot_tolerance = _finite_float(data.get("pivot_tolerance", 1.0e-12), "input_data.pivot_tolerance")
    if residual_tolerance < 0:
        raise ValueError("input_data.residual_tolerance must be non-negative")
    if pivot_tolerance <= 0:
        raise ValueError("input_data.pivot_tolerance must be positive")
    records: list[dict[str, Any]] = []
    for step_index, raw_step in enumerate(steps):
        record = build_dynamic_reassembled_hourly_step_6_5_6(
            _as_mapping(raw_step, f"input_data.hourly_assembly_steps[{step_index}]"),
            current_previous_state,
            solve_reassembled_system=solve_each_step,
            residual_tolerance=residual_tolerance,
            pivot_tolerance=pivot_tolerance,
        )
        records.append(record)
        current_previous_state = _finite_vector(record["next_previous_state_vector_c"], "record.next_previous_state_vector_c")
    validation = validate_dynamic_reassembly_step_records_6_5_6(records)
    internal_air_temperatures = []
    operative_temperatures = []
    for record in records:
        result = record.get("single_step_result_summary")
        if isinstance(result, Mapping):
            internal_air_temperatures.append(_as_mapping(result.get("internal_air_temperature"), "internal_air_temperature").get("internal_air_temperature_c"))
            operative_temperatures.append(_as_mapping(result.get("operative_temperature"), "operative_temperature").get("operative_temperature_c"))
    return {
        "audit_id": "ISO52016_PROC_6_5_6_DYNAMIC_PREVIOUS_STATE_REASSEMBLY_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "6.5.6",
        "equation_reference": "37 with previous-state terms from Equations 38-42",
        "time_step_count": len(records),
        "hourly_reassembly_records": records,
        "dynamic_reassembly_validation": validation,
        "internal_air_temperature_series_c": internal_air_temperatures,
        "operative_temperature_series_c": operative_temperatures,
        "matrix_reassembled_from_previous_state": bool(validation.get("valid")),
        "solved_reassembled_system_each_step": solve_each_step,
        "load_control_iteration_complete": False,
        "annual_monthly_energy_need_postprocessing_complete": False,
        "clause_7_2_verified": False,
        "full_iso52016_hourly_model": False,
        "status": "dynamic_previous_state_matrix_reassembly_complete_without_load_control_or_clause_7_2_verification" if validation.get("valid") else "dynamic_previous_state_matrix_reassembly_has_readiness_issues",
        "release_gate": "load_control_iteration_annual_postprocessing_and_clause_7_2_verification_still_required",
    }


summarize_hourly_solver_dynamic_previous_state_matrix_reassembly_6_5_6.__doc__ = _doc(
    "Summarize a controlled multi-hour route that reassembles Matrix A / Vector B using the carried previous state vector from the preceding solved hour.",
    "Clause 6.5.6 dynamic previous-state Matrix A / Vector B reassembly",
    "ISO52016_PROC_6_5_6_DYNAMIC_PREVIOUS_STATE_SUMMARY",
    "For each hour: inject X(t-Δt), assemble A_t,B_t, optionally solve A_t X_t = B_t, then carry X_t forward.",
    "dict[str, object]",
    "tests/test_hourly_dynamic_previous_state_reassembly.py::test_summarize_hourly_solver_dynamic_previous_state_matrix_reassembly_6_5_6",
    "summarize_hourly_solver_dynamic_previous_state_matrix_reassembly_6_5_6(data)['matrix_reassembled_from_previous_state']",
    "True",
)


def write_hourly_dynamic_previous_state_reassembly_report_files(
    summary: Mapping[str, Any],
    output_dir: str | Path,
    file_stem: str,
) -> dict[str, str]:
    checked_summary = _as_mapping(summary, "summary")
    if not isinstance(file_stem, str) or not file_stem:
        raise ValueError("file_stem must be a non-empty string")
    target_dir = Path(output_dir)
    target_dir.mkdir(parents=True, exist_ok=True)
    json_path = target_dir / f"{file_stem}.json"
    md_path = target_dir / f"{file_stem}.md"
    json_path.write_text(json.dumps(checked_summary, indent=2, ensure_ascii=False), encoding="utf-8")
    validation = _as_mapping(checked_summary.get("dynamic_reassembly_validation", {}), "dynamic_reassembly_validation")
    md = [
        "# ISO 52016-1 Clause 6.5.6 dynamic previous-state matrix reassembly report",
        "",
        f"Package version: `{checked_summary.get('package_version')}`",
        f"Time steps: `{checked_summary.get('time_step_count')}`",
        f"Matrix reassembled from previous state: `{checked_summary.get('matrix_reassembled_from_previous_state')}`",
        f"Solved each step: `{checked_summary.get('solved_reassembled_system_each_step')}`",
        f"Validation status: `{validation.get('valid')}`",
        f"Status: `{checked_summary.get('status')}`",
        "",
        "This report does not claim Clause 7.2 verification, load-control completion, or legal compliance certification.",
    ]
    md_path.write_text("\n".join(md) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}


write_hourly_dynamic_previous_state_reassembly_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the dynamic previous-state matrix reassembly summary.",
    "Clause 6.5.6 dynamic reassembly report output",
    "ISO52016_PROC_6_5_6_DYNAMIC_PREVIOUS_STATE_REPORT_WRITER",
    "report_files = serialize(summary) as JSON and Markdown.",
    "dict[str, str]",
    "tests/test_hourly_dynamic_previous_state_reassembly.py::test_write_hourly_dynamic_previous_state_reassembly_report_files",
    "write_hourly_dynamic_previous_state_reassembly_report_files(summary, tmp_path, 'case')['json'].endswith('.json')",
    "True",
)
