"""Linear solution utilities for ISO 52016-1 Clause 6.5.6.1 Equation (37)."""

from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_full_matrix_assembly import (
    assemble_full_hourly_matrix_37_38_to_42,
    build_full_hourly_matrix_row_specs_38_to_42,
    evaluate_full_hourly_matrix_residuals_37,
    summarize_hourly_solver_full_matrix_assembly_6_5_6,
)
from .hourly_state_vector import build_state_vector_layout_37, validate_state_vector_layout_37

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.55_hourly_solver_linear_solution_clause_6_5_6_1"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6561_hourly_linear_solution.json"


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.1
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative equation implementation support

    Mathematical form:
        {mathematical_form}

    Parameters:
        matrix_a:
            Type: list[list[float]]
            Unit: mixed row coefficients
            Meaning: Square Matrix A from Equation (37) for one thermal zone and one time interval.
            Valid range: Non-empty square matrix with finite numeric coefficients and non-singular pivot structure.
            Source: standard_core.hourly_full_matrix_assembly or explicit caller input.
        vector_b:
            Type: list[float]
            Unit: mixed right-hand-side terms
            Meaning: State vector B from Equation (37) for one thermal zone and one time interval.
            Valid range: Length equal to the Matrix A dimension; finite numeric values.
            Source: standard_core.hourly_full_matrix_assembly or explicit caller input.
        layout:
            Type: dict[str, object] | None
            Unit: state-vector metadata
            Meaning: Equation (37) state-vector layout used to map solution values to element-node and internal-air temperatures.
            Valid range: Valid layout from build_state_vector_layout_37 if supplied.
            Source: standard_core.hourly_state_vector.
        solution_vector_c:
            Type: list[float]
            Unit: °C
            Meaning: Solved Equation (37) node-temperature vector X.
            Valid range: Length equal to Matrix A dimension; finite numeric values.
            Source: solve_linear_system_37.
        assembly:
            Type: dict[str, object]
            Unit: Matrix A / Vector B metadata and coefficients
            Meaning: Full one-hour Matrix A / Vector B assembly result.
            Valid range: Complete row coverage from Equation (38) and Equations (39)-(42).
            Source: standard_core.hourly_full_matrix_assembly.
        input_data:
            Type: dict[str, object]
            Unit: mixed JSON-compatible input data
            Meaning: Runner-facing block containing either direct matrix_a/vector_b data or v0.54-style matrix-assembly inputs.
            Valid range: Must provide explicit values; no hidden default choices are applied.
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
        pivot_tolerance:
            Type: float
            Unit: same as row coefficient magnitude
            Meaning: Minimum acceptable absolute pivot magnitude in Gaussian elimination.
            Valid range: Positive finite number.
            Source: explicit caller input or function default.

    Returns:
        Type: {returns}
        Unit: °C, residual units, status metadata, or report paths depending on function
        Meaning: Solved state-vector temperatures, mapped temperature records, residual diagnostics, solution validation, metadata, summary, or written report file paths.

    Assumptions:
        - Matrix A and Vector B have already been assembled from audited Equation (38) and Equations (39)-(42) row helpers or are supplied explicitly by the caller.
        - This module solves one linear system for one thermal zone and one hourly time interval only.
        - The solution vector is interpreted as Celsius node temperatures because the Equation (37) state vector contains node temperatures.

    Sign convention:
        - Matrix signs are not modified by this solver; the sign convention is inherited from the assembled Equation (38)-(42) rows.
        - Residual diagnostics use residual = A × X - B.

    Unit convention:
        - Solution values are reported as °C node temperatures.
        - Row coefficients and right-hand-side units remain those of their source rows.
        - Residuals are reported in the units of the original matrix rows.

    Applicability:
        - Applies only after the Matrix A / Vector B row container is complete and ready for the linear solution step.
        - Suitable for a one-hour direct solve; hourly time-loop and load-control iteration are separate release gates.

    Limitations:
        - Does not perform heating/cooling load-control iteration.
        - Does not advance previous-hour node states in a time loop.
        - Does not make Clause 7.2 verification cases runnable.

    Raises:
        ValueError: If inputs are non-numeric, non-square, dimensionally inconsistent, singular, or invalid for reporting.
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


