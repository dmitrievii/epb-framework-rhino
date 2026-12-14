"""Hourly adjacent thermally unconditioned-zone temperature helpers for ISO 52016-1 Clause 6.5.9."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Iterable


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause659_hourly_adjacent_unconditioned_zone_temperature.json"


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


def _as_sequence(values: Iterable[float], name: str) -> list[float]:
    if isinstance(values, (str, bytes)):
        raise ValueError(f"{name} must be a sequence of numbers, not a string")
    try:
        return [_as_float(value, f"{name}[{index}]") for index, value in enumerate(values)]
    except TypeError as exc:
        raise ValueError(f"{name} must be an iterable sequence of numbers") from exc


def load_hourly_adjacent_unconditioned_temperature_metadata() -> dict[str, Any]:
    """
    Summary:
        Load traceability metadata for Clause 6.5.9 hourly adjacent unconditioned-zone temperature helpers.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.9
        Annex: None
        Equation/Table: Equations (58) to (60), Tables A.16 and B.16
        Audit ID: ISO52016_CLAUSE_659_METADATA
        Normative status: normative equations with informative default-choice metadata

    Mathematical form:
        Read-only metadata lookup; no thermal calculation is performed.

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
        Meaning: Metadata describing implemented Clause 6.5.9 helper equations and Table A.16/B.16 choices.

    Assumptions:
        - The package data file is distributed with the generated package.
        - Metadata are short traceability descriptions and do not reproduce copyrighted standard text.

    Sign convention:
        - Not applicable; this function only loads metadata.

    Unit convention:
        - Units are stored as strings in the metadata file.

    Applicability:
        - Applies to audit/reporting uses of the v0.31 Clause 6.5.9 helper layer.

    Limitations:
        - Does not validate completeness against the full standard.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is not valid JSON.

    Examples:
        >>> load_hourly_adjacent_unconditioned_temperature_metadata()["clause"]
        '6.5.9'

    Tests:
        Unit tests:
            - tests/test_hourly_adjacent_unconditioned_temperature.py::test_metadata_loads
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))


def get_table_b16_default_temperature_limit_coefficient() -> float:
    """
    Summary:
        Return the informative Table B.16 default coefficient limiting adjacent unconditioned-zone temperature.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Annex B, linked to 6.5.9
        Annex: B
        Equation/Table: Table B.16
        Audit ID: ISO52016_TBL_B_16
        Normative status: informative default choice

    Mathematical form:
        Return c_ztu,h,max = 1.0 as stored metadata.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: Table B.16 package metadata

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Informative default coefficient used to cap the assumed temperature in the adjacent unconditioned zone.

    Assumptions:
        - The caller explicitly chooses to use the informative Annex B default.
        - No national or regional replacement value is applied by this function.

    Sign convention:
        - The coefficient is non-negative and dimensionless.

    Unit convention:
        - Dimensionless coefficient.

    Applicability:
        - Applies only when the user or case configuration explicitly selects Table B.16.

    Limitations:
        - This is not a national choice and is not applied silently by calculation helpers.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        KeyError: If the metadata structure is malformed.

    Examples:
        >>> get_table_b16_default_temperature_limit_coefficient()
        1.0

    Tests:
        Unit tests:
            - tests/test_hourly_adjacent_unconditioned_temperature.py::test_table_b16_default
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return float(load_hourly_adjacent_unconditioned_temperature_metadata()["annex_b16_default"]["c_ztu_h_max"])


def direct_gains_unconditioned_zone_60_w(
    internal_gains_unconditioned_zone_w: float,
    solar_gains_unconditioned_zone_w: float,
) -> float:
    """
    Summary:
        Calculate direct hourly gains in an adjacent thermally unconditioned zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.9
        Annex: None
        Equation/Table: Equation (60)
        Audit ID: ISO52016_EQ_60
        Normative status: normative

    Mathematical form:
        Φ_gn,dir,ztu,t = Φ_int,dir,ztu,t + Φ_sol,dir,ztu,t.

    Parameters:
        internal_gains_unconditioned_zone_w:
            Type: float
            Unit: W
            Meaning: Internal gains in the thermally unconditioned zone at the hour.
            Valid range: numeric; negative values can represent heat sinks if explicitly intended
            Source: Annex E.3 or explicit input
        solar_gains_unconditioned_zone_w:
            Type: float
            Unit: W
            Meaning: Solar gains in the thermally unconditioned zone at the hour.
            Valid range: numeric; usually >= 0 W
            Source: Annex E.3 or explicit input

    Returns:
        Type: float
        Unit: W
        Meaning: Sum of internal and solar direct gains in the thermally unconditioned zone.

    Assumptions:
        - Both gain components are already calculated on the same hourly time basis.
        - Annex E.3 upstream routes are external to this helper unless separately called.

    Sign convention:
        - Positive gains add heat to the unconditioned zone.
        - Negative gains represent explicitly supplied sinks.

    Unit convention:
        - All gain terms are heat-flow rates in W.

    Applicability:
        - Applies to Clause 6.5.9 hourly adjacent thermally unconditioned-zone temperature calculations.

    Limitations:
        - Does not calculate internal or solar gains from schedules, areas, or solar irradiation.

    Raises:
        ValueError: If inputs are not numeric.

    Examples:
        >>> direct_gains_unconditioned_zone_60_w(100.0, 50.0)
        150.0

    Tests:
        Unit tests:
            - tests/test_hourly_adjacent_unconditioned_temperature.py::test_direct_gains_unconditioned_zone_60
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return _as_float(internal_gains_unconditioned_zone_w, "internal_gains_unconditioned_zone_w") + _as_float(
        solar_gains_unconditioned_zone_w, "solar_gains_unconditioned_zone_w"
    )


