"""Hourly solar-gain helpers for ISO 52016-1 Clause 6.5.13."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6513_hourly_solar_gains.json"


def _as_float(value: float, name: str) -> float:
    try:
        return float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc


def _as_non_negative_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _as_fraction(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0 or number > 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def load_hourly_solar_gains_metadata() -> dict[str, Any]:
    """
    Summary:
        Load traceability metadata for Clause 6.5.13 hourly solar-gain helpers.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.13
        Annex: None
        Equation/Table: Equations (67), (68), (69), and (70); Tables A.18, A.19, B.18, and B.19
        Audit ID: ISO52016_CLAUSE_6513_METADATA
        Normative status: normative equations with Annex A/B input metadata

    Mathematical form:
        Read-only metadata lookup; no solar-gain calculation is performed.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package data file

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata
        Meaning: Metadata describing implemented Clause 6.5.13 helper equations and input dependencies.

    Assumptions:
        - The package data file is distributed with the generated package.
        - Metadata are short traceability descriptions and do not reproduce copyrighted standard text.

    Sign convention:
        - Metadata only; no heat-flow sign convention is applied.

    Unit convention:
        - Units are stored as strings in the metadata file.

    Applicability:
        - Applies to audit/reporting uses of the v0.35 Clause 6.5.13 helper layer.

    Limitations:
        - Does not validate completeness against the full standard.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is not valid JSON.

    Examples:
        >>> load_hourly_solar_gains_metadata()["clause"]
        '6.5.13'

    Tests:
        Unit tests:
            - tests/test_hourly_solar_gains.py::test_metadata_loads
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))


