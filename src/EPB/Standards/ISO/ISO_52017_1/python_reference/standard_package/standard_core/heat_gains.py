"""Heat-gain distribution equations from ISO 52017-1."""

from __future__ import annotations


def radiative_internal_gain_density_w_m2(radiative_internal_gain_w: float, total_internal_surface_area_m2: float) -> float:
    """
    Summary:
        Distribute the radiative component of internal gains uniformly over internal surfaces.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.3
        Annex: None
        Equation/Table: Formula (5)
        Audit ID: EQ-52017-005
        Normative status: normative

    Mathematical form:
        q_int_r = Phi_int_r / sum(A_j)

    Parameters:
        radiative_internal_gain_w:
            Type: float
            Unit: W
            Meaning: Radiative fraction of heat flow rate due to internal sources.
            Valid range: finite real number; negative values are accepted only if supplied intentionally.
            Source: internal gains model or user input
        total_internal_surface_area_m2:
            Type: float
            Unit: m2
            Meaning: Sum of internal areas delimiting the internal air.
            Valid range: > 0.
            Source: building geometry input

    Returns:
        Type: float
        Unit: W/m2
        Meaning: Uniform radiative internal-gain heat-flow density.

    Assumptions:
        - The radiative component is uniformly distributed on all internal surfaces.

    Sign convention:
        - Positive heat flow represents a positive source term to internal surfaces.

    Unit convention:
        - Heat flow rate is W and area is m2.

    Applicability:
        - Applicable to internal gain distribution in the generic single-zone balance.

    Limitations:
        - Non-uniform radiant distributions are not represented by this formula kernel.

    Raises:
        ValueError: If total_internal_surface_area_m2 is not positive.

    Examples:
        >>> radiative_internal_gain_density_w_m2(100.0, 50.0)
        2.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_radiative_density_functions
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if total_internal_surface_area_m2 <= 0.0:
        raise ValueError("total_internal_surface_area_m2 must be greater than zero.")
    return radiative_internal_gain_w / total_internal_surface_area_m2


def radiative_load_density_w_m2(radiative_heating_cooling_load_w: float, total_internal_surface_area_m2: float) -> float:
    """
    Summary:
        Distribute the radiative component of sensible heating or cooling load uniformly over internal surfaces.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.4.3.3
        Annex: None
        Equation/Table: Formula (6)
        Audit ID: EQ-52017-006
        Normative status: normative

    Mathematical form:
        q_HC_ld_r = Phi_HC_ld_r / sum(A_j)

    Parameters:
        radiative_heating_cooling_load_w:
            Type: float
            Unit: W
            Meaning: Radiative component of sensible space heating or cooling load.
            Valid range: finite real number.
            Source: system/control input or load solution
        total_internal_surface_area_m2:
            Type: float
            Unit: m2
            Meaning: Sum of internal areas delimiting the internal air.
            Valid range: > 0.
            Source: building geometry input

    Returns:
        Type: float
        Unit: W/m2
        Meaning: Uniform radiative load heat-flow density.

    Assumptions:
        - The radiative load component is uniformly distributed on all internal surfaces.

    Sign convention:
        - Positive load is treated as a positive source term; negative values may represent cooling extraction if supplied by the caller.

    Unit convention:
        - Heat flow rate is W and area is m2.

    Applicability:
        - Applicable to the generic surface balance when the radiative load component is known.

    Limitations:
        - Does not determine the heating/cooling load split; that remains application-dependent.

    Raises:
        ValueError: If total_internal_surface_area_m2 is not positive.

    Examples:
        >>> radiative_load_density_w_m2(-50.0, 25.0)
        -2.0

    Tests:
        Unit tests:
            - tests/test_core_equations.py::test_radiative_density_functions
        Validation cases:
            - No ISO 52017-1 internal worked validation case; external BESTEST reference remains VAL-52017-001.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if total_internal_surface_area_m2 <= 0.0:
        raise ValueError("total_internal_surface_area_m2 must be greater than zero.")
    return radiative_heating_cooling_load_w / total_internal_surface_area_m2
