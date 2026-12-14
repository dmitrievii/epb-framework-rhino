"""Adjacent thermally unconditioned-zone helpers for ISO 52016-1 Clause 6.4.5.

This module implements the reviewed Clause 6.4.5 formula set for monthly
adjacent thermally unconditioned zones. The functions are intentionally small:
each public function maps to one numbered formula or to a transparent wrapper
that calls the formula-level functions.
"""

from __future__ import annotations


def _as_non_negative_float(value: float, name: str) -> float:
    number = float(value)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _as_unit_interval_float(value: float, name: str) -> float:
    number = float(value)
    if not 0.0 <= number <= 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def total_heat_transfer_unconditioned_zone_w_k(
    heat_transfer_conditioned_to_unconditioned_w_k: dict[str, float],
    heat_transfer_unconditioned_to_external_w_k: float,
) -> float:
    """
    Summary:
        Calculate the total heat transfer coefficient connected to one thermally unconditioned zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.5.4
        Annex: None
        Equation/Table: Equation (3)
        Audit ID: ISO52016_EQ_3
        Normative status: normative

    Mathematical form:
        H_ztu_tot_m = sum_j(H_ztc_j_ztu_m) + H_ztu_e_m.

    Parameters:
        heat_transfer_conditioned_to_unconditioned_w_k:
            Type: dict[str, float]
            Unit: W/K
            Meaning: Heat transfer coefficients from adjacent thermally conditioned zones to the unconditioned zone.
            Valid range: At least one zone id; all values >= 0 W/K.
            Source: input from ISO 13789 calculation or user-provided audited input
        heat_transfer_unconditioned_to_external_w_k:
            Type: float
            Unit: W/K
            Meaning: Heat transfer coefficient between the thermally unconditioned zone and the external environment.
            Valid range: >= 0 W/K.
            Source: input from ISO 13789 calculation or Equation (6) utility

    Returns:
        Type: float
        Unit: W/K
        Meaning: Sum of all heat transfer coefficients connected to the thermally unconditioned zone.

    Assumptions:
        - Heat transfer coefficients are already calculated and supplied in W/K.
        - Multiple adjacent thermally conditioned zones are represented by unique dictionary keys.

    Sign convention:
        - Heat transfer coefficients are non-negative.
        - Directional heat-flow signs are not encoded in this coefficient sum.

    Unit convention:
        - All heat transfer coefficients are W/K.
        - No implicit area, length, or temperature conversion is performed.

    Applicability:
        - Valid for Clause 6.4.5.4 adjustment and distribution-factor calculations.

    Limitations:
        - This function does not calculate ISO 13789 heat transfer coefficients.
        - This function does not include internal or solar gains in the thermally unconditioned zone.

    Raises:
        ValueError: If no adjacent conditioned-zone coefficient is provided or any coefficient is negative.

    Examples:
        >>> total_heat_transfer_unconditioned_zone_w_k({"ZT1": 80.0, "ZT2": 20.0}, 50.0)
        150.0

    Tests:
        Unit tests:
            - tests/test_unconditioned_zones.py::test_total_heat_transfer_unconditioned_zone_normal_and_boundary
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not heat_transfer_conditioned_to_unconditioned_w_k:
        raise ValueError("At least one adjacent thermally conditioned zone coefficient is required")
    total = _as_non_negative_float(heat_transfer_unconditioned_to_external_w_k, "heat_transfer_unconditioned_to_external_w_k")
    for zone_id, coefficient in heat_transfer_conditioned_to_unconditioned_w_k.items():
        if not isinstance(zone_id, str) or not zone_id.strip():
            raise ValueError("Adjacent zone ids must be non-empty strings")
        total += _as_non_negative_float(coefficient, f"heat_transfer_conditioned_to_unconditioned_w_k[{zone_id!r}]")
    return total


def adjustment_factor_unconditioned_zone(
    heat_transfer_unconditioned_to_external_w_k: float,
    total_heat_transfer_unconditioned_zone_w_k_value: float,
) -> float:
    """
    Summary:
        Calculate the adjustment factor for a thermally unconditioned adjacent zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.5.4
        Annex: None
        Equation/Table: Equation (2)
        Audit ID: ISO52016_EQ_2
        Normative status: normative

    Mathematical form:
        b_ztu_m = H_ztu_e_m / H_ztu_tot_m.

    Parameters:
        heat_transfer_unconditioned_to_external_w_k:
            Type: float
            Unit: W/K
            Meaning: Heat transfer coefficient between the thermally unconditioned zone and the external environment.
            Valid range: >= 0 W/K and <= total_heat_transfer_unconditioned_zone_w_k_value.
            Source: input from ISO 13789 calculation or Equation (6) utility
        total_heat_transfer_unconditioned_zone_w_k_value:
            Type: float
            Unit: W/K
            Meaning: Total heat transfer coefficient from Equation (3).
            Valid range: > 0 W/K.
            Source: total_heat_transfer_unconditioned_zone_w_k

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Adjustment factor for the thermally unconditioned zone.

    Assumptions:
        - The total coefficient includes the external coefficient and all adjacent conditioned-zone coefficients.
        - Inputs are already expressed for the same month or representative period.

    Sign convention:
        - Coefficients are non-negative.
        - The resulting adjustment factor is constrained to 0 <= b <= 1.

    Unit convention:
        - Input coefficients are W/K.
        - Return value is dimensionless.

    Applicability:
        - Valid for Clause 6.4.5.4 and for monthly temperature calculation in Equation (1).

    Limitations:
        - This function does not compute the component heat transfer coefficients.
        - A zero total heat transfer coefficient is undefined and rejected.

    Raises:
        ValueError: If a coefficient is negative, total is not positive, or the external coefficient exceeds the total.

    Examples:
        >>> adjustment_factor_unconditioned_zone(50.0, 150.0)
        0.3333333333333333

    Tests:
        Unit tests:
            - tests/test_unconditioned_zones.py::test_adjustment_factor_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    h_external = _as_non_negative_float(heat_transfer_unconditioned_to_external_w_k, "heat_transfer_unconditioned_to_external_w_k")
    h_total = float(total_heat_transfer_unconditioned_zone_w_k_value)
    if h_total <= 0.0:
        raise ValueError("total_heat_transfer_unconditioned_zone_w_k_value must be positive")
    if h_external > h_total:
        raise ValueError("heat_transfer_unconditioned_to_external_w_k cannot exceed the total heat transfer coefficient")
    return h_external / h_total


