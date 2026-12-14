"""Annex E window and sunspace helper functions for ISO 52016-1.

This module implements the first traceable subset of Annex E: window frame/glazing
area helpers, total solar energy transmittance correction helpers, and thermally
unconditioned-zone solar-gain helpers. The module does not implement Annex F
shading, Annex G dynamic transparent-element control, ISO 15099 optical routing,
ISO 52022-3 shading-product calculations, or special-element procedures.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "annex_e_windows_and_special_elements_start.json"


def _require_non_negative(value: float, name: str) -> None:
    if value < 0:
        raise ValueError(f"{name} must be non-negative")


def _require_fraction(value: float, name: str) -> None:
    if not 0 <= value <= 1:
        raise ValueError(f"{name} must be between 0 and 1")


def window_frame_area_fraction(glazed_area_m2: float, window_area_m2: float) -> float:
    """
    Summary:
        Calculate the frame area fraction of a window from glazed area and total window area.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: E.2.1
        Annex: E
        Equation/Table: Equation E.1
        Audit ID: ISO52016_EQ_E1
        Normative status: normative

    Mathematical form:
        F_fr = 1 - A_gl / A_w.

    Parameters:
        glazed_area_m2:
            Type: float
            Unit: m2
            Meaning: Glazed area of the window element.
            Valid range: 0 <= glazed_area_m2 <= window_area_m2
            Source: standard/input/schema
        window_area_m2:
            Type: float
            Unit: m2
            Meaning: Total window area; projected area for protruded components.
            Valid range: > 0
            Source: standard/input/schema

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Frame area fraction of the window.

    Assumptions:
        - The supplied areas are geometrically consistent.
        - No default frame fraction is applied.

    Sign convention:
        - Areas are positive; the returned fraction is positive for valid inputs.

    Unit convention:
        - Input areas are in m2.
        - The returned fraction is dimensionless.

    Applicability:
        - Valid for Annex E.2.1 Method A when the glazed area is known.

    Limitations:
        - Does not calculate window geometry from product catalogues.
        - Does not apply national or Annex B defaults silently.

    Raises:
        ValueError: If window_area_m2 is not positive, if glazed_area_m2 is negative, or if glazed_area_m2 exceeds window_area_m2.

    Examples:
        >>> window_frame_area_fraction(7.5, 10.0)
        0.25

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_window_frame_area_fraction_equation_e1
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_non_negative(glazed_area_m2, "glazed_area_m2")
    if window_area_m2 <= 0:
        raise ValueError("window_area_m2 must be positive")
    if glazed_area_m2 > window_area_m2:
        raise ValueError("glazed_area_m2 must not exceed window_area_m2")
    return 1.0 - glazed_area_m2 / window_area_m2


def window_glazed_area_from_frame_fraction_m2(frame_area_fraction: float, window_area_m2: float) -> float:
    """
    Summary:
        Calculate glazed area from total window area and a fixed frame area fraction.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: E.2.1
        Annex: E
        Equation/Table: Equation E.2
        Audit ID: ISO52016_EQ_E2
        Normative status: normative

    Mathematical form:
        A_gl = (1 - F_fr) * A_w.

    Parameters:
        frame_area_fraction:
            Type: float
            Unit: dimensionless
            Meaning: Frame area fraction of the window.
            Valid range: 0 to 1
            Source: standard/input/schema/Table A.21/Table A.42 or explicit input
        window_area_m2:
            Type: float
            Unit: m2
            Meaning: Total window area; projected area for protruded components.
            Valid range: >= 0
            Source: standard/input/schema

    Returns:
        Type: float
        Unit: m2
        Meaning: Glazed area of the window element.

    Assumptions:
        - The frame fraction is explicitly supplied by the caller.
        - The same choice for all windows is handled outside this single-window helper.

    Sign convention:
        - Areas are positive.

    Unit convention:
        - Input and return areas are in m2.

    Applicability:
        - Valid for Annex E.2.1 Method B when a frame area fraction is selected explicitly.

    Limitations:
        - Does not decide whether Method A or Method B is allowed for a project.
        - Does not apply Annex B frame-fraction defaults silently.

    Raises:
        ValueError: If frame_area_fraction is outside 0..1 or window_area_m2 is negative.

    Examples:
        >>> window_glazed_area_from_frame_fraction_m2(0.25, 10.0)
        7.5

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_window_glazed_area_from_frame_fraction_equation_e2
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_fraction(frame_area_fraction, "frame_area_fraction")
    _require_non_negative(window_area_m2, "window_area_m2")
    return (1.0 - frame_area_fraction) * window_area_m2


def corrected_g_value_non_scattering(correction_factor_fw: float, normal_incidence_g_value: float) -> float:
    """
    Summary:
        Calculate corrected total solar energy transmittance for non-scattering glazing.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: E.2.2.1
        Annex: E
        Equation/Table: Equation E.3
        Audit ID: ISO52016_EQ_E3
        Normative status: normative

    Mathematical form:
        g_gl = F_w * g_gl,n.

    Parameters:
        correction_factor_fw:
            Type: float
            Unit: dimensionless
            Meaning: Correction factor for non-scattering glazing.
            Valid range: 0 to 1
            Source: Table A.22/Table A.43 or explicit input
        normal_incidence_g_value:
            Type: float
            Unit: dimensionless
            Meaning: Solar energy transmittance for radiation perpendicular to the glazing.
            Valid range: 0 to 1
            Source: ISO 9050/Table A.22/Table A.43 or explicit input

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Total solar energy transmittance corrected for angle of incidence.

    Assumptions:
        - The glazing is non-scattering.
        - The correction factor is explicitly supplied or explicitly selected from metadata.

    Sign convention:
        - Transmittance and correction factors are non-negative fractions.

    Unit convention:
        - All values are dimensionless fractions.

    Applicability:
        - Valid for Annex E.2.2.1 non-scattering glazing treatment.

    Limitations:
        - Does not calculate g_gl,n according to ISO 9050.
        - Does not apply Annex B defaults silently.

    Raises:
        ValueError: If either input is outside 0..1.

    Examples:
        >>> corrected_g_value_non_scattering(0.9, 0.75)
        0.675

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_corrected_g_value_non_scattering_equation_e3
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_fraction(correction_factor_fw, "correction_factor_fw")
    _require_fraction(normal_incidence_g_value, "normal_incidence_g_value")
    return correction_factor_fw * normal_incidence_g_value


