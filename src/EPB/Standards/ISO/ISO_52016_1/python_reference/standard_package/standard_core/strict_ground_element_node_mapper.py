"""Strict ISO 52016-1 ground-node mapper and ground contract extension for v0.93."""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any

from .hourly_node_properties import (
    ground_node_conductances_48,
    ground_node_heat_capacities_50_j_m2k,
    virtual_ground_combined_surface_conductance_49_w_m2k,
)
from .preprocessor_contracts import GroundBoundaryContract

DATA_FILE_NAME = "strict_ground_element_node_mapper_v093.json"
STRICT_GROUND_MODEL = "strict_iso52016_ground_nodes"
REJECTED_SIMPLIFIED_FIELDS = {
    "heat_transfer_coefficient_w_k",
    "equivalent_boundary_temperature_c",
    "equivalent_boundary_temperature_c_series",
}
REQUIRED_STRICT_FIELDS = {
    "element_id",
    "ground_model",
    "effective_thermal_resistance_m2k_w",
    "ground_layer_thermal_resistance_m2k_w",
    "virtual_ground_layer_thermal_resistance_m2k_w",
    "areal_heat_capacity_j_m2k",
    "ground_areal_heat_capacity_j_m2k",
    "mass_distribution_class",
    "virtual_ground_temperature_c",
}


@dataclass(frozen=True)
class GroundElementStrictNodeInput:
    """
    Summary:
        Public API object for one strict ISO 52016-1 ground-node element supplied by an ISO 13370 preprocessor.

    Standard reference:
        ISO 52016-1:2017 Clause 6.5.7.3 Equations (48), (49), and (50a)-(50f), with ground inputs preprocessed outside this package.

    Fields:
        element_id: Stable ground-element identifier used by the zone model and matrix facade.
        effective_thermal_resistance_m2k_w: Effective thermal resistance of the ground floor element used by Eq. 48.
        ground_layer_thermal_resistance_m2k_w: Thermal resistance of the fixed ground layer used by Eq. 48.
        virtual_ground_layer_thermal_resistance_m2k_w: Virtual ground-layer thermal resistance used by Eq. 49.
        areal_heat_capacity_j_m2k: Areal heat capacity of the ground-floor construction assigned by Eq. 50.
        ground_areal_heat_capacity_j_m2k: Areal heat capacity of the fixed ground layer assigned to node pl2 by Eq. 50.
        mass_distribution_class: ISO 52016-1 mass distribution class I, E, IE, D, or M.
        virtual_ground_temperature_c: Virtual ground boundary temperature from the ISO 13370 preprocessor.

    Validation:
        Resistances must be positive, capacities must be non-negative, the mass class must be explicit, and simplified equivalent-boundary fields are not allowed in strict mode.

    Used by:
        ground_element_node_mapper.py, GroundBoundaryContract strict-mode elements, hourly_node_properties.py, and the future hourly matrix facade.
    """

    element_id: str
    effective_thermal_resistance_m2k_w: float
    ground_layer_thermal_resistance_m2k_w: float
    virtual_ground_layer_thermal_resistance_m2k_w: float
    areal_heat_capacity_j_m2k: float
    ground_areal_heat_capacity_j_m2k: float
    mass_distribution_class: str
    virtual_ground_temperature_c: float


def _package_root() -> Path:
    return Path(__file__).resolve().parents[1]


def _as_mapping(value: Any, name: str) -> dict[str, Any]:
    if isinstance(value, dict):
        return value
    raise TypeError(f"{name} must be a mapping")


def _positive(value: Any, name: str) -> float:
    try:
        number = float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc
    if number <= 0.0:
        raise ValueError(f"{name} must be greater than zero")
    return number


