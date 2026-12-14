"""Full one-hour Matrix A / Vector B assembly for ISO 52016-1 Clause 6.5.6."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_complete_element_row_set import (
    build_complete_element_row_specs_39_to_42,
    evaluate_complete_element_row_set_residuals_39_to_42,
)
from .hourly_matrix_assembly_scaffold import (
    MatrixAssemblyRowSpec,
    assemble_matrix_from_row_specs_37,
    validate_matrix_assembly_scaffold_37,
)
from .hourly_state_vector import build_state_vector_layout_37, validate_state_vector_layout_37
from .hourly_zone_air_balance_coefficients import (
    build_zone_air_balance_matrix_row_spec_38,
    evaluate_zone_air_balance_matrix_row_residual_38,
)

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.54_hourly_solver_full_matrix_assembly_clause_6_5_6"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause656_full_matrix_assembly.json"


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
        Normative status: normative matrix-assembly implementation helper

    Mathematical form:
        {mathematical_form}

    Parameters:
        layout:
            Type: dict[str, object]
            Unit: state-vector metadata
            Meaning: Equation (37) state-vector layout containing all building-element node unknowns and the internal air-temperature unknown.
            Valid range: Valid layout produced by build_state_vector_layout_37.
            Source: standard_core.hourly_state_vector.
        zone_air_input:
            Type: dict[str, object]
            Unit: W/K, W, J/K, s, °C, and dimensionless fractions
            Meaning: Explicit Equation (38) zone-air-balance input data.
            Valid range: Contains all required scalar, ventilation, and element-coupling fields; no implicit Annex B defaults.
            Source: audited helper outputs or schema-validated caller input.
        element_row_inputs:
            Type: list[dict[str, object]]
            Unit: mixed element-node coefficients
            Meaning: Explicit per-element inputs required by Equations (39) to (42).
            Valid range: One record per element in the state-vector layout.
            Source: audited helper outputs or caller input.
        radiative_surfaces:
            Type: list[dict[str, object]]
            Unit: m²
            Meaning: Internal-surface area records used by Equation (39) radiative distribution.
            Valid range: Non-empty list with positive total area.
            Source: explicit geometry input.
        common_terms:
            Type: dict[str, object] | None
            Unit: W and dimensionless fractions
            Meaning: Shared Equation (39) gain and convective-fraction terms unless overridden per element.
            Valid range: Explicit finite numeric values for required gain and fraction fields.
            Source: audited helper outputs or caller input.
        row_specs:
            Type: list[MatrixAssemblyRowSpec | dict[str, object]]
            Unit: W/K, W/(m²·K), W, and W/m² depending on row
            Meaning: Full set of Matrix A / Vector B row specifications for Equations (38) to (42).
            Valid range: Exactly one row for every Equation (37) state-vector index; no duplicate row indices.
            Source: build_full_hourly_matrix_row_specs_38_to_42.
        assembly:
            Type: dict[str, object]
            Unit: Matrix A / Vector B metadata and coefficients
            Meaning: Matrix A and Vector B with every row inserted for one zone and one time interval.
            Valid range: Square matrix with complete row coverage and valid row metadata.
            Source: assemble_full_hourly_matrix_37_38_to_42.
        state_vector_temperatures_c:
            Type: list[float]
            Unit: °C
            Meaning: Trial or externally solved state-vector temperatures for residual diagnostics.
            Valid range: Length equal to Equation (37) state-vector length.
            Source: explicit caller input or future linear solver output.
        input_data:
            Type: dict[str, object]
            Unit: mixed JSON-compatible input data
            Meaning: Runner-facing block containing zone, element, and optional residual-diagnostic inputs.
            Valid range: Must contain explicit state-vector, Equation (38), and Equations (39)-(42) inputs.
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
        Unit: Matrix coefficients, right-hand-side terms, residuals, metadata, or report paths depending on function
        Meaning: Full row specifications, full Matrix A / Vector B assembly, validation status, residual diagnostics, metadata, summary, or report file paths.

    Assumptions:
        - The caller supplies all physical coefficients explicitly from audited helper modules or documented external sources.
        - This module assembles one thermal zone and one hourly time interval only.
        - State-vector node numbering follows outside-to-inside element numbering from Clause 6.5.6.1.

    Sign convention:
        - Row signs are inherited without reinterpretation from the Equation (38) and Equations (39)-(42) row mappers.
        - Heating/cooling load sign convention is inherited from Equation (38) and Equation (39): heating positive, cooling negative where supplied.
        - A positive residual means Σ(A[row, i] X[i]) is greater than B[row].

    Unit convention:
        - Zone-air row coefficients are W/K and right-hand-side terms are W.
        - Element row coefficients are W/(m²·K) and right-hand-side terms are W/m².
        - State-vector temperatures are °C.

    Applicability:
        - Applies after state-vector indexing, zone-air row mapping, and complete element-row mapping are available.
        - Suitable for assembling the complete Equation (37) linear system for one time interval before a separate solve step.

    Limitations:
        - Does not solve Matrix A × Vector X = Vector B.
        - Does not run the hourly time loop.
        - Does not make Clause 7.2 verification cases runnable.

    Raises:
        ValueError: If input data are structurally invalid, row coverage is incomplete, row indices duplicate, or residual vector dimensions are invalid.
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


def _normalize_row(row_spec: Mapping[str, Any] | MatrixAssemblyRowSpec) -> MatrixAssemblyRowSpec:
    if isinstance(row_spec, MatrixAssemblyRowSpec):
        return row_spec
    if isinstance(row_spec, Mapping):
        return MatrixAssemblyRowSpec(
            row_id=str(row_spec["row_id"]),
            row_index=int(row_spec["row_index"]),
            equation_reference=str(row_spec["equation_reference"]),
            row_kind=str(row_spec["row_kind"]),
            coefficient_by_index={int(index): float(value) for index, value in _as_mapping(row_spec["coefficient_by_index"], "coefficient_by_index").items()},
            rhs_value=float(row_spec["rhs_value"]),
            notes=str(row_spec.get("notes", "")),
        )
    raise ValueError("row_specs items must be MatrixAssemblyRowSpec or mapping")


def load_hourly_full_matrix_assembly_metadata() -> dict[str, Any]:
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in hourly full matrix assembly metadata")
    return data


load_hourly_full_matrix_assembly_metadata.__doc__ = _doc(
    "Load concise metadata for the Clause 6.5.6 full Matrix A / Vector B assembly module.",
    "Equation (37) full matrix-assembly metadata",
    "ISO52016_PROC_6_5_6_FULL_MATRIX_ASSEMBLY_METADATA",
    "Read-only JSON metadata lookup; no linear system is solved.",
    "dict[str, object]",
    "tests/test_hourly_full_matrix_assembly.py::test_load_hourly_full_matrix_assembly_metadata",
    "load_hourly_full_matrix_assembly_metadata()['equation_route']",
    "'37 with rows 38-42'",
)


def build_full_hourly_matrix_row_specs_38_to_42(
    layout: Mapping[str, Any],
    zone_air_input: Mapping[str, Any],
    element_row_inputs: Sequence[Mapping[str, Any]],
    radiative_surfaces: Sequence[Mapping[str, Any]],
    common_terms: Mapping[str, Any] | None = None,
) -> list[MatrixAssemblyRowSpec]:
    validation = validate_state_vector_layout_37(layout)
    if not validation.get("valid"):
        raise ValueError("layout must be a valid Equation (37) state-vector layout")
    zone = _as_mapping(zone_air_input, "zone_air_input")
    row_38 = build_zone_air_balance_matrix_row_spec_38(
        layout=layout,
        internal_thermal_capacity_j_k=zone["internal_thermal_capacity_j_k"],
        time_step_s=zone["time_step_s"],
        element_couplings=_as_list(zone.get("element_couplings", []), "zone_air_input.element_couplings"),
        ventilation_flows=_as_list(zone.get("ventilation_flows", []), "zone_air_input.ventilation_flows"),
        thermal_bridge_heat_transfer_coefficient_w_k=zone["thermal_bridge_heat_transfer_coefficient_w_k"],
        previous_internal_air_temperature_c=zone["previous_internal_air_temperature_c"],
        external_air_temperature_c=zone["external_air_temperature_c"],
        internal_heat_gain_w=zone["internal_heat_gain_w"],
        solar_heat_gain_w=zone["solar_heat_gain_w"],
        heating_cooling_load_w=zone["heating_cooling_load_w"],
        convective_fraction_internal_gains=zone["convective_fraction_internal_gains"],
        convective_fraction_solar_gains=zone["convective_fraction_solar_gains"],
        convective_fraction_heating_cooling_system=zone["convective_fraction_heating_cooling_system"],
        row_id=str(zone.get("row_id", "zone_air_balance_eq38")),
        row_index=zone.get("row_index"),
    )
    element_rows = build_complete_element_row_specs_39_to_42(
        layout=layout,
        element_row_inputs=element_row_inputs,
        radiative_surfaces=radiative_surfaces,
        common_terms=common_terms,
    )
    rows = [row_38, *element_rows]
    row_indices = [row.row_index for row in rows]
    if len(row_indices) != len(set(row_indices)):
        raise ValueError("full matrix row set contains duplicate row indices")
    return sorted(rows, key=lambda row: row.row_index)


build_full_hourly_matrix_row_specs_38_to_42.__doc__ = _doc(
    "Build the complete one-hour Equation (37) row specification set by combining Equation (38) with Equations (39) to (42).",
    "Equation (37) row set using Equations (38) to (42)",
    "ISO52016_PROC_6_5_6_FULL_MATRIX_ROW_SPECS",
    "rows = {Equation 38 zone-air row} ∪ {Equation 39-42 element rows}; sorted by state-vector row index.",
    "list[MatrixAssemblyRowSpec]",
    "tests/test_hourly_full_matrix_assembly.py::test_build_full_hourly_matrix_row_specs_covers_air_and_element_rows",
    "len(build_full_hourly_matrix_row_specs_38_to_42(layout, zone_air_input, element_row_inputs, radiative_surfaces, common_terms))",
    "state_vector_length",
)


def validate_full_hourly_matrix_assembly_37(assembly: Mapping[str, Any], layout: Mapping[str, Any]) -> dict[str, Any]:
    layout_validation = validate_state_vector_layout_37(layout)
    if not layout_validation.get("valid"):
        raise ValueError("layout must be a valid Equation (37) state-vector layout")
    scaffold_validation = validate_matrix_assembly_scaffold_37(assembly, require_all_rows=True)
    inserted_rows = assembly.get("inserted_rows", [])
    if not isinstance(inserted_rows, list):
        raise ValueError("assembly.inserted_rows must be a list")
    equation_refs = [str(row.get("equation_reference")) for row in inserted_rows if isinstance(row, Mapping)]
    row_kinds = [str(row.get("row_kind")) for row in inserted_rows if isinstance(row, Mapping)]
    has_zone_air_row = "38" in equation_refs and "zone_air_balance" in row_kinds
    element_equation_refs = {ref for ref in equation_refs if ref in {"39", "40", "41", "42"}}
    air_index = int(layout["internal_air_temperature_index"])
    air_row_matches_index = any(
        isinstance(row, Mapping)
        and str(row.get("equation_reference")) == "38"
        and int(row.get("row_index")) == air_index
        for row in inserted_rows
    )
    errors = list(scaffold_validation.get("errors", []))
    if not has_zone_air_row:
        errors.append("Equation (38) zone-air row is missing")
    if not air_row_matches_index:
        errors.append("Equation (38) row is not aligned with internal_air_temperature_index")
    if not ({"39", "41"} <= element_equation_refs):
        errors.append("Element row set must include at least Equation (39) internal-surface and Equation (41) external-surface rows")
    return {
        "valid": not errors,
        "state_vector_length": int(layout["state_vector_length"]),
        "matrix_size": scaffold_validation.get("matrix_size"),
        "inserted_row_count": scaffold_validation.get("inserted_row_count"),
        "missing_row_indices": scaffold_validation.get("missing_row_indices", []),
        "complete_square_system_rows_inserted": scaffold_validation.get("complete_square_system_rows_inserted", False),
        "has_equation_38_zone_air_row": has_zone_air_row,
        "equation_38_row_matches_internal_air_index": air_row_matches_index,
        "equation_references_present": sorted(set(equation_refs)),
        "row_kinds_present": sorted(set(row_kinds)),
        "ready_for_linear_solution_step": not errors,
        "complete_hourly_time_loop": False,
        "clause_7_2_verified": False,
        "errors": errors,
        "release_gate": "full_matrix_assembled_but_not_solved_no_time_loop_no_clause_7_2_verification",
    }


validate_full_hourly_matrix_assembly_37.__doc__ = _doc(
    "Validate that every Equation (37) row is present and that the full row set contains the required zone-air and element-row equation references.",
    "Equation (37) full matrix assembly validation",
    "ISO52016_PROC_6_5_6_FULL_MATRIX_VALIDATE",
    "valid = complete row coverage + Equation (38) air row aligned with air unknown + Equation (39)/(41) element rows present.",
    "dict[str, object]",
    "tests/test_hourly_full_matrix_assembly.py::test_validate_full_hourly_matrix_assembly_reports_ready_for_linear_solution_step",
    "validate_full_hourly_matrix_assembly_37(assembly, layout)['ready_for_linear_solution_step']",
    "True",
)


def assemble_full_hourly_matrix_37_38_to_42(
    layout: Mapping[str, Any],
    row_specs: Sequence[Mapping[str, Any] | MatrixAssemblyRowSpec],
) -> dict[str, Any]:
    rows = [_normalize_row(row) for row in row_specs]
    assembly = assemble_matrix_from_row_specs_37(layout, rows, require_all_rows=True)
    validation = validate_full_hourly_matrix_assembly_37(assembly, layout)
    if not validation["valid"]:
        raise ValueError(f"invalid full hourly matrix assembly: {validation['errors']}")
    assembly["full_matrix_validation"] = validation
    assembly["release_gate"] = "full_matrix_a_vector_b_assembled_no_linear_solution_no_hourly_time_loop_no_clause_7_2_verification"
    return assembly


assemble_full_hourly_matrix_37_38_to_42.__doc__ = _doc(
    "Assemble the complete Equation (37) Matrix A and Vector B from Equation (38) and Equations (39) to (42) row specifications.",
    "Equation (37) Matrix A / Vector B full row assembly",
    "ISO52016_PROC_6_5_6_FULL_MATRIX_ASSEMBLE",
    "A and B receive every row from Equations (38)-(42); require_all_rows=True enforces full row coverage.",
    "dict[str, object]",
    "tests/test_hourly_full_matrix_assembly.py::test_assemble_full_hourly_matrix_requires_all_rows_and_marks_not_solved",
    "assemble_full_hourly_matrix_37_38_to_42(layout, rows)['full_matrix_validation']['complete_square_system_rows_inserted']",
    "True",
)


def evaluate_full_hourly_matrix_residuals_37(
    row_specs: Sequence[Mapping[str, Any] | MatrixAssemblyRowSpec],
    state_vector_temperatures_c: Sequence[float],
) -> list[dict[str, Any]]:
    if isinstance(row_specs, (str, bytes)) or not isinstance(row_specs, Sequence):
        raise ValueError("row_specs must be a sequence")
    if isinstance(state_vector_temperatures_c, (str, bytes)) or not isinstance(state_vector_temperatures_c, Sequence):
        raise ValueError("state_vector_temperatures_c must be a sequence")
    rows = [_normalize_row(row) for row in row_specs]
    vector = [float(value) for value in state_vector_temperatures_c]
    if len(rows) != len(vector):
        raise ValueError("state_vector_temperatures_c length must equal the number of matrix rows for full residual evaluation")
    residuals: list[dict[str, Any]] = []
    for row in sorted(rows, key=lambda item: item.row_index):
        if row.equation_reference == "38":
            residual = evaluate_zone_air_balance_matrix_row_residual_38(row, vector)
            unit = "W"
        else:
            residual = evaluate_complete_element_row_set_residuals_39_to_42([row], vector)[0]["residual_lhs_minus_rhs"]
            unit = "W/m²"
        lhs = residual + row.rhs_value
        residuals.append({
            "row_id": row.row_id,
            "row_index": row.row_index,
            "equation_reference": row.equation_reference,
            "row_kind": row.row_kind,
            "lhs_value": lhs,
            "rhs_value": row.rhs_value,
            "residual_lhs_minus_rhs": residual,
            "residual_unit": unit,
        })
    return residuals


evaluate_full_hourly_matrix_residuals_37.__doc__ = _doc(
    "Evaluate residual diagnostics for every row in the complete Equation (37) matrix assembly.",
    "Equation (37) full matrix residual diagnostics",
    "ISO52016_PROC_6_5_6_FULL_MATRIX_RESIDUALS",
    "for each row r: residual_r = Σ(A[r,i] X[i]) - B[r].",
    "list[dict[str, object]]",
    "tests/test_hourly_full_matrix_assembly.py::test_evaluate_full_hourly_matrix_residuals_returns_one_result_per_row",
    "evaluate_full_hourly_matrix_residuals_37([row], [20.0])[0]['residual_lhs_minus_rhs']",
    "numeric residual",
)


def summarize_hourly_solver_full_matrix_assembly_6_5_6(input_data: Mapping[str, Any]) -> dict[str, Any]:
    if not isinstance(input_data, Mapping):
        raise ValueError("input_data must be an object")
    zone_id = str(input_data.get("zone_id", "ztc_1")).strip() or "ztc_1"
    element_node_specs = _as_list(input_data.get("element_node_specs"), "input_data.element_node_specs")
    layout = build_state_vector_layout_37(element_node_specs=element_node_specs, zone_id=zone_id)
    zone_air_input = _as_mapping(input_data.get("zone_air_input"), "input_data.zone_air_input")
    element_row_inputs = _as_list(input_data.get("element_row_inputs"), "input_data.element_row_inputs")
    radiative_surfaces = _as_list(input_data.get("radiative_surfaces"), "input_data.radiative_surfaces")
    common_terms = _as_mapping(input_data.get("common_terms", {}), "input_data.common_terms")
    row_specs = build_full_hourly_matrix_row_specs_38_to_42(
        layout=layout,
        zone_air_input=zone_air_input,
        element_row_inputs=element_row_inputs,
        radiative_surfaces=radiative_surfaces,
        common_terms=common_terms,
    )
    assembly = assemble_full_hourly_matrix_37_38_to_42(layout, row_specs)
    residuals = None
    if "state_vector_temperatures_c" in input_data:
        residuals = evaluate_full_hourly_matrix_residuals_37(row_specs, _as_list(input_data["state_vector_temperatures_c"], "state_vector_temperatures_c"))
    row_specs_as_dict = [_row_spec_to_dict(row) for row in row_specs]
    summary: dict[str, Any] = {
        "audit_id": "ISO52016_PROC_6_5_6_FULL_MATRIX_ASSEMBLY_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "6.5.6",
        "equation_route": "37 with rows 38-42",
        "zone_id": zone_id,
        "layout": layout,
        "row_specs": row_specs_as_dict,
        "row_count": len(row_specs_as_dict),
        "equation_reference_counts": {ref: sum(1 for row in row_specs_as_dict if row["equation_reference"] == ref) for ref in ["38", "39", "40", "41", "42"]},
        "matrix_assembly": assembly,
        "full_matrix_validation": assembly["full_matrix_validation"],
        "residuals": residuals,
        "ready_for_linear_solution_step": assembly["full_matrix_validation"]["ready_for_linear_solution_step"],
        "complete_hourly_time_loop": False,
        "clause_7_2_verified": False,
        "status": "full_matrix_a_vector_b_assembled_no_equation_37_solution_no_hourly_time_loop_no_clause_7_2_verification",
        "release_gate": "linear_solution_time_loop_and_clause_7_2_verification_still_required",
    }
    if bool(input_data.get("include_matrix_values", False)):
        summary["matrix_a"] = assembly["matrix_a"]
        summary["vector_b"] = assembly["vector_b"]
    return summary


summarize_hourly_solver_full_matrix_assembly_6_5_6.__doc__ = _doc(
    "Summarize complete one-hour Clause 6.5.6 Matrix A / Vector B assembly from Equation (38) and Equations (39) to (42).",
    "Equation (37) full matrix assembly summary",
    "ISO52016_PROC_6_5_6_FULL_MATRIX_ASSEMBLY_SUMMARY",
    "summary = layout + rows(38-42) + complete A/B assembly + release gates; no linear system is solved.",
    "dict[str, object]",
    "tests/test_hourly_full_matrix_assembly.py::test_summary_reports_full_matrix_assembled_but_not_solved",
    "summarize_hourly_solver_full_matrix_assembly_6_5_6(input_data)['ready_for_linear_solution_step']",
    "True",
)


def write_hourly_full_matrix_assembly_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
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
    validation = summary.get("full_matrix_validation", {})
    md_path.write_text(
        "# Clause 6.5.6 full Matrix A / Vector B assembly\n\n"
        f"Package version: `{PACKAGE_VERSION}`\n\n"
        f"Status: `{summary.get('status')}`\n\n"
        f"Row count: `{summary.get('row_count')}`\n\n"
        f"Equation reference counts: `{summary.get('equation_reference_counts')}`\n\n"
        f"Complete square-system rows inserted: `{validation.get('complete_square_system_rows_inserted')}`\n\n"
        f"Ready for separate linear solution step: `{summary.get('ready_for_linear_solution_step')}`\n\n"
        f"Complete hourly time loop: `{summary.get('complete_hourly_time_loop')}`\n\n"
        f"Clause 7.2 verified: `{summary.get('clause_7_2_verified')}`\n\n"
        f"Release gate: `{summary.get('release_gate')}`\n\n"
        "This report assembles Matrix A and Vector B for one time interval only. It does not solve the linear system, run the hourly time loop, or validate Clause 7.2 cases.\n",
        encoding="utf-8",
    )
    return {"json": str(json_path), "markdown": str(md_path)}


write_hourly_full_matrix_assembly_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the complete Clause 6.5.6 Matrix A / Vector B assembly summary.",
    "Equation (37) full matrix assembly report",
    "ISO52016_PROC_6_5_6_FULL_MATRIX_WRITE_REPORT",
    "report files = JSON(summary) + concise Markdown release-gate report.",
    "dict[str, str]",
    "tests/test_hourly_full_matrix_assembly.py::test_write_hourly_full_matrix_assembly_report_files",
    "write_hourly_full_matrix_assembly_report_files({'status':'x','row_count':0,'full_matrix_validation':{}}, tmp_path, 'case')['json'].endswith('.json')",
    "True",
)
