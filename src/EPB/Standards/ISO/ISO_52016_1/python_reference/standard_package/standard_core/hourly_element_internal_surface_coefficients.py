"""Element internal-surface matrix-row coefficients for ISO 52016-1 Clause 6.5.6.3 Equation (39)."""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_building_element_balance import assemble_internal_surface_node_balance_39
from .hourly_matrix_assembly_scaffold import MatrixAssemblyRowSpec, assemble_matrix_from_row_specs_37, validate_matrix_assembly_scaffold_37
from .hourly_state_vector import build_state_vector_layout_37, get_state_vector_entry_index_37, validate_state_vector_layout_37

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.49_hourly_solver_element_internal_surface_row_coefficients_clause_6_5_6_3"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6563_element_internal_surface_row_coefficients.json"


@dataclass(frozen=True)
class ElementInternalSurfaceRadiativeCoupling:
    """
    Summary:
        Input data structure for one internal-surface radiative-area coupling used by Clause 6.5.6.3 Equation (39).

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.3.3
        Table/Equation: Equation (39)
        Audit ID: ISO52016_PROC_6_5_6_3_EQ39_RADIATIVE_COUPLING

    Fields:
        element_id:
            Type: str
            Unit: identifier
            Meaning: Building-element identifier whose internal surface participates in the long-wave radiative exchange approximation.
            Required: yes
            Default: none
            Valid range: Non-empty string present in the Equation (37) state-vector layout.
        area_m2:
            Type: float
            Unit: m²
            Meaning: Area A_elk of the internal surface used to derive A_elk/A_tot for Equation (39).
            Required: yes
            Default: none
            Valid range: Greater than or equal to 0.
        internal_surface_node_number:
            Type: int | None
            Unit: one-based node number
            Meaning: Optional internal surface node number for the element; if omitted, the highest node number is used.
            Required: no
            Default: none
            Valid range: Positive integer present in the state-vector layout, or none.

    Validation:
        - element_id must resolve to a building-element node in the Equation (37) state-vector layout.
        - area_m2 must be non-negative.
        - The sum of all area_m2 values must be greater than zero before weights are derived.

    Used by:
        - standard_core.hourly_element_internal_surface_coefficients.build_radiative_surface_area_weights_39
        - standard_core.hourly_element_internal_surface_coefficients.build_element_internal_surface_matrix_row_spec_39
    """

    element_id: str
    area_m2: float
    internal_surface_node_number: int | None = None


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.3.3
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
        radiative_surfaces:
            Type: list[dict[str, object]] | list[ElementInternalSurfaceRadiativeCoupling]
            Unit: m²
            Meaning: Internal-surface areas used to form the A_elk/A_tot radiative weights in Equation (39).
            Valid range: One or more non-negative surface records whose total area is greater than zero.
            Source: Clause 6.5.6.3.3 explicit element areas.
        element_id:
            Type: str
            Unit: identifier
            Meaning: Building element eli whose internal surface-node row is assembled.
            Valid range: Non-empty string present in the state-vector layout.
            Source: caller.
        internal_surface_node_number:
            Type: int | None
            Unit: one-based node number
            Meaning: Internal surface node pli=pln for element eli; if omitted, the highest element node is used.
            Valid range: Existing positive node number, or none.
            Source: Clause 6.5.6.3.1 node layout or caller.
        previous_construction_node_number:
            Type: int | None
            Unit: one-based node number
            Meaning: Adjacent construction node pli-1 coupled to the internal surface node.
            Valid range: Existing node number immediately below the internal surface node, or none to infer pli-1.
            Source: Clause 6.5.6.3.3.
        areal_heat_capacity_j_m2k:
            Type: float
            Unit: J/(m²·K)
            Meaning: Areal heat capacity assigned to the internal surface node.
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
            Meaning: Conductance between node pli and node pli-1.
            Valid range: Greater than or equal to 0.
            Source: Clause 6.5.7 helper output or explicit input.
        internal_convective_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Internal convective heat-transfer coefficient h_ci for the element.
            Valid range: Greater than or equal to 0.
            Source: Clause 6.5.7/6.5.8 helper output or explicit input.
        internal_radiative_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Internal long-wave radiative heat-transfer coefficient h_ri for the element.
            Valid range: Greater than or equal to 0.
            Source: Clause 6.5.7/6.5.8 helper output or explicit input.
        previous_internal_surface_temperature_c:
            Type: float
            Unit: °C
            Meaning: Temperature of the internal surface node from the previous time interval.
            Valid range: Numeric temperature.
            Source: previous hourly state.
        internal_heat_gain_w:
            Type: float
            Unit: W
            Meaning: Total internal heat gain in the thermal zone.
            Valid range: Numeric; negative gains may represent sinks.
            Source: Clause 6.5.12 helper output or explicit input.
        solar_heat_gain_w:
            Type: float
            Unit: W
            Meaning: Directly transmitted solar heat gain into the thermal zone.
            Valid range: Numeric; normally non-negative.
            Source: Clause 6.5.13 helper output or explicit input.
        heating_cooling_load_w:
            Type: float
            Unit: W
            Meaning: Heating load if positive or cooling load if negative.
            Valid range: Numeric.
            Source: Clause 6.5.4/6.5.5 or explicit input.
        convective_fraction_internal_gains:
            Type: float
            Unit: dimensionless
            Meaning: Convective fraction of internal gains.
            Valid range: 0 to 1.
            Source: Table A.11/B.11, national choice, or explicit input.
        convective_fraction_solar_gains:
            Type: float
            Unit: dimensionless
            Meaning: Convective fraction of solar gains.
            Valid range: 0 to 1.
            Source: Table A.11/B.11, national choice, or explicit input.
        convective_fraction_heating_cooling_system:
            Type: float
            Unit: dimensionless
            Meaning: Convective fraction of heating/cooling system heat supply or extraction.
            Valid range: 0 to 1.
            Source: Table A.11/B.11, system standard, national choice, or explicit input.
        row_spec:
            Type: MatrixAssemblyRowSpec | dict[str, object]
            Unit: W/(m²·K) coefficients and W/m² right-hand side
            Meaning: Matrix row specification for Equation (39).
            Valid range: Coefficients keyed by Equation (37) state-vector indices.
            Source: build_element_internal_surface_matrix_row_spec_39.
        state_vector_temperatures_c:
            Type: list[float]
            Unit: °C
            Meaning: Trial or solved Equation (37) state-vector temperatures.
            Valid range: Length equal to the state-vector layout length.
            Source: explicit caller input or future solver output.
        input_data:
            Type: dict[str, object]
            Unit: mixed JSON-compatible input data
            Meaning: Runner-facing input block containing layout data and Equation (39) scalar terms.
            Valid range: Mapping with explicit required fields; no Annex B defaults are applied silently.
            Source: examples/minimal_case_example.json or caller.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory for generated report files.
            Valid range: Writable path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Prefix used for generated JSON and Markdown report files.
            Valid range: Non-empty string.
            Source: caller.

    Returns:
        Type: {returns}
        Unit: W/(m²·K), W/m², °C, or metadata paths
        Meaning: Equation (39) weights, matrix row specification, residual, summary, metadata, or report paths.

    Assumptions:
        - Internal surface nodes are represented by the highest node number of each element unless explicitly supplied.
        - Radiative weights are derived from explicit internal-surface areas and are not taken from hidden defaults.
        - Equation (39) is inserted as a per-unit-area matrix row; the full Equation (37) matrix may therefore contain rows with different physical row units.

    Sign convention:
        - Couplings to previous construction node, internal air temperature, and other internal surfaces are negative left-hand-side coefficients.
        - The internal-surface own-node coefficient is positive after duplicate radiative self-couplings are combined.
        - Heating/cooling load is positive for heating and negative for cooling.

    Unit convention:
        - Capacity divided by seconds gives W/(m²·K).
        - Non-convective zone gains in W are divided by total internal-surface area in m² to give W/m².
        - State-vector temperatures are °C.

    Applicability:
        - Applies to one building element internal surface node for one thermal zone and one hourly time interval.
        - Suitable for inserting Equation (39) into the Equation (37) matrix scaffold.

    Limitations:
        - Does not assemble Equations (40) to (42).
        - Does not solve the full hourly matrix.
        - Does not make Clause 7.2 verification cases runnable.

    Raises:
        ValueError: If input data, state-vector entries, areas, fractions, row index, or coefficient mapping are invalid.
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


