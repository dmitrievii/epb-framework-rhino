"""Hourly ventilation heat-transfer and supply-temperature helpers for ISO 52016-1 Clause 6.5.10."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Iterable

DEFAULT_AIR_DENSITY_KG_M3 = 1.204
DEFAULT_SPECIFIC_HEAT_AIR_J_KGK = 1006.0


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6510_hourly_ventilation_heat_transfer_supply_temperature.json"


def _as_float(value: float, name: str) -> float:
    try:
        return float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc


def _as_non_negative_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _as_positive_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number <= 0.0:
        raise ValueError(f"{name} must be greater than zero")
    return number


def _as_fraction(value: float, name: str) -> float:
    number = _as_float(value, name)
    if not 0.0 <= number <= 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def _as_sequence(values: Iterable[float], name: str) -> list[float]:
    if isinstance(values, (str, bytes)):
        raise ValueError(f"{name} must be a sequence of numbers, not a string")
    try:
        return [_as_float(value, f"{name}[{index}]") for index, value in enumerate(values)]
    except TypeError as exc:
        raise ValueError(f"{name} must be an iterable sequence of numbers") from exc


def load_hourly_ventilation_metadata() -> dict[str, Any]:
    """
    Summary:
        Load traceability metadata for Clause 6.5.10 hourly ventilation heat-transfer helpers.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.10
        Annex: None
        Equation/Table: Equations (61) and (62), supply-temperature procedure
        Audit ID: ISO52016_CLAUSE_6510_METADATA
        Normative status: normative equations and procedure text

    Mathematical form:
        Read-only metadata lookup; no heat-transfer calculation is performed.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package data file

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata
        Meaning: Metadata describing implemented Clause 6.5.10 helper equations and limitations.

    Assumptions:
        - The package data file is distributed with the generated package.
        - Metadata are short traceability descriptions and do not reproduce copyrighted standard text.

    Sign convention:
        - Not applicable; this function only loads metadata.

    Unit convention:
        - Units are stored as strings in the metadata file.

    Applicability:
        - Applies to audit/reporting uses of the v0.32 Clause 6.5.10 helper layer.

    Limitations:
        - Does not validate completeness against the full standard.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is not valid JSON.

    Examples:
        >>> load_hourly_ventilation_metadata()["clause"]
        '6.5.10'

    Tests:
        Unit tests:
            - tests/test_hourly_ventilation.py::test_metadata_loads
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))