def _non_negative(value: Any, name: str) -> float:
    try:
        number = float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _strict_input_from_mapping(record: dict[str, Any]) -> GroundElementStrictNodeInput:
    missing = sorted(REQUIRED_STRICT_FIELDS - set(record))
    if missing:
        raise ValueError(f"strict ground element missing required fields: {missing}")
    rejected = sorted(REJECTED_SIMPLIFIED_FIELDS & set(record))
    if rejected:
        raise ValueError(f"strict ground element must not use simplified equivalent-boundary fields: {rejected}")
    if str(record.get("ground_model")) != STRICT_GROUND_MODEL:
        raise ValueError(f"ground_model must be {STRICT_GROUND_MODEL!r}")
    element_id = str(record["element_id"]).strip()
    if not element_id:
        raise ValueError("element_id must be non-empty")
    return GroundElementStrictNodeInput(
        element_id=element_id,
        effective_thermal_resistance_m2k_w=_positive(record["effective_thermal_resistance_m2k_w"], "effective_thermal_resistance_m2k_w"),
        ground_layer_thermal_resistance_m2k_w=_positive(record["ground_layer_thermal_resistance_m2k_w"], "ground_layer_thermal_resistance_m2k_w"),
        virtual_ground_layer_thermal_resistance_m2k_w=_positive(record["virtual_ground_layer_thermal_resistance_m2k_w"], "virtual_ground_layer_thermal_resistance_m2k_w"),
        areal_heat_capacity_j_m2k=_non_negative(record["areal_heat_capacity_j_m2k"], "areal_heat_capacity_j_m2k"),
        ground_areal_heat_capacity_j_m2k=_non_negative(record["ground_areal_heat_capacity_j_m2k"], "ground_areal_heat_capacity_j_m2k"),
        mass_distribution_class=str(record["mass_distribution_class"]).strip().upper(),
        virtual_ground_temperature_c=float(record["virtual_ground_temperature_c"]),
    )


