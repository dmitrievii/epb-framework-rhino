"""Single-step result extraction for ISO 52016-1 Clauses 6.5.5 and 6.5.6."""

from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_linear_solution import summarize_hourly_solver_linear_solution_6_5_6_1
from .hourly_load_control import (
    mean_radiant_temperature_c,
    operative_temperature_c,
    split_combined_load_to_heating_cooling_w,
)
from .hourly_state_vector import validate_state_vector_layout_37

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.56_hourly_solver_single_step_result_extraction_clause_6_5_5_6_5_6"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause655_656_single_step_result_extraction.json"


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5.3, 6.5.5.4, 6.5.5.5, and 6.5.6.1
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative result-extraction support for already solved equations

    Mathematical form:
        {mathematical_form}

    Parameters:
        layout:
            Type: dict[str, object]
            Unit: state-vector metadata
            Meaning: Equation (37) state-vector layout containing element-node unknowns and the internal air-temperature unknown.
            Valid range: Valid layout from build_state_vector_layout_37.
            Source: standard_core.hourly_state_vector.
        solution_vector_c:
            Type: sequence[float]
            Unit: °C
            Meaning: Solved Equation (37) state-vector values for one thermal zone and one time interval.
            Valid range: Finite numeric sequence with length equal to layout state_vector_length.
            Source: standard_core.hourly_linear_solution or explicit caller input.
        element_surface_areas_m2:
            Type: list[dict[str, object]] | dict[str, float]
            Unit: m²
            Meaning: Explicit internal-surface area for each building element used in Equation (36) area weighting.
            Valid range: One positive area per element represented in the state-vector layout.
            Source: Clause 6.5.8 geometry/thermal-transmission input or explicit caller input.
        linear_solution_summary:
            Type: dict[str, object]
            Unit: °C and residual metadata
            Meaning: Summary returned by summarize_hourly_solver_linear_solution_6_5_6_1.
            Valid range: Contains valid layout and solved solution_vector_c.
            Source: standard_core.hourly_linear_solution.
        input_data:
            Type: dict[str, object]
            Unit: mixed JSON-compatible input data
            Meaning: Runner-facing block containing either a linear-solution summary, a layout plus solution vector, or v0.55-style linear-solution input.
            Valid range: Must provide all areas and any optional load value explicitly; no hidden defaults are applied.
            Source: examples/minimal_case_example.json or caller.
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
        combined_heating_cooling_load_w:
            Type: float | None
            Unit: W
            Meaning: Optional mode-signed sensible heating/cooling load used only for reporting and split-output placeholders.
            Valid range: finite number if provided; positive heating, negative cooling.
            Source: explicit caller input or upstream Clause 6.5.5 load-control helper.

    Returns:
        Type: {returns}
        Unit: °C, W, m², status metadata, or report paths depending on function
        Meaning: Extracted internal air temperature, internal surface temperatures, mean radiant temperature, operative temperature, load split, summary, metadata, or written report file paths.

    Assumptions:
        - Equation (37) has already been solved for one time interval or is solved by the nested v0.55 linear-solution helper.
        - Internal building-element surface temperature is the inside node, node pli = pln, for each element.
        - Equation (36) uses explicit element areas supplied by the caller.

    Sign convention:
        - Heating/cooling load split uses the existing combined-load convention: positive is heating and negative is cooling.
        - Temperatures are Celsius values; higher temperature is positive on that scale.

    Unit convention:
        - Temperature outputs are °C.
        - Element areas are m².
        - Load outputs are W.

    Applicability:
        - Applies to one solved thermal-zone state vector for one hourly interval.
        - Suitable for reporting one-hour internal air, internal surface, mean radiant, and operative temperature outputs before a time loop exists.

    Limitations:
        - Does not perform heating/cooling load-control iteration.
        - Does not run or advance an hourly time loop.
        - Does not make Clause 7.2 verification cases runnable.

    Raises:
        ValueError: If layout, solution vector, element-area data, load value, or report inputs are invalid.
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


