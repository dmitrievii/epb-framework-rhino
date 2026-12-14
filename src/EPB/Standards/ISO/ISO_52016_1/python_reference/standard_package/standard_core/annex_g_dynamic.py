"""Annex G dynamic transparent building-element helpers for ISO 52016-1.

This module implements a first traceable subset of Annex G: weighted monthly
properties for dynamic transparent elements and monthly effective properties for
windows with movable shutters or movable solar shading devices. It does not
implement product-level ISO 10077-1, ISO 15099, ISO 10292, ISO 9050, or
ISO 52022-3 property derivation.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Sequence


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "annex_g_dynamic_transparent_building_elements_start.json"


def _require_fraction(value: float, name: str) -> None:
    if not 0 <= value <= 1:
        raise ValueError(f"{name} must be between 0 and 1")


def _require_non_negative(value: float, name: str) -> None:
    if value < 0:
        raise ValueError(f"{name} must be non-negative")


def _require_same_length(values: Sequence[float], weights: Sequence[float], value_name: str, weight_name: str) -> None:
    if len(values) != len(weights):
        raise ValueError(f"{value_name} and {weight_name} must have the same length")
    if not values:
        raise ValueError(f"{value_name} must not be empty")


def _weighted_average(values: Sequence[float], weights: Sequence[float], value_name: str, weight_name: str) -> float:
    _require_same_length(values, weights, value_name, weight_name)
    for value in values:
        _require_non_negative(float(value), value_name)
    for weight in weights:
        _require_non_negative(float(weight), weight_name)
    denominator = sum(float(weight) for weight in weights)
    if denominator <= 0:
        raise ValueError(f"sum of {weight_name} must be positive")
    return sum(float(value) * float(weight) for value, weight in zip(values, weights)) / denominator


def validate_dynamic_state_property(value: float, property_name: str, allow_above_one: bool = False) -> float:
    """
    Summary:
        Validate one dynamic transparent-element property value and return it as a float.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: G.2.1
        Annex: G
        Equation/Table: dynamic property state list
        Audit ID: ISO52016_PROC_G2_1_DYNAMIC_PROPERTIES
        Normative status: normative

    Mathematical form:
        Check that a state property is non-negative; for optical fractions, check 0 <= value <= 1.

    Parameters:
        value:
            Type: float
            Unit: W/(m2*K) for U-value or dimensionless for optical properties
            Meaning: Dynamic transparent-element property at one state.
            Valid range: >= 0, and <= 1 unless allow_above_one is true
            Source: product data/input/schema/external standard
        property_name:
            Type: str
            Unit: text
            Meaning: Name used in error messages.
            Valid range: non-empty string
            Source: caller
        allow_above_one:
            Type: bool
            Unit: dimensionless
            Meaning: Whether values above 1 are allowed, as for U-values.
            Valid range: true or false
            Source: caller

    Returns:
        Type: float
        Unit: same as input value
        Meaning: Validated state property value.

    Assumptions:
        - The caller has selected the correct product-property route.
        - The function does not derive product properties.

    Sign convention:
        - Properties are non-negative.

    Unit convention:
        - U-values use W/(m2*K); optical properties are dimensionless fractions.

    Applicability:
        - Valid for checking tabulated Annex G state-property inputs before weighted monthly averaging.

    Limitations:
        - Does not verify ISO 10077-1, ISO 15099, ISO 10292, ISO 9050, or ISO 52022-3 compliance.

    Raises:
        ValueError: If the value is negative or, for fractions, outside 0..1.

    Examples:
        >>> validate_dynamic_state_property(0.55, 'g')
        0.55

    Tests:
        Unit tests:
            - tests/test_annex_g_dynamic.py::test_validate_dynamic_state_property_fraction
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not property_name:
        raise ValueError("property_name must be non-empty")
    numeric_value = float(value)
    _require_non_negative(numeric_value, property_name)
    if not allow_above_one:
        _require_fraction(numeric_value, property_name)
    return numeric_value