def _normalize_matrix_vector(matrix_a: Sequence[Sequence[Any]], vector_b: Sequence[Any]) -> tuple[list[list[float]], list[float]]:
    if isinstance(matrix_a, (str, bytes)) or not isinstance(matrix_a, Sequence):
        raise ValueError("matrix_a must be a non-empty square matrix")
    if isinstance(vector_b, (str, bytes)) or not isinstance(vector_b, Sequence):
        raise ValueError("vector_b must be a numeric sequence")
    matrix: list[list[float]] = []
    for i, row in enumerate(matrix_a):
        if isinstance(row, (str, bytes)) or not isinstance(row, Sequence):
            raise ValueError(f"matrix_a[{i}] must be a sequence")
        matrix.append([_finite_float(value, f"matrix_a[{i}][{j}]") for j, value in enumerate(row)])
    vector = [_finite_float(value, f"vector_b[{i}]") for i, value in enumerate(vector_b)]
    n = len(matrix)
    if n == 0:
        raise ValueError("matrix_a must be non-empty")
    if len(vector) != n:
        raise ValueError("vector_b length must equal matrix_a dimension")
    for i, row in enumerate(matrix):
        if len(row) != n:
            raise ValueError(f"matrix_a must be square; row {i} has length {len(row)} instead of {n}")
    return matrix, vector


def load_hourly_linear_solution_metadata() -> dict[str, Any]:
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in hourly linear solution metadata")
    return data


load_hourly_linear_solution_metadata.__doc__ = _doc(
    "Load concise metadata for the Clause 6.5.6.1 Equation (37) linear solution module.",
    "Equation (37) linear solution metadata",
    "ISO52016_PROC_6_5_6_1_EQ37_LINEAR_SOLVE_METADATA",
    "Read-only JSON metadata lookup for the separate Equation (37) solve step.",
    "dict[str, object]",
    "tests/test_hourly_linear_solution.py::test_load_hourly_linear_solution_metadata",
    "load_hourly_linear_solution_metadata()['equation_reference']",
    "'37'",
)


def solve_linear_system_37(
    matrix_a: Sequence[Sequence[Any]],
    vector_b: Sequence[Any],
    *,
    pivot_tolerance: float = 1.0e-12,
) -> list[float]:
    matrix, vector = _normalize_matrix_vector(matrix_a, vector_b)
    tolerance = _finite_float(pivot_tolerance, "pivot_tolerance")
    if tolerance <= 0:
        raise ValueError("pivot_tolerance must be positive")
    n = len(matrix)
    a = [row[:] for row in matrix]
    b = vector[:]

    for col in range(n):
        pivot_row = max(range(col, n), key=lambda row_index: abs(a[row_index][col]))
        pivot_value = a[pivot_row][col]
        if abs(pivot_value) <= tolerance:
            raise ValueError("matrix_a is singular or ill-conditioned for the selected pivot_tolerance")
        if pivot_row != col:
            a[col], a[pivot_row] = a[pivot_row], a[col]
            b[col], b[pivot_row] = b[pivot_row], b[col]
        pivot = a[col][col]
        for row in range(col + 1, n):
            factor = a[row][col] / pivot
            if factor == 0.0:
                continue
            a[row][col] = 0.0
            for j in range(col + 1, n):
                a[row][j] -= factor * a[col][j]
            b[row] -= factor * b[col]

    x = [0.0 for _ in range(n)]
    for row in range(n - 1, -1, -1):
        diagonal = a[row][row]
        if abs(diagonal) <= tolerance:
            raise ValueError("matrix_a is singular or ill-conditioned during back substitution")
        rhs = b[row] - sum(a[row][j] * x[j] for j in range(row + 1, n))
        x[row] = rhs / diagonal
    return x