def _validate_layout_and_solution(layout: Mapping[str, Any], solution_vector_c: Sequence[Any]) -> tuple[Mapping[str, Any], list[float]]:
    validation = validate_state_vector_layout_37(layout)
    if not validation.get("valid"):
        raise ValueError("layout must be a valid Equation (37) state-vector layout")
    if isinstance(solution_vector_c, (str, bytes)) or not isinstance(solution_vector_c, Sequence):
        raise ValueError("solution_vector_c must be a numeric sequence")
    solution = [_finite_float(value, f"solution_vector_c[{index}]") for index, value in enumerate(solution_vector_c)]
    expected = int(layout["state_vector_length"])
    if len(solution) != expected:
        raise ValueError("solution_vector_c length must match layout state_vector_length")
    return layout, solution


def _area_map(element_surface_areas_m2: Any) -> dict[str, float]:
    if isinstance(element_surface_areas_m2, Mapping):
        result = {str(key): _finite_float(value, f"element_surface_areas_m2[{key}]") for key, value in element_surface_areas_m2.items()}
    elif isinstance(element_surface_areas_m2, list):
        result: dict[str, float] = {}
        for index, item in enumerate(element_surface_areas_m2):
            record = _as_mapping(item, f"element_surface_areas_m2[{index}]")
            element_id = str(record.get("element_id", "")).strip()
            if not element_id:
                raise ValueError(f"element_surface_areas_m2[{index}].element_id must be non-empty")
            area_value = record.get("area_m2", record.get("internal_surface_area_m2"))
            result[element_id] = _finite_float(area_value, f"element_surface_areas_m2[{index}].area_m2")
    else:
        raise ValueError("element_surface_areas_m2 must be an object map or list of element area records")
    for element_id, area in result.items():
        if area <= 0.0:
            raise ValueError(f"element_surface_areas_m2[{element_id}] must be greater than zero")
    if not result:
        raise ValueError("element_surface_areas_m2 must not be empty")
    return result


def load_hourly_single_step_result_extraction_metadata() -> dict[str, Any]:
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in hourly single-step result-extraction metadata")
    return data


load_hourly_single_step_result_extraction_metadata.__doc__ = _doc(
    "Load concise metadata for the Clause 6.5.5 / 6.5.6 single-step result-extraction module.",
    "Equations (35), (36), and (37) result-extraction metadata",
    "ISO52016_PROC_6_5_5_6_5_6_SINGLE_STEP_RESULT_EXTRACTION_METADATA",
    "Read-only JSON metadata lookup; no thermal result is calculated by the metadata lookup.",
    "dict[str, object]",
    "tests/test_hourly_single_step_result_extraction.py::test_load_hourly_single_step_result_extraction_metadata",
    "load_hourly_single_step_result_extraction_metadata()['package_version'].startswith('v0.56')",
    "True",
)


def extract_internal_air_temperature_from_solution_37_c(
    layout: Mapping[str, Any],
    solution_vector_c: Sequence[Any],
) -> dict[str, Any]:
    layout_checked, solution = _validate_layout_and_solution(layout, solution_vector_c)
    index = int(layout_checked["internal_air_temperature_index"])
    return {
        "audit_id": "ISO52016_PROC_6_5_5_4_INTERNAL_AIR_FROM_EQ37_SOLUTION",
        "standard_reference": "Clauses 6.5.5.4 and 6.5.6.1 / Equation (37)",
        "zone_id": str(layout_checked.get("zone_id", "")),
        "state_vector_index": index,
        "internal_air_temperature_c": solution[index],
        "source": "Equation (37) solved state-vector X internal air-temperature entry",
    }


extract_internal_air_temperature_from_solution_37_c.__doc__ = _doc(
    "Extract the internal air temperature from the solved Equation (37) state vector.",
    "Clause 6.5.5.4 with Equation (37)",
    "ISO52016_PROC_6_5_5_4_INTERNAL_AIR_FROM_EQ37_SOLUTION",
    "theta_int,a,ztc,t = X[index_internal_air_temperature].",
    "dict[str, object]",
    "tests/test_hourly_single_step_result_extraction.py::test_extract_internal_air_temperature_from_solution_37_c",
    "extract_internal_air_temperature_from_solution_37_c(layout, [20.0])['internal_air_temperature_c']",
    "20.0",
)