def load_strict_ground_element_node_mapper_v0_93(data_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Load the v0.93 strict ground-element node mapper and contract-extension metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.3, 6.5.8.2, and package-level preprocessor contract route
        Annex: None
        Equation/Table: Equations (48), (49), and (50a)-(50f)
        Audit ID: ISO52016_PROC_V093_STRICT_GROUND_NODE_MAPPER_DATA
        Normative status: software binding of implemented normative helper equations

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional directory containing the v0.93 metadata file.
            Valid range: Existing package data directory or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata with explicit nested field units
        Meaning: Strict ground contract fields, mapper status, claim gates, omission audit, and integration targets.

    Assumptions:
        - ISO 13370 or an equivalent validated preprocessor supplies the ground resistances, capacities, and virtual ground temperature.
        - ISO 52016-1 applies only the strict node mapping and does not calculate ISO 13370 internally.

    Sign convention:
        - Conductances and capacities are positive coefficients; heat-flow sign is handled by matrix assembly.

    Unit convention:
        - Resistances use m²·K/W, conductances use W/(m²·K), capacities use J/(m²·K), and temperature uses °C.

    Applicability:
        - Use before connecting ground elements from GroundBoundaryContract to the hourly extended matrix facade.

    Limitations:
        - Does not execute the whole hourly solver.
        - Does not calculate ISO 13370 values.
        - Does not validate BEST640 or BEST900.

    Raises:
        FileNotFoundError: If the v0.93 metadata file is missing.
        json.JSONDecodeError: If the metadata file is malformed.

    Examples:
        >>> data = load_strict_ground_element_node_mapper_v0_93()
        >>> data['claim_gates']['equivalent_boundary_ground_route_allowed']
        False

    Tests:
        Unit tests:
            - tests/test_strict_ground_element_node_mapper.py::test_v093_dataset_loads
        Validation cases:
            - strict_ground_element_node_mapper_v0_93

    Implementation notes:
        - This function loads release metadata only; it does not compute node properties.
    """
    path = (Path(data_dir) if data_dir is not None else _package_root() / "data") / DATA_FILE_NAME
    return json.loads(path.read_text(encoding="utf-8"))


def validate_strict_ground_element_contract_v0_93(record: dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Validate that one ground-element record uses only the strict ISO 52016-1 ground-node contract fields.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.3 and 6.5.8.2
        Annex: None
        Equation/Table: Input gate for Equations (48), (49), and (50a)-(50f)
        Audit ID: ISO52016_PROC_V093_STRICT_GROUND_CONTRACT_VALIDATION
        Normative status: software input validation for normative equation binding

    Parameters:
        record:
            Type: dict[str, Any]
            Unit: mixed explicit field units
            Meaning: One ground element from GroundBoundaryContract.ground_elements.
            Valid range: Must contain strict ground fields and no equivalent-boundary fallback fields.
            Source: ISO 13370 preprocessor adapter

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless status with copied scalar values
        Meaning: Validation result proving that the record can be mapped through Eq. 48/49/50.

    Assumptions:
        - The caller intends to use only the strict ISO 52016-1 ground-node formulation.
        - Simplified equivalent-boundary ground inputs are forbidden by project policy.

    Sign convention:
        - No heat-flow sign is produced; this is an input gate.

    Unit convention:
        - Required field names include their units.

    Applicability:
        - Use on every ground element before matrix-facade mapping.

    Limitations:
        - Does not check geometry area or zone connectivity.
        - Does not validate physical correctness of ISO 13370 preprocessing.

    Raises:
        ValueError: If required strict fields are missing, non-positive, or if simplified fields are present.
        TypeError: If record is not a mapping.

    Examples:
        >>> validate_strict_ground_element_contract_v0_93(example_strict_ground_element_v0_93())['passed']
        True

    Tests:
        Unit tests:
            - tests/test_strict_ground_element_node_mapper.py::test_strict_ground_contract_validation_accepts_required_fields
        Validation cases:
            - strict_ground_contract_validation_v0_93

    Implementation notes:
        - The mapper intentionally rejects heat_transfer_coefficient_w_k and equivalent_boundary_temperature_c.
    """
    strict = _strict_input_from_mapping(_as_mapping(record, "record"))
    return {
        "passed": True,
        "ground_model": STRICT_GROUND_MODEL,
        "element_id": strict.element_id,
        "required_fields_present": sorted(REQUIRED_STRICT_FIELDS),
        "simplified_equivalent_boundary_fields_absent": True,
        "eq_48_ready": True,
        "eq_49_ready": True,
        "eq_50_ready": True,
    }


def build_strict_ground_node_properties_from_contract_v0_93(record: dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Build strict ISO 52016-1 ground-node conductances, heat capacities, and virtual-ground boundary mapping.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.3 and 6.5.8.2
        Annex: None
        Equation/Table: Equations (48), (49), and (50a)-(50f)
        Audit ID: ISO52016_PROC_V093_STRICT_GROUND_NODE_PROPERTIES
        Normative status: strict binding of implemented normative helper equations

    Parameters:
        record:
            Type: dict[str, Any]
            Unit: mixed explicit field units
            Meaning: Strict ground-element record supplied through GroundBoundaryContract.
            Valid range: Positive resistances, non-negative capacities, valid mass distribution class, and explicit virtual ground temperature.
            Source: ISO 13370 preprocessor adapter

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit field units
        Meaning: Eq. 48 conductances, Eq. 49 virtual-ground conductance, Eq. 50 heat capacities, and facade-ready boundary mapping.

    Assumptions:
        - The virtual ground layer is represented by a combined external conductance, not by real outdoor convection/radiation.
        - The future matrix facade will consume the returned node chain without replacing it by an equivalent-temperature dummy route.

    Sign convention:
        - Returned coefficients are positive; heat-flow sign is determined by the assembled balance equations.

    Unit convention:
        - Conductances are W/(m²·K), capacities are J/(m²·K), and temperature is °C.

    Applicability:
        - Applies to strict ground floor elements in the ISO 52016-1 hourly method.

    Limitations:
        - Does not calculate virtual ground temperature or resistances.
        - Does not add area multiplication or global state-vector indices.

    Raises:
        ValueError: If strict validation fails or the mass distribution class is invalid.
        TypeError: If record is not a mapping.

    Examples:
        >>> props = build_strict_ground_node_properties_from_contract_v0_93(example_strict_ground_element_v0_93())
        >>> round(props['conductances_eq48_w_m2k']['h_pl2_w_m2k'], 6)
        1.0

    Tests:
        Unit tests:
            - tests/test_strict_ground_element_node_mapper.py::test_mapper_uses_eq_48_49_50_helpers
        Validation cases:
            - strict_ground_node_properties_v0_93

    Implementation notes:
        - A compatibility split sets hce_w_m2k to the Eq. 49 combined conductance and hre_w_m2k to zero only as a matrix-carrier representation.
    """
    strict = _strict_input_from_mapping(_as_mapping(record, "record"))
    conductances = ground_node_conductances_48(
        strict.effective_thermal_resistance_m2k_w,
        strict.ground_layer_thermal_resistance_m2k_w,
    )
    combined_external = virtual_ground_combined_surface_conductance_49_w_m2k(
        strict.virtual_ground_layer_thermal_resistance_m2k_w,
    )
    capacities = ground_node_heat_capacities_50_j_m2k(
        strict.areal_heat_capacity_j_m2k,
        strict.ground_areal_heat_capacity_j_m2k,
        strict.mass_distribution_class,
    )
    return {
        "element_id": strict.element_id,
        "ground_model": STRICT_GROUND_MODEL,
        "node_count": 5,
        "conductances_eq48_w_m2k": conductances,
        "virtual_ground_boundary_eq49": {
            "combined_external_conductance_w_m2k": combined_external,
            "virtual_ground_temperature_c": strict.virtual_ground_temperature_c,
            "virtual_ground_layer_thermal_resistance_m2k_w": strict.virtual_ground_layer_thermal_resistance_m2k_w,
        },
        "heat_capacities_eq50_j_m2k": capacities,
        "matrix_facade_boundary_mapping": {
            "external_environment_model": "virtual_ground_layer_not_outdoor_air",
            "hce_w_m2k_carrier": combined_external,
            "hre_w_m2k_carrier": 0.0,
            "external_temperature_c": strict.virtual_ground_temperature_c,
            "solar_absorptance": 0.0,
            "sky_view_factor": 0.0,
            "carrier_note": "hce/hre split is a compatibility carrier only; Eq. 49 combined conductance represents the virtual ground layer.",
        },
        "source_input": strict.__dict__,
        "audit_equations_used": ["ISO52016_EQ_48", "ISO52016_EQ_49", "ISO52016_EQ_50A_TO_50F"],
    }


def map_ground_boundary_contract_to_strict_node_properties_v0_93(contract: GroundBoundaryContract | dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Map all ground elements in a GroundBoundaryContract to strict ISO 52016-1 ground-node properties.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.3, 6.5.8.2, and 6.5.6 matrix-facade preparation
        Annex: None
        Equation/Table: Equations (48), (49), and (50a)-(50f)
        Audit ID: ISO52016_PROC_V093_GROUND_BOUNDARY_STRICT_MAPPING
        Normative status: software facade binding of implemented normative helper equations

    Parameters:
        contract:
            Type: GroundBoundaryContract | dict[str, Any]
            Unit: mixed explicit field units
            Meaning: Ground-boundary contract containing strict ground elements from the ISO 13370 preprocessor.
            Valid range: One or more strict ground element records with traceability.
            Source: preprocessor_orchestrator_stub.py or external integration layer

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit field units
        Meaning: Mapped ground boundary with per-element Eq. 48/49/50 properties and strict-route claim gates.

    Assumptions:
        - Every ground element must use strict_iso52016_ground_nodes.
        - Equivalent-boundary ground elements are forbidden for the user's current solver architecture.

    Sign convention:
        - Coefficients are positive; load signs are not generated here.

    Unit convention:
        - Input and output field names include units.

    Applicability:
        - Use immediately before hourly state-vector and matrix-facade assembly.

    Limitations:
        - Does not assign global matrix indices.
        - Does not execute the hourly thermal solver.

    Raises:
        ValueError: If the contract has no ground elements or any element uses simplified fields.
        TypeError: If the contract type is unsupported.

    Examples:
        >>> mapped = map_ground_boundary_contract_to_strict_node_properties_v0_93({'ground_elements': [example_strict_ground_element_v0_93()]})
        >>> mapped['elements_mapped']
        1

    Tests:
        Unit tests:
            - tests/test_strict_ground_element_node_mapper.py::test_ground_boundary_contract_mapping_rejects_equivalent_boundary_route
        Validation cases:
            - strict_ground_boundary_mapping_v0_93

    Implementation notes:
        - This function is the new public gate between ISO 13370 outputs and ISO 52016-1 Eq. 48/49/50 node formulation.
    """
    if isinstance(contract, GroundBoundaryContract):
        records = [dict(item) for item in contract.ground_elements]
        contract_id = contract.contract_id
    elif isinstance(contract, dict):
        records = list(contract.get("ground_elements", []))
        contract_id = str(contract.get("contract_id", "ground_boundary_contract"))
    else:
        raise TypeError("contract must be GroundBoundaryContract or mapping")
    if not records:
        raise ValueError("ground boundary contract must contain at least one ground element")
    mapped = [build_strict_ground_node_properties_from_contract_v0_93(_as_mapping(record, "ground_element")) for record in records]
    return {
        "contract_id": contract_id,
        "ground_model": STRICT_GROUND_MODEL,
        "elements_mapped": len(mapped),
        "mapped_ground_elements": mapped,
        "strict_ground_node_route_active": True,
        "equivalent_boundary_ground_route_allowed": False,
        "facade_ready_for_extended_matrix_path": True,
    }


def example_strict_ground_element_v0_93() -> dict[str, Any]:
    """
    Summary:
        Return a minimal strict ground-element example matching the v0.93 GroundBoundaryContract extension.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.3 and 6.5.8.2
        Annex: None
        Equation/Table: Example values for Equations (48), (49), and (50a)-(50f)
        Audit ID: ISO52016_PROC_V093_STRICT_GROUND_EXAMPLE
        Normative status: software example, not a normative validation case

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package example fixture

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit field units
        Meaning: One strict ground-element record using the fields expected from the ISO 13370 preprocessor.

    Assumptions:
        - Values are simple deterministic smoke-test numbers, not a BESTEST or project case.

    Sign convention:
        - No heat-flow sign is represented by the example.

    Unit convention:
        - Field names carry units.

    Applicability:
        - Use in unit tests, schema examples, and integration smoke checks.

    Limitations:
        - Not a physical validation case.

    Raises:
        None: This function has no runtime error path.

    Examples:
        >>> example_strict_ground_element_v0_93()['ground_model']
        'strict_iso52016_ground_nodes'

    Tests:
        Unit tests:
            - tests/test_strict_ground_element_node_mapper.py::test_example_strict_ground_element_has_required_fields
        Validation cases:
            - strict_ground_example_v0_93

    Implementation notes:
        - The example intentionally avoids heat_transfer_coefficient_w_k and equivalent_boundary_temperature_c.
    """
    return {
        "element_id": "FLOOR_STRICT",
        "ground_model": STRICT_GROUND_MODEL,
        "effective_thermal_resistance_m2k_w": 2.0,
        "ground_layer_thermal_resistance_m2k_w": 1.0,
        "virtual_ground_layer_thermal_resistance_m2k_w": 4.0,
        "areal_heat_capacity_j_m2k": 80_000.0,
        "ground_areal_heat_capacity_j_m2k": 120_000.0,
        "mass_distribution_class": "M",
        "virtual_ground_temperature_c": 10.0,
        "method": "iso52016_1_eq_48_49_50_from_iso13370_preprocessor",
    }


def summarize_strict_ground_element_node_mapper_v0_93(data_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Summarize the v0.93 strict ground-element node mapper, claim gates, and remaining dummy/omission audit.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.7.3, 6.5.8.2, and package audit route
        Annex: None
        Equation/Table: Equations (48), (49), and (50a)-(50f) binding summary
        Audit ID: ISO52016_PROC_V093_STRICT_GROUND_SUMMARY
        Normative status: software audit summary

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional directory containing the v0.93 data file.
            Valid range: Existing package data directory or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless summary with explicit status booleans
        Meaning: Release-level status of the strict ground route and any remaining controlled dummies/omissions.

    Assumptions:
        - The v0.93 dataset is the release source of truth for strict ground contract policy.

    Sign convention:
        - No load sign is produced by the summary.

    Unit convention:
        - Unit metadata is copied from the data file and schema fields.

    Applicability:
        - Use in main.py, final audit reports, and handoff documentation.

    Limitations:
        - Does not perform physical validation of an ISO 13370 source package.

    Raises:
        FileNotFoundError: If the data file is missing.
        json.JSONDecodeError: If the metadata file is malformed.

    Examples:
        >>> summarize_strict_ground_element_node_mapper_v0_93()['strict_ground_route_active']
        True

    Tests:
        Unit tests:
            - tests/test_strict_ground_element_node_mapper.py::test_summary_reports_strict_only_policy
        Validation cases:
            - strict_ground_summary_v0_93

    Implementation notes:
        - The summary deliberately keeps remaining omissions explicit instead of silently declaring whole-standard completion.
    """
    data = load_strict_ground_element_node_mapper_v0_93(data_dir)
    mapped = build_strict_ground_node_properties_from_contract_v0_93(example_strict_ground_element_v0_93())
    return {
        "audit_id": data["audit_id"],
        "package_version": data["package_version"],
        "strict_ground_route_active": data["claim_gates"]["strict_ground_node_mapper_available"],
        "equivalent_boundary_ground_route_allowed": data["claim_gates"]["equivalent_boundary_ground_route_allowed"],
        "simplified_ground_facade_removed_from_public_contract": data["claim_gates"]["simplified_ground_facade_removed_from_public_contract"],
        "eq48_used": "ISO52016_EQ_48" in mapped["audit_equations_used"],
        "eq49_used": "ISO52016_EQ_49" in mapped["audit_equations_used"],
        "eq50_used": "ISO52016_EQ_50A_TO_50F" in mapped["audit_equations_used"],
        "example_mapped_h_pl2_w_m2k": mapped["conductances_eq48_w_m2k"]["h_pl2_w_m2k"],
        "example_combined_virtual_ground_conductance_w_m2k": mapped["virtual_ground_boundary_eq49"]["combined_external_conductance_w_m2k"],
        "remaining_controlled_omissions": data["remaining_controlled_omissions"],
        "next_recommended_step": data["next_recommended_step"],
    }


def write_strict_ground_element_node_mapper_report_files(
    output_dir: str | Path,
    data_dir: str | Path | None = None,
) -> dict[str, str]:
    """
    Summary:
        Write v0.93 strict ground-element node mapper reports to JSON and Markdown.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation reporting support and Clause 6.5.7.3 ground-node route
        Annex: None
        Equation/Table: Report writer for Eq. 48/49/50 strict ground binding
        Audit ID: ISO52016_PROC_V093_STRICT_GROUND_REPORT_WRITER
        Normative status: software report writer

    Parameters:
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory where report files are written.
            Valid range: Writable directory path.
            Source: caller
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional directory containing the v0.93 data file.
            Valid range: Existing package data directory or None.
            Source: caller

    Returns:
        Type: dict[str, str]
        Unit: filesystem paths
        Meaning: JSON and Markdown report file paths.

    Assumptions:
        - The output directory is writable.
        - The v0.93 strict ground dataset is valid.

    Sign convention:
        - No load sign is generated by this report writer.

    Unit convention:
        - Reported units follow field names.

    Applicability:
        - Use in package release generation and final audit.

    Limitations:
        - Report generation does not execute the thermal solver.

    Raises:
        FileNotFoundError: If the v0.93 data file is missing.
        OSError: If report files cannot be written.

    Examples:
        >>> paths = write_strict_ground_element_node_mapper_report_files('/tmp')
        >>> sorted(paths)
        ['json', 'md']

    Tests:
        Unit tests:
            - tests/test_strict_ground_element_node_mapper.py::test_report_writer_creates_v093_files
        Validation cases:
            - strict_ground_report_writer_v0_93

    Implementation notes:
        - The report explicitly lists remaining dummy/omission risks.
    """
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    data = load_strict_ground_element_node_mapper_v0_93(data_dir)
    summary = summarize_strict_ground_element_node_mapper_v0_93(data_dir)
    payload = {"summary": summary, "metadata": data}
    json_path = out / "strict_ground_element_node_mapper_v0_93.json"
    md_path = out / "strict_ground_element_node_mapper_v0_93.md"
    json_path.write_text(json.dumps(payload, indent=2, ensure_ascii=False), encoding="utf-8")
    omissions = "\n".join(f"- {item['area']}: {item['status']} — {item['action']}" for item in data["remaining_controlled_omissions"])
    md_path.write_text(
        "# v0.93 — strict ground element node mapper\n\n"
        f"Package version: `{data['package_version']}`\n\n"
        "## Strict ground policy\n\n"
        f"- Strict ISO 52016-1 ground-node route active: `{summary['strict_ground_route_active']}`\n"
        f"- Equivalent-boundary ground route allowed: `{summary['equivalent_boundary_ground_route_allowed']}`\n"
        f"- Simplified ground facade removed from public contract: `{summary['simplified_ground_facade_removed_from_public_contract']}`\n\n"
        "## Equations used by mapper\n\n"
        f"- Eq. 48 used: `{summary['eq48_used']}`\n"
        f"- Eq. 49 used: `{summary['eq49_used']}`\n"
        f"- Eq. 50 used: `{summary['eq50_used']}`\n\n"
        "## Example mapped values\n\n"
        f"- h_pl2: `{summary['example_mapped_h_pl2_w_m2k']}` W/(m²·K)\n"
        f"- combined virtual-ground conductance: `{summary['example_combined_virtual_ground_conductance_w_m2k']}` W/(m²·K)\n\n"
        "## Remaining controlled omissions / dummies\n\n"
        f"{omissions}\n\n"
        "## Next step\n\n"
        f"`{summary['next_recommended_step']}`\n",
        encoding="utf-8",
    )
    return {"json": str(json_path), "md": str(md_path)}