def dynamic_u_value_monthly_weighted_w_m2k(u_values_w_m2k: Sequence[float], temperature_differences_k: Sequence[float]) -> float:
    """
    Summary:
        Calculate the monthly mean dynamic U-value weighted by indoor-outdoor temperature difference.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: G.2.2.2.1
        Annex: G
        Equation/Table: Equation G.1
        Audit ID: ISO52016_EQ_G1
        Normative status: normative

    Mathematical form:
        U_dyn,k,m = sum(U_dyn,k,i * Delta_theta_int-e,t) / sum(Delta_theta_int-e,t).

    Parameters:
        u_values_w_m2k:
            Type: Sequence[float]
            Unit: W/(m2*K)
            Meaning: Dynamic U-value selected for each hourly state.
            Valid range: each value >= 0
            Source: product data/input/schema/external standard
        temperature_differences_k:
            Type: Sequence[float]
            Unit: K
            Meaning: Approximate indoor-outdoor temperature-difference weights for the same intervals.
            Valid range: each value >= 0 and sum > 0
            Source: climate/use input or upstream monthly/hourly preprocessing

    Returns:
        Type: float
        Unit: W/(m2*K)
        Meaning: Monthly mean dynamic U-value.

    Assumptions:
        - The state sequence and temperature-difference sequence refer to the same time intervals.
        - Temperature differences are supplied as non-negative weighting magnitudes.

    Sign convention:
        - U-values and weighting magnitudes are non-negative.

    Unit convention:
        - U-values are W/(m2*K); temperature-difference weights are K.

    Applicability:
        - Valid for Annex G Method A monthly approximation when state-determining boundary conditions are known a priori.

    Limitations:
        - Does not generate states from boundary-condition logic.
        - Does not apply correction factors from national representative hourly studies.

    Raises:
        ValueError: If lengths differ, inputs are empty, weights do not sum to a positive value, or values are negative.

    Examples:
        >>> dynamic_u_value_monthly_weighted_w_m2k([1.2, 0.8], [10.0, 30.0])
        0.9

    Tests:
        Unit tests:
            - tests/test_annex_g_dynamic.py::test_dynamic_u_value_monthly_weighted_equation_g1
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return _weighted_average(u_values_w_m2k, temperature_differences_k, "u_values_w_m2k", "temperature_differences_k")


def dynamic_g_value_monthly_weighted(g_values: Sequence[float], solar_irradiances_w_m2: Sequence[float]) -> float:
    """
    Summary:
        Calculate the monthly mean dynamic total solar energy transmittance weighted by solar irradiance.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: G.2.2.2.1
        Annex: G
        Equation/Table: Equation G.2
        Audit ID: ISO52016_EQ_G2
        Normative status: normative

    Mathematical form:
        g_dyn,k,m = sum(g_dyn,k,i * I_sol,tot,t) / sum(I_sol,tot,t).

    Parameters:
        g_values:
            Type: Sequence[float]
            Unit: dimensionless
            Meaning: Dynamic total solar energy transmittance at each interval state.
            Valid range: each value 0..1
            Source: product data/input/schema/external standard
        solar_irradiances_w_m2:
            Type: Sequence[float]
            Unit: W/m2
            Meaning: Total solar irradiance weights on the transparent element.
            Valid range: each value >= 0 and sum > 0
            Source: EPB M1-13 or explicit input

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Monthly mean dynamic g-value.

    Assumptions:
        - Equal time intervals are used or the supplied irradiance weights already include time weighting.
        - State values and irradiance weights refer to the same intervals.

    Sign convention:
        - Irradiance and transmittance values are non-negative.

    Unit convention:
        - Irradiance is W/m2; result is dimensionless.

    Applicability:
        - Valid for Annex G Method A monthly approximation when dynamic states are known a priori.

    Limitations:
        - Does not calculate irradiance on the tilted plane.
        - Does not derive dynamic product g-values.

    Raises:
        ValueError: If inputs are invalid or any g-value lies outside 0..1.

    Examples:
        >>> dynamic_g_value_monthly_weighted([0.6, 0.2], [100.0, 300.0])
        0.3

    Tests:
        Unit tests:
            - tests/test_annex_g_dynamic.py::test_dynamic_g_value_monthly_weighted_equation_g2
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    for value in g_values:
        _require_fraction(float(value), "g_values")
    return _weighted_average(g_values, solar_irradiances_w_m2, "g_values", "solar_irradiances_w_m2")