def extract_internal_surface_temperature_records_36(
    layout: Mapping[str, Any],
    solution_vector_c: Sequence[Any],
    element_surface_areas_m2: Mapping[str, Any] | list[Mapping[str, Any]],
) -> list[dict[str, Any]]:
    layout_checked, solution = _validate_layout_and_solution(layout, solution_vector_c)
    areas = _area_map(element_surface_areas_m2)
    element_max_node: dict[str, int] = {}
    entries = _as_list(layout_checked.get("entries"), "layout.entries")
    for entry_value in entries:
        entry = _as_mapping(entry_value, "layout entry")
        if str(entry.get("variable_kind")) != "element_node":
            continue
        element_id = str(entry.get("element_id", "")).strip()
        node_number = int(entry["node_number"])
        element_max_node[element_id] = max(node_number, element_max_node.get(element_id, 0))
    if not element_max_node:
        raise ValueError("layout contains no element-node entries")
    missing_areas = sorted(set(element_max_node) - set(areas))
    if missing_areas:
        raise ValueError(f"element_surface_areas_m2 missing areas for elements: {missing_areas}")
    records: list[dict[str, Any]] = []
    for entry_value in entries:
        entry = _as_mapping(entry_value, "layout entry")
        if str(entry.get("variable_kind")) != "element_node":
            continue
        element_id = str(entry.get("element_id", "")).strip()
        node_number = int(entry["node_number"])
        if node_number != element_max_node[element_id]:
            continue
        index = int(entry["index"])
        records.append({
            "audit_id": "ISO52016_PROC_6_5_5_5_INTERNAL_SURFACE_FROM_EQ37_SOLUTION",
            "standard_reference": "Clauses 6.5.5.5 and 6.5.6.1 / Equation (37)",
            "zone_id": str(entry.get("zone_id", layout_checked.get("zone_id", ""))),
            "element_id": element_id,
            "internal_surface_node_number": node_number,
            "state_vector_index": index,
            "area_m2": areas[element_id],
            "internal_surface_temperature_c": solution[index],
            "source": "Equation (37) solved state-vector X element node pli = pln",
        })
    records.sort(key=lambda item: str(item["element_id"]))
    return records


extract_internal_surface_temperature_records_36.__doc__ = _doc(
    "Extract internal surface-node temperature records from a solved Equation (37) state vector.",
    "Clause 6.5.5.5 with Equation (36)/(37)",
    "ISO52016_PROC_6_5_5_5_INTERNAL_SURFACE_FROM_EQ37_SOLUTION",
    "theta_pln,el,t = X[index(element el, node pln)].",
    "list[dict[str, object]]",
    "tests/test_hourly_single_step_result_extraction.py::test_extract_internal_surface_temperature_records_36_uses_inside_nodes",
    "extract_internal_surface_temperature_records_36(layout, [18.0, 20.0, 21.0], {'wall': 10.0})[0]['area_m2']",
    "10.0",
)


def mean_radiant_temperature_from_surface_records_36_c(surface_temperature_records: Sequence[Mapping[str, Any]]) -> dict[str, Any]:
    records = [_as_mapping(record, f"surface_temperature_records[{index}]") for index, record in enumerate(surface_temperature_records)]
    if not records:
        raise ValueError("surface_temperature_records must not be empty")
    temperatures = [_finite_float(record["internal_surface_temperature_c"], f"surface_temperature_records[{index}].internal_surface_temperature_c") for index, record in enumerate(records)]
    areas = [_finite_float(record["area_m2"], f"surface_temperature_records[{index}].area_m2") for index, record in enumerate(records)]
    mean_radiant = mean_radiant_temperature_c(temperatures, areas)
    return {
        "audit_id": "ISO52016_EQ_36_FROM_SOLVED_STATE_VECTOR",
        "standard_reference": "Clause 6.5.5.3 / Equation (36)",
        "mean_radiant_temperature_c": mean_radiant,
        "area_weighted_surface_count": len(records),
        "total_area_m2": sum(areas),
        "surface_temperature_records": [dict(record) for record in records],
    }


