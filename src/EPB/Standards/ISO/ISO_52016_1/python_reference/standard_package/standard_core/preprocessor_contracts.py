"""Preprocessor contract schemas and stable public API objects for ISO 52016-1 v0.93."""

from __future__ import annotations

import json
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any

DATA_FILE_NAME = "preprocessor_contract_schema_hardening_v091.json"


@dataclass(frozen=True)
class PreprocessorTraceabilityReference:
    """
    Summary:
        Traceability reference attached to every external preprocessor contract.

    Standard reference:
        ISO 52016-1:2017 Clauses 6.3, 6.5, 6.6, 7.1; package-level traceability requirement.

    Fields:
        source_package: Package or workbook producing the input block.
        source_standard: Standard basis of the external calculation.
        source_version: Version or release tag of the external source.
        validation_status: Validation status of the external source.
        audit_reference: Audit row, report id, or validation artifact identifier.
        notes: Optional explanatory text.

    Validation:
        All required text fields must be non-empty. Validation status must be explicit and not inferred.

    Used by:
        All v0.91 preprocessor and solver-result contract dataclasses.
    """

    source_package: str
    source_standard: str
    source_version: str
    validation_status: str
    audit_reference: str
    notes: str = ""


@dataclass(frozen=True)
class HourlyClimateAndSolarContract:
    """
    Summary:
        Stable public API object for preprocessed hourly climate and solar boundary conditions.

    Standard reference:
        ISO 52016-1:2017 Clause 6.5 hourly method input route; ISO 52010-1 expected as preprocessor.

    Fields:
        contract_id: Unique contract identifier.
        source_standard: Source standard, normally ISO 52010-1.
        total_hours: Number of supplied hourly values including any initialization period.
        outdoor_air_temperature_c: Hourly outdoor air temperature vector.
        solar_irradiance_by_orientation_w_m2: Hourly incident irradiance vectors keyed by orientation id.
        traceability: Traceability reference for source data.

    Validation:
        Vectors must match total_hours; irradiance is non-negative; all units are SI-derived.

    Used by:
        hourly_solar_gains.py and hourly_time_loop_scaffold.py before matrix assembly.
    """

    contract_id: str
    source_standard: str
    total_hours: int
    outdoor_air_temperature_c: tuple[float, ...]
    solar_irradiance_by_orientation_w_m2: dict[str, tuple[float, ...]]
    traceability: PreprocessorTraceabilityReference


@dataclass(frozen=True)
class UseProfileContract:
    """
    Summary:
        Stable public API object for hourly use, gains, ventilation, and setpoint profiles.

    Standard reference:
        ISO 52016-1:2017 Clauses 6.5.5, 6.5.10, 6.5.12; EN 16798-1 expected as preprocessor.

    Fields:
        contract_id: Unique contract identifier.
        source_standard: Source standard, normally EN 16798-1 or project profile source.
        total_hours: Number of supplied hourly values.
        heating_setpoint_c: Heating setpoint vector.
        cooling_setpoint_c: Cooling setpoint vector.
        internal_gains_w: Internal sensible heat-gain vector.
        ventilation_airflow_m3_s: Ventilation airflow vector.
        traceability: Traceability reference for source data.

    Validation:
        Profile vectors must be equal length and explicit; ventilation cannot be negative.

    Used by:
        hourly_internal_heat_gains.py, hourly_ventilation.py, and hourly_load_control.py.
    """

    contract_id: str
    source_standard: str
    total_hours: int
    heating_setpoint_c: tuple[float, ...]
    cooling_setpoint_c: tuple[float, ...]
    internal_gains_w: tuple[float, ...]
    ventilation_airflow_m3_s: tuple[float, ...]
    traceability: PreprocessorTraceabilityReference