def overall_solar_heat_gains_without_unconditioned_zones_67_w(
    direct_solar_heat_gains_conditioned_zone_w: float,
) -> float:
    """
    Summary:
        Return hourly solar heat gains into a thermally conditioned zone without adjacent internal unconditioned-zone attribution.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.13.1
        Annex: None
        Equation/Table: Equation (67)
        Audit ID: ISO52016_EQ_67
        Normative status: normative

    Mathematical form:
        Φ_sol,ztc,t = Φ_sol,dir,ztc,t.

    Parameters:
        direct_solar_heat_gains_conditioned_zone_w:
            Type: float
            Unit: W
            Meaning: Direct solar heat gains inside the thermally conditioned zone at the hourly interval.
            Valid range: value greater than or equal to zero
            Source: Clause 6.5.13.2 / Equation (69), explicit input, or upstream transparent-element calculation

    Returns:
        Type: float
        Unit: W
        Meaning: Overall hourly solar heat gains into the thermally conditioned zone.

    Assumptions:
        - No adjacent internal thermally unconditioned-zone solar gains are attributed.
        - Direct solar gains have already been calculated or explicitly supplied.

    Sign convention:
        - Positive values add solar heat to the zone.

    Unit convention:
        - Solar heat-flow rates are W.

    Applicability:
        - Applies to the hourly method for thermally conditioned zones without adjacent internal unconditioned-zone attribution.

    Limitations:
        - Does not calculate solar irradiance on tilted surfaces.
        - Does not calculate dynamic shading or transparent-element optical properties.

    Raises:
        ValueError: If the input is non-numeric or negative.

    Examples:
        >>> overall_solar_heat_gains_without_unconditioned_zones_67_w(125.0)
        125.0

    Tests:
        Unit tests:
            - tests/test_hourly_solar_gains.py::test_equation_67_without_adjacent_unconditioned_zone
            - tests/test_hourly_solar_gains.py::test_equation_67_rejects_negative_gain
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return _as_non_negative_float(
        direct_solar_heat_gains_conditioned_zone_w,
        "direct_solar_heat_gains_conditioned_zone_w",
    )


def overall_solar_heat_gains_with_unconditioned_zones_68_w(
    direct_solar_heat_gains_conditioned_zone_w: float,
    adjacent_unconditioned_zone_solar_gains: list[dict[str, float]],
) -> float:
    """
    Summary:
        Calculate hourly solar heat gains into a conditioned zone with attributed adjacent internal unconditioned-zone solar gains.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.13.1
        Annex: None
        Equation/Table: Equation (68)
        Audit ID: ISO52016_EQ_68
        Normative status: normative

    Mathematical form:
        Φ_sol,ztc,t = Φ_sol,dir,ztc,t + Σ[(1 - b_ztu,m) · F_ztc,ztu,m · Φ_sol,dir,ztu,t].

    Parameters:
        direct_solar_heat_gains_conditioned_zone_w:
            Type: float
            Unit: W
            Meaning: Direct solar heat gains inside the thermally conditioned zone at the hourly interval.
            Valid range: value greater than or equal to zero
            Source: Clause 6.5.13.2 / Equation (69), explicit input, or upstream transparent-element calculation
        adjacent_unconditioned_zone_solar_gains:
            Type: list[dict[str, float]]
            Unit: mixed W and dimensionless factors
            Meaning: Per-unconditioned-zone terms with adjustment_factor_b, distribution_factor, and direct_solar_heat_gains_w.
            Valid range: adjustment_factor_b in [0, 1], distribution_factor in [0, 1], direct_solar_heat_gains_w greater than or equal to zero
            Source: Clause 6.4.5 for b and F; Clause 6.5.13.2 or Annex E.3 for direct unconditioned-zone solar gains

    Returns:
        Type: float
        Unit: W
        Meaning: Overall hourly solar heat gains into the thermally conditioned zone.

    Assumptions:
        - Adjacent unconditioned-zone terms are already limited to Method 2 internal thermally unconditioned zones.
        - Adjustment and distribution factors are explicitly supplied and are not inferred here.

    Sign convention:
        - Positive values add solar heat to the conditioned zone.

    Unit convention:
        - Heat-flow rates are W; b and F factors are dimensionless.

    Applicability:
        - Applies to hourly solar gains for thermally conditioned zones with adjacent internal thermally unconditioned zones.

    Limitations:
        - Does not calculate b_ztu,m or F_ztc,ztu,m.
        - Does not classify adjacent thermally unconditioned zones as internal or external type.

    Raises:
        ValueError: If input structure, factors, or heat-gain values are invalid.

    Examples:
        >>> overall_solar_heat_gains_with_unconditioned_zones_68_w(100.0, [{"adjustment_factor_b": 0.4, "distribution_factor": 0.5, "direct_solar_heat_gains_w": 20.0}])
        106.0

    Tests:
        Unit tests:
            - tests/test_hourly_solar_gains.py::test_equation_68_with_adjacent_unconditioned_zone
            - tests/test_hourly_solar_gains.py::test_equation_68_zero_distribution_boundary
            - tests/test_hourly_solar_gains.py::test_equation_68_rejects_invalid_factors
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    total = _as_non_negative_float(
        direct_solar_heat_gains_conditioned_zone_w,
        "direct_solar_heat_gains_conditioned_zone_w",
    )
    if not isinstance(adjacent_unconditioned_zone_solar_gains, list):
        raise ValueError("adjacent_unconditioned_zone_solar_gains must be a list")
    for index, item in enumerate(adjacent_unconditioned_zone_solar_gains):
        if not isinstance(item, dict):
            raise ValueError(f"adjacent_unconditioned_zone_solar_gains[{index}] must be an object")
        for key in ["adjustment_factor_b", "distribution_factor", "direct_solar_heat_gains_w"]:
            if key not in item:
                raise ValueError(f"adjacent_unconditioned_zone_solar_gains[{index}] missing {key}")
        adjustment_factor_b = _as_fraction(item["adjustment_factor_b"], f"adjacent_unconditioned_zone_solar_gains[{index}].adjustment_factor_b")
        distribution_factor = _as_fraction(item["distribution_factor"], f"adjacent_unconditioned_zone_solar_gains[{index}].distribution_factor")
        direct_gain_w = _as_non_negative_float(item["direct_solar_heat_gains_w"], f"adjacent_unconditioned_zone_solar_gains[{index}].direct_solar_heat_gains_w")
        total += (1.0 - adjustment_factor_b) * distribution_factor * direct_gain_w
    return total


