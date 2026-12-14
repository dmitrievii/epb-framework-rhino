"""Annex F solar-shading reduction-factor helpers for ISO 52016-1.

This module implements the first traceable subset of Annex F: Method 1
(direct-radiation shading) reduction factors, solar-beam view-field checks,
hourly simple overhang/side-fin geometry, detailed obstacle/overhang shade
heights, and final direct shading-reduction aggregation. Method 2, shading of
both direct and diffuse radiation, is exposed as metadata/reference only.
"""

from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Any


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "annex_f_solar_shading_reduction_factors_start.json"


def _require_non_negative(value: float, name: str) -> None:
    if value < 0:
        raise ValueError(f"{name} must be non-negative")


def _require_positive(value: float, name: str) -> None:
    if value <= 0:
        raise ValueError(f"{name} must be positive")


def _require_fraction(value: float, name: str) -> None:
    if not 0 <= value <= 1:
        raise ValueError(f"{name} must be between 0 and 1")


def _tan_deg(angle_deg: float) -> float:
    return math.tan(math.radians(angle_deg))


def _cos_deg(angle_deg: float) -> float:
    return math.cos(math.radians(angle_deg))


def _angular_difference_deg(first_angle_deg: float, second_angle_deg: float) -> float:
    return (first_angle_deg - second_angle_deg + 180.0) % 360.0 - 180.0


def hourly_obstacle_shading_reduction_factor_method1(
    direct_shading_reduction_factor: float,
    direct_solar_irradiance_w_m2: float,
    diffuse_solar_irradiance_w_m2: float,
) -> float:
    """
    Summary:
        Calculate the hourly external-obstacle shading reduction factor for Method 1.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.1.1
        Annex: F
        Equation/Table: Equation F.1
        Audit ID: ISO52016_EQ_F1
        Normative status: normative

    Mathematical form:
        Method 1 weights the direct-radiation shading factor with direct irradiance and leaves diffuse irradiance unshaded.

    Parameters:
        direct_shading_reduction_factor:
            Type: float
            Unit: dimensionless
            Meaning: Shading reduction factor for direct irradiance.
            Valid range: 0 to 1
            Source: Annex F.3.6.1 or explicit input
        direct_solar_irradiance_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Direct part of solar irradiance on the element plane.
            Valid range: >= 0
            Source: EPB M1-13 or explicit input
        diffuse_solar_irradiance_w_m2:
            Type: float
            Unit: W/m2
            Meaning: Diffuse part of solar irradiance on the element plane.
            Valid range: >= 0
            Source: EPB M1-13 or explicit input

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Hourly shading reduction factor for external obstacles.

    Assumptions:
        - Method 1 is selected explicitly.
        - Diffuse irradiance is unaffected by external-obstacle shading.
        - Zero total irradiance returns 1.0 because no incident solar energy is available to reduce.

    Sign convention:
        - Irradiance values are non-negative.
        - The returned factor is a non-negative fraction.

    Unit convention:
        - Irradiance is in W/m2.
        - Reduction factors are dimensionless.

    Applicability:
        - Valid for Annex F Method 1 hourly calculation procedures.

    Limitations:
        - Does not calculate the solar irradiance components.
        - Does not implement Method 2 direct-and-diffuse shading.

    Raises:
        ValueError: If a factor is outside 0..1 or an irradiance is negative.

    Examples:
        >>> hourly_obstacle_shading_reduction_factor_method1(0.5, 600.0, 200.0)
        0.625

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_hourly_obstacle_shading_reduction_factor_method1_equation_f1
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_fraction(direct_shading_reduction_factor, "direct_shading_reduction_factor")
    _require_non_negative(direct_solar_irradiance_w_m2, "direct_solar_irradiance_w_m2")
    _require_non_negative(diffuse_solar_irradiance_w_m2, "diffuse_solar_irradiance_w_m2")
    total = direct_solar_irradiance_w_m2 + diffuse_solar_irradiance_w_m2
    if total == 0:
        return 1.0
    return (direct_shading_reduction_factor * direct_solar_irradiance_w_m2 + diffuse_solar_irradiance_w_m2) / total


def monthly_obstacle_shading_reduction_factor_method1(
    direct_shading_reduction_factor: float,
    direct_solar_fraction: float,
) -> float:
    """
    Summary:
        Calculate the monthly external-obstacle shading reduction factor for Method 1 from direct fraction.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.1.2
        Annex: F
        Equation/Table: Equation F.2
        Audit ID: ISO52016_EQ_F2
        Normative status: normative

    Mathematical form:
        Monthly Method 1 applies direct shading only to the direct fraction and keeps the remaining diffuse fraction unshaded.

    Parameters:
        direct_shading_reduction_factor:
            Type: float
            Unit: dimensionless
            Meaning: Monthly direct shading reduction factor.
            Valid range: 0 to 1
            Source: Annex F.3.6.2 or explicit input
        direct_solar_fraction:
            Type: float
            Unit: dimensionless
            Meaning: Fraction of direct solar radiation in total monthly radiation.
            Valid range: 0 to 1
            Source: Table A.48/B.48 or explicit input

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Monthly external-obstacle shading reduction factor.

    Assumptions:
        - Method 1 is selected explicitly.
        - Diffuse radiation is not reduced by the Method 1 obstacle factor.

    Sign convention:
        - All factors are dimensionless fractions.

    Unit convention:
        - No dimensional units are used.

    Applicability:
        - Valid for Annex F Method 1 monthly calculation procedures.

    Limitations:
        - Does not derive direct_solar_fraction from climate/orientation tables.
        - The caller must explicitly provide or select Table A.48/B.48 values.

    Raises:
        ValueError: If either input is outside 0..1.

    Examples:
        >>> monthly_obstacle_shading_reduction_factor_method1(0.5, 0.8)
        0.6

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_monthly_obstacle_shading_reduction_factor_method1_equation_f2
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_fraction(direct_shading_reduction_factor, "direct_shading_reduction_factor")
    _require_fraction(direct_solar_fraction, "direct_solar_fraction")
    return (1.0 - direct_solar_fraction) + direct_shading_reduction_factor * direct_solar_fraction


