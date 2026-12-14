"""Thermal and moisture balance residual equations from ISO 52017-1."""

from __future__ import annotations


def sensible_air_balance_residual_w(surface_areas_m2: list[float] | tuple[float, ...], internal_surface_convective_fluxes_w_m2: list[float] | tuple[float, ...], ventilation_heat_flow_w: float, convective_internal_gains_w: float, convective_heating_cooling_load_w: float, solar_to_air_heat_flow_w: float, ventilated_air_layer_heat_flow_w: float, thermal_bridge_heat_flow_w: float, specific_heat_capacity_air_j_kgk: float, internal_air_density_kg_m3: float, internal_air_volume_m3: float, internal_air_temperature_derivative_k_s: float) -> float:
    """
    Summary:
        Calculate the residual of the sensible internal-air heat balance.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.2
        Annex: None
        Equation/Table: Formula (3)
        Audit ID: EQ-52017-003
        Normative status: normative

    Mathematical form:
        residual = sum(A_j*q_c_i_j) + Phi_V + Phi_int_c + Phi_HC_ld_c + Phi_sa + Phi_va + Phi_tb - c_a*rho_int_a*V_int_a*dtheta_int_a/dt

    Parameters:
        surface_areas_m2:
            Type: list[float] | tuple[float, ...]
            Unit: m2
            Meaning: Areas of internal surfaces delimiting zone air.
            Valid range: each area >= 0; same length as internal_surface_convective_fluxes_w_m2.
            Source: geometry input
        internal_surface_convective_fluxes_w_m2:
            Type: list[float] | tuple[float, ...]
            Unit: W/m2
            Meaning: Convective heat-flow densities at internal surfaces.
            Valid range: finite real numbers.
            Source: Formula (13)
        ventilation_heat_flow_w:
            Type: float
            Unit: W
            Meaning: Net sensible heat flow by ventilation.
            Valid range: finite real number.
            Source: Formula (32)
        convective_internal_gains_w:
            Type: float
            Unit: W
            Meaning: Convective fraction of internal gains.
            Valid range: finite real number.
            Source: internal gains input
        convective_heating_cooling_load_w:
            Type: float
            Unit: W
            Meaning: Convective part of sensible heating or cooling load.
            Valid range: finite real number.
            Source: system/control model
        solar_to_air_heat_flow_w:
            Type: float
            Unit: W
            Meaning: Solar-to-air heat flow.
            Valid range: finite real number.
            Source: Formula (25)
        ventilated_air_layer_heat_flow_w:
            Type: float
            Unit: W
            Meaning: Heat flow due to air entering through ventilated layers.
            Valid range: finite real number.
            Source: Formula (15)
        thermal_bridge_heat_flow_w:
            Type: float
            Unit: W
            Meaning: Heat flow due to thermal bridges.
            Valid range: finite real number.
            Source: Formula (17)
        specific_heat_capacity_air_j_kgk:
            Type: float
            Unit: J/(kg K)
            Meaning: Specific heat capacity of air.
            Valid range: > 0.
            Source: physical data input
        internal_air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Density of internal dry air.
            Valid range: > 0.
            Source: physical data input
        internal_air_volume_m3:
            Type: float
            Unit: m3
            Meaning: Internal air volume.
            Valid range: >= 0.
            Source: geometry input
        internal_air_temperature_derivative_k_s:
            Type: float
            Unit: K/s
            Meaning: Time derivative of internal air temperature.
            Valid range: finite real number.
            Source: numerical model

    Returns:
        Type: float
        Unit: W
        Meaning: Left-minus-right residual of Formula (3); zero means balanced.

    Assumptions:
        - Heat flow rates to internal air are supplied according to the sign convention used by the caller.

    Sign convention:
        - Positive residual means summed heat input to air exceeds the air storage term.

    Unit convention:
        - Time derivative is per second.

    Applicability:
        - Applicable as a residual kernel for a single building thermal zone.

    Limitations:
        - Does not solve the global temperature system or choose a time-integration scheme.

    Raises:
        ValueError: If list lengths differ, areas are negative, or physical coefficients are invalid.

    Examples:
        >>> sensible_air_balance_residual_w([10.0], [2.0], 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 1000.0, 1.2, 10.0, 20.0/(1000.0*1.2*10.0))
        0.0

    Tests:
        Unit tests:
            - tests/test_balance_equations.py::test_sensible_air_balance_residual
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if len(surface_areas_m2) != len(internal_surface_convective_fluxes_w_m2):
        raise ValueError("surface_areas_m2 and internal_surface_convective_fluxes_w_m2 must have the same length.")
    if any(area_m2 < 0.0 for area_m2 in surface_areas_m2):
        raise ValueError("surface areas must be non-negative.")
    if specific_heat_capacity_air_j_kgk <= 0.0 or internal_air_density_kg_m3 <= 0.0:
        raise ValueError("air heat capacity and density must be greater than zero.")
    if internal_air_volume_m3 < 0.0:
        raise ValueError("internal_air_volume_m3 must be non-negative.")
    lhs_w = sum(area_m2 * flux_w_m2 for area_m2, flux_w_m2 in zip(surface_areas_m2, internal_surface_convective_fluxes_w_m2))
    lhs_w += ventilation_heat_flow_w + convective_internal_gains_w + convective_heating_cooling_load_w
    lhs_w += solar_to_air_heat_flow_w + ventilated_air_layer_heat_flow_w + thermal_bridge_heat_flow_w
    rhs_w = specific_heat_capacity_air_j_kgk * internal_air_density_kg_m3 * internal_air_volume_m3 * internal_air_temperature_derivative_k_s
    return lhs_w - rhs_w


def internal_surface_balance_residual_w_m2(longwave_flux_w_m2: float, solar_flux_w_m2: float, convective_flux_w_m2: float, conduction_flux_w_m2: float, radiative_internal_gain_flux_w_m2: float, radiative_heating_cooling_load_flux_w_m2: float) -> float:
    """
    Summary:
        Calculate the residual of the internal surface heat balance.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.3
        Annex: None
        Equation/Table: Formula (4)
        Audit ID: EQ-52017-004
        Normative status: normative

    Mathematical form:
        residual = q_lr + q_sol + q_c + q_cd + q_i_r + q_HC_ld_r

    Parameters:
        longwave_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Long-wave radiative heat-flow density.
            Valid range: finite real number.
            Source: Formula (29)
        solar_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Absorbed short-wave solar heat-flow density.
            Valid range: finite real number.
            Source: Formula (21) or (24)
        convective_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Convective heat-flow density.
            Valid range: finite real number.
            Source: Formula (13)
        conduction_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Conductive heat-flow density.
            Valid range: finite real number.
            Source: Formula (11)
        radiative_internal_gain_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Radiative component of internal gains per area.
            Valid range: finite real number.
            Source: Formula (5)
        radiative_heating_cooling_load_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Radiative component of sensible load per area.
            Valid range: finite real number.
            Source: Formula (6)

    Returns:
        Type: float
        Unit: W/m2
        Meaning: Internal surface residual; zero means balanced.

    Assumptions:
        - All fluxes follow the sign convention of Formula (4).

    Sign convention:
        - Positive residual means heat inputs to the surface exceed outputs under the supplied signs.

    Unit convention:
        - All terms are W/m2.

    Applicability:
        - Applicable to residual assembly for internal surface temperature solution.

    Limitations:
        - Does not solve for the surface temperature.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> internal_surface_balance_residual_w_m2(1.0, 2.0, -1.0, -2.0, 0.0, 0.0)
        0.0

    Tests:
        Unit tests:
            - tests/test_balance_equations.py::test_surface_balance_residuals
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return longwave_flux_w_m2 + solar_flux_w_m2 + convective_flux_w_m2 + conduction_flux_w_m2 + radiative_internal_gain_flux_w_m2 + radiative_heating_cooling_load_flux_w_m2