def air_heat_capacity_per_volume_j_m3k(
    air_density_kg_m3: float = DEFAULT_AIR_DENSITY_KG_M3,
    specific_heat_air_j_kgk: float = DEFAULT_SPECIFIC_HEAT_AIR_J_KGK,
) -> float:
    """
    Summary:
        Calculate the volumetric heat capacity of air used by the hourly ventilation heat-transfer equation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.10.1 with constants from 6.3.6
        Annex: None
        Equation/Table: Equation (61) variable product; Table 20 constants
        Audit ID: ISO52016_PROC_6510_AIR_HEAT_CAPACITY_VOLUME
        Normative status: helper derived from normative equation variables and normative constants

    Mathematical form:
        ρ_a · c_a.

    Parameters:
        air_density_kg_m3:
            Type: float
            Unit: kg/m³
            Meaning: Air density used in the ventilation heat-transfer coefficient.
            Valid range: > 0 kg/m³
            Source: Table 20 or explicit altitude-adjusted input
        specific_heat_air_j_kgk:
            Type: float
            Unit: J/(kg·K)
            Meaning: Specific heat of air at constant pressure.
            Valid range: > 0 J/(kg·K)
            Source: Table 20 or explicit input

    Returns:
        Type: float
        Unit: J/(m³·K)
        Meaning: Heat capacity of air per volume.

    Assumptions:
        - The supplied density and specific heat are already selected explicitly by the caller.
        - No temperature-dependent density correction is applied silently.

    Sign convention:
        - The returned coefficient is positive; heat-flow sign is handled by balance equations.

    Unit convention:
        - Density is kg/m³; specific heat is J/(kg·K); result is J/(m³·K).

    Applicability:
        - Applies to Clause 6.5.10.1 ventilation heat-transfer coefficient calculations.

    Limitations:
        - Does not calculate altitude-adjusted air density; use the existing Table 20 utility for that.

    Raises:
        ValueError: If density or specific heat is not positive.

    Examples:
        >>> round(air_heat_capacity_per_volume_j_m3k(), 3)
        1211.224

    Tests:
        Unit tests:
            - tests/test_hourly_ventilation.py::test_air_heat_capacity_per_volume_default_values
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    density = _as_positive_float(air_density_kg_m3, "air_density_kg_m3")
    specific_heat = _as_positive_float(specific_heat_air_j_kgk, "specific_heat_air_j_kgk")
    return density * specific_heat


def ventilation_heat_transfer_coefficient_61_w_k(
    air_volume_flow_rate_m3_s: float,
    air_density_kg_m3: float = DEFAULT_AIR_DENSITY_KG_M3,
    specific_heat_air_j_kgk: float = DEFAULT_SPECIFIC_HEAT_AIR_J_KGK,
) -> float:
    """
    Summary:
        Calculate the hourly ventilation heat-transfer coefficient for one air-flow element.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.10.1
        Annex: None
        Equation/Table: Equation (61)
        Audit ID: ISO52016_EQ_61
        Normative status: normative

    Mathematical form:
        H_ve,k,t = ρ_a · c_a · q_V,k,t.

    Parameters:
        air_volume_flow_rate_m3_s:
            Type: float
            Unit: m³/s
            Meaning: Hourly air volume flow rate of air-flow element k entering the zone.
            Valid range: >= 0 m³/s
            Source: EPB module M5-5 or explicit input
        air_density_kg_m3:
            Type: float
            Unit: kg/m³
            Meaning: Air density used in the coefficient.
            Valid range: > 0 kg/m³
            Source: Table 20 or explicit input
        specific_heat_air_j_kgk:
            Type: float
            Unit: J/(kg·K)
            Meaning: Specific heat of air at constant pressure.
            Valid range: > 0 J/(kg·K)
            Source: Table 20 or explicit input

    Returns:
        Type: float
        Unit: W/K
        Meaning: Heat-transfer coefficient by ventilation for the air-flow element.

    Assumptions:
        - Air-flow rate is already converted to m³/s.
        - The air-flow element enters the thermal zone and is represented independently.

    Sign convention:
        - The coefficient is non-negative; ventilation heat-flow sign is handled through the temperature difference.

    Unit convention:
        - m³/s multiplied by J/(m³·K) gives W/K.

    Applicability:
        - Applies to ventilation, infiltration, combustion air, passive duct ventilation, and other explicitly represented air-flow elements.

    Limitations:
        - Does not calculate air-flow rates from ventilation-system standards.
        - Does not apply heat recovery or supply-temperature corrections.

    Raises:
        ValueError: If airflow is negative or physical constants are not positive.

    Examples:
        >>> round(ventilation_heat_transfer_coefficient_61_w_k(0.1), 3)
        121.122

    Tests:
        Unit tests:
            - tests/test_hourly_ventilation.py::test_ventilation_heat_transfer_coefficient_61_normal
            - tests/test_hourly_ventilation.py::test_ventilation_heat_transfer_coefficient_61_zero_airflow
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    flow = _as_non_negative_float(air_volume_flow_rate_m3_s, "air_volume_flow_rate_m3_s")
    return air_heat_capacity_per_volume_j_m3k(air_density_kg_m3, specific_heat_air_j_kgk) * flow


