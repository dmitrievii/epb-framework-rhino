"""Monthly energy-need core helpers for ISO 52016-1 Clause 6.6.4.

This module starts the monthly calculation method with the formula block that
combines already-calculated monthly transmission, ventilation, internal-gain,
solar-gain, and utilization-factor terms. It does not yet calculate those
upstream terms from Clauses 6.6.5 to 6.6.10.
"""

from __future__ import annotations

from collections.abc import Sequence
from typing import Any


def _as_non_negative_float(value: float, name: str) -> float:
    number = float(value)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _as_float(value: float, name: str) -> float:
    try:
        return float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc


def _as_unit_interval_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if not 0.0 <= number <= 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def _as_utilization_factor(value: float, name: str) -> float:
    number = _as_float(value, name)
    if not -1.0 <= number <= 1.0:
        raise ValueError(f"{name} must be between -1 and 1")
    return number


def _validate_monthly_values(monthly_values_kwh: Sequence[float], name: str) -> list[float]:
    values = list(monthly_values_kwh)
    if len(values) != 12:
        raise ValueError(f"{name} must contain exactly 12 monthly values")
    return [_as_non_negative_float(value, f"{name}[{index}]") for index, value in enumerate(values)]


def annual_heating_need_kwh(monthly_heating_needs_kwh: Sequence[float]) -> float:
    """
    Summary:
        Calculate annual sensible energy need for heating by summing twelve monthly heating needs.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4.2
        Annex: None
        Equation/Table: Equation (95)
        Audit ID: ISO52016_EQ_95
        Normative status: normative

    Mathematical form:
        Q_H_nd_an = sum over months m of Q_H_nd_m.

    Parameters:
        monthly_heating_needs_kwh:
            Type: collections.abc.Sequence[float]
            Unit: kWh
            Meaning: Twelve monthly sensible energy needs for heating for one thermally conditioned zone.
            Valid range: Exactly 12 values; each value >= 0 kWh.
            Source: monthly_heating_need_no_long_unoccupied_period_kwh or future Clause 6.6.11.5 implementation

    Returns:
        Type: float
        Unit: kWh
        Meaning: Annual sensible energy need for heating for the thermally conditioned zone.

    Assumptions:
        - The input sequence already represents the twelve calendar months in the same assessment year.
        - Long-unoccupied-period months, if any, were calculated upstream according to the applicable procedure.

    Sign convention:
        - Heating energy need is non-negative.
        - Heat delivered to the zone for heating is reported as a positive need.

    Unit convention:
        - Monthly and annual quantities are kWh.
        - No implicit conversion from W, Wh, or MJ is performed.

    Applicability:
        - Applies to the monthly calculation method for a thermally conditioned zone.

    Limitations:
        - This function does not calculate any monthly heating need; it only performs the annual aggregation.
        - It does not check whether months with long unoccupied periods were treated according to Clause 6.6.11.5.

    Raises:
        ValueError: If the input does not contain exactly twelve non-negative numeric values.

    Examples:
        >>> annual_heating_need_kwh([10.0] * 12)
        120.0

    Tests:
        Unit tests:
            - tests/test_monthly_energy.py::test_annual_heating_need_equation_95_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_8

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return sum(_validate_monthly_values(monthly_heating_needs_kwh, "monthly_heating_needs_kwh"))


def monthly_heating_need_no_long_unoccupied_period_kwh(
    heat_balance_ratio_heating: float,
    total_heat_transfer_heating_kwh: float,
    gain_utilization_factor_heating: float,
    total_heat_gains_heating_kwh: float,
) -> float:
    """
    Summary:
        Calculate monthly sensible heating need for a month without a long unoccupied period.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4.2
        Annex: None
        Equation/Table: Equations (96), (97), and (98)
        Audit ID: ISO52016_EQ_96 / ISO52016_EQ_97 / ISO52016_EQ_98
        Normative status: normative

    Mathematical form:
        If gamma_H <= 0 and Q_H_gn > 0, Q_H_nd = 0; otherwise Q_H_nd = Q_H_ht - eta_H_gn * Q_H_gn.

    Parameters:
        heat_balance_ratio_heating:
            Type: float
            Unit: dimensionless
            Meaning: Heat-balance ratio for heating mode.
            Valid range: Numeric value.
            Source: future Clause 6.6.10.2 implementation or explicit audited input
        total_heat_transfer_heating_kwh:
            Type: float
            Unit: kWh
            Meaning: Total monthly heat transfer for heating mode.
            Valid range: Numeric kWh; may be negative when the monthly mean outdoor/sol-air boundary gives heat-transfer gain in heating mode.
            Source: total_heat_transfer_heating_kwh
        gain_utilization_factor_heating:
            Type: float
            Unit: dimensionless
            Meaning: Gain utilization factor for heating.
            Valid range: -1 to 1.
            Source: future Clause 6.6.10.2 implementation or explicit audited input
        total_heat_gains_heating_kwh:
            Type: float
            Unit: kWh
            Meaning: Total monthly heat gains for heating mode.
            Valid range: >= 0 kWh.
            Source: total_heat_gains_heating_kwh

    Returns:
        Type: float
        Unit: kWh
        Meaning: Monthly sensible energy need for heating for the thermally conditioned zone.

    Assumptions:
        - The month has no long unoccupied period.
        - Heat-transfer, heat-gain, and utilization-factor terms are already calculated upstream.

    Sign convention:
        - Heating need is positive when heat must be supplied to maintain the heating set-point.
        - This function applies the zero-need guards stated in Equations (96) and (97).

    Unit convention:
        - Heat-transfer and heat-gain quantities are monthly kWh.
        - The heat-balance ratio and utilization factor are dimensionless.

    Applicability:
        - Applies to Clause 6.6.4.2 monthly heating mode for months without a long unoccupied period.

    Limitations:
        - Months with long unoccupied periods are not handled here and require Clause 6.6.11.5.
        - This function does not calculate the heat-balance ratio or utilization factor.

    Raises:
        ValueError: If heat-gain input is negative, or if utilization factor is outside -1 to 1; signed heat-transfer input is allowed for monthly heating mode.

    Examples:
        >>> monthly_heating_need_no_long_unoccupied_period_kwh(1.0, 100.0, 0.5, 40.0)
        80.0

    Tests:
        Unit tests:
            - tests/test_monthly_energy.py::test_monthly_heating_need_equations_96_97_98_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_8

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    gamma = _as_float(heat_balance_ratio_heating, "heat_balance_ratio_heating")
    q_ht = _as_float(total_heat_transfer_heating_kwh, "total_heat_transfer_heating_kwh")
    eta = _as_utilization_factor(gain_utilization_factor_heating, "gain_utilization_factor_heating")
    q_gn = _as_non_negative_float(total_heat_gains_heating_kwh, "total_heat_gains_heating_kwh")
    if gamma <= 0.0 and q_gn > 0.0:
        return 0.0
    return q_ht - eta * q_gn


