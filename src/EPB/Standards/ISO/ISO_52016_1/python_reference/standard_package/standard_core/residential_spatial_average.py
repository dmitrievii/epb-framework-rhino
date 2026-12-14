"""Residential spatial-average temperature helpers for ISO 52016-1 Clause 6.4.6.

This module implements the reviewed Clause 6.4.6 Formula (7) and Formula (8)
for residential buildings or building units calculated as a single zone with
spatial temperature averaging. The functions are intentionally small and do not
silently apply Annex B defaults; defaults must be passed explicitly by the
caller or obtained from the table-data access API.
"""

from __future__ import annotations


def _non_negative_float(value: float, name: str) -> float:
    number = float(value)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _positive_float(value: float, name: str) -> float:
    number = float(value)
    if number <= 0.0:
        raise ValueError(f"{name} must be greater than zero")
    return number


def _unit_interval_float(value: float, name: str) -> float:
    number = float(value)
    if not 0.0 <= number <= 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def specific_heat_transfer_coefficient_residential_w_m2k(
    transmission_heat_transfer_w_k: float,
    ventilation_heat_transfer_w_k: float,
    useful_floor_area_m2: float,
) -> float:
    """
    Summary:
        Calculate the specific heat transfer coefficient by transmission and ventilation for a residential single zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.6
        Annex: None
        Equation/Table: Equation (8)
        Audit ID: ISO52016_EQ_8
        Normative status: normative

    Mathematical form:
        H_H_e_spec_ztc_m = (H_H_tr_ztc_m + H_H_ve_ztc_m) / A_use_ztc.

    Parameters:
        transmission_heat_transfer_w_k:
            Type: float
            Unit: W/K
            Meaning: Overall heat transfer coefficient by transmission for the residential building or building unit.
            Valid range: >= 0 W/K.
            Source: standard/input/schema/external heat-transfer calculation
        ventilation_heat_transfer_w_k:
            Type: float
            Unit: W/K
            Meaning: Overall heat transfer coefficient by ventilation for the residential building or building unit.
            Valid range: >= 0 W/K.
            Source: standard/input/schema/external ventilation calculation
        useful_floor_area_m2:
            Type: float
            Unit: m2
            Meaning: Useful floor area of the residential building or building unit calculated as one zone.
            Valid range: > 0 m2.
            Source: Clause 6.4.3 geometry input or schema

    Returns:
        Type: float
        Unit: W/(m2*K)
        Meaning: Specific heat transfer coefficient by transmission and ventilation.

    Assumptions:
        - The residential building or building unit is treated as one thermally conditioned zone.
        - Heat transfer coefficients are already calculated and are not derived in this function.

    Sign convention:
        - Heat transfer coefficients are non-negative.
        - The returned specific coefficient is non-negative.

    Unit convention:
        - Heat transfer coefficients are W/K.
        - Useful floor area is m2.
        - The returned coefficient is W/(m2*K).

    Applicability:
        - Valid for Clause 6.4.6 Option B spatial-average heating set-point adjustment.
        - Applicable to hourly or monthly workflows when the required monthly coefficient values are supplied.

    Limitations:
        - This function does not calculate transmission or ventilation heat transfer coefficients.
        - This function does not select national or Annex B choices.

    Raises:
        ValueError: If a heat transfer coefficient is negative or useful_floor_area_m2 is not positive.

    Examples:
        >>> specific_heat_transfer_coefficient_residential_w_m2k(150.0, 50.0, 100.0)
        2.0

    Tests:
        Unit tests:
            - tests/test_residential_spatial_average.py::test_specific_heat_transfer_coefficient_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    h_tr = _non_negative_float(transmission_heat_transfer_w_k, "transmission_heat_transfer_w_k")
    h_ve = _non_negative_float(ventilation_heat_transfer_w_k, "ventilation_heat_transfer_w_k")
    area = _positive_float(useful_floor_area_m2, "useful_floor_area_m2")
    return (h_tr + h_ve) / area


def heating_setpoint_reduction_spatial_average_c(
    fraction_time_moderate_conditioning: float,
    fraction_space_moderate_conditioning: float,
    specific_heat_transfer_coefficient_w_m2k: float,
    internal_heat_transfer_coefficient_w_m2k: float,
    full_conditioning_heating_setpoint_c: float,
    monthly_external_air_temperature_c: float,
) -> float:
    """
    Summary:
        Calculate the residential heating set-point reduction due to spatial temperature averaging.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.6
        Annex: None
        Equation/Table: Equation (7)
        Audit ID: ISO52016_EQ_7
        Normative status: normative

    Mathematical form:
        delta_theta = (f_mod_t * f_mod_sp * (f_mod_sp * H_H_e_spec) * (theta_int_set_H_stc - theta_e_a_m)) / ((f_mod_sp * H_H_e_spec) + H_H_int_spec).

    Parameters:
        fraction_time_moderate_conditioning:
            Type: float
            Unit: dimensionless
            Meaning: Fraction in time that the moderately conditioned part is operated at moderate comfort level.
            Valid range: 0 to 1.
            Source: Table A.6/B.6 or explicit input configuration
        fraction_space_moderate_conditioning:
            Type: float
            Unit: dimensionless
            Meaning: Space fraction of the moderately conditioned part in the residential building or building unit.
            Valid range: 0 to 1.
            Source: Table A.6/B.6 or explicit input configuration
        specific_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m2*K)
            Meaning: Specific heat transfer coefficient by transmission and ventilation from Equation (8).
            Valid range: >= 0 W/(m2*K).
            Source: specific_heat_transfer_coefficient_residential_w_m2k or explicit input
        internal_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m2*K)
            Meaning: Assumed overall internal heat transfer coefficient per m2 of useful floor area.
            Valid range: >= 0 W/(m2*K), with positive denominator in Equation (7).
            Source: Table A.6/B.6 or explicit input configuration
        full_conditioning_heating_setpoint_c:
            Type: float
            Unit: °C
            Meaning: Heating set-point for thermally full conditioned spaces.
            Valid range: physically plausible Celsius temperature; no hard ISO range is enforced here.
            Source: Clause 6.5.5 or 6.6.11 input/calculation
        monthly_external_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Monthly mean external air temperature.
            Valid range: physically plausible Celsius temperature; no hard ISO range is enforced here.
            Source: EPB module M1-13 climatic input

    Returns:
        Type: float
        Unit: K, numerically equal to °C temperature difference
        Meaning: Reduction to subtract from the full-conditioned heating set-point.

    Assumptions:
        - The residential building or building unit is calculated as one zone using Clause 6.4.6 Option B.
        - The implemented product terms follow the printed Formula (7) after manual visual normalization.
        - A negative temperature difference is allowed mathematically and produces a negative reduction.

    Sign convention:
        - Positive reduction decreases the heating set-point.
        - Negative reduction increases the adjusted value mathematically and should be reviewed by the caller for the intended climate/application.

    Unit convention:
        - Temperatures are Celsius for input values.
        - Temperature differences are K, numerically equal to °C differences.
        - Heat transfer coefficients are W/(m2*K).

    Applicability:
        - Valid for residential buildings or building units with moderately conditioned spaces under Clause 6.4.6 Option B.
        - Applicable to hourly and monthly calculation workflows when monthly external temperature and coefficient inputs are supplied.

    Limitations:
        - This function does not determine whether Option A, B, C, or D is applicable.
        - This function does not apply Annex B defaults unless the caller explicitly passes them.
        - This function does not calculate full-conditioned set-points from Clause 6.5.5 or 6.6.11.

    Raises:
        ValueError: If fraction inputs are outside 0 to 1, heat transfer coefficients are negative, or the denominator is zero.

    Examples:
        >>> round(heating_setpoint_reduction_spatial_average_c(0.8, 0.5, 2.0, 2.0, 20.0, 0.0), 6)
        2.666667

    Tests:
        Unit tests:
            - tests/test_residential_spatial_average.py::test_heating_setpoint_reduction_equation_7_normal_boundary_and_sign
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    f_time = _unit_interval_float(fraction_time_moderate_conditioning, "fraction_time_moderate_conditioning")
    f_space = _unit_interval_float(fraction_space_moderate_conditioning, "fraction_space_moderate_conditioning")
    h_external_specific = _non_negative_float(specific_heat_transfer_coefficient_w_m2k, "specific_heat_transfer_coefficient_w_m2k")
    h_internal_specific = _non_negative_float(internal_heat_transfer_coefficient_w_m2k, "internal_heat_transfer_coefficient_w_m2k")
    denominator = (f_space * h_external_specific) + h_internal_specific
    if denominator == 0.0:
        raise ValueError("Equation (7) denominator must be positive")
    temperature_difference_k = float(full_conditioning_heating_setpoint_c) - float(monthly_external_air_temperature_c)
    return (f_time * f_space * (f_space * h_external_specific) * temperature_difference_k) / denominator