def dynamic_solar_transmittance_monthly_weighted(solar_transmittances: Sequence[float], solar_irradiances_w_m2: Sequence[float]) -> float:
    """
    Summary:
        Calculate the monthly mean dynamic solar transmittance weighted by solar irradiance.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: G.2.2.2.1
        Annex: G
        Equation/Table: Equation G.3
        Audit ID: ISO52016_EQ_G3
        Normative status: normative

    Mathematical form:
        tau_sol,dyn,k,m = sum(tau_sol,dyn,k,i * I_sol,tot,t) / sum(I_sol,tot,t).

    Parameters:
        solar_transmittances:
            Type: Sequence[float]
            Unit: dimensionless
            Meaning: Dynamic solar transmittance at each interval state.
            Valid range: each value 0..1
            Source: product data/input/schema/external standard
        solar_irradiances_w_m2:
            Type: Sequence[float]
            Unit: W/m2
            Meaning: Total solar irradiance weights on the transparent element.
            Valid range: each value >= 0 and sum > 0
            Source: EPB M1-13 or explicit input

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Monthly mean dynamic solar transmittance.

    Assumptions:
        - Equal time intervals are used or the supplied irradiance weights already include time weighting.
        - State values and irradiance weights refer to the same intervals.

    Sign convention:
        - Irradiance and transmittance values are non-negative.

    Unit convention:
        - Irradiance is W/m2; result is dimensionless.

    Applicability:
        - Valid for Annex G Method A monthly approximation when dynamic states are known a priori.

    Limitations:
        - Does not calculate irradiance on the tilted plane.
        - Does not derive dynamic product solar transmittance.

    Raises:
        ValueError: If inputs are invalid or any transmittance lies outside 0..1.

    Examples:
        >>> dynamic_solar_transmittance_monthly_weighted([0.5, 0.1], [100.0, 300.0])
        0.2

    Tests:
        Unit tests:
            - tests/test_annex_g_dynamic.py::test_dynamic_solar_transmittance_monthly_weighted_equation_g3
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    for value in solar_transmittances:
        _require_fraction(float(value), "solar_transmittances")
    return _weighted_average(solar_transmittances, solar_irradiances_w_m2, "solar_transmittances", "solar_irradiances_w_m2")


def dynamic_visual_transmittance_monthly_weighted(visual_transmittances: Sequence[float], daylight_illuminances_lx: Sequence[float]) -> float:
    """
    Summary:
        Calculate the monthly mean dynamic visual transmittance weighted by daylight illuminance.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: G.2.2.2.1
        Annex: G
        Equation/Table: Equation G.4
        Audit ID: ISO52016_EQ_G4
        Normative status: normative

    Mathematical form:
        tau_vis,dyn,k,m = sum(tau_vis,dyn,k,i * E_v,t) / sum(E_v,t).

    Parameters:
        visual_transmittances:
            Type: Sequence[float]
            Unit: dimensionless
            Meaning: Dynamic visual transmittance at each interval state.
            Valid range: each value 0..1
            Source: product data/input/schema/external standard
        daylight_illuminances_lx:
            Type: Sequence[float]
            Unit: lx
            Meaning: Global daylight illuminance weights on the transparent element.
            Valid range: each value >= 0 and sum > 0
            Source: lighting/weather input or explicit input

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Monthly mean dynamic visual transmittance.

    Assumptions:
        - State values and illuminance weights refer to the same intervals.
        - The daylight illuminance has already been determined for the element orientation and shading context.

    Sign convention:
        - Illuminance and transmittance values are non-negative.

    Unit convention:
        - Illuminance is lx; result is dimensionless.

    Applicability:
        - Valid for Annex G Method A monthly approximation when dynamic states are known a priori.

    Limitations:
        - Does not calculate daylight illuminance or lighting-system impacts.

    Raises:
        ValueError: If inputs are invalid or any visual transmittance lies outside 0..1.

    Examples:
        >>> dynamic_visual_transmittance_monthly_weighted([0.7, 0.2], [200.0, 300.0])
        0.4

    Tests:
        Unit tests:
            - tests/test_annex_g_dynamic.py::test_dynamic_visual_transmittance_monthly_weighted_equation_g4
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    for value in visual_transmittances:
        _require_fraction(float(value), "visual_transmittances")
    return _weighted_average(visual_transmittances, daylight_illuminances_lx, "visual_transmittances", "daylight_illuminances_lx")


