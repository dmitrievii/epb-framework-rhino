"""Complete element-row-set assembly for ISO 52016-1 Clause 6.5.6.3 Equations (39) to (42)."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_element_external_surface_coefficients import build_element_external_surface_matrix_row_spec_41
from .hourly_element_inside_node_coefficients import build_element_inside_node_matrix_row_spec_40
from .hourly_element_internal_surface_coefficients import build_element_internal_surface_matrix_row_spec_39
from .hourly_internal_partition_external_surface_override import build_internal_partition_external_surface_override_matrix_row_spec_42
from .hourly_matrix_assembly_scaffold import MatrixAssemblyRowSpec, assemble_matrix_from_row_specs_37, validate_matrix_assembly_scaffold_37
from .hourly_state_vector import build_state_vector_layout_37, validate_state_vector_layout_37

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.53_hourly_solver_complete_element_row_set_clause_6_5_6_3"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6563_complete_element_row_set.json"


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.3
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative row-assembly implementation helper

    Mathematical form:
        {mathematical_form}

    Parameters:
        layout:
            Type: dict[str, object]
            Unit: state-vector metadata
            Meaning: Equation (37) state-vector layout containing one row/unknown per building-element node plus the internal air-temperature unknown.
            Valid range: Valid layout from build_state_vector_layout_37.
            Source: standard_core.hourly_state_vector.
        element_row_inputs:
            Type: list[dict[str, object]]
            Unit: mixed coefficient inputs
            Meaning: Explicit per-element input records for Equation (39), Equation (40), Equation (41), and optionally Equation (42) row builders.
            Valid range: One record per building element in the state-vector layout; no missing element IDs.
            Source: caller or schema-validated example input.
        radiative_surfaces:
            Type: list[dict[str, object]]
            Unit: m²
            Meaning: Internal-surface area records used by Equation (39) to derive A_elk/A_tot radiative weights.
            Valid range: One or more non-negative area records with positive total area.
            Source: explicit geometry input.
        common_terms:
            Type: dict[str, object] | None
            Unit: W and dimensionless fractions
            Meaning: Zone-level gain and convective-fraction terms shared by all Equation (39) internal-surface rows unless overridden per element.
            Valid range: Mapping with explicit values for heat gains and convective fractions.
            Source: audited helper outputs or caller.
        row_specs:
            Type: list[MatrixAssemblyRowSpec | dict[str, object]]
            Unit: W/(m²·K) and W/m² row terms
            Meaning: Element-node row specifications generated from Equations (39) to (42).
            Valid range: One row per element-node unknown; no internal-air row.
            Source: build_complete_element_row_specs_39_to_42.
        assembly:
            Type: dict[str, object]
            Unit: Matrix A / Vector B metadata
            Meaning: Equation (37) matrix scaffold populated with complete element rows.
            Valid range: Square matrix scaffold with every element-node row inserted and internal-air row still absent unless added by another module.
            Source: assemble_complete_element_matrix_rows_39_to_42.
        state_vector_temperatures_c:
            Type: list[float]
            Unit: °C
            Meaning: Trial or solved Equation (37) state-vector temperatures for residual diagnostics.
            Valid range: Length equal to the layout state-vector length.
            Source: explicit caller input or future solver output.
        input_data:
            Type: dict[str, object]
            Unit: mixed JSON-compatible input data
            Meaning: Runner-facing input block containing layout declarations, element row inputs, radiative surfaces, and optional residual vector.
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
        Unit: W/(m²·K), W/m², °C residuals, or metadata depending on function
        Meaning: Complete element row specifications, matrix assembly, validation status, residual diagnostics, metadata, summary, or report file paths.

    Assumptions:
        - The caller supplies all physical coefficients explicitly from audited helper modules or documented external sources.
        - Element nodes follow the Clause 6.5.6.1 outside-to-inside node numbering rule.
        - Equation (42) is selected only when the caller explicitly marks an element as an internal-partition external-side override.

    Sign convention:
        - Couplings to neighbouring temperatures are inherited from the Equation (39) to Equation (42) row builders.
        - A positive residual means Σ(A[row, i] X[i]) is greater than B[row].
        - This module does not alter heating/cooling load sign conventions supplied to Equation (39).

    Unit convention:
        - Matrix coefficients are expressed in W/(m²·K) for element balance rows.
        - Vector B element-row values are expressed in W/m².
        - State-vector temperatures are expressed in °C.

    Applicability:
        - Applies to assembling building-element rows for Clause 6.5.6.3 after state-vector indexing has been established.
        - This module covers element-node rows only; the internal air-temperature row is assembled separately by Clause 6.5.6.2 Equation (38).

    Limitations:
        - Does not assemble the zone air-balance row unless supplied by another module.
        - Does not solve Equation (37).
        - Does not make Clause 7.2 verification cases runnable.

    Raises:
        ValueError: If required per-element input data are missing, inconsistent with the state-vector layout, or produce incomplete element-node row coverage.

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


def _as_float(value: Any, name: str) -> float:
    try:
        result = float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc
    if result != result or result in (float("inf"), float("-inf")):
        raise ValueError(f"{name} must be finite")
    return result


def _row_spec_to_dict(row_spec: MatrixAssemblyRowSpec) -> dict[str, Any]:
    return {
        "row_id": row_spec.row_id,
        "row_index": row_spec.row_index,
        "equation_reference": row_spec.equation_reference,
        "row_kind": row_spec.row_kind,
        "coefficient_by_index": {str(key): value for key, value in row_spec.coefficient_by_index.items()},
        "rhs_value": row_spec.rhs_value,
        "notes": row_spec.notes,
    }


def _element_node_counts_from_layout(layout: Mapping[str, Any]) -> dict[str, int]:
    entries = layout.get("entries")
    if not isinstance(entries, list):
        raise ValueError("layout.entries must be a list")
    node_counts: dict[str, int] = {}
    for entry in entries:
        if isinstance(entry, Mapping) and entry.get("variable_kind") == "element_node":
            element_id = str(entry.get("element_id", "")).strip()
            node_number = int(entry.get("node_number"))
            if not element_id:
                raise ValueError("element-node entries must contain element_id")
            node_counts[element_id] = max(node_counts.get(element_id, 0), node_number)
    if not node_counts:
        raise ValueError("layout contains no element-node entries")
    return node_counts


def _element_order_from_layout(layout: Mapping[str, Any]) -> list[str]:
    entries = layout.get("entries")
    ordered: list[tuple[int, str]] = []
    if not isinstance(entries, list):
        raise ValueError("layout.entries must be a list")
    for entry in entries:
        if isinstance(entry, Mapping) and entry.get("variable_kind") == "element_node" and int(entry.get("node_number")) == 1:
            ordered.append((int(entry.get("index")), str(entry.get("element_id")).strip()))
    return [element_id for _, element_id in sorted(ordered)]


def _element_inputs_by_id(element_row_inputs: Sequence[Mapping[str, Any]]) -> dict[str, Mapping[str, Any]]:
    if isinstance(element_row_inputs, (str, bytes)) or not isinstance(element_row_inputs, Sequence):
        raise ValueError("element_row_inputs must be a sequence")
    result: dict[str, Mapping[str, Any]] = {}
    for item in element_row_inputs:
        record = _as_mapping(item, "element_row_inputs item")
        element_id = str(record.get("element_id", "")).strip()
        if not element_id:
            raise ValueError("each element_row_inputs item requires non-empty element_id")
        if element_id in result:
            raise ValueError(f"duplicate element_row_inputs record for {element_id!r}")
        result[element_id] = record
    return result


def _inside_node_input(record: Mapping[str, Any], node_number: int) -> Mapping[str, Any]:
    inside_nodes = record.get("inside_nodes", [])
    if not isinstance(inside_nodes, list):
        raise ValueError(f"element {record.get('element_id')} inside_nodes must be a list")
    for item in inside_nodes:
        node = _as_mapping(item, "inside_nodes item")
        if int(node.get("node_number", -1)) == int(node_number):
            return node
    raise ValueError(f"missing inside_nodes input for element {record.get('element_id')!r}, node {node_number}")


def _common_value(record: Mapping[str, Any], common_terms: Mapping[str, Any], key: str) -> Any:
    if key in record:
        return record[key]
    if key in common_terms:
        return common_terms[key]
    raise ValueError(f"missing common Equation (39) term: {key}")


def load_hourly_complete_element_row_set_metadata() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_hourly_complete_element_row_set_metadata.__doc__ = _doc(
    "Load concise metadata for the Clause 6.5.6.3 complete element-row-set assembly module.",
    "Equations (39) to (42) element-row-set metadata",
    "ISO52016_PROC_6_5_6_3_COMPLETE_ELEMENT_ROW_SET_METADATA",
    "Read-only JSON metadata lookup; no thermal equation is evaluated.",
    "dict[str, object]",
    "tests/test_hourly_complete_element_row_set.py::test_load_hourly_complete_element_row_set_metadata",
    "load_hourly_complete_element_row_set_metadata()['clause']",
    "'6.5.6.3'",
)


def build_complete_element_row_specs_39_to_42(
    layout: Mapping[str, Any],
    element_row_inputs: Sequence[Mapping[str, Any]],
    radiative_surfaces: Sequence[Mapping[str, Any]],
    common_terms: Mapping[str, Any] | None = None,
) -> list[MatrixAssemblyRowSpec]:
    validation = validate_state_vector_layout_37(layout)
    if not validation.get("valid"):
        raise ValueError("layout must be a valid Equation (37) state-vector layout")
    common = {} if common_terms is None else _as_mapping(common_terms, "common_terms")
    radiative_surface_rows = _as_list(list(radiative_surfaces), "radiative_surfaces")
    by_id = _element_inputs_by_id(element_row_inputs)
    node_counts = _element_node_counts_from_layout(layout)
    missing = sorted(set(node_counts) - set(by_id))
    if missing:
        raise ValueError(f"missing element_row_inputs for elements: {missing}")
    extra = sorted(set(by_id) - set(node_counts))
    if extra:
        raise ValueError(f"element_row_inputs contain elements not present in layout: {extra}")

    row_specs: list[MatrixAssemblyRowSpec] = []
    for element_id in _element_order_from_layout(layout):
        node_count = node_counts[element_id]
        record = by_id[element_id]
        time_step_s = _common_value(record, common, "time_step_s")
        external_surface = _as_mapping(record.get("external_surface"), f"{element_id}.external_surface")
        use_internal_partition_override = bool(
            record.get("use_internal_partition_external_surface_override", False)
            or external_surface.get("use_internal_partition_external_surface_override", False)
        )
        if use_internal_partition_override:
            row_specs.append(build_internal_partition_external_surface_override_matrix_row_spec_42(
                layout=layout,
                element_id=element_id,
                areal_heat_capacity_j_m2k=external_surface["areal_heat_capacity_j_m2k"],
                time_step_s=time_step_s,
                conductance_to_next_node_w_m2k=external_surface["conductance_to_next_node_w_m2k"],
                previous_external_surface_temperature_c=external_surface["previous_external_surface_temperature_c"],
                external_environment_temperature_c=external_surface.get("external_environment_temperature_c", 0.0),
            ))
        else:
            row_specs.append(build_element_external_surface_matrix_row_spec_41(
                layout=layout,
                element_id=element_id,
                areal_heat_capacity_j_m2k=external_surface["areal_heat_capacity_j_m2k"],
                time_step_s=time_step_s,
                conductance_to_next_node_w_m2k=external_surface["conductance_to_next_node_w_m2k"],
                external_convective_heat_transfer_coefficient_w_m2k=external_surface["external_convective_heat_transfer_coefficient_w_m2k"],
                external_radiative_heat_transfer_coefficient_w_m2k=external_surface["external_radiative_heat_transfer_coefficient_w_m2k"],
                previous_external_surface_temperature_c=external_surface["previous_external_surface_temperature_c"],
                external_environment_temperature_c=external_surface["external_environment_temperature_c"],
                solar_absorption_coefficient=external_surface["solar_absorption_coefficient"],
                diffuse_solar_irradiance_w_m2=external_surface["diffuse_solar_irradiance_w_m2"],
                direct_solar_irradiance_w_m2=external_surface["direct_solar_irradiance_w_m2"],
                obstacle_shading_reduction_factor=external_surface["obstacle_shading_reduction_factor"],
                sky_heat_flow_rate_w_m2=external_surface["sky_heat_flow_rate_w_m2"],
            ))

        for node_number in range(2, node_count):
            node = _inside_node_input(record, node_number)
            row_specs.append(build_element_inside_node_matrix_row_spec_40(
                layout=layout,
                element_id=element_id,
                node_number=node_number,
                areal_heat_capacity_j_m2k=node["areal_heat_capacity_j_m2k"],
                time_step_s=time_step_s,
                conductance_to_previous_node_w_m2k=node["conductance_to_previous_node_w_m2k"],
                conductance_to_next_node_w_m2k=node["conductance_to_next_node_w_m2k"],
                previous_inside_node_temperature_c=node["previous_inside_node_temperature_c"],
            ))

        internal_surface = _as_mapping(record.get("internal_surface"), f"{element_id}.internal_surface")
        row_specs.append(build_element_internal_surface_matrix_row_spec_39(
            layout=layout,
            element_id=element_id,
            radiative_surfaces=radiative_surface_rows,
            areal_heat_capacity_j_m2k=internal_surface["areal_heat_capacity_j_m2k"],
            time_step_s=time_step_s,
            conductance_to_previous_node_w_m2k=internal_surface["conductance_to_previous_node_w_m2k"],
            internal_convective_heat_transfer_coefficient_w_m2k=internal_surface["internal_convective_heat_transfer_coefficient_w_m2k"],
            internal_radiative_heat_transfer_coefficient_w_m2k=internal_surface["internal_radiative_heat_transfer_coefficient_w_m2k"],
            previous_internal_surface_temperature_c=internal_surface["previous_internal_surface_temperature_c"],
            internal_heat_gain_w=_common_value(record, common, "internal_heat_gain_w"),
            solar_heat_gain_w=_common_value(record, common, "solar_heat_gain_w"),
            heating_cooling_load_w=_common_value(record, common, "heating_cooling_load_w"),
            convective_fraction_internal_gains=_common_value(record, common, "convective_fraction_internal_gains"),
            convective_fraction_solar_gains=_common_value(record, common, "convective_fraction_solar_gains"),
            convective_fraction_heating_cooling_system=_common_value(record, common, "convective_fraction_heating_cooling_system"),
        ))
    return row_specs


build_complete_element_row_specs_39_to_42.__doc__ = _doc(
    "Build one MatrixAssemblyRowSpec for every building-element node using Equations (39) to (42).",
    "Equations (39), (40), (41), and (42) complete element row set",
    "ISO52016_PROC_6_5_6_3_COMPLETE_ELEMENT_ROW_SPECS",
    "node 1 -> Eq. (41) or Eq. (42); nodes 2..pln-1 -> Eq. (40); node pln -> Eq. (39).",
    "list[MatrixAssemblyRowSpec]",
    "tests/test_hourly_complete_element_row_set.py::test_build_complete_element_row_specs_for_opaque_element_covers_all_nodes",
    "len(build_complete_element_row_specs_39_to_42(build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 3}]), [...], [...], {...}))",
    "3",
)


def validate_complete_element_row_set_39_to_42(layout: Mapping[str, Any], assembly: Mapping[str, Any]) -> dict[str, Any]:
    validation = validate_state_vector_layout_37(layout)
    if not validation.get("valid"):
        raise ValueError("layout must be a valid Equation (37) state-vector layout")
    entries = layout.get("entries")
    if not isinstance(entries, list):
        raise ValueError("layout.entries must be a list")
    element_node_indices = {int(entry["index"]) for entry in entries if isinstance(entry, Mapping) and entry.get("variable_kind") == "element_node"}
    internal_air_indices = {int(entry["index"]) for entry in entries if isinstance(entry, Mapping) and entry.get("variable_kind") == "internal_air_temperature"}
    inserted_rows = assembly.get("inserted_rows", [])
    if not isinstance(inserted_rows, list):
        raise ValueError("assembly.inserted_rows must be a list")
    inserted_indices = {int(row["row_index"]) for row in inserted_rows if isinstance(row, Mapping)}
    equation_refs = sorted({str(row.get("equation_reference")) for row in inserted_rows if isinstance(row, Mapping)})
    missing_element_node_indices = sorted(element_node_indices - inserted_indices)
    non_element_row_indices = sorted(inserted_indices - element_node_indices)
    valid_equation_refs = {"39", "40", "41", "42"}
    invalid_equation_refs = sorted(set(equation_refs) - valid_equation_refs)
    status = {
        "valid": not missing_element_node_indices and not non_element_row_indices and not invalid_equation_refs,
        "element_node_row_count_required": len(element_node_indices),
        "element_node_row_count_inserted": len(inserted_indices & element_node_indices),
        "missing_element_node_indices": missing_element_node_indices,
        "non_element_row_indices": non_element_row_indices,
        "internal_air_row_indices_not_part_of_element_row_set": sorted(internal_air_indices),
        "equation_references_present": equation_refs,
        "invalid_equation_references": invalid_equation_refs,
        "complete_element_row_set": not missing_element_node_indices and not non_element_row_indices and not invalid_equation_refs,
        "complete_hourly_solver": False,
        "release_gate": "complete_element_rows_only_zone_air_row_and_solver_still_required",
    }
    return status


validate_complete_element_row_set_39_to_42.__doc__ = _doc(
    "Validate that the Matrix A / Vector B scaffold contains every element-node row from Equations (39) to (42).",
    "Equations (39) to (42) element-row completeness status",
    "ISO52016_PROC_6_5_6_3_COMPLETE_ELEMENT_ROW_SET_VALIDATE",
    "valid iff all element-node indices have rows and no internal-air or unrelated rows are included.",
    "dict[str, object]",
    "tests/test_hourly_complete_element_row_set.py::test_validate_complete_element_row_set_reports_internal_air_row_as_remaining_solver_work",
    "validate_complete_element_row_set_39_to_42(layout, assembly)['complete_hourly_solver']",
    "False",
)


def assemble_complete_element_matrix_rows_39_to_42(
    layout: Mapping[str, Any],
    row_specs: Sequence[Mapping[str, Any] | MatrixAssemblyRowSpec],
) -> dict[str, Any]:
    assembly = assemble_matrix_from_row_specs_37(layout, row_specs, require_all_rows=False)
    scaffold_status = validate_matrix_assembly_scaffold_37(assembly, require_all_rows=False)
    element_status = validate_complete_element_row_set_39_to_42(layout, assembly)
    assembly["matrix_scaffold_validation"] = scaffold_status
    assembly["complete_element_row_set_status"] = element_status
    assembly["release_gate"] = "complete_element_rows_only_no_zone_air_row_no_matrix_solution_no_clause_7_2_verification"
    return assembly


assemble_complete_element_matrix_rows_39_to_42.__doc__ = _doc(
    "Assemble Matrix A and Vector B with all Clause 6.5.6.3 element rows inserted.",
    "Equation (37) matrix scaffold populated by Equations (39) to (42)",
    "ISO52016_PROC_6_5_6_3_COMPLETE_ELEMENT_MATRIX_ASSEMBLY",
    "A and B receive every element-node row; the internal-air row remains explicitly absent until Equation (38) is added.",
    "dict[str, object]",
    "tests/test_hourly_complete_element_row_set.py::test_assemble_complete_element_matrix_rows_marks_element_set_complete_but_solver_incomplete",
    "assemble_complete_element_matrix_rows_39_to_42(layout, row_specs)['complete_element_row_set_status']['complete_hourly_solver']",
    "False",
)


def evaluate_complete_element_row_set_residuals_39_to_42(
    row_specs: Sequence[Mapping[str, Any] | MatrixAssemblyRowSpec],
    state_vector_temperatures_c: Sequence[float],
) -> list[dict[str, Any]]:
    if isinstance(row_specs, (str, bytes)) or not isinstance(row_specs, Sequence):
        raise ValueError("row_specs must be a sequence")
    if isinstance(state_vector_temperatures_c, (str, bytes)) or not isinstance(state_vector_temperatures_c, Sequence):
        raise ValueError("state_vector_temperatures_c must be a sequence")
    vector = [_as_float(value, f"state_vector_temperatures_c[{index}]") for index, value in enumerate(state_vector_temperatures_c)]
    residuals: list[dict[str, Any]] = []
    for raw_row in row_specs:
        if isinstance(raw_row, MatrixAssemblyRowSpec):
            row = raw_row
        elif isinstance(raw_row, Mapping):
            row = MatrixAssemblyRowSpec(
                row_id=str(raw_row["row_id"]),
                row_index=int(raw_row["row_index"]),
                equation_reference=str(raw_row["equation_reference"]),
                row_kind=str(raw_row["row_kind"]),
                coefficient_by_index={int(k): float(v) for k, v in _as_mapping(raw_row["coefficient_by_index"], "coefficient_by_index").items()},
                rhs_value=float(raw_row["rhs_value"]),
                notes=str(raw_row.get("notes", "")),
            )
        else:
            raise ValueError("row_specs items must be MatrixAssemblyRowSpec or mapping")
        lhs = 0.0
        for raw_index, raw_coefficient in row.coefficient_by_index.items():
            index = int(raw_index)
            if index < 0 or index >= len(vector):
                raise ValueError(f"coefficient index out of state-vector range: {index}")
            lhs += float(raw_coefficient) * vector[index]
        residuals.append({
            "row_id": row.row_id,
            "row_index": row.row_index,
            "equation_reference": row.equation_reference,
            "row_kind": row.row_kind,
            "lhs_value": lhs,
            "rhs_value": row.rhs_value,
            "residual_lhs_minus_rhs": lhs - row.rhs_value,
        })
    return residuals


evaluate_complete_element_row_set_residuals_39_to_42.__doc__ = _doc(
    "Evaluate residual diagnostics for every Equation (39) to Equation (42) element row.",
    "Equations (39) to (42) row residuals",
    "ISO52016_PROC_6_5_6_3_COMPLETE_ELEMENT_ROW_RESIDUALS",
    "for each row: residual = Σ(A[row, i] X[i]) - B[row].",
    "list[dict[str, object]]",
    "tests/test_hourly_complete_element_row_set.py::test_evaluate_complete_element_row_set_residuals_returns_one_result_per_row",
    "evaluate_complete_element_row_set_residuals_39_to_42([{'row_id':'r','row_index':0,'equation_reference':'40','row_kind':'element_internal_node','coefficient_by_index':{'0':2},'rhs_value':3}], [2])[0]['residual_lhs_minus_rhs']",
    "1.0",
)


def summarize_hourly_solver_complete_element_row_set_6_5_6_3(input_data: Mapping[str, Any]) -> dict[str, Any]:
    if not isinstance(input_data, Mapping):
        raise ValueError("input_data must be an object")
    zone_id = str(input_data.get("zone_id", "ztc_1")).strip() or "ztc_1"
    element_node_specs = _as_list(input_data.get("element_node_specs"), "input_data.element_node_specs")
    layout = build_state_vector_layout_37(element_node_specs=element_node_specs, zone_id=zone_id)
    common_terms = _as_mapping(input_data.get("common_terms", {}), "input_data.common_terms")
    radiative_surfaces = _as_list(input_data.get("radiative_surfaces"), "input_data.radiative_surfaces")
    element_row_inputs = _as_list(input_data.get("element_row_inputs"), "input_data.element_row_inputs")
    row_specs = build_complete_element_row_specs_39_to_42(
        layout=layout,
        element_row_inputs=element_row_inputs,
        radiative_surfaces=radiative_surfaces,
        common_terms=common_terms,
    )
    assembly = assemble_complete_element_matrix_rows_39_to_42(layout, row_specs)
    residuals = None
    if "state_vector_temperatures_c" in input_data:
        residuals = evaluate_complete_element_row_set_residuals_39_to_42(row_specs, _as_list(input_data["state_vector_temperatures_c"], "state_vector_temperatures_c"))
    row_specs_as_dict = [_row_spec_to_dict(row) for row in row_specs]
    return {
        "audit_id": "ISO52016_PROC_6_5_6_3_COMPLETE_ELEMENT_ROW_SET_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "6.5.6.3",
        "equations": ["39", "40", "41", "42"],
        "zone_id": zone_id,
        "layout": layout,
        "row_specs": row_specs_as_dict,
        "row_count": len(row_specs_as_dict),
        "equation_reference_counts": {ref: sum(1 for row in row_specs_as_dict if row["equation_reference"] == ref) for ref in ["39", "40", "41", "42"]},
        "matrix_assembly": assembly,
        "complete_element_row_set_status": assembly["complete_element_row_set_status"],
        "residuals": residuals,
        "status": "complete_element_row_set_assembled_no_zone_air_row_no_equation_37_solution_no_clause_7_2_verification",
        "release_gate": "zone_air_row_full_matrix_solution_and_verification_still_required",
    }


summarize_hourly_solver_complete_element_row_set_6_5_6_3.__doc__ = _doc(
    "Summarize complete Clause 6.5.6.3 element-row assembly for a runner-facing input block.",
    "Equations (39) to (42) complete element row set summary",
    "ISO52016_PROC_6_5_6_3_COMPLETE_ELEMENT_ROW_SET_SUMMARY",
    "summary = layout + complete element rows + matrix scaffold + release gate; no solve step is executed.",
    "dict[str, object]",
    "tests/test_hourly_complete_element_row_set.py::test_summary_reports_complete_element_rows_and_incomplete_full_solver",
    "summarize_hourly_solver_complete_element_row_set_6_5_6_3(input_data)['complete_element_row_set_status']['complete_element_row_set']",
    "True",
)


def write_hourly_complete_element_row_set_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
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
    status = summary.get("complete_element_row_set_status", {})
    equation_counts = summary.get("equation_reference_counts", {})
    md_path.write_text(
        "# Clause 6.5.6.3 complete element row set\n\n"
        f"Package version: `{PACKAGE_VERSION}`\n\n"
        f"Status: `{summary.get('status')}`\n\n"
        f"Element row count: `{summary.get('row_count')}`\n\n"
        f"Equation reference counts: `{equation_counts}`\n\n"
        f"Complete element row set: `{status.get('complete_element_row_set')}`\n\n"
        f"Complete hourly solver: `{status.get('complete_hourly_solver')}`\n\n"
        f"Release gate: `{summary.get('release_gate')}`\n\n"
        "This report inserts the building-element rows of Equations (39) to (42) only. The zone-air row, matrix solution, and Clause 7.2 verification remain separate release gates.\n",
        encoding="utf-8",
    )
    return {"json": str(json_path), "markdown": str(md_path)}


write_hourly_complete_element_row_set_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the complete Clause 6.5.6.3 element-row-set summary.",
    "Equations (39) to (42) element-row-set report",
    "ISO52016_PROC_6_5_6_3_COMPLETE_ELEMENT_ROW_SET_WRITE_REPORT",
    "report files = JSON(summary) + concise Markdown release-gate report.",
    "dict[str, str]",
    "tests/test_hourly_complete_element_row_set.py::test_write_hourly_complete_element_row_set_report_files",
    "write_hourly_complete_element_row_set_report_files({'status':'x','row_count':0,'complete_element_row_set_status':{}}, tmp_path, 'case')['json'].endswith('.json')",
    "True",
)
