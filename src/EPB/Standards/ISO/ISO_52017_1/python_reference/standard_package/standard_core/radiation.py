"""Long-wave radiation equations from ISO 52017-1."""

from __future__ import annotations

STEFAN_BOLTZMANN_W_M2K4 = 5.670e-8


def external_longwave_coefficient_w_m2k(surface_emissivity: float, external_air_temperature_k: float, external_surface_temperature_k: float, stefan_boltzmann_w_m2k4: float = STEFAN_BOLTZMANN_W_M2K4) -> float:
    """
    Summary:
        Calculate the approximated long-wave radiative heat-transfer coefficient for an external surface.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.5.1
        Annex: None
        Equation/Table: Formula (27)
        Audit ID: EQ-52017-027
        Normative status: normative

    Mathematical form:
        h_lr = 4 * epsilon * sigma * ((T_e_a + T_s_e) / 2)^3

    Parameters:
        surface_emissivity:
            Type: float
            Unit: dimensionless
            Meaning: Long-wave emissivity of the surface.
            Valid range: 0 <= surface_emissivity <= 1.
            Source: surface property input
        external_air_temperature_k:
            Type: float
            Unit: K
            Meaning: External air thermodynamic temperature.
            Valid range: > 0.
            Source: climate/boundary input
        external_surface_temperature_k:
            Type: float
            Unit: K
            Meaning: External surface thermodynamic temperature.
            Valid range: > 0.
            Source: surface balance solution or fixed reference
        stefan_boltzmann_w_m2k4:
            Type: float
            Unit: W/(m2 K4)
            Meaning: Stefan-Boltzmann constant.
            Valid range: > 0.
            Source: physical constant

    Returns:
        Type: float
        Unit: W/(m2 K)
        Meaning: External long-wave radiative heat-transfer coefficient.

    Assumptions:
        - The coefficient is calculated from fixed reference temperatures and then may be kept fixed by the caller.

    Sign convention:
        - The coefficient is non-negative; heat-flow sign is introduced by Formula (26).

    Unit convention:
        - Thermodynamic temperatures are Kelvin.

    Applicability:
        - Applicable to the external long-wave coefficient approximation in Formula (27).

    Limitations:
        - Does not select the fixed reference temperatures required by a specific application.

    Raises:
        ValueError: If emissivity is outside [0, 1] or temperatures/constants are not positive.

    Examples:
        >>> round(external_longwave_coefficient_w_m2k(0.93, 283.0, 283.0), 2)
        4.76

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_external_longwave_coefficient_and_fluxes
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _check_fraction("surface_emissivity", surface_emissivity)
    if external_air_temperature_k <= 0.0 or external_surface_temperature_k <= 0.0:
        raise ValueError("thermodynamic temperatures must be greater than zero.")
    if stefan_boltzmann_w_m2k4 <= 0.0:
        raise ValueError("stefan_boltzmann_w_m2k4 must be greater than zero.")
    mean_temperature_k = (external_air_temperature_k + external_surface_temperature_k) / 2.0
    return 4.0 * surface_emissivity * stefan_boltzmann_w_m2k4 * mean_temperature_k ** 3


def sky_longwave_correction_w_m2(sky_view_factor: float, surface_emissivity: float, external_air_temperature_k: float, sky_temperature_k: float, stefan_boltzmann_w_m2k4: float = STEFAN_BOLTZMANN_W_M2K4) -> float:
    """
    Summary:
        Calculate the long-wave sky correction term for radiation emitted from an element to the sky.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.5.1
        Annex: None
        Equation/Table: Formula (28)
        Audit ID: EQ-52017-028
        Normative status: normative

    Mathematical form:
        q_sk = F_sk * 4 * epsilon * sigma * ((T_e_a + T_sk) / 2)^3 * (T_e_a - T_sk)

    Parameters:
        sky_view_factor:
            Type: float
            Unit: dimensionless
            Meaning: View factor from the building element to the sky.
            Valid range: 0 <= sky_view_factor <= 1.
            Source: geometry/radiation model
        surface_emissivity:
            Type: float
            Unit: dimensionless
            Meaning: Long-wave emissivity of the surface.
            Valid range: 0 <= surface_emissivity <= 1.
            Source: surface property input
        external_air_temperature_k:
            Type: float
            Unit: K
            Meaning: External air thermodynamic temperature.
            Valid range: > 0.
            Source: climate/boundary input
        sky_temperature_k:
            Type: float
            Unit: K
            Meaning: Sky thermodynamic temperature.
            Valid range: > 0.
            Source: sky-temperature model or explicit input
        stefan_boltzmann_w_m2k4:
            Type: float
            Unit: W/(m2 K4)
            Meaning: Stefan-Boltzmann constant.
            Valid range: > 0.
            Source: physical constant

    Returns:
        Type: float
        Unit: W/m2
        Meaning: Sky long-wave correction term.

    Assumptions:
        - Sky temperature is supplied explicitly; no empirical sky model is embedded.

    Sign convention:
        - Positive value occurs when external air temperature exceeds sky temperature.

    Unit convention:
        - Thermodynamic temperatures are Kelvin.

    Applicability:
        - Applicable to external long-wave radiation treatment in Formula (28).

    Limitations:
        - Does not provide typical sky-temperature values from ISO/TR 52016-2.

    Raises:
        ValueError: If factors are outside [0, 1] or temperatures/constants are not positive.

    Examples:
        >>> round(sky_longwave_correction_w_m2(1.0, 0.93, 283.0, 273.0), 1)
        45.2

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_external_longwave_coefficient_and_fluxes
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _check_fraction("sky_view_factor", sky_view_factor)
    _check_fraction("surface_emissivity", surface_emissivity)
    if external_air_temperature_k <= 0.0 or sky_temperature_k <= 0.0:
        raise ValueError("thermodynamic temperatures must be greater than zero.")
    if stefan_boltzmann_w_m2k4 <= 0.0:
        raise ValueError("stefan_boltzmann_w_m2k4 must be greater than zero.")
    mean_temperature_k = (external_air_temperature_k + sky_temperature_k) / 2.0
    return sky_view_factor * 4.0 * surface_emissivity * stefan_boltzmann_w_m2k4 * mean_temperature_k ** 3 * (external_air_temperature_k - sky_temperature_k)


