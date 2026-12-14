"""Matrix A / Vector B assembly scaffold for ISO 52016-1 Clause 6.5.6.2 and 6.5.6.3."""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_state_vector import build_state_vector_layout_37, validate_state_vector_layout_37

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.47_hourly_solver_matrix_assembly_scaffold_clause_6_5_6_2_6_5_6_3"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6562_6563_hourly_matrix_assembly_scaffold.json"


@dataclass(frozen=True)
class MatrixAssemblyRowSpec:
    """
    Summary:
        Input data structure for one explicit row to be inserted into the Clause 6.5.6 Equation (37) matrix scaffold.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.2 and 6.5.6.3
        Table/Equation: Equations (38) to (42) row placeholders for Equation (37)
        Audit ID: ISO52016_PROC_6_5_6_2_6_5_6_3_MATRIX_ROW_SPEC

    Fields:
        row_id:
            Type: str
            Unit: identifier
            Meaning: Stable row identifier for traceability and diagnostics.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        row_index:
            Type: int
            Unit: zero-based matrix row index
            Meaning: Row index in Matrix A and Vector B.
            Required: yes
            Default: none
            Valid range: Integer greater than or equal to 0 and less than matrix size.
        equation_reference:
            Type: str
            Unit: standard reference
            Meaning: Equation or procedure represented by the row.
            Required: yes
            Default: none
            Valid range: 38, 39, 40, 41, 42, or explicit scaffold reference.
        row_kind:
            Type: str
            Unit: category
            Meaning: Type of balance row represented.
            Required: yes
            Default: none
            Valid range: zone_air_balance, element_internal_surface, element_internal_node, element_external_surface, internal_partition_override, explicit_scaffold.
        coefficient_by_index:
            Type: dict[int, float]
            Unit: equation coefficient
            Meaning: Non-zero Matrix A coefficients keyed by zero-based state-vector column index.
            Required: yes
            Default: none
            Valid range: Numeric coefficients with column indices within matrix size.
        rhs_value:
            Type: float
            Unit: equation right-hand-side unit
            Meaning: Vector B value for the row, supplied explicitly by the caller.
            Required: yes
            Default: none
            Valid range: Finite numeric value.
        notes:
            Type: str
            Unit: text
            Meaning: Traceability note describing what is, and is not, implemented for the row.
            Required: no
            Default: empty string
            Valid range: Any concise text.

    Validation:
        - row_index and coefficient column indices must be within the matrix size.
        - coefficient_by_index must not be empty.
        - equation_reference and row_kind must be explicit.

    Used by:
        - standard_core.hourly_matrix_assembly_scaffold.assemble_matrix_from_row_specs_37
        - standard_core.hourly_matrix_assembly_scaffold.validate_matrix_assembly_scaffold_37
    """

    row_id: str
    row_index: int
    equation_reference: str
    row_kind: str
    coefficient_by_index: Mapping[int, float]
    rhs_value: float
    notes: str = ""


