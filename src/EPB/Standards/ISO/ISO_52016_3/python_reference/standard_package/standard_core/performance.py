"""Post-processing performance indicators for ISO 52016-3 Clause 6.10."""

from __future__ import annotations

from collections.abc import Sequence
from typing import Literal


def _as_float_list(values: Sequence[float], name: str) -> list[float]:
    if isinstance(values, (str, bytes)):
        raise TypeError(f"{name} must be a sequence of numbers, not text")
    result = [float(value) for value in values]
    if not result:
        raise ValueError(f"{name} must not be empty")
    return result


def _validate_same_length(left: Sequence[object], right: Sequence[object], left_name: str, right_name: str) -> None:
    if len(left) != len(right):
        raise ValueError(f"{left_name} and {right_name} must have the same length")


def relative_difference_percent(case_value: float, reference_value: float) -> float:
    """
    Summary:
        Calculate the relative difference of a case value against a reference value.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.10
        Annex: none
        Equation/Table: Table 6 relative KPI definitions
        Audit ID: ISO52016-3-PROC-015 / ISO52016-3-PROC-016
        Normative status: normative

    Mathematical form:
        d_percent = 100 * (case_value - reference_value) / reference_value.

    Parameters:
        case_value:
            Type: float
            Unit: same as reference_value
            Meaning: Indicator value for the adaptive-element case.
            Valid range: Any finite value for which the indicator is meaningful.
            Source: post-processing input
        reference_value:
            Type: float
            Unit: same as case_value
            Meaning: Indicator value for the reference case.
            Valid range: Non-zero for relative-difference calculation.
            Source: reference-element or baseline-control calculation

    Returns:
        Type: float
        Unit: percent
        Meaning: Relative difference against the reference value.

    Assumptions:
        - The reference value is the denominator used for the relative indicator.
        - The caller has selected comparable adaptive and reference cases.

    Sign convention:
        - Positive means the case value is larger than the reference value.
        - Negative means the case value is smaller than the reference value.

    Unit convention:
        - Input values shall have identical units.
        - The returned value is percent.

    Applicability:
        - Applicable to ISO 52016-3 relative annual energy-need and temperature-exceedance indicators.

    Limitations:
        - A zero reference value makes the relative indicator undefined and is rejected.

    Raises:
        ValueError: If reference_value is zero.

    Examples:
        >>> relative_difference_percent(90.0, 100.0)
        -10.0

    Tests:
        Unit tests:
            - tests/test_performance_indicators.py::test_relative_difference_percent_normal_case
            - tests/test_performance_indicators.py::test_relative_difference_percent_rejects_zero_reference
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if reference_value == 0:
        raise ValueError("reference_value must not be zero for a relative difference")
    return float(100.0 * (case_value - reference_value) / reference_value)


def energy_need_difference(
    case_energy_need_kwh_m2a: float,
    reference_energy_need_kwh_m2a: float,
) -> dict[str, float]:
    """
    Summary:
        Calculate absolute and relative annual energy-need difference per useful floor area.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.10
        Annex: none
        Equation/Table: Table 6 and Clause 6.10 energy-need indicators
        Audit ID: ISO52016-3-PROC-015
        Normative status: normative

    Mathematical form:
        delta_Q_kwh_m2a = Q_case_kwh_m2a - Q_ref_kwh_m2a; d_Q_percent = 100 * delta_Q_kwh_m2a / Q_ref_kwh_m2a.

    Parameters:
        case_energy_need_kwh_m2a:
            Type: float
            Unit: kWh/(m2.a)
            Meaning: Annual heating, cooling, or heating-plus-cooling need of the adaptive-element case per useful floor area.
            Valid range: Greater than or equal to 0.
            Source: ISO 52016-1 hourly-zone result or equivalent external interface
        reference_energy_need_kwh_m2a:
            Type: float
            Unit: kWh/(m2.a)
            Meaning: Annual heating, cooling, or heating-plus-cooling need of the reference case per useful floor area.
            Valid range: Greater than 0 for relative-difference calculation.
            Source: reference-element or baseline-control calculation

    Returns:
        Type: dict[str, float]
        Unit: mixed; kWh/(m2.a) and percent
        Meaning: Mapping with absolute_difference_kwh_m2a and relative_difference_percent.

    Assumptions:
        - Both inputs are already normalized by the same useful floor area.
        - The caller separately applies the function for heating, cooling and heating-plus-cooling where required.

    Sign convention:
        - Positive absolute difference means the adaptive case has higher annual energy need than the reference.
        - Negative absolute difference means the adaptive case has lower annual energy need than the reference.

    Unit convention:
        - Energy needs are kWh/(m2.a).
        - Relative difference is percent.

    Applicability:
        - Applicable to ISO 52016-3 Table 6 energy KPI post-processing after hourly ISO 52016-1 calculations have supplied the energy needs.

    Limitations:
        - This function does not calculate ISO 52016-1 hourly energy needs.
        - A zero reference energy need is rejected because the relative percentage is undefined.

    Raises:
        ValueError: If either energy need is negative or if the reference energy need is zero.

    Examples:
        >>> energy_need_difference(80.0, 100.0)
        {'absolute_difference_kwh_m2a': -20.0, 'relative_difference_percent': -20.0}

    Tests:
        Unit tests:
            - tests/test_performance_indicators.py::test_energy_need_difference_normal_case
            - tests/test_performance_indicators.py::test_energy_need_difference_zero_boundary
            - tests/test_performance_indicators.py::test_energy_need_difference_rejects_negative_and_zero_reference
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if case_energy_need_kwh_m2a < 0:
        raise ValueError("case_energy_need_kwh_m2a must be greater than or equal to 0")
    if reference_energy_need_kwh_m2a <= 0:
        raise ValueError("reference_energy_need_kwh_m2a must be greater than 0")
    absolute = float(case_energy_need_kwh_m2a - reference_energy_need_kwh_m2a)
    return {
        "absolute_difference_kwh_m2a": absolute,
        "relative_difference_percent": relative_difference_percent(case_energy_need_kwh_m2a, reference_energy_need_kwh_m2a),
    }