def ventilation_heat_transfer_coefficient_internal_unconditioned_62_w_k(
    air_volume_flow_rate_m3_s: float,
    adjustment_factor_b_ztu: float,
    air_density_kg_m3: float = DEFAULT_AIR_DENSITY_KG_M3,
    specific_heat_air_j_kgk: float = DEFAULT_SPECIFIC_HEAT_AIR_J_KGK,
) -> float:
    """
    Summary:
        Calculate the hourly ventilation heat-transfer coefficient for airflow from an internal unconditioned zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.10.1
        Annex: None
        Equation/Table: Equation (62)
        Audit ID: ISO52016_EQ_62
        Normative status: normative

    Mathematical form:
        H_ve,k,t = b_ztu,m · ρ_a · c_a · q_V,k,t.

    Parameters:
        air_volume_flow_rate_m3_s:
            Type: float
            Unit: m³/s
            Meaning: Hourly air volume flow rate from the adjacent thermally unconditioned zone.
            Valid range: >= 0 m³/s
            Source: EPB module M5-5 or explicit input
        adjustment_factor_b_ztu:
            Type: float
            Unit: dimensionless
            Meaning: Monthly adjustment factor for the adjacent thermally unconditioned zone.
            Valid range: 0 to 1
            Source: Clause 6.4.5.4 or explicit input
        air_density_kg_m3:
            Type: float
            Unit: kg/m³
            Meaning: Air density used in the coefficient.
            Valid range: > 0 kg/m³
            Source: Table 20 or explicit input
        specific_heat_air_j_kgk:
            Type: float
            Unit: J/(kg·K)
            Meaning: Specific heat of air at constant pressure.
            Valid range: > 0 J/(kg·K)
            Source: Table 20 or explicit input

    Returns:
        Type: float
        Unit: W/K
        Meaning: Adjusted ventilation heat-transfer coefficient for Method 2 internal unconditioned-zone airflow.

    Assumptions:
        - Clause 6.4.5 Method 2 internal unconditioned-zone treatment has been explicitly selected.
        - The adjustment factor is supplied by an audited upstream calculation or explicit input.

    Sign convention:
        - The coefficient is non-negative; ventilation heat-flow sign is handled through the temperature difference.

    Unit convention:
        - m³/s multiplied by J/(m³·K) gives W/K; b_ztu,m is dimensionless.

    Applicability:
        - Applies only to airflow from an adjacent thermally unconditioned zone treated as internal-type Method 2.

    Limitations:
        - Does not calculate b_ztu,m; it must come from Clause 6.4.5.4 or explicit input.

    Raises:
        ValueError: If airflow is negative, b_ztu,m is outside 0..1, or physical constants are invalid.

    Examples:
        >>> round(ventilation_heat_transfer_coefficient_internal_unconditioned_62_w_k(0.1, 0.5), 3)
        60.561

    Tests:
        Unit tests:
            - tests/test_hourly_ventilation.py::test_ventilation_heat_transfer_coefficient_62_normal
            - tests/test_hourly_ventilation.py::test_ventilation_heat_transfer_coefficient_62_zero_adjustment
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    b_factor = _as_fraction(adjustment_factor_b_ztu, "adjustment_factor_b_ztu")
    return b_factor * ventilation_heat_transfer_coefficient_61_w_k(
        air_volume_flow_rate_m3_s,
        air_density_kg_m3,
        specific_heat_air_j_kgk,
    )


def total_ventilation_heat_transfer_coefficient_w_k(ventilation_heat_transfer_coefficients_w_k: Iterable[float]) -> float:
    """
    Summary:
        Sum hourly ventilation heat-transfer coefficients for multiple explicitly modelled air-flow elements.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.10.1
        Annex: None
        Equation/Table: Equation (61) repeated over air-flow elements
        Audit ID: ISO52016_PROC_6510_TOTAL_VENTILATION_COEFFICIENT
        Normative status: procedure helper based on normative equation inputs

    Mathematical form:
        H_ve,total,t = Σ_k H_ve,k,t.

    Parameters:
        ventilation_heat_transfer_coefficients_w_k:
            Type: Iterable[float]
            Unit: W/K
            Meaning: Heat-transfer coefficients for all air-flow elements entering the zone.
            Valid range: each value >= 0 W/K
            Source: Equation (61), Equation (62), or explicit input

    Returns:
        Type: float
        Unit: W/K
        Meaning: Sum of hourly ventilation heat-transfer coefficients.

    Assumptions:
        - Each coefficient has already been calculated on the same hourly time basis.
        - Air-flow elements are not duplicated.

    Sign convention:
        - Coefficients are non-negative; heat-flow sign is handled by the balance equations.

    Unit convention:
        - All inputs and returned value are W/K.

    Applicability:
        - Applies when assembling hourly zone-balance ventilation terms.

    Limitations:
        - Does not infer missing airflow elements.

    Raises:
        ValueError: If any coefficient is negative or input is not an iterable of numbers.

    Examples:
        >>> total_ventilation_heat_transfer_coefficient_w_k([10.0, 2.5])
        12.5

    Tests:
        Unit tests:
            - tests/test_hourly_ventilation.py::test_total_ventilation_heat_transfer_coefficient
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    coefficients = _as_sequence(ventilation_heat_transfer_coefficients_w_k, "ventilation_heat_transfer_coefficients_w_k")
    for index, coefficient in enumerate(coefficients):
        if coefficient < 0.0:
            raise ValueError(f"ventilation_heat_transfer_coefficients_w_k[{index}] must be greater than or equal to zero")
    return sum(coefficients)


