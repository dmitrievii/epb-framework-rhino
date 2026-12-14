"""Convective heat-transfer equations from ISO 52017-1."""

from __future__ import annotations


def surface_convective_flux_w_m2(convective_coefficient_w_m2k: float, surface_temperature_c: float, air_temperature_c: float) -> float:
    """
    Summary:
        Calculate convective heat-flow density at an internal or external element surface.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.2.2
        Annex: None
        Equation/Table: Formula (13)
        Audit ID: EQ-52017-013
        Normative status: normative

    Mathematical form:
        q_c = h_c * (theta_s - theta_a)

    Parameters:
        convective_coefficient_w_m2k:
            Type: float
            Unit: W/(m2 K)
            Meaning: Convective heat-transfer coefficient of the surface.
            Valid range: >= 0.
            Source: application standard or explicit input
        surface_temperature_c:
            Type: float
            Unit: degC
            Meaning: Surface temperature.
            Valid range: finite real number.
            Source: surface balance solution or boundary input
        air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Adjacent air temperature.
            Valid range: finite real number.
            Source: air balance solution or boundary input

    Returns:
        Type: float
        Unit: W/m2
        Meaning: Convective heat-flow density at the surface.

    Assumptions:
        - The convective coefficient is supplied explicitly and is not selected by this function.

    Sign convention:
        - Positive flux occurs when the surface is warmer than the adjacent air.

    Unit convention:
        - Temperature difference may be computed from Celsius values.

    Applicability:
        - Applicable to internal and external surfaces when the coefficient source is defined elsewhere.

    Limitations:
        - Does not calculate natural/forced convection coefficients.

    Raises:
        ValueError: If convective_coefficient_w_m2k is negative.

    Examples:
        >>> surface_convective_flux_w_m2(3.0, 22.0, 20.0)
        6.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_surface_convective_flux_sign_and_boundary
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if convective_coefficient_w_m2k < 0.0:
        raise ValueError("convective_coefficient_w_m2k must be non-negative.")
    return convective_coefficient_w_m2k * (surface_temperature_c - air_temperature_c)


def unventilated_air_layer_flux_w_m2(air_layer_conductance_w_m2k: float, temperature_difference_k: float) -> float:
    """
    Summary:
        Calculate convective heat-flow density through an unventilated air layer.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.2.3
        Annex: None
        Equation/Table: Formula (14)
        Audit ID: EQ-52017-014
        Normative status: normative

    Mathematical form:
        q_c = Lambda_a * Delta_theta

    Parameters:
        air_layer_conductance_w_m2k:
            Type: float
            Unit: W/(m2 K)
            Meaning: Thermal conductance of the air layer.
            Valid range: >= 0.
            Source: application standard or explicit input
        temperature_difference_k:
            Type: float
            Unit: K
            Meaning: Temperature difference between surfaces delimiting the air layer.
            Valid range: finite real number.
            Source: surface temperatures

    Returns:
        Type: float
        Unit: W/m2
        Meaning: Convective heat-flow density through the unventilated air layer.

    Assumptions:
        - The conductance value is supplied explicitly.

    Sign convention:
        - The sign follows the supplied temperature_difference_k.

    Unit convention:
        - Conductance is represented as W/(m2 K) in this implementation.

    Applicability:
        - Applicable to unventilated air layers bounded by two isothermal parallel surfaces.

    Limitations:
        - Does not determine the air-layer conductance from geometry or orientation.

    Raises:
        ValueError: If air_layer_conductance_w_m2k is negative.

    Examples:
        >>> unventilated_air_layer_flux_w_m2(2.0, 3.0)
        6.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_unventilated_air_layer_flux
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if air_layer_conductance_w_m2k < 0.0:
        raise ValueError("air_layer_conductance_w_m2k must be non-negative.")
    return air_layer_conductance_w_m2k * temperature_difference_k