def _normalize_radiative_surfaces(items: Sequence[Mapping[str, Any] | ElementInternalSurfaceRadiativeCoupling]) -> list[ElementInternalSurfaceRadiativeCoupling]:
    if isinstance(items, (str, bytes)) or not isinstance(items, Sequence):
        raise ValueError("radiative_surfaces must be a sequence")
    normalized: list[ElementInternalSurfaceRadiativeCoupling] = []
    for index, item in enumerate(items):
        if isinstance(item, ElementInternalSurfaceRadiativeCoupling):
            row = item
        elif isinstance(item, Mapping):
            raw_node = item.get("internal_surface_node_number")
            row = ElementInternalSurfaceRadiativeCoupling(
                element_id=str(item.get("element_id", "")).strip(),
                area_m2=_as_non_negative_float(item.get("area_m2"), f"radiative_surfaces[{index}].area_m2"),
                internal_surface_node_number=None if raw_node is None else int(raw_node),
            )
        else:
            raise ValueError("each radiative surface must be a mapping or ElementInternalSurfaceRadiativeCoupling")
        if not row.element_id:
            raise ValueError("radiative surface element_id must be a non-empty string")
        if row.internal_surface_node_number is not None and row.internal_surface_node_number <= 0:
            raise ValueError("internal_surface_node_number must be a positive integer when supplied")
        normalized.append(row)
    if not normalized:
        raise ValueError("radiative_surfaces must contain at least one surface")
    total_area = sum(item.area_m2 for item in normalized)
    if total_area <= 0.0:
        raise ValueError("sum of radiative surface areas must be greater than zero")
    return normalized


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