def temperature_exceedance_kh(
    operative_temperatures_c: Sequence[float],
    occupancy_flags: Sequence[bool],
    threshold_temperature_c: float,
    direction: Literal["below", "above"],
    time_step_h: float = 1.0,
) -> float:
    """
    Summary:
        Accumulate occupied low-temperature or high-temperature exceedance in Kelvin-hours.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.10
        Annex: none
        Equation/Table: Table 6 and Clause 6.10 temperature-exceedance indicators
        Audit ID: ISO52016-3-PROC-016
        Normative status: normative

    Mathematical form:
        T_low_Kh = sum(max(theta_lim - theta_op_t, 0) * dt_h) for occupied hours; T_high_Kh = sum(max(theta_op_t - theta_lim, 0) * dt_h) for occupied hours.

    Parameters:
        operative_temperatures_c:
            Type: Sequence[float]
            Unit: °C
            Meaning: Hourly indoor operative temperatures of the thermal zone.
            Valid range: Numeric sequence with same length as occupancy_flags.
            Source: ISO 52016-1 hourly-zone result or equivalent external interface
        occupancy_flags:
            Type: Sequence[bool]
            Unit: dimensionless
            Meaning: True for occupied time intervals included in the comfort indicator.
            Valid range: Boolean sequence with same length as operative_temperatures_c.
            Source: conditions-of-use schedule or derived occupancy series
        threshold_temperature_c:
            Type: float
            Unit: °C
            Meaning: Temperature threshold for the low or high exceedance indicator.
            Valid range: Any explicit threshold required by the selected indicator.
            Source: standard indicator threshold or explicit input
        direction:
            Type: Literal['below', 'above']
            Unit: dimensionless
            Meaning: Select low-temperature deficit below threshold or high-temperature excess above threshold.
            Valid range: 'below' or 'above'.
            Source: caller
        time_step_h:
            Type: float
            Unit: h
            Meaning: Duration of each calculation interval.
            Valid range: Greater than 0; ISO 52016-3 default calculation interval is hourly.
            Source: input schema

    Returns:
        Type: float
        Unit: K.h
        Meaning: Accumulated occupied temperature exceedance.

    Assumptions:
        - Each sequence entry represents one equal-duration calculation interval.
        - Occupancy filtering follows the supplied occupancy_flags and is not generated internally.

    Sign convention:
        - Returned exceedance is non-negative.
        - Low-temperature deficit and high-temperature excess are selected explicitly by direction.

    Unit convention:
        - Temperatures are °C; temperature differences are K.
        - Time is h; accumulated exceedance is K.h.

    Applicability:
        - Applicable to ISO 52016-3 low/high operative-temperature post-processing during occupancy.

    Limitations:
        - Does not generate occupant schedules or thermal-zone operative temperatures.
        - Does not replace future EPB winter/summer thermal-comfort scores mentioned by ISO 52016-3.

    Raises:
        ValueError: If sequences are empty, lengths differ, time_step_h is not positive, or direction is invalid.

    Examples:
        >>> temperature_exceedance_kh([19.0, 20.0, 26.0], [True, True, False], 20.0, 'below')
        1.0

    Tests:
        Unit tests:
            - tests/test_performance_indicators.py::test_temperature_exceedance_kh_low_and_high_normal_cases
            - tests/test_performance_indicators.py::test_temperature_exceedance_kh_zero_boundary
            - tests/test_performance_indicators.py::test_temperature_exceedance_kh_rejects_invalid_inputs
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    temps = _as_float_list(operative_temperatures_c, "operative_temperatures_c")
    flags = list(occupancy_flags)
    _validate_same_length(temps, flags, "operative_temperatures_c", "occupancy_flags")
    if time_step_h <= 0:
        raise ValueError("time_step_h must be greater than 0")
    if direction not in {"below", "above"}:
        raise ValueError("direction must be 'below' or 'above'")
    total_kh = 0.0
    for temperature_c, occupied in zip(temps, flags):
        if not bool(occupied):
            continue
        if direction == "below":
            total_kh += max(float(threshold_temperature_c) - temperature_c, 0.0) * float(time_step_h)
        else:
            total_kh += max(temperature_c - float(threshold_temperature_c), 0.0) * float(time_step_h)
    return float(total_kh)


def temperature_exceedance_difference(
    case_exceedance_kh: float,
    reference_exceedance_kh: float,
) -> dict[str, float]:
    """
    Summary:
        Calculate absolute and relative difference between temperature-exceedance indicators.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.10
        Annex: none
        Equation/Table: Table 6 and Clause 6.10 temperature-exceedance difference indicators
        Audit ID: ISO52016-3-PROC-016
        Normative status: normative

    Mathematical form:
        delta_T_Kh = T_case_Kh - T_ref_Kh; d_T_percent = 100 * delta_T_Kh / T_ref_Kh.

    Parameters:
        case_exceedance_kh:
            Type: float
            Unit: K.h
            Meaning: Accumulated occupied temperature exceedance for the adaptive-element case.
            Valid range: Greater than or equal to 0.
            Source: temperature_exceedance_kh or equivalent post-processing
        reference_exceedance_kh:
            Type: float
            Unit: K.h
            Meaning: Accumulated occupied temperature exceedance for the reference case.
            Valid range: Greater than 0 for relative-difference calculation.
            Source: reference-element or baseline-control calculation

    Returns:
        Type: dict[str, float]
        Unit: mixed; K.h and percent
        Meaning: Mapping with absolute_difference_kh and relative_difference_percent.

    Assumptions:
        - Both exceedance values use the same threshold, occupancy definition and time basis.
        - The reference value is the denominator of the relative indicator.

    Sign convention:
        - Positive difference means the adaptive case has more accumulated exceedance than the reference.
        - Negative difference means the adaptive case has less accumulated exceedance than the reference.

    Unit convention:
        - Exceedance is K.h.
        - Relative difference is percent.

    Applicability:
        - Applicable to ISO 52016-3 low/high operative-temperature impact indicators.

    Limitations:
        - A zero reference exceedance makes the relative indicator undefined and is rejected.

    Raises:
        ValueError: If either exceedance is negative or if reference_exceedance_kh is zero.

    Examples:
        >>> temperature_exceedance_difference(5.0, 10.0)
        {'absolute_difference_kh': -5.0, 'relative_difference_percent': -50.0}

    Tests:
        Unit tests:
            - tests/test_performance_indicators.py::test_temperature_exceedance_difference_normal_case
            - tests/test_performance_indicators.py::test_temperature_exceedance_difference_rejects_negative_and_zero_reference
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if case_exceedance_kh < 0:
        raise ValueError("case_exceedance_kh must be greater than or equal to 0")
    if reference_exceedance_kh <= 0:
        raise ValueError("reference_exceedance_kh must be greater than 0")
    absolute = float(case_exceedance_kh - reference_exceedance_kh)
    return {
        "absolute_difference_kh": absolute,
        "relative_difference_percent": relative_difference_percent(case_exceedance_kh, reference_exceedance_kh),
    }