solve_linear_system_37.__doc__ = _doc(
    "Solve the one-hour Equation (37) linear system Matrix A × Vector X = Vector B.",
    "Equation (37)",
    "ISO52016_PROC_6_5_6_1_EQ37_LINEAR_SOLVE",
    "[A] × [X] = [B], solved by Gaussian elimination with partial pivoting.",
    "list[float]",
    "tests/test_hourly_linear_solution.py::test_solve_linear_system_37_solves_simple_2x2_case",
    "solve_linear_system_37([[2.0, 0.0], [0.0, 4.0]], [6.0, 8.0])",
    "[3.0, 2.0]",
)


def validate_linear_solution_37(
    matrix_a: Sequence[Sequence[Any]],
    vector_b: Sequence[Any],
    solution_vector_c: Sequence[Any],
    *,
    residual_tolerance: float = 1.0e-9,
    layout: Mapping[str, Any] | None = None,
) -> dict[str, Any]:
    matrix, vector = _normalize_matrix_vector(matrix_a, vector_b)
    if isinstance(solution_vector_c, (str, bytes)) or not isinstance(solution_vector_c, Sequence):
        raise ValueError("solution_vector_c must be a numeric sequence")
    solution = [_finite_float(value, f"solution_vector_c[{i}]") for i, value in enumerate(solution_vector_c)]
    tolerance = _finite_float(residual_tolerance, "residual_tolerance")
    if tolerance < 0:
        raise ValueError("residual_tolerance must be non-negative")
    if len(solution) != len(vector):
        raise ValueError("solution_vector_c length must equal vector_b length")
    residuals: list[float] = []
    for row, rhs in zip(matrix, vector, strict=True):
        lhs = sum(coef * value for coef, value in zip(row, solution, strict=True))
        residuals.append(lhs - rhs)
    abs_residuals = [abs(value) for value in residuals]
    layout_valid = None
    if layout is not None:
        layout_validation = validate_state_vector_layout_37(layout)
        layout_valid = bool(layout_validation.get("valid")) and int(layout["state_vector_length"]) == len(solution)
    errors: list[str] = []
    if any(value > tolerance for value in abs_residuals):
        errors.append("maximum absolute residual exceeds residual_tolerance")
    if layout_valid is False:
        errors.append("layout is invalid or layout state-vector length does not match solution length")
    return {
        "valid": not errors,
        "dimension": len(solution),
        "residuals": residuals,
        "absolute_residuals": abs_residuals,
        "max_abs_residual": max(abs_residuals) if abs_residuals else 0.0,
        "residual_tolerance": tolerance,
        "layout_valid": layout_valid,
        "ready_for_one_hour_solution_reporting": not errors,
        "complete_hourly_time_loop": False,
        "load_control_iteration_complete": False,
        "clause_7_2_verified": False,
        "errors": errors,
        "release_gate": "linear_system_solved_for_one_hour_only_no_time_loop_no_load_control_no_clause_7_2_verification",
    }


validate_linear_solution_37.__doc__ = _doc(
    "Validate a solved Equation (37) state vector against Matrix A and Vector B residuals.",
    "Equation (37) residual check",
    "ISO52016_PROC_6_5_6_1_EQ37_LINEAR_VALIDATE",
    "residual = A × X - B; valid if max(|residual|) ≤ tolerance and optional layout length matches.",
    "dict[str, object]",
    "tests/test_hourly_linear_solution.py::test_validate_linear_solution_37_reports_small_residual",
    "validate_linear_solution_37([[2.0]], [6.0], [3.0])['valid']",
    "True",
)


