"""Monthly transmission heat-transfer helpers for ISO 52016-1 Clause 6.6.5.

The functions in this module calculate the monthly transmission terms needed
by the Clause 6.6.4 monthly energy-need block. They intentionally do not
calculate ISO 13789 U-values, ground heat-transfer coefficients, or Annex G
monthly weighted dynamic-window properties.
"""

from __future__ import annotations

from collections.abc import Mapping, Sequence
from typing import Any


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


def _as_unit_interval_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if not 0.0 <= number <= 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def monthly_transmission_heat_transfer_heating_kwh(
    heat_transfer_excluding_ground_w_k: float,
    ground_heat_transfer_coefficient_w_k: float,
    calculation_temperature_heating_c: float,
    monthly_external_air_temperature_c: float,
    annual_external_air_temperature_c: float,
    duration_h: float,
) -> float:
    """
    Summary:
        Calculate monthly heat transfer by transmission for heating mode.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.5.1
        Annex: None
        Equation/Table: Equation (106)
        Audit ID: ISO52016_EQ_106
        Normative status: normative

    Mathematical form:
        Q_H_tr = (H_H_tr_excl_gf * (theta_int_calc_H - theta_e_m) + H_gr_an * (theta_int_calc_H - theta_e_an)) * 0.001 * delta_t_m.

    Parameters:
        heat_transfer_excluding_ground_w_k:
            Type: float
            Unit: W/K
            Meaning: Overall heat transfer coefficient by transmission for heating, excluding ground-connected elements.
            Valid range: >= 0 W/K.
            Source: monthly_transmission_coefficient_excluding_ground_w_k or explicit audited input
        ground_heat_transfer_coefficient_w_k:
            Type: float
            Unit: W/K
            Meaning: Ground heat transfer coefficient based on annual temperature difference.
            Valid range: >= 0 W/K.
            Source: ISO 13789 / explicit input; not calculated by this package
        calculation_temperature_heating_c:
            Type: float
            Unit: °C
            Meaning: Internal calculation temperature for heating.
            Valid range: Numeric value.
            Source: Clause 6.6.11 implementation or explicit audited input
        monthly_external_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Monthly mean external air temperature.
            Valid range: Numeric value.
            Source: EPB module M1-13 climate input
        annual_external_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Annual mean external air temperature used with the ground heat-transfer coefficient.
            Valid range: Numeric value.
            Source: EPB module M1-13 climate input
        duration_h:
            Type: float
            Unit: h
            Meaning: Duration of the month.
            Valid range: > 0 h.
            Source: EPB module M1-13 climate/calendar input

    Returns:
        Type: float
        Unit: kWh
        Meaning: Monthly transmission heat transfer for heating mode; signed according to the inside-to-outside convention.

    Assumptions:
        - All heat-transfer coefficients are already calculated or supplied consistently for the same zone and month.
        - The ground coefficient is based on the annual temperature difference, not on monthly mean temperature difference.

    Sign convention:
        - Positive heat transfer is from inside to outside.
        - The returned value may be negative if the external or ground boundary term adds heat to the zone.

    Unit convention:
        - W/K multiplied by K and h is converted to kWh using the explicit factor 0.001.
        - No implicit conversion from Wh, MJ, or seconds is performed.

    Applicability:
        - Applies to the monthly calculation method for a thermally conditioned zone in heating mode.

    Limitations:
        - Does not calculate U-values, ground coefficients, or calculation temperatures.
        - Does not resolve thermally coupled adjacent zones; Annex D applies where selected.

    Raises:
        ValueError: If heat-transfer coefficients are negative or duration is not positive.

    Examples:
        >>> monthly_transmission_heat_transfer_heating_kwh(100.0, 20.0, 20.0, 5.0, 10.0, 744.0)
        1264.8

    Tests:
        Unit tests:
            - tests/test_monthly_transmission.py::test_monthly_transmission_heating_equation_106_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_9

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    h_excl = _as_non_negative_float(heat_transfer_excluding_ground_w_k, "heat_transfer_excluding_ground_w_k")
    h_ground = _as_non_negative_float(ground_heat_transfer_coefficient_w_k, "ground_heat_transfer_coefficient_w_k")
    theta_i = _as_float(calculation_temperature_heating_c, "calculation_temperature_heating_c")
    theta_e_m = _as_float(monthly_external_air_temperature_c, "monthly_external_air_temperature_c")
    theta_e_an = _as_float(annual_external_air_temperature_c, "annual_external_air_temperature_c")
    hours = _as_positive_float(duration_h, "duration_h")
    return (h_excl * (theta_i - theta_e_m) + h_ground * (theta_i - theta_e_an)) * 0.001 * hours


def monthly_transmission_heat_transfer_cooling_kwh(
    heat_transfer_excluding_ground_w_k: float,
    ground_heat_transfer_coefficient_w_k: float,
    calculation_temperature_cooling_c: float,
    monthly_external_air_temperature_c: float,
    annual_external_air_temperature_c: float,
    duration_h: float,
) -> float:
    """
    Summary:
        Calculate monthly heat transfer by transmission for cooling mode.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.5.1
        Annex: None
        Equation/Table: Equation (107)
        Audit ID: ISO52016_EQ_107
        Normative status: normative

    Mathematical form:
        Q_C_tr = (H_C_tr_excl_gf * (theta_int_calc_C - theta_e_m) + H_gr_an * (theta_int_calc_C - theta_e_an)) * 0.001 * delta_t_m.

    Parameters:
        heat_transfer_excluding_ground_w_k:
            Type: float
            Unit: W/K
            Meaning: Overall heat transfer coefficient by transmission for cooling, excluding ground-connected elements.
            Valid range: >= 0 W/K.
            Source: monthly_transmission_coefficient_excluding_ground_w_k or explicit audited input
        ground_heat_transfer_coefficient_w_k:
            Type: float
            Unit: W/K
            Meaning: Ground heat transfer coefficient based on annual temperature difference.
            Valid range: >= 0 W/K.
            Source: ISO 13789 / explicit input; not calculated by this package
        calculation_temperature_cooling_c:
            Type: float
            Unit: °C
            Meaning: Internal calculation temperature for cooling.
            Valid range: Numeric value.
            Source: Clause 6.6.11 implementation or explicit audited input
        monthly_external_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Monthly mean external air temperature.
            Valid range: Numeric value.
            Source: EPB module M1-13 climate input
        annual_external_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Annual mean external air temperature used with the ground heat-transfer coefficient.
            Valid range: Numeric value.
            Source: EPB module M1-13 climate input
        duration_h:
            Type: float
            Unit: h
            Meaning: Duration of the month.
            Valid range: > 0 h.
            Source: EPB module M1-13 climate/calendar input

    Returns:
        Type: float
        Unit: kWh
        Meaning: Monthly transmission heat transfer for cooling mode; signed according to the inside-to-outside convention.

    Assumptions:
        - All heat-transfer coefficients are already calculated or supplied consistently for the same zone and month.
        - The ground coefficient is based on the annual temperature difference, not on monthly mean temperature difference.

    Sign convention:
        - Positive heat transfer is from inside to outside.
        - The returned value may be negative if external or ground conditions add heat to the zone.

    Unit convention:
        - W/K multiplied by K and h is converted to kWh using the explicit factor 0.001.
        - No implicit conversion from Wh, MJ, or seconds is performed.

    Applicability:
        - Applies to the monthly calculation method for a thermally conditioned zone in cooling mode.

    Limitations:
        - Does not calculate U-values, ground coefficients, or calculation temperatures.
        - Does not resolve thermally coupled adjacent zones; Annex D applies where selected.

    Raises:
        ValueError: If heat-transfer coefficients are negative or duration is not positive.

    Examples:
        >>> monthly_transmission_heat_transfer_cooling_kwh(80.0, 10.0, 26.0, 30.0, 12.0, 744.0)
        -104.16

    Tests:
        Unit tests:
            - tests/test_monthly_transmission.py::test_monthly_transmission_cooling_equation_107_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_9

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    h_excl = _as_non_negative_float(heat_transfer_excluding_ground_w_k, "heat_transfer_excluding_ground_w_k")
    h_ground = _as_non_negative_float(ground_heat_transfer_coefficient_w_k, "ground_heat_transfer_coefficient_w_k")
    theta_i = _as_float(calculation_temperature_cooling_c, "calculation_temperature_cooling_c")
    theta_e_m = _as_float(monthly_external_air_temperature_c, "monthly_external_air_temperature_c")
    theta_e_an = _as_float(annual_external_air_temperature_c, "annual_external_air_temperature_c")
    hours = _as_positive_float(duration_h, "duration_h")
    return (h_excl * (theta_i - theta_e_m) + h_ground * (theta_i - theta_e_an)) * 0.001 * hours