def adjusted_heating_setpoint_spatial_average_c(
    full_conditioning_heating_setpoint_c: float,
    setpoint_reduction_k: float,
) -> float:
    """
    Summary:
        Calculate the adjusted residential heating set-point after spatial temperature averaging.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.6
        Annex: None
        Equation/Table: Option B procedure using Equation (7)
        Audit ID: ISO52016_PROC_6_4_6_OPTION_B_ADJUSTED_HEATING_SETPOINT
        Normative status: normative

    Mathematical form:
        theta_int_set_H_adjusted = theta_int_set_H_stc - delta_theta_int_set_H_ztc_m.

    Parameters:
        full_conditioning_heating_setpoint_c:
            Type: float
            Unit: °C
            Meaning: Heating set-point for thermally full conditioned spaces.
            Valid range: physically plausible Celsius temperature; no hard ISO range is enforced here.
            Source: Clause 6.5.5 or 6.6.11 input/calculation
        setpoint_reduction_k:
            Type: float
            Unit: K
            Meaning: Heating set-point reduction from Clause 6.4.6 Equation (7).
            Valid range: finite numeric temperature difference.
            Source: heating_setpoint_reduction_spatial_average_c

    Returns:
        Type: float
        Unit: °C
        Meaning: Adjusted heating set-point for the residential building or building unit calculated as one zone.

    Assumptions:
        - Option B is applicable and has been explicitly selected by the caller.
        - The supplied reduction already follows Equation (7).

    Sign convention:
        - Positive setpoint_reduction_k lowers the adjusted heating set-point.
        - Negative setpoint_reduction_k raises the adjusted value mathematically.

    Unit convention:
        - Celsius is used for set-point temperatures.
        - Kelvin is used for temperature differences.

    Applicability:
        - Valid for Clause 6.4.6 Option B residential spatial-average heating set-point adjustment.

    Limitations:
        - This function does not select the spatial averaging option.
        - This function does not clamp or override the adjusted set-point.

    Raises:
        ValueError: If any input is not finite.

    Examples:
        >>> adjusted_heating_setpoint_spatial_average_c(20.0, 4.0)
        16.0

    Tests:
        Unit tests:
            - tests/test_residential_spatial_average.py::test_adjusted_heating_setpoint_procedure
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    full_setpoint = float(full_conditioning_heating_setpoint_c)
    reduction = float(setpoint_reduction_k)
    if not (full_setpoint == full_setpoint and reduction == reduction):
        raise ValueError("Inputs must be finite numeric values")
    return full_setpoint - reduction


def cooling_setpoint_spatial_average_c(full_conditioning_cooling_setpoint_c: float) -> float:
    """
    Summary:
        Return the residential cooling set-point unchanged for the single-zone spatial-average procedure.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.6
        Annex: None
        Equation/Table: Cooling statement after Equation (8)
        Audit ID: ISO52016_PROC_6_4_6_COOLING_NO_ADJUSTMENT
        Normative status: normative

    Mathematical form:
        theta_int_set_C_adjusted = theta_int_set_C_stc.

    Parameters:
        full_conditioning_cooling_setpoint_c:
            Type: float
            Unit: °C
            Meaning: Cooling set-point for thermally conditioned spaces.
            Valid range: physically plausible Celsius temperature; no hard ISO range is enforced here.
            Source: Clause 6.4.6 cooling statement and user/input configuration

    Returns:
        Type: float
        Unit: °C
        Meaning: Cooling set-point for the whole residential building or building unit calculated as one zone.

    Assumptions:
        - The residential building or building unit is calculated as one zone.
        - The cooling set-point is equal to the set-point for thermally conditioned spaces.

    Sign convention:
        - Not applicable; this function returns the supplied set-point unchanged.

    Unit convention:
        - Celsius is used for cooling set-point temperature.

    Applicability:
        - Valid for the Clause 6.4.6 cooling statement for the single-zone residential procedure.

    Limitations:
        - This function does not assess whether the conservative cooling approach is suitable for a project.
        - This function does not calculate cooling loads or needs.

    Raises:
        ValueError: If input is not finite.

    Examples:
        >>> cooling_setpoint_spatial_average_c(26.0)
        26.0

    Tests:
        Unit tests:
            - tests/test_residential_spatial_average.py::test_cooling_setpoint_no_adjustment
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    value = float(full_conditioning_cooling_setpoint_c)
    if not value == value:
        raise ValueError("full_conditioning_cooling_setpoint_c must be finite")
    return value