def corrected_g_value_scattering_or_blinds(weighting_factor: float, altitude_g_value: float, diffuse_g_value: float) -> float:
    """
    Summary:
        Calculate effective total solar energy transmittance for scattering glazing or blinds by weighted summation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: E.2.2.1
        Annex: E
        Equation/Table: Equation E.4
        Audit ID: ISO52016_EQ_E4
        Normative status: normative

    Mathematical form:
        g_gl = a_gl * g_gl,alt + (1 - a_gl) * g_gl,dif.

    Parameters:
        weighting_factor:
            Type: float
            Unit: dimensionless
            Meaning: Weighting factor representative of position, climate, and season.
            Valid range: 0 to 1
            Source: Table A.22/Table A.43 or explicit input
        altitude_g_value:
            Type: float
            Unit: dimensionless
            Meaning: Solar energy transmittance for a representative altitude angle.
            Valid range: 0 to 1
            Source: ISO 15099 or explicit input
        diffuse_g_value:
            Type: float
            Unit: dimensionless
            Meaning: Solar energy transmittance for isotropic diffuse solar radiation.
            Valid range: 0 to 1
            Source: ISO 15099 or explicit input

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Effective total solar energy transmittance of the glazing.

    Assumptions:
        - The second term combines diffuse sky and ground-reflected radiation as in the standard simplification.
        - Input optical properties are already calculated by the relevant optical method.

    Sign convention:
        - Transmittance values are non-negative fractions.

    Unit convention:
        - All values are dimensionless fractions.

    Applicability:
        - Valid for Annex E.2.2.1 scattering glazing or blinds when altitude and diffuse g-values are supplied.

    Limitations:
        - Does not calculate ISO 15099 optical properties.
        - Does not calculate slat angle or dynamic blind operation.

    Raises:
        ValueError: If any input fraction is outside 0..1.

    Examples:
        >>> corrected_g_value_scattering_or_blinds(0.75, 0.45, 0.30)
        0.4125

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_corrected_g_value_scattering_or_blinds_equation_e4
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_fraction(weighting_factor, "weighting_factor")
    _require_fraction(altitude_g_value, "altitude_g_value")
    _require_fraction(diffuse_g_value, "diffuse_g_value")
    return weighting_factor * altitude_g_value + (1.0 - weighting_factor) * diffuse_g_value


def solar_reduction_factor_external_partition(effective_g_value: float, frame_area_fraction: float) -> float:
    """
    Summary:
        Calculate the reduction factor for solar radiation through an external partition of a thermally unconditioned zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: E.3.2.1 and E.3.2.2
        Annex: E
        Equation/Table: Equations E.5 and E.7
        Audit ID: ISO52016_EQ_E5_E7
        Normative status: normative

    Mathematical form:
        F_sol,ue = g_gl,ue * (1 - F_fr,ue).

    Parameters:
        effective_g_value:
            Type: float
            Unit: dimensionless
            Meaning: Effective total solar energy transmittance of the external partition glazing.
            Valid range: 0 to 1
            Source: Annex E.2.2 or explicit input
        frame_area_fraction:
            Type: float
            Unit: dimensionless
            Meaning: Frame/opaque fraction of the external partition.
            Valid range: 0 to 1
            Source: Annex E.2.1 or explicit input

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Reduction factor for solar radiation through the external partition.

    Assumptions:
        - The same algebra applies to the hourly and monthly formulations.
        - The effective g-value already includes any required time-averaging or shading-control treatment.

    Sign convention:
        - Reduction factors are non-negative fractions.

    Unit convention:
        - All values are dimensionless fractions.

    Applicability:
        - Valid for Annex E.3.2 sunspace/atrium thermally unconditioned-zone helper calculations.

    Limitations:
        - Does not calculate g-values, frame fractions, or shading operation.

    Raises:
        ValueError: If either fraction is outside 0..1.

    Examples:
        >>> solar_reduction_factor_external_partition(0.6, 0.25)
        0.44999999999999996

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_solar_reduction_factor_external_partition_equations_e5_e7
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_fraction(effective_g_value, "effective_g_value")
    _require_fraction(frame_area_fraction, "frame_area_fraction")
    return effective_g_value * (1.0 - frame_area_fraction)