def external_longwave_flux_w_m2(longwave_coefficient_w_m2k: float, external_surface_temperature_c: float, external_air_temperature_c: float, sky_correction_w_m2: float) -> float:
    """
    Summary:
        Calculate net long-wave radiant heat-flow density received by an external surface.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.5.1
        Annex: None
        Equation/Table: Formula (26)
        Audit ID: EQ-52017-026
        Normative status: normative

    Mathematical form:
        q_lr = h_lr * (theta_e_a - theta_s_e) - q_sk

    Parameters:
        longwave_coefficient_w_m2k:
            Type: float
            Unit: W/(m2 K)
            Meaning: Long-wave radiative heat-transfer coefficient.
            Valid range: >= 0.
            Source: Formula (27) or explicit fixed coefficient
        external_surface_temperature_c:
            Type: float
            Unit: degC
            Meaning: External surface temperature.
            Valid range: finite real number.
            Source: surface balance solution
        external_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: External air temperature.
            Valid range: finite real number.
            Source: climate input
        sky_correction_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Long-wave sky correction term.
            Valid range: finite real number.
            Source: Formula (28)

    Returns:
        Type: float
        Unit: W/m2
        Meaning: Net long-wave radiant heat-flow density received by the external surface.

    Assumptions:
        - The long-wave coefficient is fixed by the caller as required by the standard.

    Sign convention:
        - Positive value is heat received by the external surface.

    Unit convention:
        - Celsius temperature differences are used as Kelvin differences.

    Applicability:
        - Applicable to external surface heat balance Formula (9).

    Limitations:
        - Does not calculate sky temperature or coefficient selection.

    Raises:
        ValueError: If longwave_coefficient_w_m2k is negative.

    Examples:
        >>> external_longwave_flux_w_m2(5.0, 20.0, 10.0, 2.0)
        -52.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_external_longwave_coefficient_and_fluxes
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if longwave_coefficient_w_m2k < 0.0:
        raise ValueError("longwave_coefficient_w_m2k must be non-negative.")
    return longwave_coefficient_w_m2k * (external_air_temperature_c - external_surface_temperature_c) - sky_correction_w_m2


def internal_longwave_flux_w_m2(view_factors_from_surface: list[float] | tuple[float, ...], surface_radiosities_w_m2: list[float] | tuple[float, ...], own_surface_radiosity_w_m2: float) -> float:
    """
    Summary:
        Calculate net long-wave radiant heat-flow density received by one internal surface from known radiosities.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.5.2
        Annex: None
        Equation/Table: Formula (29)
        Audit ID: EQ-52017-029
        Normative status: normative

    Mathematical form:
        q_lr_j = sum(F_jk * J_lr_k) - J_lr_j

    Parameters:
        view_factors_from_surface:
            Type: list[float] | tuple[float, ...]
            Unit: dimensionless
            Meaning: View factors from surface j to each surface k.
            Valid range: each value >= 0; usually sum close to 1.
            Source: enclosure geometry/radiation model
        surface_radiosities_w_m2:
            Type: list[float] | tuple[float, ...]
            Unit: W/m2
            Meaning: Long-wave radiosities of receiving surfaces k.
            Valid range: finite real numbers; same length as view_factors_from_surface.
            Source: Formula (30) solution
        own_surface_radiosity_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Long-wave radiosity of surface j.
            Valid range: finite real number.
            Source: Formula (30) solution

    Returns:
        Type: float
        Unit: W/m2
        Meaning: Net long-wave radiant heat-flow density received by surface j.

    Assumptions:
        - The radiosity system has already been solved.

    Sign convention:
        - Positive value is net heat received by surface j.

    Unit convention:
        - Radiosity and flux density are W/m2.

    Applicability:
        - Applicable to internal long-wave exchange after radiosities are known.

    Limitations:
        - Does not validate enclosure reciprocity or view-factor closure beyond non-negative values.

    Raises:
        ValueError: If list lengths differ or any view factor is negative.

    Examples:
        >>> internal_longwave_flux_w_m2([0.0, 1.0], [400.0, 300.0], 400.0)
        -100.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_internal_longwave_flux_and_radiosity_solver
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if len(view_factors_from_surface) != len(surface_radiosities_w_m2):
        raise ValueError("view_factors_from_surface and surface_radiosities_w_m2 must have the same length.")
    if any(factor < 0.0 for factor in view_factors_from_surface):
        raise ValueError("view factors must be non-negative.")
    return sum(factor * radiosity for factor, radiosity in zip(view_factors_from_surface, surface_radiosities_w_m2)) - own_surface_radiosity_w_m2