def monthly_effective_u_value_window_with_shutter_w_m2k(fraction_time_shutter_in_use: float, window_u_value_w_m2k: float, window_shutter_u_value_w_m2k: float) -> float:
    """
    Summary:
        Calculate the monthly mean effective U-value of a window with a movable shutter.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: G.2.2.2.2
        Annex: G
        Equation/Table: Equation G.5
        Audit ID: ISO52016_EQ_G5
        Normative status: normative

    Mathematical form:
        U_w,m = (1 - f_sht,with) * U_w + f_sht,with * U_w,sht.

    Parameters:
        fraction_time_shutter_in_use:
            Type: float
            Unit: dimensionless
            Meaning: Weighted monthly fraction of time with the shutter in use.
            Valid range: 0 to 1
            Source: Table A.44/Table B.44 or explicit input
        window_u_value_w_m2k:
            Type: float
            Unit: W/(m2*K)
            Meaning: Window U-value when the shutter is not used.
            Valid range: >= 0
            Source: ISO 13789/product input/external route
        window_shutter_u_value_w_m2k:
            Type: float
            Unit: W/(m2*K)
            Meaning: U-value of the window-shutter combination when the shutter is used.
            Valid range: >= 0
            Source: ISO 13789/product input/external route

    Returns:
        Type: float
        Unit: W/(m2*K)
        Meaning: Monthly mean effective window U-value.

    Assumptions:
        - The shutter-use fraction is explicitly supplied.
        - U-values for both states have already been obtained externally.

    Sign convention:
        - U-values and fractions are non-negative.

    Unit convention:
        - U-values are W/(m2*K); the fraction is dimensionless.

    Applicability:
        - Valid for monthly calculation of windows combined with movable shutters.

    Limitations:
        - Does not calculate fsht,with from climate or operation schedules.
        - Does not derive U-values according to ISO 13789.

    Raises:
        ValueError: If the fraction is outside 0..1 or U-values are negative.

    Examples:
        >>> monthly_effective_u_value_window_with_shutter_w_m2k(0.25, 1.2, 0.8)
        1.1

    Tests:
        Unit tests:
            - tests/test_annex_g_dynamic.py::test_monthly_effective_u_value_window_with_shutter_equation_g5
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_fraction(fraction_time_shutter_in_use, "fraction_time_shutter_in_use")
    _require_non_negative(window_u_value_w_m2k, "window_u_value_w_m2k")
    _require_non_negative(window_shutter_u_value_w_m2k, "window_shutter_u_value_w_m2k")
    return (1.0 - fraction_time_shutter_in_use) * window_u_value_w_m2k + fraction_time_shutter_in_use * window_shutter_u_value_w_m2k


def monthly_effective_g_value_with_movable_shading(fraction_time_shading_in_use: float, glazing_g_value_without_shading: float, glazing_g_value_with_shading: float) -> float:
    """
    Summary:
        Calculate the monthly mean effective g-value of glazing with a movable solar shading device.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: G.2.2.2.2
        Annex: G
        Equation/Table: Equation G.6
        Audit ID: ISO52016_EQ_G6
        Normative status: normative

    Mathematical form:
        g_gl,wi,m = (1 - f_sh,with) * g_gl,wi + f_sh,with * g_gl,sh,wi.

    Parameters:
        fraction_time_shading_in_use:
            Type: float
            Unit: dimensionless
            Meaning: Weighted monthly fraction of time with movable solar shading in use.
            Valid range: 0 to 1
            Source: Table A.44/Table B.44 or explicit input
        glazing_g_value_without_shading:
            Type: float
            Unit: dimensionless
            Meaning: Glazing g-value when movable solar shading is not used.
            Valid range: 0 to 1
            Source: ISO 9050/product input/external route
        glazing_g_value_with_shading:
            Type: float
            Unit: dimensionless
            Meaning: Glazing-plus-shading g-value when movable solar shading is used.
            Valid range: 0 to 1
            Source: ISO 52022-3/product input/external route

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Monthly mean effective g-value of the glazed part of the window.

    Assumptions:
        - The shading-use fraction is explicitly supplied.
        - Optical properties for both states have already been obtained externally.

    Sign convention:
        - Fractions and g-values are non-negative.

    Unit convention:
        - All inputs and outputs are dimensionless fractions.

    Applicability:
        - Valid for monthly calculation of glazing combined with movable solar shading devices.

    Limitations:
        - Does not calculate fsh,with from climate, orientation, or control rules.
        - Does not derive product g-values according to ISO 9050 or ISO 52022-3.

    Raises:
        ValueError: If any fraction or g-value is outside 0..1.

    Examples:
        >>> monthly_effective_g_value_with_movable_shading(0.5, 0.6, 0.2)
        0.4

    Tests:
        Unit tests:
            - tests/test_annex_g_dynamic.py::test_monthly_effective_g_value_with_movable_shading_equation_g6
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_fraction(fraction_time_shading_in_use, "fraction_time_shading_in_use")
    _require_fraction(glazing_g_value_without_shading, "glazing_g_value_without_shading")
    _require_fraction(glazing_g_value_with_shading, "glazing_g_value_with_shading")
    return (1.0 - fraction_time_shading_in_use) * glazing_g_value_without_shading + fraction_time_shading_in_use * glazing_g_value_with_shading


