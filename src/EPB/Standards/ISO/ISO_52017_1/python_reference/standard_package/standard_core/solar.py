"""Short-wave solar radiation equations from ISO 52017-1."""

from __future__ import annotations


def sunlit_factor(sunlit_area_m2: float, total_area_m2: float) -> float:
    """
    Summary:
        Calculate the sunlit factor as the sunlit area divided by total element area.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.4.1
        Annex: None
        Equation/Table: Formula (20)
        Audit ID: EQ-52017-020
        Normative status: normative

    Mathematical form:
        f_s = A_s / A

    Parameters:
        sunlit_area_m2:
            Type: float
            Unit: m2
            Meaning: Sunlit area of the element.
            Valid range: 0 <= sunlit_area_m2 <= total_area_m2.
            Source: shading geometry calculation or explicit input
        total_area_m2:
            Type: float
            Unit: m2
            Meaning: Total element area.
            Valid range: > 0.
            Source: geometry input

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Sunlit factor.

    Assumptions:
        - The sunlit area has already been calculated externally.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - Areas are square metres.

    Applicability:
        - Applicable where ISO 52017-1 requires a sunlit area ratio.

    Limitations:
        - Does not calculate shadows from overhangs, fins or surrounding constructions.

    Raises:
        ValueError: If areas are inconsistent or total_area_m2 is not positive.

    Examples:
        >>> sunlit_factor(2.0, 4.0)
        0.5

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_sunlit_factor_and_shortwave_fluxes
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if total_area_m2 <= 0.0:
        raise ValueError("total_area_m2 must be greater than zero.")
    if sunlit_area_m2 < 0.0:
        raise ValueError("sunlit_area_m2 must be non-negative.")
    if sunlit_area_m2 > total_area_m2:
        raise ValueError("sunlit_area_m2 cannot exceed total_area_m2.")
    return sunlit_area_m2 / total_area_m2


def external_opaque_shortwave_flux_w_m2(solar_absorptance: float, sunlit_factor_value: float, direct_irradiance_w_m2: float, diffuse_irradiance_w_m2: float) -> float:
    """
    Summary:
        Calculate absorbed short-wave radiation density at the external surface of an opaque element.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.4.1
        Annex: None
        Equation/Table: Formula (19)
        Audit ID: EQ-52017-019
        Normative status: normative

    Mathematical form:
        q_sol_e = alpha_sol * (f_s * I_dir + I_dif)

    Parameters:
        solar_absorptance:
            Type: float
            Unit: dimensionless
            Meaning: Solar absorptance of the external opaque surface.
            Valid range: 0 <= solar_absorptance <= 1.
            Source: surface property input
        sunlit_factor_value:
            Type: float
            Unit: dimensionless
            Meaning: Sunlit factor for direct radiation.
            Valid range: 0 <= sunlit_factor_value <= 1.
            Source: Formula (20)
        direct_irradiance_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Direct solar irradiance reaching the surface.
            Valid range: >= 0.
            Source: climate/solar preprocessing
        diffuse_irradiance_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Diffuse solar irradiance reaching the surface.
            Valid range: >= 0.
            Source: climate/solar preprocessing

    Returns:
        Type: float
        Unit: W/m2
        Meaning: Absorbed external short-wave heat-flow density.

    Assumptions:
        - Direct and diffuse irradiance have already been projected to the target surface.

    Sign convention:
        - Positive flux is absorbed by the external surface.

    Unit convention:
        - Irradiance and heat-flow density are W/m2.

    Applicability:
        - Applicable to opaque external surfaces.

    Limitations:
        - Does not calculate irradiance from weather data; ISO 52010-1 is an external source.

    Raises:
        ValueError: If factors are outside [0, 1] or irradiances are negative.

    Examples:
        >>> external_opaque_shortwave_flux_w_m2(0.6, 0.5, 800.0, 100.0)
        300.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_sunlit_factor_and_shortwave_fluxes
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _check_fraction("solar_absorptance", solar_absorptance)
    _check_fraction("sunlit_factor_value", sunlit_factor_value)
    if direct_irradiance_w_m2 < 0.0 or diffuse_irradiance_w_m2 < 0.0:
        raise ValueError("irradiance values must be non-negative.")
    return solar_absorptance * (sunlit_factor_value * direct_irradiance_w_m2 + diffuse_irradiance_w_m2)


