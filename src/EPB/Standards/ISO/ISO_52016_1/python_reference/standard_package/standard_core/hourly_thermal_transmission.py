"""Hourly thermal-transmission property helpers for ISO 52016-1 Clause 6.5.8.

The functions in this module convert explicit upstream thermal-transmission
properties into the quantities needed by the Clause 6.5 hourly node model.
External product/property routes remain explicit dependencies; this module does
not calculate U-values from material layers or product standards.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Iterable, Sequence

VERTICAL_INTERNAL_SURFACE_RESISTANCE_M2K_W = 0.13
VERTICAL_EXTERNAL_SURFACE_RESISTANCE_M2K_W = 0.04


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause658_hourly_thermal_transmission_properties.json"


def _as_float(value: float, name: str) -> float:
    try:
        return float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc


def _as_positive_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number <= 0.0:
        raise ValueError(f"{name} must be greater than zero")
    return number


def _as_non_negative_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _as_sequence(values: Iterable[float], name: str) -> list[float]:
    if isinstance(values, (str, bytes)):
        raise ValueError(f"{name} must be a sequence of numbers, not a string")
    try:
        result = [_as_float(value, f"{name}[{index}]") for index, value in enumerate(values)]
    except TypeError as exc:
        raise ValueError(f"{name} must be an iterable sequence of numbers") from exc
    return result


def load_hourly_thermal_transmission_metadata() -> dict[str, Any]:
    """
    Summary:
        Load traceability metadata for Clause 6.5.8 hourly thermal-transmission property helpers.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.8
        Annex: None
        Equation/Table: Equations (53) to (57)
        Audit ID: ISO52016_CLAUSE_658_METADATA
        Normative status: normative equations with external-reference input routes

    Mathematical form:
        Read-only metadata lookup; no thermal calculation is performed.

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
        Meaning: Metadata describing implemented Clause 6.5.8 thermal-transmission helper equations.

    Assumptions:
        - The package data file is distributed with the generated package.
        - Metadata are short traceability descriptions and do not reproduce copyrighted standard text.

    Sign convention:
        - Not applicable; this function only loads metadata.

    Unit convention:
        - Units are stored as strings in the metadata file.

    Applicability:
        - Applies to audit/reporting uses of the v0.30 Clause 6.5.8 helper layer.

    Limitations:
        - Does not validate completeness against the full standard.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is not valid JSON.

    Examples:
        >>> load_hourly_thermal_transmission_metadata()["clause"]
        '6.5.8'

    Tests:
        Unit tests:
            - tests/test_hourly_thermal_transmission.py::test_metadata_loads
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))