def load_hourly_element_internal_surface_coefficients_metadata() -> dict[str, Any]:
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in hourly element internal-surface coefficient metadata")
    return data


load_hourly_element_internal_surface_coefficients_metadata.__doc__ = _doc(
    "Load Clause 6.5.6.3 Equation (39) internal-surface row coefficient metadata.",
    "Equation (39) coefficient metadata",
    "ISO52016_PROC_6_5_6_3_EQ39_COEFF_METADATA",
    "Read-only metadata lookup; no thermal balance is evaluated.",
    "dict[str, object]",
    "tests/test_hourly_element_internal_surface_coefficients.py::test_load_hourly_element_internal_surface_coefficients_metadata",
    "load_hourly_element_internal_surface_coefficients_metadata()['equation']",
    "'39'",
)


def get_element_internal_surface_state_vector_index_39(layout: Mapping[str, Any], element_id: str, internal_surface_node_number: int | None = None) -> dict[str, Any]:
    validation = validate_state_vector_layout_37(layout)
    if not validation.get("valid"):
        raise ValueError("layout must be a valid Equation (37) state-vector layout")
    target_element = str(element_id).strip()
    if not target_element:
        raise ValueError("element_id must be a non-empty string")
    if internal_surface_node_number is not None:
        node_number = int(internal_surface_node_number)
        if node_number <= 0:
            raise ValueError("internal_surface_node_number must be a positive integer")
        index = get_state_vector_entry_index_37(layout, {"variable_kind": "element_node", "element_id": target_element, "node_number": node_number})
        return {
            "element_id": target_element,
            "index": index,
            "node_number": node_number,
            "selection_rule": "explicit internal surface node number supplied for Equation (39)",
        }
    selected: dict[str, Any] | None = None
    for entry in layout.get("entries", []):
        if not isinstance(entry, Mapping) or entry.get("variable_kind") != "element_node":
            continue
        if str(entry.get("element_id", "")) != target_element:
            continue
        node_number = int(entry.get("node_number"))
        if selected is None or node_number > int(selected["node_number"]):
            selected = {"element_id": target_element, "index": int(entry["index"]), "node_number": node_number}
    if selected is None:
        raise ValueError(f"element id missing from state-vector layout: {target_element!r}")
    selected["selection_rule"] = "highest element-node number treated as internal surface node for Equation (39)"
    return selected


