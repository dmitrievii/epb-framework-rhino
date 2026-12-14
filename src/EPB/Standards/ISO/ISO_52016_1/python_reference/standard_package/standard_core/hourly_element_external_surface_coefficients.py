"""Element external-surface matrix-row coefficients for ISO 52016-1 Clause 6.5.6.3 Equation (41)."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_building_element_balance import assemble_external_surface_node_balance_41
from .hourly_matrix_assembly_scaffold import MatrixAssemblyRowSpec, assemble_matrix_from_row_specs_37, validate_matrix_assembly_scaffold_37
from .hourly_state_vector import build_state_vector_layout_37, get_state_vector_entry_index_37, validate_state_vector_layout_37

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.51_hourly_solver_element_external_surface_row_coefficients_clause_6_5_6_3"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6563_element_external_surface_row_coefficients.json"


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.3.5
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
            Meaning: Building element eli whose external surface-node row is assembled.
            Valid range: Non-empty string present in the state-vector layout.
            Source: caller.
        external_surface_node_number:
            Type: int
            Unit: one-based node number
            Meaning: External surface node pli for Equation (41).
            Valid range: Must be 1 in the ISO 52016-1 outside-to-inside node-numbering convention.
            Source: Clause 6.5.6.3.5.
        next_construction_node_number:
            Type: int | None
            Unit: one-based node number
            Meaning: Adjacent construction node pli+1 coupled to the external surface node; if omitted, node 2 is used.
            Valid range: Existing node number greater than 1.
            Source: Clause 6.5.6.3.5 or caller.
        areal_heat_capacity_j_m2k:
            Type: float
            Unit: J/(m²·K)
            Meaning: Areal heat capacity assigned to the external surface node.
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
            Meaning: Conductance between external surface node pli and node pli+1.
            Valid range: Greater than or equal to 0.
            Source: Clause 6.5.7 helper output or explicit input.
        external_convective_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: External convective surface heat-transfer coefficient h_ce for the element.
            Valid range: Greater than or equal to 0.
            Source: Clause 6.5.7/6.5.8 helper output or explicit input.
        external_radiative_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: External long-wave radiative surface heat-transfer coefficient h_re for the element.
            Valid range: Greater than or equal to 0.
            Source: Clause 6.5.7/6.5.8 helper output or explicit input.
        previous_external_surface_temperature_c:
            Type: float
            Unit: °C
            Meaning: External surface-node temperature from the previous time interval.
            Valid range: Numeric temperature.
            Source: previous hourly state.
        external_environment_temperature_c:
            Type: float
            Unit: °C
            Meaning: External-side environmental temperature for the element.
            Valid range: Numeric temperature.
            Source: Clause 6.5.7 boundary route or explicit input.
        solar_absorption_coefficient:
            Type: float
            Unit: dimensionless
            Meaning: Solar absorption coefficient of the external surface.
            Valid range: 0 to 1.
            Source: Table A.15/B.15 route, product data, national data sheet, or explicit input.
        diffuse_solar_irradiance_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Diffuse solar irradiance incident on the element.
            Valid range: Greater than or equal to 0.
            Source: EPB M1-13 or explicit input.
        direct_solar_irradiance_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Direct solar irradiance incident on the element.
            Valid range: Greater than or equal to 0.
            Source: EPB M1-13 or explicit input.
        obstacle_shading_reduction_factor:
            Type: float
            Unit: dimensionless
            Meaning: External-obstacle shading reduction factor for direct solar radiation.
            Valid range: 0 to 1.
            Source: Annex F helper output or explicit input.
        sky_heat_flow_rate_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Extra thermal-radiation heat-flow density to the sky.
            Valid range: Numeric; normally non-negative for outward loss.
            Source: Clause 6.5.13.3 helper output or explicit input.
        row_index:
            Type: int | None
            Unit: zero-based matrix row index
            Meaning: Optional row-index override; if provided it must equal the external surface-node state-vector index.
            Valid range: None or the selected external surface-node state-vector index.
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
            Meaning: Matrix row specification for Equation (41).
            Valid range: Coefficients keyed by Equation (37) state-vector indices.
            Source: build_element_external_surface_matrix_row_spec_41.
        state_vector_temperatures_c:
            Type: list[float]
            Unit: °C
            Meaning: Trial or solved Equation (37) state-vector temperatures.
            Valid range: Length covering every coefficient index in the row.
            Source: explicit caller input or future solver output.
        input_data:
            Type: dict[str, object]
            Unit: mixed JSON-compatible input data
            Meaning: Runner-facing input block containing layout data and Equation (41) scalar terms.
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
        - Conductances, capacities, solar data, shading data, and sky-radiation terms are supplied explicitly by the caller or by audited helper modules.
        - Equation (41) is assembled per unit area of the considered building element.

    Sign convention:
        - Coupling to the next construction node is a negative matrix coefficient.
        - Positive absorbed solar radiation increases the right-hand side.
        - Positive sky heat flow is treated as outward extra heat loss and decreases the right-hand side.
        - A positive residual means Σ(A[row, i] X[i]) is greater than B[row].

    Unit convention:
        - Areal heat capacity divided by seconds is converted to W/(m²·K).
        - Irradiance and sky terms are expressed in W/m².
        - State-vector temperatures are expressed in °C.

    Applicability:
        - Applies to external surface nodes with pli = 1 for opaque elements, ground-contact elements with adapted values, windows, and doors.
        - Does not apply where Equation (42) replaces external-side parameters for internal partitions.

    Limitations:
        - Does not calculate the Clause 6.5.7 node properties.
        - Does not calculate irradiance, shading factors, or sky-radiation heat flow.
        - Does not assemble Equation (42) internal-partition substitution.
        - Does not solve the full hourly matrix or make Clause 7.2 verification cases runnable.

    Raises:
        ValueError: If input data, state-vector entries, node numbers, conductances, capacities, fractions, row index, or coefficient mapping are invalid.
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


def load_hourly_element_external_surface_coefficients_metadata() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_hourly_element_external_surface_coefficients_metadata.__doc__ = _doc(
    "Load concise metadata for the Equation (41) external-surface row coefficient implementation.",
    "Equation (41) external-surface coefficient metadata",
    "ISO52016_PROC_6_5_6_3_EQ41_COEFF_METADATA",
    "metadata = JSON record of implemented Equation (41) coefficient-mapping helpers and release gates.",
    "dict[str, object]",
    "tests/test_hourly_element_external_surface_coefficients.py::test_load_hourly_element_external_surface_coefficients_metadata",
    "load_hourly_element_external_surface_coefficients_metadata()['equation']",
    "'41'",
)


def get_element_external_surface_state_vector_indices_41(
    layout: Mapping[str, Any],
    element_id: str,
    external_surface_node_number: int = 1,
    next_construction_node_number: int | None = None,
) -> dict[str, Any]:
    validate_state_vector_layout_37(layout)
    target_element = str(element_id).strip()
    if not target_element:
        raise ValueError("element_id must be a non-empty string")
    if int(external_surface_node_number) != 1:
        raise ValueError("Equation (41) external_surface_node_number must be 1")
    next_node = 2 if next_construction_node_number is None else int(next_construction_node_number)
    if next_node <= 1:
        raise ValueError("next_construction_node_number must be greater than 1")
    external_index = get_state_vector_entry_index_37(
        layout,
        {"variable_kind": "element_node", "element_id": target_element, "node_number": 1},
    )
    next_index = get_state_vector_entry_index_37(
        layout,
        {"variable_kind": "element_node", "element_id": target_element, "node_number": next_node},
    )
    return {
        "element_id": target_element,
        "external_surface_node_number": 1,
        "next_construction_node_number": next_node,
        "external_surface_index": external_index,
        "next_construction_node_index": next_index,
        "selection_rule": "external surface node pli = 1 selected for Equation (41); adjacent node pli+1 mapped to node 2 unless explicitly supplied",
    }


get_element_external_surface_state_vector_indices_41.__doc__ = _doc(
    "Return the Equation (37) state-vector indices for an Equation (41) external surface node and its adjacent construction node.",
    "Equation (41) external-surface column-index lookup",
    "ISO52016_PROC_6_5_6_3_EQ41_EXTERNAL_SURFACE_INDEX_LOOKUP",
    "indices = {pli=1, pli+1} for the external surface node balance.",
    "dict[str, object]",
    "tests/test_hourly_element_external_surface_coefficients.py::test_external_surface_indices_select_external_and_next_nodes",
    "layout = build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 5}]); get_element_external_surface_state_vector_indices_41(layout, 'wall')['external_surface_index']",
    "0",
)


def build_element_external_surface_matrix_row_spec_41(
    layout: Mapping[str, Any],
    element_id: str,
    areal_heat_capacity_j_m2k: float,
    time_step_s: float,
    conductance_to_next_node_w_m2k: float,
    external_convective_heat_transfer_coefficient_w_m2k: float,
    external_radiative_heat_transfer_coefficient_w_m2k: float,
    previous_external_surface_temperature_c: float,
    external_environment_temperature_c: float,
    solar_absorption_coefficient: float,
    diffuse_solar_irradiance_w_m2: float,
    direct_solar_irradiance_w_m2: float,
    obstacle_shading_reduction_factor: float,
    sky_heat_flow_rate_w_m2: float,
    external_surface_node_number: int = 1,
    next_construction_node_number: int | None = None,
    row_id: str | None = None,
    row_index: int | None = None,
) -> MatrixAssemblyRowSpec:
    indices = get_element_external_surface_state_vector_indices_41(
        layout=layout,
        element_id=element_id,
        external_surface_node_number=external_surface_node_number,
        next_construction_node_number=next_construction_node_number,
    )
    own_index = int(indices["external_surface_index"])
    selected_row_index = own_index if row_index is None else int(row_index)
    if selected_row_index != own_index:
        raise ValueError("Equation (41) row_index must equal the external surface-node state-vector index")
    local_row = assemble_external_surface_node_balance_41(
        areal_heat_capacity_j_m2k=areal_heat_capacity_j_m2k,
        time_step_s=time_step_s,
        conductance_to_next_node_w_m2k=conductance_to_next_node_w_m2k,
        external_convective_heat_transfer_coefficient_w_m2k=external_convective_heat_transfer_coefficient_w_m2k,
        external_radiative_heat_transfer_coefficient_w_m2k=external_radiative_heat_transfer_coefficient_w_m2k,
        previous_node_temperature_c=previous_external_surface_temperature_c,
        external_environment_temperature_c=external_environment_temperature_c,
        solar_absorption_coefficient=solar_absorption_coefficient,
        diffuse_solar_irradiance_w_m2=diffuse_solar_irradiance_w_m2,
        direct_solar_irradiance_w_m2=direct_solar_irradiance_w_m2,
        obstacle_shading_reduction_factor=obstacle_shading_reduction_factor,
        sky_heat_flow_rate_w_m2=sky_heat_flow_rate_w_m2,
    )
    coefficient_by_index = {
        own_index: float(local_row["own_node_coefficient_w_m2k"]),
        int(indices["next_construction_node_index"]): float(local_row["next_node_coefficient_w_m2k"]),
    }
    return MatrixAssemblyRowSpec(
        row_id=str(row_id or f"element_external_surface_{str(element_id).strip()}_eq41").strip(),
        row_index=selected_row_index,
        equation_reference="41",
        row_kind="element_external_surface",
        coefficient_by_index=coefficient_by_index,
        rhs_value=float(local_row["rhs_total_w_m2"]),
        notes=(
            "Equation (41) external surface-node row coefficients derived per unit area from explicit external boundary, "
            "absorbed solar, sky-radiation, capacity, and adjacent-node conductance inputs, then mapped to the Equation (37) state-vector layout."
        ),
    )


build_element_external_surface_matrix_row_spec_41.__doc__ = _doc(
    "Build a MatrixAssemblyRowSpec for one Clause 6.5.6.3 Equation (41) element external-surface row.",
    "Equation (41) external-surface matrix row",
    "ISO52016_PROC_6_5_6_3_EQ41_BUILD_EXTERNAL_SURFACE_ROW_SPEC",
    "A[row, pli] = kappa/dt + h_ce + h_re + h_next; A[row, pli+1] = -h_next; B[row] = kappa/dt theta_pli,t-1 + (h_ce+h_re) theta_e + a_sol(I_dif+I_dir F_sh) - Phi_sky.",
    "MatrixAssemblyRowSpec",
    "tests/test_hourly_element_external_surface_coefficients.py::test_build_element_external_surface_matrix_row_spec_41",
    "layout = build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 5}]); build_element_external_surface_matrix_row_spec_41(layout, 'wall', 7200, 3600, 1, 3, 4, 20, 0, 0.6, 100, 200, 0.5, 20).equation_reference",
    "'41'",
)


def evaluate_element_external_surface_matrix_row_residual_41(row_spec: Mapping[str, Any] | MatrixAssemblyRowSpec, state_vector_temperatures_c: Sequence[float]) -> float:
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


evaluate_element_external_surface_matrix_row_residual_41.__doc__ = _doc(
    "Evaluate the residual of a state-vector-indexed Equation (41) external-surface matrix row.",
    "Equation (41) matrix-row residual",
    "ISO52016_PROC_6_5_6_3_EQ41_ROW_RESIDUAL",
    "residual = Σ(A[row, i] X[i]) - B[row].",
    "float",
    "tests/test_hourly_element_external_surface_coefficients.py::test_evaluate_element_external_surface_matrix_row_residual_41",
    "evaluate_element_external_surface_matrix_row_residual_41({'coefficient_by_index': {'0': 2.0}, 'rhs_value': 4.0}, [3.0])",
    "2.0",
)


def summarize_hourly_solver_element_external_surface_row_coefficients_6_5_6_3(input_data: Mapping[str, Any]) -> dict[str, Any]:
    if not isinstance(input_data, Mapping):
        raise ValueError("input_data must be an object")
    zone_id = str(input_data.get("zone_id", "ztc_1")).strip() or "ztc_1"
    element_node_specs = input_data.get("element_node_specs")
    if not isinstance(element_node_specs, list):
        raise ValueError("input_data.element_node_specs must be a list")
    layout = build_state_vector_layout_37(element_node_specs=element_node_specs, zone_id=zone_id)
    row_spec = build_element_external_surface_matrix_row_spec_41(
        layout=layout,
        element_id=str(input_data["element_id"]),
        areal_heat_capacity_j_m2k=input_data["areal_heat_capacity_j_m2k"],
        time_step_s=input_data["time_step_s"],
        conductance_to_next_node_w_m2k=input_data["conductance_to_next_node_w_m2k"],
        external_convective_heat_transfer_coefficient_w_m2k=input_data["external_convective_heat_transfer_coefficient_w_m2k"],
        external_radiative_heat_transfer_coefficient_w_m2k=input_data["external_radiative_heat_transfer_coefficient_w_m2k"],
        previous_external_surface_temperature_c=input_data["previous_external_surface_temperature_c"],
        external_environment_temperature_c=input_data["external_environment_temperature_c"],
        solar_absorption_coefficient=input_data["solar_absorption_coefficient"],
        diffuse_solar_irradiance_w_m2=input_data["diffuse_solar_irradiance_w_m2"],
        direct_solar_irradiance_w_m2=input_data["direct_solar_irradiance_w_m2"],
        obstacle_shading_reduction_factor=input_data["obstacle_shading_reduction_factor"],
        sky_heat_flow_rate_w_m2=input_data["sky_heat_flow_rate_w_m2"],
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
        residual = evaluate_element_external_surface_matrix_row_residual_41(row_spec, state_vector_temperatures)
    indices = get_element_external_surface_state_vector_indices_41(
        layout=layout,
        element_id=str(input_data["element_id"]),
        external_surface_node_number=int(input_data.get("external_surface_node_number", 1)),
        next_construction_node_number=input_data.get("next_construction_node_number"),
    )
    summary: dict[str, Any] = {
        "audit_id": "ISO52016_PROC_6_5_6_3_EQ41_MATRIX_ASSEMBLY_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "6.5.6.3.5",
        "equation": "41",
        "zone_id": zone_id,
        "element_id": str(input_data["element_id"]),
        "state_vector_length": layout["state_vector_length"],
        "external_surface_indices": indices,
        "matrix_row_spec": _row_spec_to_dict(row_spec),
        "inserted_row_count": assembly["inserted_row_count"],
        "missing_row_indices": assembly["missing_row_indices"],
        "validation": validation,
        "residual_w_m2": residual,
        "release_gate": "equation_41_external_surface_row_coefficients_only_no_equation_42_no_hourly_solution_no_clause_7_2_verification",
    }
    if bool(input_data.get("include_matrix_values", False)):
        summary["matrix_a"] = assembly["matrix_a"]
        summary["vector_b"] = assembly["vector_b"]
    return summary


summarize_hourly_solver_element_external_surface_row_coefficients_6_5_6_3.__doc__ = _doc(
    "Summarize the state-vector-indexed Equation (41) external-surface row coefficients for one building element.",
    "Equation (41) external-surface row coefficient summary",
    "ISO52016_PROC_6_5_6_3_EQ41_MATRIX_ASSEMBLY_SUMMARY",
    "summary = state-vector layout + external/next-node indices + Equation (41) row spec + partial Matrix A/Vector B scaffold status.",
    "dict[str, object]",
    "tests/test_hourly_element_external_surface_coefficients.py::test_summary_builds_partial_matrix_with_equation_41_row",
    "summarize_hourly_solver_element_external_surface_row_coefficients_6_5_6_3({'element_node_specs': [{'element_id': 'wall', 'node_count': 5}], 'element_id': 'wall', 'areal_heat_capacity_j_m2k': 0, 'time_step_s': 3600, 'conductance_to_next_node_w_m2k': 0, 'external_convective_heat_transfer_coefficient_w_m2k': 0, 'external_radiative_heat_transfer_coefficient_w_m2k': 0, 'previous_external_surface_temperature_c': 20, 'external_environment_temperature_c': 0, 'solar_absorption_coefficient': 0, 'diffuse_solar_irradiance_w_m2': 0, 'direct_solar_irradiance_w_m2': 0, 'obstacle_shading_reduction_factor': 0, 'sky_heat_flow_rate_w_m2': 0})['equation']",
    "'41'",
)


def write_hourly_element_external_surface_coefficients_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    output = Path(output_dir)
    output.mkdir(parents=True, exist_ok=True)
    json_path = output / f"{file_stem}.json"
    md_path = output / f"{file_stem}.md"
    json_path.write_text(json.dumps(dict(summary), indent=2, ensure_ascii=False), encoding="utf-8")
    row_spec = summary.get("matrix_row_spec", {}) if isinstance(summary, Mapping) else {}
    lines = [
        "# ISO 52016-1 Clause 6.5.6.3 Equation (41) element external-surface row coefficients",
        "",
        f"Package version: {summary.get('package_version')}",
        f"Zone: {summary.get('zone_id')}",
        f"Element: {summary.get('element_id')}",
        f"State-vector length: {summary.get('state_vector_length')}",
        f"External surface row index: {row_spec.get('row_index') if isinstance(row_spec, Mapping) else None}",
        f"Coefficient count: {len(row_spec.get('coefficient_by_index', {})) if isinstance(row_spec, Mapping) else 0}",
        f"Residual W/m²: {summary.get('residual_w_m2')}",
        f"Release gate: {summary.get('release_gate')}",
        "",
        "This report inserts only one Equation (41) building-element external-surface row. It does not assemble Equation (42), solve the hourly matrix, or validate Clause 7.2 cases.",
    ]
    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return {"json_report_path": str(json_path), "markdown_report_path": str(md_path)}


write_hourly_element_external_surface_coefficients_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the Equation (41) element external-surface row coefficient summary.",
    "Equation (41) external-surface coefficient report writer",
    "ISO52016_PROC_6_5_6_3_EQ41_WRITE_COEFF_REPORT",
    "report files = serialize(summary) as JSON plus concise Markdown coefficient status.",
    "dict[str, str]",
    "tests/test_hourly_element_external_surface_coefficients.py::test_write_hourly_element_external_surface_coefficients_report_files",
    "write_hourly_element_external_surface_coefficients_report_files({'package_version': PACKAGE_VERSION}, '/tmp', 'eq41').keys()",
    "dict_keys(['json_report_path', 'markdown_report_path'])",
)