def is_surface_outside_solar_beam_view(
    surface_orientation_deg: float,
    solar_azimuth_deg: float,
    surface_tilt_deg: float,
    solar_altitude_deg: float,
) -> bool:
    """
    Summary:
        Check whether a shaded surface is outside the field of view of the solar beam.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.4.1
        Annex: F
        Equation/Table: Equation F.3
        Audit ID: ISO52016_EQ_F3_VIEW_CHECK
        Normative status: normative

    Mathematical form:
        The surface is outside the solar-beam view when the azimuth or tilt/altitude difference exceeds 90 degrees.

    Parameters:
        surface_orientation_deg:
            Type: float
            Unit: degrees
            Meaning: Surface orientation angle from South, eastwards positive.
            Valid range: -180 to 180 recommended
            Source: geometry/input/schema
        solar_azimuth_deg:
            Type: float
            Unit: degrees
            Meaning: Solar azimuth angle from South, eastwards positive.
            Valid range: -180 to 180 recommended
            Source: EPB M1-13 or explicit input
        surface_tilt_deg:
            Type: float
            Unit: degrees
            Meaning: Surface tilt from horizontal, measured upwards facing.
            Valid range: 0 to 180 recommended
            Source: geometry/input/schema
        solar_altitude_deg:
            Type: float
            Unit: degrees
            Meaning: Solar altitude angle.
            Valid range: -90 to 90 recommended
            Source: EPB M1-13 or explicit input

    Returns:
        Type: bool
        Unit: dimensionless
        Meaning: True when direct shading factor is zero due to solar-beam view-field exclusion.

    Assumptions:
        - Angular differences are normalized to the range -180..180 for azimuth.
        - The helper expresses the condition used before detailed shade-path calculation.

    Sign convention:
        - East-positive azimuth convention from ISO 52016-1 is used.

    Unit convention:
        - All angular inputs are in degrees.

    Applicability:
        - Valid for Annex F Method 1 hourly direct-beam screening.

    Limitations:
        - Does not determine whether the sun is above the horizon; that remains an EPB M1-13 input responsibility.

    Raises:
        ValueError: Never raised for finite numeric angles.

    Examples:
        >>> is_surface_outside_solar_beam_view(0.0, 120.0, 90.0, 30.0)
        True

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_surface_view_field_and_equation_f3_factor
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    azimuth_difference = _angular_difference_deg(surface_orientation_deg, solar_azimuth_deg)
    tilt_difference = surface_tilt_deg - solar_altitude_deg
    return abs(azimuth_difference) > 90.0 or abs(tilt_difference) > 90.0


def direct_shading_factor_from_view_field(
    surface_orientation_deg: float,
    solar_azimuth_deg: float,
    surface_tilt_deg: float,
    solar_altitude_deg: float,
) -> float:
    """
    Summary:
        Return the direct shading factor implied by the solar-beam view-field check.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.4.1
        Annex: F
        Equation/Table: Equation F.3
        Audit ID: ISO52016_EQ_F3
        Normative status: normative

    Mathematical form:
        F_sh_dir is 0 when the surface is outside the solar-beam view field; otherwise it remains 1 before obstacle calculations.

    Parameters:
        surface_orientation_deg:
            Type: float
            Unit: degrees
            Meaning: Surface orientation angle from South, eastwards positive.
            Valid range: -180 to 180 recommended
            Source: geometry/input/schema
        solar_azimuth_deg:
            Type: float
            Unit: degrees
            Meaning: Solar azimuth angle from South, eastwards positive.
            Valid range: -180 to 180 recommended
            Source: EPB M1-13 or explicit input
        surface_tilt_deg:
            Type: float
            Unit: degrees
            Meaning: Surface tilt from horizontal, measured upwards facing.
            Valid range: 0 to 180 recommended
            Source: geometry/input/schema
        solar_altitude_deg:
            Type: float
            Unit: degrees
            Meaning: Solar altitude angle.
            Valid range: -90 to 90 recommended
            Source: EPB M1-13 or explicit input

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Direct shading factor from view-field exclusion only.

    Assumptions:
        - If the surface is not excluded by the view-field check, no obstacle effect is applied in this helper.

    Sign convention:
        - East-positive azimuth convention from ISO 52016-1 is used.

    Unit convention:
        - All angular inputs are in degrees.

    Applicability:
        - Valid as a precheck before Annex F.3.5 and F.3.6 direct-shading calculations.

    Limitations:
        - Does not calculate shade paths from obstacles, overhangs, or fins.

    Raises:
        ValueError: Never raised for finite numeric angles.

    Examples:
        >>> direct_shading_factor_from_view_field(0.0, 120.0, 90.0, 30.0)
        0.0

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_surface_view_field_and_equation_f3_factor
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return 0.0 if is_surface_outside_solar_beam_view(surface_orientation_deg, solar_azimuth_deg, surface_tilt_deg, solar_altitude_deg) else 1.0


def simple_overhang_shadow_height_hourly_m(
    overhang_depth_m: float,
    vertical_distance_to_overhang_m: float,
    solar_altitude_deg: float,
    solar_azimuth_deg: float,
    surface_orientation_deg: float,
) -> float:
    """
    Summary:
        Calculate the hourly shadow height cast by a simple overhang on a façade element.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.5.1.1
        Annex: F
        Equation/Table: Equation F.4
        Audit ID: ISO52016_EQ_F4
        Normative status: normative

    Mathematical form:
        Simple overhang shade height is evaluated from overhang depth, solar altitude, relative solar azimuth, and vertical offset.

    Parameters:
        overhang_depth_m:
            Type: float
            Unit: m
            Meaning: Depth of overhang measured from the façade plane.
            Valid range: >= 0
            Source: geometry/input/schema
        vertical_distance_to_overhang_m:
            Type: float
            Unit: m
            Meaning: Vertical distance between façade-element edge and overhang.
            Valid range: >= 0
            Source: geometry/input/schema
        solar_altitude_deg:
            Type: float
            Unit: degrees
            Meaning: Solar altitude angle.
            Valid range: -90 to 90 recommended
            Source: EPB M1-13 or explicit input
        solar_azimuth_deg:
            Type: float
            Unit: degrees
            Meaning: Solar azimuth angle from South, eastwards positive.
            Valid range: -180 to 180 recommended
            Source: EPB M1-13 or explicit input
        surface_orientation_deg:
            Type: float
            Unit: degrees
            Meaning: Surface orientation angle from South, eastwards positive.
            Valid range: -180 to 180 recommended
            Source: geometry/input/schema

    Returns:
        Type: float
        Unit: m
        Meaning: Non-negative height of the shadow cast by the overhang.

    Assumptions:
        - The overhang has infinite length or equivalent simple geometry.
        - Negative geometric shadow lengths are clipped to zero.

    Sign convention:
        - Positive height means a downward/top shadow on the shaded façade element.

    Unit convention:
        - Lengths are in metres; angles are in degrees.

    Applicability:
        - Valid for simple overhangs in Annex F.3.5.1.1.

    Limitations:
        - Does not clip to shaded-object height; use aggregate_direct_shading_reduction_factor for that.
        - Does not handle Method 2 diffuse shading.

    Raises:
        ValueError: If lengths are negative or relative azimuth gives a near-zero cosine denominator.

    Examples:
        >>> round(simple_overhang_shadow_height_hourly_m(1.0, 0.2, 45.0, 0.0, 0.0), 6)
        0.8

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_simple_overhang_shadow_height_hourly_equation_f4
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_non_negative(overhang_depth_m, "overhang_depth_m")
    _require_non_negative(vertical_distance_to_overhang_m, "vertical_distance_to_overhang_m")
    rel = _angular_difference_deg(solar_azimuth_deg, surface_orientation_deg)
    cos_rel = _cos_deg(rel)
    if abs(cos_rel) < 1e-12:
        raise ValueError("relative solar azimuth produces a near-zero cosine denominator")
    raw = overhang_depth_m * _tan_deg(solar_altitude_deg) / cos_rel - vertical_distance_to_overhang_m
    return max(0.0, raw)


def simple_right_fin_shadow_width_hourly_m(
    fin_depth_m: float,
    horizontal_distance_to_fin_m: float,
    solar_azimuth_deg: float,
    surface_orientation_deg: float,
) -> float:
    """
    Summary:
        Calculate the hourly shadow width cast by a right-hand side fin.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.5.1.1
        Annex: F
        Equation/Table: Equation F.5
        Audit ID: ISO52016_EQ_F5
        Normative status: normative

    Mathematical form:
        Right-fin shade width is zero when the sun is on the opposite side; otherwise it follows side-fin depth, relative azimuth, and offset.

    Parameters:
        fin_depth_m:
            Type: float
            Unit: m
            Meaning: Depth of the right side fin from the façade plane.
            Valid range: >= 0
            Source: geometry/input/schema
        horizontal_distance_to_fin_m:
            Type: float
            Unit: m
            Meaning: Distance between façade-element edge and right side fin.
            Valid range: >= 0
            Source: geometry/input/schema
        solar_azimuth_deg:
            Type: float
            Unit: degrees
            Meaning: Solar azimuth angle from South, eastwards positive.
            Valid range: -180 to 180 recommended
            Source: EPB M1-13 or explicit input
        surface_orientation_deg:
            Type: float
            Unit: degrees
            Meaning: Surface orientation angle from South, eastwards positive.
            Valid range: -180 to 180 recommended
            Source: geometry/input/schema

    Returns:
        Type: float
        Unit: m
        Meaning: Non-negative width of shadow from the right side fin.

    Assumptions:
        - The side fin has infinite height or equivalent simple geometry.
        - Negative geometric shadow widths are clipped to zero.

    Sign convention:
        - Positive width means lateral shadow encroachment on the façade element.

    Unit convention:
        - Lengths are in metres; angles are in degrees.

    Applicability:
        - Valid for simple right-hand side fins in Annex F.3.5.1.1.

    Limitations:
        - Does not clip to shaded-object width; use aggregate_direct_shading_reduction_factor for that.

    Raises:
        ValueError: If lengths are negative.

    Examples:
        >>> round(simple_right_fin_shadow_width_hourly_m(1.0, 0.1, -45.0, 0.0), 6)
        0.9

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_simple_side_fin_shadow_widths_hourly_equations_f5_f6
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_non_negative(fin_depth_m, "fin_depth_m")
    _require_non_negative(horizontal_distance_to_fin_m, "horizontal_distance_to_fin_m")
    rel = _angular_difference_deg(solar_azimuth_deg, surface_orientation_deg)
    if rel > 0:
        return 0.0
    return max(0.0, fin_depth_m * _tan_deg(abs(rel)) - horizontal_distance_to_fin_m)


