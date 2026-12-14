"""Thermal bridge equations from ISO 52017-1."""

from __future__ import annotations


def thermal_bridge_heat_transfer_w_k(linear_bridge_lengths_m: list[float] | tuple[float, ...], linear_thermal_transmittances_w_mk: list[float] | tuple[float, ...], point_thermal_transmittances_w_k: list[float] | tuple[float, ...] | None = None) -> float:
    """
    Summary:
        Calculate the thermal-bridge heat transfer coefficient from linear and point bridge terms.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.3
        Annex: None
        Equation/Table: Formula (18)
        Audit ID: EQ-52017-018
        Normative status: normative

    Mathematical form:
        H_tb = sum(l_k * Psi_k) + sum(chi_j)

    Parameters:
        linear_bridge_lengths_m:
            Type: list[float] | tuple[float, ...]
            Unit: m
            Meaning: Lengths of linear thermal bridges.
            Valid range: each length >= 0; same length as linear_thermal_transmittances_w_mk.
            Source: geometry input
        linear_thermal_transmittances_w_mk:
            Type: list[float] | tuple[float, ...]
            Unit: W/(m K)
            Meaning: Linear thermal transmittances of thermal bridges.
            Valid range: finite real numbers.
            Source: thermal bridge input or external standard
        point_thermal_transmittances_w_k:
            Type: list[float] | tuple[float, ...] | None
            Unit: W/K
            Meaning: Point thermal transmittances.
            Valid range: finite real numbers; None means no point bridges.
            Source: thermal bridge input or external standard

    Returns:
        Type: float
        Unit: W/K
        Meaning: Thermal-bridge heat transfer coefficient.

    Assumptions:
        - Thermal bridges have no heat capacity, as stated in ISO 52017-1.

    Sign convention:
        - The coefficient is non-directional; sign is introduced by Formula (17).

    Unit convention:
        - Length times linear transmittance gives W/K.

    Applicability:
        - Applicable when linear and point thermal bridge data are supplied explicitly.

    Limitations:
        - Does not calculate Psi or chi values from geometry.

    Raises:
        ValueError: If linear list lengths differ or any linear bridge length is negative.

    Examples:
        >>> thermal_bridge_heat_transfer_w_k([2.0, 3.0], [0.1, 0.2], [0.05])
        0.8500000000000001

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_thermal_bridge_coefficient_and_heat_flow
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if len(linear_bridge_lengths_m) != len(linear_thermal_transmittances_w_mk):
        raise ValueError("linear bridge length and transmittance lists must have the same length.")
    if any(length_m < 0.0 for length_m in linear_bridge_lengths_m):
        raise ValueError("linear bridge lengths must be non-negative.")
    point_values = point_thermal_transmittances_w_k or []
    return sum(length_m * psi_w_mk for length_m, psi_w_mk in zip(linear_bridge_lengths_m, linear_thermal_transmittances_w_mk)) + sum(point_values)


def thermal_bridge_heat_flow_w(thermal_bridge_heat_transfer_w_k: float, internal_reference_temperature_c: float, external_air_temperature_c: float) -> float:
    """
    Summary:
        Calculate heat flow rate due to thermal bridges using the temperature difference in Formula (17).

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.3
        Annex: None
        Equation/Table: Formula (17)
        Audit ID: EQ-52017-017
        Normative status: normative

    Mathematical form:
        Phi_tb = H_tb * (theta_i - theta_e_a)

    Parameters:
        thermal_bridge_heat_transfer_w_k:
            Type: float
            Unit: W/K
            Meaning: Thermal-bridge heat transfer coefficient.
            Valid range: >= 0.
            Source: Formula (18)
        internal_reference_temperature_c:
            Type: float
            Unit: degC
            Meaning: Internal reference temperature in Formula (17).
            Valid range: finite real number.
            Source: zone air or application-specific internal reference temperature
        external_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: External air temperature.
            Valid range: finite real number.
            Source: climatic boundary input

    Returns:
        Type: float
        Unit: W
        Meaning: Thermal-bridge heat flow rate according to Formula (17).

    Assumptions:
        - Thermal bridges are directly thermally coupled to internal and outdoor air temperatures.

    Sign convention:
        - Positive value follows the printed Formula (17) when internal_reference_temperature_c exceeds external_air_temperature_c.

    Unit convention:
        - Celsius temperature differences are used as Kelvin differences.

    Applicability:
        - Applicable to capacity-free linear and point thermal bridges.

    Limitations:
        - Integration into an air-balance residual requires the caller to maintain the balance sign convention.

    Raises:
        ValueError: If thermal_bridge_heat_transfer_w_k is negative.

    Examples:
        >>> thermal_bridge_heat_flow_w(10.0, 21.0, 1.0)
        200.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_thermal_bridge_coefficient_and_heat_flow
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if thermal_bridge_heat_transfer_w_k < 0.0:
        raise ValueError("thermal_bridge_heat_transfer_w_k must be non-negative.")
    return thermal_bridge_heat_transfer_w_k * (internal_reference_temperature_c - external_air_temperature_c)