def supply_temperature_exterior_c(external_air_temperature_c: float) -> float:
    """
    Summary:
        Select the supply temperature for outdoor-air ventilation or infiltration.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.10.2
        Annex: None
        Equation/Table: Supply-temperature procedure
        Audit ID: ISO52016_PROC_6510_SUPPLY_TEMPERATURE_EXTERIOR
        Normative status: normative procedure text

    Mathematical form:
        θ_sup,k,t = θ_e,t for ventilation including infiltration from the exterior.

    Parameters:
        external_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Outdoor air temperature at the hour.
            Valid range: numeric, typically -50 °C to +50 °C
            Source: EPB module M1-13 or explicit input

    Returns:
        Type: float
        Unit: °C
        Meaning: Supply temperature for an outdoor-air ventilation or infiltration air-flow element.

    Assumptions:
        - The air-flow element is untreated outdoor air.
        - Any heat recovery or pre-conditioning is not represented in this branch.

    Sign convention:
        - Temperature is expressed on the Celsius scale.

    Unit convention:
        - Input and output are °C; no conversion is performed.

    Applicability:
        - Applies to ventilation, including infiltration, from the exterior.

    Limitations:
        - Does not calculate the outdoor temperature from weather files.

    Raises:
        ValueError: If the temperature is not numeric.

    Examples:
        >>> supply_temperature_exterior_c(-5.0)
        -5.0

    Tests:
        Unit tests:
            - tests/test_hourly_ventilation.py::test_supply_temperature_exterior
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return _as_float(external_air_temperature_c, "external_air_temperature_c")


def supply_temperature_external_unconditioned_zone_c(unconditioned_zone_temperature_c: float) -> float:
    """
    Summary:
        Select the supply temperature for airflow from an external-type adjacent unconditioned zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.10.2
        Annex: None
        Equation/Table: Supply-temperature procedure
        Audit ID: ISO52016_PROC_6510_SUPPLY_TEMPERATURE_EXTERNAL_ZTU
        Normative status: normative procedure text

    Mathematical form:
        θ_sup,k,t = θ_ztu,k,t for airflow from an adjacent external-type thermally unconditioned zone.

    Parameters:
        unconditioned_zone_temperature_c:
            Type: float
            Unit: °C
            Meaning: Hourly temperature of the adjacent thermally unconditioned zone.
            Valid range: numeric
            Source: Clause 6.5.9 or explicit input

    Returns:
        Type: float
        Unit: °C
        Meaning: Supply temperature for an air-flow element from an external-type adjacent unconditioned zone.

    Assumptions:
        - The adjacent unconditioned zone is treated as external-type under Clause 6.4.5.1.
        - The unconditioned-zone temperature has already been calculated or supplied explicitly.

    Sign convention:
        - Temperature is expressed on the Celsius scale.

    Unit convention:
        - Input and output are °C; no conversion is performed.

    Applicability:
        - Applies to airflow from adjacent external-type thermally unconditioned zones.

    Limitations:
        - Does not calculate θ_ztu,k,t; use Clause 6.5.9 helpers for that.

    Raises:
        ValueError: If the temperature is not numeric.

    Examples:
        >>> supply_temperature_external_unconditioned_zone_c(12.0)
        12.0

    Tests:
        Unit tests:
            - tests/test_hourly_ventilation.py::test_supply_temperature_external_unconditioned_zone
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return _as_float(unconditioned_zone_temperature_c, "unconditioned_zone_temperature_c")


