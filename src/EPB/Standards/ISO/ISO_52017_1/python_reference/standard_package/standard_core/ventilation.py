"""Ventilation sensible and latent heat-flow equations from ISO 52017-1."""

from __future__ import annotations

LATENT_HEAT_OF_VAPORIZATION_WATER_J_KG = 2_466_000.0


def sensible_ventilation_heat_flow_w(specific_heat_capacity_air_j_kgk: float, dry_air_density_kg_m3: float, volume_air_flow_rate_m3_s: float, supply_air_temperature_c: float, internal_air_temperature_c: float) -> float:
    """
    Summary:
        Calculate net sensible heat flow to zone air due to natural and mechanical ventilation.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.8
        Annex: None
        Equation/Table: Formula (32)
        Audit ID: EQ-52017-032
        Normative status: normative

    Mathematical form:
        Phi_V = c_a * rho_a * q_V_in * (theta_sup_a - theta_int_a)

    Parameters:
        specific_heat_capacity_air_j_kgk:
            Type: float
            Unit: J/(kg K)
            Meaning: Specific heat capacity of supply air.
            Valid range: > 0.
            Source: physical data input
        dry_air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Density of dry air.
            Valid range: > 0.
            Source: physical data input
        volume_air_flow_rate_m3_s:
            Type: float
            Unit: m3/s
            Meaning: Total volume air flow rate entering the building zone.
            Valid range: >= 0.
            Source: ventilation/infiltration model or input
        supply_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Supply air temperature.
            Valid range: finite real number.
            Source: boundary or HVAC input
        internal_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Internal air temperature.
            Valid range: finite real number.
            Source: zone air balance solution

    Returns:
        Type: float
        Unit: W
        Meaning: Net sensible ventilation heat flow to zone air.

    Assumptions:
        - Air-flow and density assumptions are mutually consistent as required by the standard note.

    Sign convention:
        - Positive heat flow means the supply air is warmer than internal air.

    Unit convention:
        - qV is m3/s, not m3/h.

    Applicability:
        - Applicable to natural and mechanical ventilation heat flow entering a single zone.

    Limitations:
        - Does not calculate airflow rate, heat recovery or supply-air source conditions.

    Raises:
        ValueError: If physical coefficients are not positive or flow rate is negative.

    Examples:
        >>> sensible_ventilation_heat_flow_w(1000.0, 1.2, 0.1, 15.0, 20.0)
        -600.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_ventilation_heat_flows
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if specific_heat_capacity_air_j_kgk <= 0.0:
        raise ValueError("specific_heat_capacity_air_j_kgk must be greater than zero.")
    if dry_air_density_kg_m3 <= 0.0:
        raise ValueError("dry_air_density_kg_m3 must be greater than zero.")
    if volume_air_flow_rate_m3_s < 0.0:
        raise ValueError("volume_air_flow_rate_m3_s must be non-negative.")
    return specific_heat_capacity_air_j_kgk * dry_air_density_kg_m3 * volume_air_flow_rate_m3_s * (supply_air_temperature_c - internal_air_temperature_c)


def latent_ventilation_heat_flow_w(latent_heat_of_vaporization_j_kg: float, dry_air_density_kg_m3: float, volume_air_flow_rate_m3_s: float, supply_moisture_content_kg_kg: float, internal_moisture_content_kg_kg: float) -> float:
    """
    Summary:
        Calculate latent heat flow due to ventilation moisture exchange.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.8
        Annex: None
        Equation/Table: Formula (33)
        Audit ID: EQ-52017-033
        Normative status: normative

    Mathematical form:
        Phi_V_lat = h_we * rho_a * q_V_in * (x_sup_a - x_int_a)

    Parameters:
        latent_heat_of_vaporization_j_kg:
            Type: float
            Unit: J/kg
            Meaning: Latent heat of vaporization of water.
            Valid range: > 0.
            Source: standard constant or explicit input
        dry_air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Density of dry air.
            Valid range: > 0.
            Source: physical data input
        volume_air_flow_rate_m3_s:
            Type: float
            Unit: m3/s
            Meaning: Total volume air flow rate entering the building zone.
            Valid range: >= 0.
            Source: ventilation/infiltration model or input
        supply_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg(dry air)
            Meaning: Supply air moisture content.
            Valid range: >= 0.
            Source: moisture boundary input
        internal_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg(dry air)
            Meaning: Internal air moisture content.
            Valid range: >= 0.
            Source: moisture balance solution

    Returns:
        Type: float
        Unit: W
        Meaning: Latent ventilation heat flow.

    Assumptions:
        - Moisture contents are expressed per kg of dry air.

    Sign convention:
        - Positive heat flow means the supply air has higher moisture content than internal air.

    Unit convention:
        - qV is m3/s, not m3/h.

    Applicability:
        - Applicable to ventilation latent heat flow in the generic moisture/latent balance.

    Limitations:
        - Does not calculate moisture content from relative humidity or vapour pressure.

    Raises:
        ValueError: If physical coefficients are not positive, flow rate is negative, or moisture contents are negative.

    Examples:
        >>> latent_ventilation_heat_flow_w(2466000.0, 1.2, 0.1, 0.008, 0.010)
        -591.84

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_ventilation_heat_flows
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if latent_heat_of_vaporization_j_kg <= 0.0:
        raise ValueError("latent_heat_of_vaporization_j_kg must be greater than zero.")
    if dry_air_density_kg_m3 <= 0.0:
        raise ValueError("dry_air_density_kg_m3 must be greater than zero.")
    if volume_air_flow_rate_m3_s < 0.0:
        raise ValueError("volume_air_flow_rate_m3_s must be non-negative.")
    if supply_moisture_content_kg_kg < 0.0 or internal_moisture_content_kg_kg < 0.0:
        raise ValueError("moisture contents must be non-negative.")
    return latent_heat_of_vaporization_j_kg * dry_air_density_kg_m3 * volume_air_flow_rate_m3_s * (supply_moisture_content_kg_kg - internal_moisture_content_kg_kg)