def simple_left_fin_shadow_width_hourly_m(
    fin_depth_m: float,
    horizontal_distance_to_fin_m: float,
    solar_azimuth_deg: float,
    surface_orientation_deg: float,
) -> float:
    """
    Summary:
        Calculate the hourly shadow width cast by a left-hand side fin.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.5.1.1
        Annex: F
        Equation/Table: Equation F.6
        Audit ID: ISO52016_EQ_F6
        Normative status: normative

    Mathematical form:
        Left-fin shade width is zero when the sun is on the opposite side; otherwise it follows side-fin depth, relative azimuth, and offset.

    Parameters:
        fin_depth_m:
            Type: float
            Unit: m
            Meaning: Depth of the left side fin from the façade plane.
            Valid range: >= 0
            Source: geometry/input/schema
        horizontal_distance_to_fin_m:
            Type: float
            Unit: m
            Meaning: Distance between façade-element edge and left side fin.
            Valid range: >= 0
            Source: geometry/input/schema
        solar_azimuth_deg:
            Type: float
            Unit: degrees
            Meaning: Solar azimuth angle from South, eastwards positive.
            Valid range: -180 to 180 recommended
            Source: EPB M1-13 or explicit input
        surface_orientation_deg:
            Type: float
            Unit: degrees
            Meaning: Surface orientation angle from South, eastwards positive.
            Valid range: -180 to 180 recommended
            Source: geometry/input/schema

    Returns:
        Type: float
        Unit: m
        Meaning: Non-negative width of shadow from the left side fin.

    Assumptions:
        - The side fin has infinite height or equivalent simple geometry.
        - Negative geometric shadow widths are clipped to zero.

    Sign convention:
        - Positive width means lateral shadow encroachment on the façade element.

    Unit convention:
        - Lengths are in metres; angles are in degrees.

    Applicability:
        - Valid for simple left-hand side fins in Annex F.3.5.1.1.

    Limitations:
        - Does not clip to shaded-object width; use aggregate_direct_shading_reduction_factor for that.

    Raises:
        ValueError: If lengths are negative.

    Examples:
        >>> round(simple_left_fin_shadow_width_hourly_m(1.0, 0.1, 45.0, 0.0), 6)
        0.9

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_simple_side_fin_shadow_widths_hourly_equations_f5_f6
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_non_negative(fin_depth_m, "fin_depth_m")
    _require_non_negative(horizontal_distance_to_fin_m, "horizontal_distance_to_fin_m")
    rel = _angular_difference_deg(solar_azimuth_deg, surface_orientation_deg)
    if rel < 0:
        return 0.0
    return max(0.0, fin_depth_m * _tan_deg(abs(rel)) - horizontal_distance_to_fin_m)


def detailed_obstacle_shadow_height_hourly_m(
    obstacle_height_m: float,
    shaded_surface_base_height_m: float,
    horizontal_distance_to_obstacle_m: float,
    solar_altitude_deg: float,
) -> float:
    """
    Summary:
        Calculate hourly shadow height from a detailed obstacle segment.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.5.2.1
        Annex: F
        Equation/Table: Equation F.10
        Audit ID: ISO52016_EQ_F10
        Normative status: normative

    Mathematical form:
        Obstacle shade height is the positive part of obstacle height minus base height minus distance times solar-altitude tangent.

    Parameters:
        obstacle_height_m:
            Type: float
            Unit: m
            Meaning: Height of shading obstacle from ground level.
            Valid range: >= 0
            Source: geometry/input/schema
        shaded_surface_base_height_m:
            Type: float
            Unit: m
            Meaning: Base height of the shaded surface from ground level.
            Valid range: >= 0
            Source: geometry/input/schema
        horizontal_distance_to_obstacle_m:
            Type: float
            Unit: m
            Meaning: Horizontal distance between shaded surface and obstacle.
            Valid range: >= 0
            Source: geometry/input/schema
        solar_altitude_deg:
            Type: float
            Unit: degrees
            Meaning: Solar altitude angle.
            Valid range: -90 to 90 recommended
            Source: EPB M1-13 or explicit input

    Returns:
        Type: float
        Unit: m
        Meaning: Non-negative height of obstacle shadow on the shaded surface.

    Assumptions:
        - The relevant obstacle segment has already been selected by solar azimuth.

    Sign convention:
        - Positive height means obstacle shading from the bottom upward.

    Unit convention:
        - Lengths are in metres; angle is in degrees.

    Applicability:
        - Valid for Annex F.3.5.2.1 hourly detailed obstacle geometry.

    Limitations:
        - Does not select skyline segment by azimuth.
        - Does not clip to shaded-surface height.

    Raises:
        ValueError: If any length is negative.

    Examples:
        >>> detailed_obstacle_shadow_height_hourly_m(10.0, 2.0, 5.0, 45.0)
        3.0

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_detailed_obstacle_and_overhang_shadow_heights_hourly_equations_f10_f11
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_non_negative(obstacle_height_m, "obstacle_height_m")
    _require_non_negative(shaded_surface_base_height_m, "shaded_surface_base_height_m")
    _require_non_negative(horizontal_distance_to_obstacle_m, "horizontal_distance_to_obstacle_m")
    return max(0.0, obstacle_height_m - shaded_surface_base_height_m - horizontal_distance_to_obstacle_m * _tan_deg(solar_altitude_deg))


def detailed_overhang_shadow_height_hourly_m(
    shaded_surface_height_m: float,
    shaded_surface_base_height_m: float,
    overhang_lowest_height_m: float,
    horizontal_distance_to_overhang_m: float,
    solar_altitude_deg: float,
) -> float:
    """
    Summary:
        Calculate hourly shadow height from a detailed overhang segment.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.5.2.1
        Annex: F
        Equation/Table: Equation F.11
        Audit ID: ISO52016_EQ_F11
        Normative status: normative

    Mathematical form:
        Overhang shade height is the positive part of base height plus surface height minus overhang height plus distance times solar-altitude tangent.

    Parameters:
        shaded_surface_height_m:
            Type: float
            Unit: m
            Meaning: Vertically projected height of the shaded surface.
            Valid range: >= 0
            Source: geometry/input/schema
        shaded_surface_base_height_m:
            Type: float
            Unit: m
            Meaning: Base height of the shaded surface from ground level.
            Valid range: >= 0
            Source: geometry/input/schema
        overhang_lowest_height_m:
            Type: float
            Unit: m
            Meaning: Lowest height of overhang from ground level.
            Valid range: >= 0
            Source: geometry/input/schema
        horizontal_distance_to_overhang_m:
            Type: float
            Unit: m
            Meaning: Horizontal distance between shaded surface and overhang.
            Valid range: >= 0
            Source: geometry/input/schema
        solar_altitude_deg:
            Type: float
            Unit: degrees
            Meaning: Solar altitude angle.
            Valid range: -90 to 90 recommended
            Source: EPB M1-13 or explicit input

    Returns:
        Type: float
        Unit: m
        Meaning: Non-negative height of overhang shadow on the shaded surface.

    Assumptions:
        - The relevant overhang segment has already been selected by solar azimuth.

    Sign convention:
        - Positive height means overhang shading from the top downward.

    Unit convention:
        - Lengths are in metres; angle is in degrees.

    Applicability:
        - Valid for Annex F.3.5.2.1 hourly detailed overhang geometry.

    Limitations:
        - Does not select skyline segment by azimuth.
        - Does not clip to shaded-surface height.

    Raises:
        ValueError: If any length is negative.

    Examples:
        >>> detailed_overhang_shadow_height_hourly_m(2.0, 2.0, 5.0, 1.0, 45.0)
        0.0

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_detailed_obstacle_and_overhang_shadow_heights_hourly_equations_f10_f11
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_non_negative(shaded_surface_height_m, "shaded_surface_height_m")
    _require_non_negative(shaded_surface_base_height_m, "shaded_surface_base_height_m")
    _require_non_negative(overhang_lowest_height_m, "overhang_lowest_height_m")
    _require_non_negative(horizontal_distance_to_overhang_m, "horizontal_distance_to_overhang_m")
    return max(0.0, shaded_surface_base_height_m + shaded_surface_height_m - overhang_lowest_height_m + horizontal_distance_to_overhang_m * _tan_deg(solar_altitude_deg))


def monthly_weighted_shadow_height_m(segment_terms: list[dict[str, float]]) -> float:
    """
    Summary:
        Calculate a monthly weighted shadow height from four segment contributions.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.5.2.2
        Annex: F
        Equation/Table: Equations F.12 and F.14
        Audit ID: ISO52016_EQ_F12_F14_WEIGHTED_HEIGHT
        Normative status: normative

    Mathematical form:
        Monthly shadow height is the weighted sum of segment shadow heights.

    Parameters:
        segment_terms:
            Type: list[dict[str, float]]
            Unit: mixed
            Meaning: Segment terms with weight and shadow_height_m keys.
            Valid range: Weights >= 0; heights >= 0; four terms expected for standard monthly Method 1.
            Source: Table A.48/B.48 and geometry-derived shadow heights

    Returns:
        Type: float
        Unit: m
        Meaning: Weighted monthly shadow height.

    Assumptions:
        - Segment weights are supplied explicitly and are not inferred.
        - The function allows any positive number of terms to support prechecks; standard monthly use uses four sectors.

    Sign convention:
        - Positive height means a shaded part of the vertical projection of the surface.

    Unit convention:
        - Shadow heights are in metres.
        - Weights are dimensionless.

    Applicability:
        - Valid for monthly detailed obstacle or overhang calculations in Annex F.3.5.2.2.

    Limitations:
        - Does not provide Table A.48/B.48 interpolation.
        - Does not check that the four-sector weights sum to exactly 1 or 0.

    Raises:
        ValueError: If segment_terms is empty or contains negative weights/heights.

    Examples:
        >>> monthly_weighted_shadow_height_m([{'weight': 0.25, 'shadow_height_m': 1.0}] * 4)
        1.0

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_monthly_weighted_and_sector_shadow_heights_equations_f12_to_f15
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not segment_terms:
        raise ValueError("segment_terms must not be empty")
    total = 0.0
    for i, term in enumerate(segment_terms):
        weight = float(term["weight"])
        height = float(term["shadow_height_m"])
        _require_non_negative(weight, f"segment_terms[{i}].weight")
        _require_non_negative(height, f"segment_terms[{i}].shadow_height_m")
        total += weight * height
    return total


