"""Core daylight and visual-comfort equations for ISO 52016-3."""

from __future__ import annotations

PRINTED_GLARE_LEADING_FACTOR = 0.25
GLARE_ILLUMINANCE_COEFFICIENT_PER_LX = 6.22e-5
GLARE_INTERCEPT = 0.184
DEFAULT_GLOBAL_LUMINOUS_EFFICACY_LM_W = 115.0


def external_illuminance_from_irradiance(
    solar_irradiance_w_m2: float,
    global_luminous_efficacy_lm_w: float = DEFAULT_GLOBAL_LUMINOUS_EFFICACY_LM_W,
) -> float:
    """
    Summary:
        Calculate external global illuminance from total solar irradiance on the same surface.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 27
        Annex: none
        Equation/Table: Formula (2)
        Audit ID: ISO52016-3-EQ-002
        Normative status: normative

    Mathematical form:
        E_V_e_lx = K_V_lm_W * I_sol_tot_W_m2.

    Parameters:
        solar_irradiance_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Total solar irradiance on the adaptive building envelope element surface.
            Valid range: Greater than or equal to 0.
            Source: climate data or calculated irradiance on the element plane
        global_luminous_efficacy_lm_w:
            Type: float
            Unit: lm/W
            Meaning: Global luminous efficacy used to convert irradiance to illuminance.
            Valid range: Greater than 0.
            Source: standard control-scenario parameter or explicit input; default 115 lm/W

    Returns:
        Type: float
        Unit: lx
        Meaning: External global illuminance on the same surface.

    Assumptions:
        - The irradiance and illuminance refer to the same surface orientation and time interval.
        - The default global luminous efficacy is explicitly applied only if the caller does not override it.

    Sign convention:
        - Incoming irradiance is positive.
        - Negative irradiance is rejected instead of being converted.

    Unit convention:
        - Irradiance is W/m2.
        - Luminous efficacy is lm/W.
        - Illuminance is lx, equivalent to lm/m2.

    Applicability:
        - Applicable to RAD-MODE conversion in ISO 52016-3 control-scenario calculations.

    Limitations:
        - The average efficacy value does not represent spectral or sky-condition variability.
        - The function does not calculate irradiance on tilted or vertical planes.

    Raises:
        ValueError: If solar_irradiance_w_m2 is negative or global_luminous_efficacy_lm_w is not positive.

    Examples:
        >>> external_illuminance_from_irradiance(100.0)
        11500.0

    Tests:
        Unit tests:
            - tests/test_equations.py::test_formula_2_external_illuminance_normal_case
            - tests/test_equations.py::test_formula_2_external_illuminance_zero_boundary
            - tests/test_equations.py::test_formula_2_external_illuminance_rejects_invalid_units_and_sign
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if solar_irradiance_w_m2 < 0:
        raise ValueError("solar_irradiance_w_m2 must be greater than or equal to 0")
    if global_luminous_efficacy_lm_w <= 0:
        raise ValueError("global_luminous_efficacy_lm_w must be greater than 0")
    return float(global_luminous_efficacy_lm_w * solar_irradiance_w_m2)


def daylight_glare_probability(external_illuminance_lx: float) -> float:
    """
    Summary:
        Estimate daylight glare probability from external daylight illuminance on the adaptive element.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 29
        Annex: none
        Equation/Table: Formula (3)
        Audit ID: ISO52016-3-EQ-003
        Normative status: normative

    Mathematical form:
        P_dglare = 0.25 * 6.22e-5 * E_V_e_w_lx + 0.184, following the printed Formula (3).

    Parameters:
        external_illuminance_lx:
            Type: float
            Unit: lx
            Meaning: External daylight illuminance on the adaptive building envelope element.
            Valid range: Greater than or equal to 0.
            Source: calculated illuminance or measured control input

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Daylight glare probability proxy used to identify GLARE-MODE.

    Assumptions:
        - The printed coefficient in Formula (3) is used exactly.
        - The input illuminance is hourly and refers to the adaptive element plane.

    Sign convention:
        - Positive illuminance is incident daylight on the adaptive envelope element.
        - Negative illuminance is rejected.

    Unit convention:
        - Illuminance is lx.
        - The returned glare probability is dimensionless.

    Applicability:
        - Applicable to the simplified GLARE-MODE Method AC1/AM1 calculation in ISO 52016-3.

    Limitations:
        - The source note in Table 33 states that a glare limit of 0.45 corresponds to 4500 lx, which is not numerically consistent with the printed Formula (3) including the leading 0.25 factor.
        - This implementation preserves the printed formula and documents the inconsistency for later validation against ISO/TR 52016-4.

    Raises:
        ValueError: If external_illuminance_lx is negative.

    Examples:
        >>> round(daylight_glare_probability(0.0), 3)
        0.184

    Tests:
        Unit tests:
            - tests/test_equations.py::test_formula_3_daylight_glare_probability_printed_formula
            - tests/test_equations.py::test_formula_3_daylight_glare_probability_zero_boundary
            - tests/test_equations.py::test_formula_3_daylight_glare_probability_rejects_negative_illuminance
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if external_illuminance_lx < 0:
        raise ValueError("external_illuminance_lx must be greater than or equal to 0")
    return float(
        PRINTED_GLARE_LEADING_FACTOR
        * GLARE_ILLUMINANCE_COEFFICIENT_PER_LX
        * external_illuminance_lx
        + GLARE_INTERCEPT
    )