def select_supply_temperature_6_5_10_c(
    source_type: str,
    external_air_temperature_c: float | None = None,
    unconditioned_zone_temperature_c: float | None = None,
    system_supply_temperature_c: float | None = None,
) -> float:
    """
    Summary:
        Select the hourly supply-air temperature branch for a ventilation air-flow element.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.10.2
        Annex: None
        Equation/Table: Supply-temperature procedure
        Audit ID: ISO52016_PROC_6510_SUPPLY_TEMPERATURE_SELECTOR
        Normative status: normative procedure text with external-reference route

    Mathematical form:
        Select θ_e,t, θ_ztu,k,t, or explicit M5-6 system supply temperature according to air-flow source.

    Parameters:
        source_type:
            Type: str
            Unit: dimensionless identifier
            Meaning: Supply-temperature branch identifier.
            Valid range: exterior, external_unconditioned_zone, system_specific
            Source: case input
        external_air_temperature_c:
            Type: float | None
            Unit: °C
            Meaning: Outdoor air temperature for the exterior branch.
            Valid range: numeric when source_type is exterior
            Source: EPB module M1-13 or explicit input
        unconditioned_zone_temperature_c:
            Type: float | None
            Unit: °C
            Meaning: Adjacent unconditioned-zone temperature for the external_unconditioned_zone branch.
            Valid range: numeric when source_type is external_unconditioned_zone
            Source: Clause 6.5.9 or explicit input
        system_supply_temperature_c:
            Type: float | None
            Unit: °C
            Meaning: Explicit supply temperature for a ventilation system element with supply temperature different from outdoor air.
            Valid range: numeric when source_type is system_specific
            Source: EPB module M5-6 or explicit input

    Returns:
        Type: float
        Unit: °C
        Meaning: Selected supply temperature for the air-flow element.

    Assumptions:
        - The caller explicitly chooses one branch.
        - System-specific supply temperatures have already been obtained from the relevant upstream route.

    Sign convention:
        - Temperature is expressed on the Celsius scale.

    Unit convention:
        - All temperatures are °C.

    Applicability:
        - Applies to Clause 6.5.10.2 hourly ventilation supply-temperature selection.

    Limitations:
        - Does not calculate heat recovery, bypass, frost protection, fan heat, or duct heat leakage.

    Raises:
        ValueError: If source_type is unsupported or the required branch value is missing/non-numeric.

    Examples:
        >>> select_supply_temperature_6_5_10_c("exterior", external_air_temperature_c=5.0)
        5.0

    Tests:
        Unit tests:
            - tests/test_hourly_ventilation.py::test_select_supply_temperature_branches
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if source_type == "exterior":
        if external_air_temperature_c is None:
            raise ValueError("external_air_temperature_c is required for source_type='exterior'")
        return supply_temperature_exterior_c(external_air_temperature_c)
    if source_type == "external_unconditioned_zone":
        if unconditioned_zone_temperature_c is None:
            raise ValueError("unconditioned_zone_temperature_c is required for source_type='external_unconditioned_zone'")
        return supply_temperature_external_unconditioned_zone_c(unconditioned_zone_temperature_c)
    if source_type == "system_specific":
        if system_supply_temperature_c is None:
            raise ValueError("system_supply_temperature_c is required for source_type='system_specific'")
        return _as_float(system_supply_temperature_c, "system_supply_temperature_c")
    raise ValueError("source_type must be one of: exterior, external_unconditioned_zone, system_specific")


def adjacent_thermally_conditioned_airflow_policy(action: str) -> dict[str, Any]:
    """
    Summary:
        Classify how airflow from an adjacent thermally conditioned space is handled in the hourly method.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.10.3
        Annex: D when thermally coupled
        Equation/Table: Procedure text
        Audit ID: ISO52016_PROC_6510_ADJACENT_CONDITIONED_AIRFLOW_POLICY
        Normative status: normative procedure text

    Mathematical form:
        If adjacent zone is thermally coupled, use Annex D; otherwise ignore the adjacent-space airflow.

    Parameters:
        action:
            Type: str
            Unit: dimensionless identifier
            Meaning: Selected handling mode for adjacent thermally conditioned airflow.
            Valid range: thermally_coupled, not_thermally_coupled
            Source: case input and Clause 6.4.7 thermal-coupling selection

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless policy data
        Meaning: Policy classification indicating whether Annex D is required or airflow is ignored.

    Assumptions:
        - The adjacent space is thermally conditioned.
        - The thermal-coupling selection has already been made explicitly.

    Sign convention:
        - Not applicable; this is a policy helper.

    Unit convention:
        - Not applicable; returned values are labels and booleans.

    Applicability:
        - Applies to Clause 6.5.10.3 handling of heat transfer to adjacent thermally conditioned spaces.

    Limitations:
        - Does not execute Annex D or a coupled-zone solver.

    Raises:
        ValueError: If action is unsupported.

    Examples:
        >>> adjacent_thermally_conditioned_airflow_policy("not_thermally_coupled")["airflow_ignored"]
        True

    Tests:
        Unit tests:
            - tests/test_hourly_ventilation.py::test_adjacent_thermally_conditioned_airflow_policy
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if action == "thermally_coupled":
        return {
            "action": action,
            "annex_d_required": True,
            "airflow_ignored": False,
            "comments": "Thermally coupled adjacent conditioned-space airflow requires Annex D calculation rules.",
        }
    if action == "not_thermally_coupled":
        return {
            "action": action,
            "annex_d_required": False,
            "airflow_ignored": True,
            "comments": "Adjacent conditioned-space airflow is ignored when the coupled-zone option is not selected.",
        }
    raise ValueError("action must be thermally_coupled or not_thermally_coupled")