@dataclass(frozen=True)
class MatrixAssemblyScaffoldStatus:
    """
    Summary:
        Validation status for a Clause 6.5.6 Matrix A / Vector B assembly scaffold.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.2 and 6.5.6.3
        Table/Equation: Equation (37) matrix completeness status
        Audit ID: ISO52016_PROC_6_5_6_2_6_5_6_3_MATRIX_STATUS

    Fields:
        valid:
            Type: bool
            Unit: boolean
            Meaning: True if the scaffold dimensions, row indices, and release gate are internally consistent.
            Required: yes
            Default: none
            Valid range: true or false.
        matrix_size:
            Type: int
            Unit: row/column count
            Meaning: Square matrix size taken from the state-vector length.
            Required: yes
            Default: none
            Valid range: Integer greater than zero.
        inserted_row_count:
            Type: int
            Unit: row count
            Meaning: Number of explicit rows inserted in the matrix scaffold.
            Required: yes
            Default: none
            Valid range: 0 to matrix_size.
        missing_row_indices:
            Type: tuple[int, ...]
            Unit: zero-based row indices
            Meaning: Rows that still have no explicit row specification.
            Required: yes
            Default: empty tuple
            Valid range: Row indices within matrix size.
        blocker:
            Type: str
            Unit: text
            Meaning: Release-gate explanation preventing full-solver claims.
            Required: yes
            Default: none
            Valid range: Non-empty text.

    Validation:
        - Tests verify complete and partial row sets are distinguished.
        - Tests verify duplicated and out-of-range rows are rejected before this status is built.

    Used by:
        - standard_core.hourly_matrix_assembly_scaffold.validate_matrix_assembly_scaffold_37
        - standard_core.hourly_matrix_assembly_scaffold.summarize_hourly_solver_matrix_assembly_scaffold_6_5_6_2_6_5_6_3
    """

    valid: bool
    matrix_size: int
    inserted_row_count: int
    missing_row_indices: tuple[int, ...]
    blocker: str


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.2 and 6.5.6.3
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: implementation scaffold for normative hourly matrix-balance equations

    Mathematical form:
        {mathematical_form}

    Parameters:
        layout:
            Type: dict[str, object]
            Unit: state-vector metadata
            Meaning: Equation (37) state-vector layout produced by Clause 6.5.6.1 helper functions.
            Valid range: Valid layout with matrix_required_shape and entries.
            Source: standard_core.hourly_state_vector.build_state_vector_layout_37.
        row_specs:
            Type: list[dict[str, object]] | list[MatrixAssemblyRowSpec]
            Unit: matrix-row metadata
            Meaning: Explicit Matrix A / Vector B rows to insert into the scaffold.
            Valid range: Zero or more rows with in-range row and column indices.
            Source: caller or example JSON.
        row_spec:
            Type: dict[str, object] | MatrixAssemblyRowSpec
            Unit: matrix-row metadata
            Meaning: One explicit balance-row placeholder for Clause 6.5.6.2 or 6.5.6.3.
            Valid range: Non-empty row_id, equation_reference, row_kind, coefficient_by_index, and numeric rhs_value.
            Source: caller.
        input_data:
            Type: dict[str, object]
            Unit: dimensionless metadata
            Meaning: Runner-facing input block containing element_node_specs and optional explicit row specifications.
            Valid range: Object with explicit state-vector and row-spec declarations.
            Source: caller or example JSON.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory for report output.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Prefix used for generated JSON and Markdown report files.
            Valid range: Non-empty string.
            Source: caller.

    Returns:
        Type: {returns}
        Unit: dimensionless metadata; matrix coefficients as supplied by caller
        Meaning: Matrix scaffold metadata, initialized arrays, row placeholders, validation status, or report file paths.

    Assumptions:
        - This module does not derive the complete coefficients of Equations (38) to (42); coefficients must be supplied explicitly or generated by later audited equation modules.
        - State-vector layout comes from the v0.46 Clause 6.5.6.1 indexing helper.
        - A partial scaffold is allowed for audit planning, but it is not treated as a runnable hourly solver.

    Sign convention:
        - The scaffold stores coefficients exactly as supplied by the caller; it does not reinterpret signs.
        - Future Equation (38) load terms must preserve the package convention: heating positive, cooling negative.

    Unit convention:
        - Row coefficients and right-hand-side values keep the units of the corresponding balance equation terms.
        - Matrix dimensions and indices are dimensionless integers.

    Applicability:
        - Applies to the Matrix A / Vector B assembly route for one thermal zone at one hourly time interval.
        - Suitable as a controlled scaffold before deriving full numerical coefficients for Equations (38) to (42).

    Limitations:
        - Does not solve Matrix A × Vector X = Vector B.
        - Does not compute zone air balance coefficients, long-wave surface-exchange coefficients, or building-element node coefficients.
        - Does not make Clause 7.2 verification cases runnable.

    Raises:
        ValueError: If layout, row specifications, indices, or coefficient mappings are structurally invalid.
        OSError: If report file writing fails for filesystem reasons.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - not_applicable_matrix_scaffold_only

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def _matrix_size_from_layout(layout: Mapping[str, Any]) -> int:
    status = validate_state_vector_layout_37(layout)
    if not status.get("valid"):
        raise ValueError(f"invalid state-vector layout for matrix assembly: {status.get('errors')}")
    matrix_required_shape = layout.get("matrix_required_shape")
    if not isinstance(matrix_required_shape, list) or len(matrix_required_shape) != 2:
        raise ValueError("layout.matrix_required_shape must be a two-item list")
    rows, cols = int(matrix_required_shape[0]), int(matrix_required_shape[1])
    if rows != cols or rows <= 0:
        raise ValueError("matrix_required_shape must describe a positive square matrix")
    return rows