def transparent_element_thermal_resistance_53_m2k_w(
    thermal_transmittance_w_m2k: float,
    internal_surface_resistance_m2k_w: float = VERTICAL_INTERNAL_SURFACE_RESISTANCE_M2K_W,
    external_surface_resistance_m2k_w: float = VERTICAL_EXTERNAL_SURFACE_RESISTANCE_M2K_W,
) -> float:
    """
    Summary:
        Calculate the construction thermal resistance of a window, door, or curtain-wall element from its U-value.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.8.3
        Annex: None
        Equation/Table: Equation (53)
        Audit ID: ISO52016_EQ_53
        Normative status: normative

    Mathematical form:
        R_c = 1 / U_c - R_si,v - R_se,v.

    Parameters:
        thermal_transmittance_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Thermal transmittance of the transparent, door, or curtain-wall element as external construction element.
            Valid range: > 0 W/(m²·K) and large enough that the resulting resistance is positive
            Source: ISO 13789/product route/explicit input
        internal_surface_resistance_m2k_w:
            Type: float
            Unit: m²·K/W
            Meaning: Internal vertical surface thermal resistance used by the Clause 6.5.8.3 conversion.
            Valid range: >= 0 m²·K/W
            Source: standard value or explicit input
        external_surface_resistance_m2k_w:
            Type: float
            Unit: m²·K/W
            Meaning: External vertical surface thermal resistance used by the Clause 6.5.8.3 conversion.
            Valid range: >= 0 m²·K/W
            Source: standard value or explicit input

    Returns:
        Type: float
        Unit: m²·K/W
        Meaning: Thermal resistance of the construction part used by the hourly node-property equations.

    Assumptions:
        - The supplied U-value already follows the applicable external reference route.
        - The default vertical surface resistances are explicit function defaults and can be overridden.

    Sign convention:
        - Thermal resistance is a non-negative scalar coefficient; heat-flow sign is handled by balance equations.

    Unit convention:
        - U-value is W/(m²·K); surface resistances and returned resistance are m²·K/W.

    Applicability:
        - Applies to window, door, and curtain-wall elements in Clause 6.5.8.3.

    Limitations:
        - Does not derive U-values from ISO 10077-1, ISO 15099, ISO 10292, EN 673, or product data.

    Raises:
        ValueError: If inputs are invalid or the calculated resistance is not positive.

    Examples:
        >>> round(transparent_element_thermal_resistance_53_m2k_w(2.0), 2)
        0.33

    Tests:
        Unit tests:
            - tests/test_hourly_thermal_transmission.py::test_transparent_element_thermal_resistance_53
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    u_value = _as_positive_float(thermal_transmittance_w_m2k, "thermal_transmittance_w_m2k")
    r_si = _as_non_negative_float(internal_surface_resistance_m2k_w, "internal_surface_resistance_m2k_w")
    r_se = _as_non_negative_float(external_surface_resistance_m2k_w, "external_surface_resistance_m2k_w")
    resistance = 1.0 / u_value - r_si - r_se
    if resistance <= 0.0:
        raise ValueError("calculated construction thermal resistance must be greater than zero")
    return resistance


def corrected_thermal_resistance_internal_unconditioned_zone_54_m2k_w(
    thermal_resistance_m2k_w: float,
    adjustment_factor_b: float,
    internal_surface_heat_transfer_coefficient_w_m2k: float,
    external_surface_heat_transfer_coefficient_w_m2k: float,
) -> float:
    """
    Summary:
        Correct construction thermal resistance for Method 2 internal adjacent thermally unconditioned zones.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.8.4
        Annex: None
        Equation/Table: Equation (54)
        Audit ID: ISO52016_EQ_54
        Normative status: normative

    Mathematical form:
        R_c,corrected = (R_c + b_ztu · (1 / h_si + 1 / h_se)) / (1 - b_ztu).

    Parameters:
        thermal_resistance_m2k_w:
            Type: float
            Unit: m²·K/W
            Meaning: Uncorrected construction thermal resistance.
            Valid range: > 0 m²·K/W
            Source: Clause 6.5.8.1 or 6.5.8.3 / explicit input
        adjustment_factor_b:
            Type: float
            Unit: dimensionless
            Meaning: Adjustment factor for the thermally unconditioned zone.
            Valid range: 0 <= b < 1
            Source: Clause 6.4.5.4 / explicit input
        internal_surface_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Combined internal surface heat-transfer coefficient h_si.
            Valid range: > 0 W/(m²·K)
            Source: Equation (55) / explicit input
        external_surface_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Combined external surface heat-transfer coefficient h_se.
            Valid range: > 0 W/(m²·K)
            Source: Equation (56) / explicit input

    Returns:
        Type: float
        Unit: m²·K/W
        Meaning: Corrected construction thermal resistance for Method 2 internal unconditioned-zone modelling.

    Assumptions:
        - Method 2 for internal adjacent thermally unconditioned zones is explicitly selected upstream.
        - Surface heat-transfer coefficients are already calculated or supplied.

    Sign convention:
        - Resistances and coefficients are positive; no heat-flow sign is calculated here.

    Unit convention:
        - Resistances are m²·K/W and heat-transfer coefficients are W/(m²·K).

    Applicability:
        - Applies only to construction elements connected to an adjacent thermally unconditioned zone using Method 2.

    Limitations:
        - Does not compute the adjustment factor b_ztu,m itself.

    Raises:
        ValueError: If resistance, coefficients, or adjustment factor are outside valid ranges.

    Examples:
        >>> round(corrected_thermal_resistance_internal_unconditioned_zone_54_m2k_w(2.0, 0.25, 8.0, 25.0), 3)
        2.721

    Tests:
        Unit tests:
            - tests/test_hourly_thermal_transmission.py::test_corrected_resistance_54
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    resistance = _as_positive_float(thermal_resistance_m2k_w, "thermal_resistance_m2k_w")
    b_factor = _as_float(adjustment_factor_b, "adjustment_factor_b")
    if not (0.0 <= b_factor < 1.0):
        raise ValueError("adjustment_factor_b must satisfy 0 <= b < 1")
    h_si = _as_positive_float(internal_surface_heat_transfer_coefficient_w_m2k, "internal_surface_heat_transfer_coefficient_w_m2k")
    h_se = _as_positive_float(external_surface_heat_transfer_coefficient_w_m2k, "external_surface_heat_transfer_coefficient_w_m2k")
    return (resistance + b_factor * (1.0 / h_si + 1.0 / h_se)) / (1.0 - b_factor)