def annual_cooling_need_kwh(monthly_cooling_needs_kwh: Sequence[float]) -> float:
    """
    Summary:
        Calculate annual sensible energy need for cooling by summing twelve monthly cooling needs.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4.3
        Annex: None
        Equation/Table: Equation (99)
        Audit ID: ISO52016_EQ_99
        Normative status: normative

    Mathematical form:
        Q_C_nd_an = sum over months m of Q_C_nd_m.

    Parameters:
        monthly_cooling_needs_kwh:
            Type: collections.abc.Sequence[float]
            Unit: kWh
            Meaning: Twelve monthly sensible energy needs for cooling for one thermally conditioned zone.
            Valid range: Exactly 12 values; each value >= 0 kWh.
            Source: monthly_cooling_need_no_long_unoccupied_period_kwh or future Clause 6.6.11.5 implementation

    Returns:
        Type: float
        Unit: kWh
        Meaning: Annual sensible energy need for cooling for the thermally conditioned zone.

    Assumptions:
        - The input sequence already represents the twelve calendar months in the same assessment year.
        - Long-unoccupied-period months, if any, were calculated upstream according to the applicable procedure.

    Sign convention:
        - Cooling energy need is non-negative.
        - Heat extracted from the zone for cooling is reported as a positive need.

    Unit convention:
        - Monthly and annual quantities are kWh.
        - No implicit conversion from W, Wh, or MJ is performed.

    Applicability:
        - Applies to the monthly calculation method for a thermally conditioned zone.

    Limitations:
        - This function does not calculate any monthly cooling need; it only performs the annual aggregation.
        - It does not check whether months with long unoccupied periods were treated according to Clause 6.6.11.5.

    Raises:
        ValueError: If the input does not contain exactly twelve non-negative numeric values.

    Examples:
        >>> annual_cooling_need_kwh([5.0] * 12)
        60.0

    Tests:
        Unit tests:
            - tests/test_monthly_energy.py::test_annual_cooling_need_equation_99_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_8

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return sum(_validate_monthly_values(monthly_cooling_needs_kwh, "monthly_cooling_needs_kwh"))


def monthly_cooling_need_no_long_unoccupied_period_kwh(
    heat_balance_ratio_cooling: float,
    total_heat_gains_cooling_kwh: float,
    heat_transfer_utilization_factor_cooling: float,
    total_heat_transfer_cooling_kwh: float,
    intermittent_cooling_reduction_factor: float,
) -> float:
    """
    Summary:
        Calculate monthly sensible cooling need for a month without a long unoccupied period.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4.3
        Annex: None
        Equation/Table: Equations (100) and (101)
        Audit ID: ISO52016_EQ_100 / ISO52016_EQ_101
        Normative status: normative

    Mathematical form:
        If 1/gamma_C > 2, Q_C_nd = 0; else Q_C_nd = a_C_red * (Q_C_gn - eta_C_ht * Q_C_ht).

    Parameters:
        heat_balance_ratio_cooling:
            Type: float
            Unit: dimensionless
            Meaning: Heat-balance ratio for cooling mode.
            Valid range: Numeric value; zero is treated as the limiting case giving zero need.
            Source: future Clause 6.6.10.3 implementation or explicit audited input
        total_heat_gains_cooling_kwh:
            Type: float
            Unit: kWh
            Meaning: Total monthly heat gains for cooling mode.
            Valid range: >= 0 kWh.
            Source: total_heat_gains_cooling_kwh
        heat_transfer_utilization_factor_cooling:
            Type: float
            Unit: dimensionless
            Meaning: Heat-transfer utilization factor for cooling.
            Valid range: -1 to 1.
            Source: future Clause 6.6.10.3 implementation or explicit audited input
        total_heat_transfer_cooling_kwh:
            Type: float
            Unit: kWh
            Meaning: Total monthly heat transfer for cooling mode.
            Valid range: >= 0 kWh.
            Source: total_heat_transfer_cooling_kwh
        intermittent_cooling_reduction_factor:
            Type: float
            Unit: dimensionless
            Meaning: Reduction factor for intermittent cooling.
            Valid range: 0 to 1.
            Source: future Clause 6.6.11.4 implementation or explicit audited input

    Returns:
        Type: float
        Unit: kWh
        Meaning: Monthly sensible energy need for cooling for the thermally conditioned zone.

    Assumptions:
        - The month has no long unoccupied period.
        - Heat-gain, heat-transfer, utilization-factor, and intermittent-cooling terms are already calculated upstream.

    Sign convention:
        - Cooling need is positive when heat must be extracted to maintain the cooling set-point.
        - This function applies the zero-need guard stated in Equation (100).

    Unit convention:
        - Heat-transfer and heat-gain quantities are monthly kWh.
        - The heat-balance ratio, utilization factor, and reduction factor are dimensionless.

    Applicability:
        - Applies to Clause 6.6.4.3 monthly cooling mode for months without a long unoccupied period.

    Limitations:
        - Months with long unoccupied periods are not handled here and require Clause 6.6.11.5.
        - This function does not calculate the heat-balance ratio, utilization factor, or reduction factor.

    Raises:
        ValueError: If heat-transfer or heat-gain inputs are negative, utilization factor is outside -1 to 1, or reduction factor is outside 0 to 1.

    Examples:
        >>> monthly_cooling_need_no_long_unoccupied_period_kwh(1.0, 100.0, 0.5, 40.0, 0.8)
        64.0

    Tests:
        Unit tests:
            - tests/test_monthly_energy.py::test_monthly_cooling_need_equations_100_101_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_8

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    gamma = _as_float(heat_balance_ratio_cooling, "heat_balance_ratio_cooling")
    q_gn = _as_non_negative_float(total_heat_gains_cooling_kwh, "total_heat_gains_cooling_kwh")
    eta = _as_utilization_factor(heat_transfer_utilization_factor_cooling, "heat_transfer_utilization_factor_cooling")
    q_ht = _as_non_negative_float(total_heat_transfer_cooling_kwh, "total_heat_transfer_cooling_kwh")
    a_red = _as_unit_interval_float(intermittent_cooling_reduction_factor, "intermittent_cooling_reduction_factor")
    if gamma == 0.0:
        return 0.0
    if (1.0 / gamma) > 2.0:
        return 0.0
    return a_red * (q_gn - eta * q_ht)