def weighted_previous_operative_temperature_c(
    previous_operative_temperatures_c: Iterable[float],
    distribution_factors: Iterable[float],
) -> float:
    """
    Summary:
        Calculate the distribution-factor weighted previous operative temperature for multiple adjacent conditioned zones.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.9, linked to 6.4.5.4
        Annex: None
        Equation/Table: Equation (58) input weighting note
        Audit ID: ISO52016_EQ_58_WEIGHTED_INPUT
        Normative status: normative procedure note

    Mathematical form:
        θ_int,op,prev,weighted = Σ(F_j · θ_j) / Σ(F_j).

    Parameters:
        previous_operative_temperatures_c:
            Type: Iterable[float]
            Unit: °C
            Meaning: Previous-hour operative temperatures in adjacent thermally conditioned zones.
            Valid range: numeric sequence, same length as distribution_factors
            Source: Clause 6.5.5.3 or explicit input
        distribution_factors:
            Type: Iterable[float]
            Unit: dimensionless
            Meaning: Heat-transfer distribution factors from each conditioned zone to the unconditioned zone.
            Valid range: non-negative sequence with positive sum
            Source: Clause 6.4.5.4 / Equation (4) or explicit input

    Returns:
        Type: float
        Unit: °C
        Meaning: Weighted previous operative temperature used in the unconditioned-zone temperature equation.

    Assumptions:
        - Distribution factors refer to the same adjacent conditioned zones as the supplied temperatures.
        - If factors do not sum exactly to 1.0, they are normalized by their positive sum.

    Sign convention:
        - Temperatures are Celsius scalar values; no heat-flow sign convention is applied.

    Unit convention:
        - Temperatures are in °C; distribution factors are dimensionless.

    Applicability:
        - Applies only for multiple adjacent thermally conditioned zones in Clause 6.5.9.

    Limitations:
        - Does not calculate distribution factors; use Clause 6.4.5 helpers for that route.

    Raises:
        ValueError: If sequences have different lengths, are empty, contain negative factors, or factors sum to zero.

    Examples:
        >>> weighted_previous_operative_temperature_c([20.0, 24.0], [0.25, 0.75])
        23.0

    Tests:
        Unit tests:
            - tests/test_hourly_adjacent_unconditioned_temperature.py::test_weighted_previous_operative_temperature
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    temps = _as_sequence(previous_operative_temperatures_c, "previous_operative_temperatures_c")
    factors = _as_sequence(distribution_factors, "distribution_factors")
    if not temps:
        raise ValueError("previous_operative_temperatures_c must not be empty")
    if len(temps) != len(factors):
        raise ValueError("previous_operative_temperatures_c and distribution_factors must have the same length")
    if any(factor < 0.0 for factor in factors):
        raise ValueError("distribution_factors must be non-negative")
    total_factor = sum(factors)
    if total_factor <= 0.0:
        raise ValueError("distribution_factors must have a positive sum")
    return sum(temp * factor for temp, factor in zip(temps, factors)) / total_factor


def hourly_temperature_unconditioned_zone_unlimited_58_c(
    previous_operative_temperature_conditioned_zone_c: float,
    adjustment_factor_b_ztu: float,
    external_air_temperature_c: float,
    direct_gains_unconditioned_zone_w: float,
    total_heat_transfer_unconditioned_zone_w_k: float,
) -> float:
    """
    Summary:
        Calculate the preliminary hourly temperature in an adjacent thermally unconditioned zone before applying the maximum cap.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.9
        Annex: None
        Equation/Table: Equation (58)
        Audit ID: ISO52016_EQ_58
        Normative status: normative

    Mathematical form:
        θ_ztu,t = θ_int,op,ztc,t-1 - b_ztu,m(θ_int,op,ztc,t-1 - θ_e,t) + Φ_gn,dir,ztu,t / H_ztu,tot,m.

    Parameters:
        previous_operative_temperature_conditioned_zone_c:
            Type: float
            Unit: °C
            Meaning: Previous-hour operative temperature in the adjacent conditioned zone or weighted value for multiple zones.
            Valid range: numeric
            Source: Clause 6.5.5.3 or weighted_previous_operative_temperature_c
        adjustment_factor_b_ztu:
            Type: float
            Unit: dimensionless
            Meaning: Adjustment factor for the thermally unconditioned adjacent zone.
            Valid range: 0 to 1
            Source: Clause 6.4.5.4
        external_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Outdoor air temperature for the hour.
            Valid range: numeric
            Source: EPB module M1-13 or explicit input
        direct_gains_unconditioned_zone_w:
            Type: float
            Unit: W
            Meaning: Sum of internal and solar gains in the unconditioned zone.
            Valid range: numeric; positive gains heat the zone
            Source: Equation (60) or explicit input
        total_heat_transfer_unconditioned_zone_w_k:
            Type: float
            Unit: W/K
            Meaning: Total heat-transfer coefficient between the unconditioned zone, adjacent conditioned zones, and outside.
            Valid range: > 0 W/K
            Source: Clause 6.4.5.4 / Equation (3)

    Returns:
        Type: float
        Unit: °C
        Meaning: Preliminary hourly temperature of the adjacent thermally unconditioned zone.

    Assumptions:
        - The total heat-transfer coefficient is already calculated on the required monthly basis.
        - No distinction is made between air and operative temperature in the unconditioned zone.

    Sign convention:
        - Positive gains increase the calculated unconditioned-zone temperature.
        - Heat-transfer coefficients are positive scalar coefficients.

    Unit convention:
        - Temperatures are °C, gains are W, and heat-transfer coefficients are W/K.

    Applicability:
        - Applies to external adjacent thermally unconditioned zones in the Clause 6.5 hourly method.

    Limitations:
        - Does not calculate b_ztu,m, H_ztu,tot,m, internal gains, or solar gains.

    Raises:
        ValueError: If numeric inputs are invalid, b is outside 0..1, or total heat transfer is not positive.

    Examples:
        >>> hourly_temperature_unconditioned_zone_unlimited_58_c(20.0, 0.4, 0.0, 100.0, 50.0)
        14.0

    Tests:
        Unit tests:
            - tests/test_hourly_adjacent_unconditioned_temperature.py::test_hourly_temperature_unlimited_58
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    theta_prev = _as_float(previous_operative_temperature_conditioned_zone_c, "previous_operative_temperature_conditioned_zone_c")
    b_factor = _as_float(adjustment_factor_b_ztu, "adjustment_factor_b_ztu")
    if not 0.0 <= b_factor <= 1.0:
        raise ValueError("adjustment_factor_b_ztu must be between 0 and 1")
    theta_external = _as_float(external_air_temperature_c, "external_air_temperature_c")
    gains = _as_float(direct_gains_unconditioned_zone_w, "direct_gains_unconditioned_zone_w")
    h_total = _as_positive_float(total_heat_transfer_unconditioned_zone_w_k, "total_heat_transfer_unconditioned_zone_w_k")
    return theta_prev - b_factor * (theta_prev - theta_external) + gains / h_total