def _normalize_coefficients(coefficient_by_index: Mapping[Any, Any], matrix_size: int) -> dict[int, float]:
    if not isinstance(coefficient_by_index, Mapping) or not coefficient_by_index:
        raise ValueError("coefficient_by_index must be a non-empty mapping")
    coefficients: dict[int, float] = {}
    for raw_index, raw_value in coefficient_by_index.items():
        index = int(raw_index)
        if index < 0 or index >= matrix_size:
            raise ValueError(f"coefficient column index out of range: {index}")
        value = float(raw_value)
        if value != value or value in {float("inf"), float("-inf")}:
            raise ValueError("coefficient values must be finite numbers")
        coefficients[index] = value
    return coefficients


def _normalize_row_spec(row_spec: Mapping[str, Any] | MatrixAssemblyRowSpec, matrix_size: int) -> MatrixAssemblyRowSpec:
    if isinstance(row_spec, MatrixAssemblyRowSpec):
        candidate = row_spec
    elif isinstance(row_spec, Mapping):
        candidate = MatrixAssemblyRowSpec(
            row_id=str(row_spec.get("row_id", "")).strip(),
            row_index=int(row_spec.get("row_index", -1)),
            equation_reference=str(row_spec.get("equation_reference", "")).strip(),
            row_kind=str(row_spec.get("row_kind", "explicit_scaffold")).strip(),
            coefficient_by_index=row_spec.get("coefficient_by_index", {}),
            rhs_value=float(row_spec.get("rhs_value", 0.0)),
            notes=str(row_spec.get("notes", "")),
        )
    else:
        raise ValueError("row_spec must be a mapping or MatrixAssemblyRowSpec")
    if not candidate.row_id:
        raise ValueError("row_id must be a non-empty string")
    if candidate.row_index < 0 or candidate.row_index >= matrix_size:
        raise ValueError(f"row_index out of range: {candidate.row_index}")
    if not candidate.equation_reference:
        raise ValueError("equation_reference must be a non-empty string")
    if not candidate.row_kind:
        raise ValueError("row_kind must be a non-empty string")
    rhs_value = float(candidate.rhs_value)
    if rhs_value != rhs_value or rhs_value in {float("inf"), float("-inf")}:
        raise ValueError("rhs_value must be finite")
    coefficients = _normalize_coefficients(candidate.coefficient_by_index, matrix_size)
    return MatrixAssemblyRowSpec(
        row_id=candidate.row_id,
        row_index=candidate.row_index,
        equation_reference=candidate.equation_reference,
        row_kind=candidate.row_kind,
        coefficient_by_index=coefficients,
        rhs_value=rhs_value,
        notes=candidate.notes,
    )


def load_hourly_matrix_assembly_scaffold_metadata() -> dict[str, Any]:
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in hourly matrix assembly scaffold metadata")
    return data


load_hourly_matrix_assembly_scaffold_metadata.__doc__ = _doc(
    "Load Clause 6.5.6.2/6.5.6.3 matrix assembly scaffold metadata.",
    "Equations (38) to (42) scaffold metadata",
    "ISO52016_PROC_6_5_6_2_6_5_6_3_MATRIX_METADATA",
    "Read-only metadata lookup; no matrix row is solved.",
    "dict[str, object]",
    "tests/test_hourly_matrix_assembly_scaffold.py::test_load_hourly_matrix_assembly_scaffold_metadata",
    "load_hourly_matrix_assembly_scaffold_metadata()['clause']",
    "'6.5.6.2/6.5.6.3'",
)