def distribution_factors_adjacent_conditioned_zones(
    heat_transfer_conditioned_to_unconditioned_w_k: dict[str, float],
) -> dict[str, float]:
    """
    Summary:
        Calculate distribution factors for heat transfer from adjacent conditioned zones to one unconditioned zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.5.4
        Annex: None
        Equation/Table: Equation (4) and Equation (5)
        Audit ID: ISO52016_EQ_4 / ISO52016_EQ_5
        Normative status: normative

    Mathematical form:
        F_ztc_i_ztu_m = H_ztc_i_ztu_m / sum_j(H_ztc_j_ztu_m); if only one adjacent conditioned zone, F = 1.

    Parameters:
        heat_transfer_conditioned_to_unconditioned_w_k:
            Type: dict[str, float]
            Unit: W/K
            Meaning: Heat transfer coefficients from each adjacent thermally conditioned zone to the unconditioned zone.
            Valid range: At least one zone id; all coefficients >= 0 W/K; sum > 0 W/K.
            Source: input from ISO 13789 calculation or user-provided audited input

    Returns:
        Type: dict[str, float]
        Unit: dimensionless
        Meaning: Distribution factor per adjacent thermally conditioned zone.

    Assumptions:
        - Dictionary keys are stable adjacent-zone identifiers.
        - All coefficients refer to the same adjacent thermally unconditioned zone and same month.

    Sign convention:
        - Coefficients and distribution factors are non-negative.
        - Distribution factors sum to 1 within floating-point precision.

    Unit convention:
        - Input coefficients are W/K.
        - Return values are dimensionless.

    Applicability:
        - Valid where Clause 6.4.5.4 requires weighting across multiple adjacent conditioned zones.

    Limitations:
        - This function does not infer adjacency topology.
        - This function does not normalize arbitrary user-provided factors; it calculates them from coefficients.

    Raises:
        ValueError: If no coefficient is provided, a zone id is empty, a coefficient is negative, or the sum is zero.

    Examples:
        >>> distribution_factors_adjacent_conditioned_zones({"ZT1": 25.0, "ZT2": 75.0})
        {'ZT1': 0.25, 'ZT2': 0.75}

    Tests:
        Unit tests:
            - tests/test_unconditioned_zones.py::test_distribution_factors_multiple_and_single_zone
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not heat_transfer_conditioned_to_unconditioned_w_k:
        raise ValueError("At least one adjacent thermally conditioned zone coefficient is required")
    validated: dict[str, float] = {}
    for zone_id, coefficient in heat_transfer_conditioned_to_unconditioned_w_k.items():
        if not isinstance(zone_id, str) or not zone_id.strip():
            raise ValueError("Adjacent zone ids must be non-empty strings")
        validated[zone_id] = _as_non_negative_float(coefficient, f"heat_transfer_conditioned_to_unconditioned_w_k[{zone_id!r}]")
    if len(validated) == 1:
        only_key = next(iter(validated))
        if validated[only_key] <= 0.0:
            raise ValueError("The heat transfer coefficient sum must be positive")
        return {only_key: 1.0}
    coefficient_sum = sum(validated.values())
    if coefficient_sum <= 0.0:
        raise ValueError("The heat transfer coefficient sum must be positive")
    return {zone_id: coefficient / coefficient_sum for zone_id, coefficient in validated.items()}


def monthly_temperature_unconditioned_zone_c(
    external_air_temperature_c: float,
    calculation_temperatures_adjacent_conditioned_zones_c: dict[str, float],
    adjustment_factor: float,
    distribution_factors: dict[str, float] | None = None,
) -> float:
    """
    Summary:
        Calculate the monthly mean temperature in an adjacent thermally unconditioned zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.5.3
        Annex: None
        Equation/Table: Equation (1)
        Audit ID: ISO52016_EQ_1
        Normative status: normative

    Mathematical form:
        theta_ztu_m = theta_e_a_m + b_ztu_m * (sum_i(F_i * theta_calc_i_m) - theta_e_a_m).

    Parameters:
        external_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Monthly mean external air temperature.
            Valid range: Any physically meaningful Celsius temperature supplied by climate input.
            Source: EPB module M1-13 input
        calculation_temperatures_adjacent_conditioned_zones_c:
            Type: dict[str, float]
            Unit: °C
            Meaning: Calculation temperature of each adjacent thermally conditioned zone for heating or cooling.
            Valid range: At least one zone id and numeric temperature values.
            Source: Clause 6.6.11 or user-provided audited input
        adjustment_factor:
            Type: float
            Unit: dimensionless
            Meaning: Adjustment factor for the thermally unconditioned zone.
            Valid range: 0 <= adjustment_factor <= 1.
            Source: Equation (2) or explicit default value from a selected data sheet
        distribution_factors:
            Type: dict[str, float] | None
            Unit: dimensionless
            Meaning: Distribution factors for multiple adjacent conditioned zones.
            Valid range: Same keys as temperatures, all values >= 0, sum = 1; may be omitted for one adjacent zone.
            Source: Equation (4), Equation (5), or explicit default value from a selected data sheet

    Returns:
        Type: float
        Unit: °C
        Meaning: Monthly mean temperature in the thermally unconditioned zone.

    Assumptions:
        - The temperature excludes internal and solar gains in the thermally unconditioned zone.
        - For multiple adjacent conditioned zones, weighting is supplied explicitly or calculated by Equation (4).

    Sign convention:
        - Temperatures use Celsius scale.
        - Adjustment and distribution factors are non-negative dimensionless factors.

    Unit convention:
        - Temperatures are °C.
        - Factors are dimensionless.

    Applicability:
        - Valid for monthly calculation of external or internal thermally unconditioned zones in Clause 6.4.5.3.

    Limitations:
        - This function does not implement the hourly external-zone temperature model from Clause 6.5.9.
        - This function does not include thermally unconditioned-zone internal or solar gains.

    Raises:
        ValueError: If input dictionaries are empty, distribution factors are invalid, or factors are outside allowed ranges.

    Examples:
        >>> monthly_temperature_unconditioned_zone_c(0.0, {"ZT1": 20.0}, 0.5)
        10.0

    Tests:
        Unit tests:
            - tests/test_unconditioned_zones.py::test_monthly_temperature_single_and_multiple_adjacent_zones
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not calculation_temperatures_adjacent_conditioned_zones_c:
        raise ValueError("At least one adjacent-zone calculation temperature is required")
    b_factor = _as_unit_interval_float(adjustment_factor, "adjustment_factor")
    temperatures = {zone_id: float(value) for zone_id, value in calculation_temperatures_adjacent_conditioned_zones_c.items()}
    for zone_id in temperatures:
        if not isinstance(zone_id, str) or not zone_id.strip():
            raise ValueError("Adjacent zone ids must be non-empty strings")

    if distribution_factors is None:
        if len(temperatures) != 1:
            raise ValueError("distribution_factors are required when more than one adjacent conditioned zone is supplied")
        factors = {next(iter(temperatures)): 1.0}
    else:
        if set(distribution_factors) != set(temperatures):
            raise ValueError("distribution_factors must have exactly the same zone ids as calculation temperatures")
        factors = {zone_id: _as_non_negative_float(value, f"distribution_factors[{zone_id!r}]") for zone_id, value in distribution_factors.items()}
        factor_sum = sum(factors.values())
        if abs(factor_sum - 1.0) > 1e-9:
            raise ValueError("distribution_factors must sum to 1")

    weighted_calculation_temperature_c = sum(factors[zone_id] * temperatures[zone_id] for zone_id in temperatures)
    theta_external_c = float(external_air_temperature_c)
    return theta_external_c + b_factor * (weighted_calculation_temperature_c - theta_external_c)