def monthly_transmission_coefficient_excluding_ground_w_k(
    element_heat_transfer_coefficients_w_k: Sequence[float],
    thermal_bridge_heat_transfer_coefficient_w_k: float = 0.0,
) -> float:
    """
    Summary:
        Calculate the overall monthly transmission heat-transfer coefficient excluding ground-connected elements.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.5.2
        Annex: None
        Equation/Table: Equation (108)
        Audit ID: ISO52016_EQ_108
        Normative status: normative

    Mathematical form:
        H_HC_tr_excl_gf = sum over elements k of H_HC_el_k + H_tr_tb.

    Parameters:
        element_heat_transfer_coefficients_w_k:
            Type: collections.abc.Sequence[float]
            Unit: W/K
            Meaning: Heat-transfer coefficients for non-ground building elements for the relevant mode and month.
            Valid range: Sequence of values each >= 0 W/K.
            Source: element_transmission_to_outdoor_w_k, element_transmission_to_external_unconditioned_w_k, element_transmission_to_internal_unconditioned_w_k, or explicit audited input
        thermal_bridge_heat_transfer_coefficient_w_k:
            Type: float
            Unit: W/K
            Meaning: Overall heat-transfer coefficient for thermal bridges in the thermal zone.
            Valid range: >= 0 W/K.
            Source: thermal_bridges_heat_transfer_coefficient_w_k or ISO 13789 explicit input

    Returns:
        Type: float
        Unit: W/K
        Meaning: Overall heat transfer coefficient excluding ground-connected elements.

    Assumptions:
        - Element coefficients exclude ground-connected elements.
        - Element coefficients are already selected for the appropriate heating or cooling mode.

    Sign convention:
        - Heat-transfer coefficients are non-negative.
        - Directional heat-flow sign is applied later by Equations (106) and (107).

    Unit convention:
        - Inputs and return value are W/K.
        - No area or U-value calculation is performed by this aggregation function.

    Applicability:
        - Applies to monthly heating or cooling mode after element-level coefficients are available.

    Limitations:
        - Does not check whether the element list excludes ground-connected elements.
        - Does not compute thermal bridges unless supplied by thermal_bridges_heat_transfer_coefficient_w_k.

    Raises:
        ValueError: If any coefficient is negative.

    Examples:
        >>> monthly_transmission_coefficient_excluding_ground_w_k([10.0, 20.0], 5.0)
        35.0

    Tests:
        Unit tests:
            - tests/test_monthly_transmission.py::test_transmission_coefficient_excluding_ground_equation_108
        Validation cases:
            - none_in_v0_9

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    coeffs = [_as_non_negative_float(value, f"element_heat_transfer_coefficients_w_k[{index}]") for index, value in enumerate(element_heat_transfer_coefficients_w_k)]
    h_tb = _as_non_negative_float(thermal_bridge_heat_transfer_coefficient_w_k, "thermal_bridge_heat_transfer_coefficient_w_k")
    return sum(coeffs) + h_tb


def element_transmission_to_outdoor_w_k(u_value_w_m2k: float, area_m2: float) -> float:
    """
    Summary:
        Calculate the element heat-transfer coefficient for a building element connected to the outdoor environment.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.5.2
        Annex: None
        Equation/Table: Equation (109)
        Audit ID: ISO52016_EQ_109
        Normative status: normative

    Mathematical form:
        H_el = U * A_el.

    Parameters:
        u_value_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Thermal transmittance of the building element for the relevant mode and month.
            Valid range: >= 0 W/(m²·K).
            Source: ISO 13789 / ISO 10077-1 / ISO 15099 / ISO 10292 / Annex G weighted value where applicable
        area_m2:
            Type: float
            Unit: m²
            Meaning: Area of the building envelope element.
            Valid range: >= 0 m².
            Source: ISO 13789 / geometric input

    Returns:
        Type: float
        Unit: W/K
        Meaning: Element transmission heat-transfer coefficient.

    Assumptions:
        - The element is not ground-connected and is connected to the outdoor environment.
        - The U-value and area are based on the same dimensional convention.

    Sign convention:
        - The coefficient is non-negative.
        - Heat-flow direction is applied later by monthly temperature differences.

    Unit convention:
        - W/(m²·K) multiplied by m² gives W/K.
        - No implicit unit conversion is performed.

    Applicability:
        - Applies to non-ground building elements connected to the outdoor environment in Clause 6.6.5.2.

    Limitations:
        - Does not calculate the U-value itself.
        - Does not handle adjacent unconditioned-zone adjustment factors.

    Raises:
        ValueError: If U-value or area is negative.

    Examples:
        >>> element_transmission_to_outdoor_w_k(0.2, 50.0)
        10.0

    Tests:
        Unit tests:
            - tests/test_monthly_transmission.py::test_element_transmission_to_outdoor_equation_109
        Validation cases:
            - none_in_v0_9

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    u_value = _as_non_negative_float(u_value_w_m2k, "u_value_w_m2k")
    area = _as_non_negative_float(area_m2, "area_m2")
    return u_value * area