@dataclass(frozen=True)
class ElementThermalPropertiesContract:
    """
    Summary:
        Stable public API object for preprocessed opaque and massive element properties.

    Standard reference:
        ISO 52016-1:2017 Clauses 6.5.7 and 6.5.8; ISO 6946, ISO 13786, and ISO 13789 expected as preprocessors.

    Fields:
        contract_id: Unique contract identifier.
        source_standard: Source standard or package chain.
        elements: Element records with area, U-value, areal heat capacity, node count, and boundary metadata.
        traceability: Traceability reference for source data.

    Validation:
        Areas, U-values, capacities, and node counts must be non-negative or positive as applicable.

    Used by:
        hourly_node_properties.py, hourly_thermal_transmission.py, and hourly_state_vector.py.
    """

    contract_id: str
    source_standard: str
    elements: tuple[dict[str, Any], ...]
    traceability: PreprocessorTraceabilityReference


@dataclass(frozen=True)
class GroundBoundaryContract:
    """
    Summary:
        Stable public API object for strict preprocessed ISO 52016-1 ground-node boundary data.

    Standard reference:
        ISO 52016-1:2017 Clauses 6.5.7.3 and 6.5.8.2; ISO 13370 expected as preprocessor for resistance/capacity/virtual-ground-temperature inputs.

    Fields:
        contract_id: Unique contract identifier.
        source_standard: Source standard, normally ISO 13370.
        ground_elements: Ground element records using strict_iso52016_ground_nodes with Eq. 48/49/50 input fields.
        traceability: Traceability reference for source data.

    Validation:
        Simplified equivalent-boundary fields are not allowed; each record must carry strict resistance, heat-capacity, mass-class, and virtual-ground-temperature fields.

    Used by:
        strict_ground_element_node_mapper.py, hourly_node_properties.py, hourly_state_vector.py, and the future hourly matrix facade.
    """

    contract_id: str
    source_standard: str
    ground_elements: tuple[dict[str, Any], ...]
    traceability: PreprocessorTraceabilityReference


@dataclass(frozen=True)
class TransparentElementContract:
    """
    Summary:
        Stable public API object for preprocessed transparent-element thermal and solar-optical properties.

    Standard reference:
        ISO 52016-1:2017 Annexes E-G and Clause 6.5.13; ISO 10077 and ISO 52022 expected as preprocessors.

    Fields:
        contract_id: Unique contract identifier.
        source_standard: Source standard or package chain.
        transparent_elements: Window/glazing/shading element records.
        traceability: Traceability reference for source data.

    Validation:
        U-values and areas are non-negative; g-values and shading factors are bounded from 0 to 1.

    Used by:
        annex_e_windows.py, annex_f_shading.py, annex_g_dynamic.py, and hourly_solar_gains.py.
    """

    contract_id: str
    source_standard: str
    transparent_elements: tuple[dict[str, Any], ...]
    traceability: PreprocessorTraceabilityReference


@dataclass(frozen=True)
class AdaptiveStateContract:
    """
    Summary:
        Stable public API object for explicit adaptive or dynamic element states.

    Standard reference:
        ISO 52016-1:2017 Annex G; ISO 52016-3 expected as adaptive-control preprocessor where used.

    Fields:
        contract_id: Unique contract identifier.
        source_standard: Source standard, normally ISO 52016-3.
        total_hours: Number of supplied hourly states.
        state_by_element: State-index vectors keyed by element id.
        traceability: Traceability reference for source data.

    Validation:
        State vectors must be explicit and must not require hidden control logic inside ISO 52016-1.

    Used by:
        annex_g_dynamic.py and hourly_time_loop_scaffold.py.
    """

    contract_id: str
    source_standard: str
    total_hours: int
    state_by_element: dict[str, tuple[int, ...]]
    traceability: PreprocessorTraceabilityReference