def hourly_solar_gain_unconditioned_zone_w(reduction_factor: float, opaque_surfaces: list[dict[str, float]]) -> float:
    """
    Summary:
        Calculate hourly solar heat gain inside a thermally unconditioned zone through its external partition.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: E.3.2.1
        Annex: E
        Equation/Table: Equation E.6
        Audit ID: ISO52016_EQ_E6
        Normative status: normative

    Mathematical form:
        Phi_sol,ztu = F_sol,ue * sum_j(alpha_sol,j * A_j * (I_dif,j + I_dir,j * F_sh,obst,j)).

    Parameters:
        reduction_factor:
            Type: float
            Unit: dimensionless
            Meaning: Reduction factor through the external partition of the thermally unconditioned zone.
            Valid range: 0 to 1
            Source: Annex E.3.2.1 Equation E.5 or explicit input
        opaque_surfaces:
            Type: list[dict[str, float]]
            Unit: mixed
            Meaning: Opaque absorbing surfaces with keys solar_absorption_coefficient, area_m2, diffuse_solar_irradiance_w_m2, direct_solar_irradiance_w_m2, and external_obstacle_shading_reduction_factor.
            Valid range: Non-negative areas/irradiances and fractions in 0..1
            Source: standard/input/schema/Annex F/M1-13 upstream values

    Returns:
        Type: float
        Unit: W
        Meaning: Solar heat gain inside the thermally unconditioned zone for the hour.

    Assumptions:
        - Absorbing surfaces are represented by the supplied list.
        - Annex F shading factors and M1-13 irradiance values are already supplied.

    Sign convention:
        - Positive gain means heat gain into the thermally unconditioned zone.

    Unit convention:
        - Irradiance is W/m2, area is m2, result is W.

    Applicability:
        - Valid for Annex E.3.2.1 hourly helper use.

    Limitations:
        - Does not implement Annex F shading calculations.
        - Does not implement the full hourly thermal balance.

    Raises:
        ValueError: If required keys are missing or values are outside valid ranges.

    Examples:
        >>> hourly_solar_gain_unconditioned_zone_w(0.5, [{'solar_absorption_coefficient': 0.6, 'area_m2': 20.0, 'diffuse_solar_irradiance_w_m2': 100.0, 'direct_solar_irradiance_w_m2': 200.0, 'external_obstacle_shading_reduction_factor': 0.8}])
        1560.0

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_hourly_solar_gain_unconditioned_zone_equation_e6
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_fraction(reduction_factor, "reduction_factor")
    total_w = 0.0
    required = {"solar_absorption_coefficient", "area_m2", "diffuse_solar_irradiance_w_m2", "direct_solar_irradiance_w_m2", "external_obstacle_shading_reduction_factor"}
    for idx, surface in enumerate(opaque_surfaces):
        missing = required - set(surface)
        if missing:
            raise ValueError(f"opaque_surfaces[{idx}] missing keys: {sorted(missing)}")
        alpha = float(surface["solar_absorption_coefficient"])
        area = float(surface["area_m2"])
        diffuse = float(surface["diffuse_solar_irradiance_w_m2"])
        direct = float(surface["direct_solar_irradiance_w_m2"])
        shading = float(surface["external_obstacle_shading_reduction_factor"])
        _require_fraction(alpha, f"opaque_surfaces[{idx}].solar_absorption_coefficient")
        _require_non_negative(area, f"opaque_surfaces[{idx}].area_m2")
        _require_non_negative(diffuse, f"opaque_surfaces[{idx}].diffuse_solar_irradiance_w_m2")
        _require_non_negative(direct, f"opaque_surfaces[{idx}].direct_solar_irradiance_w_m2")
        _require_fraction(shading, f"opaque_surfaces[{idx}].external_obstacle_shading_reduction_factor")
        total_w += alpha * area * (diffuse + direct * shading)
    return reduction_factor * total_w


def monthly_solar_gain_unconditioned_zone_kwh(reduction_factor: float, external_obstacle_shading_reduction_factor: float, opaque_surfaces: list[dict[str, float]]) -> float:
    """
    Summary:
        Calculate monthly solar heat gain inside a thermally unconditioned zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: E.3.2.2
        Annex: E
        Equation/Table: Equation E.8
        Audit ID: ISO52016_EQ_E8
        Normative status: normative

    Mathematical form:
        Q_H/C,sol,ztu = F_sol,ue * F_sh,obst,ztu * sum_j(alpha_sol,j * A_j * H_sol,j,m).

    Parameters:
        reduction_factor:
            Type: float
            Unit: dimensionless
            Meaning: Reduction factor through the external partition of the thermally unconditioned zone.
            Valid range: 0 to 1
            Source: Annex E.3.2.2 Equation E.7 or explicit input
        external_obstacle_shading_reduction_factor:
            Type: float
            Unit: dimensionless
            Meaning: Monthly shading reduction factor for external obstacles.
            Valid range: 0 to 1
            Source: Annex F or explicit input
        opaque_surfaces:
            Type: list[dict[str, float]]
            Unit: mixed
            Meaning: Opaque absorbing surfaces with keys solar_absorption_coefficient, area_m2, and solar_irradiation_kwh_m2.
            Valid range: Non-negative areas/irradiation and fractions in 0..1
            Source: standard/input/schema/M1-13 upstream values

    Returns:
        Type: float
        Unit: kWh
        Meaning: Monthly solar heat gain inside the thermally unconditioned zone.

    Assumptions:
        - The monthly irradiation values are already on the relevant surface plane.
        - The same procedure is used for heating and cooling modes with mode-specific input values.

    Sign convention:
        - Positive gain means heat gain into the thermally unconditioned zone.

    Unit convention:
        - Solar irradiation is kWh/m2, area is m2, result is kWh.

    Applicability:
        - Valid for Annex E.3.2.2 monthly helper use.

    Limitations:
        - Does not implement Annex F shading calculations or M1-13 solar preprocessing.

    Raises:
        ValueError: If required keys are missing or values are outside valid ranges.

    Examples:
        >>> monthly_solar_gain_unconditioned_zone_kwh(0.5, 0.8, [{'solar_absorption_coefficient': 0.6, 'area_m2': 20.0, 'solar_irradiation_kwh_m2': 100.0}])
        480.0

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_monthly_solar_gain_unconditioned_zone_equation_e8
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_fraction(reduction_factor, "reduction_factor")
    _require_fraction(external_obstacle_shading_reduction_factor, "external_obstacle_shading_reduction_factor")
    total_kwh = 0.0
    required = {"solar_absorption_coefficient", "area_m2", "solar_irradiation_kwh_m2"}
    for idx, surface in enumerate(opaque_surfaces):
        missing = required - set(surface)
        if missing:
            raise ValueError(f"opaque_surfaces[{idx}] missing keys: {sorted(missing)}")
        alpha = float(surface["solar_absorption_coefficient"])
        area = float(surface["area_m2"])
        irradiation = float(surface["solar_irradiation_kwh_m2"])
        _require_fraction(alpha, f"opaque_surfaces[{idx}].solar_absorption_coefficient")
        _require_non_negative(area, f"opaque_surfaces[{idx}].area_m2")
        _require_non_negative(irradiation, f"opaque_surfaces[{idx}].solar_irradiation_kwh_m2")
        total_kwh += alpha * area * irradiation
    return reduction_factor * external_obstacle_shading_reduction_factor * total_kwh