def element_transmission_to_external_unconditioned_w_k(
    adjustment_factor_unconditioned_zone: float,
    u_value_w_m2k: float,
    area_m2: float,
) -> float:
    """
    Summary:
        Calculate the element heat-transfer coefficient through an external-type adjacent thermally unconditioned zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.5.2
        Annex: None
        Equation/Table: Equation (110)
        Audit ID: ISO52016_EQ_110
        Normative status: normative

    Mathematical form:
        H_el = b_ztu * U * A_el.

    Parameters:
        adjustment_factor_unconditioned_zone:
            Type: float
            Unit: dimensionless
            Meaning: Adjustment factor for the adjacent thermally unconditioned zone.
            Valid range: 0 to 1.
            Source: Clause 6.4.5.4 implementation or explicit audited input
        u_value_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Thermal transmittance of the separating element for the relevant heating-mode use.
            Valid range: >= 0 W/(m²·K).
            Source: ISO 13789 or explicit audited input
        area_m2:
            Type: float
            Unit: m²
            Meaning: Area of the building element.
            Valid range: >= 0 m².
            Source: ISO 13789 / geometric input

    Returns:
        Type: float
        Unit: W/K
        Meaning: Adjusted element transmission heat-transfer coefficient.

    Assumptions:
        - The adjacent unconditioned space is classified as external type according to Clause 6.4.5.1.
        - The adjustment factor is already calculated or explicitly supplied.

    Sign convention:
        - The coefficient is non-negative.
        - Directional heat-flow sign is applied later by Equation (106).

    Unit convention:
        - U-value times area gives W/K; b_ztu is dimensionless.
        - No implicit conversion is performed.

    Applicability:
        - Applies to monthly heating-mode element coefficient calculation for external-type adjacent unconditioned zones.

    Limitations:
        - The function does not determine whether the adjacent unconditioned zone is external or internal type.
        - The function does not calculate b_ztu.

    Raises:
        ValueError: If b_ztu is outside 0 to 1 or U-value/area is negative.

    Examples:
        >>> element_transmission_to_external_unconditioned_w_k(0.5, 0.4, 20.0)
        4.0

    Tests:
        Unit tests:
            - tests/test_monthly_transmission.py::test_element_transmission_to_external_unconditioned_equation_110
        Validation cases:
            - none_in_v0_9

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    b_factor = _as_unit_interval_float(adjustment_factor_unconditioned_zone, "adjustment_factor_unconditioned_zone")
    u_value = _as_non_negative_float(u_value_w_m2k, "u_value_w_m2k")
    area = _as_non_negative_float(area_m2, "area_m2")
    return b_factor * u_value * area


def element_transmission_to_internal_unconditioned_w_k(
    adjustment_factor_unconditioned_zone: float,
    transmission_u_value_w_m2k: float,
    area_m2: float,
) -> float:
    """
    Summary:
        Calculate the element heat-transfer coefficient through an internal-type adjacent thermally unconditioned zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.5.2
        Annex: None
        Equation/Table: Equation (111)
        Audit ID: ISO52016_EQ_111
        Normative status: normative

    Mathematical form:
        H_el = (1 - b_ztu) * U_tr * A_el.

    Parameters:
        adjustment_factor_unconditioned_zone:
            Type: float
            Unit: dimensionless
            Meaning: Adjustment factor for the adjacent thermally unconditioned zone.
            Valid range: 0 to 1.
            Source: Clause 6.4.5.4 implementation or explicit audited input
        transmission_u_value_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Thermal transmittance used for the internal-type adjacent unconditioned-zone path.
            Valid range: >= 0 W/(m²·K).
            Source: ISO 13789 or explicit audited input
        area_m2:
            Type: float
            Unit: m²
            Meaning: Area of the building element.
            Valid range: >= 0 m².
            Source: ISO 13789 / geometric input

    Returns:
        Type: float
        Unit: W/K
        Meaning: Adjusted element transmission heat-transfer coefficient.

    Assumptions:
        - The adjacent unconditioned space is classified as internal type according to Clause 6.4.5.1.
        - The adjustment factor is already calculated or explicitly supplied.

    Sign convention:
        - The coefficient is non-negative.
        - Directional heat-flow sign is applied later by Equation (106).

    Unit convention:
        - U-value times area gives W/K; b_ztu is dimensionless.
        - No implicit conversion is performed.

    Applicability:
        - Applies to monthly heating-mode element coefficient calculation for internal-type adjacent unconditioned zones.

    Limitations:
        - The function does not determine whether the adjacent unconditioned zone is external or internal type.
        - The function does not calculate b_ztu.

    Raises:
        ValueError: If b_ztu is outside 0 to 1 or U-value/area is negative.

    Examples:
        >>> element_transmission_to_internal_unconditioned_w_k(0.25, 0.4, 20.0)
        6.0

    Tests:
        Unit tests:
            - tests/test_monthly_transmission.py::test_element_transmission_to_internal_unconditioned_equation_111
        Validation cases:
            - none_in_v0_9

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    b_factor = _as_unit_interval_float(adjustment_factor_unconditioned_zone, "adjustment_factor_unconditioned_zone")
    u_value = _as_non_negative_float(transmission_u_value_w_m2k, "transmission_u_value_w_m2k")
    area = _as_non_negative_float(area_m2, "area_m2")
    return (1.0 - b_factor) * u_value * area


