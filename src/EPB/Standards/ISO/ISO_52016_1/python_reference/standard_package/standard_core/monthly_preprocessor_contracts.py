"""Monthly preprocessor contracts and facade-ready API objects for ISO 52016-1 v0.95."""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any

from .preprocessor_contracts import PreprocessorTraceabilityReference

DATA_FILE_NAME = "monthly_preprocessor_contract_schemas_and_facade_stub_v095.json"
EXAMPLE_FILE_NAME = "monthly_preprocessor_contract_example_v095.json"


@dataclass(frozen=True)
class MonthlyClimateAndSolarContract:
    """
    Summary:
        Public API object for monthly climate and solar inputs to the ISO 52016-1 Clause 6.6 monthly method.

    Standard reference:
        ISO 52016-1:2017 Clause 6.6 monthly calculation method; ISO 52010-1 is expected as the climate and solar preprocessor.

    Fields:
        contract_id: Unique contract identifier.
        source_standard: Source standard or package chain.
        month_count: Number of supplied monthly records, normally 12.
        month_durations_h: Monthly calculation durations in hours.
        monthly_external_air_temperature_c: Monthly external air temperatures.
        annual_external_air_temperature_c: Annual external air temperature used by ground/monthly transmission terms.
        monthly_solar_irradiation_by_orientation_kwh_m2: Monthly irradiation arrays keyed by orientation identifier.
        traceability: Traceability record for the preprocessor source.

    Validation:
        All monthly arrays must contain month_count values; irradiation values are non-negative; orientation keys must be explicit.

    Used by:
        monthly_input_builder.py, monthly_solar_heat_gains.py, monthly_transmission.py, and monthly_solver_facade_stub.py.
    """

    contract_id: str
    source_standard: str
    month_count: int
    month_durations_h: tuple[float, ...]
    monthly_external_air_temperature_c: tuple[float, ...]
    annual_external_air_temperature_c: float
    monthly_solar_irradiation_by_orientation_kwh_m2: dict[str, tuple[float, ...]]
    traceability: PreprocessorTraceabilityReference


@dataclass(frozen=True)
class MonthlyUseProfileContract:
    """
    Summary:
        Public API object for monthly setpoints, gains, ventilation, and use-profile control inputs.

    Standard reference:
        ISO 52016-1:2017 Clauses 6.6.6 and 6.6.7; EN 16798-1 is expected as the use-profile preprocessor.

    Fields:
        contract_id: Unique contract identifier.
        source_standard: Source standard or project schedule source.
        month_count: Number of supplied monthly records.
        calculation_temperature_heating_c: Monthly calculation temperatures for heating.
        calculation_temperature_cooling_c: Monthly calculation temperatures for cooling.
        internal_heat_gains_heating_kwh: Monthly internal gains assigned to heating calculation.
        internal_heat_gains_cooling_kwh: Monthly internal gains assigned to cooling calculation.
        ventilation_heat_transfer_heating_kwh: Monthly ventilation heat-transfer terms for heating calculation.
        ventilation_heat_transfer_cooling_kwh: Monthly ventilation heat-transfer terms for cooling calculation.
        ventilation_heat_transfer_coefficient_heating_w_k: Monthly ventilation coefficients for heating.
        ventilation_heat_transfer_coefficient_cooling_w_k: Monthly ventilation coefficients for cooling.
        traceability: Traceability record for the preprocessor source.

    Validation:
        All month-dependent arrays must contain month_count values; coefficients must be non-negative; signed heat-transfer terms are allowed where the standard route requires them.

    Used by:
        monthly_ventilation.py, monthly_internal_gains.py, monthly_wrapper.py, and monthly_solver_facade_stub.py.
    """

    contract_id: str
    source_standard: str
    month_count: int
    calculation_temperature_heating_c: tuple[float, ...]
    calculation_temperature_cooling_c: tuple[float, ...]
    internal_heat_gains_heating_kwh: tuple[float, ...]
    internal_heat_gains_cooling_kwh: tuple[float, ...]
    ventilation_heat_transfer_heating_kwh: tuple[float, ...]
    ventilation_heat_transfer_cooling_kwh: tuple[float, ...]
    ventilation_heat_transfer_coefficient_heating_w_k: tuple[float, ...]
    ventilation_heat_transfer_coefficient_cooling_w_k: tuple[float, ...]
    traceability: PreprocessorTraceabilityReference