def direct_solar_entering_zone_w(direct_irradiance_w_m2: list[float] | tuple[float, ...], direct_solar_transmittance: list[float] | tuple[float, ...], sunlit_glazing_area_m2: list[float] | tuple[float, ...]) -> float:
    """
    Summary:
        Calculate direct solar heat flow entering the zone through glazing systems.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.4.2
        Annex: None
        Equation/Table: Formula (22)
        Audit ID: EQ-52017-022
        Normative status: normative

    Mathematical form:
        Phi_sol_dir = sum(I_dir_j * tau_dir_j * A_s_j)

    Parameters:
        direct_irradiance_w_m2:
            Type: list[float] | tuple[float, ...]
            Unit: W/m2
            Meaning: Direct irradiance reaching each glazing system.
            Valid range: each value >= 0.
            Source: climate/solar preprocessing
        direct_solar_transmittance:
            Type: list[float] | tuple[float, ...]
            Unit: dimensionless
            Meaning: Direct solar transmittance for each glazing system.
            Valid range: each value in [0, 1].
            Source: glazing optical data
        sunlit_glazing_area_m2:
            Type: list[float] | tuple[float, ...]
            Unit: m2
            Meaning: Sunlit area for each glazing system.
            Valid range: each value >= 0.
            Source: shading geometry calculation

    Returns:
        Type: float
        Unit: W
        Meaning: Direct solar heat flow entering the zone.

    Assumptions:
        - Optical data and sunlit areas are supplied explicitly.

    Sign convention:
        - Positive heat flow enters the zone.

    Unit convention:
        - W/m2 multiplied by m2 gives W.

    Applicability:
        - Applicable to glazing systems included in Formula (22).

    Limitations:
        - Does not calculate transmittance or sunlit area.

    Raises:
        ValueError: If list lengths differ, irradiance/area is negative, or transmittance is outside [0, 1].

    Examples:
        >>> direct_solar_entering_zone_w([800.0], [0.5], [2.0])
        800.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_zone_solar_heat_flows
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _check_equal_lengths(direct_irradiance_w_m2, direct_solar_transmittance, sunlit_glazing_area_m2)
    total_w = 0.0
    for irradiance_w_m2, transmittance, area_m2 in zip(direct_irradiance_w_m2, direct_solar_transmittance, sunlit_glazing_area_m2):
        if irradiance_w_m2 < 0.0 or area_m2 < 0.0:
            raise ValueError("irradiance and area values must be non-negative.")
        _check_fraction("direct_solar_transmittance", transmittance)
        total_w += irradiance_w_m2 * transmittance * area_m2
    return total_w


def diffuse_solar_entering_zone_w(diffuse_irradiance_w_m2: list[float] | tuple[float, ...], diffuse_solar_transmittance: list[float] | tuple[float, ...], glazing_area_m2: list[float] | tuple[float, ...]) -> float:
    """
    Summary:
        Calculate diffuse solar heat flow entering the zone through glazing systems.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.4.2
        Annex: None
        Equation/Table: Formula (23)
        Audit ID: EQ-52017-023
        Normative status: normative

    Mathematical form:
        Phi_sol_dif = sum(I_dif_j * tau_dif_j * A_j)

    Parameters:
        diffuse_irradiance_w_m2:
            Type: list[float] | tuple[float, ...]
            Unit: W/m2
            Meaning: Diffuse irradiance reaching each glazing system.
            Valid range: each value >= 0.
            Source: climate/solar preprocessing
        diffuse_solar_transmittance:
            Type: list[float] | tuple[float, ...]
            Unit: dimensionless
            Meaning: Diffuse solar transmittance for each glazing system.
            Valid range: each value in [0, 1].
            Source: glazing optical data
        glazing_area_m2:
            Type: list[float] | tuple[float, ...]
            Unit: m2
            Meaning: Glazing area for each glazing system.
            Valid range: each value >= 0.
            Source: geometry input

    Returns:
        Type: float
        Unit: W
        Meaning: Diffuse solar heat flow entering the zone.

    Assumptions:
        - Optical data and glazing areas are supplied explicitly.

    Sign convention:
        - Positive heat flow enters the zone.

    Unit convention:
        - W/m2 multiplied by m2 gives W.

    Applicability:
        - Applicable to glazing systems included in Formula (23).

    Limitations:
        - Does not calculate irradiance or transmittance.

    Raises:
        ValueError: If list lengths differ, irradiance/area is negative, or transmittance is outside [0, 1].

    Examples:
        >>> diffuse_solar_entering_zone_w([100.0], [0.6], [2.0])
        120.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_zone_solar_heat_flows
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _check_equal_lengths(diffuse_irradiance_w_m2, diffuse_solar_transmittance, glazing_area_m2)
    total_w = 0.0
    for irradiance_w_m2, transmittance, area_m2 in zip(diffuse_irradiance_w_m2, diffuse_solar_transmittance, glazing_area_m2):
        if irradiance_w_m2 < 0.0 or area_m2 < 0.0:
            raise ValueError("irradiance and area values must be non-negative.")
        _check_fraction("diffuse_solar_transmittance", transmittance)
        total_w += irradiance_w_m2 * transmittance * area_m2
    return total_w