def internal_desk_illuminance(
    external_illuminance_lx: float,
    daylight_transmittance_tau_v: float,
    height_above_1m_m: float,
    a_dayl_1_m: float,
    b_dayl_lx: float,
) -> float:
    """
    Summary:
        Estimate internal desk illuminance from external illuminance and adaptive-element daylight properties.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 30
        Annex: none
        Equation/Table: Formula (4)
        Audit ID: ISO52016-3-EQ-004
        Normative status: normative

    Mathematical form:
        E_V_int_desk_lx = min(E_V_e_w_lx, a_dayl_1_m * tau_V_gl * H_gl_1m_m * E_V_e_w_lx + b_dayl_lx).

    Parameters:
        external_illuminance_lx:
            Type: float
            Unit: lx
            Meaning: External daylight illuminance on the adaptive building envelope element.
            Valid range: Greater than or equal to 0.
            Source: Formula (2), sensor, climate conversion, or user input
        daylight_transmittance_tau_v:
            Type: float
            Unit: dimensionless
            Meaning: Daylight transmittance of the transparent part of the adaptive element.
            Valid range: 0 to 1 inclusive.
            Source: input data for the current adaptive-element state
        height_above_1m_m:
            Type: float
            Unit: m
            Meaning: Height of transparent area above 1 m from the floor.
            Valid range: Greater than or equal to 0.
            Source: geometry input
        a_dayl_1_m:
            Type: float
            Unit: 1/m
            Meaning: Coefficient in the simplified internal daylight illuminance equation.
            Valid range: Greater than or equal to 0.
            Source: control-scenario input; Table 33 marks it as to be determined
        b_dayl_lx:
            Type: float
            Unit: lx
            Meaning: Additive coefficient in the simplified internal daylight illuminance equation.
            Valid range: Greater than or equal to 0.
            Source: control-scenario input; Table 33 marks it as to be determined

    Returns:
        Type: float
        Unit: lx
        Meaning: Estimated internal daylight illuminance at desk level, capped by external illuminance.

    Assumptions:
        - The simplified equation is used only for the control scenario and not as a full daylighting model.
        - Coefficients a_dayl_1_m and b_dayl_lx are supplied explicitly because the standard marks them as to be determined.

    Sign convention:
        - Positive illuminance is incident or resulting daylight.
        - Negative illuminance and negative coefficients are rejected.

    Unit convention:
        - Illuminance is lx.
        - Height is m.
        - Coefficient a_dayl_1_m is 1/m.

    Applicability:
        - Applicable to DAYL-MODE Method AC1/AM1 in ISO 52016-3.

    Limitations:
        - The function does not determine a_dayl_1_m or b_dayl_lx.
        - It does not model room geometry, surface reflectance, glare geometry, or electric lighting.

    Raises:
        ValueError: If an input violates its physical range.

    Examples:
        >>> internal_desk_illuminance(10000.0, 0.5, 1.2, 0.1, 50.0)
        650.0

    Tests:
        Unit tests:
            - tests/test_equations.py::test_formula_4_internal_desk_illuminance_normal_case
            - tests/test_equations.py::test_formula_4_internal_desk_illuminance_external_cap_boundary
            - tests/test_equations.py::test_formula_4_internal_desk_illuminance_rejects_invalid_ranges
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if external_illuminance_lx < 0:
        raise ValueError("external_illuminance_lx must be greater than or equal to 0")
    if not 0 <= daylight_transmittance_tau_v <= 1:
        raise ValueError("daylight_transmittance_tau_v must be between 0 and 1 inclusive")
    if height_above_1m_m < 0:
        raise ValueError("height_above_1m_m must be greater than or equal to 0")
    if a_dayl_1_m < 0:
        raise ValueError("a_dayl_1_m must be greater than or equal to 0")
    if b_dayl_lx < 0:
        raise ValueError("b_dayl_lx must be greater than or equal to 0")
    calculated_lx = (
        a_dayl_1_m
        * daylight_transmittance_tau_v
        * height_above_1m_m
        * external_illuminance_lx
        + b_dayl_lx
    )
    return float(min(external_illuminance_lx, calculated_lx))