def solid_layer_interface_balance_residual_w_m2(conduction_flux_from_previous_surface_w_m2: float, conduction_flux_from_next_surface_w_m2: float, solar_flux_w_m2: float) -> float:
    """
    Summary:
        Calculate the balance residual at a surface delimiting two solid layers.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.4
        Annex: None
        Equation/Table: Formula (7)
        Audit ID: EQ-52017-007
        Normative status: normative

    Mathematical form:
        residual = q_cd_j_minus_1 + q_cd_j_plus_1 + q_sol_j

    Parameters:
        conduction_flux_from_previous_surface_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Conductive heat-flow density from the j-1 surface.
            Valid range: finite real number.
            Source: Formula (11)
        conduction_flux_from_next_surface_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Conductive heat-flow density from the j+1 surface.
            Valid range: finite real number.
            Source: Formula (11)
        solar_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Absorbed short-wave solar heat-flow density at surface j.
            Valid range: finite real number.
            Source: Formula (24) or other source term

    Returns:
        Type: float
        Unit: W/m2
        Meaning: Interface residual; zero means balanced.

    Assumptions:
        - Flux signs follow Formula (7).

    Sign convention:
        - Positive residual means net heat input to the interface under supplied signs.

    Unit convention:
        - All terms are W/m2.

    Applicability:
        - Applicable to internal layer-interface balance residuals.

    Limitations:
        - Does not solve for the interface temperature.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> solid_layer_interface_balance_residual_w_m2(3.0, -1.0, -2.0)
        0.0

    Tests:
        Unit tests:
            - tests/test_balance_equations.py::test_surface_balance_residuals
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return conduction_flux_from_previous_surface_w_m2 + conduction_flux_from_next_surface_w_m2 + solar_flux_w_m2


def air_layer_surface_balance_residual_w_m2(convective_flux_w_m2: float, longwave_flux_w_m2: float, conduction_flux_w_m2: float, solar_flux_w_m2: float) -> float:
    """
    Summary:
        Calculate the residual for a surface delimiting an air layer.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.5
        Annex: None
        Equation/Table: Formula (8)
        Audit ID: EQ-52017-008
        Normative status: normative

    Mathematical form:
        residual = q_c + q_lr + q_cd + q_sol

    Parameters:
        convective_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Convective heat-flow density released to the air layer.
            Valid range: finite real number.
            Source: Formula (14) or (16)
        longwave_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Long-wave radiative heat-flow density across the air layer.
            Valid range: finite real number.
            Source: Formula (31)
        conduction_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Conductive heat-flow density.
            Valid range: finite real number.
            Source: Formula (11)
        solar_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Absorbed short-wave heat-flow density.
            Valid range: finite real number.
            Source: Formula (24)

    Returns:
        Type: float
        Unit: W/m2
        Meaning: Air-layer surface residual; zero means balanced.

    Assumptions:
        - Flux signs follow Formula (8).

    Sign convention:
        - Positive residual means net heat input to the air-layer boundary surface.

    Unit convention:
        - All terms are W/m2.

    Applicability:
        - Applicable to surface balances adjacent to air layers.

    Limitations:
        - Does not solve for surface or air-layer temperatures.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> air_layer_surface_balance_residual_w_m2(1.0, 2.0, -1.0, -2.0)
        0.0

    Tests:
        Unit tests:
            - tests/test_balance_equations.py::test_surface_balance_residuals
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return convective_flux_w_m2 + longwave_flux_w_m2 + conduction_flux_w_m2 + solar_flux_w_m2