def detailed_obstacle_shadow_height_monthly_sector_m(
    obstacle_height_m: float,
    shaded_surface_base_height_m: float,
    horizontal_distance_to_obstacle_m: float,
    monthly_mean_solar_altitude_deg: float,
) -> float:
    """
    Summary:
        Calculate monthly sector shadow height from a detailed obstacle.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.5.2.2
        Annex: F
        Equation/Table: Equation F.13
        Audit ID: ISO52016_EQ_F13
        Normative status: normative

    Mathematical form:
        Sector obstacle shade height is the positive part of obstacle height minus base height minus distance times monthly solar-altitude tangent.

    Parameters:
        obstacle_height_m:
            Type: float
            Unit: m
            Meaning: Height of shading obstacle from ground level.
            Valid range: >= 0
            Source: geometry/input/schema
        shaded_surface_base_height_m:
            Type: float
            Unit: m
            Meaning: Base height of the shaded surface from ground level.
            Valid range: >= 0
            Source: geometry/input/schema
        horizontal_distance_to_obstacle_m:
            Type: float
            Unit: m
            Meaning: Horizontal distance between shaded surface and obstacle.
            Valid range: >= 0
            Source: geometry/input/schema
        monthly_mean_solar_altitude_deg:
            Type: float
            Unit: degrees
            Meaning: Monthly mean solar altitude angle for the sector.
            Valid range: 0 to 90 recommended
            Source: Table A.48/B.48 or explicit input

    Returns:
        Type: float
        Unit: m
        Meaning: Non-negative monthly sector obstacle shadow height.

    Assumptions:
        - The segment data are explicitly supplied.

    Sign convention:
        - Positive height means obstacle shading from the bottom upward.

    Unit convention:
        - Lengths are in metres; angle is in degrees.

    Applicability:
        - Valid for Annex F.3.5.2.2 monthly obstacle sectors.

    Limitations:
        - Does not perform four-sector weighting; use monthly_weighted_shadow_height_m.

    Raises:
        ValueError: If any length is negative.

    Examples:
        >>> detailed_obstacle_shadow_height_monthly_sector_m(10.0, 2.0, 5.0, 45.0)
        3.0

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_monthly_weighted_and_sector_shadow_heights_equations_f12_to_f15
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return detailed_obstacle_shadow_height_hourly_m(
        obstacle_height_m,
        shaded_surface_base_height_m,
        horizontal_distance_to_obstacle_m,
        monthly_mean_solar_altitude_deg,
    )


def detailed_overhang_shadow_height_monthly_sector_m(
    shaded_surface_height_m: float,
    shaded_surface_base_height_m: float,
    overhang_lowest_height_m: float,
    horizontal_distance_to_overhang_m: float,
    monthly_mean_solar_altitude_deg: float,
) -> float:
    """
    Summary:
        Calculate monthly sector shadow height from a detailed overhang.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.5.2.2
        Annex: F
        Equation/Table: Equation F.15
        Audit ID: ISO52016_EQ_F15
        Normative status: normative

    Mathematical form:
        Sector overhang shade height is the positive part of base height plus surface height minus overhang height plus distance times monthly solar-altitude tangent.

    Parameters:
        shaded_surface_height_m:
            Type: float
            Unit: m
            Meaning: Vertically projected height of the shaded surface.
            Valid range: >= 0
            Source: geometry/input/schema
        shaded_surface_base_height_m:
            Type: float
            Unit: m
            Meaning: Base height of the shaded surface from ground level.
            Valid range: >= 0
            Source: geometry/input/schema
        overhang_lowest_height_m:
            Type: float
            Unit: m
            Meaning: Lowest height of overhang from ground level.
            Valid range: >= 0
            Source: geometry/input/schema
        horizontal_distance_to_overhang_m:
            Type: float
            Unit: m
            Meaning: Horizontal distance between shaded surface and overhang.
            Valid range: >= 0
            Source: geometry/input/schema
        monthly_mean_solar_altitude_deg:
            Type: float
            Unit: degrees
            Meaning: Monthly mean solar altitude angle for the sector.
            Valid range: 0 to 90 recommended
            Source: Table A.48/B.48 or explicit input

    Returns:
        Type: float
        Unit: m
        Meaning: Non-negative monthly sector overhang shadow height.

    Assumptions:
        - The segment data are explicitly supplied.

    Sign convention:
        - Positive height means overhang shading from the top downward.

    Unit convention:
        - Lengths are in metres; angle is in degrees.

    Applicability:
        - Valid for Annex F.3.5.2.2 monthly overhang sectors.

    Limitations:
        - Does not perform four-sector weighting; use monthly_weighted_shadow_height_m.

    Raises:
        ValueError: If any length is negative.

    Examples:
        >>> detailed_overhang_shadow_height_monthly_sector_m(2.0, 2.0, 5.0, 1.0, 45.0)
        0.0

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_monthly_weighted_and_sector_shadow_heights_equations_f12_to_f15
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return detailed_overhang_shadow_height_hourly_m(
        shaded_surface_height_m,
        shaded_surface_base_height_m,
        overhang_lowest_height_m,
        horizontal_distance_to_overhang_m,
        monthly_mean_solar_altitude_deg,
    )