def hourly_temperature_unconditioned_zone_cap_59_c(
    external_air_temperature_c: float,
    previous_operative_temperature_conditioned_zone_c: float,
    temperature_limit_coefficient_c_ztu_h_max: float,
) -> float:
    """
    Summary:
        Calculate the Clause 6.5.9 maximum allowed unconditioned-zone temperature before applying the minimum selector.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.9
        Annex: None
        Equation/Table: Equation (59), Tables A.16 and B.16
        Audit ID: ISO52016_EQ_59_CAP
        Normative status: normative equation with Annex A/B choice input

    Mathematical form:
        θ_cap = θ_e,t + c_ztu,h,max(θ_int,op,ztc,t-1 - θ_e,t).

    Parameters:
        external_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Outdoor air temperature for the hour.
            Valid range: numeric
            Source: EPB module M1-13 or explicit input
        previous_operative_temperature_conditioned_zone_c:
            Type: float
            Unit: °C
            Meaning: Previous-hour operative temperature in the adjacent conditioned zone or weighted value for multiple zones.
            Valid range: numeric
            Source: Clause 6.5.5.3 or weighted input
        temperature_limit_coefficient_c_ztu_h_max:
            Type: float
            Unit: dimensionless
            Meaning: Coefficient limiting the assumed temperature in the unconditioned zone.
            Valid range: >= 0
            Source: Table A.16 national choice or explicitly selected Table B.16 default

    Returns:
        Type: float
        Unit: °C
        Meaning: Maximum temperature cap used by Equation (59).

    Assumptions:
        - The coefficient has been explicitly selected by the caller.
        - No Annex B default is applied unless the caller passes it.

    Sign convention:
        - Temperatures are scalar Celsius values.

    Unit convention:
        - Temperatures are °C; the coefficient is dimensionless.

    Applicability:
        - Applies to the maximum-value part of Clause 6.5.9 Equation (59).

    Limitations:
        - Does not decide the national or regional value of c_ztu,h,max.

    Raises:
        ValueError: If inputs are invalid or the coefficient is negative.

    Examples:
        >>> hourly_temperature_unconditioned_zone_cap_59_c(0.0, 20.0, 1.0)
        20.0

    Tests:
        Unit tests:
            - tests/test_hourly_adjacent_unconditioned_temperature.py::test_hourly_temperature_cap_59
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    theta_external = _as_float(external_air_temperature_c, "external_air_temperature_c")
    theta_prev = _as_float(previous_operative_temperature_conditioned_zone_c, "previous_operative_temperature_conditioned_zone_c")
    coefficient = _as_non_negative_float(temperature_limit_coefficient_c_ztu_h_max, "temperature_limit_coefficient_c_ztu_h_max")
    return theta_external + coefficient * (theta_prev - theta_external)


def hourly_temperature_unconditioned_zone_limited_59_c(
    preliminary_unconditioned_zone_temperature_c: float,
    external_air_temperature_c: float,
    previous_operative_temperature_conditioned_zone_c: float,
    temperature_limit_coefficient_c_ztu_h_max: float,
) -> float:
    """
    Summary:
        Apply the Clause 6.5.9 maximum-value selector to the preliminary adjacent unconditioned-zone temperature.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.9
        Annex: None
        Equation/Table: Equation (59)
        Audit ID: ISO52016_EQ_59
        Normative status: normative

    Mathematical form:
        θ_ztu,t = min(θ_e,t + c_ztu,h,max(θ_int,op,ztc,t-1 - θ_e,t), θ_ztu,t,prelim).

    Parameters:
        preliminary_unconditioned_zone_temperature_c:
            Type: float
            Unit: °C
            Meaning: Preliminary unconditioned-zone temperature from Equation (58).
            Valid range: numeric
            Source: Equation (58)
        external_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Outdoor air temperature for the hour.
            Valid range: numeric
            Source: EPB module M1-13 or explicit input
        previous_operative_temperature_conditioned_zone_c:
            Type: float
            Unit: °C
            Meaning: Previous-hour operative temperature in the adjacent conditioned zone or weighted value for multiple zones.
            Valid range: numeric
            Source: Clause 6.5.5.3 or weighted input
        temperature_limit_coefficient_c_ztu_h_max:
            Type: float
            Unit: dimensionless
            Meaning: Coefficient limiting the assumed unconditioned-zone temperature.
            Valid range: >= 0
            Source: Table A.16 national choice or explicit Table B.16 default

    Returns:
        Type: float
        Unit: °C
        Meaning: Limited hourly temperature of the adjacent thermally unconditioned zone.

    Assumptions:
        - The preliminary temperature was calculated with the same previous conditioned-zone temperature and outdoor temperature.
        - The coefficient is explicitly supplied by the caller.

    Sign convention:
        - Temperatures are scalar Celsius values.

    Unit convention:
        - Temperatures are °C; the coefficient is dimensionless.

    Applicability:
        - Applies after Equation (58) in Clause 6.5.9.

    Limitations:
        - Does not calculate the preliminary temperature by itself; use hourly_temperature_unconditioned_zone_unlimited_58_c for that.

    Raises:
        ValueError: If inputs are invalid or the coefficient is negative.

    Examples:
        >>> hourly_temperature_unconditioned_zone_limited_59_c(25.0, 0.0, 20.0, 1.0)
        20.0

    Tests:
        Unit tests:
            - tests/test_hourly_adjacent_unconditioned_temperature.py::test_hourly_temperature_limited_59
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    preliminary = _as_float(preliminary_unconditioned_zone_temperature_c, "preliminary_unconditioned_zone_temperature_c")
    cap = hourly_temperature_unconditioned_zone_cap_59_c(
        external_air_temperature_c=external_air_temperature_c,
        previous_operative_temperature_conditioned_zone_c=previous_operative_temperature_conditioned_zone_c,
        temperature_limit_coefficient_c_ztu_h_max=temperature_limit_coefficient_c_ztu_h_max,
    )
    return min(cap, preliminary)