def internal_opaque_shortwave_flux_w_m2(distribution_factor: float, solar_to_air_factor: float, solar_loss_factor: float, direct_solar_entering_zone_w_value: float, diffuse_solar_entering_zone_w_value: float, opaque_element_area_m2: float) -> float:
    """
    Summary:
        Calculate short-wave solar heat-flow density absorbed at an internal opaque surface.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.4.2
        Annex: None
        Equation/Table: Formula (21)
        Audit ID: EQ-52017-021
        Normative status: normative

    Mathematical form:
        q_sol_int = f_d * (1 - f_sa) * (1 - f_sl) * (Phi_sol_dir + Phi_sol_dif) / A

    Parameters:
        distribution_factor:
            Type: float
            Unit: dimensionless
            Meaning: Distribution factor for solar radiation at the internal surface.
            Valid range: 0 <= distribution_factor <= 1.
            Source: application model or explicit input
        solar_to_air_factor:
            Type: float
            Unit: dimensionless
            Meaning: Fraction of solar heat immediately transferred to internal air.
            Valid range: 0 <= solar_to_air_factor <= 1.
            Source: application model or explicit input
        solar_loss_factor:
            Type: float
            Unit: dimensionless
            Meaning: Fraction of solar radiation reflected back to outside.
            Valid range: 0 <= solar_loss_factor <= 1.
            Source: application model or explicit input
        direct_solar_entering_zone_w_value:
            Type: float
            Unit: W
            Meaning: Direct solar heat flow entering the zone.
            Valid range: >= 0.
            Source: Formula (22)
        diffuse_solar_entering_zone_w_value:
            Type: float
            Unit: W
            Meaning: Diffuse solar heat flow entering the zone.
            Valid range: >= 0.
            Source: Formula (23)
        opaque_element_area_m2:
            Type: float
            Unit: m2
            Meaning: Area of the opaque internal surface receiving the distributed solar heat.
            Valid range: > 0.
            Source: geometry input

    Returns:
        Type: float
        Unit: W/m2
        Meaning: Internal opaque short-wave heat-flow density.

    Assumptions:
        - Distribution, solar-to-air and loss factors are supplied explicitly.

    Sign convention:
        - Positive flux is absorbed by the internal surface.

    Unit convention:
        - Heat flow W divided by area m2 gives W/m2.

    Applicability:
        - Applicable to internal opaque surface solar distribution in a single zone.

    Limitations:
        - Does not determine the distribution factor or solar-loss factor.

    Raises:
        ValueError: If factors are outside [0, 1], heat flows are negative, or area is not positive.

    Examples:
        >>> internal_opaque_shortwave_flux_w_m2(0.25, 0.1, 0.2, 800.0, 200.0, 10.0)
        18.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_zone_solar_heat_flows
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    for name, value in (("distribution_factor", distribution_factor), ("solar_to_air_factor", solar_to_air_factor), ("solar_loss_factor", solar_loss_factor)):
        _check_fraction(name, value)
    if direct_solar_entering_zone_w_value < 0.0 or diffuse_solar_entering_zone_w_value < 0.0:
        raise ValueError("solar heat-flow values must be non-negative.")
    if opaque_element_area_m2 <= 0.0:
        raise ValueError("opaque_element_area_m2 must be greater than zero.")
    return distribution_factor * (1.0 - solar_to_air_factor) * (1.0 - solar_loss_factor) * (direct_solar_entering_zone_w_value + diffuse_solar_entering_zone_w_value) / opaque_element_area_m2


def transparent_element_shortwave_flux_w_m2(equivalent_solar_absorptance: float, sunlit_factor_value: float, direct_irradiance_w_m2: float, diffuse_irradiance_w_m2: float) -> float:
    """
    Summary:
        Calculate absorbed short-wave radiation density for an element of a glazing system.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.4.3
        Annex: None
        Equation/Table: Formula (24)
        Audit ID: EQ-52017-024
        Normative status: normative

    Mathematical form:
        q_sol_j = alpha'_sol_j * (f_s * I_dir + I_dif)

    Parameters:
        equivalent_solar_absorptance:
            Type: float
            Unit: dimensionless
            Meaning: Equivalent solar absorptance for the glazing-system element.
            Valid range: 0 <= equivalent_solar_absorptance <= 1.
            Source: glazing/blind optical data
        sunlit_factor_value:
            Type: float
            Unit: dimensionless
            Meaning: Sunlit factor for the transparent element.
            Valid range: 0 <= sunlit_factor_value <= 1.
            Source: Formula (20) or shading model
        direct_irradiance_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Direct irradiance reaching the glazing system.
            Valid range: >= 0.
            Source: climate/solar preprocessing
        diffuse_irradiance_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Diffuse irradiance reaching the glazing system.
            Valid range: >= 0.
            Source: climate/solar preprocessing

    Returns:
        Type: float
        Unit: W/m2
        Meaning: Absorbed short-wave heat-flow density for the transparent-system element.

    Assumptions:
        - Covered and uncovered blind/curtain portions are represented by separate calls if needed.

    Sign convention:
        - Positive flux is absorbed by the transparent-system element.

    Unit convention:
        - Irradiance and heat-flow density are W/m2.

    Applicability:
        - Applicable to glazing-system elements including blinds or curtains when equivalent optical data are supplied.

    Limitations:
        - Does not calculate equivalent solar absorptance.

    Raises:
        ValueError: If factors are outside [0, 1] or irradiance is negative.

    Examples:
        >>> transparent_element_shortwave_flux_w_m2(0.2, 0.5, 800.0, 100.0)
        100.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_sunlit_factor_and_shortwave_fluxes
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _check_fraction("equivalent_solar_absorptance", equivalent_solar_absorptance)
    _check_fraction("sunlit_factor_value", sunlit_factor_value)
    if direct_irradiance_w_m2 < 0.0 or diffuse_irradiance_w_m2 < 0.0:
        raise ValueError("irradiance values must be non-negative.")
    return equivalent_solar_absorptance * (sunlit_factor_value * direct_irradiance_w_m2 + diffuse_irradiance_w_m2)