def total_heat_transfer_heating_kwh(
    transmission_heat_transfer_heating_kwh: float,
    ventilation_heat_transfer_heating_kwh: float,
) -> float:
    """
    Summary:
        Calculate total monthly heat transfer for heating mode from transmission and ventilation terms.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4.4
        Annex: None
        Equation/Table: Equation (102)
        Audit ID: ISO52016_EQ_102
        Normative status: normative

    Mathematical form:
        Q_H_ht_m = Q_H_tr_m + Q_H_ve_m.

    Parameters:
        transmission_heat_transfer_heating_kwh:
            Type: float
            Unit: kWh
            Meaning: Monthly heat transfer by transmission for heating mode.
            Valid range: >= 0 kWh.
            Source: future Clause 6.6.5 implementation or explicit audited input
        ventilation_heat_transfer_heating_kwh:
            Type: float
            Unit: kWh
            Meaning: Monthly heat transfer by ventilation for heating mode.
            Valid range: >= 0 kWh.
            Source: future Clause 6.6.6 implementation or explicit audited input

    Returns:
        Type: float
        Unit: kWh
        Meaning: Total monthly heat transfer for heating mode.

    Assumptions:
        - Input terms already use the heating-mode boundary conditions for the same zone and month.
        - Upstream transmission and ventilation calculations have already been completed.

    Sign convention:
        - Heat transfer terms are supplied as non-negative monthly quantities.
        - Heat loss potential in heating mode is represented as positive transfer.

    Unit convention:
        - Inputs and return value are kWh per month.
        - No W-to-kWh conversion is performed.

    Applicability:
        - Applies to the monthly method after Clause 6.6.5 and 6.6.6 terms are available.

    Limitations:
        - This function does not calculate transmission or ventilation coefficients.
        - It does not apply coupled-zone corrections or unoccupied-period procedures.

    Raises:
        ValueError: If either input is negative.

    Examples:
        >>> total_heat_transfer_heating_kwh(80.0, 20.0)
        100.0

    Tests:
        Unit tests:
            - tests/test_monthly_energy.py::test_total_heat_transfer_heating_equation_102_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_8

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    q_tr = _as_non_negative_float(transmission_heat_transfer_heating_kwh, "transmission_heat_transfer_heating_kwh")
    q_ve = _as_non_negative_float(ventilation_heat_transfer_heating_kwh, "ventilation_heat_transfer_heating_kwh")
    return q_tr + q_ve


def total_heat_transfer_cooling_kwh(
    transmission_heat_transfer_cooling_kwh: float,
    ventilation_heat_transfer_cooling_kwh: float,
) -> float:
    """
    Summary:
        Calculate total monthly heat transfer for cooling mode from transmission and ventilation terms.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4.4
        Annex: None
        Equation/Table: Equation (103)
        Audit ID: ISO52016_EQ_103
        Normative status: normative

    Mathematical form:
        Q_C_ht_m = Q_C_tr_m + Q_C_ve_m.

    Parameters:
        transmission_heat_transfer_cooling_kwh:
            Type: float
            Unit: kWh
            Meaning: Monthly heat transfer by transmission for cooling mode.
            Valid range: >= 0 kWh.
            Source: future Clause 6.6.5 implementation or explicit audited input
        ventilation_heat_transfer_cooling_kwh:
            Type: float
            Unit: kWh
            Meaning: Monthly heat transfer by ventilation for cooling mode.
            Valid range: >= 0 kWh.
            Source: future Clause 6.6.6 implementation or explicit audited input

    Returns:
        Type: float
        Unit: kWh
        Meaning: Total monthly heat transfer for cooling mode.

    Assumptions:
        - Input terms already use the cooling-mode boundary conditions for the same zone and month.
        - Upstream transmission and ventilation calculations have already been completed.

    Sign convention:
        - Heat transfer terms are supplied as non-negative monthly quantities.
        - Heat removal potential in cooling mode is represented as a positive transfer term.

    Unit convention:
        - Inputs and return value are kWh per month.
        - No W-to-kWh conversion is performed.

    Applicability:
        - Applies to the monthly method after Clause 6.6.5 and 6.6.6 terms are available.

    Limitations:
        - This function does not calculate transmission or ventilation coefficients.
        - It does not apply coupled-zone corrections or unoccupied-period procedures.

    Raises:
        ValueError: If either input is negative.

    Examples:
        >>> total_heat_transfer_cooling_kwh(60.0, 10.0)
        70.0

    Tests:
        Unit tests:
            - tests/test_monthly_energy.py::test_total_heat_transfer_cooling_equation_103_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_8

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    q_tr = _as_non_negative_float(transmission_heat_transfer_cooling_kwh, "transmission_heat_transfer_cooling_kwh")
    q_ve = _as_non_negative_float(ventilation_heat_transfer_cooling_kwh, "ventilation_heat_transfer_cooling_kwh")
    return q_tr + q_ve