def direct_solar_heat_gains_windows_69_w(windows: list[dict[str, float]]) -> float:
    """
    Summary:
        Calculate direct hourly solar gains into a thermal zone from transparent building elements.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.13.2
        Annex: None
        Equation/Table: Equation (69)
        Audit ID: ISO52016_EQ_69
        Normative status: normative

    Mathematical form:
        Φ_sol,dir,zt,t = Σ[g_gl,wi,t · (I_sol,dif,wi,t + I_sol,dir,wi,t · F_sh,obst,wi,t) · A_wi · (1 - F_fr,wi)].

    Parameters:
        windows:
            Type: list[dict[str, float]]
            Unit: mixed W/m², m², and dimensionless factors
            Meaning: Window terms containing g_value, diffuse_irradiance_w_m2, direct_irradiance_w_m2, obstacle_shading_factor, area_m2, and frame_area_fraction.
            Valid range: g, obstacle_shading_factor, and frame_area_fraction in [0, 1]; irradiances and area greater than or equal to zero
            Source: Clause 6.5.13.2 with upstream Annex E/F/M1-13 inputs

    Returns:
        Type: float
        Unit: W
        Meaning: Direct hourly solar heat gains into the thermal zone from the supplied transparent elements.

    Assumptions:
        - Irradiances are already evaluated on the corresponding element plane.
        - Shading factors and transparent-element g-values are already calculated or explicitly supplied.

    Sign convention:
        - Positive values add solar heat to the zone.

    Unit convention:
        - Irradiance is W/m², area is m², and the result is W.

    Applicability:
        - Applies to hourly solar gains through transparent building elements in Clause 6.5.13.2.

    Limitations:
        - Does not calculate solar position, tilted-plane irradiance, shading reduction factors, or g-values.
        - Opaque solar absorption is not included in Equation (69).

    Raises:
        ValueError: If window input structure or values are invalid.

    Examples:
        >>> direct_solar_heat_gains_windows_69_w([{"g_value": 0.6, "diffuse_irradiance_w_m2": 100.0, "direct_irradiance_w_m2": 400.0, "obstacle_shading_factor": 0.5, "area_m2": 2.0, "frame_area_fraction": 0.25}])
        270.0

    Tests:
        Unit tests:
            - tests/test_hourly_solar_gains.py::test_equation_69_direct_window_solar_gains
            - tests/test_hourly_solar_gains.py::test_equation_69_zero_area_boundary
            - tests/test_hourly_solar_gains.py::test_equation_69_rejects_invalid_fraction
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(windows, list):
        raise ValueError("windows must be a list")
    total = 0.0
    required = [
        "g_value",
        "diffuse_irradiance_w_m2",
        "direct_irradiance_w_m2",
        "obstacle_shading_factor",
        "area_m2",
        "frame_area_fraction",
    ]
    for index, window in enumerate(windows):
        if not isinstance(window, dict):
            raise ValueError(f"windows[{index}] must be an object")
        for key in required:
            if key not in window:
                raise ValueError(f"windows[{index}] missing {key}")
        g_value = _as_fraction(window["g_value"], f"windows[{index}].g_value")
        diffuse_w_m2 = _as_non_negative_float(window["diffuse_irradiance_w_m2"], f"windows[{index}].diffuse_irradiance_w_m2")
        direct_w_m2 = _as_non_negative_float(window["direct_irradiance_w_m2"], f"windows[{index}].direct_irradiance_w_m2")
        shading_factor = _as_fraction(window["obstacle_shading_factor"], f"windows[{index}].obstacle_shading_factor")
        area_m2 = _as_non_negative_float(window["area_m2"], f"windows[{index}].area_m2")
        frame_fraction = _as_fraction(window["frame_area_fraction"], f"windows[{index}].frame_area_fraction")
        total += g_value * (diffuse_w_m2 + direct_w_m2 * shading_factor) * area_m2 * (1.0 - frame_fraction)
    return total


def sky_radiation_heat_flow_density_70_w_m2(
    view_factor_to_sky: float,
    external_radiative_surface_heat_transfer_coefficient_w_m2k: float,
    sky_air_temperature_difference_k: float,
) -> float:
    """
    Summary:
        Calculate the extra hourly thermal-radiation heat-flow density to the sky for an external element.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.13.3
        Annex: None
        Equation/Table: Equation (70); Tables A.18, A.19, B.18, and B.19
        Audit ID: ISO52016_EQ_70
        Normative status: normative equation with Annex A/B inputs

    Mathematical form:
        Φ_sky,eli,t = F_sky,eli · h_re,eli · Δθ_sky,t.

    Parameters:
        view_factor_to_sky:
            Type: float
            Unit: dimensionless
            Meaning: View factor from the external element to the sky.
            Valid range: 0 to 1
            Source: Table A.18 or explicit input; Table B.18 provides informative defaults
        external_radiative_surface_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: External radiative surface heat-transfer coefficient.
            Valid range: value greater than or equal to zero
            Source: Clause 6.5.8 or explicit input
        sky_air_temperature_difference_k:
            Type: float
            Unit: K
            Meaning: Difference between apparent sky temperature and outdoor air temperature as used by the equation sign convention.
            Valid range: any numeric value; informative Table B.19 values are positive loss-equivalent differences
            Source: Table A.19 or explicit input; Table B.19 provides informative defaults

    Returns:
        Type: float
        Unit: W/m²
        Meaning: Extra heat-flow density due to thermal radiation to the sky.

    Assumptions:
        - The sky-air temperature difference is supplied with the sign convention intended for Equation (70).
        - The result is a heat-flow density, matching the variable definition in Clause 6.5.13.3.

    Sign convention:
        - Positive values represent additional heat loss from the external element to the sky.
        - Negative values would represent an opposite heat-flow direction if explicitly supplied.

    Unit convention:
        - h_re is W/(m²·K), Δθ is K, and the result is W/m².

    Applicability:
        - Applies to external building elements in hourly thermal-radiation-to-sky calculations.

    Limitations:
        - Does not calculate h_re or apparent sky temperature.
        - Does not multiply by element area.

    Raises:
        ValueError: If the view factor, coefficient, or temperature difference is invalid.

    Examples:
        >>> sky_radiation_heat_flow_density_70_w_m2(0.5, 5.0, 11.0)
        27.5

    Tests:
        Unit tests:
            - tests/test_hourly_solar_gains.py::test_equation_70_sky_radiation_heat_flow_density
            - tests/test_hourly_solar_gains.py::test_equation_70_zero_view_factor_boundary
            - tests/test_hourly_solar_gains.py::test_equation_70_rejects_invalid_view_factor
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    view_factor = _as_fraction(view_factor_to_sky, "view_factor_to_sky")
    coefficient = _as_non_negative_float(
        external_radiative_surface_heat_transfer_coefficient_w_m2k,
        "external_radiative_surface_heat_transfer_coefficient_w_m2k",
    )
    delta_k = _as_float(sky_air_temperature_difference_k, "sky_air_temperature_difference_k")
    return view_factor * coefficient * delta_k