def aggregate_direct_shading_reduction_factor(
    shaded_surface_height_m: float,
    shaded_surface_width_m: float,
    obstacle_shadow_heights_m: list[float] | None = None,
    overhang_shadow_heights_m: list[float] | None = None,
    right_fin_shadow_widths_m: list[float] | None = None,
    left_fin_shadow_widths_m: list[float] | None = None,
) -> dict[str, float]:
    """
    Summary:
        Aggregate individual obstacle, overhang, and side-fin shadows into a direct shading reduction factor.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.6.1 and F.3.6.2
        Annex: F
        Equation/Table: Equations F.16 to F.22
        Audit ID: ISO52016_EQ_F16_TO_F22
        Normative status: normative

    Mathematical form:
        Largest clipped shadows define remaining sunlit height and width; their product divided by surface height-width product gives F_sh_dir.

    Parameters:
        shaded_surface_height_m:
            Type: float
            Unit: m
            Meaning: Vertically projected height of the shaded surface.
            Valid range: > 0
            Source: geometry/input/schema
        shaded_surface_width_m:
            Type: float
            Unit: m
            Meaning: Width of the shaded surface.
            Valid range: > 0
            Source: geometry/input/schema
        obstacle_shadow_heights_m:
            Type: list[float] | None
            Unit: m
            Meaning: Individual obstacle shadow heights.
            Valid range: each >= 0
            Source: Annex F.3.5 helpers or explicit input
        overhang_shadow_heights_m:
            Type: list[float] | None
            Unit: m
            Meaning: Individual overhang shadow heights.
            Valid range: each >= 0
            Source: Annex F.3.5 helpers or explicit input
        right_fin_shadow_widths_m:
            Type: list[float] | None
            Unit: m
            Meaning: Individual right-side fin shadow widths.
            Valid range: each >= 0
            Source: Annex F.3.5 helpers or explicit input
        left_fin_shadow_widths_m:
            Type: list[float] | None
            Unit: m
            Meaning: Individual left-side fin shadow widths.
            Valid range: each >= 0
            Source: Annex F.3.5 helpers or explicit input

    Returns:
        Type: dict[str, float]
        Unit: mixed
        Meaning: Clipped aggregate shadows, sunlit dimensions, and direct shading reduction factor.

    Assumptions:
        - Shadows from the same family overlap fully and are represented by the maximum individual value.
        - Obstacle and overhang vertical shadows are added before clipping remaining sunlit height.
        - Left and right fin horizontal shadows are added before clipping remaining sunlit width.

    Sign convention:
        - Positive shadow dimensions reduce the sunlit part of the surface.

    Unit convention:
        - Height and width values are in metres.
        - The final reduction factor is dimensionless.

    Applicability:
        - Valid for Annex F.3.6 Method 1 direct-radiation shading reduction.

    Limitations:
        - Does not compute individual shade paths.
        - Does not substitute surface area for height times width for tilted surfaces.

    Raises:
        ValueError: If surface dimensions are non-positive or shadow values are negative.

    Examples:
        >>> aggregate_direct_shading_reduction_factor(2.0, 3.0, [0.5], [0.25], [0.5], [0.25])['direct_shading_reduction_factor']
        0.46875

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_aggregate_direct_shading_reduction_factor_equations_f16_to_f22
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_positive(shaded_surface_height_m, "shaded_surface_height_m")
    _require_positive(shaded_surface_width_m, "shaded_surface_width_m")

    def max_clipped(values: list[float] | None, limit: float, name: str) -> float:
        values = values or []
        for i, value in enumerate(values):
            _require_non_negative(value, f"{name}[{i}]")
        return min(limit, max(values) if values else 0.0)

    h_obst = max_clipped(obstacle_shadow_heights_m, shaded_surface_height_m, "obstacle_shadow_heights_m")
    h_ovh = max_clipped(overhang_shadow_heights_m, shaded_surface_height_m, "overhang_shadow_heights_m")
    h_sun = max(0.0, shaded_surface_height_m - (h_obst + h_ovh))
    w_finr = max_clipped(right_fin_shadow_widths_m, shaded_surface_width_m, "right_fin_shadow_widths_m")
    w_finl = max_clipped(left_fin_shadow_widths_m, shaded_surface_width_m, "left_fin_shadow_widths_m")
    w_sun = max(0.0, shaded_surface_width_m - (w_finr + w_finl))
    f_dir = (h_sun * w_sun) / (shaded_surface_height_m * shaded_surface_width_m)
    return {
        "aggregate_obstacle_shadow_height_m": h_obst,
        "aggregate_overhang_shadow_height_m": h_ovh,
        "remaining_sunlit_height_m": h_sun,
        "aggregate_right_fin_shadow_width_m": w_finr,
        "aggregate_left_fin_shadow_width_m": w_finl,
        "remaining_sunlit_width_m": w_sun,
        "direct_shading_reduction_factor": f_dir,
    }



def _monthly_simple_shadow_dimension_m(
    reference_dimension_m: float,
    shading_depth_m: float,
    shading_distance_m: float,
    latitude_deg: float,
    solar_declination_deg: float,
    south_hemisphere_correction_factor: float,
    coefficient_a1: float,
    coefficient_b1: float,
    coefficient_a2: float,
    coefficient_b2: float,
    dimension_name: str,
) -> float:
    _require_positive(reference_dimension_m, dimension_name)
    _require_non_negative(shading_depth_m, "shading_depth_m")
    _require_non_negative(shading_distance_m, "shading_distance_m")
    if south_hemisphere_correction_factor not in (-1, 1):
        raise ValueError("south_hemisphere_correction_factor must be 1 for north hemisphere or -1 for south hemisphere")
    p1 = shading_depth_m / reference_dimension_m
    p2 = shading_distance_m / reference_dimension_m
    climate_angle_term = south_hemisphere_correction_factor * (latitude_deg - solar_declination_deg)
    bracket = 1.0 + (
        (coefficient_a1 + coefficient_b1 * climate_angle_term) * p1
        + (coefficient_a2 + coefficient_b2 * climate_angle_term) * p1 * p2
    )
    shadow_dimension_m = reference_dimension_m * (1.0 - bracket)
    if shadow_dimension_m < 0.0:
        return 0.0
    if shadow_dimension_m > reference_dimension_m:
        return reference_dimension_m
    return shadow_dimension_m


def monthly_simple_overhang_shadow_height_m(
    shaded_surface_height_m: float,
    overhang_depth_m: float,
    vertical_distance_to_overhang_m: float,
    latitude_deg: float,
    solar_declination_deg: float,
    south_hemisphere_correction_factor: float,
    coefficient_a1: float,
    coefficient_b1: float,
    coefficient_a2: float,
    coefficient_b2: float,
) -> float:
    """
    Summary:
        Calculate the monthly simple-overhang shadow height using the Annex F empirical correlation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.5.1.2
        Annex: F
        Equation/Table: Equations F.7a and F.7b; Tables A.46/B.46 coefficients
        Audit ID: ISO52016_EQ_F7
        Normative status: normative

    Mathematical form:
        P1 = D/H and P2 = L/H; h = H * (1 - {1 + [(A1 + B1*c*(phi - delta))*P1 + (A2 + B2*c*(phi - delta))*P1*P2]}), then clamped to 0..H.

    Parameters:
        shaded_surface_height_m:
            Type: float
            Unit: m
            Meaning: Height of the shaded façade/window element.
            Valid range: > 0
            Source: geometry/input/schema
        overhang_depth_m:
            Type: float
            Unit: m
            Meaning: Depth of the overhang.
            Valid range: >= 0
            Source: geometry/input/schema
        vertical_distance_to_overhang_m:
            Type: float
            Unit: m
            Meaning: Vertical distance between the façade element edge and the overhang.
            Valid range: >= 0
            Source: geometry/input/schema
        latitude_deg:
            Type: float
            Unit: degrees
            Meaning: Latitude of the weather station.
            Valid range: -90 to 90 recommended
            Source: EPB M1-13 or explicit input
        solar_declination_deg:
            Type: float
            Unit: degrees
            Meaning: Monthly solar declination.
            Valid range: monthly declination range
            Source: Table 20 or explicit input
        south_hemisphere_correction_factor:
            Type: float
            Unit: dimensionless
            Meaning: Hemisphere correction; 1 for northern hemisphere, -1 for southern hemisphere.
            Valid range: -1 or 1
            Source: Annex F.3.5.1.2
        coefficient_a1:
            Type: float
            Unit: dimensionless
            Meaning: Empirical overhang correlation coefficient A1.
            Valid range: explicit selected table value
            Source: Table A.46/B.46 or explicit input
        coefficient_b1:
            Type: float
            Unit: 1/degree
            Meaning: Empirical overhang correlation coefficient B1.
            Valid range: explicit selected table value
            Source: Table A.46/B.46 or explicit input
        coefficient_a2:
            Type: float
            Unit: dimensionless
            Meaning: Empirical overhang correlation coefficient A2.
            Valid range: explicit selected table value
            Source: Table A.46/B.46 or explicit input
        coefficient_b2:
            Type: float
            Unit: 1/degree
            Meaning: Empirical overhang correlation coefficient B2.
            Valid range: explicit selected table value
            Source: Table A.46/B.46 or explicit input

    Returns:
        Type: float
        Unit: m
        Meaning: Monthly simple-overhang shadow height.

    Assumptions:
        - The overhang is treated as an infinite-length simple overhang or geometrically similar object.
        - Correlation coefficients are supplied explicitly; defaults are not selected silently.
        - The implemented form uses the dimensionally consistent normalized reading h = H * (1 - correlation bracket).

    Sign convention:
        - Positive shadow height means shading from the upper edge downward.
        - Negative raw correlation results are set to zero.

    Unit convention:
        - Lengths are metres and angles are degrees.

    Applicability:
        - Valid for Annex F monthly simple overhang correlation after coefficient selection.

    Limitations:
        - Does not derive coefficients by orientation; use the explicit lookup helper or provide national values.
        - Does not calculate solar declination or climate orientation preprocessing.

    Raises:
        ValueError: If lengths or hemisphere factor are invalid.

    Examples:
        >>> round(monthly_simple_overhang_shadow_height_m(2.0, 1.0, 0.5, 48.0, 23.0, 1, -3.023, 0.045, 1.285, -0.006), 6)
        1.61425

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_monthly_simple_overhang_shadow_height_equation_f7
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return _monthly_simple_shadow_dimension_m(
        shaded_surface_height_m,
        overhang_depth_m,
        vertical_distance_to_overhang_m,
        latitude_deg,
        solar_declination_deg,
        south_hemisphere_correction_factor,
        coefficient_a1,
        coefficient_b1,
        coefficient_a2,
        coefficient_b2,
        "shaded_surface_height_m",
    )