def solar_to_air_heat_flow_w(solar_to_air_factor: float, solar_loss_factor: float, direct_solar_entering_zone_w_value: float, diffuse_solar_entering_zone_w_value: float) -> float:
    """
    Summary:
        Calculate the part of entering solar heat directly transferred to internal air.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.4.4
        Annex: None
        Equation/Table: Formula (25)
        Audit ID: EQ-52017-025
        Normative status: normative

    Mathematical form:
        Phi_sa = f_sa * (1 - f_sl) * (Phi_sol_dir + Phi_sol_dif)

    Parameters:
        solar_to_air_factor:
            Type: float
            Unit: dimensionless
            Meaning: Fraction of solar heat immediately transferred to the internal air.
            Valid range: 0 <= solar_to_air_factor <= 1.
            Source: application model or explicit input
        solar_loss_factor:
            Type: float
            Unit: dimensionless
            Meaning: Fraction of entering solar radiation reflected back outdoors.
            Valid range: 0 <= solar_loss_factor <= 1.
            Source: application model or explicit input
        direct_solar_entering_zone_w_value:
            Type: float
            Unit: W
            Meaning: Direct solar heat flow entering the zone.
            Valid range: >= 0.
            Source: Formula (22)
        diffuse_solar_entering_zone_w_value:
            Type: float
            Unit: W
            Meaning: Diffuse solar heat flow entering the zone.
            Valid range: >= 0.
            Source: Formula (23)

    Returns:
        Type: float
        Unit: W
        Meaning: Solar-to-air heat flow rate.

    Assumptions:
        - The solar-to-air and solar-loss factors are time-independent inputs.

    Sign convention:
        - Positive heat flow is supplied to internal air.

    Unit convention:
        - Heat flow rate is W.

    Applicability:
        - Applicable to the generic zone air balance when solar factors are defined.

    Limitations:
        - Does not provide typical factor values from ISO/TR 52016-2.

    Raises:
        ValueError: If factors are outside [0, 1] or heat-flow values are negative.

    Examples:
        >>> solar_to_air_heat_flow_w(0.1, 0.2, 800.0, 200.0)
        80.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_zone_solar_heat_flows
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _check_fraction("solar_to_air_factor", solar_to_air_factor)
    _check_fraction("solar_loss_factor", solar_loss_factor)
    if direct_solar_entering_zone_w_value < 0.0 or diffuse_solar_entering_zone_w_value < 0.0:
        raise ValueError("solar heat-flow values must be non-negative.")
    return solar_to_air_factor * (1.0 - solar_loss_factor) * (direct_solar_entering_zone_w_value + diffuse_solar_entering_zone_w_value)


def _check_fraction(name: str, value: float) -> None:
    if not 0.0 <= value <= 1.0:
        raise ValueError(f"{name} must be between 0 and 1.")


def _check_equal_lengths(*arrays: list[float] | tuple[float, ...]) -> None:
    lengths = {len(array) for array in arrays}
    if len(lengths) != 1:
        raise ValueError("input lists must have the same length.")