def gain_overestimation_reduction_factor_external_unconditioned_single(adjustment_factor: float, heat_transfer_conditioned_to_unconditioned_w_k: float, heating_setpoint_temperature_c: float, external_air_temperature_c: float, duration_h: float, internal_gains_kwh: float, solar_gains_kwh: float) -> float:
    """
    Summary:
        Calculate the monthly reduction factor to avoid overestimation of gains for one adjacent conditioned zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: E.3.3
        Annex: E
        Equation/Table: Equation E.9
        Audit ID: ISO52016_EQ_E9
        Normative status: normative

    Mathematical form:
        f_gn,max = b_ztu * H_ztc,ztu * (theta_int,set,H - theta_e,a) * 0.001 * t_m / (Q_H,int,ztu + Q_H,sol,ztu).

    Parameters:
        adjustment_factor:
            Type: float
            Unit: dimensionless
            Meaning: Adjustment factor for the adjacent thermally unconditioned zone.
            Valid range: 0 to 1
            Source: Clause 6.4.5 or explicit input
        heat_transfer_conditioned_to_unconditioned_w_k:
            Type: float
            Unit: W/K
            Meaning: Heat-transfer coefficient between the conditioned and unconditioned zone.
            Valid range: >= 0
            Source: Clause 6.4.5 or explicit input
        heating_setpoint_temperature_c:
            Type: float
            Unit: degC
            Meaning: Heating set-point temperature of the adjacent thermally conditioned zone.
            Valid range: explicit project range
            Source: Clause 6.6.11 or explicit input
        external_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Monthly mean external air temperature.
            Valid range: explicit climate range
            Source: EPB M1-13 or explicit input
        duration_h:
            Type: float
            Unit: h
            Meaning: Duration of the month.
            Valid range: > 0
            Source: EPB M1-13 or explicit input
        internal_gains_kwh:
            Type: float
            Unit: kWh
            Meaning: Internal heat gains in the external thermally unconditioned zone for heating mode.
            Valid range: >= 0
            Source: Clause 6.6.7.2 or explicit input
        solar_gains_kwh:
            Type: float
            Unit: kWh
            Meaning: Solar gains in the external thermally unconditioned zone for heating mode.
            Valid range: >= 0
            Source: Clause 6.6.8.2/Annex E.3 or explicit input

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Reduction factor to avoid overestimating gains from the external thermally unconditioned zone.

    Assumptions:
        - The caller supplies external-type thermally unconditioned-zone inputs.
        - The formula result is returned directly; no unmentioned clipping is applied.

    Sign convention:
        - Positive numerator corresponds to heat transfer from the conditioned zone to the external environment via the unconditioned zone.

    Unit convention:
        - W/K multiplied by K and h is converted to kWh using 0.001.

    Applicability:
        - Valid for Annex E.3.3 monthly method, single adjacent thermally conditioned zone.

    Limitations:
        - Does not calculate b_ztu or heat-transfer coefficients.
        - Does not silently clamp the factor to 0..1.

    Raises:
        ValueError: If denominator gains are not positive or if non-negative inputs are invalid.

    Examples:
        >>> gain_overestimation_reduction_factor_external_unconditioned_single(0.5, 10.0, 20.0, 0.0, 744.0, 50.0, 50.0)
        0.744

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_gain_overestimation_reduction_factor_single_equation_e9
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_fraction(adjustment_factor, "adjustment_factor")
    _require_non_negative(heat_transfer_conditioned_to_unconditioned_w_k, "heat_transfer_conditioned_to_unconditioned_w_k")
    if duration_h <= 0:
        raise ValueError("duration_h must be positive")
    _require_non_negative(internal_gains_kwh, "internal_gains_kwh")
    _require_non_negative(solar_gains_kwh, "solar_gains_kwh")
    denominator_kwh = internal_gains_kwh + solar_gains_kwh
    if denominator_kwh <= 0:
        raise ValueError("internal_gains_kwh + solar_gains_kwh must be positive")
    numerator_kwh = adjustment_factor * heat_transfer_conditioned_to_unconditioned_w_k * (heating_setpoint_temperature_c - external_air_temperature_c) * 0.001 * duration_h
    return numerator_kwh / denominator_kwh


def gain_overestimation_reduction_factor_external_unconditioned_multiple(adjustment_factor: float, adjacent_zone_terms: list[dict[str, float]], external_air_temperature_c: float, duration_h: float, internal_gains_kwh: float, solar_gains_kwh: float) -> float:
    """
    Summary:
        Calculate the monthly gain-overestimation reduction factor for multiple adjacent conditioned zones.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: E.3.3
        Annex: E
        Equation/Table: Equation E.10
        Audit ID: ISO52016_EQ_E10
        Normative status: normative

    Mathematical form:
        f_gn,max = b_ztu * sum_ztc(H_ztc,ztu * (theta_int,set,H,ztc - theta_e,a)) * 0.001 * t_m / (Q_H,int,ztu + Q_H,sol,ztu).

    Parameters:
        adjustment_factor:
            Type: float
            Unit: dimensionless
            Meaning: Adjustment factor for the adjacent thermally unconditioned zone.
            Valid range: 0 to 1
            Source: Clause 6.4.5 or explicit input
        adjacent_zone_terms:
            Type: list[dict[str, float]]
            Unit: mixed
            Meaning: Adjacent zones with keys heat_transfer_conditioned_to_unconditioned_w_k and heating_setpoint_temperature_c.
            Valid range: Non-negative heat-transfer coefficients
            Source: Clause 6.4.5/6.6.11 or explicit input
        external_air_temperature_c:
            Type: float
            Unit: degC
            Meaning: Monthly mean external air temperature.
            Valid range: explicit climate range
            Source: EPB M1-13 or explicit input
        duration_h:
            Type: float
            Unit: h
            Meaning: Duration of the month.
            Valid range: > 0
            Source: EPB M1-13 or explicit input
        internal_gains_kwh:
            Type: float
            Unit: kWh
            Meaning: Internal heat gains in the external thermally unconditioned zone for heating mode.
            Valid range: >= 0
            Source: Clause 6.6.7.2 or explicit input
        solar_gains_kwh:
            Type: float
            Unit: kWh
            Meaning: Solar gains in the external thermally unconditioned zone for heating mode.
            Valid range: >= 0
            Source: Clause 6.6.8.2/Annex E.3 or explicit input

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Reduction factor to avoid overestimating gains from the external thermally unconditioned zone.

    Assumptions:
        - The caller supplies the relevant adjacent-zone terms explicitly.
        - The formula result is returned directly; no unmentioned clipping is applied.

    Sign convention:
        - Positive numerator corresponds to heat transfer from adjacent conditioned zones toward the external environment via the unconditioned zone.

    Unit convention:
        - W/K multiplied by K and h is converted to kWh using 0.001.

    Applicability:
        - Valid for Annex E.3.3 monthly method, multiple adjacent thermally conditioned zones.

    Limitations:
        - Does not calculate distribution factors or set-point temperatures.
        - Does not silently clamp the factor to 0..1.

    Raises:
        ValueError: If adjacent_zone_terms is empty, if denominator gains are not positive, or if non-negative inputs are invalid.

    Examples:
        >>> gain_overestimation_reduction_factor_external_unconditioned_multiple(0.5, [{'heat_transfer_conditioned_to_unconditioned_w_k': 10.0, 'heating_setpoint_temperature_c': 20.0}], 0.0, 744.0, 50.0, 50.0)
        0.744

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_gain_overestimation_reduction_factor_multiple_equation_e10
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    _require_fraction(adjustment_factor, "adjustment_factor")
    if duration_h <= 0:
        raise ValueError("duration_h must be positive")
    _require_non_negative(internal_gains_kwh, "internal_gains_kwh")
    _require_non_negative(solar_gains_kwh, "solar_gains_kwh")
    denominator_kwh = internal_gains_kwh + solar_gains_kwh
    if denominator_kwh <= 0:
        raise ValueError("internal_gains_kwh + solar_gains_kwh must be positive")
    if not adjacent_zone_terms:
        raise ValueError("adjacent_zone_terms must not be empty")
    weighted_w = 0.0
    required = {"heat_transfer_conditioned_to_unconditioned_w_k", "heating_setpoint_temperature_c"}
    for idx, term in enumerate(adjacent_zone_terms):
        missing = required - set(term)
        if missing:
            raise ValueError(f"adjacent_zone_terms[{idx}] missing keys: {sorted(missing)}")
        heat_transfer = float(term["heat_transfer_conditioned_to_unconditioned_w_k"])
        _require_non_negative(heat_transfer, f"adjacent_zone_terms[{idx}].heat_transfer_conditioned_to_unconditioned_w_k")
        weighted_w += heat_transfer * (float(term["heating_setpoint_temperature_c"]) - external_air_temperature_c)
    numerator_kwh = adjustment_factor * weighted_w * 0.001 * duration_h
    return numerator_kwh / denominator_kwh