def hourly_temperature_unconditioned_zone_58_59_c(
    previous_operative_temperature_conditioned_zone_c: float,
    adjustment_factor_b_ztu: float,
    external_air_temperature_c: float,
    internal_gains_unconditioned_zone_w: float,
    solar_gains_unconditioned_zone_w: float,
    total_heat_transfer_unconditioned_zone_w_k: float,
    temperature_limit_coefficient_c_ztu_h_max: float,
) -> dict[str, float]:
    """
    Summary:
        Calculate preliminary and limited hourly temperature of an adjacent thermally unconditioned zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.9
        Annex: None
        Equation/Table: Equations (58), (59), and (60)
        Audit ID: ISO52016_CLAUSE_659_WRAPPER
        Normative status: normative helper wrapper over implemented equations

    Mathematical form:
        Calculate Φ_gn,dir by Equation (60), θ_ztu,prelim by Equation (58), and θ_ztu by Equation (59).

    Parameters:
        previous_operative_temperature_conditioned_zone_c:
            Type: float
            Unit: °C
            Meaning: Previous-hour operative temperature in the adjacent conditioned zone or weighted value for multiple zones.
            Valid range: numeric
            Source: Clause 6.5.5.3 or weighted input
        adjustment_factor_b_ztu:
            Type: float
            Unit: dimensionless
            Meaning: Adjustment factor for the thermally unconditioned adjacent zone.
            Valid range: 0 to 1
            Source: Clause 6.4.5.4
        external_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Outdoor air temperature for the hour.
            Valid range: numeric
            Source: EPB module M1-13 or explicit input
        internal_gains_unconditioned_zone_w:
            Type: float
            Unit: W
            Meaning: Internal gains in the unconditioned zone.
            Valid range: numeric
            Source: Annex E.3 or explicit input
        solar_gains_unconditioned_zone_w:
            Type: float
            Unit: W
            Meaning: Solar gains in the unconditioned zone.
            Valid range: numeric
            Source: Annex E.3 or explicit input
        total_heat_transfer_unconditioned_zone_w_k:
            Type: float
            Unit: W/K
            Meaning: Total heat-transfer coefficient for the unconditioned zone.
            Valid range: > 0 W/K
            Source: Clause 6.4.5.4 / Equation (3)
        temperature_limit_coefficient_c_ztu_h_max:
            Type: float
            Unit: dimensionless
            Meaning: Coefficient limiting the assumed temperature in the unconditioned zone.
            Valid range: >= 0
            Source: Table A.16 national choice or explicit Table B.16 default

    Returns:
        Type: dict[str, float]
        Unit: mixed; W and °C
        Meaning: Direct gains, preliminary temperature, cap temperature, and limited temperature.

    Assumptions:
        - All upstream coefficients are already available on the required hourly/monthly basis.
        - Annex B.16 is not used unless the caller passes that value explicitly.

    Sign convention:
        - Positive direct gains increase preliminary unconditioned-zone temperature.
        - Heat-transfer coefficients are positive scalar coefficients.

    Unit convention:
        - Temperatures are °C; gains are W; heat-transfer coefficients are W/K.

    Applicability:
        - Applies to the Clause 6.5.9 external adjacent thermally unconditioned-zone hourly temperature route.

    Limitations:
        - Does not assemble the full hourly matrix and does not calculate upstream Annex E.3 gains.

    Raises:
        ValueError: If any input is invalid.

    Examples:
        >>> result = hourly_temperature_unconditioned_zone_58_59_c(20, 0.4, 0, 100, 50, 50, 1)
        >>> round(result["limited_temperature_c"], 1)
        15.0

    Tests:
        Unit tests:
            - tests/test_hourly_adjacent_unconditioned_temperature.py::test_hourly_temperature_wrapper_58_59
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    gains = direct_gains_unconditioned_zone_60_w(
        internal_gains_unconditioned_zone_w=internal_gains_unconditioned_zone_w,
        solar_gains_unconditioned_zone_w=solar_gains_unconditioned_zone_w,
    )
    preliminary = hourly_temperature_unconditioned_zone_unlimited_58_c(
        previous_operative_temperature_conditioned_zone_c=previous_operative_temperature_conditioned_zone_c,
        adjustment_factor_b_ztu=adjustment_factor_b_ztu,
        external_air_temperature_c=external_air_temperature_c,
        direct_gains_unconditioned_zone_w=gains,
        total_heat_transfer_unconditioned_zone_w_k=total_heat_transfer_unconditioned_zone_w_k,
    )
    cap = hourly_temperature_unconditioned_zone_cap_59_c(
        external_air_temperature_c=external_air_temperature_c,
        previous_operative_temperature_conditioned_zone_c=previous_operative_temperature_conditioned_zone_c,
        temperature_limit_coefficient_c_ztu_h_max=temperature_limit_coefficient_c_ztu_h_max,
    )
    limited = min(cap, preliminary)
    return {
        "direct_gains_unconditioned_zone_w": gains,
        "preliminary_temperature_c": preliminary,
        "temperature_cap_c": cap,
        "limited_temperature_c": limited,
    }


def summarize_hourly_adjacent_unconditioned_zone_temperature_6_5_9(input_data: dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run a traceable Clause 6.5.9 hourly adjacent unconditioned-zone temperature precheck from explicit inputs.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.9
        Annex: None
        Equation/Table: Equations (58), (59), and (60), Tables A.16/B.16
        Audit ID: ISO52016_CLAUSE_659_PRECHECK
        Normative status: implementation wrapper over normative equations and informative metadata

    Mathematical form:
        Optionally weight multiple previous adjacent-zone temperatures, then calculate Equations (60), (58), and (59).

    Parameters:
        input_data:
            Type: dict[str, Any]
            Unit: mixed JSON object
            Meaning: Explicit input dictionary for the Clause 6.5.9 precheck.
            Valid range: contains numeric temperature, gain, adjustment-factor, heat-transfer, and limit-coefficient fields
            Source: user JSON case file

    Returns:
        Type: dict[str, Any]
        Unit: mixed report object
        Meaning: Precheck result including weighted temperature, direct gains, preliminary temperature, cap, and limited temperature.

    Assumptions:
        - The input data are explicit; no weather, schedule, Annex E.3, or national-choice data are inferred.
        - If multiple adjacent conditioned zones are supplied, distribution factors are normalized by their positive sum.

    Sign convention:
        - Positive gains increase the preliminary unconditioned-zone temperature.
        - The limited temperature is the minimum of the preliminary value and the calculated cap.

    Unit convention:
        - Temperatures are °C, heat-transfer coefficients are W/K, and gains are W.

    Applicability:
        - Applies to package examples and runner prechecks for Clause 6.5.9.

    Limitations:
        - Does not implement the full hourly solver or automatic Annex E.3 gains.

    Raises:
        ValueError: If input_data is malformed or numeric inputs are invalid.

    Examples:
        >>> summarize_hourly_adjacent_unconditioned_zone_temperature_6_5_9({"previous_operative_temperature_conditioned_zone_c": 20, "adjustment_factor_b_ztu": 0.4, "external_air_temperature_c": 0, "internal_gains_unconditioned_zone_w": 100, "solar_gains_unconditioned_zone_w": 50, "total_heat_transfer_unconditioned_zone_w_k": 50, "temperature_limit_coefficient_c_ztu_h_max": 1})["status"]
        'hourly_adjacent_unconditioned_zone_temperature_precheck_completed_no_full_hourly_solver'

    Tests:
        Unit tests:
            - tests/test_hourly_adjacent_unconditioned_temperature.py::test_summary_precheck_single_zone
            - tests/test_hourly_adjacent_unconditioned_temperature.py::test_summary_precheck_weighted_multiple_zones
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(input_data, dict):
        raise ValueError("input_data must be a dictionary")

    if "previous_operative_temperatures_c" in input_data:
        previous_temperature = weighted_previous_operative_temperature_c(
            input_data["previous_operative_temperatures_c"],
            input_data.get("distribution_factors", []),
        )
        previous_temperature_source = "weighted_multiple_adjacent_conditioned_zones"
    else:
        previous_temperature = _as_float(
            input_data.get("previous_operative_temperature_conditioned_zone_c"),
            "previous_operative_temperature_conditioned_zone_c",
        )
        previous_temperature_source = "single_adjacent_conditioned_zone_or_explicit_weighted_value"

    coefficient = input_data.get("temperature_limit_coefficient_c_ztu_h_max")
    if coefficient is None:
        if input_data.get("use_table_b16_default") is True:
            coefficient = get_table_b16_default_temperature_limit_coefficient()
        else:
            raise ValueError("temperature_limit_coefficient_c_ztu_h_max is required unless use_table_b16_default is true")

    result = hourly_temperature_unconditioned_zone_58_59_c(
        previous_operative_temperature_conditioned_zone_c=previous_temperature,
        adjustment_factor_b_ztu=input_data.get("adjustment_factor_b_ztu"),
        external_air_temperature_c=input_data.get("external_air_temperature_c"),
        internal_gains_unconditioned_zone_w=input_data.get("internal_gains_unconditioned_zone_w", 0.0),
        solar_gains_unconditioned_zone_w=input_data.get("solar_gains_unconditioned_zone_w", 0.0),
        total_heat_transfer_unconditioned_zone_w_k=input_data.get("total_heat_transfer_unconditioned_zone_w_k"),
        temperature_limit_coefficient_c_ztu_h_max=coefficient,
    )
    return {
        "status": "hourly_adjacent_unconditioned_zone_temperature_precheck_completed_no_full_hourly_solver",
        "standard_reference": "ISO 52016-1:2017, Clause 6.5.9, Equations (58)-(60)",
        "previous_operative_temperature_source": previous_temperature_source,
        "previous_operative_temperature_used_c": previous_temperature,
        "table_b16_default_used": input_data.get("temperature_limit_coefficient_c_ztu_h_max") is None and input_data.get("use_table_b16_default") is True,
        **result,
        "limitations": [
            "No full hourly matrix solution is performed in this precheck.",
            "Annex E.3 internal and solar gain inputs are explicit upstream values.",
            "Table B.16 default is used only when explicitly requested in the input.",
        ],
    }