def adjusted_heating_setpoint_spatial_average_from_heat_transfer_c(
    transmission_heat_transfer_w_k: float,
    ventilation_heat_transfer_w_k: float,
    useful_floor_area_m2: float,
    fraction_time_moderate_conditioning: float,
    fraction_space_moderate_conditioning: float,
    internal_heat_transfer_coefficient_w_m2k: float,
    full_conditioning_heating_setpoint_c: float,
    monthly_external_air_temperature_c: float,
) -> dict[str, float]:
    """
    Summary:
        Calculate the full Clause 6.4.6 Option B heating set-point adjustment from heat-transfer inputs.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.4.6
        Annex: None
        Equation/Table: Equation (7) and Equation (8)
        Audit ID: ISO52016_PROC_6_4_6_OPTION_B_WRAPPER
        Normative status: normative

    Mathematical form:
        First calculate H_H_e_spec by Equation (8), then calculate delta_theta by Equation (7), then theta_adjusted = theta_full - delta_theta.

    Parameters:
        transmission_heat_transfer_w_k:
            Type: float
            Unit: W/K
            Meaning: Overall heat transfer coefficient by transmission for the residential building or building unit.
            Valid range: >= 0 W/K.
            Source: standard/input/schema/external heat-transfer calculation
        ventilation_heat_transfer_w_k:
            Type: float
            Unit: W/K
            Meaning: Overall heat transfer coefficient by ventilation for the residential building or building unit.
            Valid range: >= 0 W/K.
            Source: standard/input/schema/external ventilation calculation
        useful_floor_area_m2:
            Type: float
            Unit: m2
            Meaning: Useful floor area of the residential building or building unit calculated as one zone.
            Valid range: > 0 m2.
            Source: Clause 6.4.3 geometry input or schema
        fraction_time_moderate_conditioning:
            Type: float
            Unit: dimensionless
            Meaning: Fraction in time that the moderately conditioned part is operated at moderate comfort level.
            Valid range: 0 to 1.
            Source: Table A.6/B.6 or explicit input configuration
        fraction_space_moderate_conditioning:
            Type: float
            Unit: dimensionless
            Meaning: Space fraction of the moderately conditioned part in the residential building or building unit.
            Valid range: 0 to 1.
            Source: Table A.6/B.6 or explicit input configuration
        internal_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m2*K)
            Meaning: Assumed overall internal heat transfer coefficient per m2 of useful floor area.
            Valid range: >= 0 W/(m2*K), with positive Equation (7) denominator.
            Source: Table A.6/B.6 or explicit input configuration
        full_conditioning_heating_setpoint_c:
            Type: float
            Unit: °C
            Meaning: Heating set-point for thermally full conditioned spaces.
            Valid range: physically plausible Celsius temperature; no hard ISO range is enforced here.
            Source: Clause 6.5.5 or 6.6.11 input/calculation
        monthly_external_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Monthly mean external air temperature.
            Valid range: physically plausible Celsius temperature; no hard ISO range is enforced here.
            Source: EPB module M1-13 climatic input

    Returns:
        Type: dict[str, float]
        Unit: mixed, documented per key
        Meaning: Dictionary with specific_heat_transfer_coefficient_w_m2k, setpoint_reduction_k, and adjusted_heating_setpoint_c.

    Assumptions:
        - Option B has been explicitly selected by the input configuration.
        - Annex B defaults are only used if supplied explicitly by the caller.

    Sign convention:
        - Positive setpoint_reduction_k lowers the adjusted heating set-point.
        - Heat transfer coefficients are non-negative.

    Unit convention:
        - Heat transfer coefficients are W/K and W/(m2*K).
        - Area is m2.
        - Temperatures are °C and temperature differences are K.

    Applicability:
        - Valid for Clause 6.4.6 Option B residential spatial-average heating set-point adjustment.

    Limitations:
        - This wrapper does not select between Options A, B, C, and D.
        - This wrapper does not calculate heating or cooling energy needs.

    Raises:
        ValueError: If any delegated formula-level input validation fails.

    Examples:
        >>> round(adjusted_heating_setpoint_spatial_average_from_heat_transfer_c(150.0, 50.0, 100.0, 0.8, 0.5, 2.0, 20.0, 0.0)["adjusted_heating_setpoint_c"], 6)
        17.333333

    Tests:
        Unit tests:
            - tests/test_residential_spatial_average.py::test_wrapper_from_heat_transfer_inputs
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    h_specific = specific_heat_transfer_coefficient_residential_w_m2k(
        transmission_heat_transfer_w_k=transmission_heat_transfer_w_k,
        ventilation_heat_transfer_w_k=ventilation_heat_transfer_w_k,
        useful_floor_area_m2=useful_floor_area_m2,
    )
    reduction = heating_setpoint_reduction_spatial_average_c(
        fraction_time_moderate_conditioning=fraction_time_moderate_conditioning,
        fraction_space_moderate_conditioning=fraction_space_moderate_conditioning,
        specific_heat_transfer_coefficient_w_m2k=h_specific,
        internal_heat_transfer_coefficient_w_m2k=internal_heat_transfer_coefficient_w_m2k,
        full_conditioning_heating_setpoint_c=full_conditioning_heating_setpoint_c,
        monthly_external_air_temperature_c=monthly_external_air_temperature_c,
    )
    adjusted = adjusted_heating_setpoint_spatial_average_c(full_conditioning_heating_setpoint_c, reduction)
    return {
        "specific_heat_transfer_coefficient_w_m2k": h_specific,
        "setpoint_reduction_k": reduction,
        "adjusted_heating_setpoint_c": adjusted,
    }