def extract_node_temperatures_from_solution_37(
    layout: Mapping[str, Any],
    solution_vector_c: Sequence[Any],
) -> list[dict[str, Any]]:
    validation = validate_state_vector_layout_37(layout)
    if not validation.get("valid"):
        raise ValueError("layout must be a valid Equation (37) state-vector layout")
    if isinstance(solution_vector_c, (str, bytes)) or not isinstance(solution_vector_c, Sequence):
        raise ValueError("solution_vector_c must be a numeric sequence")
    solution = [_finite_float(value, f"solution_vector_c[{i}]") for i, value in enumerate(solution_vector_c)]
    if len(solution) != int(layout["state_vector_length"]):
        raise ValueError("solution_vector_c length must match layout state_vector_length")
    entries = _as_list(layout.get("entries"), "layout.entries")
    records: list[dict[str, Any]] = []
    for entry in entries:
        item = _as_mapping(entry, "layout entry")
        index = int(item["index"])
        quantity = str(item.get("quantity") or item.get("variable_kind"))
        unknown_id = str(item.get("unknown_id") or item.get("standard_symbol") or f"state_{index}")
        records.append({
            "index": index,
            "unknown_id": unknown_id,
            "zone_id": str(item.get("zone_id", layout.get("zone_id", ""))),
            "element_id": item.get("element_id"),
            "node_number": item.get("node_number"),
            "node_position": item.get("node_position"),
            "quantity": quantity,
            "temperature_c": solution[index],
        })
    return records


extract_node_temperatures_from_solution_37.__doc__ = _doc(
    "Map the Equation (37) solved state-vector values to node-temperature records using the audited state-vector layout.",
    "Equation (37) state-vector X",
    "ISO52016_PROC_6_5_6_1_EQ37_EXTRACT_NODE_TEMPERATURES",
    "temperature_record_i = layout.entry_i + X_i.",
    "list[dict[str, object]]",
    "tests/test_hourly_linear_solution.py::test_extract_node_temperatures_from_solution_37_maps_air_temperature",
    "extract_node_temperatures_from_solution_37(layout, [20.0])[-1]['temperature_c']",
    "20.0",
)


def summarize_hourly_solver_linear_solution_6_5_6_1(input_data: Mapping[str, Any]) -> dict[str, Any]:
    if not isinstance(input_data, Mapping):
        raise ValueError("input_data must be an object")

    layout: Mapping[str, Any] | None = None
    assembly: Mapping[str, Any] | None = None
    row_specs = None

    if "matrix_a" in input_data or "vector_b" in input_data:
        if "matrix_a" not in input_data or "vector_b" not in input_data:
            raise ValueError("matrix_a and vector_b must both be provided for direct Equation (37) input")
        matrix_a = _as_list(input_data["matrix_a"], "input_data.matrix_a")
        vector_b = _as_list(input_data["vector_b"], "input_data.vector_b")
        layout_value = input_data.get("layout")
        if layout_value is not None:
            layout = _as_mapping(layout_value, "input_data.layout")
    else:
        zone_id = str(input_data.get("zone_id", "ztc_1")).strip() or "ztc_1"
        element_node_specs = _as_list(input_data.get("element_node_specs"), "input_data.element_node_specs")
        layout = build_state_vector_layout_37(element_node_specs=element_node_specs, zone_id=zone_id)
        row_specs = build_full_hourly_matrix_row_specs_38_to_42(
            layout=layout,
            zone_air_input=_as_mapping(input_data.get("zone_air_input"), "input_data.zone_air_input"),
            element_row_inputs=_as_list(input_data.get("element_row_inputs"), "input_data.element_row_inputs"),
            radiative_surfaces=_as_list(input_data.get("radiative_surfaces"), "input_data.radiative_surfaces"),
            common_terms=_as_mapping(input_data.get("common_terms", {}), "input_data.common_terms"),
        )
        assembly = assemble_full_hourly_matrix_37_38_to_42(layout, row_specs)
        matrix_a = _as_list(assembly["matrix_a"], "assembly.matrix_a")
        vector_b = _as_list(assembly["vector_b"], "assembly.vector_b")

    pivot_tolerance = float(input_data.get("pivot_tolerance", 1.0e-12))
    residual_tolerance = float(input_data.get("residual_tolerance", 1.0e-8))
    solution = solve_linear_system_37(matrix_a, vector_b, pivot_tolerance=pivot_tolerance)
    validation = validate_linear_solution_37(matrix_a, vector_b, solution, residual_tolerance=residual_tolerance, layout=layout)
    temperature_records = extract_node_temperatures_from_solution_37(layout, solution) if layout is not None else []
    row_residuals = None
    if row_specs is not None:
        row_residuals = evaluate_full_hourly_matrix_residuals_37(row_specs, solution)

    summary: dict[str, Any] = {
        "audit_id": "ISO52016_PROC_6_5_6_1_EQ37_LINEAR_SOLUTION_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "6.5.6.1",
        "equation_reference": "37",
        "solver_method": "gaussian_elimination_with_partial_pivoting",
        "matrix_dimension": len(solution),
        "solution_vector_c": solution,
        "node_temperatures": temperature_records,
        "linear_solution_validation": validation,
        "row_residuals": row_residuals,
        "layout": layout,
        "ready_for_one_hour_solution_reporting": validation["ready_for_one_hour_solution_reporting"],
        "complete_hourly_time_loop": False,
        "load_control_iteration_complete": False,
        "clause_7_2_verified": False,
        "status": "equation_37_solved_for_one_hour_only_no_time_loop_no_load_control_no_clause_7_2_verification",
        "release_gate": "hourly_time_loop_load_control_and_clause_7_2_verification_still_required",
    }
    if bool(input_data.get("include_matrix_values", False)):
        matrix, vector = _normalize_matrix_vector(matrix_a, vector_b)
        summary["matrix_a"] = matrix
        summary["vector_b"] = vector
    return summary