def thermal_bridges_heat_transfer_coefficient_w_k(
    linear_thermal_bridges: Sequence[Mapping[str, float]],
) -> float:
    """
    Summary:
        Calculate the overall heat-transfer coefficient for linear thermal bridges in a thermal zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.5.3
        Annex: None
        Equation/Table: Equation (112)
        Audit ID: ISO52016_EQ_112
        Normative status: normative

    Mathematical form:
        H_tr_tb = sum over thermal bridges k of l_tb_k * Psi_tb_k.

    Parameters:
        linear_thermal_bridges:
            Type: collections.abc.Sequence[collections.abc.Mapping[str, float]]
            Unit: mixed
            Meaning: Thermal-bridge input rows with length_m and linear_thermal_transmittance_w_mk.
            Valid range: Each length_m >= 0 m and each linear_thermal_transmittance_w_mk >= 0 W/(m·K).
            Source: ISO 13789 / explicit audited input

    Returns:
        Type: float
        Unit: W/K
        Meaning: Overall heat-transfer coefficient for thermal bridges in the thermal zone.

    Assumptions:
        - Thermal-bridge lengths and linear transmittances are based on the same dimensional convention.
        - Ground-floor edge thermal bridges are included in the provided list where applicable.

    Sign convention:
        - The coefficient is non-negative.
        - Directional heat-flow sign is applied later by monthly temperature differences.

    Unit convention:
        - m multiplied by W/(m·K) gives W/K.
        - No implicit conversion is performed.

    Applicability:
        - Applies to Clause 6.6.5.3 where thermal bridges are calculated by summing linear bridge contributions.

    Limitations:
        - Alternatively, ISO 13789 may provide a direct overall value; this function only implements the summation route.
        - Point thermal bridges are not represented in this v0.9 helper.

    Raises:
        ValueError: If required keys are missing or if length/transmittance values are negative.

    Examples:
        >>> thermal_bridges_heat_transfer_coefficient_w_k([{"length_m": 10.0, "linear_thermal_transmittance_w_mk": 0.05}])
        0.5

    Tests:
        Unit tests:
            - tests/test_monthly_transmission.py::test_thermal_bridges_equation_112
        Validation cases:
            - none_in_v0_9

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    total = 0.0
    for index, bridge in enumerate(linear_thermal_bridges):
        if "length_m" not in bridge:
            raise ValueError(f"linear_thermal_bridges[{index}] missing length_m")
        if "linear_thermal_transmittance_w_mk" not in bridge:
            raise ValueError(f"linear_thermal_bridges[{index}] missing linear_thermal_transmittance_w_mk")
        length = _as_non_negative_float(bridge["length_m"], f"linear_thermal_bridges[{index}].length_m")
        psi = _as_non_negative_float(bridge["linear_thermal_transmittance_w_mk"], f"linear_thermal_bridges[{index}].linear_thermal_transmittance_w_mk")
        total += length * psi
    return total


def summarize_monthly_transmission_heat_transfer_6_6_5(input_data: Mapping[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Evaluate the implemented Clause 6.6.5 monthly transmission helper block from a case-input mapping.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.5
        Annex: None
        Equation/Table: Equations (106) to (112)
        Audit ID: ISO52016_PROC_665_MONTHLY_TRANSMISSION_SUMMARY
        Normative status: implementation wrapper for normative equations

    Mathematical form:
        Element coefficients are calculated or read, thermal bridges are summed, the excluding-ground coefficient is aggregated, and monthly heating/cooling transmission kWh are evaluated.

    Parameters:
        input_data:
            Type: collections.abc.Mapping[str, Any]
            Unit: mixed
            Meaning: Case-data mapping for the monthly transmission precheck block.
            Valid range: Must contain zone_id, duration_h, temperatures, ground coefficient, element coefficients or element definitions, and optional thermal bridges.
            Source: examples/minimal_case_example.json or user JSON input validated by run_case.py

    Returns:
        Type: dict[str, Any]
        Unit: mixed
        Meaning: Calculated element coefficients, thermal bridge coefficient, excluding-ground coefficients, and monthly heating/cooling transmission heat transfer.

    Assumptions:
        - This wrapper is a package runner convenience and is not itself a separate standard equation.
        - Each element definition states its connection_type explicitly; no classification is inferred.

    Sign convention:
        - Element coefficients are non-negative.
        - Monthly transmission heat transfer is signed positive from inside to outside.

    Unit convention:
        - Heat-transfer coefficients use W/K.
        - Monthly heat quantities use kWh.
        - Duration is supplied in hours.

    Applicability:
        - Applies to the v0.9 runnable example and to audited prechecks for Clause 6.6.5.

    Limitations:
        - Does not calculate ISO 13789 U-values, ground heat-transfer coefficients, or Annex G dynamic-window weighted U-values.
        - Does not apply national/default choices silently.

    Raises:
        ValueError: If required keys are missing, connection_type is unsupported, or numeric validation fails.

    Examples:
        >>> summarize_monthly_transmission_heat_transfer_6_6_5({"zone_id": "ZT1", "element_heat_transfer_coefficients_heating_w_k": [10.0], "element_heat_transfer_coefficients_cooling_w_k": [10.0], "thermal_bridges": [], "ground_heat_transfer_coefficient_w_k": 5.0, "calculation_temperature_heating_c": 20.0, "calculation_temperature_cooling_c": 26.0, "monthly_external_air_temperature_c": 5.0, "annual_external_air_temperature_c": 10.0, "duration_h": 744.0})["heating_transmission_heat_transfer_kwh"]
        595.2

    Tests:
        Unit tests:
            - tests/test_monthly_transmission.py::test_summarize_monthly_transmission_6_6_5_precheck
        Validation cases:
            - none_in_v0_9

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    zone_id = input_data.get("zone_id")
    if not isinstance(zone_id, str) or not zone_id:
        raise ValueError("zone_id must be a non-empty string")

    thermal_bridges = input_data.get("thermal_bridges", [])
    h_tb = thermal_bridges_heat_transfer_coefficient_w_k(thermal_bridges)

    heating_element_coeffs: list[float]
    cooling_element_coeffs: list[float]
    element_details: list[dict[str, Any]] = []

    if "elements" in input_data:
        heating_element_coeffs = []
        cooling_element_coeffs = []
        elements = input_data["elements"]
        if not isinstance(elements, Sequence) or isinstance(elements, (str, bytes)):
            raise ValueError("elements must be a sequence of mappings")
        for index, element in enumerate(elements):
            if not isinstance(element, Mapping):
                raise ValueError(f"elements[{index}] must be a mapping")
            connection_type = element.get("connection_type")
            area_m2 = element.get("area_m2")
            if connection_type == "outdoor":
                h_h = element_transmission_to_outdoor_w_k(element.get("u_value_heating_w_m2k", element.get("u_value_w_m2k")), area_m2)
                h_c = element_transmission_to_outdoor_w_k(element.get("u_value_cooling_w_m2k", element.get("u_value_w_m2k")), area_m2)
            elif connection_type == "external_unconditioned":
                b_factor = element.get("adjustment_factor_unconditioned_zone")
                h_h = element_transmission_to_external_unconditioned_w_k(b_factor, element.get("u_value_heating_w_m2k", element.get("u_value_w_m2k")), area_m2)
                h_c = element_transmission_to_external_unconditioned_w_k(b_factor, element.get("u_value_cooling_w_m2k", element.get("u_value_w_m2k")), area_m2)
            elif connection_type == "internal_unconditioned":
                b_factor = element.get("adjustment_factor_unconditioned_zone")
                h_h = element_transmission_to_internal_unconditioned_w_k(b_factor, element.get("u_value_heating_w_m2k", element.get("u_value_w_m2k")), area_m2)
                h_c = element_transmission_to_internal_unconditioned_w_k(b_factor, element.get("u_value_cooling_w_m2k", element.get("u_value_w_m2k")), area_m2)
            else:
                raise ValueError(f"elements[{index}].connection_type is unsupported: {connection_type!r}")
            heating_element_coeffs.append(h_h)
            cooling_element_coeffs.append(h_c)
            element_details.append({"element_id": element.get("element_id", f"element_{index}"), "connection_type": connection_type, "heating_heat_transfer_w_k": h_h, "cooling_heat_transfer_w_k": h_c})
    else:
        heating_element_coeffs = list(input_data.get("element_heat_transfer_coefficients_heating_w_k", []))
        cooling_element_coeffs = list(input_data.get("element_heat_transfer_coefficients_cooling_w_k", []))
        element_details = [
            {"element_id": f"heating_input_{index}", "connection_type": "explicit_coefficient", "heating_heat_transfer_w_k": value}
            for index, value in enumerate(heating_element_coeffs)
        ]

    h_h_excl = monthly_transmission_coefficient_excluding_ground_w_k(heating_element_coeffs, h_tb)
    h_c_excl = monthly_transmission_coefficient_excluding_ground_w_k(cooling_element_coeffs, h_tb)
    q_h = monthly_transmission_heat_transfer_heating_kwh(
        h_h_excl,
        input_data["ground_heat_transfer_coefficient_w_k"],
        input_data["calculation_temperature_heating_c"],
        input_data["monthly_external_air_temperature_c"],
        input_data["annual_external_air_temperature_c"],
        input_data["duration_h"],
    )
    q_c = monthly_transmission_heat_transfer_cooling_kwh(
        h_c_excl,
        input_data["ground_heat_transfer_coefficient_w_k"],
        input_data["calculation_temperature_cooling_c"],
        input_data["monthly_external_air_temperature_c"],
        input_data["annual_external_air_temperature_c"],
        input_data["duration_h"],
    )
    return {
        "zone_id": zone_id,
        "element_coefficients_heating_w_k": heating_element_coeffs,
        "element_coefficients_cooling_w_k": cooling_element_coeffs,
        "element_details": element_details,
        "thermal_bridge_heat_transfer_w_k": h_tb,
        "heating_transmission_coefficient_excluding_ground_w_k": h_h_excl,
        "cooling_transmission_coefficient_excluding_ground_w_k": h_c_excl,
        "heating_transmission_heat_transfer_kwh": q_h,
        "cooling_transmission_heat_transfer_kwh": q_c,
        "status": "clause_6_6_5_monthly_transmission_helper_calculated_from_explicit_input_terms",
    }