mean_radiant_temperature_from_surface_records_36_c.__doc__ = _doc(
    "Calculate the Equation (36) mean radiant temperature from extracted internal-surface records.",
    "Equation (36)",
    "ISO52016_EQ_36_FROM_SOLVED_STATE_VECTOR",
    "theta_int,r,mn = sum(A_el * theta_pln,el) / sum(A_el).",
    "dict[str, object]",
    "tests/test_hourly_single_step_result_extraction.py::test_mean_radiant_temperature_from_surface_records_36_c",
    "mean_radiant_temperature_from_surface_records_36_c([{'area_m2':1,'internal_surface_temperature_c':20}])['mean_radiant_temperature_c']",
    "20.0",
)


def operative_temperature_from_air_and_radiant_35_c(
    internal_air_temperature_c: float,
    mean_radiant_temperature_c_value: float,
) -> dict[str, Any]:
    operative = operative_temperature_c(internal_air_temperature_c, mean_radiant_temperature_c_value)
    return {
        "audit_id": "ISO52016_EQ_35_FROM_SOLVED_STATE_VECTOR",
        "standard_reference": "Clause 6.5.5.3 / Equation (35)",
        "internal_air_temperature_c": float(internal_air_temperature_c),
        "mean_radiant_temperature_c": float(mean_radiant_temperature_c_value),
        "operative_temperature_c": operative,
    }


operative_temperature_from_air_and_radiant_35_c.__doc__ = _doc(
    "Calculate the Equation (35) operative temperature from extracted internal air and mean radiant temperatures.",
    "Equation (35)",
    "ISO52016_EQ_35_FROM_SOLVED_STATE_VECTOR",
    "theta_int,op = (theta_int,a + theta_int,r,mn) / 2.",
    "dict[str, object]",
    "tests/test_hourly_single_step_result_extraction.py::test_operative_temperature_from_air_and_radiant_35_c",
    "operative_temperature_from_air_and_radiant_35_c(20.0, 22.0)['operative_temperature_c']",
    "21.0",
)


def build_single_step_result_extraction_summary_35_36_37(input_data: Mapping[str, Any]) -> dict[str, Any]:
    if not isinstance(input_data, Mapping):
        raise ValueError("input_data must be an object")

    if "linear_solution_summary" in input_data:
        linear_summary = _as_mapping(input_data["linear_solution_summary"], "input_data.linear_solution_summary")
    elif "layout" in input_data and "solution_vector_c" in input_data:
        linear_summary = {
            "layout": _as_mapping(input_data["layout"], "input_data.layout"),
            "solution_vector_c": _as_list(input_data["solution_vector_c"], "input_data.solution_vector_c"),
            "linear_solution_validation": {"ready_for_one_hour_solution_reporting": True},
        }
    else:
        linear_summary = summarize_hourly_solver_linear_solution_6_5_6_1(input_data)

    layout = _as_mapping(linear_summary.get("layout"), "linear_summary.layout")
    solution_vector = _as_list(linear_summary.get("solution_vector_c"), "linear_summary.solution_vector_c")
    area_source = input_data.get("element_surface_areas_m2", input_data.get("radiative_surfaces"))
    if area_source is None:
        raise ValueError("input_data must provide element_surface_areas_m2 or radiative_surfaces")

    air = extract_internal_air_temperature_from_solution_37_c(layout, solution_vector)
    surface_records = extract_internal_surface_temperature_records_36(layout, solution_vector, area_source)
    radiant = mean_radiant_temperature_from_surface_records_36_c(surface_records)
    operative = operative_temperature_from_air_and_radiant_35_c(
        air["internal_air_temperature_c"],
        radiant["mean_radiant_temperature_c"],
    )

    combined_load: float | None = None
    if "combined_heating_cooling_load_w" in input_data:
        combined_load = _finite_float(input_data["combined_heating_cooling_load_w"], "input_data.combined_heating_cooling_load_w")
    elif isinstance(input_data.get("zone_air_input"), Mapping) and "heating_cooling_load_w" in input_data["zone_air_input"]:
        combined_load = _finite_float(input_data["zone_air_input"]["heating_cooling_load_w"], "input_data.zone_air_input.heating_cooling_load_w")
    load_split = split_combined_load_to_heating_cooling_w(combined_load) if combined_load is not None else None

    validation = _as_mapping(linear_summary.get("linear_solution_validation", {}), "linear_summary.linear_solution_validation")
    ready = bool(validation.get("ready_for_one_hour_solution_reporting", True))
    return {
        "audit_id": "ISO52016_PROC_6_5_5_6_5_6_SINGLE_STEP_RESULT_EXTRACTION_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clauses": ["6.5.5.3", "6.5.5.4", "6.5.5.5", "6.5.6.1"],
        "equation_references": ["35", "36", "37"],
        "zone_id": str(layout.get("zone_id", "")),
        "internal_air_temperature": air,
        "internal_surface_temperatures": surface_records,
        "mean_radiant_temperature": radiant,
        "operative_temperature": operative,
        "combined_heating_cooling_load_w": combined_load,
        "load_split": load_split,
        "linear_solution_validation": dict(validation),
        "ready_for_single_step_temperature_reporting": ready,
        "complete_hourly_time_loop": False,
        "load_control_iteration_complete": False,
        "clause_7_2_verified": False,
        "status": "single_step_temperatures_extracted_from_one_hour_solution_no_time_loop_no_load_control_no_clause_7_2_verification",
        "release_gate": "hourly_time_loop_load_control_iteration_and_clause_7_2_verification_still_required",
    }