summarize_hourly_solver_linear_solution_6_5_6_1.__doc__ = _doc(
    "Build or accept the Equation (37) Matrix A / Vector B system and solve the one-hour state-vector temperatures.",
    "Equation (37) linear solution summary",
    "ISO52016_PROC_6_5_6_1_EQ37_LINEAR_SOLUTION_SUMMARY",
    "summary = solve(A, B) + residual validation + layout-based node-temperature extraction + release gates.",
    "dict[str, object]",
    "tests/test_hourly_linear_solution.py::test_summary_solves_full_matrix_input_and_keeps_release_gates",
    "summarize_hourly_solver_linear_solution_6_5_6_1(input_data)['matrix_dimension'] > 0",
    "True",
)


def write_hourly_linear_solution_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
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
    validation = _as_mapping(summary.get("linear_solution_validation", {}), "summary.linear_solution_validation")
    md_path.write_text(
        "# Clause 6.5.6.1 Equation (37) linear solution\n\n"
        f"Package version: `{PACKAGE_VERSION}`\n\n"
        f"Status: `{summary.get('status')}`\n\n"
        f"Matrix dimension: `{summary.get('matrix_dimension')}`\n\n"
        f"Maximum absolute residual: `{validation.get('max_abs_residual')}`\n\n"
        f"Ready for one-hour solution reporting: `{summary.get('ready_for_one_hour_solution_reporting')}`\n\n"
        f"Complete hourly time loop: `{summary.get('complete_hourly_time_loop')}`\n\n"
        f"Load-control iteration complete: `{summary.get('load_control_iteration_complete')}`\n\n"
        f"Clause 7.2 verified: `{summary.get('clause_7_2_verified')}`\n\n"
        f"Release gate: `{summary.get('release_gate')}`\n\n"
        "This report solves Equation (37) for one time interval only. It does not run the hourly time loop, perform load-control iteration, or validate Clause 7.2 cases.\n",
        encoding="utf-8",
    )
    return {"json": str(json_path), "markdown": str(md_path)}


write_hourly_linear_solution_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the Clause 6.5.6.1 Equation (37) one-hour linear solution summary.",
    "Equation (37) linear solution report",
    "ISO52016_PROC_6_5_6_1_EQ37_LINEAR_WRITE_REPORT",
    "report files = JSON(summary) + concise Markdown release-gate report.",
    "dict[str, str]",
    "tests/test_hourly_linear_solution.py::test_write_hourly_linear_solution_report_files",
    "write_hourly_linear_solution_report_files({'status':'x','matrix_dimension':1,'linear_solution_validation':{}}, tmp_path, 'case')['json'].endswith('.json')",
    "True",
)