@dataclass(frozen=True)
class MonthlyElementThermalPropertiesContract:
    """
    Summary:
        Public API object for monthly opaque-element and aggregate transmission properties.

    Standard reference:
        ISO 52016-1:2017 Clause 6.6.5; ISO 6946, ISO 13786, and ISO 13789 are expected as preprocessors.

    Fields:
        contract_id: Unique contract identifier.
        source_standard: Source standard or package chain.
        month_count: Number of supplied monthly records.
        useful_floor_area_m2: Useful floor area of the target thermal zone.
        transmission_heat_transfer_heating_kwh: Monthly transmission heat-transfer terms for heating.
        transmission_heat_transfer_cooling_kwh: Monthly transmission heat-transfer terms for cooling.
        transmission_coefficient_excluding_ground_heating_w_k: Monthly or constant coefficients excluding ground for heating time constant.
        transmission_coefficient_excluding_ground_cooling_w_k: Monthly or constant coefficients excluding ground for cooling time constant.
        internal_effective_heat_capacity_j_k: Monthly effective heat capacity for utilization factors.
        traceability: Traceability record for the preprocessor source.

    Validation:
        Month arrays must contain month_count values; useful floor area and heat capacity cannot be negative.

    Used by:
        monthly_transmission.py, monthly_heat_capacity.py, monthly_wrapper.py, and monthly_solver_facade_stub.py.
    """

    contract_id: str
    source_standard: str
    month_count: int
    useful_floor_area_m2: float
    transmission_heat_transfer_heating_kwh: tuple[float, ...]
    transmission_heat_transfer_cooling_kwh: tuple[float, ...]
    transmission_coefficient_excluding_ground_heating_w_k: tuple[float, ...]
    transmission_coefficient_excluding_ground_cooling_w_k: tuple[float, ...]
    internal_effective_heat_capacity_j_k: tuple[float, ...]
    traceability: PreprocessorTraceabilityReference


@dataclass(frozen=True)
class MonthlyGroundBoundaryContract:
    """
    Summary:
        Public API object for monthly ground-boundary terms supplied by ISO 13370 or an equivalent validated preprocessor.

    Standard reference:
        ISO 52016-1:2017 Clause 6.6.5 monthly transmission route; ISO 13370 is expected as the ground preprocessor.

    Fields:
        contract_id: Unique contract identifier.
        source_standard: Source standard, normally ISO 13370.
        month_count: Number of supplied monthly records.
        heating_ground_heat_transfer_adjusted_w_k: Ground-adjusted heat-transfer coefficient for heating time constant.
        cooling_ground_heat_transfer_adjusted_w_k: Ground-adjusted heat-transfer coefficient for cooling time constant.
        ground_heat_transfer_coefficient_w_k: Aggregate monthly ground heat-transfer coefficient when reported separately.
        traceability: Traceability record for the preprocessor source.

    Validation:
        Monthly ground route uses aggregate ground terms and does not use the hourly strict Eq. 48/49/50 ground-node mapper.

    Used by:
        monthly_transmission.py, monthly_wrapper.py, and monthly_solver_facade_stub.py.
    """

    contract_id: str
    source_standard: str
    month_count: int
    heating_ground_heat_transfer_adjusted_w_k: tuple[float, ...]
    cooling_ground_heat_transfer_adjusted_w_k: tuple[float, ...]
    ground_heat_transfer_coefficient_w_k: tuple[float, ...]
    traceability: PreprocessorTraceabilityReference


@dataclass(frozen=True)
class MonthlyTransparentElementContract:
    """
    Summary:
        Public API object for monthly transparent-element and solar-gain terms.

    Standard reference:
        ISO 52016-1:2017 Clauses 6.6.8 and Annexes E-G; ISO 10077, ISO 52022, and shading preprocessors are expected upstream.

    Fields:
        contract_id: Unique contract identifier.
        source_standard: Source standard or package chain.
        month_count: Number of supplied monthly records.
        solar_heat_gains_heating_kwh: Monthly solar gains assigned to heating calculation.
        solar_heat_gains_cooling_kwh: Monthly solar gains assigned to cooling calculation.
        transparent_elements: Optional records retaining window/shading traceability and source values.
        traceability: Traceability record for the preprocessor source.

    Validation:
        Solar-gain arrays must contain month_count values; transparent-element records must be traceable when used.

    Used by:
        monthly_solar_heat_gains.py, annex_e_windows.py, annex_f_shading.py, annex_g_dynamic.py, and monthly_solver_facade_stub.py.
    """

    contract_id: str
    source_standard: str
    month_count: int
    solar_heat_gains_heating_kwh: tuple[float, ...]
    solar_heat_gains_cooling_kwh: tuple[float, ...]
    transparent_elements: tuple[dict[str, Any], ...]
    traceability: PreprocessorTraceabilityReference