def get_hourly_solar_gain_choice_tables() -> dict[str, Any]:
    """
    Summary:
        Return Annex A/B metadata tables used by the Clause 6.5.13 sky-radiation helper.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.13.3
        Annex: A and B
        Equation/Table: Tables A.18, A.19, B.18, and B.19
        Audit ID: ISO52016_TBL_A_18_A_19_B_18_B_19
        Normative status: Annex A normative templates and Annex B informative defaults

    Mathematical form:
        Metadata lookup for view factor to sky and sky-air temperature-difference choices.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package data file

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata
        Meaning: Annex A/B choice/default metadata for Clause 6.5.13.3.

    Assumptions:
        - Metadata are stored in the distributed package data file.
        - Annex B values are not applied silently by calculation helpers.

    Sign convention:
        - Metadata only; no heat-flow sign convention is applied.

    Unit convention:
        - Table units are stored as strings in the metadata.

    Applicability:
        - Applies to reporting and explicit user selection of Clause 6.5.13.3 inputs.

    Limitations:
        - Does not choose values for the user.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        KeyError: If the expected table metadata are absent.

    Examples:
        >>> "table_b18" in get_hourly_solar_gain_choice_tables()
        True

    Tests:
        Unit tests:
            - tests/test_hourly_solar_gains.py::test_get_hourly_solar_gain_choice_tables
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return load_hourly_solar_gains_metadata()["tables"]


def get_table_b18_default_view_factors_to_sky() -> dict[str, float]:
    """
    Summary:
        Return informative Table B.18 default view factors to the sky.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.13.3
        Annex: B
        Equation/Table: Table B.18
        Audit ID: ISO52016_TBL_B_18
        Normative status: informative default

    Mathematical form:
        Metadata lookup: unshaded horizontal roof and unshaded vertical wall view factors.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package data file

    Returns:
        Type: dict[str, float]
        Unit: dimensionless
        Meaning: Informative Table B.18 default view factors to the sky.

    Assumptions:
        - Returned defaults are used only when explicitly selected by the caller.
        - Comma decimal values from the source table are stored as Python floats.

    Sign convention:
        - Not applicable; view factors are dimensionless geometry factors.

    Unit convention:
        - View factors are dimensionless.

    Applicability:
        - Applies to unshaded horizontal roofs and unshaded vertical walls only, as labelled in Table B.18.

    Limitations:
        - Does not cover obstructed sky-view situations or national alternatives.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        KeyError: If Table B.18 metadata are absent.

    Examples:
        >>> get_table_b18_default_view_factors_to_sky()["unshaded_vertical_wall"]
        0.5

    Tests:
        Unit tests:
            - tests/test_hourly_solar_gains.py::test_table_b18_defaults
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return dict(load_hourly_solar_gains_metadata()["tables"]["table_b18"]["defaults"])