def monthly_simple_side_fins_shadow_width_m(
    shaded_surface_width_m: float,
    side_fins_depth_m: float,
    side_fins_horizontal_distance_m: float,
    latitude_deg: float,
    solar_declination_deg: float,
    south_hemisphere_correction_factor: float,
    coefficient_a1: float,
    coefficient_b1: float,
    coefficient_a2: float,
    coefficient_b2: float,
) -> float:
    """
    Summary:
        Calculate the monthly simple side-fin shadow width using the Annex F empirical correlation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.5.1.2
        Annex: F
        Equation/Table: Equations F.8 and F.9; Tables A.47/B.47 coefficients
        Audit ID: ISO52016_EQ_F8_F9
        Normative status: normative

    Mathematical form:
        P1 = D/W and P2 = L/W; w = W * (1 - {1 + [(A1 + B1*c*(phi - delta))*P1 + (A2 + B2*c*(phi - delta))*P1*P2]}), then clamped to 0..W.

    Parameters:
        shaded_surface_width_m:
            Type: float
            Unit: m
            Meaning: Width of the shaded façade/window element.
            Valid range: > 0
            Source: geometry/input/schema
        side_fins_depth_m:
            Type: float
            Unit: m
            Meaning: Depth of the side fins or geometrically similar side objects.
            Valid range: >= 0
            Source: geometry/input/schema
        side_fins_horizontal_distance_m:
            Type: float
            Unit: m
            Meaning: Horizontal distance between façade element edge and side fins.
            Valid range: >= 0
            Source: geometry/input/schema
        latitude_deg:
            Type: float
            Unit: degrees
            Meaning: Latitude of the weather station.
            Valid range: -90 to 90 recommended
            Source: EPB M1-13 or explicit input
        solar_declination_deg:
            Type: float
            Unit: degrees
            Meaning: Monthly solar declination.
            Valid range: monthly declination range
            Source: Table 20 or explicit input
        south_hemisphere_correction_factor:
            Type: float
            Unit: dimensionless
            Meaning: Hemisphere correction; 1 for northern hemisphere, -1 for southern hemisphere.
            Valid range: -1 or 1
            Source: Annex F.3.5.1.2
        coefficient_a1:
            Type: float
            Unit: dimensionless
            Meaning: Empirical side-fin correlation coefficient A1.
            Valid range: explicit selected table value
            Source: Table A.47/B.47 or explicit input
        coefficient_b1:
            Type: float
            Unit: 1/degree
            Meaning: Empirical side-fin correlation coefficient B1.
            Valid range: explicit selected table value
            Source: Table A.47/B.47 or explicit input
        coefficient_a2:
            Type: float
            Unit: dimensionless
            Meaning: Empirical side-fin correlation coefficient A2.
            Valid range: explicit selected table value
            Source: Table A.47/B.47 or explicit input
        coefficient_b2:
            Type: float
            Unit: 1/degree
            Meaning: Empirical side-fin correlation coefficient B2.
            Valid range: explicit selected table value
            Source: Table A.47/B.47 or explicit input

    Returns:
        Type: float
        Unit: m
        Meaning: Monthly combined side-fin shadow width.

    Assumptions:
        - Side fins are treated as infinite-height fins or geometrically similar objects.
        - Coefficients are supplied explicitly; defaults are not selected silently.
        - The implemented form uses the dimensionally consistent normalized reading w = W * (1 - correlation bracket).

    Sign convention:
        - Positive width means shaded horizontal projection on the façade element.
        - Negative raw correlation results are set to zero.

    Unit convention:
        - Lengths are metres and angles are degrees.

    Applicability:
        - Valid for Annex F monthly simple side-fin correlation after coefficient selection.

    Limitations:
        - Does not split the combined width into right/left components; use Table F.1 lookup helper.
        - Does not derive orientation coefficients automatically unless paired with explicit table lookup.

    Raises:
        ValueError: If lengths or hemisphere factor are invalid.

    Examples:
        >>> round(monthly_simple_side_fins_shadow_width_m(2.0, 1.0, 0.4, 48.0, 23.0, 1, -1.175, 0.012, 0.860, -0.008), 6)
        0.743

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_monthly_simple_side_fins_shadow_width_equations_f8_f9
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return _monthly_simple_shadow_dimension_m(
        shaded_surface_width_m,
        side_fins_depth_m,
        side_fins_horizontal_distance_m,
        latitude_deg,
        solar_declination_deg,
        south_hemisphere_correction_factor,
        coefficient_a1,
        coefficient_b1,
        coefficient_a2,
        coefficient_b2,
        "shaded_surface_width_m",
    )


def get_table_b46_default_overhang_correlation_coefficients(orientation: str) -> dict[str, float]:
    """
    Summary:
        Return selected informative Table B.46 overhang correlation coefficients.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.5.1.2 and Annex B
        Annex: F
        Equation/Table: Table B.46
        Audit ID: ISO52016_TBL_B_46
        Normative status: informative default

    Mathematical form:
        Lookup of A1, B1, A2, B2 coefficients for the selected orientation group.

    Parameters:
        orientation:
            Type: str
            Unit: text
            Meaning: North-hemisphere orientation group.
            Valid range: S, SE-SW, E-W, NE-NW, N
            Source: explicit input

    Returns:
        Type: dict[str, float]
        Unit: mixed dimensionless and 1/degree coefficients
        Meaning: Coefficients A1, B1, A2, and B2 for the empirical overhang correlation.

    Assumptions:
        - The caller explicitly chooses the informative default coefficient table.

    Sign convention:
        - Orientation keys follow the stored north-hemisphere groups.

    Unit convention:
        - A coefficients are dimensionless; B coefficients multiply angular degrees.

    Applicability:
        - Valid for the included Table B.46 summer June-September default rows.

    Limitations:
        - Does not interpolate periods or include national replacements.

    Raises:
        KeyError: If the orientation key is unsupported.

    Examples:
        >>> get_table_b46_default_overhang_correlation_coefficients('S')['A1']
        -3.023

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_table_b46_b47_and_f1_lookups
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    table = get_annex_f_choice_and_default_tables()["table_b46"]["north_hemisphere"]
    return dict(table[orientation.upper()])