def heat_transfer_to_external_with_default_ventilation_w_k(
    transmission_heat_transfer_unconditioned_to_external_w_k: float,
    ventilation_contribution_factor: float,
) -> float:
    """
    Summary:
        Calculate the external heat transfer coefficient including default ventilation contribution.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.5.4
        Annex: Annex A and Annex B for coefficient choice
        Equation/Table: Equation (6), Table A.5, Table B.5
        Audit ID: ISO52016_EQ_6
        Normative status: normative equation with selectable/default coefficient data

    Mathematical form:
        H_ztu_e_k_m = (1 + c_ztu_ve) * H_tr_ue_k_m.

    Parameters:
        transmission_heat_transfer_unconditioned_to_external_w_k:
            Type: float
            Unit: W/K
            Meaning: Transmission heat transfer coefficient between the thermally unconditioned zone and external environment.
            Valid range: >= 0 W/K.
            Source: ISO 13789 calculation or audited input
        ventilation_contribution_factor:
            Type: float
            Unit: dimensionless
            Meaning: Coefficient expressing the default contribution of ventilation through the external partition.
            Valid range: 0 <= ventilation_contribution_factor <= 1.
            Source: Table A.5 data sheet or Table B.5 informative default when explicitly selected

    Returns:
        Type: float
        Unit: W/K
        Meaning: Heat transfer coefficient between thermally unconditioned zone and external environment.

    Assumptions:
        - The ventilation contribution coefficient has been explicitly selected by the caller.
        - The transmission coefficient is already calculated in W/K.

    Sign convention:
        - Heat transfer coefficients are non-negative.
        - The default ventilation contribution increases or leaves unchanged the transmission coefficient.

    Unit convention:
        - Heat transfer coefficients are W/K.
        - ventilation_contribution_factor is dimensionless.

    Applicability:
        - Valid when the data sheet choice links external ventilation heat transfer to transmission heat transfer as described in Clause 6.4.5.4.

    Limitations:
        - This function does not select national or regional default values automatically.
        - This function does not calculate transmission heat transfer from geometry or U-values.

    Raises:
        ValueError: If the transmission coefficient is negative or the ventilation contribution factor is outside 0..1.

    Examples:
        >>> heat_transfer_to_external_with_default_ventilation_w_k(100.0, 0.5)
        150.0

    Tests:
        Unit tests:
            - tests/test_unconditioned_zones.py::test_external_heat_transfer_with_default_ventilation
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    h_transmission = _as_non_negative_float(
        transmission_heat_transfer_unconditioned_to_external_w_k,
        "transmission_heat_transfer_unconditioned_to_external_w_k",
    )
    c_factor = _as_unit_interval_float(ventilation_contribution_factor, "ventilation_contribution_factor")
    return (1.0 + c_factor) * h_transmission


def monthly_temperature_unconditioned_zone_from_heat_transfer_c(
    external_air_temperature_c: float,
    calculation_temperatures_adjacent_conditioned_zones_c: dict[str, float],
    heat_transfer_conditioned_to_unconditioned_w_k: dict[str, float],
    heat_transfer_unconditioned_to_external_w_k: float,
) -> dict[str, object]:
    """
    Summary:
        Run the transparent Clause 6.4.5 monthly adjacent-unconditioned-zone calculation chain.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.5.3 and 6.4.5.4
        Annex: None
        Equation/Table: Equations (1), (2), (3), (4), and (5)
        Audit ID: ISO52016_EQ_1 / ISO52016_EQ_2 / ISO52016_EQ_3 / ISO52016_EQ_4 / ISO52016_EQ_5
        Normative status: normative procedure wrapper

    Mathematical form:
        H_tot = sum_j(H_ztc_j_ztu) + H_ztu_e; b = H_ztu_e / H_tot; F_i = H_i / sum_j(H_j); theta_ztu = theta_e + b * (sum_i(F_i * theta_calc_i) - theta_e).

    Parameters:
        external_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Monthly mean external air temperature.
            Valid range: Numeric Celsius value.
            Source: EPB module M1-13 input
        calculation_temperatures_adjacent_conditioned_zones_c:
            Type: dict[str, float]
            Unit: °C
            Meaning: Calculation temperature per adjacent thermally conditioned zone.
            Valid range: Same non-empty zone-id set as heat_transfer_conditioned_to_unconditioned_w_k.
            Source: Clause 6.6.11 or audited input
        heat_transfer_conditioned_to_unconditioned_w_k:
            Type: dict[str, float]
            Unit: W/K
            Meaning: Heat transfer coefficient from each adjacent conditioned zone to the unconditioned zone.
            Valid range: At least one zone id; all values >= 0 W/K; sum > 0 W/K.
            Source: ISO 13789 calculation or audited input
        heat_transfer_unconditioned_to_external_w_k:
            Type: float
            Unit: W/K
            Meaning: Heat transfer coefficient between the unconditioned zone and external environment.
            Valid range: >= 0 W/K.
            Source: ISO 13789 calculation, Equation (6), or audited input

    Returns:
        Type: dict[str, object]
        Unit: mixed units documented by keys
        Meaning: Calculation result containing H_tot in W/K, b factor, distribution factors, and monthly temperature in °C.

    Assumptions:
        - The same adjacent zone ids are used in the temperature and heat transfer mappings.
        - Inputs are already calculated for a consistent month and heating/cooling calculation mode.

    Sign convention:
        - Heat transfer coefficients and factors are non-negative.
        - Temperature is reported in Celsius.

    Unit convention:
        - Heat transfer coefficients are W/K.
        - Temperatures are °C.
        - Factors are dimensionless.

    Applicability:
        - Valid as a small audited procedure wrapper for Clause 6.4.5 monthly adjacent unconditioned zones.

    Limitations:
        - This wrapper does not select default values from Annex B automatically.
        - This wrapper does not calculate ISO 13789 component coefficients or hourly temperatures.

    Raises:
        ValueError: If zone-id sets differ or any called formula-level function rejects the inputs.

    Examples:
        >>> result = monthly_temperature_unconditioned_zone_from_heat_transfer_c(0.0, {"ZT1": 20.0}, {"ZT1": 100.0}, 100.0)
        >>> result["temperature_unconditioned_zone_c"]
        10.0

    Tests:
        Unit tests:
            - tests/test_unconditioned_zones.py::test_monthly_temperature_wrapper_from_heat_transfer
        Validation cases:
            - none_in_v0_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if set(calculation_temperatures_adjacent_conditioned_zones_c) != set(heat_transfer_conditioned_to_unconditioned_w_k):
        raise ValueError("temperature and heat-transfer mappings must use the same adjacent zone ids")
    h_total = total_heat_transfer_unconditioned_zone_w_k(
        heat_transfer_conditioned_to_unconditioned_w_k,
        heat_transfer_unconditioned_to_external_w_k,
    )
    b_factor = adjustment_factor_unconditioned_zone(heat_transfer_unconditioned_to_external_w_k, h_total)
    factors = distribution_factors_adjacent_conditioned_zones(heat_transfer_conditioned_to_unconditioned_w_k)
    temperature_c = monthly_temperature_unconditioned_zone_c(
        external_air_temperature_c,
        calculation_temperatures_adjacent_conditioned_zones_c,
        b_factor,
        factors,
    )
    return {
        "total_heat_transfer_unconditioned_zone_w_k": h_total,
        "adjustment_factor": b_factor,
        "distribution_factors": factors,
        "temperature_unconditioned_zone_c": temperature_c,
    }


__all__ = [
    "adjustment_factor_unconditioned_zone",
    "distribution_factors_adjacent_conditioned_zones",
    "heat_transfer_to_external_with_default_ventilation_w_k",
    "monthly_temperature_unconditioned_zone_c",
    "monthly_temperature_unconditioned_zone_from_heat_transfer_c",
    "total_heat_transfer_unconditioned_zone_w_k",
]