def total_heat_gains_heating_kwh(
    internal_heat_gains_heating_kwh: float,
    solar_heat_gains_heating_kwh: float,
) -> float:
    """
    Summary:
        Calculate total monthly heat gains for heating mode from internal and solar heat gains.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4.4
        Annex: None
        Equation/Table: Equation (104)
        Audit ID: ISO52016_EQ_104
        Normative status: normative

    Mathematical form:
        Q_H_gn_m = Q_H_int_m + Q_H_sol_m.

    Parameters:
        internal_heat_gains_heating_kwh:
            Type: float
            Unit: kWh
            Meaning: Sum of internal heat gains for heating mode.
            Valid range: >= 0 kWh.
            Source: future Clause 6.6.7 implementation or explicit audited input
        solar_heat_gains_heating_kwh:
            Type: float
            Unit: kWh
            Meaning: Sum of solar heat gains for heating mode.
            Valid range: >= 0 kWh.
            Source: future Clause 6.6.8 implementation or explicit audited input

    Returns:
        Type: float
        Unit: kWh
        Meaning: Total monthly heat gains for heating mode.

    Assumptions:
        - Internal and solar gains were calculated for the same zone, month, and heating-mode assumptions.
        - Any recoverable system losses included as internal gains have already been handled upstream.

    Sign convention:
        - Positive gains reduce heating need.
        - This function accepts only non-negative gain quantities in v0.8.

    Unit convention:
        - Inputs and return value are kWh per month.
        - No W-to-kWh conversion is performed.

    Applicability:
        - Applies to monthly heating-mode energy-need calculation once Clause 6.6.7 and 6.6.8 terms are available.

    Limitations:
        - Negative heat gains or sinks are not represented by this v0.8 helper.
        - This function does not calculate internal or solar gains.

    Raises:
        ValueError: If either input is negative.

    Examples:
        >>> total_heat_gains_heating_kwh(30.0, 15.0)
        45.0

    Tests:
        Unit tests:
            - tests/test_monthly_energy.py::test_total_heat_gains_heating_equation_104_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_8

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    q_int = _as_non_negative_float(internal_heat_gains_heating_kwh, "internal_heat_gains_heating_kwh")
    q_sol = _as_non_negative_float(solar_heat_gains_heating_kwh, "solar_heat_gains_heating_kwh")
    return q_int + q_sol


def total_heat_gains_cooling_kwh(
    internal_heat_gains_cooling_kwh: float,
    solar_heat_gains_cooling_kwh: float,
) -> float:
    """
    Summary:
        Calculate total monthly heat gains for cooling mode from internal and solar heat gains.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4.4
        Annex: None
        Equation/Table: Equation (105)
        Audit ID: ISO52016_EQ_105
        Normative status: normative

    Mathematical form:
        Q_C_gn_m = Q_C_int_m + Q_C_sol_m.

    Parameters:
        internal_heat_gains_cooling_kwh:
            Type: float
            Unit: kWh
            Meaning: Sum of internal heat gains for cooling mode.
            Valid range: >= 0 kWh.
            Source: future Clause 6.6.7 implementation or explicit audited input
        solar_heat_gains_cooling_kwh:
            Type: float
            Unit: kWh
            Meaning: Sum of solar heat gains for cooling mode.
            Valid range: >= 0 kWh.
            Source: future Clause 6.6.8 implementation or explicit audited input

    Returns:
        Type: float
        Unit: kWh
        Meaning: Total monthly heat gains for cooling mode.

    Assumptions:
        - Internal and solar gains were calculated for the same zone, month, and cooling-mode assumptions.
        - Any recoverable system losses included as internal gains have already been handled upstream.

    Sign convention:
        - Positive gains increase cooling need.
        - This function accepts only non-negative gain quantities in v0.8.

    Unit convention:
        - Inputs and return value are kWh per month.
        - No W-to-kWh conversion is performed.

    Applicability:
        - Applies to monthly cooling-mode energy-need calculation once Clause 6.6.7 and 6.6.8 terms are available.

    Limitations:
        - Negative heat gains or sinks are not represented by this v0.8 helper.
        - This function does not calculate internal or solar gains.

    Raises:
        ValueError: If either input is negative.

    Examples:
        >>> total_heat_gains_cooling_kwh(40.0, 20.0)
        60.0

    Tests:
        Unit tests:
            - tests/test_monthly_energy.py::test_total_heat_gains_cooling_equation_105_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_8

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    q_int = _as_non_negative_float(internal_heat_gains_cooling_kwh, "internal_heat_gains_cooling_kwh")
    q_sol = _as_non_negative_float(solar_heat_gains_cooling_kwh, "solar_heat_gains_cooling_kwh")
    return q_int + q_sol