def get_table_b47_default_side_fin_correlation_coefficients(orientation: str) -> dict[str, float]:
    """
    Summary:
        Return selected informative Table B.47 side-fin correlation coefficients.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.5.1.2 and Annex B
        Annex: F
        Equation/Table: Table B.47
        Audit ID: ISO52016_TBL_B_47
        Normative status: informative default

    Mathematical form:
        Lookup of A1, B1, A2, B2 coefficients for the selected orientation group.

    Parameters:
        orientation:
            Type: str
            Unit: text
            Meaning: North-hemisphere orientation group.
            Valid range: S, SE-SW, E-W, NE-NW, N
            Source: explicit input

    Returns:
        Type: dict[str, float]
        Unit: mixed dimensionless and 1/degree coefficients
        Meaning: Coefficients A1, B1, A2, and B2 for the empirical side-fin correlation.

    Assumptions:
        - The caller explicitly chooses the informative default coefficient table.

    Sign convention:
        - Orientation keys follow the stored north-hemisphere groups.

    Unit convention:
        - A coefficients are dimensionless; B coefficients multiply angular degrees.

    Applicability:
        - Valid for the included Table B.47 summer June-September default rows.

    Limitations:
        - Does not interpolate periods or include national replacements.

    Raises:
        KeyError: If the orientation key is unsupported.

    Examples:
        >>> get_table_b47_default_side_fin_correlation_coefficients('S')['A1']
        -1.175

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_table_b46_b47_and_f1_lookups
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    table = get_annex_f_choice_and_default_tables()["table_b47"]["north_hemisphere"]
    return dict(table[orientation.upper()])


def table_f1_side_fin_shadow_width_split_m(total_side_fins_shadow_width_m: float, orientation: str, hemisphere: str = "north") -> dict[str, float]:
    """
    Summary:
        Split monthly total side-fin shadow width into right- and left-fin shadow widths using Table F.1.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.5.1.2
        Annex: F
        Equation/Table: Table F.1
        Audit ID: ISO52016_TBL_F_1
        Normative status: normative

    Mathematical form:
        Right and left widths are table fractions of the combined monthly side-fin shadow width.

    Parameters:
        total_side_fins_shadow_width_m:
            Type: float
            Unit: m
            Meaning: Combined monthly side-fin shadow width from Equation F.8.
            Valid range: >= 0
            Source: Equation F.8 or explicit input
        orientation:
            Type: str
            Unit: text
            Meaning: Compass orientation of the shaded element.
            Valid range: N, NE, E, SE, S, SW, W, NW
            Source: geometry/input/schema
        hemisphere:
            Type: str
            Unit: text
            Meaning: Hemisphere for orientation mapping.
            Valid range: north or south
            Source: explicit input

    Returns:
        Type: dict[str, float]
        Unit: m
        Meaning: Right- and left-fin shadow widths and their applied table fractions.

    Assumptions:
        - The combined width has already been calculated or explicitly supplied.
        - Orientation is mapped to the standard table rows.

    Sign convention:
        - Right and left refer to the façade-element convention used in Annex F.

    Unit convention:
        - Widths are metres; fractions are dimensionless.

    Applicability:
        - Valid for approximating separate monthly side-fin widths after Equation F.8.

    Limitations:
        - This is the table approximation for separate fins; it does not replace the combined Equation F.8 calculation.

    Raises:
        ValueError: If width, hemisphere, or orientation is invalid.

    Examples:
        >>> table_f1_side_fin_shadow_width_split_m(0.8, 'SE')['right_fin_shadow_width_m']
        0.6000000000000001

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_table_b46_b47_and_f1_lookups
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_non_negative(total_side_fins_shadow_width_m, "total_side_fins_shadow_width_m")
    hemisphere_key = hemisphere.lower()
    if hemisphere_key not in {"north", "south"}:
        raise ValueError("hemisphere must be 'north' or 'south'")
    orientation_key = orientation.upper()
    north_map = {
        "S": (0.5, 0.5),
        "N": (0.5, 0.5),
        "E": (1.0, 0.0),
        "NE": (1.0, 0.0),
        "W": (0.0, 1.0),
        "NW": (0.0, 1.0),
        "SE": (0.75, 0.25),
        "SW": (0.25, 0.75),
    }
    south_to_north_equivalent = {"N": "S", "S": "N", "W": "E", "SW": "NE", "E": "W", "SE": "NW", "NW": "SE", "NE": "SW"}
    if hemisphere_key == "south":
        orientation_key = south_to_north_equivalent.get(orientation_key, "")
    if orientation_key not in north_map:
        raise ValueError("unsupported orientation for Table F.1")
    right_fraction, left_fraction = north_map[orientation_key]
    return {
        "right_fraction": right_fraction,
        "left_fraction": left_fraction,
        "right_fin_shadow_width_m": total_side_fins_shadow_width_m * right_fraction,
        "left_fin_shadow_width_m": total_side_fins_shadow_width_m * left_fraction,
    }

def get_annex_f_choice_and_default_tables() -> dict[str, Any]:
    """
    Summary:
        Return stored Annex F method-choice and default metadata tables.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.1, F.3.3, F.3.5.1.2, F.3.5.2.2
        Annex: F
        Equation/Table: Tables A.25, B.25, A.26, B.26, A.45, B.45, A.46, B.46, A.47, B.47, A.48, B.48
        Audit ID: ISO52016_TABLE_ANNEX_F_METADATA
        Normative status: normative template and informative defaults

    Mathematical form:
        No equation is evaluated; JSON metadata are loaded from the package data folder.

    Parameters:
        None:
            Type: None
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: n/a
            Source: n/a

    Returns:
        Type: dict[str, Any]
        Unit: mixed metadata
        Meaning: Annex F method-choice and default metadata.

    Assumptions:
        - Metadata are manually extracted as short identifiers and values, not reproduced standard text.

    Sign convention:
        - Not applicable.

    Unit convention:
        - Units are included in metadata where relevant.

    Applicability:
        - Valid for documenting and explicitly selecting Annex F options in package examples.

    Limitations:
        - Metadata are not automatically applied to calculations unless the caller explicitly requests a table value.

    Raises:
        FileNotFoundError: If the metadata JSON file is missing.

    Examples:
        >>> 'table_b26' in get_annex_f_choice_and_default_tables()
        True

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_annex_f_metadata_and_b48_lookup
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))["tables"]


def get_table_b26_default_skyline_segments() -> dict[str, Any]:
    """
    Summary:
        Return informative Table B.26 default skyline-segmentation metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.3
        Annex: F
        Equation/Table: Table B.26
        Audit ID: ISO52016_TABLE_B26
        Normative status: informative default

    Mathematical form:
        No equation is evaluated; the stored default skyline-segmentation metadata are returned.

    Parameters:
        None:
            Type: None
            Unit: none
            Meaning: This function has no input parameters.
            Valid range: n/a
            Source: n/a

    Returns:
        Type: dict[str, Any]
        Unit: mixed metadata
        Meaning: Default number of skyline segments and fixed-width choice.

    Assumptions:
        - The caller explicitly chooses to inspect or use the informative default.

    Sign convention:
        - Not applicable.

    Unit convention:
        - Segment count is dimensionless.

    Applicability:
        - Valid for Annex F hourly skyline input metadata.

    Limitations:
        - Does not generate actual skyline segments.

    Raises:
        FileNotFoundError: If the metadata JSON file is missing.

    Examples:
        >>> get_table_b26_default_skyline_segments()['maximum_number_of_segments']
        15

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_annex_f_metadata_and_b48_lookup
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return get_annex_f_choice_and_default_tables()["table_b26"]