def supply_moisture_content_dependency_6_5_10() -> dict[str, Any]:
    """
    Summary:
        Report the unresolved supply-air moisture-content dependency associated with the Clause 6.5.10 title.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.10 title; detailed moisture balance handled in 6.5.14
        Annex: None
        Equation/Table: No separate Equation (61)-(62) moisture formula in Clause 6.5.10
        Audit ID: ISO52016_PROC_6510_SUPPLY_MOISTURE_DEPENDENCY
        Normative status: external reference / later-clause dependency

    Mathematical form:
        No calculation; return dependency classification for supply-air moisture content.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package metadata

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata
        Meaning: Dependency record stating that hourly moisture-content equations are deferred to Clause 6.5.14 and EPB M5/M6/M7 routes.

    Assumptions:
        - v0.32 is restricted to Clause 6.5.10 heat-transfer coefficient and supply-temperature helpers.
        - Moisture-content balance is not silently implemented from a later clause.

    Sign convention:
        - Not applicable; no moisture flow is calculated.

    Unit convention:
        - Moisture content is expected later in kg/kg dry air, but no value is calculated here.

    Applicability:
        - Applies to audit traceability when checking the Clause 6.5.10 title against implemented helpers.

    Limitations:
        - Does not calculate indoor moisture content, required supply moisture content, or latent loads.

    Raises:
        None: This function does not raise intentionally.

    Examples:
        >>> supply_moisture_content_dependency_6_5_10()["implementation_status"]
        'external_reference_required'

    Tests:
        Unit tests:
            - tests/test_hourly_ventilation.py::test_supply_moisture_dependency_is_explicit
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "implementation_status": "external_reference_required",
        "dependency": "Clause 6.5.14 moisture balance and relevant EPB M5/M6/M7 system routes",
        "expected_unit_later": "kg/kg dry air",
        "comments": "Clause 6.5.10 provides heat-transfer coefficient equations and supply-temperature routing. The moisture-content calculation is not implemented in this v0.32 helper layer.",
    }


def summarize_hourly_ventilation_heat_transfer_supply_moisture_6_5_10(input_data: dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run a Clause 6.5.10 hourly ventilation heat-transfer and supply-temperature precheck.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.10
        Annex: None
        Equation/Table: Equations (61) and (62), supply-temperature and adjacent-space procedures
        Audit ID: ISO52016_CLAUSE_6510_PRECHECK
        Normative status: procedure wrapper over implemented normative helpers

    Mathematical form:
        For each air-flow element, calculate H_ve,k,t by Equation (61) or (62), select θ_sup,k,t by source branch, then sum H_ve,k,t.

    Parameters:
        input_data:
            Type: dict[str, Any]
            Unit: mixed units
            Meaning: Case block containing air-flow elements and optional adjacent conditioned-space policy.
            Valid range: contains airflow_elements list; each element uses documented keys
            Source: user-facing JSON input

    Returns:
        Type: dict[str, Any]
        Unit: mixed units
        Meaning: Precheck output with per-element H_ve values, selected supply temperatures, total H_ve, and explicit moisture dependency.

    Assumptions:
        - Air-flow rates are already in m³/s.
        - Supply-temperature source branches are explicitly selected.
        - Any system-specific supply temperature is already calculated by an upstream route.

    Sign convention:
        - H_ve values are non-negative; supply temperatures are Celsius values.

    Unit convention:
        - Airflow: m³/s; heat-transfer coefficient: W/K; temperature: °C.

    Applicability:
        - Applies to v0.32 isolated Clause 6.5.10 prechecks before full hourly matrix assembly.

    Limitations:
        - Does not assemble the full hourly thermal balance.
        - Does not calculate moisture balance; dependency is reported explicitly.

    Raises:
        ValueError: If required air-flow element keys are missing or invalid.

    Examples:
        >>> result = summarize_hourly_ventilation_heat_transfer_supply_moisture_6_5_10({"airflow_elements": [{"air_volume_flow_rate_m3_s": 0.1, "source_type": "exterior", "external_air_temperature_c": 5.0}]})
        >>> round(result["total_ventilation_heat_transfer_coefficient_w_k"], 3)
        121.122

    Tests:
        Unit tests:
            - tests/test_hourly_ventilation.py::test_summarize_hourly_ventilation_precheck
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(input_data, dict):
        raise ValueError("input_data must be a dictionary")
    elements = input_data.get("airflow_elements")
    if not isinstance(elements, list) or not elements:
        raise ValueError("input_data.airflow_elements must be a non-empty list")

    air_density = _as_positive_float(input_data.get("air_density_kg_m3", DEFAULT_AIR_DENSITY_KG_M3), "air_density_kg_m3")
    specific_heat = _as_positive_float(input_data.get("specific_heat_air_j_kgk", DEFAULT_SPECIFIC_HEAT_AIR_J_KGK), "specific_heat_air_j_kgk")

    element_results: list[dict[str, Any]] = []
    coefficients: list[float] = []
    for index, element in enumerate(elements):
        if not isinstance(element, dict):
            raise ValueError(f"airflow_elements[{index}] must be a dictionary")
        flow = _as_non_negative_float(element.get("air_volume_flow_rate_m3_s"), f"airflow_elements[{index}].air_volume_flow_rate_m3_s")
        method = element.get("coefficient_method", "eq61")
        if method == "eq61":
            coefficient = ventilation_heat_transfer_coefficient_61_w_k(flow, air_density, specific_heat)
        elif method == "eq62_internal_unconditioned":
            coefficient = ventilation_heat_transfer_coefficient_internal_unconditioned_62_w_k(
                flow,
                element.get("adjustment_factor_b_ztu"),
                air_density,
                specific_heat,
            )
        else:
            raise ValueError(f"airflow_elements[{index}].coefficient_method must be eq61 or eq62_internal_unconditioned")
        supply_temperature = select_supply_temperature_6_5_10_c(
            str(element.get("source_type")),
            external_air_temperature_c=element.get("external_air_temperature_c"),
            unconditioned_zone_temperature_c=element.get("unconditioned_zone_temperature_c"),
            system_supply_temperature_c=element.get("system_supply_temperature_c"),
        )
        coefficients.append(coefficient)
        element_results.append(
            {
                "element_id": element.get("element_id", f"airflow_{index + 1}"),
                "coefficient_method": method,
                "source_type": element.get("source_type"),
                "air_volume_flow_rate_m3_s": flow,
                "ventilation_heat_transfer_coefficient_w_k": coefficient,
                "supply_temperature_c": supply_temperature,
            }
        )

    policy_input = input_data.get("adjacent_conditioned_airflow_action")
    policy = adjacent_thermally_conditioned_airflow_policy(policy_input) if policy_input else None

    return {
        "clause": "6.5.10",
        "implemented_scope": "Equations (61)-(62), supply-temperature branch selection, adjacent conditioned-space airflow policy",
        "air_heat_capacity_per_volume_j_m3k": air_heat_capacity_per_volume_j_m3k(air_density, specific_heat),
        "airflow_elements": element_results,
        "total_ventilation_heat_transfer_coefficient_w_k": total_ventilation_heat_transfer_coefficient_w_k(coefficients),
        "adjacent_conditioned_airflow_policy": policy,
        "supply_moisture_content_dependency": supply_moisture_content_dependency_6_5_10(),
    }