def gain_overestimation_reduction_factor_internal_unconditioned() -> float:
    """
    Summary:
        Return the monthly gain-overestimation reduction factor for an internal thermally unconditioned zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: E.3.3
        Annex: E
        Equation/Table: Equation E.11
        Audit ID: ISO52016_EQ_E11
        Normative status: normative

    Mathematical form:
        f_gn,max = 1.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: No inputs are required by Equation E.11.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Reduction factor for internal thermally unconditioned zones.

    Assumptions:
        - The thermally unconditioned zone is the internal type described in Clause 6.4.5.

    Sign convention:
        - Positive factor means gains are passed without the external-zone overestimation reduction.

    Unit convention:
        - The result is dimensionless.

    Applicability:
        - Valid for Annex E.3.3 monthly method, internal thermally unconditioned zones.

    Limitations:
        - Does not decide whether a zone is internal or external type.

    Raises:
        RuntimeError: Never raised; no input validation is required.

    Examples:
        >>> gain_overestimation_reduction_factor_internal_unconditioned()
        1.0

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_internal_unconditioned_gain_reduction_factor_equation_e11
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return 1.0


def conservative_sunspace_monthly_solar_gains_kwh() -> dict[str, float | str]:
    """
    Summary:
        Return the conservative monthly-method approximation for sunspace additional solar gains.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: E.3.4
        Annex: E
        Equation/Table: Conservative approximation procedure
        Audit ID: ISO52016_PROC_E34_CONSERVATIVE_APPROXIMATION
        Normative status: normative optional procedure

    Mathematical form:
        For the conservative monthly approximation, additional indirect solar gains through the sunspace are set to zero.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: No numerical inputs are required.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, float | str]
        Unit: mixed
        Meaning: Heating and cooling additional sunspace solar gains set to zero with a traceability note.

    Assumptions:
        - The caller intentionally selects the conservative approximation.

    Sign convention:
        - Zero means no additional indirect gain is attributed via the sunspace.

    Unit convention:
        - Gains are returned in kWh.

    Applicability:
        - Valid only for the Annex E.3.4 monthly conservative approximation.

    Limitations:
        - This is conservative and does not calculate the more detailed Annex E.3.2 sunspace gains.

    Raises:
        RuntimeError: Never raised; no input validation is required.

    Examples:
        >>> conservative_sunspace_monthly_solar_gains_kwh()['heating_additional_solar_gain_kwh']
        0.0

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_conservative_sunspace_approximation_procedure_e34
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "heating_additional_solar_gain_kwh": 0.0,
        "cooling_additional_solar_gain_kwh": 0.0,
        "status": "annex_e_3_4_conservative_approximation_selected_sunspace_indirect_gains_set_to_zero",
    }


