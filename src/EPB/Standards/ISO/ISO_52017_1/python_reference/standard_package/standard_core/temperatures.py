"""Temperature equations from ISO 52017-1."""

from __future__ import annotations


def operative_temperature_c(air_fraction: float, internal_air_temperature_c: float, mean_radiant_temperature_c: float) -> float:
    """
    Summary:
        Calculate internal operative temperature as the weighted air/radiant temperature combination.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.1
        Annex: None
        Equation/Table: Formula (1)
        Audit ID: EQ-52017-001
        Normative status: normative

    Mathematical form:
        theta_op = f_a * theta_air + (1 - f_a) * theta_mr

    Parameters:
        air_fraction:
            Type: float
            Unit: dimensionless
            Meaning: Fraction by which internal air temperature contributes to operative temperature.
            Valid range: 0 <= air_fraction <= 1.
            Source: application standard or explicit user input
        internal_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Internal air temperature.
            Valid range: finite real number.
            Source: ISO 52017-1 Formula (3) result or input condition
        mean_radiant_temperature_c:
            Type: float
            Unit: degC
            Meaning: Internal mean radiant temperature.
            Valid range: finite real number.
            Source: ISO 52017-1 Formula (2) result

    Returns:
        Type: float
        Unit: degC
        Meaning: Internal operative temperature.

    Assumptions:
        - The weighting fraction is supplied explicitly.
        - No default value for the air fraction is applied.

    Sign convention:
        - Temperature values are algebraic Celsius temperatures.

    Unit convention:
        - Input and output temperatures are Celsius.
        - No Kelvin conversion is performed.

    Applicability:
        - Applicable when the air/radiant weighting factor is known for the intended application.

    Limitations:
        - The standard leaves solution techniques for operative temperature to application standards.

    Raises:
        ValueError: If air_fraction is outside [0, 1].

    Examples:
        >>> operative_temperature_c(0.5, 20.0, 22.0)
        21.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_operative_temperature_normal_boundary_and_validation
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not 0.0 <= air_fraction <= 1.0:
        raise ValueError("air_fraction must be between 0 and 1.")
    return air_fraction * internal_air_temperature_c + (1.0 - air_fraction) * mean_radiant_temperature_c


def mean_radiant_temperature_c(surface_temperatures_c: list[float] | tuple[float, ...], surface_areas_m2: list[float] | tuple[float, ...]) -> float:
    """
    Summary:
        Calculate internal mean radiant temperature as an area-weighted mean of internal surface temperatures.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.1
        Annex: None
        Equation/Table: Formula (2)
        Audit ID: EQ-52017-002
        Normative status: normative

    Mathematical form:
        theta_mr = sum(A_j * theta_s_j) / sum(A_j)

    Parameters:
        surface_temperatures_c:
            Type: list[float] | tuple[float, ...]
            Unit: degC
            Meaning: Internal surface temperatures for surfaces delimiting the internal air.
            Valid range: finite real numbers; same length as surface_areas_m2.
            Source: ISO 52017-1 surface-temperature solution
        surface_areas_m2:
            Type: list[float] | tuple[float, ...]
            Unit: m2
            Meaning: Surface areas corresponding to the temperature list.
            Valid range: all values >= 0 and total area > 0.
            Source: building geometry input

    Returns:
        Type: float
        Unit: degC
        Meaning: Area-weighted internal mean radiant temperature.

    Assumptions:
        - Each listed surface is isothermal.
        - Area weighting follows Formula (2) directly.

    Sign convention:
        - Temperature values are algebraic Celsius temperatures.

    Unit convention:
        - Areas are square metres.
        - Temperatures are Celsius.

    Applicability:
        - Applicable to one building thermal zone with sufficiently uniform internal conditions.

    Limitations:
        - View-factor-weighted radiant comfort models are not implemented here.

    Raises:
        ValueError: If array lengths differ, any area is negative, or total area is zero.

    Examples:
        >>> mean_radiant_temperature_c([20.0, 24.0], [3.0, 1.0])
        21.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_mean_radiant_temperature_normal_boundary_and_validation
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if len(surface_temperatures_c) != len(surface_areas_m2):
        raise ValueError("surface_temperatures_c and surface_areas_m2 must have the same length.")
    if not surface_temperatures_c:
        raise ValueError("At least one surface is required.")
    if any(area_m2 < 0.0 for area_m2 in surface_areas_m2):
        raise ValueError("surface areas must be non-negative.")
    total_area_m2 = sum(surface_areas_m2)
    if total_area_m2 <= 0.0:
        raise ValueError("total surface area must be greater than zero.")
    return sum(area_m2 * temp_c for area_m2, temp_c in zip(surface_areas_m2, surface_temperatures_c)) / total_area_m2