get_element_internal_surface_state_vector_index_39.__doc__ = _doc(
    "Return the Equation (37) state-vector column index for an Equation (39) element internal-surface node.",
    "Equation (39) internal surface-temperature column",
    "ISO52016_PROC_6_5_6_3_EQ39_INTERNAL_SURFACE_INDEX_LOOKUP",
    "column_index(element) = index of the explicit internal surface node, or the highest node number for that element.",
    "dict[str, object]",
    "tests/test_hourly_element_internal_surface_coefficients.py::test_internal_surface_index_uses_highest_node_number",
    "layout = build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 2}]); get_element_internal_surface_state_vector_index_39(layout, 'wall')['node_number']",
    "2",
)


def build_radiative_surface_area_weights_39(
    layout: Mapping[str, Any],
    radiative_surfaces: Sequence[Mapping[str, Any] | ElementInternalSurfaceRadiativeCoupling],
) -> list[dict[str, Any]]:
    validation = validate_state_vector_layout_37(layout)
    if not validation.get("valid"):
        raise ValueError("layout must be a valid Equation (37) state-vector layout")
    surfaces = _normalize_radiative_surfaces(radiative_surfaces)
    total_area = sum(item.area_m2 for item in surfaces)
    rows: list[dict[str, Any]] = []
    for item in surfaces:
        surface = get_element_internal_surface_state_vector_index_39(layout, item.element_id, item.internal_surface_node_number)
        rows.append(
            {
                "element_id": item.element_id,
                "area_m2": item.area_m2,
                "area_weight": item.area_m2 / total_area,
                "internal_surface_node_number": surface["node_number"],
                "state_vector_index": surface["index"],
                "total_internal_surface_area_m2": total_area,
            }
        )
    return rows


build_radiative_surface_area_weights_39.__doc__ = _doc(
    "Build explicit A_elk/A_tot radiative weights and state-vector indices for Equation (39).",
    "Equation (39) radiative area weights",
    "ISO52016_PROC_6_5_6_3_EQ39_RADIATIVE_WEIGHT_BUILDER",
    "w_elk = A_elk / A_tot, with A_tot = ΣA_elk from explicit surface records.",
    "list[dict[str, object]]",
    "tests/test_hourly_element_internal_surface_coefficients.py::test_radiative_surface_area_weights_are_explicit",
    "layout = build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 2}]); build_radiative_surface_area_weights_39(layout, [{'element_id': 'wall', 'area_m2': 5}])[0]['area_weight']",
    "1.0",
)