@dataclass(frozen=True)
class MonthlyControlContract:
    """
    Summary:
        Public API object for monthly utilization-factor, intermittency, and operation-mode settings.

    Standard reference:
        ISO 52016-1:2017 Clauses 6.6.10 and 6.6.11.

    Fields:
        contract_id: Unique contract identifier.
        source_standard: Source standard or project control source.
        month_count: Number of supplied monthly records.
        a_h_0: Heating utilization-factor numerical parameter base value.
        tau_h_0_h: Heating reference time constant.
        a_c_0: Cooling utilization-factor numerical parameter base value.
        tau_c_0_h: Cooling reference time constant.
        intermittent_cooling_reduction_factor: Monthly cooling intermittency reduction factors.
        operation_mode_by_month: Explicit monthly operation-mode labels.
        has_long_unoccupied_period_by_month: Boolean branch selectors for future long-unoccupied-period integration.
        traceability: Traceability record for the preprocessor source.

    Validation:
        Branch selectors are explicit; v0.95 facade stub blocks automatic long-unoccupied-period numerical execution.

    Used by:
        monthly_wrapper.py, monthly_intermittency.py, and monthly_solver_facade_stub.py.
    """

    contract_id: str
    source_standard: str
    month_count: int
    a_h_0: tuple[float, ...]
    tau_h_0_h: tuple[float, ...]
    a_c_0: tuple[float, ...]
    tau_c_0_h: tuple[float, ...]
    intermittent_cooling_reduction_factor: tuple[float, ...]
    operation_mode_by_month: tuple[str, ...]
    has_long_unoccupied_period_by_month: tuple[bool, ...]
    traceability: PreprocessorTraceabilityReference


@dataclass(frozen=True)
class MonthlySolverInputContract:
    """
    Summary:
        Aggregate public API object for the ISO 52016-1 monthly method facade.

    Standard reference:
        ISO 52016-1:2017 Clause 6.6 monthly calculation method.

    Fields:
        case_id: Unique monthly solver case identifier.
        zone_id: Thermal zone identifier.
        climate_and_solar: Monthly climate and solar contract.
        use_profile: Monthly use-profile contract.
        element_thermal_properties: Monthly opaque/transmission/heat-capacity contract.
        ground_boundary: Monthly aggregate ground-boundary contract.
        transparent_element_properties: Monthly transparent/solar-gain contract.
        control: Monthly operation and utilization-factor control contract.

    Validation:
        All contract blocks must use 12 months, the same zone identity, and explicit traceability before future numerical execution.

    Used by:
        monthly_solver_facade_stub.py and future Clause 6.6 solver facade.
    """

    case_id: str
    zone_id: str
    climate_and_solar: MonthlyClimateAndSolarContract
    use_profile: MonthlyUseProfileContract
    element_thermal_properties: MonthlyElementThermalPropertiesContract
    ground_boundary: MonthlyGroundBoundaryContract
    transparent_element_properties: MonthlyTransparentElementContract
    control: MonthlyControlContract


@dataclass(frozen=True)
class MonthlySolverResultContract:
    """
    Summary:
        Public API object for future ISO 52016-1 monthly method outputs.

    Standard reference:
        ISO 52016-1:2017 Clauses 6.6.4 and 7.1 calculation reporting.

    Fields:
        contract_id: Unique result contract identifier.
        source_standard: ISO 52016-1 package identifier.
        monthly_heating_need_kwh: Monthly positive heating energy needs.
        monthly_cooling_need_kwh: Monthly positive cooling energy needs.
        annual_summary: Annual positive heating/cooling summary.
        traceability: Traceability record for solver execution.

    Validation:
        Monthly result arrays must contain 12 records; annual values must equal the monthly sums within the selected tolerance.

    Used by:
        Future monthly_solver_facade.py, report writers, and validation comparison modules.
    """

    contract_id: str
    source_standard: str
    monthly_heating_need_kwh: tuple[float, ...]
    monthly_cooling_need_kwh: tuple[float, ...]
    annual_summary: dict[str, float]
    traceability: PreprocessorTraceabilityReference


def _package_root() -> Path:
    return Path(__file__).resolve().parents[1]


def _load_json(path: Path) -> Any:
    return json.loads(path.read_text(encoding="utf-8"))


def _traceability_from_mapping(raw: dict[str, Any]) -> PreprocessorTraceabilityReference:
    return PreprocessorTraceabilityReference(
        source_package=str(raw["source_package"]),
        source_standard=str(raw["source_standard"]),
        source_version=str(raw["source_version"]),
        validation_status=str(raw["validation_status"]),
        audit_reference=str(raw["audit_reference"]),
        notes=str(raw.get("notes", "")),
    )


def _tuple_float(values: Any, name: str, expected_length: int = 12) -> tuple[float, ...]:
    if not isinstance(values, (list, tuple)):
        raise ValueError(f"{name} must be a list or tuple")
    result = tuple(float(value) for value in values)
    if len(result) != expected_length:
        raise ValueError(f"{name} must contain {expected_length} values")
    return result


def _tuple_bool(values: Any, name: str, expected_length: int = 12) -> tuple[bool, ...]:
    if not isinstance(values, (list, tuple)):
        raise ValueError(f"{name} must be a list or tuple")
    result = tuple(bool(value) for value in values)
    if len(result) != expected_length:
        raise ValueError(f"{name} must contain {expected_length} values")
    return result