def initialize_empty_matrix_assembly_37(layout: Mapping[str, Any]) -> dict[str, Any]:
    matrix_size = _matrix_size_from_layout(layout)
    matrix_a = [[0.0 for _ in range(matrix_size)] for _ in range(matrix_size)]
    vector_b = [0.0 for _ in range(matrix_size)]
    return {
        "audit_id": "ISO52016_PROC_6_5_6_2_6_5_6_3_EMPTY_MATRIX",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "6.5.6.2/6.5.6.3",
        "equation": "37 scaffold using row placeholders for Equations 38 to 42",
        "matrix_size": matrix_size,
        "matrix_a": matrix_a,
        "vector_b": vector_b,
        "inserted_rows": [],
        "release_gate": "empty_matrix_no_equation_38_to_42_coefficients_derived_no_hourly_solution",
    }


initialize_empty_matrix_assembly_37.__doc__ = _doc(
    "Initialize a zero-filled Matrix A and Vector B container from a valid Equation (37) state-vector layout.",
    "Equation (37) Matrix A and Vector B empty scaffold",
    "ISO52016_PROC_6_5_6_2_6_5_6_3_EMPTY_MATRIX",
    "A = zeros(n,n), B = zeros(n), where n = len(X).",
    "dict[str, object]",
    "tests/test_hourly_matrix_assembly_scaffold.py::test_initialize_empty_matrix_assembly_uses_layout_size",
    "layout = build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 2}]); initialize_empty_matrix_assembly_37(layout)['matrix_size']",
    "3",
)


def build_zone_air_balance_row_scaffold_38(layout: Mapping[str, Any], row_spec: Mapping[str, Any] | MatrixAssemblyRowSpec) -> MatrixAssemblyRowSpec:
    matrix_size = _matrix_size_from_layout(layout)
    row = _normalize_row_spec(row_spec, matrix_size)
    if row.equation_reference != "38":
        raise ValueError("zone air-balance scaffold rows must use equation_reference='38'")
    if row.row_kind != "zone_air_balance":
        raise ValueError("zone air-balance scaffold rows must use row_kind='zone_air_balance'")
    return row


build_zone_air_balance_row_scaffold_38.__doc__ = _doc(
    "Normalize and validate a caller-supplied zone-air balance row placeholder for Equation (38).",
    "Equation (38) zone-level energy balance row scaffold",
    "ISO52016_PROC_6_5_6_2_ZONE_AIR_ROW_SCAFFOLD",
    "row(A,B) = caller supplied coefficients for the zone-air balance row; full coefficient derivation is deferred.",
    "MatrixAssemblyRowSpec",
    "tests/test_hourly_matrix_assembly_scaffold.py::test_build_specialized_row_scaffolds_validate_equation_and_kind",
    "layout = build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 2}]); build_zone_air_balance_row_scaffold_38(layout, {'row_id': 'air', 'row_index': 2, 'equation_reference': '38', 'row_kind': 'zone_air_balance', 'coefficient_by_index': {2: 1}, 'rhs_value': 20}).row_kind",
    "'zone_air_balance'",
)


def build_element_balance_row_scaffold_39_to_42(layout: Mapping[str, Any], row_spec: Mapping[str, Any] | MatrixAssemblyRowSpec) -> MatrixAssemblyRowSpec:
    matrix_size = _matrix_size_from_layout(layout)
    row = _normalize_row_spec(row_spec, matrix_size)
    allowed = {
        "39": "element_internal_surface",
        "40": "element_internal_node",
        "41": "element_external_surface",
        "42": "internal_partition_override",
    }
    if row.equation_reference not in allowed:
        raise ValueError("element-balance scaffold rows must use equation_reference 39, 40, 41, or 42")
    if row.row_kind != allowed[row.equation_reference]:
        raise ValueError(f"row_kind for Equation {row.equation_reference} must be {allowed[row.equation_reference]!r}")
    return row