def combined_internal_surface_coefficient_55_w_m2k(
    internal_convective_heat_transfer_coefficient_w_m2k: float,
    internal_radiative_heat_transfer_coefficient_w_m2k: float,
) -> float:
    """
    Summary:
        Calculate the combined internal surface heat-transfer coefficient.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.8.4
        Annex: None
        Equation/Table: Equation (55)
        Audit ID: ISO52016_EQ_55
        Normative status: normative

    Mathematical form:
        h_si = h_ci + h_ri.

    Parameters:
        internal_convective_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Convective heat-transfer coefficient at the internal surface.
            Valid range: >= 0 W/(m²·K)
            Source: ISO 13789 / explicit input
        internal_radiative_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Long-wave radiative heat-transfer coefficient at the internal surface.
            Valid range: >= 0 W/(m²·K)
            Source: ISO 13789 / explicit input

    Returns:
        Type: float
        Unit: W/(m²·K)
        Meaning: Combined internal surface heat-transfer coefficient h_si.

    Assumptions:
        - Convective and radiative coefficients are supplied on a consistent surface basis.
        - Zero components are permitted, but the combined value must be positive for Equation (54).

    Sign convention:
        - Coefficients are non-negative scalar heat-transfer coefficients.

    Unit convention:
        - All heat-transfer coefficients are W/(m²·K).

    Applicability:
        - Applies to Clause 6.5.8.4 Method 2 resistance correction inputs.

    Limitations:
        - Does not calculate surface coefficients from ISO 13789 conditions.

    Raises:
        ValueError: If either coefficient is negative or if the combined coefficient is zero.

    Examples:
        >>> combined_internal_surface_coefficient_55_w_m2k(2.5, 5.5)
        8.0

    Tests:
        Unit tests:
            - tests/test_hourly_thermal_transmission.py::test_combined_surface_coefficients_55_56
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    h_ci = _as_non_negative_float(internal_convective_heat_transfer_coefficient_w_m2k, "internal_convective_heat_transfer_coefficient_w_m2k")
    h_ri = _as_non_negative_float(internal_radiative_heat_transfer_coefficient_w_m2k, "internal_radiative_heat_transfer_coefficient_w_m2k")
    result = h_ci + h_ri
    if result <= 0.0:
        raise ValueError("combined internal surface coefficient must be greater than zero")
    return result


def combined_external_surface_coefficient_56_w_m2k(
    external_convective_heat_transfer_coefficient_w_m2k: float,
    external_radiative_heat_transfer_coefficient_w_m2k: float,
) -> float:
    """
    Summary:
        Calculate the combined external surface heat-transfer coefficient.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.8.4
        Annex: None
        Equation/Table: Equation (56)
        Audit ID: ISO52016_EQ_56
        Normative status: normative

    Mathematical form:
        h_se = h_ce + h_re.

    Parameters:
        external_convective_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Convective heat-transfer coefficient at the external surface.
            Valid range: >= 0 W/(m²·K)
            Source: ISO 13789 / explicit input
        external_radiative_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Long-wave radiative heat-transfer coefficient at the external surface.
            Valid range: >= 0 W/(m²·K)
            Source: ISO 13789 / explicit input

    Returns:
        Type: float
        Unit: W/(m²·K)
        Meaning: Combined external surface heat-transfer coefficient h_se.

    Assumptions:
        - Convective and radiative coefficients are supplied on a consistent surface basis.
        - Zero components are permitted, but the combined value must be positive for Equation (54).

    Sign convention:
        - Coefficients are non-negative scalar heat-transfer coefficients.

    Unit convention:
        - All heat-transfer coefficients are W/(m²·K).

    Applicability:
        - Applies to Clause 6.5.8.4 Method 2 resistance correction inputs.

    Limitations:
        - Does not calculate surface coefficients from ISO 13789 conditions.

    Raises:
        ValueError: If either coefficient is negative or if the combined coefficient is zero.

    Examples:
        >>> combined_external_surface_coefficient_56_w_m2k(20.0, 5.0)
        25.0

    Tests:
        Unit tests:
            - tests/test_hourly_thermal_transmission.py::test_combined_surface_coefficients_55_56
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    h_ce = _as_non_negative_float(external_convective_heat_transfer_coefficient_w_m2k, "external_convective_heat_transfer_coefficient_w_m2k")
    h_re = _as_non_negative_float(external_radiative_heat_transfer_coefficient_w_m2k, "external_radiative_heat_transfer_coefficient_w_m2k")
    result = h_ce + h_re
    if result <= 0.0:
        raise ValueError("combined external surface coefficient must be greater than zero")
    return result