def build_element_internal_surface_matrix_row_spec_39(
    layout: Mapping[str, Any],
    element_id: str,
    radiative_surfaces: Sequence[Mapping[str, Any] | ElementInternalSurfaceRadiativeCoupling],
    areal_heat_capacity_j_m2k: float,
    time_step_s: float,
    conductance_to_previous_node_w_m2k: float,
    internal_convective_heat_transfer_coefficient_w_m2k: float,
    internal_radiative_heat_transfer_coefficient_w_m2k: float,
    previous_internal_surface_temperature_c: float,
    internal_heat_gain_w: float,
    solar_heat_gain_w: float,
    heating_cooling_load_w: float,
    convective_fraction_internal_gains: float,
    convective_fraction_solar_gains: float,
    convective_fraction_heating_cooling_system: float,
    internal_surface_node_number: int | None = None,
    previous_construction_node_number: int | None = None,
    row_id: str | None = None,
    row_index: int | None = None,
) -> MatrixAssemblyRowSpec:
    validation = validate_state_vector_layout_37(layout)
    if not validation.get("valid"):
        raise ValueError("layout must be a valid Equation (37) state-vector layout")
    surface = get_element_internal_surface_state_vector_index_39(layout, element_id, internal_surface_node_number)
    own_index = int(surface["index"])
    own_node_number = int(surface["node_number"])
    previous_node_number = own_node_number - 1 if previous_construction_node_number is None else int(previous_construction_node_number)
    if previous_node_number <= 0 or previous_node_number >= own_node_number:
        raise ValueError("previous_construction_node_number must be an existing node lower than the internal surface node")
    previous_index = get_state_vector_entry_index_37(
        layout,
        {"variable_kind": "element_node", "element_id": str(element_id).strip(), "node_number": previous_node_number},
    )
    selected_row_index = own_index if row_index is None else int(row_index)
    if selected_row_index != own_index:
        raise ValueError("Equation (39) row_index must equal the internal surface-node state-vector index")
    weight_rows = build_radiative_surface_area_weights_39(layout, radiative_surfaces)
    total_area = _as_positive_float(weight_rows[0]["total_internal_surface_area_m2"], "total_internal_surface_area_m2")
    local_row = assemble_internal_surface_node_balance_39(
        areal_heat_capacity_j_m2k=areal_heat_capacity_j_m2k,
        time_step_s=time_step_s,
        conductance_to_previous_node_w_m2k=conductance_to_previous_node_w_m2k,
        internal_convective_heat_transfer_coefficient_w_m2k=internal_convective_heat_transfer_coefficient_w_m2k,
        internal_radiative_heat_transfer_coefficient_w_m2k=internal_radiative_heat_transfer_coefficient_w_m2k,
        radiative_area_weights=[float(item["area_weight"]) for item in weight_rows],
        previous_node_temperature_c=previous_internal_surface_temperature_c,
        internal_heat_gain_w=internal_heat_gain_w,
        solar_heat_gain_w=solar_heat_gain_w,
        heating_cooling_load_w=heating_cooling_load_w,
        total_internal_surface_area_m2=total_area,
        convective_fraction_internal_gains=convective_fraction_internal_gains,
        convective_fraction_solar_gains=convective_fraction_solar_gains,
        convective_fraction_heating_cooling_system=convective_fraction_heating_cooling_system,
    )
    coefficient_by_index: dict[int, float] = {}

    def add_coefficient(index: int, value: float) -> None:
        coefficient_by_index[index] = coefficient_by_index.get(index, 0.0) + float(value)

    add_coefficient(previous_index, float(local_row["previous_construction_node_coefficient_w_m2k"]))
    add_coefficient(own_index, float(local_row["own_node_coefficient_w_m2k"]))
    air_index = get_state_vector_entry_index_37(layout, {"variable_kind": "internal_air_temperature"})
    add_coefficient(air_index, float(local_row["air_temperature_coefficient_w_m2k"]))
    for weight_row, coefficient in zip(weight_rows, local_row["radiative_surface_temperature_coefficients_w_m2k"], strict=True):
        add_coefficient(int(weight_row["state_vector_index"]), float(coefficient))
    return MatrixAssemblyRowSpec(
        row_id=str(row_id or f"element_internal_surface_{str(element_id).strip()}_eq39").strip(),
        row_index=selected_row_index,
        equation_reference="39",
        row_kind="element_internal_surface",
        coefficient_by_index=coefficient_by_index,
        rhs_value=float(local_row["rhs_total_w_m2"]),
        notes=(
            "Equation (39) internal-surface row coefficients derived per unit area from explicit inputs and mapped to the "
            "Equation (37) state-vector layout; duplicate self-radiative coefficients are combined in the global row."
        ),
    )


build_element_internal_surface_matrix_row_spec_39.__doc__ = _doc(
    "Build a MatrixAssemblyRowSpec for one Clause 6.5.6.3 Equation (39) element internal-surface row.",
    "Equation (39) internal-surface matrix row",
    "ISO52016_PROC_6_5_6_3_EQ39_BUILD_INTERNAL_SURFACE_ROW_SPEC",
    "A[row, pli-1] = -h_prev; A[row, pli] = kappa/dt + h_ci + h_riΣw + h_prev plus duplicate radiative self term; A[row, air] = -h_ci; A[row, surface_elk] += -h_ri w_elk; B[row] = kappa/dt theta_pli,t-1 + nonconvective gains/A_tot.",
    "MatrixAssemblyRowSpec",
    "tests/test_hourly_element_internal_surface_coefficients.py::test_build_element_internal_surface_matrix_row_spec_combines_self_radiation",
    "layout = build_state_vector_layout_37([{'element_id': 'wall', 'node_count': 2}]); build_element_internal_surface_matrix_row_spec_39(layout, 'wall', [{'element_id': 'wall', 'area_m2': 1}], 0, 3600, 0, 0, 0, 20, 0, 0, 0, 0, 0, 0).equation_reference",
    "'39'",
)


def evaluate_element_internal_surface_matrix_row_residual_39(row_spec: Mapping[str, Any] | MatrixAssemblyRowSpec, state_vector_temperatures_c: Sequence[float]) -> float:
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