build_element_balance_row_scaffold_39_to_42.__doc__ = _doc(
    "Normalize and validate a caller-supplied building-element balance row placeholder for Equations (39) to (42).",
    "Equations (39) to (42) building-element balance row scaffolds",
    "ISO52016_PROC_6_5_6_3_ELEMENT_ROW_SCAFFOLD",
    "row(A,B) = caller supplied coefficients for element internal-surface, internal-node, external-surface, or internal-partition rows.",
    "MatrixAssemblyRowSpec",
    "tests/test_hourly_matrix_assembly_scaffold.py::test_build_specialized_row_scaffolds_validate_equation_and_kind",
    "layout = build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 2}]); build_element_balance_row_scaffold_39_to_42(layout, {'row_id': 'wall_ext', 'row_index': 0, 'equation_reference': '41', 'row_kind': 'element_external_surface', 'coefficient_by_index': {0: 1}, 'rhs_value': 5}).equation_reference",
    "'41'",
)


def assemble_matrix_from_row_specs_37(
    layout: Mapping[str, Any],
    row_specs: Sequence[Mapping[str, Any] | MatrixAssemblyRowSpec],
    require_all_rows: bool = False,
) -> dict[str, Any]:
    if isinstance(row_specs, (str, bytes)) or not isinstance(row_specs, Sequence):
        raise ValueError("row_specs must be a sequence")
    assembly = initialize_empty_matrix_assembly_37(layout)
    matrix_size = int(assembly["matrix_size"])
    seen_rows: set[int] = set()
    normalized_rows: list[MatrixAssemblyRowSpec] = []
    for row_spec in row_specs:
        row = _normalize_row_spec(row_spec, matrix_size)
        if row.row_index in seen_rows:
            raise ValueError(f"duplicate matrix row index: {row.row_index}")
        seen_rows.add(row.row_index)
        normalized_rows.append(row)
        for column_index, coefficient in row.coefficient_by_index.items():
            assembly["matrix_a"][row.row_index][int(column_index)] = float(coefficient)
        assembly["vector_b"][row.row_index] = float(row.rhs_value)
    assembly["inserted_rows"] = [
        {
            "row_id": row.row_id,
            "row_index": row.row_index,
            "equation_reference": row.equation_reference,
            "row_kind": row.row_kind,
            "coefficient_by_index": {str(key): value for key, value in row.coefficient_by_index.items()},
            "rhs_value": row.rhs_value,
            "notes": row.notes,
        }
        for row in normalized_rows
    ]
    assembly["inserted_row_count"] = len(normalized_rows)
    assembly["missing_row_indices"] = [index for index in range(matrix_size) if index not in seen_rows]
    assembly["complete_square_system_rows_inserted"] = len(normalized_rows) == matrix_size
    assembly["release_gate"] = (
        "complete_row_container_no_thermal_solution_no_clause_7_2_verification"
        if len(normalized_rows) == matrix_size
        else "partial_row_container_no_hourly_solution"
    )
    if require_all_rows and len(normalized_rows) != matrix_size:
        raise ValueError("require_all_rows=True but not all matrix rows have explicit row specifications")
    return assembly


assemble_matrix_from_row_specs_37.__doc__ = _doc(
    "Insert explicit Matrix A / Vector B row specifications into the Equation (37) scaffold.",
    "Equation (37) Matrix A and Vector B row insertion scaffold",
    "ISO52016_PROC_6_5_6_2_6_5_6_3_ASSEMBLE_ROWS",
    "For each row r: A[r,c] = supplied coefficient; B[r] = supplied rhs; missing rows remain zero and are reported.",
    "dict[str, object]",
    "tests/test_hourly_matrix_assembly_scaffold.py::test_assemble_matrix_from_row_specs_inserts_coefficients_and_rhs",
    "layout = build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 2}]); assemble_matrix_from_row_specs_37(layout, [{'row_id': 'r0', 'row_index': 0, 'equation_reference': '41', 'row_kind': 'element_external_surface', 'coefficient_by_index': {0: 2}, 'rhs_value': 4}])['vector_b'][0]",
    "4.0",
)