def thermal_bridge_heat_transfer_coefficient_57_w_k(
    lengths_m: Sequence[float],
    linear_thermal_transmittances_w_mk: Sequence[float],
) -> float:
    """
    Summary:
        Calculate the overall heat-transfer coefficient for linear thermal bridges in a thermal zone.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.8.5
        Annex: None
        Equation/Table: Equation (57)
        Audit ID: ISO52016_EQ_57
        Normative status: normative

    Mathematical form:
        H_tr,tb,zt = sum_k(l_tb,k · Psi_tb,k).

    Parameters:
        lengths_m:
            Type: Sequence[float]
            Unit: m
            Meaning: Length of each linear thermal bridge.
            Valid range: each value >= 0 m
            Source: ISO 13789 / explicit input
        linear_thermal_transmittances_w_mk:
            Type: Sequence[float]
            Unit: W/(m·K)
            Meaning: Linear thermal transmittance of each thermal bridge.
            Valid range: each value >= 0 W/(m·K)
            Source: ISO 13789 / explicit input

    Returns:
        Type: float
        Unit: W/K
        Meaning: Overall thermal-bridge heat-transfer coefficient for the thermal zone.

    Assumptions:
        - Length and linear-transmittance sequences are aligned by index.
        - Linear thermal transmittances are provided according to the selected ISO 13789 route.

    Sign convention:
        - The returned coefficient is non-negative; heat-flow direction is handled by the thermal balance.

    Unit convention:
        - Lengths are m, linear transmittances are W/(m·K), and the result is W/K.

    Applicability:
        - Applies to linear thermal bridges considered in Clause 6.5.8.5.

    Limitations:
        - Does not derive linear thermal transmittances from 2D/3D thermal-bridge calculations.

    Raises:
        ValueError: If the sequences differ in length or contain negative values.

    Examples:
        >>> thermal_bridge_heat_transfer_coefficient_57_w_k([10.0, 5.0], [0.05, 0.1])
        1.0

    Tests:
        Unit tests:
            - tests/test_hourly_thermal_transmission.py::test_thermal_bridge_heat_transfer_coefficient_57
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    lengths = _as_sequence(lengths_m, "lengths_m")
    psis = _as_sequence(linear_thermal_transmittances_w_mk, "linear_thermal_transmittances_w_mk")
    if len(lengths) != len(psis):
        raise ValueError("lengths_m and linear_thermal_transmittances_w_mk must have the same length")
    for index, length in enumerate(lengths):
        if length < 0.0:
            raise ValueError(f"lengths_m[{index}] must be greater than or equal to zero")
    for index, psi in enumerate(psis):
        if psi < 0.0:
            raise ValueError(f"linear_thermal_transmittances_w_mk[{index}] must be greater than or equal to zero")
    return sum(length * psi for length, psi in zip(lengths, psis))


def summarize_hourly_thermal_transmission_properties_6_5_8(input_data: dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run a Clause 6.5.8 hourly thermal-transmission property precheck from explicit inputs.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.8
        Annex: None
        Equation/Table: Equations (53) to (57)
        Audit ID: ISO52016_PROC_HOURLY_THERMAL_TRANSMISSION_658_START
        Normative status: implementation wrapper for normative helper equations

    Mathematical form:
        Applies selected Clause 6.5.8 helper equations to explicit transparent-element, Method 2 correction, and thermal-bridge inputs.

    Parameters:
        input_data:
            Type: dict[str, Any]
            Unit: mixed explicit units
            Meaning: User-facing precheck input dictionary with optional transparent element, internal unconditioned-zone correction, and thermal bridge blocks.
            Valid range: Must contain valid numeric values for each provided block.
            Source: JSON input/schema/user

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit units
        Meaning: Precheck outputs for implemented Clause 6.5.8 helper equations and unresolved external input routes.

    Assumptions:
        - Upstream U-values, thermal resistances, surface coefficients, and thermal-bridge properties are explicit inputs.
        - No national choices or Annex B defaults are applied silently.

    Sign convention:
        - Thermal resistances and coefficients are positive scalars; no signed heat flow is calculated.

    Unit convention:
        - U-values are W/(m²·K), resistances are m²·K/W, surface coefficients are W/(m²·K), and thermal-bridge coefficients are W/K.

    Applicability:
        - Applies as a helper layer before Clause 6.5.7 node-property calculations and Clause 6.5.6 matrix assembly.

    Limitations:
        - Does not calculate external-reference thermal properties from ISO 13789, ISO 13370, product standards, or material layers.

    Raises:
        ValueError: If a provided sub-block contains invalid inputs.

    Examples:
        >>> summarize_hourly_thermal_transmission_properties_6_5_8({"transparent_element": {"thermal_transmittance_w_m2k": 2.0}})["transparent_element"]["thermal_resistance_m2k_w"]
        0.32999999999999996

    Tests:
        Unit tests:
            - tests/test_hourly_thermal_transmission.py::test_summary_precheck
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    result: dict[str, Any] = {
        "status": "hourly_thermal_transmission_properties_precheck_completed_no_full_hourly_solver",
        "clause": "6.5.8",
        "external_reference_routes": [
            "ISO 13789 for areas, thermal resistances, U-values, surface coefficients, and thermal bridges",
            "ISO 13370 via ISO 13789 for ground-coupled thermal transmission properties",
            "product/property standards for window, door, curtain-wall, and dynamic façade U-values where applicable",
        ],
    }

    transparent = input_data.get("transparent_element")
    if isinstance(transparent, dict):
        result["transparent_element"] = {
            "thermal_resistance_m2k_w": transparent_element_thermal_resistance_53_m2k_w(
                transparent["thermal_transmittance_w_m2k"],
                transparent.get("internal_surface_resistance_m2k_w", VERTICAL_INTERNAL_SURFACE_RESISTANCE_M2K_W),
                transparent.get("external_surface_resistance_m2k_w", VERTICAL_EXTERNAL_SURFACE_RESISTANCE_M2K_W),
            )
        }

    correction = input_data.get("internal_unconditioned_zone_correction")
    if isinstance(correction, dict):
        h_si = combined_internal_surface_coefficient_55_w_m2k(
            correction["internal_convective_heat_transfer_coefficient_w_m2k"],
            correction["internal_radiative_heat_transfer_coefficient_w_m2k"],
        )
        h_se = combined_external_surface_coefficient_56_w_m2k(
            correction["external_convective_heat_transfer_coefficient_w_m2k"],
            correction["external_radiative_heat_transfer_coefficient_w_m2k"],
        )
        result["internal_unconditioned_zone_correction"] = {
            "combined_internal_surface_coefficient_w_m2k": h_si,
            "combined_external_surface_coefficient_w_m2k": h_se,
            "corrected_thermal_resistance_m2k_w": corrected_thermal_resistance_internal_unconditioned_zone_54_m2k_w(
                correction["thermal_resistance_m2k_w"],
                correction["adjustment_factor_b"],
                h_si,
                h_se,
            ),
        }

    thermal_bridges = input_data.get("thermal_bridges")
    if isinstance(thermal_bridges, dict):
        result["thermal_bridges"] = {
            "heat_transfer_coefficient_w_k": thermal_bridge_heat_transfer_coefficient_57_w_k(
                thermal_bridges.get("lengths_m", []),
                thermal_bridges.get("linear_thermal_transmittances_w_mk", []),
            )
        }

    if input_data.get("include_external_reference_placeholders", True):
        result["opaque_and_ground_external_reference_status"] = {
            "opaque_building_elements": "external_reference_required_for_area_and_thermal_resistance_from_ISO_13789",
            "ground_contact_elements": "external_reference_required_for_effective_ground_properties_from_ISO_13789_and_ISO_13370_route",
        }
    return result