def get_annex_e_choice_and_default_tables() -> dict[str, Any]:
    """
    Summary:
        Return normalized Annex E table metadata and selected informative default values implemented as package data.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: E.2.1 and E.2.2.1 with Annex A/B table references
        Annex: E, A, B
        Equation/Table: Tables A.21, A.22, A.42, A.43, B.21, B.22, B.42, B.43
        Audit ID: ISO52016_TBL_A21_A22_A42_A43_B21_B22_B42_B43
        Normative status: normative template and informative default metadata

    Mathematical form:
        Table lookup only; no thermal equation is evaluated.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: No input parameters are required.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, Any]
        Unit: mixed
        Meaning: Annex E table metadata and selected default values stored in JSON.

    Assumptions:
        - Only short normalized metadata and selected numerical defaults are stored.
        - Copyrighted table formatting and extended text are not reproduced.

    Sign convention:
        - Not applicable to metadata lookup.

    Unit convention:
        - Units are stored as text in the returned metadata.

    Applicability:
        - Valid for user-facing traceability and explicit default selection in Annex E helper calculations.

    Limitations:
        - Does not include every possible product category or national choice.
        - Does not apply any default value to calculations automatically.

    Raises:
        FileNotFoundError: If the Annex E data file is missing.
        json.JSONDecodeError: If the Annex E data file is invalid JSON.

    Examples:
        >>> get_annex_e_choice_and_default_tables()['table_b42']['fixed_frame_fraction']
        0.25

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_annex_e_choice_table_metadata_and_defaults
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))


def get_table_b42_default_frame_fraction() -> float:
    """
    Summary:
        Return the informative default fixed frame fraction from Table B.42 as explicit lookup data.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: E.2.1
        Annex: B/E
        Equation/Table: Table B.42
        Audit ID: ISO52016_TBL_B42
        Normative status: informative default

    Mathematical form:
        Table lookup only; returns F_fr.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: No input parameters are required.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: float
        Unit: dimensionless
        Meaning: Informative default fixed frame area fraction.

    Assumptions:
        - The caller explicitly requests this informative default.

    Sign convention:
        - The returned value is a positive fraction.

    Unit convention:
        - The returned value is dimensionless.

    Applicability:
        - Valid only where the user explicitly chooses the Table B.42 informative default.

    Limitations:
        - This function does not decide if Method B is applicable.

    Raises:
        FileNotFoundError: If the Annex E data file is missing.

    Examples:
        >>> get_table_b42_default_frame_fraction()
        0.25

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_annex_e_choice_table_metadata_and_defaults
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return float(get_annex_e_choice_and_default_tables()["table_b42"]["fixed_frame_fraction"])