def external_surface_balance_residual_w_m2(longwave_flux_w_m2: float, solar_flux_w_m2: float, convective_flux_w_m2: float, conduction_flux_w_m2: float) -> float:
    """
    Summary:
        Calculate the residual of an external surface heat balance.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.6
        Annex: None
        Equation/Table: Formula (9)
        Audit ID: EQ-52017-009
        Normative status: normative

    Mathematical form:
        residual = q_lr + q_sol + q_c + q_cd

    Parameters:
        longwave_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Long-wave radiative heat-flow density at external surface.
            Valid range: finite real number.
            Source: Formula (26)
        solar_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Absorbed short-wave heat-flow density at external surface.
            Valid range: finite real number.
            Source: Formula (19)
        convective_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Convective heat-flow density with external air.
            Valid range: finite real number.
            Source: Formula (13)
        conduction_flux_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Conductive heat-flow density.
            Valid range: finite real number.
            Source: Formula (11)

    Returns:
        Type: float
        Unit: W/m2
        Meaning: External surface residual; zero means balanced.

    Assumptions:
        - Flux signs follow Formula (9).

    Sign convention:
        - Positive residual means net heat input to the external surface.

    Unit convention:
        - All terms are W/m2.

    Applicability:
        - Applicable to external surface balances.

    Limitations:
        - Does not solve for the external surface temperature.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> external_surface_balance_residual_w_m2(1.0, 2.0, -1.0, -2.0)
        0.0

    Tests:
        Unit tests:
            - tests/test_balance_equations.py::test_surface_balance_residuals
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return longwave_flux_w_m2 + solar_flux_w_m2 + convective_flux_w_m2 + conduction_flux_w_m2


def zone_moisture_balance_residual_kg_s(dry_air_density_kg_m3: float, volume_air_flow_rate_m3_s: float, supply_moisture_content_kg_kg: float, internal_moisture_content_kg_kg: float, internal_moisture_production_kg_s: float, moisture_absorption_kg_s: float, humidification_dehumidification_load_kg_s: float, internal_air_volume_m3: float, internal_moisture_content_derivative_kg_kg_s: float) -> float:
    """
    Summary:
        Calculate the residual of the building-zone moisture balance.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.6.1
        Annex: None
        Equation/Table: Formula (34)
        Audit ID: EQ-52017-034
        Normative status: normative

    Mathematical form:
        residual = rho*qV*(x_sup - x_int) + G_int - G_abs + G_DHU_ld - rho*V*dx_int/dt

    Parameters:
        dry_air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Density of internal dry air.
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
            Source: moisture balance state
        internal_moisture_production_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Moisture production in the zone.
            Valid range: finite real number.
            Source: occupancy/internal source input
        moisture_absorption_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Moisture absorption by materials; desorption is negative.
            Valid range: finite real number.
            Source: external hygrothermal model or explicit input
        humidification_dehumidification_load_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Humidification supply load if positive or dehumidification removal load if negative.
            Valid range: finite real number.
            Source: control/load calculation or input
        internal_air_volume_m3:
            Type: float
            Unit: m3
            Meaning: Volume of indoor air.
            Valid range: >= 0.
            Source: geometry input
        internal_moisture_content_derivative_kg_kg_s:
            Type: float
            Unit: kg/kg/s
            Meaning: Time derivative of internal moisture content.
            Valid range: finite real number.
            Source: numerical model

    Returns:
        Type: float
        Unit: kg/s
        Meaning: Left-minus-right residual of Formula (34); zero means balanced.

    Assumptions:
        - Absorption is positive when moisture is removed from zone air.
        - Desorption is represented by a negative moisture_absorption_kg_s value.

    Sign convention:
        - Positive residual means net moisture input exceeds moisture storage increase.

    Unit convention:
        - qV is m3/s and moisture contents are kg/kg dry air.

    Applicability:
        - Applicable as a residual kernel for the generic latent/moisture balance.

    Limitations:
        - ISO 52017-1 gives no normative absorption/desorption model; the term must be supplied externally.

    Raises:
        ValueError: If density is not positive, flow/volume is negative, or moisture contents are negative.

    Examples:
        >>> zone_moisture_balance_residual_kg_s(1.2, 0.1, 0.010, 0.008, 0.0, 0.0, 0.0, 10.0, 0.0002/12.0)
        0.0

    Tests:
        Unit tests:
            - tests/test_balance_equations.py::test_zone_moisture_balance_residual
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if dry_air_density_kg_m3 <= 0.0:
        raise ValueError("dry_air_density_kg_m3 must be greater than zero.")
    if volume_air_flow_rate_m3_s < 0.0:
        raise ValueError("volume_air_flow_rate_m3_s must be non-negative.")
    if internal_air_volume_m3 < 0.0:
        raise ValueError("internal_air_volume_m3 must be non-negative.")
    if supply_moisture_content_kg_kg < 0.0 or internal_moisture_content_kg_kg < 0.0:
        raise ValueError("moisture contents must be non-negative.")
    lhs_kg_s = dry_air_density_kg_m3 * volume_air_flow_rate_m3_s * (supply_moisture_content_kg_kg - internal_moisture_content_kg_kg)
    lhs_kg_s += internal_moisture_production_kg_s - moisture_absorption_kg_s + humidification_dehumidification_load_kg_s
    rhs_kg_s = dry_air_density_kg_m3 * internal_air_volume_m3 * internal_moisture_content_derivative_kg_kg_s
    return lhs_kg_s - rhs_kg_s