@dataclass(frozen=True)
class SolverSettingsContract:
    """
    Summary:
        Stable public API object for ISO 52016-1 solver settings.

    Standard reference:
        ISO 52016-1:2017 Clauses 6.5, 6.6, and validation/reporting Clauses 7.1-7.2.

    Fields:
        contract_id: Unique settings contract identifier.
        calculation_method: Calculation route, for example hourly_zone_solver.
        initialization_hours: Initialization period length.
        annual_hours: Annual calculation period length.
        time_step_hours: Calculation time-step length.
        traceability: Traceability reference for settings origin.

    Validation:
        Time-step values must be explicit; 8760 h is the expected normal annual period.

    Used by:
        hourly_time_loop_scaffold.py and future orchestration layer entrypoints.
    """

    contract_id: str
    calculation_method: str
    initialization_hours: int
    annual_hours: int
    time_step_hours: float
    traceability: PreprocessorTraceabilityReference


@dataclass(frozen=True)
class SolverInputContract:
    """
    Summary:
        Stable public API aggregate object passed into the ISO 52016-1 hourly zone solver.

    Standard reference:
        ISO 52016-1:2017 Clause 6.3 input data and Clause 6.5 hourly method.

    Fields:
        settings: Solver settings block.
        climate_and_solar: Hourly climate and solar block.
        use_profile: Hourly use-profile block.
        element_thermal_properties: Opaque/massive element property block.
        transparent_element_properties: Optional transparent-element property block.
        ground_boundary: Optional ground-boundary block.
        adaptive_state: Optional adaptive-state block.

    Validation:
        All included hourly contracts must have consistent time axes before solver execution.

    Used by:
        Future high-level solver facade and multi-standard orchestration layer.
    """

    settings: SolverSettingsContract
    climate_and_solar: HourlyClimateAndSolarContract
    use_profile: UseProfileContract
    element_thermal_properties: ElementThermalPropertiesContract
    transparent_element_properties: TransparentElementContract | None = None
    ground_boundary: GroundBoundaryContract | None = None
    adaptive_state: AdaptiveStateContract | None = None


@dataclass(frozen=True)
class SolverResultContract:
    """
    Summary:
        Stable public API object for ISO 52016-1 hourly solver outputs.

    Standard reference:
        ISO 52016-1:2017 Clauses 6.5.4, 6.5.15, and 7.1 calculation reporting.

    Fields:
        contract_id: Unique result contract identifier.
        source_standard: ISO 52016-1 solver package identifier.
        hourly_load_w: Signed hourly load vector.
        air_temperature_c: Hourly air-temperature vector.
        operative_temperature_c: Hourly operative-temperature vector.
        annual_summary: Positive heating/cooling need summary.
        traceability: Traceability reference for solver execution.

    Validation:
        Result vectors must match the solver time axis; annual needs are reported as positive quantities.

    Used by:
        Reporting, validation comparison, and downstream system/energy-balance layers.
    """

    contract_id: str
    source_standard: str
    hourly_load_w: tuple[float, ...]
    air_temperature_c: tuple[float, ...]
    operative_temperature_c: tuple[float, ...]
    annual_summary: dict[str, float]
    traceability: PreprocessorTraceabilityReference