def get_table_b43_default_g_value_parameters() -> dict[str, Any]:
    """
    Summary:
        Return selected informative default g-value parameters from Table B.43 as explicit lookup data.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: E.2.2.1
        Annex: B/E
        Equation/Table: Table B.43
        Audit ID: ISO52016_TBL_B43
        Normative status: informative default

    Mathematical form:
        Table lookup only; returns F_w, a_g, representative altitude angle, and selected default normal-incidence g-values.

    Parameters:
        None:
            Type: none
            Unit: none
            Meaning: No input parameters are required.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, Any]
        Unit: mixed
        Meaning: Informative default correction/weighting factors and selected glazing normal-incidence g-values.

    Assumptions:
        - The caller explicitly requests these informative defaults.

    Sign convention:
        - Fractions are non-negative.

    Unit convention:
        - Correction factors and g-values are dimensionless; altitude angle is in degrees.

    Applicability:
        - Valid only where the user explicitly chooses the Table B.43 informative defaults.

    Limitations:
        - Does not calculate product-specific optical properties.
        - Does not include solar-protection-device product calculations from ISO 52022-3.

    Raises:
        FileNotFoundError: If the Annex E data file is missing.

    Examples:
        >>> get_table_b43_default_g_value_parameters()['correction_factor_fw']
        0.9

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_annex_e_choice_table_metadata_and_defaults
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return dict(get_annex_e_choice_and_default_tables()["table_b43"])


def summarize_annex_e_windows_and_special_elements_start(input_data: dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run selected Annex E window and thermally unconditioned-zone helper calculations from explicit input data.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Annex E start package wrapper
        Annex: E
        Equation/Table: Equations E.1-E.11 and Annex E.3.4 procedure where input blocks are provided
        Audit ID: ISO52016_PROC_ANNEX_E_START_SUMMARY
        Normative status: implementation wrapper, not a separate standard equation

    Mathematical form:
        Dispatches explicit input blocks to audited Annex E helper functions and returns calculated sub-results.

    Parameters:
        input_data:
            Type: dict[str, Any]
            Unit: mixed
            Meaning: Input blocks for window area, g-value, unconditioned-zone solar-gain, reduction-factor, and conservative-approximation helpers.
            Valid range: Only keys documented in examples/minimal_case_example.json for annex_e_windows_special_elements_start.
            Source: user input/schema

    Returns:
        Type: dict[str, Any]
        Unit: mixed
        Meaning: Calculated Annex E helper sub-results and explicit status metadata.

    Assumptions:
        - Every upstream value is explicitly supplied or explicitly selected from metadata.
        - Missing input blocks are skipped rather than guessed.

    Sign convention:
        - Positive solar gains are heat gains into the receiving zone.

    Unit convention:
        - Hourly gains use W; monthly gains use kWh; areas use m2.

    Applicability:
        - Valid as a package precheck for selected Annex E helper calculations.

    Limitations:
        - Does not implement Annex F, Annex G, ISO 15099, ISO 52022-3, or special-element calculations.
        - Does not run a full monthly or hourly building thermal balance.

    Raises:
        ValueError: If provided input blocks contain invalid values.

    Examples:
        >>> summarize_annex_e_windows_and_special_elements_start({'window_area_method_a': {'glazed_area_m2': 7.5, 'window_area_m2': 10.0}})['window_area_method_a']['frame_area_fraction']
        0.25

    Tests:
        Unit tests:
            - tests/test_annex_e_windows.py::test_summarize_annex_e_windows_and_special_elements_start
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    result: dict[str, Any] = {
        "status": "annex_e_selected_helpers_calculated_no_full_annex_e_special_element_or_dynamic_shading_model",
        "implemented_scope": ["E.1", "E.2", "E.3", "E.4", "E.5/E.7", "E.6", "E.8", "E.9", "E.10", "E.11", "E.3.4"],
    }
    if "window_area_method_a" in input_data:
        block = input_data["window_area_method_a"]
        result["window_area_method_a"] = {
            "frame_area_fraction": window_frame_area_fraction(float(block["glazed_area_m2"]), float(block["window_area_m2"])),
            "audit_id": "ISO52016_EQ_E1",
        }
    if "window_area_method_b" in input_data:
        block = input_data["window_area_method_b"]
        frame_fraction = get_table_b42_default_frame_fraction() if block.get("use_table_b42_default_frame_fraction") else float(block["frame_area_fraction"])
        result["window_area_method_b"] = {
            "frame_area_fraction": frame_fraction,
            "glazed_area_m2": window_glazed_area_from_frame_fraction_m2(frame_fraction, float(block["window_area_m2"])),
            "audit_id": "ISO52016_EQ_E2",
        }
    if "g_value_non_scattering" in input_data:
        block = input_data["g_value_non_scattering"]
        if block.get("use_table_b43_default_correction_factor"):
            fw = float(get_table_b43_default_g_value_parameters()["correction_factor_fw"])
        else:
            fw = float(block["correction_factor_fw"])
        result["g_value_non_scattering"] = {
            "correction_factor_fw": fw,
            "corrected_g_value": corrected_g_value_non_scattering(fw, float(block["normal_incidence_g_value"])),
            "audit_id": "ISO52016_EQ_E3",
        }
    if "g_value_scattering_or_blinds" in input_data:
        block = input_data["g_value_scattering_or_blinds"]
        if block.get("use_table_b43_default_weighting_factor"):
            weighting = float(get_table_b43_default_g_value_parameters()["weighting_factor_ag"])
        else:
            weighting = float(block["weighting_factor"])
        result["g_value_scattering_or_blinds"] = {
            "weighting_factor": weighting,
            "corrected_g_value": corrected_g_value_scattering_or_blinds(weighting, float(block["altitude_g_value"]), float(block["diffuse_g_value"])),
            "audit_id": "ISO52016_EQ_E4",
        }
    if "solar_reduction_factor_external_partition" in input_data:
        block = input_data["solar_reduction_factor_external_partition"]
        result["solar_reduction_factor_external_partition"] = {
            "reduction_factor": solar_reduction_factor_external_partition(float(block["effective_g_value"]), float(block["frame_area_fraction"])),
            "audit_id": "ISO52016_EQ_E5_E7",
        }
    if "hourly_unconditioned_zone_solar_gain" in input_data:
        block = input_data["hourly_unconditioned_zone_solar_gain"]
        result["hourly_unconditioned_zone_solar_gain"] = {
            "solar_gain_w": hourly_solar_gain_unconditioned_zone_w(float(block["reduction_factor"]), block.get("opaque_surfaces", [])),
            "audit_id": "ISO52016_EQ_E6",
        }
    if "monthly_unconditioned_zone_solar_gain" in input_data:
        block = input_data["monthly_unconditioned_zone_solar_gain"]
        result["monthly_unconditioned_zone_solar_gain"] = {
            "solar_gain_kwh": monthly_solar_gain_unconditioned_zone_kwh(float(block["reduction_factor"]), float(block["external_obstacle_shading_reduction_factor"]), block.get("opaque_surfaces", [])),
            "audit_id": "ISO52016_EQ_E8",
        }
    if "gain_overestimation_single" in input_data:
        block = input_data["gain_overestimation_single"]
        result["gain_overestimation_single"] = {
            "reduction_factor": gain_overestimation_reduction_factor_external_unconditioned_single(
                float(block["adjustment_factor"]),
                float(block["heat_transfer_conditioned_to_unconditioned_w_k"]),
                float(block["heating_setpoint_temperature_c"]),
                float(block["external_air_temperature_c"]),
                float(block["duration_h"]),
                float(block["internal_gains_kwh"]),
                float(block["solar_gains_kwh"]),
            ),
            "audit_id": "ISO52016_EQ_E9",
        }
    if "gain_overestimation_multiple" in input_data:
        block = input_data["gain_overestimation_multiple"]
        result["gain_overestimation_multiple"] = {
            "reduction_factor": gain_overestimation_reduction_factor_external_unconditioned_multiple(
                float(block["adjustment_factor"]),
                block.get("adjacent_zone_terms", []),
                float(block["external_air_temperature_c"]),
                float(block["duration_h"]),
                float(block["internal_gains_kwh"]),
                float(block["solar_gains_kwh"]),
            ),
            "audit_id": "ISO52016_EQ_E10",
        }
    if input_data.get("include_internal_unconditioned_gain_reduction_factor"):
        result["gain_overestimation_internal_unconditioned"] = {
            "reduction_factor": gain_overestimation_reduction_factor_internal_unconditioned(),
            "audit_id": "ISO52016_EQ_E11",
        }
    if input_data.get("include_conservative_sunspace_approximation"):
        result["conservative_sunspace_approximation"] = conservative_sunspace_monthly_solar_gains_kwh()
    return result