def weighted_mean_property(
    property_values: Sequence[float],
    weighting_values: Sequence[float],
) -> float:
    """
    Summary:
        Calculate a weighted mean property using explicit non-negative hourly weights.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.10
        Annex: none
        Equation/Table: Table 6 and Clause 6.10 weighted mean property indicators
        Audit ID: ISO52016-3-PROC-017
        Normative status: normative

    Mathematical form:
        y_mean = sum(y_t * w_t) / sum(w_t), with w_t >= 0 and sum(w_t) > 0.

    Parameters:
        property_values:
            Type: Sequence[float]
            Unit: property-specific
            Meaning: Hourly U-value, g-value, daylight transmittance or other reported property series.
            Valid range: Non-empty numeric sequence with same length as weighting_values.
            Source: adaptive-element state sequence or detailed element model output
        weighting_values:
            Type: Sequence[float]
            Unit: property-specific weighting unit
            Meaning: Non-negative weights, e.g. temperature-difference magnitude, incident irradiance, or incident illuminance.
            Valid range: Non-empty numeric sequence, same length as property_values, all values greater than or equal to 0, sum greater than 0.
            Source: hourly climate or thermal-zone result series

    Returns:
        Type: float
        Unit: same as property_values
        Meaning: Weighted mean property over the supplied period.

    Assumptions:
        - The caller supplies weights already consistent with the selected reporting convention.
        - Zero-weight intervals do not influence the mean.

    Sign convention:
        - Weights must be non-negative.
        - The sign of property_values is not changed by this function.

    Unit convention:
        - The output unit is the same as property_values.
        - Weight units cancel in the weighted-average ratio.

    Applicability:
        - Applicable to ISO 52016-3 monthly or annual mean U, g and τV indicators in Clause 6.10.

    Limitations:
        - Does not derive the property or weighting time series.
        - Does not resolve how to treat signed indoor-outdoor temperature differences; use non-negative reported weights explicitly.

    Raises:
        ValueError: If sequences are empty, lengths differ, a weight is negative, or the sum of weights is zero.

    Examples:
        >>> weighted_mean_property([1.0, 3.0], [1.0, 3.0])
        2.5

    Tests:
        Unit tests:
            - tests/test_performance_indicators.py::test_weighted_mean_property_normal_case
            - tests/test_performance_indicators.py::test_weighted_mean_property_zero_weight_boundary
            - tests/test_performance_indicators.py::test_weighted_mean_property_rejects_invalid_weights
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    values = _as_float_list(property_values, "property_values")
    weights = _as_float_list(weighting_values, "weighting_values")
    _validate_same_length(values, weights, "property_values", "weighting_values")
    if any(weight < 0 for weight in weights):
        raise ValueError("weighting_values must be greater than or equal to 0")
    total_weight = sum(weights)
    if total_weight == 0:
        raise ValueError("sum of weighting_values must be greater than 0")
    return float(sum(value * weight for value, weight in zip(values, weights)) / total_weight)


def weighted_mean_thermal_transmittance(
    u_values_w_m2k: Sequence[float],
    temperature_difference_weights_k: Sequence[float],
) -> float:
    """
    Summary:
        Calculate mean adaptive-element U-value weighted by indoor-outdoor temperature-difference magnitude.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.10
        Annex: none
        Equation/Table: Table 6 and Clause 6.10 weighted U-value indicator
        Audit ID: ISO52016-3-PROC-017
        Normative status: normative

    Mathematical form:
        U_mean = sum(U_t * Delta_theta_weight_t) / sum(Delta_theta_weight_t).

    Parameters:
        u_values_w_m2k:
            Type: Sequence[float]
            Unit: W/(m2.K)
            Meaning: Hourly thermal transmittance values of the adaptive building envelope element.
            Valid range: Greater than or equal to 0.
            Source: state properties or detailed adaptive-element model
        temperature_difference_weights_k:
            Type: Sequence[float]
            Unit: K
            Meaning: Non-negative indoor-outdoor temperature-difference weighting values.
            Valid range: Greater than or equal to 0 with positive sum.
            Source: hourly thermal-zone and outdoor temperature series after explicit reporting convention

    Returns:
        Type: float
        Unit: W/(m2.K)
        Meaning: Temperature-difference-weighted mean thermal transmittance.

    Assumptions:
        - Temperature-difference weights are supplied as non-negative values by the caller.
        - U-values and weights describe the same hourly intervals.

    Sign convention:
        - U-values and weights are non-negative.
        - The function does not infer inward or outward heat-flow sign.

    Unit convention:
        - U-values are W/(m2.K).
        - Weights are K.

    Applicability:
        - Applicable to the ISO 52016-3 monthly or annual mean U-value KPI.

    Limitations:
        - Does not calculate U-values or derive temperature-difference weights from ISO 52016-1.

    Raises:
        ValueError: If any U-value or weight is negative, lengths differ, or the weight sum is zero.

    Examples:
        >>> weighted_mean_thermal_transmittance([1.0, 2.0], [10.0, 30.0])
        1.75

    Tests:
        Unit tests:
            - tests/test_performance_indicators.py::test_weighted_mean_thermal_transmittance_wrapper
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if any(float(value) < 0 for value in u_values_w_m2k):
        raise ValueError("u_values_w_m2k must be greater than or equal to 0")
    return weighted_mean_property(u_values_w_m2k, temperature_difference_weights_k)


