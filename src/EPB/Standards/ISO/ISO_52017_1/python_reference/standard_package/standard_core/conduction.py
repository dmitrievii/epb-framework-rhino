"""Conduction equation kernels from ISO 52017-1."""

from __future__ import annotations


def conduction_flux_density_w_m2(thermal_conductivity_w_mk: float, temperature_gradient_k_m: float) -> float:
    """
    Summary:
        Calculate conductive heat-flow density from thermal conductivity and temperature gradient.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.1
        Annex: None
        Equation/Table: Formula (11)
        Audit ID: EQ-52017-011
        Normative status: normative

    Mathematical form:
        q_cd_n = -lambda * dtheta_dn

    Parameters:
        thermal_conductivity_w_mk:
            Type: float
            Unit: W/(m K)
            Meaning: Thermal conductivity of the medium.
            Valid range: >= 0.
            Source: material property input
        temperature_gradient_k_m:
            Type: float
            Unit: K/m
            Meaning: Temperature derivative in the selected heat-flow direction.
            Valid range: finite real number.
            Source: numerical conduction model or analytical derivative

    Returns:
        Type: float
        Unit: W/m2
        Meaning: Conductive heat-flow density in the selected direction.

    Assumptions:
        - Thermal conductivity is constant over the represented differential element.

    Sign convention:
        - Positive flux follows the positive selected coordinate direction when the temperature gradient is negative.

    Unit convention:
        - Celsius differences and Kelvin differences are equivalent for gradients.

    Applicability:
        - Applicable to Formula (11) as a local conduction-flux kernel.

    Limitations:
        - Does not discretize or solve the transient conduction PDE of Formula (12).

    Raises:
        ValueError: If thermal_conductivity_w_mk is negative.

    Examples:
        >>> conduction_flux_density_w_m2(0.04, -10.0)
        0.4

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_conduction_flux_sign_and_boundary
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if thermal_conductivity_w_mk < 0.0:
        raise ValueError("thermal_conductivity_w_mk must be non-negative.")
    return -thermal_conductivity_w_mk * temperature_gradient_k_m


def transient_heat_conduction_residual_w_m3(
    thermal_conductivity_w_mk: float,
    second_derivative_x_k_m2: float,
    second_derivative_y_k_m2: float,
    second_derivative_z_k_m2: float,
    heat_source_w_m3: float,
    density_kg_m3: float,
    specific_heat_capacity_j_kgk: float,
    temperature_time_derivative_k_s: float,
) -> float:
    """
    Summary:
        Calculate the residual of the transient heat-conduction balance with constant material properties.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.1
        Annex: None
        Equation/Table: Formula (12)
        Audit ID: EQ-52017-012
        Normative status: normative

    Mathematical form:
        residual = lambda * (d2theta_dx2 + d2theta_dy2 + d2theta_dz2) + g - rho * c * dtheta_dt

    Parameters:
        thermal_conductivity_w_mk:
            Type: float
            Unit: W/(m K)
            Meaning: Thermal conductivity of the medium.
            Valid range: >= 0.
            Source: material property input
        second_derivative_x_k_m2:
            Type: float
            Unit: K/m2
            Meaning: Second spatial derivative of temperature in x direction.
            Valid range: finite real number.
            Source: numerical conduction model
        second_derivative_y_k_m2:
            Type: float
            Unit: K/m2
            Meaning: Second spatial derivative of temperature in y direction.
            Valid range: finite real number; use 0 for one-dimensional assumptions.
            Source: numerical conduction model
        second_derivative_z_k_m2:
            Type: float
            Unit: K/m2
            Meaning: Second spatial derivative of temperature in z direction.
            Valid range: finite real number; use 0 for one-dimensional assumptions.
            Source: numerical conduction model
        heat_source_w_m3:
            Type: float
            Unit: W/m3
            Meaning: Volumetric heat source term.
            Valid range: finite real number.
            Source: input or solar absorption source treatment
        density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Medium density.
            Valid range: > 0.
            Source: material property input
        specific_heat_capacity_j_kgk:
            Type: float
            Unit: J/(kg K)
            Meaning: Specific heat capacity of the medium.
            Valid range: > 0.
            Source: material property input
        temperature_time_derivative_k_s:
            Type: float
            Unit: K/s
            Meaning: Time derivative of temperature.
            Valid range: finite real number.
            Source: numerical conduction model

    Returns:
        Type: float
        Unit: W/m3
        Meaning: Left-minus-right residual of Formula (12); zero means balanced.

    Assumptions:
        - Material properties are constant over the represented volume.
        - The caller supplies the derivative values from an explicit numerical scheme.

    Sign convention:
        - Positive residual means the conduction/source side exceeds the storage side.

    Unit convention:
        - Temperature differences may be expressed in K or degC increments.

    Applicability:
        - Applicable as a residual kernel for numerical conduction schemes.

    Limitations:
        - This function is not a full conduction solver and does not choose a discretization.

    Raises:
        ValueError: If conductivity is negative or density/specific heat are not positive.

    Examples:
        >>> transient_heat_conduction_residual_w_m3(1.0, 2.0, 0.0, 0.0, 5.0, 10.0, 100.0, 0.007)
        0.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_transient_conduction_residual
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if thermal_conductivity_w_mk < 0.0:
        raise ValueError("thermal_conductivity_w_mk must be non-negative.")
    if density_kg_m3 <= 0.0:
        raise ValueError("density_kg_m3 must be greater than zero.")
    if specific_heat_capacity_j_kgk <= 0.0:
        raise ValueError("specific_heat_capacity_j_kgk must be greater than zero.")
    lhs_w_m3 = thermal_conductivity_w_mk * (
        second_derivative_x_k_m2 + second_derivative_y_k_m2 + second_derivative_z_k_m2
    ) + heat_source_w_m3
    rhs_w_m3 = density_kg_m3 * specific_heat_capacity_j_kgk * temperature_time_derivative_k_s
    return lhs_w_m3 - rhs_w_m3