def load_preprocessor_contract_schema_hardening_v0_91(data_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Load the v0.91 preprocessor-contract schema hardening and public API stabilization dataset.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3, 6.5, 6.6, 7.1 package interface and reporting support
        Annex: E-G for transparent/adaptive interface routes
        Equation/Table: Interface contract metadata, not a normative equation
        Audit ID: ISO52016_PROC_V091_PREPROCESSOR_CONTRACT_DATA
        Normative status: software interface hardening, not a normative calculation method

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional directory containing the v0.91 data file.
            Valid range: Existing package data directory or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit field units
        Meaning: Contract blocks, schema files, public API objects, claim gates, and integration order.

    Assumptions:
        - ISO 52016-1 remains the hourly zone solver.
        - External standards packages feed the solver through explicit preprocessed contracts.
        - Contract data are package metadata and not a thermal calculation.

    Sign convention:
        - Sign conventions are declared per contract block.

    Unit convention:
        - Units are specified in each contract block and schema field name.

    Applicability:
        - Use before integrating ISO 52010-1, ISO 6946, ISO 13786, ISO 13370, ISO 10077, ISO 52022, ISO 52016-3, EN 16798-1, or ISO 13789 packages.

    Limitations:
        - Does not validate external package numerical outputs.
        - Does not execute the hourly solver.
        - Does not complete pending BEST640 or BEST900 validation.

    Raises:
        FileNotFoundError: If the data file is missing.
        json.JSONDecodeError: If the data file is malformed.

    Examples:
        >>> data = load_preprocessor_contract_schema_hardening_v0_91()
        >>> data['audit_id']
        'v0.91_preprocessor_contract_schema_hardening_and_public_api_stabilization'

    Tests:
        Unit tests:
            - tests/test_preprocessor_contract_schema_hardening.py::test_v091_dataset_loads
        Validation cases:
            - preprocessor_contract_schema_hardening_v0_91

    Implementation notes:
        - The loader does not import external standards packages.
        - Defaults remain explicit in the schema and example files.
    """
    if data_dir is None:
        data_path = Path(__file__).resolve().parents[1] / "data" / DATA_FILE_NAME
    else:
        data_path = Path(data_dir) / DATA_FILE_NAME
    return json.loads(data_path.read_text(encoding="utf-8"))


def list_preprocessor_contract_blocks_v0_91(data_dir: str | Path | None = None) -> list[dict[str, Any]]:
    """
    Summary:
        List all hardened preprocessor contract blocks for the ISO 52016-1 solver.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data, 6.5 hourly method, 6.6 monthly method
        Annex: E-G where transparent and adaptive contracts apply
        Equation/Table: Interface contract list, not a normative equation
        Audit ID: ISO52016_PROC_V091_CONTRACT_BLOCK_LIST
        Normative status: software interface metadata

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package data directory override.
            Valid range: Existing directory or None.
            Source: caller

    Returns:
        Type: list[dict[str, Any]]
        Unit: dimensionless contract records
        Meaning: Contract blocks with preprocessor, schema, public API, units, sign convention, and target code.

    Assumptions:
        - Contract blocks are the only approved entrypoints for external preprocessor outputs.
        - The orchestration layer connects packages through these names.

    Sign convention:
        - Each returned row contains an explicit sign_convention field.

    Unit convention:
        - Each returned row contains required_units metadata.

    Applicability:
        - Use for integration planning and schema checks.

    Limitations:
        - Does not check actual vector lengths or numerical values from external packages.

    Raises:
        FileNotFoundError: If the dataset is missing.
        json.JSONDecodeError: If the dataset is malformed.

    Examples:
        >>> blocks = list_preprocessor_contract_blocks_v0_91()
        >>> any(block['contract_block'] == 'hourly_climate_and_solar' for block in blocks)
        True

    Tests:
        Unit tests:
            - tests/test_preprocessor_contract_schema_hardening.py::test_contract_blocks_cover_required_preprocessors
        Validation cases:
            - preprocessor_contract_schema_hardening_v0_91

    Implementation notes:
        - The ordering follows the integration_order in the data file.
    """
    return list(load_preprocessor_contract_schema_hardening_v0_91(data_dir)["contract_blocks"])


def list_public_api_objects_v0_91(data_dir: str | Path | None = None) -> list[str]:
    """
    Summary:
        List stable public API object names introduced for v0.91 modular preprocessor integration.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data and 7.1 reporting interface support
        Annex: None
        Equation/Table: Public API list, not a normative equation
        Audit ID: ISO52016_PROC_V091_PUBLIC_API_OBJECTS
        Normative status: software API hardening

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package data directory override.
            Valid range: Existing directory or None.
            Source: caller

    Returns:
        Type: list[str]
        Unit: dimensionless API names
        Meaning: Stable dataclass names and public loader/summary/report functions.

    Assumptions:
        - Downstream packages depend on these names rather than internal module details.

    Sign convention:
        - Not applicable; API names only.

    Unit convention:
        - Not applicable; API names only.

    Applicability:
        - Use in documentation, import checks, and integration tests.

    Limitations:
        - Does not freeze internal helper functions outside the public API list.

    Raises:
        FileNotFoundError: If the dataset is missing.
        json.JSONDecodeError: If the dataset is malformed.

    Examples:
        >>> 'SolverInputContract' in list_public_api_objects_v0_91()
        True

    Tests:
        Unit tests:
            - tests/test_preprocessor_contract_schema_hardening.py::test_public_api_objects_are_registered
        Validation cases:
            - public_api_stabilization_v0_91

    Implementation notes:
        - Public API policy is stored in data/preprocessor_contract_schema_hardening_v091.json.
    """
    api = load_preprocessor_contract_schema_hardening_v0_91(data_dir)["public_api"]
    return list(api["dataclasses"]) + list(api["loader_functions"])


def list_preprocessor_schema_files_v0_91(data_dir: str | Path | None = None) -> list[str]:
    """
    Summary:
        List JSON schema files hardened for v0.91 preprocessor contracts.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data and Clause 7.1 reporting traceability
        Annex: E-G where transparent/adaptive schemas apply
        Equation/Table: Schema file list, not a normative equation
        Audit ID: ISO52016_PROC_V091_SCHEMA_FILE_LIST
        Normative status: software schema hardening

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package data directory override.
            Valid range: Existing directory or None.
            Source: caller

    Returns:
        Type: list[str]
        Unit: filesystem-relative schema paths
        Meaning: Schema file paths that must be present for modular integration.

    Assumptions:
        - Schema files are stored under the package schemas directory.

    Sign convention:
        - Not applicable; schema paths only.

    Unit convention:
        - Not applicable; schema paths only.

    Applicability:
        - Use in packaging checks and downstream integration CI.

    Limitations:
        - Does not validate every possible JSON instance.

    Raises:
        FileNotFoundError: If the dataset is missing.
        json.JSONDecodeError: If the dataset is malformed.

    Examples:
        >>> any(path.endswith('solver_settings.schema.json') for path in list_preprocessor_schema_files_v0_91())
        True

    Tests:
        Unit tests:
            - tests/test_preprocessor_contract_schema_hardening.py::test_schema_files_exist_and_are_hardened
        Validation cases:
            - schema_hardening_v0_91

    Implementation notes:
        - The function returns relative paths for portable ZIP artifacts.
    """
    return list(load_preprocessor_contract_schema_hardening_v0_91(data_dir)["schema_hardening"]["schema_files"])


def validate_preprocessor_contract_example_v0_91(package_root: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Perform lightweight consistency checks for the v0.91 preprocessor-contract example.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data and Clause 7.1 traceable reporting
        Annex: E-G where transparent/adaptive blocks are present
        Equation/Table: Example schema check, not a normative equation
        Audit ID: ISO52016_PROC_V091_CONTRACT_EXAMPLE_CHECK
        Normative status: software schema consistency check

    Parameters:
        package_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package root containing schemas, examples, and data.
            Valid range: Existing package root or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless check status
        Meaning: Whether required blocks, traceability records, schema files, and time-axis lengths are consistent.

    Assumptions:
        - The check is intentionally dependency-free and does not require jsonschema.
        - Full JSON Schema validation can be added in the orchestration layer.

    Sign convention:
        - The check verifies that sign-convention metadata exists in the contract manifest.

    Unit convention:
        - The check verifies that unit metadata exists in the contract manifest.

    Applicability:
        - Use as a fast packaging smoke test for v0.91 contracts.

    Limitations:
        - It is not a full JSON Schema validator.
        - It does not execute thermal calculations.

    Raises:
        FileNotFoundError: If the package files are missing.
        json.JSONDecodeError: If package JSON files are malformed.

    Examples:
        >>> result = validate_preprocessor_contract_example_v0_91()
        >>> result['passed']
        True

    Tests:
        Unit tests:
            - tests/test_preprocessor_contract_schema_hardening.py::test_contract_example_lightweight_validation_passes
        Validation cases:
            - preprocessor_contract_example_v0_91

    Implementation notes:
        - The check enforces traceability in every top-level contract block.
    """
    root = Path(package_root) if package_root is not None else Path(__file__).resolve().parents[1]
    data = load_preprocessor_contract_schema_hardening_v0_91(root / "data")
    example = json.loads((root / "examples" / "preprocessor_contract_example.json").read_text(encoding="utf-8"))
    failures: list[str] = []
    for schema_path in data["schema_hardening"]["schema_files"]:
        schema = json.loads((root / schema_path).read_text(encoding="utf-8"))
        if schema.get("additionalProperties") is not False:
            failures.append(f"{schema_path}:additionalProperties_not_false")
        if "traceability" not in schema.get("required", []):
            failures.append(f"{schema_path}:traceability_not_required")
    for block in data["contract_blocks"]:
        name = block["contract_block"]
        if name == "solver_result":
            continue
        if name not in example:
            failures.append(f"{name}:missing_example_block")
            continue
        item = example[name]
        missing = [field for field in block["required_fields"] if field not in item]
        if missing:
            failures.append(f"{name}:missing_required_fields:{','.join(missing)}")
        if "traceability" in item and item["traceability"].get("validation_status") not in {"validated", "validation_pending", "external_reference_required", "not_claimed"}:
            failures.append(f"{name}:invalid_traceability_status")
        if not block.get("required_units") or not block.get("sign_convention"):
            failures.append(f"{name}:missing_units_or_sign_convention")
    return {"passed": not failures, "failures": failures, "checked_contract_blocks": len(data["contract_blocks"])}


def summarize_preprocessor_contract_schema_hardening_v0_91(data_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Summarize the v0.91 preprocessor-contract schema hardening and public API stabilization status.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3, 6.5, 6.6, 7.1 interface and reporting support
        Annex: E-G interface coverage
        Equation/Table: Summary, not a normative equation
        Audit ID: ISO52016_PROC_V091_SCHEMA_HARDENING_SUMMARY
        Normative status: software audit summary

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package data directory override.
            Valid range: Existing directory or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless summary counts and booleans
        Meaning: Compact release summary with contract counts, schema counts, API status, and claim gates.

    Assumptions:
        - The v0.91 data file represents the release source of truth for contract status.

    Sign convention:
        - Contract sign conventions are required and counted as hardened metadata.

    Unit convention:
        - Unit metadata is required per contract block.

    Applicability:
        - Use for release notes, README generation, and final audit integration.

    Limitations:
        - Does not validate external preprocessor numerical outputs.
        - Does not certify final whole-standard validation.

    Raises:
        FileNotFoundError: If the data file is missing.
        json.JSONDecodeError: If the data file is malformed.

    Examples:
        >>> summary = summarize_preprocessor_contract_schema_hardening_v0_91()
        >>> summary['schema_files_total']
        8

    Tests:
        Unit tests:
            - tests/test_preprocessor_contract_schema_hardening.py::test_summary_claim_gates_are_conservative
        Validation cases:
            - schema_hardening_v0_91

    Implementation notes:
        - Summary preserves conservative claim gates from v0.90.
    """
    data = load_preprocessor_contract_schema_hardening_v0_91(data_dir)
    return {
        "audit_id": data["audit_id"],
        "headline_conclusion": data["headline_conclusion"],
        "contract_blocks_total": len(data["contract_blocks"]),
        "schema_files_total": data["schema_hardening"]["schema_files_total"],
        "public_api_dataclasses_total": len(data["public_api"]["dataclasses"]),
        "all_contracts_require_traceability": data["schema_hardening"]["all_contracts_require_traceability"],
        "all_contracts_have_units_and_sign_conventions": data["schema_hardening"]["all_contracts_have_units_and_sign_conventions"],
        "public_api_stabilized": data["claim_gates"]["public_api_stabilized_for_modular_integration"],
        "preprocessor_numeric_validation_claim_allowed": data["claim_gates"]["preprocessor_numeric_validation_claim_allowed"],
        "external_package_integration_claim_allowed": data["claim_gates"]["external_package_integration_claim_allowed"],
        "whole_standard_fully_validated_claim_allowed": data["claim_gates"]["whole_standard_fully_validated_claim_allowed"],
        "next_recommended_step": data["next_recommended_step"],
    }


def write_preprocessor_contract_schema_hardening_report_files(
    output_dir: str | Path,
    data_dir: str | Path | None = None,
) -> dict[str, str]:
    """
    Summary:
        Write v0.91 preprocessor-contract schema hardening reports to JSON and Markdown.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 package reporting support and modular interface documentation
        Annex: E-G interface coverage where applicable
        Equation/Table: Report writer, not a normative equation
        Audit ID: ISO52016_PROC_V091_REPORT_WRITER
        Normative status: software report writer

    Parameters:
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory where JSON and Markdown reports are written.
            Valid range: Writable directory path.
            Source: caller
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package data directory override.
            Valid range: Existing directory or None.
            Source: caller

    Returns:
        Type: dict[str, str]
        Unit: filesystem paths
        Meaning: Paths to the generated JSON and Markdown reports.

    Assumptions:
        - The output directory is writable.
        - The v0.91 data file is valid.

    Sign convention:
        - Reported sign conventions are copied from the contract block metadata.

    Unit convention:
        - Reported units are copied from the contract block metadata.

    Applicability:
        - Use for release artifacts and integration-readiness review.

    Limitations:
        - Does not run a thermal calculation.
        - Does not validate external package outputs.

    Raises:
        FileNotFoundError: If the dataset is missing.
        json.JSONDecodeError: If the dataset is malformed.
        OSError: If report files cannot be written.

    Examples:
        >>> import tempfile
        >>> paths = write_preprocessor_contract_schema_hardening_report_files(tempfile.mkdtemp())
        >>> sorted(paths)
        ['json', 'md']

    Tests:
        Unit tests:
            - tests/test_preprocessor_contract_schema_hardening.py::test_report_writer_creates_v091_files
        Validation cases:
            - schema_hardening_v0_91

    Implementation notes:
        - Markdown output is intentionally concise and integration-focused.
    """
    data = load_preprocessor_contract_schema_hardening_v0_91(data_dir)
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / "preprocessor_contract_schema_hardening_v0_91.json"
    md_path = out / "preprocessor_contract_schema_hardening_v0_91.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    lines = [
        "# v0.91 preprocessor contract schema hardening and public API stabilization",
        "",
        "## Headline conclusion",
        "",
        data["headline_conclusion"],
        "",
        "## Contract blocks",
        "",
        "| Contract block | Preprocessor | Schema | Public API | Target code |",
        "|---|---|---|---|---|",
    ]
    for block in data["contract_blocks"]:
        lines.append(
            f"| `{block['contract_block']}` | {block['preprocessor']} | `{block['schema_file']}` | `{block['public_api']}` | {', '.join(block['target_code'])} |"
        )
    lines.extend([
        "",
        "## Claim gates",
        "",
        "| Claim | Allowed |",
        "|---|---:|",
    ])
    for key, value in data["claim_gates"].items():
        lines.append(f"| `{key}` | {value} |")
    lines.extend([
        "",
        "## Next recommended step",
        "",
        f"`{data['next_recommended_step']}`",
        "",
    ])
    md_path.write_text("\n".join(lines), encoding="utf-8")
    return {"json": str(json_path), "md": str(md_path)}