def summarize_monthly_energy_need_core_6_6_4(inputs: dict[str, Any]) -> dict[str, float]:
    """
    Summary:
        Evaluate the Clause 6.6.4 monthly heating and cooling core from explicitly supplied upstream monthly terms.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4
        Annex: None
        Equation/Table: Equations (95) to (105)
        Audit ID: ISO52016_PROC_664_MONTHLY_CORE_WRAPPER
        Normative status: implementation wrapper around normative equations

    Mathematical form:
        Applies Equations (102) to (105), then Equations (96) to (101), and aggregates with Equations (95) and (99) when twelve monthly values are supplied.

    Parameters:
        inputs:
            Type: dict[str, Any]
            Unit: mixed explicit units
            Meaning: Explicit heating/cooling heat-transfer, heat-gain, heat-balance-ratio, utilization-factor, and reduction-factor inputs.
            Valid range: Required keys must contain numeric values in the units documented by the formula-level functions.
            Source: user-facing JSON case input or calling application

    Returns:
        Type: dict[str, float]
        Unit: kWh and dimensionless values
        Meaning: Calculated intermediate totals and monthly/annual heating and cooling need values.

    Assumptions:
        - The supplied monthly terms are already calculated according to the correct heating or cooling mode.
        - The supplied month has no long unoccupied period.

    Sign convention:
        - Heating need is positive heat supplied to the zone.
        - Cooling need is positive heat extracted from the zone.

    Unit convention:
        - Heat-transfer, heat-gain, and need quantities are kWh for the month or year.
        - Ratios and utilization factors are dimensionless.

    Applicability:
        - Valid as a transparent runner wrapper for the v0.8 Clause 6.6.4 start implementation.

    Limitations:
        - This wrapper is not a full monthly model and does not calculate Clauses 6.6.5 to 6.6.11.
        - Annual results are returned only when optional twelve-month arrays are supplied.

    Raises:
        KeyError: If a required input key is missing.
        ValueError: If a numeric value violates the formula-level validation rules.

    Examples:
        >>> summarize_monthly_energy_need_core_6_6_4({'q_h_tr_kwh': 80, 'q_h_ve_kwh': 20, 'q_h_int_kwh': 15, 'q_h_sol_kwh': 25, 'gamma_h': 1, 'eta_h_gn': 0.5, 'q_c_tr_kwh': 40, 'q_c_ve_kwh': 10, 'q_c_int_kwh': 50, 'q_c_sol_kwh': 30, 'gamma_c': 1, 'eta_c_ht': 0.5, 'a_c_red': 0.8})['monthly_heating_need_kwh']
        80.0

    Tests:
        Unit tests:
            - tests/test_monthly_energy.py::test_summarize_monthly_energy_need_core_6_6_4
        Validation cases:
            - minimal_case_monthly_core_precheck

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    q_h_ht = total_heat_transfer_heating_kwh(inputs["q_h_tr_kwh"], inputs["q_h_ve_kwh"])
    q_h_gn = total_heat_gains_heating_kwh(inputs["q_h_int_kwh"], inputs["q_h_sol_kwh"])
    q_h_nd = monthly_heating_need_no_long_unoccupied_period_kwh(inputs["gamma_h"], q_h_ht, inputs["eta_h_gn"], q_h_gn)

    q_c_ht = total_heat_transfer_cooling_kwh(inputs["q_c_tr_kwh"], inputs["q_c_ve_kwh"])
    q_c_gn = total_heat_gains_cooling_kwh(inputs["q_c_int_kwh"], inputs["q_c_sol_kwh"])
    q_c_nd = monthly_cooling_need_no_long_unoccupied_period_kwh(inputs["gamma_c"], q_c_gn, inputs["eta_c_ht"], q_c_ht, inputs["a_c_red"])

    result: dict[str, float] = {
        "total_heat_transfer_heating_kwh": q_h_ht,
        "total_heat_gains_heating_kwh": q_h_gn,
        "monthly_heating_need_kwh": q_h_nd,
        "total_heat_transfer_cooling_kwh": q_c_ht,
        "total_heat_gains_cooling_kwh": q_c_gn,
        "monthly_cooling_need_kwh": q_c_nd,
    }
    if "monthly_heating_needs_kwh" in inputs:
        result["annual_heating_need_kwh"] = annual_heating_need_kwh(inputs["monthly_heating_needs_kwh"])
    if "monthly_cooling_needs_kwh" in inputs:
        result["annual_cooling_need_kwh"] = annual_cooling_need_kwh(inputs["monthly_cooling_needs_kwh"])
    return result