def _tuple_str(values: Any, name: str, expected_length: int = 12) -> tuple[str, ...]:
    if not isinstance(values, (list, tuple)):
        raise ValueError(f"{name} must be a list or tuple")
    result = tuple(str(value) for value in values)
    if len(result) != expected_length:
        raise ValueError(f"{name} must contain {expected_length} values")
    return result


def _dict_tuple_float(values: Any, name: str, expected_length: int = 12) -> dict[str, tuple[float, ...]]:
    if not isinstance(values, dict):
        raise ValueError(f"{name} must be a mapping")
    return {str(key): _tuple_float(value, f"{name}.{key}", expected_length) for key, value in values.items()}


def load_monthly_preprocessor_contract_schema_hardening_v0_95(data_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Load v0.95 monthly preprocessor-contract schema and facade-stub metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method and 7.1 reporting interface
        Annex: E-G where monthly transparent/adaptive handoffs can influence solar gains
        Equation/Table: Interface metadata, not a normative equation
        Audit ID: ISO52016_PROC_V095_MONTHLY_CONTRACT_DATA
        Normative status: software interface scaffold

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional data directory containing the v0.95 metadata file.
            Valid range: Existing package data directory or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata with explicit nested field units
        Meaning: Monthly contract block manifest, schema file list, public API objects, facade-stub claim gates, and roadmap.

    Assumptions:
        - Monthly inputs are supplied by validated preprocessors or workbook extractors.
        - The v0.95 facade remains a stub and does not claim raw-input numeric validation.

    Sign convention:
        - Heating and cooling energy needs are positive outputs; heat-transfer terms preserve Clause 6.6 helper sign conventions.

    Unit convention:
        - Monthly energies are kWh, heat-transfer coefficients are W/K, heat capacities are J/K, temperatures are °C, and durations are h.

    Applicability:
        - Use before implementing a full monthly raw-input facade or connecting external monthly preprocessors.

    Limitations:
        - Does not execute the monthly numerical method from raw workbook inputs.
        - Does not resolve long-unoccupied-period branch execution.
        - Does not replace the v0.88 cached-workbook monthly validation.

    Raises:
        FileNotFoundError: If the data file is missing.
        json.JSONDecodeError: If the data file is malformed.

    Examples:
        >>> data = load_monthly_preprocessor_contract_schema_hardening_v0_95()
        >>> data['claim_gates']['monthly_contract_schemas_available']
        True

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_contracts_and_facade_stub.py::test_v095_metadata_loads
        Validation cases:
            - monthly_contract_schema_hardening_v0_95

    Implementation notes:
        - The loader is dependency-free and intentionally does not import external preprocessor packages.
    """
    data_path = (Path(data_dir) if data_dir is not None else _package_root() / "data") / DATA_FILE_NAME
    return _load_json(data_path)


def list_monthly_contract_blocks_v0_95(data_dir: str | Path | None = None) -> list[dict[str, Any]]:
    """
    Summary:
        List the monthly preprocessor contract blocks introduced for v0.95.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method
        Annex: E-G for monthly transparent-element and shading inputs where applicable
        Equation/Table: Contract manifest, not a normative equation
        Audit ID: ISO52016_PROC_V095_MONTHLY_CONTRACT_BLOCK_LIST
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
        Unit: dimensionless records with explicit unit metadata
        Meaning: Monthly contract blocks, expected preprocessors, target schemas, and target code areas.

    Assumptions:
        - The manifest is the authoritative list for monthly preprocessor handoff planning in v0.95.

    Sign convention:
        - Each row records its own sign convention field.

    Unit convention:
        - Each row records required units for its fields.

    Applicability:
        - Use for integration planning and adapter generation.

    Limitations:
        - Does not validate an actual contract bundle.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is malformed.

    Examples:
        >>> blocks = list_monthly_contract_blocks_v0_95()
        >>> any(row['contract_block'] == 'monthly_climate_and_solar' for row in blocks)
        True

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_contracts_and_facade_stub.py::test_monthly_contract_blocks_cover_required_sources
        Validation cases:
            - monthly_contract_schema_hardening_v0_95

    Implementation notes:
        - The ordering follows the data-file integration_order list.
    """
    return list(load_monthly_preprocessor_contract_schema_hardening_v0_95(data_dir)["contract_blocks"])


def load_monthly_preprocessor_contract_example_v0_95(package_root: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Load the v0.95 monthly preprocessor contract example bundle.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method input organization
        Annex: E-G where monthly solar and transparent-element routes depend on external product data
        Equation/Table: Example input bundle, not a normative equation
        Audit ID: ISO52016_PROC_V095_MONTHLY_EXAMPLE_LOAD
        Normative status: software example loader

    Parameters:
        package_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package root containing the examples directory.
            Valid range: Existing package root or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit contract units
        Meaning: Example monthly contract bundle with all required v0.95 monthly blocks.

    Assumptions:
        - The example is a smoke example and not a BESTEST validation case.

    Sign convention:
        - Heating and cooling monthly energy needs are positive when produced by a future solver result.

    Unit convention:
        - Units are encoded in field names and contract metadata.

    Applicability:
        - Use for facade-stub smoke tests and adapter development.

    Limitations:
        - Does not execute the monthly method numerically.
        - Does not represent a validated building.

    Raises:
        FileNotFoundError: If the example file is missing.
        json.JSONDecodeError: If the example file is malformed.

    Examples:
        >>> example = load_monthly_preprocessor_contract_example_v0_95()
        >>> example['case_id']
        'monthly_preprocessor_contract_example_v095'

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_contracts_and_facade_stub.py::test_v095_example_loads
        Validation cases:
            - monthly_contract_example_v0_95

    Implementation notes:
        - The example deliberately includes 12 months and all monthly contract blocks.
    """
    root = Path(package_root) if package_root is not None else _package_root()
    return _load_json(root / "examples" / EXAMPLE_FILE_NAME)


def build_monthly_solver_input_contract_from_example_v0_95(example: dict[str, Any] | None = None) -> MonthlySolverInputContract:
    """
    Summary:
        Convert the v0.95 monthly example bundle into typed monthly public API contract objects.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method input organization
        Annex: E-G where transparent and adaptive properties affect monthly solar inputs
        Equation/Table: API assembly routine, not a normative equation
        Audit ID: ISO52016_PROC_V095_MONTHLY_SOLVER_INPUT_ASSEMBLY
        Normative status: software API assembly scaffold

    Parameters:
        example:
            Type: dict[str, Any] | None
            Unit: mixed explicit contract units
            Meaning: Optional loaded monthly contract example; if None, the package example is loaded.
            Valid range: Dictionary containing all v0.95 monthly contract blocks or None.
            Source: caller or package example

    Returns:
        Type: standard_core.monthly_preprocessor_contracts.MonthlySolverInputContract
        Unit: mixed explicit contract units
        Meaning: Typed aggregate monthly solver input object ready for facade-stub validation.

    Assumptions:
        - The input example uses v0.95 field names and 12-month arrays.
        - Tuple conversion is sufficient for immutable public API transfer.

    Sign convention:
        - Signed heat-transfer terms are preserved exactly as supplied.

    Unit convention:
        - Input units are encoded in field names and are not inferred.

    Applicability:
        - Use for facade-stub development and external adapter tests.

    Limitations:
        - Does not execute the monthly numerical method.
        - Does not derive preprocessor outputs from raw workbook sheets.

    Raises:
        KeyError: If required contract blocks are missing.
        ValueError: If required arrays do not contain 12 months.

    Examples:
        >>> contract = build_monthly_solver_input_contract_from_example_v0_95()
        >>> contract.climate_and_solar.month_count
        12

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_contracts_and_facade_stub.py::test_build_monthly_solver_input_contract_from_example
        Validation cases:
            - monthly_contract_example_v0_95

    Implementation notes:
        - The function intentionally does not import or execute external preprocessor packages.
    """
    raw = example or load_monthly_preprocessor_contract_example_v0_95()
    month_count = int(raw.get("month_count", 12))
    if month_count != 12:
        raise ValueError("v0.95 monthly facade requires 12 monthly records")

    climate = raw["monthly_climate_and_solar"]
    use = raw["monthly_use_profile"]
    elements = raw["monthly_element_thermal_properties"]
    ground = raw["monthly_ground_boundary"]
    transparent = raw["monthly_transparent_element_properties"]
    control = raw["monthly_control"]

    return MonthlySolverInputContract(
        case_id=str(raw["case_id"]),
        zone_id=str(raw["zone_id"]),
        climate_and_solar=MonthlyClimateAndSolarContract(
            contract_id=str(climate["contract_id"]),
            source_standard=str(climate["source_standard"]),
            month_count=month_count,
            month_durations_h=_tuple_float(climate["month_durations_h"], "monthly_climate_and_solar.month_durations_h"),
            monthly_external_air_temperature_c=_tuple_float(climate["monthly_external_air_temperature_c"], "monthly_climate_and_solar.monthly_external_air_temperature_c"),
            annual_external_air_temperature_c=float(climate["annual_external_air_temperature_c"]),
            monthly_solar_irradiation_by_orientation_kwh_m2=_dict_tuple_float(climate["monthly_solar_irradiation_by_orientation_kwh_m2"], "monthly_climate_and_solar.monthly_solar_irradiation_by_orientation_kwh_m2"),
            traceability=_traceability_from_mapping(climate["traceability"]),
        ),
        use_profile=MonthlyUseProfileContract(
            contract_id=str(use["contract_id"]),
            source_standard=str(use["source_standard"]),
            month_count=month_count,
            calculation_temperature_heating_c=_tuple_float(use["calculation_temperature_heating_c"], "monthly_use_profile.calculation_temperature_heating_c"),
            calculation_temperature_cooling_c=_tuple_float(use["calculation_temperature_cooling_c"], "monthly_use_profile.calculation_temperature_cooling_c"),
            internal_heat_gains_heating_kwh=_tuple_float(use["internal_heat_gains_heating_kwh"], "monthly_use_profile.internal_heat_gains_heating_kwh"),
            internal_heat_gains_cooling_kwh=_tuple_float(use["internal_heat_gains_cooling_kwh"], "monthly_use_profile.internal_heat_gains_cooling_kwh"),
            ventilation_heat_transfer_heating_kwh=_tuple_float(use["ventilation_heat_transfer_heating_kwh"], "monthly_use_profile.ventilation_heat_transfer_heating_kwh"),
            ventilation_heat_transfer_cooling_kwh=_tuple_float(use["ventilation_heat_transfer_cooling_kwh"], "monthly_use_profile.ventilation_heat_transfer_cooling_kwh"),
            ventilation_heat_transfer_coefficient_heating_w_k=_tuple_float(use["ventilation_heat_transfer_coefficient_heating_w_k"], "monthly_use_profile.ventilation_heat_transfer_coefficient_heating_w_k"),
            ventilation_heat_transfer_coefficient_cooling_w_k=_tuple_float(use["ventilation_heat_transfer_coefficient_cooling_w_k"], "monthly_use_profile.ventilation_heat_transfer_coefficient_cooling_w_k"),
            traceability=_traceability_from_mapping(use["traceability"]),
        ),
        element_thermal_properties=MonthlyElementThermalPropertiesContract(
            contract_id=str(elements["contract_id"]),
            source_standard=str(elements["source_standard"]),
            month_count=month_count,
            useful_floor_area_m2=float(elements["useful_floor_area_m2"]),
            transmission_heat_transfer_heating_kwh=_tuple_float(elements["transmission_heat_transfer_heating_kwh"], "monthly_element_thermal_properties.transmission_heat_transfer_heating_kwh"),
            transmission_heat_transfer_cooling_kwh=_tuple_float(elements["transmission_heat_transfer_cooling_kwh"], "monthly_element_thermal_properties.transmission_heat_transfer_cooling_kwh"),
            transmission_coefficient_excluding_ground_heating_w_k=_tuple_float(elements["transmission_coefficient_excluding_ground_heating_w_k"], "monthly_element_thermal_properties.transmission_coefficient_excluding_ground_heating_w_k"),
            transmission_coefficient_excluding_ground_cooling_w_k=_tuple_float(elements["transmission_coefficient_excluding_ground_cooling_w_k"], "monthly_element_thermal_properties.transmission_coefficient_excluding_ground_cooling_w_k"),
            internal_effective_heat_capacity_j_k=_tuple_float(elements["internal_effective_heat_capacity_j_k"], "monthly_element_thermal_properties.internal_effective_heat_capacity_j_k"),
            traceability=_traceability_from_mapping(elements["traceability"]),
        ),
        ground_boundary=MonthlyGroundBoundaryContract(
            contract_id=str(ground["contract_id"]),
            source_standard=str(ground["source_standard"]),
            month_count=month_count,
            heating_ground_heat_transfer_adjusted_w_k=_tuple_float(ground["heating_ground_heat_transfer_adjusted_w_k"], "monthly_ground_boundary.heating_ground_heat_transfer_adjusted_w_k"),
            cooling_ground_heat_transfer_adjusted_w_k=_tuple_float(ground["cooling_ground_heat_transfer_adjusted_w_k"], "monthly_ground_boundary.cooling_ground_heat_transfer_adjusted_w_k"),
            ground_heat_transfer_coefficient_w_k=_tuple_float(ground["ground_heat_transfer_coefficient_w_k"], "monthly_ground_boundary.ground_heat_transfer_coefficient_w_k"),
            traceability=_traceability_from_mapping(ground["traceability"]),
        ),
        transparent_element_properties=MonthlyTransparentElementContract(
            contract_id=str(transparent["contract_id"]),
            source_standard=str(transparent["source_standard"]),
            month_count=month_count,
            solar_heat_gains_heating_kwh=_tuple_float(transparent["solar_heat_gains_heating_kwh"], "monthly_transparent_element_properties.solar_heat_gains_heating_kwh"),
            solar_heat_gains_cooling_kwh=_tuple_float(transparent["solar_heat_gains_cooling_kwh"], "monthly_transparent_element_properties.solar_heat_gains_cooling_kwh"),
            transparent_elements=tuple(dict(item) for item in transparent.get("transparent_elements", [])),
            traceability=_traceability_from_mapping(transparent["traceability"]),
        ),
        control=MonthlyControlContract(
            contract_id=str(control["contract_id"]),
            source_standard=str(control["source_standard"]),
            month_count=month_count,
            a_h_0=_tuple_float(control["a_h_0"], "monthly_control.a_h_0"),
            tau_h_0_h=_tuple_float(control["tau_h_0_h"], "monthly_control.tau_h_0_h"),
            a_c_0=_tuple_float(control["a_c_0"], "monthly_control.a_c_0"),
            tau_c_0_h=_tuple_float(control["tau_c_0_h"], "monthly_control.tau_c_0_h"),
            intermittent_cooling_reduction_factor=_tuple_float(control["intermittent_cooling_reduction_factor"], "monthly_control.intermittent_cooling_reduction_factor"),
            operation_mode_by_month=_tuple_str(control["operation_mode_by_month"], "monthly_control.operation_mode_by_month"),
            has_long_unoccupied_period_by_month=_tuple_bool(control["has_long_unoccupied_period_by_month"], "monthly_control.has_long_unoccupied_period_by_month"),
            traceability=_traceability_from_mapping(control["traceability"]),
        ),
    )


def validate_monthly_solver_input_contract_v0_95(contract: MonthlySolverInputContract) -> dict[str, Any]:
    """
    Summary:
        Validate structural readiness of a v0.95 monthly solver input contract.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method input preconditions
        Annex: E-G where transparent/adaptive monthly inputs are supplied by preprocessors
        Equation/Table: Structural validation, not a normative equation
        Audit ID: ISO52016_PROC_V095_MONTHLY_CONTRACT_VALIDATION
        Normative status: software quality gate

    Parameters:
        contract:
            Type: MonthlySolverInputContract
            Unit: mixed explicit contract units
            Meaning: Typed aggregate contract to validate before future monthly numerical execution.
            Valid range: All child contracts must have month_count equal to 12 and explicit traceability.
            Source: v0.95 monthly contract builder or external integration adapter

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless validation status
        Meaning: Structural validation result with facade-readiness claim gates.

    Assumptions:
        - Numerical preprocessing has already been performed upstream.
        - The validation does not derive missing monthly values.

    Sign convention:
        - Signed heat-transfer arrays are structurally accepted and not re-signed here.

    Unit convention:
        - Units are validated by field identity rather than dimensional analysis in v0.95.

    Applicability:
        - Use before invoking the monthly facade stub or future monthly solver facade.

    Limitations:
        - Does not perform JSON Schema validation with an external validator.
        - Does not check numerical equality against Excel workbooks.

    Raises:
        ValueError: If zone id, month count, month duration, or operation-mode conditions are invalid.

    Examples:
        >>> c = build_monthly_solver_input_contract_from_example_v0_95()
        >>> validate_monthly_solver_input_contract_v0_95(c)['status']
        'monthly_solver_input_contract_structurally_ready_for_facade_stub'

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_contracts_and_facade_stub.py::test_validate_monthly_solver_input_contract
        Validation cases:
            - monthly_contract_example_v0_95

    Implementation notes:
        - Long-unoccupied months are intentionally blocked from numerical execution in v0.95.
    """
    if not contract.zone_id:
        raise ValueError("contract.zone_id must be non-empty")
    block_counts = {
        "climate_and_solar": contract.climate_and_solar.month_count,
        "use_profile": contract.use_profile.month_count,
        "element_thermal_properties": contract.element_thermal_properties.month_count,
        "ground_boundary": contract.ground_boundary.month_count,
        "transparent_element_properties": contract.transparent_element_properties.month_count,
        "control": contract.control.month_count,
    }
    if set(block_counts.values()) != {12}:
        raise ValueError(f"all monthly blocks must have month_count 12: {block_counts}")
    if len(contract.climate_and_solar.month_durations_h) != 12 or any(value <= 0 for value in contract.climate_and_solar.month_durations_h):
        raise ValueError("month_durations_h must contain 12 positive values")
    if any(contract.control.has_long_unoccupied_period_by_month):
        return {
            "status": "monthly_solver_input_contract_structurally_ready_but_long_unoccupied_numeric_branch_blocked_v0_95",
            "month_count": 12,
            "zone_id": contract.zone_id,
            "numeric_execution_allowed": False,
            "blocked_reason": "long_unoccupied_period_branch_not_connected_to_facade_in_v0_95",
        }
    return {
        "status": "monthly_solver_input_contract_structurally_ready_for_facade_stub",
        "month_count": 12,
        "zone_id": contract.zone_id,
        "numeric_execution_allowed": False,
        "blocked_reason": "v0.95_facade_stub_does_not_execute_monthly_method",
    }


def summarize_monthly_preprocessor_contract_schema_hardening_v0_95() -> dict[str, Any]:
    """
    Summary:
        Summarize v0.95 monthly preprocessor-contract schemas, public API objects, and facade-stub status.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method and package reporting Clause 7.1
        Annex: E-G for external transparent/shading product-property inputs
        Equation/Table: Summary report, not a normative equation
        Audit ID: ISO52016_PROC_V095_MONTHLY_CONTRACT_SUMMARY
        Normative status: software audit/reporting support

    Parameters:
        None:
            Type: None
            Unit: not applicable
            Meaning: The function loads package data from the default data directory.
            Valid range: Not applicable.
            Source: package metadata

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless summary with explicit nested units
        Meaning: Summary of contract blocks, claim gates, example validation, and implementation status.

    Assumptions:
        - The package data file and example file are present.
        - The summary should be conservative and must not claim raw monthly numerical validation.

    Sign convention:
        - Sign conventions are copied from contract metadata.

    Unit convention:
        - Units are copied from contract metadata and schema file names.

    Applicability:
        - Use in main.py and final audit integration.

    Limitations:
        - Does not run monthly equations.
        - Does not validate against xlsm workbooks.

    Raises:
        FileNotFoundError: If required data or example files are missing.
        ValueError: If the example is structurally invalid.

    Examples:
        >>> summary = summarize_monthly_preprocessor_contract_schema_hardening_v0_95()
        >>> summary['claim_gates']['monthly_facade_stub_available']
        True

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_contracts_and_facade_stub.py::test_summary_reports_stub_not_numeric_execution
        Validation cases:
            - monthly_contract_schema_hardening_v0_95

    Implementation notes:
        - The summary intentionally distinguishes facade availability from numerical validation.
    """
    data = load_monthly_preprocessor_contract_schema_hardening_v0_95()
    contract = build_monthly_solver_input_contract_from_example_v0_95()
    validation = validate_monthly_solver_input_contract_v0_95(contract)
    return {
        "audit_id": data["audit_id"],
        "package_version": data["package_version"],
        "status": "monthly_contract_schemas_and_facade_stub_available_no_numeric_monthly_raw_input_claim",
        "contract_blocks": data["contract_blocks"],
        "schema_files": data["schema_files"],
        "public_api_objects": data["public_api_objects"],
        "claim_gates": data["claim_gates"],
        "example_validation": validation,
        "next_steps": data["next_steps"],
    }


def write_monthly_preprocessor_contract_schema_hardening_report_files(reports_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Write v0.95 monthly preprocessor-contract schema and facade-stub reports.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method and 7.1 reporting
        Annex: E-G where monthly transparent and shading preprocessor inputs apply
        Equation/Table: Report writer, not a normative equation
        Audit ID: ISO52016_PROC_V095_MONTHLY_CONTRACT_REPORT_WRITER
        Normative status: software audit/reporting support

    Parameters:
        reports_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional reports directory; defaults to package reports directory.
            Valid range: Existing or creatable directory path or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless summary with explicit nested units
        Meaning: The summary dictionary written to JSON and Markdown report files.

    Assumptions:
        - The caller has write permissions for the reports directory.
        - Report writing must not change calculation results.

    Sign convention:
        - Not applicable to report writing.

    Unit convention:
        - Units are preserved from metadata and example files.

    Applicability:
        - Use in main.py, package generation, and release audits.

    Limitations:
        - Writing the report does not validate external monthly preprocessors numerically.

    Raises:
        OSError: If report files cannot be written.
        FileNotFoundError: If package metadata files are missing.

    Examples:
        >>> summary = write_monthly_preprocessor_contract_schema_hardening_report_files()
        >>> summary['package_version'].startswith('v0.95')
        True

    Tests:
        Unit tests:
            - tests/test_monthly_preprocessor_contracts_and_facade_stub.py::test_report_writer_creates_files
        Validation cases:
            - monthly_contract_schema_hardening_v0_95

    Implementation notes:
        - JSON and Markdown report names are stable for downstream tooling.
    """
    summary = summarize_monthly_preprocessor_contract_schema_hardening_v0_95()
    out_dir = Path(reports_dir) if reports_dir is not None else _package_root() / "reports"
    out_dir.mkdir(parents=True, exist_ok=True)
    json_path = out_dir / "monthly_preprocessor_contract_schema_hardening_v0_95.json"
    md_path = out_dir / "monthly_preprocessor_contract_schema_hardening_v0_95.md"
    json_path.write_text(json.dumps(summary, indent=2, ensure_ascii=False), encoding="utf-8")
    lines = [
        "# v0.95 monthly preprocessor contract schemas and facade stub",
        "",
        f"Status: `{summary['status']}`",
        "",
        "## Contract blocks",
        "",
    ]
    for block in summary["contract_blocks"]:
        lines.append(f"- `{block['contract_block']}` → {block['expected_preprocessor']} → `{block['target_schema']}`")
    lines.extend([
        "",
        "## Claim gates",
        "",
    ])
    for key, value in summary["claim_gates"].items():
        lines.append(f"- `{key}` = `{value}`")
    lines.extend([
        "",
        "## Facade status",
        "",
        f"- Example validation: `{summary['example_validation']['status']}`",
        f"- Numeric execution allowed: `{summary['example_validation']['numeric_execution_allowed']}`",
        "",
        "## Next steps",
        "",
    ])
    for item in summary["next_steps"]:
        lines.append(f"- {item}")
    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return summary