def validate_matrix_assembly_scaffold_37(assembly: Mapping[str, Any], require_all_rows: bool = False) -> dict[str, Any]:
    matrix_a = assembly.get("matrix_a")
    vector_b = assembly.get("vector_b")
    errors: list[str] = []
    if not isinstance(matrix_a, list) or not matrix_a:
        errors.append("matrix_a must be a non-empty square list")
        matrix_size = 0
    else:
        matrix_size = len(matrix_a)
        for row in matrix_a:
            if not isinstance(row, list) or len(row) != matrix_size:
                errors.append("matrix_a must be square")
                break
    if not isinstance(vector_b, list) or len(vector_b) != matrix_size:
        errors.append("vector_b length must equal matrix size")
    inserted_rows = assembly.get("inserted_rows", [])
    if not isinstance(inserted_rows, list):
        errors.append("inserted_rows must be a list")
        inserted_rows = []
    row_indices = []
    for row in inserted_rows:
        if not isinstance(row, Mapping):
            errors.append("each inserted row must be an object")
            continue
        row_index = int(row.get("row_index", -1))
        if row_index < 0 or row_index >= matrix_size:
            errors.append(f"inserted row index out of range: {row_index}")
        row_indices.append(row_index)
    if len(row_indices) != len(set(row_indices)):
        errors.append("duplicate inserted row indices")
    missing = tuple(index for index in range(matrix_size) if index not in set(row_indices))
    if require_all_rows and missing:
        errors.append("not all matrix rows have explicit row specifications")
    status = MatrixAssemblyScaffoldStatus(
        valid=not errors,
        matrix_size=matrix_size,
        inserted_row_count=len(row_indices),
        missing_row_indices=missing,
        blocker=(
            "complete row container still blocked until full coefficients are derived, solved, and Clause 7.2 verification is run"
            if not missing else
            "partial matrix assembly scaffold; missing rows prevent hourly solver use"
        ),
    )
    return {
        "valid": status.valid,
        "matrix_size": status.matrix_size,
        "inserted_row_count": status.inserted_row_count,
        "missing_row_indices": list(status.missing_row_indices),
        "complete_square_system_rows_inserted": len(status.missing_row_indices) == 0,
        "blocker": status.blocker,
        "errors": errors,
    }


validate_matrix_assembly_scaffold_37.__doc__ = _doc(
    "Validate matrix dimensions, inserted-row uniqueness, and completeness status for the Equation (37) scaffold.",
    "Equation (37) Matrix A / Vector B scaffold validation",
    "ISO52016_PROC_6_5_6_2_6_5_6_3_VALIDATE_ASSEMBLY",
    "valid = square(A) and len(B)=n and row indices are unique and in range; optional completeness requires every row inserted.",
    "dict[str, object]",
    "tests/test_hourly_matrix_assembly_scaffold.py::test_validate_matrix_assembly_scaffold_reports_missing_rows",
    "layout = build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 2}]); assembly = assemble_matrix_from_row_specs_37(layout, []); validate_matrix_assembly_scaffold_37(assembly)['complete_square_system_rows_inserted']",
    "False",
)