build_single_step_result_extraction_summary_35_36_37.__doc__ = _doc(
    "Build a one-hour result summary from a solved Equation (37) state vector, including air, surface, mean radiant, and operative temperatures.",
    "Equations (35), (36), and (37)",
    "ISO52016_PROC_6_5_5_6_5_6_SINGLE_STEP_RESULT_EXTRACTION_SUMMARY",
    "summary = X -> theta_int,a + theta_pln,el -> theta_int,r,mn -> theta_int,op + optional load split.",
    "dict[str, object]",
    "tests/test_hourly_single_step_result_extraction.py::test_summary_from_linear_solution_input_reports_temperatures_and_gates",
    "build_single_step_result_extraction_summary_35_36_37(input_data)['complete_hourly_time_loop']",
    "False",
)


def write_hourly_single_step_result_extraction_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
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
    op = _as_mapping(summary.get("operative_temperature", {}), "summary.operative_temperature")
    radiant = _as_mapping(summary.get("mean_radiant_temperature", {}), "summary.mean_radiant_temperature")
    air = _as_mapping(summary.get("internal_air_temperature", {}), "summary.internal_air_temperature")
    md_path.write_text(
        "# Clause 6.5.5 / 6.5.6 single-step result extraction\n\n"
        f"Package version: `{PACKAGE_VERSION}`\n\n"
        f"Status: `{summary.get('status')}`\n\n"
        f"Internal air temperature: `{air.get('internal_air_temperature_c')}` °C\n\n"
        f"Mean radiant temperature: `{radiant.get('mean_radiant_temperature_c')}` °C\n\n"
        f"Operative temperature: `{op.get('operative_temperature_c')}` °C\n\n"
        f"Ready for single-step temperature reporting: `{summary.get('ready_for_single_step_temperature_reporting')}`\n\n"
        f"Complete hourly time loop: `{summary.get('complete_hourly_time_loop')}`\n\n"
        f"Load-control iteration complete: `{summary.get('load_control_iteration_complete')}`\n\n"
        f"Clause 7.2 verified: `{summary.get('clause_7_2_verified')}`\n\n"
        f"Release gate: `{summary.get('release_gate')}`\n\n"
        "This report extracts one-hour temperatures from an already solved Equation (37) state vector. It does not run a full hourly time loop or validate Clause 7.2 cases.\n",
        encoding="utf-8",
    )
    return {"json": str(json_path), "markdown": str(md_path)}


write_hourly_single_step_result_extraction_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for one-hour Clause 6.5.5 / 6.5.6 result extraction.",
    "Equations (35), (36), and (37) result-extraction report",
    "ISO52016_PROC_6_5_5_6_5_6_SINGLE_STEP_RESULT_EXTRACTION_WRITE_REPORT",
    "report files = JSON(summary) + concise Markdown release-gate report.",
    "dict[str, str]",
    "tests/test_hourly_single_step_result_extraction.py::test_write_hourly_single_step_result_extraction_report_files",
    "write_hourly_single_step_result_extraction_report_files(summary, tmp_path, 'case')['json'].endswith('.json')",
    "True",
)
