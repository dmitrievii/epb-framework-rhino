"""Element inside-node matrix-row coefficients for ISO 52016-1 Clause 6.5.6.3 Equation (40)."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_building_element_balance import assemble_inside_node_balance_40
from .hourly_matrix_assembly_scaffold import MatrixAssemblyRowSpec, assemble_matrix_from_row_specs_37, validate_matrix_assembly_scaffold_37
from .hourly_state_vector import build_state_vector_layout_37, get_state_vector_entry_index_37, validate_state_vector_layout_37

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.50_hourly_solver_element_inside_node_row_coefficients_clause_6_5_6_3"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6563_element_inside_node_row_coefficients.json"


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.3.4
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative equation implementation helper

    Mathematical form:
        {mathematical_form}

    Parameters:
        layout:
            Type: dict[str, object]
            Unit: state-vector metadata
            Meaning: Equation (37) state-vector layout containing element-node and internal-air-temperature entries.
            Valid range: Valid layout from build_state_vector_layout_37.
            Source: standard_core.hourly_state_vector.
        element_id:
            Type: str
            Unit: identifier
            Meaning: Building element eli whose inside construction-node row is assembled.
            Valid range: Non-empty string present in the state-vector layout.
            Source: caller.
        node_number:
            Type: int
            Unit: one-based node number
            Meaning: Inside node pli for Equation (40), with pli = 2, ..., pln - 1.
            Valid range: Existing node number that is not an external or internal surface node.
            Source: Clause 6.5.6.3.4 or caller.
        areal_heat_capacity_j_m2k:
            Type: float
            Unit: J/(m²·K)
            Meaning: Areal heat capacity assigned to the inside node.
            Valid range: Greater than or equal to 0.
            Source: Clause 6.5.7 helper output or explicit input.
        time_step_s:
            Type: float
            Unit: s
            Meaning: Hourly calculation time step used in the storage term.
            Valid range: Greater than 0.
            Source: Clause 6.5.2 or explicit input.
        conductance_to_previous_node_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Conductance between current node pli and previous node pli-1.
            Valid range: Greater than or equal to 0.
            Source: Clause 6.5.7 helper output or explicit input.
        conductance_to_next_node_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Conductance between current node pli and next node pli+1.
            Valid range: Greater than or equal to 0.
            Source: Clause 6.5.7 helper output or explicit input.
        previous_inside_node_temperature_c:
            Type: float
            Unit: °C
            Meaning: Current inside-node temperature from the previous time interval.
            Valid range: Numeric finite temperature.
            Source: previous hourly state.
        row_index:
            Type: int | None
            Unit: zero-based matrix row index
            Meaning: Optional row-index override; if provided it must equal the state-vector index of the selected node.
            Valid range: None or the selected node state-vector index.
            Source: caller.
        row_id:
            Type: str | None
            Unit: identifier
            Meaning: Optional explicit row identifier.
            Valid range: None or non-empty string.
            Source: caller.
        row_spec:
            Type: MatrixAssemblyRowSpec | dict[str, object]
            Unit: W/(m²·K) coefficients and W/m² right-hand side
            Meaning: Matrix row specification for Equation (40).
            Valid range: Coefficients keyed by Equation (37) state-vector indices.
            Source: build_element_inside_node_matrix_row_spec_40.
        state_vector_temperatures_c:
            Type: list[float]
            Unit: °C
            Meaning: Trial or solved Equation (37) state-vector temperatures.
            Valid range: Length covering every coefficient index in the row.
            Source: explicit caller input or future solver output.
        input_data:
            Type: dict[str, object]
            Unit: mixed JSON-compatible input data
            Meaning: Runner-facing input block containing layout data and Equation (40) scalar terms.
            Valid range: Mapping with explicit required fields; no Annex B defaults are applied silently.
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

    Returns:
        Type: {returns}
        Unit: W/(m²·K), W/m², °C, or dimensionless metadata depending on function
        Meaning: State-vector index metadata, Matrix A / Vector B row specification, residual, summary, metadata, or report file paths.

    Assumptions:
        - The state-vector layout follows Clause 6.5.6.1 and numbers element nodes from outside to inside.
        - Conductances and capacities are supplied explicitly by the caller or by audited Clause 6.5.7 helpers.
        - Equation (40) is assembled per unit area of the considered building element.

    Sign convention:
        - Couplings to neighbouring node temperatures are negative matrix coefficients.
        - The storage term from the previous time interval is placed on the right-hand side.
        - A positive residual means Σ(A[row, i] X[i]) is greater than B[row].

    Unit convention:
        - Areal heat capacity divided by seconds is converted to W/(m²·K).
        - Row right-hand-side values are expressed in W/m².
        - State-vector temperatures are expressed in °C.

    Applicability:
        - Applies only to opaque or ground-contact building-element inside nodes with pli = 2, ..., pln - 1.
        - Not applicable to two-node windows or doors because they have no inside construction nodes.

    Limitations:
        - Does not calculate the Clause 6.5.7 node properties.
        - Does not assemble Equation (41) or Equation (42).
        - Does not solve the full hourly matrix or make Clause 7.2 verification cases runnable.

    Raises:
        ValueError: If input data, state-vector entries, node number, conductances, capacities, row index, or coefficient mapping are invalid.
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


def _as_float(value: Any, name: str) -> float:
    try:
        number = float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc
    if number != number or number in {float("inf"), float("-inf")}:
        raise ValueError(f"{name} must be finite")
    return number


def _row_spec_to_dict(row_spec: MatrixAssemblyRowSpec) -> dict[str, Any]:
    return {
        "row_id": row_spec.row_id,
        "row_index": row_spec.row_index,
        "equation_reference": row_spec.equation_reference,
        "row_kind": row_spec.row_kind,
        "coefficient_by_index": {str(index): value for index, value in row_spec.coefficient_by_index.items()},
        "rhs_value": row_spec.rhs_value,
        "notes": row_spec.notes,
    }


def load_hourly_element_inside_node_coefficients_metadata() -> dict[str, Any]:
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in hourly element inside-node coefficient metadata")
    return data


load_hourly_element_inside_node_coefficients_metadata.__doc__ = _doc(
    "Load Clause 6.5.6.3 Equation (40) inside construction-node row coefficient metadata.",
    "Equation (40) coefficient metadata",
    "ISO52016_PROC_6_5_6_3_EQ40_COEFF_METADATA",
    "Read-only metadata lookup; no thermal balance is evaluated.",
    "dict[str, object]",
    "tests/test_hourly_element_inside_node_coefficients.py::test_load_hourly_element_inside_node_coefficients_metadata",
    "load_hourly_element_inside_node_coefficients_metadata()['equation']",
    "'40'",
)


def get_element_inside_node_state_vector_indices_40(layout: Mapping[str, Any], element_id: str, node_number: int) -> dict[str, Any]:
    validation = validate_state_vector_layout_37(layout)
    if not validation.get("valid"):
        raise ValueError("layout must be a valid Equation (37) state-vector layout")
    target_element = str(element_id).strip()
    if not target_element:
        raise ValueError("element_id must be a non-empty string")
    selected_node = int(node_number)
    node_numbers = sorted(
        int(entry["node_number"])
        for entry in layout.get("entries", [])
        if isinstance(entry, Mapping) and entry.get("variable_kind") == "element_node" and str(entry.get("element_id", "")) == target_element
    )
    if not node_numbers:
        raise ValueError(f"element id missing from state-vector layout: {target_element!r}")
    first_node = node_numbers[0]
    last_node = node_numbers[-1]
    if selected_node <= first_node or selected_node >= last_node:
        raise ValueError("Equation (40) node_number must be an inside node with pli = 2, ..., pln - 1")
    if selected_node not in node_numbers or selected_node - 1 not in node_numbers or selected_node + 1 not in node_numbers:
        raise ValueError("Equation (40) selected node and neighbouring nodes must all exist in the state-vector layout")
    current_index = get_state_vector_entry_index_37(layout, {"variable_kind": "element_node", "element_id": target_element, "node_number": selected_node})
    previous_index = get_state_vector_entry_index_37(layout, {"variable_kind": "element_node", "element_id": target_element, "node_number": selected_node - 1})
    next_index = get_state_vector_entry_index_37(layout, {"variable_kind": "element_node", "element_id": target_element, "node_number": selected_node + 1})
    return {
        "element_id": target_element,
        "node_number": selected_node,
        "previous_node_number": selected_node - 1,
        "next_node_number": selected_node + 1,
        "current_index": current_index,
        "previous_index": previous_index,
        "next_index": next_index,
        "selection_rule": "explicit inside node pli = 2, ..., pln - 1 selected for Equation (40)",
    }


get_element_inside_node_state_vector_indices_40.__doc__ = _doc(
    "Return the Equation (37) state-vector indices for an Equation (40) inside node and its two neighbouring nodes.",
    "Equation (40) inside-node column-index lookup",
    "ISO52016_PROC_6_5_6_3_EQ40_INSIDE_NODE_INDEX_LOOKUP",
    "indices = {pli-1, pli, pli+1} for an inside node pli satisfying 2 <= pli <= pln-1.",
    "dict[str, object]",
    "tests/test_hourly_element_inside_node_coefficients.py::test_inside_node_indices_select_neighbouring_nodes",
    "layout = build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 5}]); get_element_inside_node_state_vector_indices_40(layout, 'wall', 3)['current_index']",
    "2",
)


def build_element_inside_node_matrix_row_spec_40(
    layout: Mapping[str, Any],
    element_id: str,
    node_number: int,
    areal_heat_capacity_j_m2k: float,
    time_step_s: float,
    conductance_to_previous_node_w_m2k: float,
    conductance_to_next_node_w_m2k: float,
    previous_inside_node_temperature_c: float,
    row_id: str | None = None,
    row_index: int | None = None,
) -> MatrixAssemblyRowSpec:
    indices = get_element_inside_node_state_vector_indices_40(layout, element_id, node_number)
    own_index = int(indices["current_index"])
    selected_row_index = own_index if row_index is None else int(row_index)
    if selected_row_index != own_index:
        raise ValueError("Equation (40) row_index must equal the selected inside-node state-vector index")
    local_row = assemble_inside_node_balance_40(
        areal_heat_capacity_j_m2k=areal_heat_capacity_j_m2k,
        time_step_s=time_step_s,
        conductance_to_previous_node_w_m2k=conductance_to_previous_node_w_m2k,
        conductance_to_next_node_w_m2k=conductance_to_next_node_w_m2k,
        previous_node_temperature_c=previous_inside_node_temperature_c,
    )
    coefficient_by_index = {
        int(indices["previous_index"]): float(local_row["previous_node_coefficient_w_m2k"]),
        own_index: float(local_row["own_node_coefficient_w_m2k"]),
        int(indices["next_index"]): float(local_row["next_node_coefficient_w_m2k"]),
    }
    return MatrixAssemblyRowSpec(
        row_id=str(row_id or f"element_inside_node_{str(element_id).strip()}_node_{int(node_number)}_eq40").strip(),
        row_index=selected_row_index,
        equation_reference="40",
        row_kind="element_internal_node",
        coefficient_by_index=coefficient_by_index,
        rhs_value=float(local_row["rhs_total_w_m2"]),
        notes=(
            "Equation (40) inside construction-node row coefficients derived per unit area from explicit node capacity, "
            "time step, and neighbouring-node conductances, then mapped to the Equation (37) state-vector layout."
        ),
    )


build_element_inside_node_matrix_row_spec_40.__doc__ = _doc(
    "Build a MatrixAssemblyRowSpec for one Clause 6.5.6.3 Equation (40) inside construction-node row.",
    "Equation (40) inside-node matrix row",
    "ISO52016_PROC_6_5_6_3_EQ40_BUILD_INSIDE_NODE_ROW_SPEC",
    "A[row, pli-1] = -h_{pli-1}; A[row, pli] = kappa/dt + h_{pli-1} + h_{pli}; A[row, pli+1] = -h_{pli}; B[row] = kappa/dt * theta_{pli,t-1}.",
    "MatrixAssemblyRowSpec",
    "tests/test_hourly_element_inside_node_coefficients.py::test_build_element_inside_node_matrix_row_spec_40",
    "layout = build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 5}]); build_element_inside_node_matrix_row_spec_40(layout, 'wall', 3, 7200, 3600, 1.5, 2.5, 20).equation_reference",
    "'40'",
)


def evaluate_element_inside_node_matrix_row_residual_40(row_spec: Mapping[str, Any] | MatrixAssemblyRowSpec, state_vector_temperatures_c: Sequence[float]) -> float:
    if isinstance(row_spec, MatrixAssemblyRowSpec):
        coefficients = row_spec.coefficient_by_index
        rhs = row_spec.rhs_value
    elif isinstance(row_spec, Mapping):
        coefficients = row_spec.get("coefficient_by_index", {})
        rhs = row_spec.get("rhs_value", 0.0)
    else:
        raise ValueError("row_spec must be a MatrixAssemblyRowSpec or mapping")
    if isinstance(state_vector_temperatures_c, (str, bytes)) or not isinstance(state_vector_temperatures_c, Sequence):
        raise ValueError("state_vector_temperatures_c must be a sequence")
    vector = [_as_float(value, f"state_vector_temperatures_c[{index}]") for index, value in enumerate(state_vector_temperatures_c)]
    if not isinstance(coefficients, Mapping) or not coefficients:
        raise ValueError("row_spec.coefficient_by_index must be a non-empty mapping")
    lhs = 0.0
    for raw_index, raw_coefficient in coefficients.items():
        index = int(raw_index)
        if index < 0 or index >= len(vector):
            raise ValueError(f"coefficient index out of state-vector range: {index}")
        lhs += _as_float(raw_coefficient, f"coefficient_by_index[{index}]") * vector[index]
    return lhs - _as_float(rhs, "row_spec.rhs_value")


evaluate_element_inside_node_matrix_row_residual_40.__doc__ = _doc(
    "Evaluate the residual of a state-vector-indexed Equation (40) inside-node matrix row.",
    "Equation (40) matrix-row residual",
    "ISO52016_PROC_6_5_6_3_EQ40_ROW_RESIDUAL",
    "residual = Σ(A[row, i] X[i]) - B[row].",
    "float",
    "tests/test_hourly_element_inside_node_coefficients.py::test_evaluate_element_inside_node_matrix_row_residual_40",
    "evaluate_element_inside_node_matrix_row_residual_40({'coefficient_by_index': {'0': 2.0}, 'rhs_value': 4.0}, [3.0])",
    "2.0",
)


def summarize_hourly_solver_element_inside_node_row_coefficients_6_5_6_3(input_data: Mapping[str, Any]) -> dict[str, Any]:
    if not isinstance(input_data, Mapping):
        raise ValueError("input_data must be an object")
    zone_id = str(input_data.get("zone_id", "ztc_1")).strip() or "ztc_1"
    element_node_specs = input_data.get("element_node_specs")
    if not isinstance(element_node_specs, list):
        raise ValueError("input_data.element_node_specs must be a list")
    layout = build_state_vector_layout_37(element_node_specs=element_node_specs, zone_id=zone_id)
    row_spec = build_element_inside_node_matrix_row_spec_40(
        layout=layout,
        element_id=str(input_data["element_id"]),
        node_number=int(input_data["node_number"]),
        areal_heat_capacity_j_m2k=input_data["areal_heat_capacity_j_m2k"],
        time_step_s=input_data["time_step_s"],
        conductance_to_previous_node_w_m2k=input_data["conductance_to_previous_node_w_m2k"],
        conductance_to_next_node_w_m2k=input_data["conductance_to_next_node_w_m2k"],
        previous_inside_node_temperature_c=input_data["previous_inside_node_temperature_c"],
        row_id=input_data.get("row_id"),
        row_index=input_data.get("row_index"),
    )
    assembly = assemble_matrix_from_row_specs_37(layout, [row_spec], require_all_rows=False)
    validation = validate_matrix_assembly_scaffold_37(assembly, require_all_rows=False)
    state_vector_temperatures = input_data.get("state_vector_temperatures_c")
    residual = None
    if state_vector_temperatures is not None:
        residual = evaluate_element_inside_node_matrix_row_residual_40(row_spec, state_vector_temperatures)
    indices = get_element_inside_node_state_vector_indices_40(layout, str(input_data["element_id"]), int(input_data["node_number"]))
    summary: dict[str, Any] = {
        "audit_id": "ISO52016_PROC_6_5_6_3_EQ40_MATRIX_ASSEMBLY_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "6.5.6.3.4",
        "equation": "40",
        "zone_id": zone_id,
        "element_id": str(input_data["element_id"]),
        "node_number": int(input_data["node_number"]),
        "state_vector_length": layout["state_vector_length"],
        "inside_node_indices": indices,
        "matrix_row_spec": _row_spec_to_dict(row_spec),
        "inserted_row_count": assembly["inserted_row_count"],
        "missing_row_indices": assembly["missing_row_indices"],
        "validation": validation,
        "residual_w_m2": residual,
        "release_gate": "equation_40_inside_node_row_coefficients_only_no_equations_41_42_no_hourly_solution_no_clause_7_2_verification",
    }
    if bool(input_data.get("include_matrix_values", False)):
        summary["matrix_a"] = assembly["matrix_a"]
        summary["vector_b"] = assembly["vector_b"]
    return summary


summarize_hourly_solver_element_inside_node_row_coefficients_6_5_6_3.__doc__ = _doc(
    "Summarize the state-vector-indexed Equation (40) inside construction-node row coefficients for one building element.",
    "Equation (40) inside-node row coefficient summary",
    "ISO52016_PROC_6_5_6_3_EQ40_MATRIX_ASSEMBLY_SUMMARY",
    "summary = state-vector layout + inside-node neighbour indices + Equation (40) row spec + partial Matrix A/Vector B scaffold status.",
    "dict[str, object]",
    "tests/test_hourly_element_inside_node_coefficients.py::test_summary_builds_partial_matrix_with_equation_40_row",
    "summarize_hourly_solver_element_inside_node_row_coefficients_6_5_6_3({'element_node_specs': [{'element_id': 'wall', 'node_count': 5}], 'element_id': 'wall', 'node_number': 3, 'areal_heat_capacity_j_m2k': 0, 'time_step_s': 3600, 'conductance_to_previous_node_w_m2k': 0, 'conductance_to_next_node_w_m2k': 0, 'previous_inside_node_temperature_c': 20})['equation']",
    "'40'",
)


def write_hourly_element_inside_node_coefficients_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    output = Path(output_dir)
    output.mkdir(parents=True, exist_ok=True)
    json_path = output / f"{file_stem}.json"
    md_path = output / f"{file_stem}.md"
    json_path.write_text(json.dumps(dict(summary), indent=2, ensure_ascii=False), encoding="utf-8")
    row_spec = summary.get("matrix_row_spec", {}) if isinstance(summary, Mapping) else {}
    lines = [
        "# ISO 52016-1 Clause 6.5.6.3 Equation (40) element inside-node row coefficients",
        "",
        f"Package version: {summary.get('package_version')}",
        f"Zone: {summary.get('zone_id')}",
        f"Element: {summary.get('element_id')}",
        f"Node number: {summary.get('node_number')}",
        f"State-vector length: {summary.get('state_vector_length')}",
        f"Coefficient count: {len(row_spec.get('coefficient_by_index', {})) if isinstance(row_spec, Mapping) else 0}",
        f"Residual W/m²: {summary.get('residual_w_m2')}",
        f"Release gate: {summary.get('release_gate')}",
        "",
        "This report inserts only one Equation (40) building-element inside-node row. It does not assemble Equations (41)-(42), solve the hourly matrix, or validate Clause 7.2 cases.",
    ]
    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return {"json_report_path": str(json_path), "markdown_report_path": str(md_path)}


write_hourly_element_inside_node_coefficients_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the Equation (40) element inside-node row coefficient summary.",
    "Equation (40) inside-node coefficient report writer",
    "ISO52016_PROC_6_5_6_3_EQ40_WRITE_COEFF_REPORT",
    "report files = serialize(summary) as JSON plus concise Markdown coefficient status.",
    "dict[str, str]",
    "tests/test_hourly_element_inside_node_coefficients.py::test_write_hourly_element_inside_node_coefficients_report_files",
    "write_hourly_element_inside_node_coefficients_report_files({'package_version': PACKAGE_VERSION}, '/tmp', 'eq40').keys()",
    "dict_keys(['json_report_path', 'markdown_report_path'])",
)
