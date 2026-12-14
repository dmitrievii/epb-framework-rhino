"""Internal-partition external-surface override coefficients for ISO 52016-1 Clause 6.5.6.3 Equation (42)."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_building_element_balance import internal_partition_external_surface_parameters_42
from .hourly_element_external_surface_coefficients import get_element_external_surface_state_vector_indices_41
from .hourly_matrix_assembly_scaffold import MatrixAssemblyRowSpec, assemble_matrix_from_row_specs_37, validate_matrix_assembly_scaffold_37
from .hourly_state_vector import build_state_vector_layout_37, validate_state_vector_layout_37

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.52_hourly_solver_internal_partition_external_surface_override_clause_6_5_6_3"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6563_internal_partition_external_surface_override.json"


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.3.6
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
            Meaning: Internal partition or adjacent-building element eli whose external-side surface row is assembled.
            Valid range: Non-empty string present in the state-vector layout.
            Source: caller.
        external_surface_node_number:
            Type: int
            Unit: one-based node number
            Meaning: External-side surface node pli for Equation (42), facing the adiabatic half-construction boundary.
            Valid range: Must be 1 in the ISO 52016-1 outside-to-inside node-numbering convention.
            Source: Clause 6.5.6.3.6.
        next_construction_node_number:
            Type: int | None
            Unit: one-based node number
            Meaning: Adjacent construction node pli+1 coupled to the external-side surface node; if omitted, node 2 is used.
            Valid range: Existing node number greater than 1.
            Source: Clause 6.5.6.3.6 or caller.
        areal_heat_capacity_j_m2k:
            Type: float
            Unit: J/(m²·K)
            Meaning: Areal heat capacity assigned to the external-side surface node of the half-partition model.
            Valid range: Greater than or equal to 0.
            Source: Clause 6.5.7 helper output or explicit input.
        time_step_s:
            Type: float
            Unit: s
            Meaning: Hourly calculation time step used in the storage term.
            Valid range: Greater than 0.
            Source: Clause 6.5.2 or explicit input.
        conductance_to_next_node_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Conductance between external-side surface node pli and node pli+1 in the half-partition model.
            Valid range: Greater than or equal to 0.
            Source: Clause 6.5.7 helper output or explicit input.
        previous_external_surface_temperature_c:
            Type: float
            Unit: °C
            Meaning: External-side surface-node temperature from the previous time interval.
            Valid range: Numeric temperature.
            Source: previous hourly state.
        external_environment_temperature_c:
            Type: float
            Unit: °C
            Meaning: Placeholder external-side environmental temperature; ignored by Equation (42) because h_ce and h_re are zero.
            Valid range: Numeric temperature.
            Source: explicit input.
        row_index:
            Type: int | None
            Unit: zero-based matrix row index
            Meaning: Optional row-index override; if provided it must equal the selected external-side surface-node state-vector index.
            Valid range: None or the selected external-side surface-node state-vector index.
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
            Meaning: Matrix row specification for Equation (42).
            Valid range: Coefficients keyed by Equation (37) state-vector indices.
            Source: build_internal_partition_external_surface_override_matrix_row_spec_42.
        state_vector_temperatures_c:
            Type: list[float]
            Unit: °C
            Meaning: Trial or solved Equation (37) state-vector temperatures.
            Valid range: Length covering every coefficient index in the row.
            Source: explicit caller input or future solver output.
        input_data:
            Type: dict[str, object]
            Unit: mixed JSON-compatible input data
            Meaning: Runner-facing input block containing layout data and Equation (42) scalar terms.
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
        Meaning: Equation (42) override parameters, state-vector index metadata, Matrix A / Vector B row specification, residual, summary, metadata, or report file paths.

    Assumptions:
        - The state-vector layout follows Clause 6.5.6.1 and numbers element nodes from outside to inside.
        - The internal partition is represented using properties to the middle of the construction.
        - The external-side boundary at the middle of the internal partition is treated as adiabatic.
        - Equation (42) is applied as substitutions into the Equation (41) external-surface row structure.

    Sign convention:
        - External convective, external radiative, absorbed solar, and sky-radiation terms are forced to zero.
        - Coupling to the adjacent construction node remains a negative matrix coefficient.
        - A positive residual means Σ(A[row, i] X[i]) is greater than B[row].

    Unit convention:
        - Areal heat capacity divided by seconds is converted to W/(m²·K).
        - The row right-hand side is expressed in W/m².
        - State-vector temperatures are expressed in °C.

    Applicability:
        - Applies only to internal partitions, elements adjacent to other buildings, or elements adjacent to other thermally conditioned zones when they are treated as internal partitions and not by Annex D thermal coupling.
        - Applies to the external-side surface node pli = 1 of the half-construction model.

    Limitations:
        - Does not decide whether an internal partition is modelled, ignored, or replaced by default data under Table A.12/B.12 choices.
        - Does not calculate half-construction properties for asymmetric constructions.
        - Does not assemble a complete hourly matrix or solve Equation (37).
        - Does not make Clause 7.2 verification cases runnable.

    Raises:
        ValueError: If input data, state-vector entries, node numbers, conductances, capacities, row index, or coefficient mapping are invalid.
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


def _as_non_negative_float(value: Any, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _as_positive_float(value: Any, name: str) -> float:
    number = _as_float(value, name)
    if number <= 0.0:
        raise ValueError(f"{name} must be greater than zero")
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


def load_internal_partition_external_surface_override_metadata() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_internal_partition_external_surface_override_metadata.__doc__ = _doc(
    "Load concise metadata for the Equation (42) internal-partition external-side override implementation.",
    "Equation (42) internal-partition external-side override metadata",
    "ISO52016_PROC_6_5_6_3_EQ42_OVERRIDE_METADATA",
    "metadata = JSON record of implemented Equation (42) substitution and row-mapping helpers.",
    "dict[str, object]",
    "tests/test_hourly_internal_partition_external_surface_override.py::test_load_internal_partition_external_surface_override_metadata",
    "load_internal_partition_external_surface_override_metadata()['equation']",
    "'42'",
)


def get_internal_partition_external_surface_override_parameters_42() -> dict[str, float | str]:
    params = internal_partition_external_surface_parameters_42()
    return {
        "equation": "42",
        "external_convective_heat_transfer_coefficient_w_m2k": float(params["hce_w_m2k"]),
        "external_radiative_heat_transfer_coefficient_w_m2k": float(params["hre_w_m2k"]),
        "solar_absorption_coefficient": float(params["solar_absorption_coefficient"]),
        "sky_heat_flow_rate_w_m2": float(params["sky_heat_flow_w_m2"]),
    }


get_internal_partition_external_surface_override_parameters_42.__doc__ = _doc(
    "Return the fixed Equation (42) external-side override parameters for an internal partition.",
    "Equation (42) fixed override parameters",
    "ISO52016_PROC_6_5_6_3_EQ42_FIXED_OVERRIDE_PARAMETERS",
    "h_{ce}=0, h_{re}=0, a_{sol}=0, \u03a6_{sky}=0.",
    "dict[str, float | str]",
    "tests/test_hourly_internal_partition_external_surface_override.py::test_get_internal_partition_external_surface_override_parameters_42",
    "get_internal_partition_external_surface_override_parameters_42()['solar_absorption_coefficient']",
    "0.0",
)


def get_internal_partition_external_surface_state_vector_indices_42(
    layout: Mapping[str, Any],
    element_id: str,
    external_surface_node_number: int = 1,
    next_construction_node_number: int | None = None,
) -> dict[str, Any]:
    validate_state_vector_layout_37(layout)
    indices = get_element_external_surface_state_vector_indices_41(
        layout=layout,
        element_id=element_id,
        external_surface_node_number=external_surface_node_number,
        next_construction_node_number=next_construction_node_number,
    )
    indices["equation"] = "42"
    indices["selection_rule"] = "external-side surface node pli = 1 selected for internal partition; Equation (42) then forces external exchange and solar/sky terms to zero"
    return indices


get_internal_partition_external_surface_state_vector_indices_42.__doc__ = _doc(
    "Return the Equation (37) state-vector indices for an Equation (42) internal-partition external-side surface node and its adjacent construction node.",
    "Equation (42) internal-partition external-side column-index lookup",
    "ISO52016_PROC_6_5_6_3_EQ42_EXTERNAL_SIDE_INDEX_LOOKUP",
    "indices = {pli=1, pli+1} for the internal-partition external-side surface-node balance.",
    "dict[str, object]",
    "tests/test_hourly_internal_partition_external_surface_override.py::test_internal_partition_indices_select_external_side_and_next_nodes",
    "layout = build_state_vector_layout_37([{'element_id': 'partition', 'node_count': 5}]); get_internal_partition_external_surface_state_vector_indices_42(layout, 'partition')['external_surface_index']",
    "0",
)


def build_internal_partition_external_surface_override_matrix_row_spec_42(
    layout: Mapping[str, Any],
    element_id: str,
    areal_heat_capacity_j_m2k: float,
    time_step_s: float,
    conductance_to_next_node_w_m2k: float,
    previous_external_surface_temperature_c: float,
    external_environment_temperature_c: float = 0.0,
    external_surface_node_number: int = 1,
    next_construction_node_number: int | None = None,
    row_id: str | None = None,
    row_index: int | None = None,
) -> MatrixAssemblyRowSpec:
    indices = get_internal_partition_external_surface_state_vector_indices_42(
        layout=layout,
        element_id=element_id,
        external_surface_node_number=external_surface_node_number,
        next_construction_node_number=next_construction_node_number,
    )
    own_index = int(indices["external_surface_index"])
    selected_row_index = own_index if row_index is None else int(row_index)
    if selected_row_index != own_index:
        raise ValueError("Equation (42) row_index must equal the internal-partition external-side surface-node state-vector index")

    capacity_term_w_m2k = _as_non_negative_float(areal_heat_capacity_j_m2k, "areal_heat_capacity_j_m2k") / _as_positive_float(time_step_s, "time_step_s")
    conductance_w_m2k = _as_non_negative_float(conductance_to_next_node_w_m2k, "conductance_to_next_node_w_m2k")
    previous_temperature_c = _as_float(previous_external_surface_temperature_c, "previous_external_surface_temperature_c")
    _as_float(external_environment_temperature_c, "external_environment_temperature_c")
    params = get_internal_partition_external_surface_override_parameters_42()
    coefficient_by_index = {
        own_index: capacity_term_w_m2k + conductance_w_m2k,
        int(indices["next_construction_node_index"]): -conductance_w_m2k,
    }
    return MatrixAssemblyRowSpec(
        row_id=str(row_id or f"internal_partition_external_side_{str(element_id).strip()}_eq42").strip(),
        row_index=selected_row_index,
        equation_reference="42",
        row_kind="internal_partition_external_surface_override",
        coefficient_by_index=coefficient_by_index,
        rhs_value=capacity_term_w_m2k * previous_temperature_c,
        notes=(
            "Equation (42) override applied to the Equation (41) external-side row structure: "
            f"h_ce={params['external_convective_heat_transfer_coefficient_w_m2k']}, "
            f"h_re={params['external_radiative_heat_transfer_coefficient_w_m2k']}, "
            f"a_sol={params['solar_absorption_coefficient']}, "
            f"Phi_sky={params['sky_heat_flow_rate_w_m2']} are fixed to zero."
        ),
    )


build_internal_partition_external_surface_override_matrix_row_spec_42.__doc__ = _doc(
    "Build a MatrixAssemblyRowSpec for one Clause 6.5.6.3 Equation (42) internal-partition external-side surface row.",
    "Equation (42) internal-partition external-side matrix row",
    "ISO52016_PROC_6_5_6_3_EQ42_BUILD_OVERRIDE_ROW_SPEC",
    "A[row, pli] = kappa/dt + h_next; A[row, pli+1] = -h_next; B[row] = kappa/dt theta_pli,t-1, after h_ce=h_re=a_sol=Phi_sky=0 substitutions.",
    "MatrixAssemblyRowSpec",
    "tests/test_hourly_internal_partition_external_surface_override.py::test_build_internal_partition_external_surface_override_matrix_row_spec_42",
    "layout = build_state_vector_layout_37([{'element_id': 'partition', 'node_count': 5}]); build_internal_partition_external_surface_override_matrix_row_spec_42(layout, 'partition', 7200, 3600, 1, 20).equation_reference",
    "'42'",
)


def evaluate_internal_partition_external_surface_override_residual_42(row_spec: Mapping[str, Any] | MatrixAssemblyRowSpec, state_vector_temperatures_c: Sequence[float]) -> float:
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


evaluate_internal_partition_external_surface_override_residual_42.__doc__ = _doc(
    "Evaluate the residual of a state-vector-indexed Equation (42) internal-partition external-side matrix row.",
    "Equation (42) matrix-row residual",
    "ISO52016_PROC_6_5_6_3_EQ42_ROW_RESIDUAL",
    "residual = Σ(A[row, i] X[i]) - B[row].",
    "float",
    "tests/test_hourly_internal_partition_external_surface_override.py::test_evaluate_internal_partition_external_surface_override_residual_42",
    "evaluate_internal_partition_external_surface_override_residual_42({'coefficient_by_index': {'0': 2.0}, 'rhs_value': 4.0}, [3.0])",
    "2.0",
)


def summarize_hourly_solver_internal_partition_external_surface_override_6_5_6_3(input_data: Mapping[str, Any]) -> dict[str, Any]:
    if not isinstance(input_data, Mapping):
        raise ValueError("input_data must be an object")
    zone_id = str(input_data.get("zone_id", "ztc_1")).strip() or "ztc_1"
    element_node_specs = input_data.get("element_node_specs")
    if not isinstance(element_node_specs, list):
        raise ValueError("input_data.element_node_specs must be a list")
    layout = build_state_vector_layout_37(element_node_specs=element_node_specs, zone_id=zone_id)
    row_spec = build_internal_partition_external_surface_override_matrix_row_spec_42(
        layout=layout,
        element_id=str(input_data["element_id"]),
        areal_heat_capacity_j_m2k=input_data["areal_heat_capacity_j_m2k"],
        time_step_s=input_data["time_step_s"],
        conductance_to_next_node_w_m2k=input_data["conductance_to_next_node_w_m2k"],
        previous_external_surface_temperature_c=input_data["previous_external_surface_temperature_c"],
        external_environment_temperature_c=input_data.get("external_environment_temperature_c", 0.0),
        external_surface_node_number=input_data.get("external_surface_node_number", 1),
        next_construction_node_number=input_data.get("next_construction_node_number"),
        row_id=input_data.get("row_id"),
        row_index=input_data.get("row_index"),
    )
    assembly = assemble_matrix_from_row_specs_37(layout, [row_spec], require_all_rows=False)
    validation = validate_matrix_assembly_scaffold_37(assembly, require_all_rows=False)
    state_vector_temperatures = input_data.get("state_vector_temperatures_c")
    residual = None
    if state_vector_temperatures is not None:
        residual = evaluate_internal_partition_external_surface_override_residual_42(row_spec, state_vector_temperatures)
    indices = get_internal_partition_external_surface_state_vector_indices_42(
        layout=layout,
        element_id=str(input_data["element_id"]),
        external_surface_node_number=int(input_data.get("external_surface_node_number", 1)),
        next_construction_node_number=input_data.get("next_construction_node_number"),
    )
    summary: dict[str, Any] = {
        "audit_id": "ISO52016_PROC_6_5_6_3_EQ42_MATRIX_ASSEMBLY_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "6.5.6.3.6",
        "equation": "42",
        "zone_id": zone_id,
        "element_id": str(input_data["element_id"]),
        "state_vector_length": layout["state_vector_length"],
        "external_surface_indices": indices,
        "override_parameters": get_internal_partition_external_surface_override_parameters_42(),
        "matrix_row_spec": _row_spec_to_dict(row_spec),
        "inserted_row_count": assembly["inserted_row_count"],
        "missing_row_indices": assembly["missing_row_indices"],
        "validation": validation,
        "residual_w_m2": residual,
        "release_gate": "equation_42_internal_partition_external_surface_override_only_no_complete_element_row_set_no_hourly_solution_no_clause_7_2_verification",
    }
    if bool(input_data.get("include_matrix_values", False)):
        summary["matrix_a"] = assembly["matrix_a"]
        summary["vector_b"] = assembly["vector_b"]
    return summary


summarize_hourly_solver_internal_partition_external_surface_override_6_5_6_3.__doc__ = _doc(
    "Summarize the state-vector-indexed Equation (42) internal-partition external-side override row coefficients for one building element.",
    "Equation (42) internal-partition external-side row coefficient summary",
    "ISO52016_PROC_6_5_6_3_EQ42_MATRIX_ASSEMBLY_SUMMARY",
    "summary = state-vector layout + external-side/next-node indices + Equation (42) row spec + partial Matrix A/Vector B scaffold status.",
    "dict[str, object]",
    "tests/test_hourly_internal_partition_external_surface_override.py::test_summary_builds_partial_matrix_with_equation_42_row",
    "summarize_hourly_solver_internal_partition_external_surface_override_6_5_6_3({'element_node_specs': [{'element_id': 'partition', 'node_count': 5}], 'element_id': 'partition', 'areal_heat_capacity_j_m2k': 0, 'time_step_s': 3600, 'conductance_to_next_node_w_m2k': 0, 'previous_external_surface_temperature_c': 20})['equation']",
    "'42'",
)


def write_internal_partition_external_surface_override_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    output = Path(output_dir)
    output.mkdir(parents=True, exist_ok=True)
    json_path = output / f"{file_stem}.json"
    md_path = output / f"{file_stem}.md"
    json_path.write_text(json.dumps(dict(summary), indent=2, ensure_ascii=False), encoding="utf-8")
    row_spec = summary.get("matrix_row_spec", {}) if isinstance(summary, Mapping) else {}
    lines = [
        "# ISO 52016-1 Clause 6.5.6.3 Equation (42) internal-partition external-side override",
        "",
        f"Package version: {summary.get('package_version')}",
        f"Zone: {summary.get('zone_id')}",
        f"Element: {summary.get('element_id')}",
        f"State-vector length: {summary.get('state_vector_length')}",
        f"External-side row index: {row_spec.get('row_index') if isinstance(row_spec, Mapping) else None}",
        f"Coefficient count: {len(row_spec.get('coefficient_by_index', {})) if isinstance(row_spec, Mapping) else 0}",
        f"Override parameters: {summary.get('override_parameters')}",
        f"Residual W/m²: {summary.get('residual_w_m2')}",
        f"Release gate: {summary.get('release_gate')}",
        "",
        "This report inserts only one Equation (42) internal-partition external-side override row. It does not solve the hourly matrix or validate Clause 7.2 cases.",
    ]
    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return {"json_report_path": str(json_path), "markdown_report_path": str(md_path)}


write_internal_partition_external_surface_override_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the Equation (42) internal-partition external-side override summary.",
    "Equation (42) internal-partition override report writer",
    "ISO52016_PROC_6_5_6_3_EQ42_WRITE_OVERRIDE_REPORT",
    "report files = serialize(summary) as JSON plus concise Markdown coefficient status.",
    "dict[str, str]",
    "tests/test_hourly_internal_partition_external_surface_override.py::test_write_internal_partition_external_surface_override_report_files",
    "write_internal_partition_external_surface_override_report_files({'package_version': PACKAGE_VERSION}, '/tmp', 'eq42').keys()",
    "dict_keys(['json_report_path', 'markdown_report_path'])",
)
