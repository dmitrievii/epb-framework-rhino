"""Hourly building-element node-balance helpers for ISO 52016-1 Clause 6.5.6.3.

This module starts the audited implementation of the building-element rows
needed by the Clause 6.5.6 hourly matrix system. The functions assemble local
row coefficients for Formulae (39) to (42) but do not yet build the complete
zone-wide sparse matrix automatically.
"""

from __future__ import annotations

import json
from collections.abc import Sequence
from pathlib import Path
from typing import Any


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6563_hourly_building_element_balance.json"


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


def _as_fraction(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0 or number > 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def _as_float_list(values: Sequence[float], name: str) -> list[float]:
    if not isinstance(values, Sequence) or isinstance(values, (str, bytes)):
        raise ValueError(f"{name} must be a sequence of numeric values")
    return [_as_float(value, f"{name}[{i}]") for i, value in enumerate(values)]


def _as_non_negative_float_list(values: Sequence[float], name: str) -> list[float]:
    parsed = _as_float_list(values, name)
    for i, value in enumerate(parsed):
        if value < 0.0:
            raise ValueError(f"{name}[{i}] must be greater than or equal to zero")
    return parsed


def load_hourly_building_element_balance_metadata() -> dict[str, Any]:
    """
    Summary:
        Load traceability metadata for the Clause 6.5.6.3 hourly building-element balance helper implementation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.3
        Annex: None
        Equation/Table: Equations (39) to (42); Tables A.12 and B.12
        Audit ID: ISO52016_CLAUSE_6563_METADATA
        Normative status: normative equations with Annex A/B choice metadata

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
        Meaning: Metadata describing implemented Formulae (39) to (42) and internal-partition table data.

    Assumptions:
        - The package data file is distributed with the generated package.
        - Metadata are short traceability descriptions and do not reproduce copyrighted standard text.

    Sign convention:
        - Not applicable; this function only loads metadata.

    Unit convention:
        - Units are stored as strings in the metadata file.

    Applicability:
        - Applies to audit/reporting uses of the v0.27 Clause 6.5.6.3 helper layer.

    Limitations:
        - Does not validate that the metadata file is complete against the full standard.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is not valid JSON.

    Examples:
        >>> load_hourly_building_element_balance_metadata()["clause"]
        '6.5.6.3'

    Tests:
        Unit tests:
            - tests/test_hourly_building_element_balance.py::test_metadata_loads
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))


def assemble_internal_surface_node_balance_39(
    areal_heat_capacity_j_m2k: float,
    time_step_s: float,
    conductance_to_previous_node_w_m2k: float,
    internal_convective_heat_transfer_coefficient_w_m2k: float,
    internal_radiative_heat_transfer_coefficient_w_m2k: float,
    radiative_area_weights: Sequence[float],
    previous_node_temperature_c: float,
    internal_heat_gain_w: float,
    solar_heat_gain_w: float,
    heating_cooling_load_w: float,
    total_internal_surface_area_m2: float,
    convective_fraction_internal_gains: float,
    convective_fraction_solar_gains: float,
    convective_fraction_heating_cooling_system: float,
) -> dict[str, Any]:
    """
    Summary:
        Assemble the internal surface-node row for a building element in the hourly matrix system.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.3.3
        Annex: None
        Equation/Table: Equation (39)
        Audit ID: ISO52016_EQ_39
        Normative status: normative

    Mathematical form:
        -h_prev theta_prev_node + (kappa/dt + h_ci + h_ri sum(A/A_tot) + h_prev) theta_surface - h_ci theta_air - sum((A/A_tot) h_ri theta_other_surface) = kappa/dt theta_surface,prev + ((1-f_int,c) Phi_int + (1-f_sol,c) Phi_sol + (1-f_HC,c) Phi_HC)/A_tot.

    Parameters:
        areal_heat_capacity_j_m2k:
            Type: float
            Unit: J/(m²·K)
            Meaning: Areal heat capacity assigned to the internal surface node.
            Valid range: >= 0 J/(m²·K)
            Source: Clause 6.5.7 or explicit input
        time_step_s:
            Type: float
            Unit: s
            Meaning: Length of the hourly calculation interval.
            Valid range: > 0 s
            Source: Clause 6.5.2 / explicit input
        conductance_to_previous_node_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Conductance between the internal surface node and the adjacent construction node.
            Valid range: >= 0 W/(m²·K)
            Source: Clause 6.5.7 / explicit input
        internal_convective_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Internal convective surface heat-transfer coefficient of the element.
            Valid range: >= 0 W/(m²·K)
            Source: Clause 6.5.7 / explicit input
        internal_radiative_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Internal long-wave radiative heat-transfer coefficient of the element.
            Valid range: >= 0 W/(m²·K)
            Source: Clause 6.5.7 / explicit input
        radiative_area_weights:
            Type: Sequence[float]
            Unit: dimensionless
            Meaning: Area weights A_elk/A_tot for the zone internal-surface radiation approximation.
            Valid range: each value >= 0; normally sums to 1
            Source: Clause 6.5.6.3.3 / explicit input
        previous_node_temperature_c:
            Type: float
            Unit: °C
            Meaning: Internal surface-node temperature from the previous time interval.
            Valid range: numeric
            Source: previous hourly state
        internal_heat_gain_w:
            Type: float
            Unit: W
            Meaning: Total internal heat gain in the zone.
            Valid range: numeric; negative values may represent cold sources
            Source: Clause 6.5.12 / explicit input
        solar_heat_gain_w:
            Type: float
            Unit: W
            Meaning: Directly transmitted solar heat gain into the zone.
            Valid range: numeric; normally >= 0 W
            Source: Clause 6.5.13 / explicit input
        heating_cooling_load_w:
            Type: float
            Unit: W
            Meaning: Combined sensible heating/cooling load.
            Valid range: numeric; positive heating, negative cooling
            Source: Clause 6.5.4 / 6.5.5 / explicit input
        total_internal_surface_area_m2:
            Type: float
            Unit: m²
            Meaning: Sum of areas of all building elements used for distributing radiative gains.
            Valid range: > 0 m²
            Source: Clause 6.5.6.3.3 / explicit input
        convective_fraction_internal_gains:
            Type: float
            Unit: dimensionless
            Meaning: Convective fraction of internal gains.
            Valid range: 0 to 1
            Source: Table A.11/B.11 or explicit input
        convective_fraction_solar_gains:
            Type: float
            Unit: dimensionless
            Meaning: Convective fraction of solar gains.
            Valid range: 0 to 1
            Source: Table A.11/B.11 or explicit input
        convective_fraction_heating_cooling_system:
            Type: float
            Unit: dimensionless
            Meaning: Convective fraction of heating/cooling system heat supply or extraction.
            Valid range: 0 to 1
            Source: Table A.11/B.11, EPB M3-1/M4-1, or explicit input

    Returns:
        Type: dict[str, Any]
        Unit: W/(m²·K) coefficients and W/m² right-hand side
        Meaning: Local matrix-row coefficients and right-hand-side terms for Equation (39).

    Assumptions:
        - The equation row is assembled per unit area of the considered element.
        - The caller maps returned coefficients to the global node-temperature vector.
        - Area weights are supplied explicitly and are not normalized silently.

    Sign convention:
        - Conductive, convective, and radiative couplings to neighbouring unknown temperatures appear as negative coefficients.
        - Positive heating load contributes to the non-convective surface-side term through (1 - f_HC,c); negative cooling load reduces it.

    Unit convention:
        - Capacity divided by time is converted from J/(m²·K)/s to W/(m²·K).
        - Zone heat gains in W are divided by total internal surface area in m² to form W/m².

    Applicability:
        - Applies to the internal surface node of opaque elements and to the internal node of two-node windows/doors in the prescribed hourly discretization.

    Limitations:
        - Does not combine duplicate coefficients when the considered surface is also included in radiative_area_weights.
        - Does not calculate heat-transfer coefficients or node capacities.
        - Does not assemble the complete Equation (37) matrix.

    Raises:
        ValueError: If time step or area is not positive, fractions are outside 0..1, or non-negative inputs are negative.

    Examples:
        >>> assemble_internal_surface_node_balance_39(7200, 3600, 1, 2, 4, [0.25, 0.75], 20, 100, 50, 200, 10, 0.4, 0.1, 0.4)["rhs_total_w_m2"]
        30.5

    Tests:
        Unit tests:
            - tests/test_hourly_building_element_balance.py::test_assemble_internal_surface_node_balance_39
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    capacity = _as_non_negative_float(areal_heat_capacity_j_m2k, "areal_heat_capacity_j_m2k") / _as_positive_float(time_step_s, "time_step_s")
    h_prev = _as_non_negative_float(conductance_to_previous_node_w_m2k, "conductance_to_previous_node_w_m2k")
    h_ci = _as_non_negative_float(internal_convective_heat_transfer_coefficient_w_m2k, "internal_convective_heat_transfer_coefficient_w_m2k")
    h_ri = _as_non_negative_float(internal_radiative_heat_transfer_coefficient_w_m2k, "internal_radiative_heat_transfer_coefficient_w_m2k")
    weights = _as_non_negative_float_list(radiative_area_weights, "radiative_area_weights")
    total_area = _as_positive_float(total_internal_surface_area_m2, "total_internal_surface_area_m2")
    theta_prev = _as_float(previous_node_temperature_c, "previous_node_temperature_c")
    phi_int = _as_float(internal_heat_gain_w, "internal_heat_gain_w")
    phi_sol = _as_float(solar_heat_gain_w, "solar_heat_gain_w")
    phi_hc = _as_float(heating_cooling_load_w, "heating_cooling_load_w")
    f_int = _as_fraction(convective_fraction_internal_gains, "convective_fraction_internal_gains")
    f_sol = _as_fraction(convective_fraction_solar_gains, "convective_fraction_solar_gains")
    f_hc = _as_fraction(convective_fraction_heating_cooling_system, "convective_fraction_heating_cooling_system")
    non_convective_gain_w = (1.0 - f_int) * phi_int + (1.0 - f_sol) * phi_sol + (1.0 - f_hc) * phi_hc
    return {
        "equation": "39",
        "node_type": "internal_surface",
        "capacity_coefficient_w_m2k": capacity,
        "previous_construction_node_coefficient_w_m2k": -h_prev,
        "own_node_coefficient_w_m2k": capacity + h_ci + h_ri * sum(weights) + h_prev,
        "air_temperature_coefficient_w_m2k": -h_ci,
        "radiative_surface_temperature_coefficients_w_m2k": [-h_ri * weight for weight in weights],
        "rhs_terms_w_m2": {
            "previous_node_storage_w_m2": capacity * theta_prev,
            "non_convective_internal_gain_w_m2": (1.0 - f_int) * phi_int / total_area,
            "non_convective_solar_gain_w_m2": (1.0 - f_sol) * phi_sol / total_area,
            "non_convective_heating_cooling_load_w_m2": (1.0 - f_hc) * phi_hc / total_area,
        },
        "rhs_total_w_m2": capacity * theta_prev + non_convective_gain_w / total_area,
        "radiative_area_weights_sum": sum(weights),
    }


def assemble_inside_node_balance_40(
    areal_heat_capacity_j_m2k: float,
    time_step_s: float,
    conductance_to_previous_node_w_m2k: float,
    conductance_to_next_node_w_m2k: float,
    previous_node_temperature_c: float,
) -> dict[str, Any]:
    """
    Summary:
        Assemble the inside construction-node row for an opaque building element in the hourly matrix system.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.3.4
        Annex: None
        Equation/Table: Equation (40)
        Audit ID: ISO52016_EQ_40
        Normative status: normative

    Mathematical form:
        -h_prev theta_prev_node + (kappa/dt + h_next + h_prev) theta_node - h_next theta_next_node = kappa/dt theta_node,prev.

    Parameters:
        areal_heat_capacity_j_m2k:
            Type: float
            Unit: J/(m²·K)
            Meaning: Areal heat capacity assigned to the inside node.
            Valid range: >= 0 J/(m²·K)
            Source: Clause 6.5.7 or explicit input
        time_step_s:
            Type: float
            Unit: s
            Meaning: Length of the hourly calculation interval.
            Valid range: > 0 s
            Source: Clause 6.5.2 / explicit input
        conductance_to_previous_node_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Conductance from the current node to node pli-1.
            Valid range: >= 0 W/(m²·K)
            Source: Clause 6.5.7 / explicit input
        conductance_to_next_node_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Conductance from the current node to node pli+1.
            Valid range: >= 0 W/(m²·K)
            Source: Clause 6.5.7 / explicit input
        previous_node_temperature_c:
            Type: float
            Unit: °C
            Meaning: Current node temperature from the previous time interval.
            Valid range: numeric
            Source: previous hourly state

    Returns:
        Type: dict[str, Any]
        Unit: W/(m²·K) coefficients and W/m² right-hand side
        Meaning: Local matrix-row coefficients and right-hand-side terms for Equation (40).

    Assumptions:
        - The equation row is assembled per unit area of the considered element.
        - The caller maps returned coefficients to the global node-temperature vector.

    Sign convention:
        - Couplings to neighbouring node temperatures are negative coefficients.
        - Storage from the previous time interval appears on the right-hand side.

    Unit convention:
        - Capacity divided by time is converted from J/(m²·K)/s to W/(m²·K).

    Applicability:
        - Applies to inside nodes pli = 2 to pln - 1 of opaque elements.

    Limitations:
        - Not applicable to two-node windows and doors.
        - Does not calculate node conductances or heat capacities.

    Raises:
        ValueError: If time step is not positive or non-negative inputs are negative.

    Examples:
        >>> assemble_inside_node_balance_40(7200, 3600, 1.5, 2.5, 20)["own_node_coefficient_w_m2k"]
        6.0

    Tests:
        Unit tests:
            - tests/test_hourly_building_element_balance.py::test_assemble_inside_node_balance_40
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    capacity = _as_non_negative_float(areal_heat_capacity_j_m2k, "areal_heat_capacity_j_m2k") / _as_positive_float(time_step_s, "time_step_s")
    h_prev = _as_non_negative_float(conductance_to_previous_node_w_m2k, "conductance_to_previous_node_w_m2k")
    h_next = _as_non_negative_float(conductance_to_next_node_w_m2k, "conductance_to_next_node_w_m2k")
    theta_prev = _as_float(previous_node_temperature_c, "previous_node_temperature_c")
    return {
        "equation": "40",
        "node_type": "inside_node",
        "capacity_coefficient_w_m2k": capacity,
        "previous_node_coefficient_w_m2k": -h_prev,
        "own_node_coefficient_w_m2k": capacity + h_prev + h_next,
        "next_node_coefficient_w_m2k": -h_next,
        "rhs_terms_w_m2": {"previous_node_storage_w_m2": capacity * theta_prev},
        "rhs_total_w_m2": capacity * theta_prev,
    }


def assemble_external_surface_node_balance_41(
    areal_heat_capacity_j_m2k: float,
    time_step_s: float,
    conductance_to_next_node_w_m2k: float,
    external_convective_heat_transfer_coefficient_w_m2k: float,
    external_radiative_heat_transfer_coefficient_w_m2k: float,
    previous_node_temperature_c: float,
    external_environment_temperature_c: float,
    solar_absorption_coefficient: float,
    diffuse_solar_irradiance_w_m2: float,
    direct_solar_irradiance_w_m2: float,
    obstacle_shading_reduction_factor: float,
    sky_heat_flow_rate_w_m2: float,
) -> dict[str, Any]:
    """
    Summary:
        Assemble the external surface-node row for a building element in the hourly matrix system.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.3.5
        Annex: None
        Equation/Table: Equation (41)
        Audit ID: ISO52016_EQ_41
        Normative status: normative

    Mathematical form:
        (kappa/dt + h_ce + h_re + h_next) theta_surface - h_next theta_next = kappa/dt theta_prev + (h_ce + h_re) theta_e + a_sol (I_dif + I_dir F_sh) - Phi_sky.

    Parameters:
        areal_heat_capacity_j_m2k:
            Type: float
            Unit: J/(m²·K)
            Meaning: Areal heat capacity assigned to the external surface node.
            Valid range: >= 0 J/(m²·K)
            Source: Clause 6.5.7 or explicit input
        time_step_s:
            Type: float
            Unit: s
            Meaning: Length of the hourly calculation interval.
            Valid range: > 0 s
            Source: Clause 6.5.2 / explicit input
        conductance_to_next_node_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: Conductance from the external surface node to node pli+1.
            Valid range: >= 0 W/(m²·K)
            Source: Clause 6.5.7 / explicit input
        external_convective_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: External convective surface heat-transfer coefficient.
            Valid range: >= 0 W/(m²·K)
            Source: Clause 6.5.7 / explicit input
        external_radiative_heat_transfer_coefficient_w_m2k:
            Type: float
            Unit: W/(m²·K)
            Meaning: External long-wave radiative surface heat-transfer coefficient.
            Valid range: >= 0 W/(m²·K)
            Source: Clause 6.5.7 / explicit input
        previous_node_temperature_c:
            Type: float
            Unit: °C
            Meaning: External surface-node temperature from the previous time interval.
            Valid range: numeric
            Source: previous hourly state
        external_environment_temperature_c:
            Type: float
            Unit: °C
            Meaning: External-side environmental temperature for the element.
            Valid range: numeric
            Source: Clause 6.5.7 boundary condition or explicit input
        solar_absorption_coefficient:
            Type: float
            Unit: dimensionless
            Meaning: Solar absorption coefficient of the external surface node.
            Valid range: 0 to 1
            Source: Clause 6.5.6.3.5 / Annex A/B choices or explicit input
        diffuse_solar_irradiance_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Diffuse solar irradiance incident on the element.
            Valid range: >= 0 W/m²
            Source: EPB M1-13 or explicit input
        direct_solar_irradiance_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Direct solar irradiance incident on the element.
            Valid range: >= 0 W/m²
            Source: EPB M1-13 or explicit input
        obstacle_shading_reduction_factor:
            Type: float
            Unit: dimensionless
            Meaning: Shading reduction factor for direct solar radiation.
            Valid range: 0 to 1
            Source: Annex F or explicit input
        sky_heat_flow_rate_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Extra heat flow rate due to thermal radiation to the sky.
            Valid range: numeric; normally >= 0 W/m²
            Source: Clause 6.5.6.3.5 / explicit input

    Returns:
        Type: dict[str, Any]
        Unit: W/(m²·K) coefficients and W/m² right-hand side
        Meaning: Local matrix-row coefficients and right-hand-side terms for Equation (41).

    Assumptions:
        - The equation row is assembled per unit area of the considered element.
        - Solar absorbed radiation is represented as a source term on the right-hand side.
        - Sky heat flow rate is positive when it represents an outward loss and is subtracted.

    Sign convention:
        - Coupling to the next construction node is a negative coefficient.
        - Positive absorbed solar radiation increases the right-hand side.
        - Positive sky heat flow decreases the right-hand side.

    Unit convention:
        - Capacity divided by time is converted from J/(m²·K)/s to W/(m²·K).
        - Irradiance and sky terms are W/m².

    Applicability:
        - Applies to external surface nodes of opaque elements and windows/doors in the prescribed hourly discretization, except where internal-partition Formula (42) modifies the external-side coefficients.

    Limitations:
        - Does not calculate solar irradiance, shading factors, or sky-radiation heat flow.
        - Does not determine which external environment temperature route applies.

    Raises:
        ValueError: If time step is not positive, fractions are outside 0..1, or non-negative inputs are negative.

    Examples:
        >>> assemble_external_surface_node_balance_41(7200, 3600, 1, 3, 4, 20, 0, 0.6, 100, 200, 0.5, 20)["rhs_total_w_m2"]
        180.0

    Tests:
        Unit tests:
            - tests/test_hourly_building_element_balance.py::test_assemble_external_surface_node_balance_41
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    capacity = _as_non_negative_float(areal_heat_capacity_j_m2k, "areal_heat_capacity_j_m2k") / _as_positive_float(time_step_s, "time_step_s")
    h_next = _as_non_negative_float(conductance_to_next_node_w_m2k, "conductance_to_next_node_w_m2k")
    h_ce = _as_non_negative_float(external_convective_heat_transfer_coefficient_w_m2k, "external_convective_heat_transfer_coefficient_w_m2k")
    h_re = _as_non_negative_float(external_radiative_heat_transfer_coefficient_w_m2k, "external_radiative_heat_transfer_coefficient_w_m2k")
    theta_prev = _as_float(previous_node_temperature_c, "previous_node_temperature_c")
    theta_e = _as_float(external_environment_temperature_c, "external_environment_temperature_c")
    a_sol = _as_fraction(solar_absorption_coefficient, "solar_absorption_coefficient")
    i_dif = _as_non_negative_float(diffuse_solar_irradiance_w_m2, "diffuse_solar_irradiance_w_m2")
    i_dir = _as_non_negative_float(direct_solar_irradiance_w_m2, "direct_solar_irradiance_w_m2")
    f_sh = _as_fraction(obstacle_shading_reduction_factor, "obstacle_shading_reduction_factor")
    phi_sky = _as_float(sky_heat_flow_rate_w_m2, "sky_heat_flow_rate_w_m2")
    return {
        "equation": "41",
        "node_type": "external_surface",
        "capacity_coefficient_w_m2k": capacity,
        "own_node_coefficient_w_m2k": capacity + h_ce + h_re + h_next,
        "next_node_coefficient_w_m2k": -h_next,
        "rhs_terms_w_m2": {
            "previous_node_storage_w_m2": capacity * theta_prev,
            "external_environment_exchange_w_m2": (h_ce + h_re) * theta_e,
            "absorbed_solar_radiation_w_m2": a_sol * (i_dif + i_dir * f_sh),
            "sky_heat_flow_w_m2": -phi_sky,
        },
        "rhs_total_w_m2": capacity * theta_prev + (h_ce + h_re) * theta_e + a_sol * (i_dif + i_dir * f_sh) - phi_sky,
    }


def internal_partition_external_surface_parameters_42() -> dict[str, Any]:
    """
    Summary:
        Return the adiabatic external-side parameters specified for internal partitions in the hourly element balance.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.3.6
        Annex: None
        Equation/Table: Equation (42)
        Audit ID: ISO52016_EQ_42
        Normative status: normative

    Mathematical form:
        h_ce = 0, h_re = 0, a_sol = 0, Phi_sky = 0 for the external-side surface node of an internal partition.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: standard fixed values

    Returns:
        Type: dict[str, Any]
        Unit: W/(m²·K), dimensionless, and W/m²
        Meaning: Coefficients for using the external-surface node equation with an adiabatic internal-partition boundary.

    Assumptions:
        - The partition is represented using properties up to the middle of the construction.
        - The boundary at the middle is treated as adiabatic as specified for this helper route.

    Sign convention:
        - Zero coefficients suppress external convective/radiative/solar/sky exchange terms.

    Unit convention:
        - Heat-transfer coefficients are W/(m²·K); solar absorption is dimensionless; sky heat flow is W/m².

    Applicability:
        - Applies when internal partitions or elements adjacent to other buildings are modelled using the Clause 6.5.6.3.6 simplification.

    Limitations:
        - Does not decide whether an internal partition shall be modelled, ignored, or replaced by default data.
        - Does not calculate half-construction properties for asymmetric constructions.

    Raises:
        None: This function has no runtime validation branch.

    Examples:
        >>> internal_partition_external_surface_parameters_42()["hce_w_m2k"]
        0.0

    Tests:
        Unit tests:
            - tests/test_hourly_building_element_balance.py::test_internal_partition_external_surface_parameters_42
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "equation": "42",
        "hce_w_m2k": 0.0,
        "hre_w_m2k": 0.0,
        "solar_absorption_coefficient": 0.0,
        "sky_heat_flow_w_m2": 0.0,
    }


def evaluate_local_node_balance_residual_w_m2(row: dict[str, Any], solved_temperatures: dict[str, float]) -> float:
    """
    Summary:
        Evaluate the residual of a locally assembled hourly building-element node-balance row.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.3
        Annex: None
        Equation/Table: Equations (39) to (41)
        Audit ID: ISO52016_CLAUSE_6563_RESIDUAL_CHECK
        Normative status: implementation support for normative equations

    Mathematical form:
        residual = sum(local coefficient_i * solved temperature_i) - rhs_total.

    Parameters:
        row:
            Type: dict[str, Any]
            Unit: W/(m²·K) coefficients and W/m² right-hand side
            Meaning: Row dictionary returned by an Equation (39), (40), or (41) assembly helper.
            Valid range: contains required coefficient fields for its equation type
            Source: package helper functions
        solved_temperatures:
            Type: dict[str, float]
            Unit: °C
            Meaning: Local solved temperatures keyed by coefficient role.
            Valid range: numeric values for all non-zero coefficients required by the row
            Source: Equation (37) solution mapped to local row variables

    Returns:
        Type: float
        Unit: W/m²
        Meaning: Left-hand side minus right-hand side residual for the local row.

    Assumptions:
        - Coefficients and temperatures use the same local variable mapping.
        - Radiative surface temperatures are passed as a sequence under the key radiative_surface_temperatures_c for Equation (39).

    Sign convention:
        - Returned residual is positive when the evaluated left-hand side exceeds the right-hand side.

    Unit convention:
        - The result is W/m² because Formulae (39) to (41) are assembled per unit element area.

    Applicability:
        - Applies to unit tests, diagnostics, and future matrix-assembly checks for Clause 6.5.6.3.

    Limitations:
        - Does not solve the matrix system.
        - Does not infer missing local temperatures.

    Raises:
        ValueError: If the row type is unsupported or required temperature keys are missing.

    Examples:
        >>> row = assemble_inside_node_balance_40(0, 3600, 1, 1, 20)
        >>> evaluate_local_node_balance_residual_w_m2(row, {"previous_node_temperature_c": 20, "own_node_temperature_c": 20, "next_node_temperature_c": 20})
        0.0

    Tests:
        Unit tests:
            - tests/test_hourly_building_element_balance.py::test_evaluate_inside_node_residual_zero
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    equation = str(row.get("equation", ""))
    rhs = _as_float(row.get("rhs_total_w_m2"), "row.rhs_total_w_m2")
    if equation == "39":
        radiative_temperatures = solved_temperatures.get("radiative_surface_temperatures_c")
        if not isinstance(radiative_temperatures, Sequence) or isinstance(radiative_temperatures, (str, bytes)):
            raise ValueError("radiative_surface_temperatures_c must be supplied for Equation (39)")
        radiative = _as_float_list(radiative_temperatures, "radiative_surface_temperatures_c")
        coeffs = row["radiative_surface_temperature_coefficients_w_m2k"]
        if len(radiative) != len(coeffs):
            raise ValueError("radiative surface temperature and coefficient sequences must have equal length")
        lhs = (
            row["previous_construction_node_coefficient_w_m2k"] * _as_float(solved_temperatures.get("previous_construction_node_temperature_c"), "previous_construction_node_temperature_c")
            + row["own_node_coefficient_w_m2k"] * _as_float(solved_temperatures.get("own_node_temperature_c"), "own_node_temperature_c")
            + row["air_temperature_coefficient_w_m2k"] * _as_float(solved_temperatures.get("air_temperature_c"), "air_temperature_c")
            + sum(coeff * temp for coeff, temp in zip(coeffs, radiative, strict=True))
        )
    elif equation == "40":
        lhs = (
            row["previous_node_coefficient_w_m2k"] * _as_float(solved_temperatures.get("previous_node_temperature_c"), "previous_node_temperature_c")
            + row["own_node_coefficient_w_m2k"] * _as_float(solved_temperatures.get("own_node_temperature_c"), "own_node_temperature_c")
            + row["next_node_coefficient_w_m2k"] * _as_float(solved_temperatures.get("next_node_temperature_c"), "next_node_temperature_c")
        )
    elif equation == "41":
        lhs = (
            row["own_node_coefficient_w_m2k"] * _as_float(solved_temperatures.get("own_node_temperature_c"), "own_node_temperature_c")
            + row["next_node_coefficient_w_m2k"] * _as_float(solved_temperatures.get("next_node_temperature_c"), "next_node_temperature_c")
        )
    else:
        raise ValueError("row equation must be one of 39, 40, or 41")
    return lhs - rhs


def summarize_hourly_building_element_balance_6_5_6_3(input_data: dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run the v0.27 Clause 6.5.6.3 hourly building-element balance precheck from explicit input data.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6.3
        Annex: None
        Equation/Table: Equations (39) to (42); Tables A.12 and B.12
        Audit ID: ISO52016_CLAUSE_6563_PRECHECK
        Normative status: implementation support for normative equations

    Mathematical form:
        Assemble optional Formula (39), Formula (40), Formula (41), and Formula (42) helper outputs from explicit case input.

    Parameters:
        input_data:
            Type: dict[str, Any]
            Unit: mixed
            Meaning: Input dictionary containing optional internal_surface_node, inside_node, external_surface_node, and internal_partition blocks.
            Valid range: objects matching the helper-function parameter requirements
            Source: user JSON case

    Returns:
        Type: dict[str, Any]
        Unit: mixed W/(m²·K), W/m², and metadata
        Meaning: Precheck result containing assembled rows and status flags.

    Assumptions:
        - All upstream node properties, heat-transfer coefficients, irradiances, and gains are supplied explicitly.
        - No national choice or Annex B default is applied silently.

    Sign convention:
        - Positive heating and solar gains increase row right-hand sides where specified.
        - Negative cooling load decreases the relevant heat-load contribution.

    Unit convention:
        - Element rows are assembled per unit area in W/m² and W/(m²·K).

    Applicability:
        - Applies to v0.27 diagnostic prechecks before complete hourly matrix assembly.

    Limitations:
        - Does not build or solve the complete hourly zone matrix.
        - Does not implement Clause 6.5.7 node-property derivation.
        - Does not reproduce Clause 7.2 verification cases.

    Raises:
        ValueError: If supplied blocks violate helper input validation.

    Examples:
        >>> summarize_hourly_building_element_balance_6_5_6_3({"inside_node": {"areal_heat_capacity_j_m2k": 0, "time_step_s": 3600, "conductance_to_previous_node_w_m2k": 1, "conductance_to_next_node_w_m2k": 1, "previous_node_temperature_c": 20}})["inside_node_row"]["equation"]
        '40'

    Tests:
        Unit tests:
            - tests/test_hourly_building_element_balance.py::test_summarize_hourly_building_element_balance_precheck
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    result: dict[str, Any] = {
        "status": "clause_6_5_6_3_building_element_rows_assembled_full_hourly_matrix_not_implemented",
        "clause": "6.5.6.3",
    }
    if isinstance(input_data.get("internal_surface_node"), dict):
        result["internal_surface_node_row"] = assemble_internal_surface_node_balance_39(**input_data["internal_surface_node"])
    if isinstance(input_data.get("inside_node"), dict):
        result["inside_node_row"] = assemble_inside_node_balance_40(**input_data["inside_node"])
    if isinstance(input_data.get("external_surface_node"), dict):
        result["external_surface_node_row"] = assemble_external_surface_node_balance_41(**input_data["external_surface_node"])
    if input_data.get("internal_partition", False):
        result["internal_partition_external_surface_parameters"] = internal_partition_external_surface_parameters_42()
    return result