def get_table_b48_default_monthly_obstacle_parameters(period: str, orientation: str) -> dict[str, Any]:
    """
    Summary:
        Return selected informative Table B.48 monthly obstacle parameters for 40 degrees north latitude.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.3.1.2 and F.3.5.2.2
        Annex: F
        Equation/Table: Table B.48
        Audit ID: ISO52016_TABLE_B48
        Normative status: informative default

    Mathematical form:
        No equation is evaluated; selected tabulated sector weights, solar altitudes, and direct fraction are returned.

    Parameters:
        period:
            Type: str
            Unit: text
            Meaning: Period key; supported values are winter_october_may and summer_june_september.
            Valid range: supported period key
            Source: explicit input
        orientation:
            Type: str
            Unit: text
            Meaning: Orientation key such as S, SE, E, etc.
            Valid range: N, NE, E, SE, S, SW, W, NW
            Source: explicit input

    Returns:
        Type: dict[str, Any]
        Unit: mixed metadata
        Meaning: Table B.48 weights, solar altitudes, and direct solar fraction for the selected row.

    Assumptions:
        - The caller explicitly chooses to use the informative default for 40 degrees north latitude.

    Sign convention:
        - Orientation keys follow the table compass notation.

    Unit convention:
        - Solar altitude values are in degrees.
        - Weights and fractions are dimensionless.

    Applicability:
        - Valid only for the stored Table B.48 rows included in this package metadata.

    Limitations:
        - Does not interpolate by latitude or month.
        - Only the B.48a/B.48b 40 degrees north rows are included.

    Raises:
        KeyError: If period or orientation is unsupported.

    Examples:
        >>> get_table_b48_default_monthly_obstacle_parameters('summer_june_september', 'S')['direct_solar_fraction']
        0.5

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_annex_f_metadata_and_b48_lookup
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    data = get_annex_f_choice_and_default_tables()["table_b48"][period]["orientations"]
    return data[orientation.upper()]


def summarize_annex_f_solar_shading_reduction_factors_start(data: dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run selected Annex F solar-shading helper calculations from an explicit input dictionary.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: F.1 to F.4
        Annex: F
        Equation/Table: Equations F.1 to F.6 and F.10 to F.22; selected Annex F tables
        Audit ID: ISO52016_PROC_ANNEX_F_START_SUMMARY
        Normative status: implementation wrapper around selected normative helpers

    Mathematical form:
        Dispatches explicit inputs to selected Annex F helper functions and returns calculated factors without applying hidden defaults.

    Parameters:
        data:
            Type: dict[str, Any]
            Unit: mixed
            Meaning: Input blocks for selected Annex F helper calculations.
            Valid range: Keys are optional, but each provided block must contain required explicit fields.
            Source: schema/example/user input

    Returns:
        Type: dict[str, Any]
        Unit: mixed
        Meaning: Summary of selected Annex F helper results and metadata lookups.

    Assumptions:
        - Only explicitly supplied blocks are evaluated.
        - Table defaults are used only when the input explicitly asks for them.

    Sign convention:
        - Shaded dimensions reduce sunlit dimensions.
        - East-positive azimuth convention is used by angle-based helpers.

    Unit convention:
        - Lengths are in m, irradiance is in W/m2, and angles are in degrees.

    Applicability:
        - Valid for package-level prechecks of selected Annex F Method 1 calculations.

    Limitations:
        - Does not implement Method 2 direct-and-diffuse shading formulae.
        - Does not derive climate/solar values from EPB M1-13.
        - Does not derive climate/solar values from EPB M1-13.

    Raises:
        ValueError: If supplied calculation blocks contain invalid numeric values.
        KeyError: If supplied metadata lookup keys are unsupported.

    Examples:
        >>> summarize_annex_f_solar_shading_reduction_factors_start({'hourly_method1_factor': {'direct_shading_reduction_factor': 0.5, 'direct_solar_irradiance_w_m2': 600, 'diffuse_solar_irradiance_w_m2': 200}})['hourly_method1_factor']['shading_reduction_factor']
        0.625

    Tests:
        Unit tests:
            - tests/test_annex_f_shading.py::test_summarize_annex_f_solar_shading_reduction_factors_start
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    result: dict[str, Any] = {}
    if "hourly_method1_factor" in data:
        block = data["hourly_method1_factor"]
        result["hourly_method1_factor"] = {
            "shading_reduction_factor": hourly_obstacle_shading_reduction_factor_method1(
                block["direct_shading_reduction_factor"],
                block["direct_solar_irradiance_w_m2"],
                block["diffuse_solar_irradiance_w_m2"],
            )
        }
    if "monthly_method1_factor" in data:
        block = data["monthly_method1_factor"]
        result["monthly_method1_factor"] = {
            "shading_reduction_factor": monthly_obstacle_shading_reduction_factor_method1(
                block["direct_shading_reduction_factor"], block["direct_solar_fraction"]
            )
        }
    if "view_field_check" in data:
        block = data["view_field_check"]
        outside = is_surface_outside_solar_beam_view(
            block["surface_orientation_deg"],
            block["solar_azimuth_deg"],
            block["surface_tilt_deg"],
            block["solar_altitude_deg"],
        )
        result["view_field_check"] = {"outside_solar_beam_view": outside, "direct_shading_factor": 0.0 if outside else 1.0}
    if "simple_hourly_geometry" in data:
        block = data["simple_hourly_geometry"]
        geometry_result: dict[str, Any] = {}
        if "overhang" in block:
            ovh = block["overhang"]
            geometry_result["overhang_shadow_height_m"] = simple_overhang_shadow_height_hourly_m(
                ovh["overhang_depth_m"],
                ovh["vertical_distance_to_overhang_m"],
                block["solar_altitude_deg"],
                block["solar_azimuth_deg"],
                block["surface_orientation_deg"],
            )
        if "right_fin" in block:
            fin = block["right_fin"]
            geometry_result["right_fin_shadow_width_m"] = simple_right_fin_shadow_width_hourly_m(
                fin["fin_depth_m"],
                fin["horizontal_distance_to_fin_m"],
                block["solar_azimuth_deg"],
                block["surface_orientation_deg"],
            )
        if "left_fin" in block:
            fin = block["left_fin"]
            geometry_result["left_fin_shadow_width_m"] = simple_left_fin_shadow_width_hourly_m(
                fin["fin_depth_m"],
                fin["horizontal_distance_to_fin_m"],
                block["solar_azimuth_deg"],
                block["surface_orientation_deg"],
            )
        result["simple_hourly_geometry"] = geometry_result
    if "monthly_simple_overhang" in data:
        block = data["monthly_simple_overhang"]
        if block.get("use_table_b46_defaults"):
            coeffs = get_table_b46_default_overhang_correlation_coefficients(block["orientation"])
        else:
            coeffs = block["coefficients"]
        result["monthly_simple_overhang"] = {
            "shadow_height_m": monthly_simple_overhang_shadow_height_m(
                block["shaded_surface_height_m"],
                block["overhang_depth_m"],
                block["vertical_distance_to_overhang_m"],
                block["latitude_deg"],
                block["solar_declination_deg"],
                block["south_hemisphere_correction_factor"],
                coeffs["A1"],
                coeffs["B1"],
                coeffs["A2"],
                coeffs["B2"],
            ),
            "coefficients": coeffs,
        }
    if "monthly_simple_side_fins" in data:
        block = data["monthly_simple_side_fins"]
        if block.get("use_table_b47_defaults"):
            coeffs = get_table_b47_default_side_fin_correlation_coefficients(block["orientation"])
        else:
            coeffs = block["coefficients"]
        width_m = monthly_simple_side_fins_shadow_width_m(
            block["shaded_surface_width_m"],
            block["side_fins_depth_m"],
            block["side_fins_horizontal_distance_m"],
            block["latitude_deg"],
            block["solar_declination_deg"],
            block["south_hemisphere_correction_factor"],
            coeffs["A1"],
            coeffs["B1"],
            coeffs["A2"],
            coeffs["B2"],
        )
        result["monthly_simple_side_fins"] = {
            "combined_shadow_width_m": width_m,
            "coefficients": coeffs,
        }
        if block.get("split_using_table_f1"):
            result["monthly_simple_side_fins"]["table_f1_split"] = table_f1_side_fin_shadow_width_split_m(
                width_m,
                block["orientation"],
                block.get("hemisphere", "north"),
            )
    if "detailed_hourly_geometry" in data:
        block = data["detailed_hourly_geometry"]
        detailed_result: dict[str, Any] = {}
        if "obstacle" in block:
            obst = block["obstacle"]
            detailed_result["obstacle_shadow_height_m"] = detailed_obstacle_shadow_height_hourly_m(
                obst["obstacle_height_m"],
                block["shaded_surface_base_height_m"],
                obst["horizontal_distance_to_obstacle_m"],
                block["solar_altitude_deg"],
            )
        if "overhang" in block:
            ovh = block["overhang"]
            detailed_result["overhang_shadow_height_m"] = detailed_overhang_shadow_height_hourly_m(
                block["shaded_surface_height_m"],
                block["shaded_surface_base_height_m"],
                ovh["overhang_lowest_height_m"],
                ovh["horizontal_distance_to_overhang_m"],
                block["solar_altitude_deg"],
            )
        result["detailed_hourly_geometry"] = detailed_result
    if "aggregate_direct_factor" in data:
        block = data["aggregate_direct_factor"]
        result["aggregate_direct_factor"] = aggregate_direct_shading_reduction_factor(
            block["shaded_surface_height_m"],
            block["shaded_surface_width_m"],
            block.get("obstacle_shadow_heights_m"),
            block.get("overhang_shadow_heights_m"),
            block.get("right_fin_shadow_widths_m"),
            block.get("left_fin_shadow_widths_m"),
        )
    if "table_b48_lookup" in data:
        block = data["table_b48_lookup"]
        result["table_b48_lookup"] = get_table_b48_default_monthly_obstacle_parameters(block["period"], block["orientation"])
    if data.get("include_metadata", False):
        result["metadata"] = get_annex_f_choice_and_default_tables()
    result["status"] = "annex_f_selected_method1_helpers_completed_method2_reference_only"
    return result