def get_table_b19_default_sky_air_temperature_differences_k() -> dict[str, float]:
    """
    Summary:
        Return informative Table B.19 default sky-air temperature differences by climatic region.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.13.3
        Annex: B
        Equation/Table: Table B.19
        Audit ID: ISO52016_TBL_B_19
        Normative status: informative default

    Mathematical form:
        Metadata lookup: fixed sky-air temperature-difference values by climatic region.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package data file

    Returns:
        Type: dict[str, float]
        Unit: K
        Meaning: Informative Table B.19 fixed sky-air temperature differences.

    Assumptions:
        - Returned defaults are used only when explicitly selected by the caller.
        - Climatic region selection is not inferred.

    Sign convention:
        - Positive values are loss-equivalent differences for Equation (70).

    Unit convention:
        - Temperature differences are K.

    Applicability:
        - Applies to the climatic-region labels listed in Table B.19.

    Limitations:
        - Does not derive climatic region from location or weather data.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        KeyError: If Table B.19 metadata are absent.

    Examples:
        >>> get_table_b19_default_sky_air_temperature_differences_k()["intermediate_zones"]
        11.0

    Tests:
        Unit tests:
            - tests/test_hourly_solar_gains.py::test_table_b19_defaults
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return dict(load_hourly_solar_gains_metadata()["tables"]["table_b19"]["defaults_k"])


def summarize_hourly_solar_gains_6_5_13(input_data: dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run a Clause 6.5.13 hourly solar-gain precheck from explicit window, adjacent-zone, and sky-radiation inputs.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.13
        Annex: None
        Equation/Table: Equations (67), (68), (69), and (70)
        Audit ID: ISO52016_CLAUSE_6513_PRECHECK
        Normative status: implementation wrapper around normative helper equations

    Mathematical form:
        Calculate Equation (69), select Equation (67) or (68), and optionally calculate Equation (70).

    Parameters:
        input_data:
            Type: dict[str, Any]
            Unit: mixed
            Meaning: Explicit hourly solar-gain input block with windows, optional adjacent unconditioned-zone terms, and optional sky-radiation input.
            Valid range: Must contain windows or direct_solar_heat_gains_conditioned_zone_w; optional factors must satisfy their helper-function ranges.
            Source: user input, schema, or upstream audited helper modules

    Returns:
        Type: dict[str, Any]
        Unit: mixed
        Meaning: Precheck result with direct solar gains, selected overall-gain equation, optional sky-radiation heat-flow density, and implementation notes.

    Assumptions:
        - Solar irradiance on the element plane is explicitly supplied.
        - Shading factors, g-values, frame fractions, and adjacent-zone factors are explicit inputs.

    Sign convention:
        - Positive solar-gain values add heat to the zone.
        - Positive sky-radiation heat-flow density represents additional heat loss from the external element to the sky.

    Unit convention:
        - Solar gains are W.
        - Sky-radiation heat-flow density is W/m².

    Applicability:
        - Applies to the v0.35 hourly solar-gain helper/precheck layer.

    Limitations:
        - Does not calculate solar position, tilted-plane irradiance, shading factors, or optical properties.
        - Does not assemble the full hourly matrix system.

    Raises:
        ValueError: If required input keys are missing or invalid.

    Examples:
        >>> result = summarize_hourly_solar_gains_6_5_13({"windows": [{"g_value": 0.6, "diffuse_irradiance_w_m2": 100.0, "direct_irradiance_w_m2": 400.0, "obstacle_shading_factor": 0.5, "area_m2": 2.0, "frame_area_fraction": 0.25}]})
        >>> result["direct_solar_heat_gains_conditioned_zone_w"]
        270.0

    Tests:
        Unit tests:
            - tests/test_hourly_solar_gains.py::test_summarize_without_adjacent_zones
            - tests/test_hourly_solar_gains.py::test_summarize_with_adjacent_zones_and_sky_radiation
            - tests/test_hourly_solar_gains.py::test_summarize_requires_direct_gain_or_windows
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(input_data, dict):
        raise ValueError("input_data must be an object")

    if "direct_solar_heat_gains_conditioned_zone_w" in input_data:
        direct_conditioned_w = _as_non_negative_float(
            input_data["direct_solar_heat_gains_conditioned_zone_w"],
            "direct_solar_heat_gains_conditioned_zone_w",
        )
        direct_source = "explicit_input"
    elif "windows" in input_data:
        direct_conditioned_w = direct_solar_heat_gains_windows_69_w(input_data["windows"])
        direct_source = "equation_69_windows"
    else:
        raise ValueError("input_data must include windows or direct_solar_heat_gains_conditioned_zone_w")

    adjacent_terms = input_data.get("adjacent_unconditioned_zone_solar_gains", [])
    if adjacent_terms:
        overall_w = overall_solar_heat_gains_with_unconditioned_zones_68_w(direct_conditioned_w, adjacent_terms)
        selected_equation = "68"
    else:
        overall_w = overall_solar_heat_gains_without_unconditioned_zones_67_w(direct_conditioned_w)
        selected_equation = "67"

    sky_result = None
    if "sky_radiation" in input_data and input_data["sky_radiation"] is not None:
        sky = input_data["sky_radiation"]
        if not isinstance(sky, dict):
            raise ValueError("sky_radiation must be an object when provided")
        for key in [
            "view_factor_to_sky",
            "external_radiative_surface_heat_transfer_coefficient_w_m2k",
            "sky_air_temperature_difference_k",
        ]:
            if key not in sky:
                raise ValueError(f"sky_radiation missing {key}")
        sky_result = sky_radiation_heat_flow_density_70_w_m2(
            sky["view_factor_to_sky"],
            sky["external_radiative_surface_heat_transfer_coefficient_w_m2k"],
            sky["sky_air_temperature_difference_k"],
        )

    return {
        "clause": "6.5.13",
        "direct_solar_heat_gains_conditioned_zone_w": direct_conditioned_w,
        "direct_solar_gain_source": direct_source,
        "selected_overall_gain_equation": selected_equation,
        "overall_solar_heat_gains_w": overall_w,
        "sky_radiation_heat_flow_density_w_m2": sky_result,
        "implemented_equations": ["67", "68", "69", "70"],
        "not_a_full_hourly_solver": True,
        "external_dependencies": [
            "Annex E transparent-element g-values",
            "Annex F shading reduction factors",
            "EPB M1-13 tilted-plane solar irradiance and sky temperature inputs",
        ],
    }