def ventilated_air_layer_to_zone_heat_flow_w(mass_air_flow_kg_s: float, specific_heat_capacity_air_j_kgk: float, leaving_layer_air_temperature_c: float, internal_air_temperature_c: float) -> float:
    """
    Summary:
        Calculate convective heat flow from ventilated air-layer airflow entering the zone.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.2.4
        Annex: None
        Equation/Table: Formula (15)
        Audit ID: EQ-52017-015
        Normative status: normative

    Mathematical form:
        Phi_va = m_a_v * c_a * (theta_l - theta_int_a)

    Parameters:
        mass_air_flow_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Mass air flow through the air layer.
            Valid range: >= 0.
            Source: airflow model or explicit input
        specific_heat_capacity_air_j_kgk:
            Type: float
            Unit: J/(kg K)
            Meaning: Specific heat capacity of air.
            Valid range: > 0.
            Source: physical data input
        leaving_layer_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Temperature of air leaving the air layer.
            Valid range: finite real number.
            Source: air-layer model
        internal_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Internal air temperature of the zone.
            Valid range: finite real number.
            Source: air balance solution

    Returns:
        Type: float
        Unit: W
        Meaning: Convective heat flow due to air passing through the layer and into the zone.

    Assumptions:
        - Air enters the zone after leaving the air layer.

    Sign convention:
        - Positive heat flow means the entering air is warmer than the zone air.

    Unit convention:
        - Temperature difference may be computed from Celsius values.

    Applicability:
        - Applicable to ventilated air layers that communicate with the building zone.

    Limitations:
        - Does not compute mass flow rate or leaving-layer temperature.

    Raises:
        ValueError: If mass flow is negative or specific heat is not positive.

    Examples:
        >>> ventilated_air_layer_to_zone_heat_flow_w(0.1, 1000.0, 25.0, 20.0)
        500.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_ventilated_air_layer_to_zone_heat_flow
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if mass_air_flow_kg_s < 0.0:
        raise ValueError("mass_air_flow_kg_s must be non-negative.")
    if specific_heat_capacity_air_j_kgk <= 0.0:
        raise ValueError("specific_heat_capacity_air_j_kgk must be greater than zero.")
    return mass_air_flow_kg_s * specific_heat_capacity_air_j_kgk * (leaving_layer_air_temperature_c - internal_air_temperature_c)


def ventilated_layer_surface_heat_flows_w(ventilated_layer_coefficient_w_m2k: float, contact_area_m2: float, first_surface_temperature_c: float, second_surface_temperature_c: float, equivalent_air_temperature_c: float) -> tuple[float, float]:
    """
    Summary:
        Calculate paired convective heat flows between the two bounding surfaces and air in a ventilated layer.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.2.4
        Annex: None
        Equation/Table: Formula (16)
        Audit ID: EQ-52017-016
        Normative status: normative

    Mathematical form:
        Phi_c_j = h_a * A_c * (theta_j - theta_eq); Phi_c_j1 = h_a * A_c * (theta_j1 - theta_eq)

    Parameters:
        ventilated_layer_coefficient_w_m2k:
            Type: float
            Unit: W/(m2 K)
            Meaning: Convective heat-transfer coefficient for ventilated layers.
            Valid range: >= 0.
            Source: application standard or explicit input
        contact_area_m2:
            Type: float
            Unit: m2
            Meaning: Area of each surface in contact with the air layer.
            Valid range: >= 0.
            Source: geometry input
        first_surface_temperature_c:
            Type: float
            Unit: degC
            Meaning: Temperature of surface j.
            Valid range: finite real number.
            Source: surface balance solution
        second_surface_temperature_c:
            Type: float
            Unit: degC
            Meaning: Temperature of surface j+1.
            Valid range: finite real number.
            Source: surface balance solution
        equivalent_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Equivalent temperature of the air in the layer.
            Valid range: finite real number.
            Source: ventilated air-layer model

    Returns:
        Type: tuple[float, float]
        Unit: W
        Meaning: Heat flows for surfaces j and j+1.

    Assumptions:
        - The same contact area and coefficient are used for both bounding surfaces.

    Sign convention:
        - A positive component means the respective surface is warmer than the equivalent layer air.

    Unit convention:
        - Temperature differences may be computed from Celsius values.

    Applicability:
        - Applicable to the two-surface representation in Formula (16).

    Limitations:
        - Does not calculate equivalent layer-air temperature.

    Raises:
        ValueError: If coefficient or area is negative.

    Examples:
        >>> ventilated_layer_surface_heat_flows_w(2.0, 10.0, 23.0, 19.0, 20.0)
        (60.0, -20.0)

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_ventilated_layer_surface_heat_flows
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if ventilated_layer_coefficient_w_m2k < 0.0:
        raise ValueError("ventilated_layer_coefficient_w_m2k must be non-negative.")
    if contact_area_m2 < 0.0:
        raise ValueError("contact_area_m2 must be non-negative.")
    factor_w_k = ventilated_layer_coefficient_w_m2k * contact_area_m2
    return (
        factor_w_k * (first_surface_temperature_c - equivalent_air_temperature_c),
        factor_w_k * (second_surface_temperature_c - equivalent_air_temperature_c),
    )