def summarize_hourly_solver_matrix_assembly_scaffold_6_5_6_2_6_5_6_3(input_data: Mapping[str, Any]) -> dict[str, Any]:
    if not isinstance(input_data, Mapping):
        raise ValueError("input_data must be an object")
    zone_id = str(input_data.get("zone_id", "ztc_1"))
    element_node_specs = input_data.get("element_node_specs")
    if not isinstance(element_node_specs, list):
        raise ValueError("input_data.element_node_specs must be a list")
    layout = build_state_vector_layout_37(element_node_specs=element_node_specs, zone_id=zone_id)
    row_specs = input_data.get("row_specs", [])
    if not isinstance(row_specs, list):
        raise ValueError("input_data.row_specs must be a list when provided")
    require_all_rows = bool(input_data.get("require_all_rows", False))
    assembly = assemble_matrix_from_row_specs_37(layout, row_specs, require_all_rows=require_all_rows)
    validation = validate_matrix_assembly_scaffold_37(assembly, require_all_rows=require_all_rows)
    include_matrix_values = bool(input_data.get("include_matrix_values", False))
    summary = {
        "audit_id": "ISO52016_PROC_6_5_6_2_6_5_6_3_MATRIX_ASSEMBLY_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "6.5.6.2/6.5.6.3",
        "equation_route": "Equation (37) with row placeholders for Equations (38) to (42)",
        "zone_id": zone_id,
        "state_vector_length": layout["state_vector_length"],
        "matrix_required_shape": layout["matrix_required_shape"],
        "inserted_row_count": assembly["inserted_row_count"],
        "missing_row_indices": assembly["missing_row_indices"],
        "complete_square_system_rows_inserted": assembly["complete_square_system_rows_inserted"],
        "row_specs": assembly["inserted_rows"],
        "validation": validation,
        "release_gate": "matrix_assembly_scaffold_only_no_hourly_temperature_or_load_solution_no_clause_7_2_verification",
    }
    if include_matrix_values:
        summary["matrix_a"] = assembly["matrix_a"]
        summary["vector_b"] = assembly["vector_b"]
    return summary


summarize_hourly_solver_matrix_assembly_scaffold_6_5_6_2_6_5_6_3.__doc__ = _doc(
    "Summarize the Clause 6.5.6.2/6.5.6.3 Matrix A / Vector B assembly scaffold for one thermal-zone layout.",
    "Equations (37) to (42) matrix assembly scaffold summary",
    "ISO52016_PROC_6_5_6_2_6_5_6_3_MATRIX_ASSEMBLY_SUMMARY",
    "summary = state_vector_layout + explicit row insertion status + release gate; no linear system is solved.",
    "dict[str, object]",
    "tests/test_hourly_matrix_assembly_scaffold.py::test_summary_uses_example_block_and_keeps_solver_blocked",
    "summarize_hourly_solver_matrix_assembly_scaffold_6_5_6_2_6_5_6_3({'element_node_specs': [{'element_id': 'wall', 'node_count': 2}]})['state_vector_length']",
    "3",
)


def write_hourly_matrix_assembly_scaffold_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    output = Path(output_dir)
    output.mkdir(parents=True, exist_ok=True)
    json_path = output / f"{file_stem}.json"
    md_path = output / f"{file_stem}.md"
    json_path.write_text(json.dumps(summary, indent=2, ensure_ascii=False), encoding="utf-8")
    lines = [
        "# ISO 52016-1 Clause 6.5.6.2/6.5.6.3 hourly matrix assembly scaffold",
        "",
        f"Package version: {summary.get('package_version')}",
        f"Zone: {summary.get('zone_id')}",
        f"State-vector length: {summary.get('state_vector_length')}",
        f"Matrix required shape: {summary.get('matrix_required_shape')}",
        f"Inserted row count: {summary.get('inserted_row_count')}",
        f"Missing row indices: {summary.get('missing_row_indices')}",
        f"Complete row container: {summary.get('complete_square_system_rows_inserted')}",
        f"Release gate: {summary.get('release_gate')}",
        "",
        "This report is a scaffold. It does not solve the hourly matrix and does not validate Clause 7.2 cases.",
    ]
    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return {"json_report_path": str(json_path), "markdown_report_path": str(md_path)}


write_hourly_matrix_assembly_scaffold_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the Clause 6.5.6.2/6.5.6.3 matrix assembly scaffold summary.",
    "Equations (37) to (42) matrix assembly scaffold report writer",
    "ISO52016_PROC_6_5_6_2_6_5_6_3_WRITE_MATRIX_REPORT",
    "report files = serialize(summary) as JSON plus concise Markdown release-gate summary.",
    "dict[str, str]",
    "tests/test_hourly_matrix_assembly_scaffold.py::test_write_hourly_matrix_assembly_scaffold_report_files",
    "write_hourly_matrix_assembly_scaffold_report_files({'package_version': PACKAGE_VERSION}, '/tmp', 'matrix').keys()",
    "dict_keys(['json_report_path', 'markdown_report_path'])",
)