evaluate_element_internal_surface_matrix_row_residual_39.__doc__ = _doc(
    "Evaluate the residual of a state-vector-indexed Equation (39) internal-surface matrix row.",
    "Equation (39) matrix-row residual",
    "ISO52016_PROC_6_5_6_3_EQ39_ROW_RESIDUAL",
    "residual = Σ(A[row, i] X[i]) - B[row].",
    "float",
    "tests/test_hourly_element_internal_surface_coefficients.py::test_evaluate_element_internal_surface_matrix_row_residual_uses_state_vector_order",
    "evaluate_element_internal_surface_matrix_row_residual_39({'coefficient_by_index': {'0': 2.0}, 'rhs_value': 4.0}, [3.0])",
    "2.0",
)


def summarize_hourly_solver_element_internal_surface_row_coefficients_6_5_6_3(input_data: Mapping[str, Any]) -> dict[str, Any]:
    if not isinstance(input_data, Mapping):
        raise ValueError("input_data must be an object")
    zone_id = str(input_data.get("zone_id", "ztc_1")).strip() or "ztc_1"
    element_node_specs = input_data.get("element_node_specs")
    if not isinstance(element_node_specs, list):
        raise ValueError("input_data.element_node_specs must be a list")
    layout = build_state_vector_layout_37(element_node_specs=element_node_specs, zone_id=zone_id)
    radiative_surfaces = input_data.get("radiative_surfaces")
    if not isinstance(radiative_surfaces, list):
        raise ValueError("input_data.radiative_surfaces must be a list")
    row_spec = build_element_internal_surface_matrix_row_spec_39(
        layout=layout,
        element_id=str(input_data["element_id"]),
        radiative_surfaces=radiative_surfaces,
        areal_heat_capacity_j_m2k=input_data["areal_heat_capacity_j_m2k"],
        time_step_s=input_data["time_step_s"],
        conductance_to_previous_node_w_m2k=input_data["conductance_to_previous_node_w_m2k"],
        internal_convective_heat_transfer_coefficient_w_m2k=input_data["internal_convective_heat_transfer_coefficient_w_m2k"],
        internal_radiative_heat_transfer_coefficient_w_m2k=input_data["internal_radiative_heat_transfer_coefficient_w_m2k"],
        previous_internal_surface_temperature_c=input_data["previous_internal_surface_temperature_c"],
        internal_heat_gain_w=input_data["internal_heat_gain_w"],
        solar_heat_gain_w=input_data["solar_heat_gain_w"],
        heating_cooling_load_w=input_data["heating_cooling_load_w"],
        convective_fraction_internal_gains=input_data["convective_fraction_internal_gains"],
        convective_fraction_solar_gains=input_data["convective_fraction_solar_gains"],
        convective_fraction_heating_cooling_system=input_data["convective_fraction_heating_cooling_system"],
        internal_surface_node_number=input_data.get("internal_surface_node_number"),
        previous_construction_node_number=input_data.get("previous_construction_node_number"),
        row_id=input_data.get("row_id"),
        row_index=input_data.get("row_index"),
    )
    assembly = assemble_matrix_from_row_specs_37(layout, [row_spec], require_all_rows=False)
    validation = validate_matrix_assembly_scaffold_37(assembly, require_all_rows=False)
    state_vector_temperatures = input_data.get("state_vector_temperatures_c")
    residual = None
    if state_vector_temperatures is not None:
        residual = evaluate_element_internal_surface_matrix_row_residual_39(row_spec, state_vector_temperatures)
    weight_rows = build_radiative_surface_area_weights_39(layout, radiative_surfaces)
    summary: dict[str, Any] = {
        "audit_id": "ISO52016_PROC_6_5_6_3_EQ39_MATRIX_ASSEMBLY_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "6.5.6.3.3",
        "equation": "39",
        "zone_id": zone_id,
        "element_id": str(input_data["element_id"]),
        "state_vector_length": layout["state_vector_length"],
        "internal_air_temperature_index": layout["internal_air_temperature_index"],
        "internal_surface_index": row_spec.row_index,
        "radiative_surface_weights": weight_rows,
        "matrix_row_spec": _row_spec_to_dict(row_spec),
        "inserted_row_count": assembly["inserted_row_count"],
        "missing_row_indices": assembly["missing_row_indices"],
        "validation": validation,
        "residual_w_m2": residual,
        "release_gate": "equation_39_internal_surface_row_coefficients_only_no_equations_40_42_no_hourly_solution_no_clause_7_2_verification",
    }
    if bool(input_data.get("include_matrix_values", False)):
        summary["matrix_a"] = assembly["matrix_a"]
        summary["vector_b"] = assembly["vector_b"]
    return summary