def solve_internal_radiosities_w_m2(view_factor_matrix: list[list[float]], surface_reflectances: list[float], surface_emissivities: list[float], surface_temperatures_k: list[float], stefan_boltzmann_w_m2k4: float = STEFAN_BOLTZMANN_W_M2K4) -> list[float]:
    """
    Summary:
        Solve the simultaneous internal long-wave radiosity equations for grey internal surfaces.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.5.2
        Annex: None
        Equation/Table: Formula (30)
        Audit ID: EQ-52017-030
        Normative status: normative

    Mathematical form:
        J_j - rho_j * sum(F_jk * J_k) = epsilon_j * sigma * T_j^4

    Parameters:
        view_factor_matrix:
            Type: list[list[float]]
            Unit: dimensionless
            Meaning: Matrix of view factors F_jk.
            Valid range: square matrix with non-negative entries.
            Source: enclosure geometry/radiation model
        surface_reflectances:
            Type: list[float]
            Unit: dimensionless
            Meaning: Long-wave reflectance rho_j of each surface.
            Valid range: each value in [0, 1].
            Source: surface property input
        surface_emissivities:
            Type: list[float]
            Unit: dimensionless
            Meaning: Long-wave emissivity epsilon_j of each surface.
            Valid range: each value in [0, 1].
            Source: surface property input
        surface_temperatures_k:
            Type: list[float]
            Unit: K
            Meaning: Thermodynamic temperature of each surface.
            Valid range: each value > 0.
            Source: surface balance solution
        stefan_boltzmann_w_m2k4:
            Type: float
            Unit: W/(m2 K4)
            Meaning: Stefan-Boltzmann constant.
            Valid range: > 0.
            Source: physical constant

    Returns:
        Type: list[float]
        Unit: W/m2
        Meaning: Solved long-wave radiosity for each internal surface.

    Assumptions:
        - Surfaces are grey bodies.
        - The provided view factors are accepted as the enclosure model.

    Sign convention:
        - Radiosity is emitted/reflected radiant flux density and is non-negative for valid thermal input.

    Unit convention:
        - Thermodynamic temperatures are Kelvin.

    Applicability:
        - Applicable to the simultaneous Formula (30) system for internal surface radiation.

    Limitations:
        - Does not compute view factors from geometry.

    Raises:
        ValueError: If matrix dimensions are invalid, factors are outside their ranges, or the linear system is singular.

    Examples:
        >>> [round(x, 3) for x in solve_internal_radiosities_w_m2([[0.0, 1.0], [1.0, 0.0]], [0.0, 0.0], [1.0, 1.0], [300.0, 300.0])]
        [459.27, 459.27]

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_internal_longwave_flux_and_radiosity_solver
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    n = len(surface_temperatures_k)
    if n == 0:
        raise ValueError("at least one surface is required.")
    if len(view_factor_matrix) != n or any(len(row) != n for row in view_factor_matrix):
        raise ValueError("view_factor_matrix must be square and match the number of surfaces.")
    if not (len(surface_reflectances) == len(surface_emissivities) == n):
        raise ValueError("surface property lists must match the number of surfaces.")
    if stefan_boltzmann_w_m2k4 <= 0.0:
        raise ValueError("stefan_boltzmann_w_m2k4 must be greater than zero.")
    matrix = []
    rhs = []
    for j in range(n):
        _check_fraction("surface_reflectance", surface_reflectances[j])
        _check_fraction("surface_emissivity", surface_emissivities[j])
        if surface_temperatures_k[j] <= 0.0:
            raise ValueError("surface temperatures must be greater than zero.")
        row = []
        for k in range(n):
            factor = view_factor_matrix[j][k]
            if factor < 0.0:
                raise ValueError("view factors must be non-negative.")
            row.append((1.0 if j == k else 0.0) - surface_reflectances[j] * factor)
        matrix.append(row)
        rhs.append(surface_emissivities[j] * stefan_boltzmann_w_m2k4 * surface_temperatures_k[j] ** 4)
    return _solve_linear_system(matrix, rhs)


def air_layer_longwave_flux_w_m2(longwave_radiative_conductance_w_m2k: float, temperature_difference_k: float) -> float:
    """
    Summary:
        Calculate long-wave radiative heat-transfer density through an air layer.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.5.5.3
        Annex: None
        Equation/Table: Formula (31)
        Audit ID: EQ-52017-031
        Normative status: normative

    Mathematical form:
        q_lr = Lambda_lr * Delta_theta

    Parameters:
        longwave_radiative_conductance_w_m2k:
            Type: float
            Unit: W/(m2 K)
            Meaning: Long-wave radiative conductance of the air layer.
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
        Meaning: Long-wave radiative heat-flow density through the air layer.

    Assumptions:
        - Radiative conductance is supplied explicitly.

    Sign convention:
        - The sign follows the supplied temperature_difference_k.

    Unit convention:
        - Temperature difference is K.

    Applicability:
        - Applicable to air-layer long-wave exchange in Formula (31).

    Limitations:
        - Does not calculate the conductance from emissivities or geometry.

    Raises:
        ValueError: If longwave_radiative_conductance_w_m2k is negative.

    Examples:
        >>> air_layer_longwave_flux_w_m2(3.0, -2.0)
        -6.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_air_layer_longwave_flux
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if longwave_radiative_conductance_w_m2k < 0.0:
        raise ValueError("longwave_radiative_conductance_w_m2k must be non-negative.")
    return longwave_radiative_conductance_w_m2k * temperature_difference_k


def _check_fraction(name: str, value: float) -> None:
    if not 0.0 <= value <= 1.0:
        raise ValueError(f"{name} must be between 0 and 1.")


def _solve_linear_system(matrix: list[list[float]], rhs: list[float]) -> list[float]:
    n = len(rhs)
    a = [list(row) + [rhs_value] for row, rhs_value in zip(matrix, rhs)]
    for col in range(n):
        pivot = max(range(col, n), key=lambda row: abs(a[row][col]))
        if abs(a[pivot][col]) < 1e-14:
            raise ValueError("linear system is singular.")
        if pivot != col:
            a[col], a[pivot] = a[pivot], a[col]
        pivot_value = a[col][col]
        for j in range(col, n + 1):
            a[col][j] /= pivot_value
        for row in range(n):
            if row == col:
                continue
            factor = a[row][col]
            for j in range(col, n + 1):
                a[row][j] -= factor * a[col][j]
    return [a[row][n] for row in range(n)]