def get_annex_g_choice_and_default_tables() -> dict[str, Any]:
    """
    Summary:
        Return normalized metadata for Annex G dynamic transparent-element choices and defaults.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: G.2.2.2 and Annex A/B
        Annex: G
        Equation/Table: Tables A.23, A.24, A.44, B.23, B.24, B.44
        Audit ID: ISO52016_TABLES_ANNEX_G_DYNAMIC_CHOICES
        Normative status: normative template / informative default metadata

    Mathematical form:
        Load JSON metadata; no thermal equation is evaluated.

    Parameters:
        None:
            Type: None
            Unit: none
            Meaning: No input parameters are required.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata
        Meaning: Annex G choice/default metadata with status and audit IDs.

    Assumptions:
        - Metadata are stored in the package data directory.
        - Default values are not applied by this lookup.

    Sign convention:
        - Not applicable.

    Unit convention:
        - Metadata entries specify their own units where relevant.

    Applicability:
        - Valid for audit reporting and explicit user selection of Annex G options.

    Limitations:
        - Does not reproduce the full copyrighted default tables.
        - Does not calculate dynamic operation fractions.

    Raises:
        FileNotFoundError: If the package data file is missing.

    Examples:
        >>> 'tables' in get_annex_g_choice_and_default_tables()
        True

    Tests:
        Unit tests:
            - tests/test_annex_g_dynamic.py::test_get_annex_g_choice_and_default_tables
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))



def build_dynamic_transparent_method_b_approximation_route(
    boundary_conditions_known_a_priori: bool,
    selected_state_id: str | None = None,
    selected_property_values: dict[str, float] | None = None,
    correction_factors: dict[str, float] | None = None,
) -> dict[str, Any]:
    """
    Summary:
        Build the Annex G Method B approximation route when dynamic-element boundary conditions are not known a priori.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: G.2.2.2.1
        Annex: G
        Equation/Table: Method B procedure
        Audit ID: ISO52016_PROC_G_METHOD_B
        Normative status: normative

    Mathematical form:
        If state-determining boundary conditions are not known a priori, monthly Method A is marked not suited; Method B records a selected state plus optional correction factors derived externally.

    Parameters:
        boundary_conditions_known_a_priori:
            Type: bool
            Unit: dimensionless
            Meaning: Whether the boundary conditions determining transparent-element states are known before calculation.
            Valid range: true or false
            Source: explicit modelling declaration
        selected_state_id:
            Type: str | None
            Unit: text
            Meaning: Identifier of the chosen approximation state for Method B.
            Valid range: non-empty string when Method B is used
            Source: explicit input/national rule/product-control route
        selected_property_values:
            Type: dict[str, float] | None
            Unit: mixed
            Meaning: Property values for the selected state, such as U-value, g-value, solar transmittance, or visual transmittance.
            Valid range: non-negative values; fractions should be 0..1 where applicable
            Source: explicit product data/external standards
        correction_factors:
            Type: dict[str, float] | None
            Unit: dimensionless
            Meaning: Optional correction factors derived from representative hourly calculations.
            Valid range: explicit non-negative values
            Source: external/national representative hourly study

    Returns:
        Type: dict[str, Any]
        Unit: mixed metadata
        Meaning: Method B route, readiness status, selected state, and declared external dependencies.

    Assumptions:
        - The function is a reporting/check scaffold, not a dynamic control-state solver.
        - Correction factors are not generated internally.

    Sign convention:
        - Property and correction-factor values are non-negative.

    Unit convention:
        - U-values use W/(m2*K); optical properties and correction factors are dimensionless.

    Applicability:
        - Valid for documenting the Annex G Method B route when monthly state-determining conditions are not known before calculation.

    Limitations:
        - Does not choose the state automatically.
        - Does not derive correction factors from representative hourly cases.
        - Does not prove product-property compliance with external glazing/shading standards.

    Raises:
        ValueError: If Method B is requested without a selected state or if supplied values are invalid.

    Examples:
        >>> build_dynamic_transparent_method_b_approximation_route(False, 'closed', {'u_value_w_m2k': 0.8})['method_b_required']
        True

    Tests:
        Unit tests:
            - tests/test_annex_g_dynamic.py::test_build_dynamic_transparent_method_b_approximation_route
        Validation cases:
            - external_reference_required

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if boundary_conditions_known_a_priori:
        return {
            "method_b_required": False,
            "recommended_route": "method_a_weighted_monthly_properties",
            "status": "method_b_not_required_when_states_are_known_a_priori",
            "selected_state_id": selected_state_id,
            "selected_property_values": selected_property_values or {},
            "correction_factors": correction_factors or {},
            "external_dependencies": [],
        }
    if selected_state_id is None or not str(selected_state_id).strip():
        raise ValueError("selected_state_id must be supplied when Method B is required")
    props = selected_property_values or {}
    for key, value in props.items():
        numeric = float(value)
        _require_non_negative(numeric, key)
        if key.lower() in {"g_value", "solar_transmittance", "visual_transmittance", "tau_sol", "tau_vis"}:
            _require_fraction(numeric, key)
    corrections = correction_factors or {}
    for key, value in corrections.items():
        _require_non_negative(float(value), key)
    return {
        "method_b_required": True,
        "recommended_route": "choose_explicit_state_then_apply_externally_derived_correction_factors_if_available",
        "status": "method_b_scaffold_ready_external_correction_factors_not_generated",
        "selected_state_id": str(selected_state_id),
        "selected_property_values": props,
        "correction_factors": corrections,
        "external_dependencies": [
            "selected state must be justified by explicit modelling/national/product-control assumptions",
            "correction factors, if used, must be derived outside this helper from representative hourly calculations",
        ],
    }