def weighted_mean_solar_transmittance(
    g_values_dimensionless: Sequence[float],
    incident_irradiance_w_m2: Sequence[float],
) -> float:
    """
    Summary:
        Calculate mean adaptive-element solar transmittance weighted by incident solar irradiance.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.10
        Annex: none
        Equation/Table: Table 6 and Clause 6.10 weighted g-value indicator
        Audit ID: ISO52016-3-PROC-017
        Normative status: normative

    Mathematical form:
        g_mean = sum(g_t * I_sol_t) / sum(I_sol_t).

    Parameters:
        g_values_dimensionless:
            Type: Sequence[float]
            Unit: dimensionless
            Meaning: Hourly total solar energy transmittance values of the transparent part of the adaptive element.
            Valid range: 0 to 1 inclusive.
            Source: state properties or detailed adaptive-element model
        incident_irradiance_w_m2:
            Type: Sequence[float]
            Unit: W/m2
            Meaning: Incident total solar irradiance on the adaptive element plane.
            Valid range: Greater than or equal to 0 with positive sum.
            Source: ISO 52010-1 climate conversion or measured/calculated solar data

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Irradiance-weighted mean solar transmittance.

    Assumptions:
        - g-values and irradiance weights describe the same hourly intervals.
        - Incident irradiance is non-negative.

    Sign convention:
        - Incoming irradiance is positive.
        - g-values outside 0 to 1 are rejected.

    Unit convention:
        - g-values are dimensionless.
        - Irradiance is W/m2.

    Applicability:
        - Applicable to the ISO 52016-3 monthly or annual mean g-value KPI.

    Limitations:
        - Does not calculate irradiance on the element plane or state-dependent g-values.

    Raises:
        ValueError: If any g-value is outside 0 to 1, weights are invalid, lengths differ, or the weight sum is zero.

    Examples:
        >>> weighted_mean_solar_transmittance([0.2, 0.6], [100.0, 300.0])
        0.5

    Tests:
        Unit tests:
            - tests/test_performance_indicators.py::test_weighted_mean_solar_transmittance_wrapper
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if any(not 0.0 <= float(value) <= 1.0 for value in g_values_dimensionless):
        raise ValueError("g_values_dimensionless must be between 0 and 1 inclusive")
    return weighted_mean_property(g_values_dimensionless, incident_irradiance_w_m2)


def weighted_mean_daylight_transmittance(
    tau_v_values_dimensionless: Sequence[float],
    incident_illuminance_lx: Sequence[float],
) -> float:
    """
    Summary:
        Calculate mean daylight transmittance weighted by incident external illuminance.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.10
        Annex: none
        Equation/Table: Table 6 and Clause 6.10 weighted daylight-transmittance indicator
        Audit ID: ISO52016-3-PROC-017
        Normative status: normative

    Mathematical form:
        tau_V_mean = sum(tau_V_t * E_V_t) / sum(E_V_t).

    Parameters:
        tau_v_values_dimensionless:
            Type: Sequence[float]
            Unit: dimensionless
            Meaning: Hourly daylight transmittance values of the transparent part of the adaptive element.
            Valid range: 0 to 1 inclusive.
            Source: state properties or detailed adaptive-element model
        incident_illuminance_lx:
            Type: Sequence[float]
            Unit: lx
            Meaning: Incident external global illuminance on the adaptive element plane.
            Valid range: Greater than or equal to 0 with positive sum.
            Source: calculated or measured daylight illuminance data

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Illuminance-weighted mean daylight transmittance.

    Assumptions:
        - Transmittance values and illuminance weights describe the same hourly intervals.
        - Incident illuminance is non-negative.

    Sign convention:
        - Incoming illuminance is positive.
        - τV values outside 0 to 1 are rejected.

    Unit convention:
        - τV values are dimensionless.
        - Illuminance is lx.

    Applicability:
        - Applicable to the ISO 52016-3 monthly or annual mean daylight-transmittance KPI.

    Limitations:
        - Does not calculate daylight transmittance or external illuminance.

    Raises:
        ValueError: If any τV value is outside 0 to 1, weights are invalid, lengths differ, or the weight sum is zero.

    Examples:
        >>> weighted_mean_daylight_transmittance([0.3, 0.7], [1000.0, 3000.0])
        0.6

    Tests:
        Unit tests:
            - tests/test_performance_indicators.py::test_weighted_mean_daylight_transmittance_wrapper
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if any(not 0.0 <= float(value) <= 1.0 for value in tau_v_values_dimensionless):
        raise ValueError("tau_v_values_dimensionless must be between 0 and 1 inclusive")
    return weighted_mean_property(tau_v_values_dimensionless, incident_illuminance_lx)