summarize_hourly_solver_element_internal_surface_row_coefficients_6_5_6_3.__doc__ = _doc(
    "Summarize the state-vector-indexed Equation (39) internal-surface row coefficients for one building element.",
    "Equation (39) internal-surface row coefficient summary",
    "ISO52016_PROC_6_5_6_3_EQ39_MATRIX_ASSEMBLY_SUMMARY",
    "summary = state-vector layout + radiative area weights + Equation (39) row spec + partial Matrix A/Vector B scaffold status.",
    "dict[str, object]",
    "tests/test_hourly_element_internal_surface_coefficients.py::test_summary_builds_partial_matrix_with_equation_39_row",
    "summarize_hourly_solver_element_internal_surface_row_coefficients_6_5_6_3({'element_node_specs': [{'element_id': 'wall', 'node_count': 2}], 'element_id': 'wall', 'radiative_surfaces': [{'element_id': 'wall', 'area_m2': 1}], 'areal_heat_capacity_j_m2k': 0, 'time_step_s': 3600, 'conductance_to_previous_node_w_m2k': 0, 'internal_convective_heat_transfer_coefficient_w_m2k': 0, 'internal_radiative_heat_transfer_coefficient_w_m2k': 0, 'previous_internal_surface_temperature_c': 20, 'internal_heat_gain_w': 0, 'solar_heat_gain_w': 0, 'heating_cooling_load_w': 0, 'convective_fraction_internal_gains': 0, 'convective_fraction_solar_gains': 0, 'convective_fraction_heating_cooling_system': 0})['equation']",
    "'39'",
)


def write_hourly_element_internal_surface_coefficients_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    output = Path(output_dir)
    output.mkdir(parents=True, exist_ok=True)
    json_path = output / f"{file_stem}.json"
    md_path = output / f"{file_stem}.md"
    json_path.write_text(json.dumps(dict(summary), indent=2, ensure_ascii=False), encoding="utf-8")
    row_spec = summary.get("matrix_row_spec", {}) if isinstance(summary, Mapping) else {}
    lines = [
        "# ISO 52016-1 Clause 6.5.6.3 Equation (39) element internal-surface row coefficients",
        "",
        f"Package version: {summary.get('package_version')}",
        f"Zone: {summary.get('zone_id')}",
        f"Element: {summary.get('element_id')}",
        f"State-vector length: {summary.get('state_vector_length')}",
        f"Internal surface row index: {summary.get('internal_surface_index')}",
        f"Coefficient count: {len(row_spec.get('coefficient_by_index', {})) if isinstance(row_spec, Mapping) else 0}",
        f"Residual W/m²: {summary.get('residual_w_m2')}",
        f"Release gate: {summary.get('release_gate')}",
        "",
        "This report inserts only one Equation (39) building-element internal-surface row. It does not assemble Equations (40)-(42), solve the hourly matrix, or validate Clause 7.2 cases.",
    ]
    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return {"json_report_path": str(json_path), "markdown_report_path": str(md_path)}


write_hourly_element_internal_surface_coefficients_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the Equation (39) element internal-surface row coefficient summary.",
    "Equation (39) internal-surface coefficient report writer",
    "ISO52016_PROC_6_5_6_3_EQ39_WRITE_COEFF_REPORT",
    "report files = serialize(summary) as JSON plus concise Markdown coefficient status.",
    "dict[str, str]",
    "tests/test_hourly_element_internal_surface_coefficients.py::test_write_hourly_element_internal_surface_coefficients_report_files",
    "write_hourly_element_internal_surface_coefficients_report_files({'package_version': PACKAGE_VERSION}, '/tmp', 'eq39').keys()",
    "dict_keys(['json_report_path', 'markdown_report_path'])",
)
