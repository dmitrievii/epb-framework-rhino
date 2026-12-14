"""Core control equations for ISO 52016-3 adaptive envelope elements."""

from __future__ import annotations


def environmental_property_linear_hysteresis(
    environmental_parameter_current_x_unit: float,
    environmental_parameter_previous_x_unit: float,
    environmental_parameter_min_x_unit: float,
    environmental_parameter_max_x_unit: float,
    property_min_dimensionless: float,
    property_max_dimensionless: float,
    hysteresis_difference_x_unit: float = 0.0,
    clamp_to_property_range: bool = False,
) -> float:
    """
    Summary:
        Calculate a dimensionless optical property for environmentally activated chromogenic glazing with linear hysteresis.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.7
        Annex: none
        Equation/Table: Formula (1)
        Audit ID: ISO52016-3-EQ-001
        Normative status: normative

    Mathematical form:
        Y_w_t = ((X_t - X_stmin +/- Delta_X_st_hyst / 2) / (X_stmin - X_stmax)) * (Y_w_stmin - Y_w_stmax) + Y_w_stmin.

    Parameters:
        environmental_parameter_current_x_unit:
            Type: float
            Unit: same unit as the environmental parameter X
            Meaning: Current environmental parameter value at the calculation time interval.
            Valid range: Any finite value; normally between environmental_parameter_min_x_unit and environmental_parameter_max_x_unit.
            Source: calculated or measured environmental condition
        environmental_parameter_previous_x_unit:
            Type: float
            Unit: same unit as the environmental parameter X
            Meaning: Environmental parameter value in the previous time interval, used to select hysteresis direction.
            Valid range: Any finite value.
            Source: previous hourly calculation state
        environmental_parameter_min_x_unit:
            Type: float
            Unit: same unit as the environmental parameter X
            Meaning: Environmental parameter at the minimum property state.
            Valid range: Must differ from environmental_parameter_max_x_unit.
            Source: manufacturer/product data or explicit input
        environmental_parameter_max_x_unit:
            Type: float
            Unit: same unit as the environmental parameter X
            Meaning: Environmental parameter at the maximum property state.
            Valid range: Must differ from environmental_parameter_min_x_unit.
            Source: manufacturer/product data or explicit input
        property_min_dimensionless:
            Type: float
            Unit: dimensionless
            Meaning: Optical property value at the minimum environmental state.
            Valid range: 0 to 1 inclusive for g-value or daylight transmittance.
            Source: product data or state input
        property_max_dimensionless:
            Type: float
            Unit: dimensionless
            Meaning: Optical property value at the maximum environmental state.
            Valid range: 0 to 1 inclusive for g-value or daylight transmittance.
            Source: product data or state input
        hysteresis_difference_x_unit:
            Type: float
            Unit: same unit as the environmental parameter X
            Meaning: Difference in environmental-parameter values due to hysteresis; Formula (1) applies half of this value.
            Valid range: Greater than or equal to 0.
            Source: manufacturer data or explicit conservative input
        clamp_to_property_range:
            Type: bool
            Unit: dimensionless
            Meaning: Whether to explicitly clamp the result to the interval spanned by property_min_dimensionless and property_max_dimensionless.
            Valid range: True or False.
            Source: explicit caller choice

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Optical property value for the current time interval.

    Assumptions:
        - The property is treated as linear between two successive states.
        - The plus hysteresis sign is used when the environmental parameter is increasing; the minus sign is used when it is decreasing.
        - If the current and previous environmental parameter values are equal, no hysteresis shift is applied.

    Sign convention:
        - Increasing environmental parameter means current value is greater than previous value.
        - Decreasing environmental parameter means current value is lower than previous value.

    Unit convention:
        - All environmental-parameter inputs must use the same unit, for example K or W/m2.
        - Optical property values are dimensionless.

    Applicability:
        - Applicable to environmentally activated chromogenic glazing where the optical property is represented by a continuous linear function between two states.

    Limitations:
        - Discrete state switching is not implemented by this function.
        - Stepwise cases with equal environmental minimum and maximum values are rejected because Formula (1) has a zero denominator.
        - Worked-example validation requires ISO/TR 52016-4 data.

    Raises:
        ValueError: If the environmental state interval is zero, hysteresis is negative, or an optical property is outside 0 to 1.

    Examples:
        >>> environmental_property_linear_hysteresis(25.0, 24.0, 20.0, 30.0, 0.6, 0.2, 0.0)
        0.4

    Tests:
        Unit tests:
            - tests/test_equations.py::test_formula_1_environmental_property_linear_hysteresis_normal_case
            - tests/test_equations.py::test_formula_1_environmental_property_linear_hysteresis_boundary_states
            - tests/test_equations.py::test_formula_1_environmental_property_linear_hysteresis_rejects_invalid_ranges
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if environmental_parameter_min_x_unit == environmental_parameter_max_x_unit:
        raise ValueError("environmental_parameter_min_x_unit and environmental_parameter_max_x_unit must differ")
    if hysteresis_difference_x_unit < 0:
        raise ValueError("hysteresis_difference_x_unit must be greater than or equal to 0")
    if not 0 <= property_min_dimensionless <= 1:
        raise ValueError("property_min_dimensionless must be between 0 and 1 inclusive")
    if not 0 <= property_max_dimensionless <= 1:
        raise ValueError("property_max_dimensionless must be between 0 and 1 inclusive")

    if environmental_parameter_current_x_unit > environmental_parameter_previous_x_unit:
        signed_hysteresis_half_x_unit = hysteresis_difference_x_unit / 2.0
    elif environmental_parameter_current_x_unit < environmental_parameter_previous_x_unit:
        signed_hysteresis_half_x_unit = -hysteresis_difference_x_unit / 2.0
    else:
        signed_hysteresis_half_x_unit = 0.0

    numerator_x_unit = (
        environmental_parameter_current_x_unit
        - environmental_parameter_min_x_unit
        + signed_hysteresis_half_x_unit
    )
    denominator_x_unit = environmental_parameter_min_x_unit - environmental_parameter_max_x_unit
    result_dimensionless = (
        numerator_x_unit
        / denominator_x_unit
        * (property_min_dimensionless - property_max_dimensionless)
        + property_min_dimensionless
    )
    if clamp_to_property_range:
        lower = min(property_min_dimensionless, property_max_dimensionless)
        upper = max(property_min_dimensionless, property_max_dimensionless)
        result_dimensionless = min(max(result_dimensionless, lower), upper)
    return float(result_dimensionless)