def summarize_annex_g_dynamic_transparent_building_elements_start(config: dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run the v0.23 Annex G dynamic transparent-element helper precheck for explicitly supplied inputs.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: G.2.1 to G.2.2.2.2
        Annex: G
        Equation/Table: Equations G.1-G.6, Method B procedure, and Tables A.23/A.24/A.44/B.23/B.24/B.44 metadata
        Audit ID: ISO52016_PROC_ANNEX_G_DYNAMIC_PRECHECK
        Normative status: implementation wrapper around selected normative equations

    Mathematical form:
        Evaluate supplied selected helper equations and return a dictionary of results.

    Parameters:
        config:
            Type: dict[str, Any]
            Unit: mixed explicit input units
            Meaning: Optional blocks for G.1-G.6 helper calculations.
            Valid range: contains only explicitly supplied values accepted by the called helper functions
            Source: user input/schema

    Returns:
        Type: dict[str, Any]
        Unit: mixed result units
        Meaning: Annex G precheck outputs for the supplied blocks.

    Assumptions:
        - Missing optional blocks are intentionally skipped.
        - All default choices and fractions are supplied explicitly by the user if used.

    Sign convention:
        - Follows the called helper functions.

    Unit convention:
        - U-values use W/(m2*K), irradiance W/m2, illuminance lx, temperature differences K.

    Applicability:
        - Valid as a package precheck for selected Annex G helper calculations.

    Limitations:
        - Does not implement a full hourly control-state generator.
        - Does not implement product-property derivation or lighting/ventilation system interactions.
        - Method B correction factors are accepted only as explicit external inputs.

    Raises:
        ValueError: If any supplied helper block contains invalid values.

    Examples:
        >>> summarize_annex_g_dynamic_transparent_building_elements_start({'movable_shutter': {'fraction_time_shutter_in_use': 0.25, 'window_u_value_w_m2k': 1.2, 'window_shutter_u_value_w_m2k': 0.8}})['movable_shutter']['monthly_effective_u_value_w_m2k']
        1.1

    Tests:
        Unit tests:
            - tests/test_annex_g_dynamic.py::test_summarize_annex_g_dynamic_transparent_building_elements_start
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(config, dict):
        raise ValueError("config must be a dictionary")
    result: dict[str, Any] = {
        "status": "annex_g_dynamic_transparent_building_elements_start_completed_selected_helpers_only",
        "implemented_equations": ["G.1", "G.2", "G.3", "G.4", "G.5", "G.6"],
        "implemented_procedures": ["G.2.2.2.1 Method B approximation route scaffold"],
        "limitations": [
            "No full hourly control-state generator is implemented.",
            "Product-property derivation remains external to this package version.",
            "Table B.44 default fractions are not applied silently.",
            "Method B correction factors are not generated internally.",
        ],
    }
    if "temperature_weighted_u" in config:
        block = config["temperature_weighted_u"]
        result["temperature_weighted_u"] = {
            "monthly_dynamic_u_value_w_m2k": dynamic_u_value_monthly_weighted_w_m2k(
                block["u_values_w_m2k"], block["temperature_differences_k"]
            )
        }
    if "solar_weighted_g" in config:
        block = config["solar_weighted_g"]
        result["solar_weighted_g"] = {
            "monthly_dynamic_g_value": dynamic_g_value_monthly_weighted(
                block["g_values"], block["solar_irradiances_w_m2"]
            )
        }
    if "solar_weighted_tau_sol" in config:
        block = config["solar_weighted_tau_sol"]
        result["solar_weighted_tau_sol"] = {
            "monthly_dynamic_solar_transmittance": dynamic_solar_transmittance_monthly_weighted(
                block["solar_transmittances"], block["solar_irradiances_w_m2"]
            )
        }
    if "illuminance_weighted_tau_vis" in config:
        block = config["illuminance_weighted_tau_vis"]
        result["illuminance_weighted_tau_vis"] = {
            "monthly_dynamic_visual_transmittance": dynamic_visual_transmittance_monthly_weighted(
                block["visual_transmittances"], block["daylight_illuminances_lx"]
            )
        }
    if "method_b_route" in config:
        block = config["method_b_route"]
        result["method_b_route"] = build_dynamic_transparent_method_b_approximation_route(
            block["boundary_conditions_known_a_priori"],
            block.get("selected_state_id"),
            block.get("selected_property_values"),
            block.get("correction_factors"),
        )
    if "movable_shutter" in config:
        block = config["movable_shutter"]
        result["movable_shutter"] = {
            "monthly_effective_u_value_w_m2k": monthly_effective_u_value_window_with_shutter_w_m2k(
                block["fraction_time_shutter_in_use"],
                block["window_u_value_w_m2k"],
                block["window_shutter_u_value_w_m2k"],
            )
        }
    if "movable_shading" in config:
        block = config["movable_shading"]
        result["movable_shading"] = {
            "monthly_effective_g_value": monthly_effective_g_value_with_movable_shading(
                block["fraction_time_shading_in_use"],
                block["glazing_g_value_without_shading"],
                block["glazing_g_value_with_shading"],
            )
        }
    return result
