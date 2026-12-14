"""Hourly method scaffold helpers for ISO 52016-1 Clause 6.5.

This module implements auditable aggregation and pre-solver helper functions
from the start of the hourly calculation procedure. It does not implement the
Clause 6.5.5 matrix thermal-balance solver or the full hourly node equations.
"""

from __future__ import annotations

import json
from pathlib import Path
from collections.abc import Mapping, Sequence
from typing import Any


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause65_hourly_method_scaffold.json"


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


def _as_positive_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number <= 0.0:
        raise ValueError(f"{name} must be greater than zero")
    return number


def _as_non_negative_int(value: int, name: str) -> int:
    if isinstance(value, bool):
        raise ValueError(f"{name} must be an integer")
    number = int(value)
    if number != value:
        raise ValueError(f"{name} must be an integer")
    if number < 0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _non_empty_non_negative_sequence(values: Sequence[float], name: str) -> list[float]:
    result = [_as_non_negative_float(value, f"{name}[{index}]") for index, value in enumerate(values)]
    if not result:
        raise ValueError(f"{name} must not be empty")
    return result


def _twelve_month_sequence(values: Sequence[float], name: str) -> list[float]:
    result = [_as_non_negative_float(value, f"{name}[{index}]") for index, value in enumerate(values)]
    if len(result) != 12:
        raise ValueError(f"{name} must contain exactly 12 monthly values")
    return result


def hourly_node_count(number_opaque_elements: int, number_windows_and_doors: int) -> dict[str, int]:
    """
    Summary:
        Calculate the number of hourly-method construction-element temperature nodes before matrix assembly.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.1
        Annex: None
        Equation/Table: node-count procedure from the hourly-method principle
        Audit ID: ISO52016_PROC_6_5_1_NODE_COUNT
        Normative status: normative procedure

    Mathematical form:
        N_nodes = 5 * N_opaque + 2 * N_windows_doors.

    Parameters:
        number_opaque_elements:
            Type: int
            Unit: count
            Meaning: Number of opaque construction elements represented by five nodes each.
            Valid range: integer >= 0
            Source: building geometry/input model
        number_windows_and_doors:
            Type: int
            Unit: count
            Meaning: Number of windows and doors represented by two nodes each.
            Valid range: integer >= 0
            Source: building geometry/input model

    Returns:
        Type: dict[str, int]
        Unit: count
        Meaning: Dictionary containing opaque node count, window/door node count, and total element-node count.

    Assumptions:
        - Opaque elements are represented by five nodes.
        - Windows and doors are represented by two nodes.

    Sign convention:
        - Counts are non-negative.

    Unit convention:
        - Counts are dimensionless integer quantities.

    Applicability:
        - Applies to Clause 6.5 hourly-method matrix-sizing prechecks.

    Limitations:
        - Does not assemble the matrix or calculate node temperatures.
        - Does not include additional zone air or system unknowns.

    Raises:
        ValueError: If either count is negative or not an integer.

    Examples:
        >>> hourly_node_count(2, 3)["total_element_nodes"]
        16

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_hourly_node_count_procedure
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    opaque = _as_non_negative_int(number_opaque_elements, "number_opaque_elements")
    transparent = _as_non_negative_int(number_windows_and_doors, "number_windows_and_doors")
    opaque_nodes = 5 * opaque
    transparent_nodes = 2 * transparent
    return {
        "opaque_element_nodes": opaque_nodes,
        "window_and_door_nodes": transparent_nodes,
        "total_element_nodes": opaque_nodes + transparent_nodes,
    }


def hourly_sensible_energy_need_month_kwh(hourly_loads_w: Sequence[float], time_interval_h: float = 1.0) -> float:
    """
    Summary:
        Calculate monthly sensible energy need from hourly sensible heating or cooling loads.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.2
        Annex: None
        Equation/Table: Equation (9)
        Audit ID: ISO52016_EQ_9
        Normative status: normative

    Mathematical form:
        Q_H/C,nd,m = 0.001 * sum_t(Phi_H/C,ld,t * Delta_t_h).

    Parameters:
        hourly_loads_w:
            Type: Sequence[float]
            Unit: W
            Meaning: Hourly sensible heating or cooling loads for one month and one thermally conditioned zone.
            Valid range: non-empty sequence; each value >= 0 W
            Source: future Clause 6.5.5 hourly thermal-balance solver or explicit validation input
        time_interval_h:
            Type: float
            Unit: h
            Meaning: Length of each calculation interval.
            Valid range: > 0 h; normally 1 h for the hourly method
            Source: input/schema

    Returns:
        Type: float
        Unit: kWh
        Meaning: Monthly sensible heating or cooling energy need.

    Assumptions:
        - The load sequence contains only the hours belonging to the considered month.
        - Loads are non-negative magnitudes for the selected mode.

    Sign convention:
        - Heating and cooling loads are represented as positive magnitudes in their respective modes.

    Unit convention:
        - W multiplied by h is converted to kWh using the factor 0.001.

    Applicability:
        - Applies to Clause 6.5.4.2 hourly sensible energy-need aggregation.

    Limitations:
        - Does not calculate hourly loads; it only aggregates explicit load values.
        - Does not apply system-season restrictions from Clause 6.5.2.

    Raises:
        ValueError: If the load sequence is empty, a load is negative, or the time interval is not positive.

    Examples:
        >>> hourly_sensible_energy_need_month_kwh([1000.0, 500.0])
        1.5

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_hourly_sensible_energy_need_month_equation_9
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    loads = _non_empty_non_negative_sequence(hourly_loads_w, "hourly_loads_w")
    delta_t_h = _as_positive_float(time_interval_h, "time_interval_h")
    return 0.001 * sum(load * delta_t_h for load in loads)


def hourly_latent_energy_need_month_kwh(hourly_latent_loads_w: Sequence[float], time_interval_h: float = 1.0) -> float:
    """
    Summary:
        Calculate monthly latent energy need for humidification or dehumidification from hourly latent loads.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.3
        Annex: None
        Equation/Table: Equation (11)
        Audit ID: ISO52016_EQ_11
        Normative status: normative

    Mathematical form:
        Q_HU/DHU,nd,m = 0.001 * sum_t(Phi_HU/DHU,ld,t * Delta_t_h).

    Parameters:
        hourly_latent_loads_w:
            Type: Sequence[float]
            Unit: W
            Meaning: Hourly latent humidification or dehumidification loads for one month and one zone.
            Valid range: non-empty sequence; each value >= 0 W
            Source: future Clause 6.5.14 latent-load calculation or explicit validation input
        time_interval_h:
            Type: float
            Unit: h
            Meaning: Length of each calculation interval.
            Valid range: > 0 h; normally 1 h for the hourly method
            Source: input/schema

    Returns:
        Type: float
        Unit: kWh
        Meaning: Monthly latent energy need for the selected humidity-control mode.

    Assumptions:
        - The latent load sequence contains only the considered month.
        - Loads are already calculated according to the selected humidification/dehumidification mode.

    Sign convention:
        - Humidification and dehumidification loads are represented as positive magnitudes in their respective modes.

    Unit convention:
        - W multiplied by h is converted to kWh using the factor 0.001.

    Applicability:
        - Applies to Clause 6.5.4.3 hourly latent energy-need aggregation.

    Limitations:
        - Does not calculate moisture loads or latent heat loads.
        - Does not apply season-length restrictions from Clause 6.5.2.

    Raises:
        ValueError: If the load sequence is empty, a load is negative, or the time interval is not positive.

    Examples:
        >>> hourly_latent_energy_need_month_kwh([100.0, 200.0])
        0.3

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_hourly_latent_energy_need_month_equation_11
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return hourly_sensible_energy_need_month_kwh(hourly_latent_loads_w, time_interval_h)


def hourly_energy_need_annual_kwh(monthly_needs_kwh: Sequence[float]) -> float:
    """
    Summary:
        Calculate annual hourly-method energy need from twelve monthly needs.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.2 and 6.5.4.3
        Annex: None
        Equation/Table: Equations (10) and (12)
        Audit ID: ISO52016_EQ_10 / ISO52016_EQ_12
        Normative status: normative

    Mathematical form:
        Q_nd,an = sum_m(Q_nd,m).

    Parameters:
        monthly_needs_kwh:
            Type: Sequence[float]
            Unit: kWh
            Meaning: Twelve monthly energy needs for one mode and zone.
            Valid range: exactly 12 values; each value >= 0 kWh
            Source: hourly_sensible_energy_need_month_kwh or hourly_latent_energy_need_month_kwh

    Returns:
        Type: float
        Unit: kWh
        Meaning: Annual energy need for the selected mode and zone.

    Assumptions:
        - The sequence covers the twelve months of the assessment year.
        - Any system-specific season restrictions were applied upstream if relevant.

    Sign convention:
        - Energy needs are non-negative mode-specific magnitudes.

    Unit convention:
        - Monthly and annual energy quantities are kWh.

    Applicability:
        - Applies to hourly-method annual aggregation for sensible or latent energy needs.

    Limitations:
        - Does not calculate monthly values.
        - Does not check chronological month labels.

    Raises:
        ValueError: If the sequence does not contain exactly twelve non-negative numeric values.

    Examples:
        >>> hourly_energy_need_annual_kwh([1.0] * 12)
        12.0

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_hourly_energy_need_annual_equations_10_and_12
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return sum(_twelve_month_sequence(monthly_needs_kwh, "monthly_needs_kwh"))


def design_zone_heating_load_w(hourly_heating_loads_w: Sequence[float]) -> float:
    """
    Summary:
        Calculate the design sensible heating load of one thermal zone as the maximum hourly heating load.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.5.2
        Annex: None
        Equation/Table: Equation (13)
        Audit ID: ISO52016_EQ_13
        Normative status: normative

    Mathematical form:
        Phi_H,ld,des,ztc,an = max_t(Phi_H,ld,ztc,t).

    Parameters:
        hourly_heating_loads_w:
            Type: Sequence[float]
            Unit: W
            Meaning: Hourly sensible heating load profile for the design period.
            Valid range: non-empty sequence; each value >= 0 W
            Source: future Clause 6.5.5 load calculation under design heating conditions

    Returns:
        Type: float
        Unit: W
        Meaning: Design sensible heating load for the thermal zone.

    Assumptions:
        - The input profile was generated under the relevant design heating climatic and operational conditions.
        - The profile is already mode-specific and non-negative.

    Sign convention:
        - Heating load is a positive heat-supply magnitude.

    Unit convention:
        - Loads are W.

    Applicability:
        - Applies to design sensible heating load extraction for one thermal zone.

    Limitations:
        - Does not generate design climatic data or solve the hourly heat balance.

    Raises:
        ValueError: If the profile is empty or contains negative values.

    Examples:
        >>> design_zone_heating_load_w([0.0, 750.0, 500.0])
        750.0

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_design_zone_heating_and_cooling_loads_equations_13_and_15
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return max(_non_empty_non_negative_sequence(hourly_heating_loads_w, "hourly_heating_loads_w"))


def design_zone_cooling_load_w(hourly_cooling_loads_w: Sequence[float]) -> float:
    """
    Summary:
        Calculate the design sensible cooling load of one thermal zone as the maximum hourly cooling load.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.5.4
        Annex: None
        Equation/Table: Equation (15)
        Audit ID: ISO52016_EQ_15
        Normative status: normative

    Mathematical form:
        Phi_C,ld,des,ztc,an = max_t(Phi_C,ld,ztc,t).

    Parameters:
        hourly_cooling_loads_w:
            Type: Sequence[float]
            Unit: W
            Meaning: Hourly sensible cooling load profile for the design period.
            Valid range: non-empty sequence; each value >= 0 W
            Source: future Clause 6.5.5 load calculation under design cooling conditions

    Returns:
        Type: float
        Unit: W
        Meaning: Design sensible cooling load for the thermal zone.

    Assumptions:
        - The input profile was generated under the relevant design cooling climatic and operational conditions.
        - The profile is already mode-specific and non-negative.

    Sign convention:
        - Cooling load is a positive heat-extraction magnitude.

    Unit convention:
        - Loads are W.

    Applicability:
        - Applies to design sensible cooling load extraction for one thermal zone.

    Limitations:
        - Does not generate design climatic data or solve the hourly heat balance.

    Raises:
        ValueError: If the profile is empty or contains negative values.

    Examples:
        >>> design_zone_cooling_load_w([0.0, 600.0, 900.0])
        900.0

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_design_zone_heating_and_cooling_loads_equations_13_and_15
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return max(_non_empty_non_negative_sequence(hourly_cooling_loads_w, "hourly_cooling_loads_w"))


def design_subsystem_load_w(zone_hourly_loads_w_by_zone: Mapping[str, Sequence[float]]) -> float:
    """
    Summary:
        Calculate design sensible subsystem load as the maximum of superposed zone hourly load profiles.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.5.3 and 6.5.4.5.5
        Annex: None
        Equation/Table: Equations (14) and (16)
        Audit ID: ISO52016_EQ_14 / ISO52016_EQ_16
        Normative status: normative

    Mathematical form:
        Phi_ld,des,ss,an = max_t(sum_ztc(Phi_ld,ztc,t)).

    Parameters:
        zone_hourly_loads_w_by_zone:
            Type: Mapping[str, Sequence[float]]
            Unit: W
            Meaning: Dictionary of zone identifiers to equal-length hourly sensible load profiles served by one subsystem.
            Valid range: non-empty mapping; each profile non-empty, equal length, and each value >= 0 W
            Source: future Clause 6.5.5 load calculation and subsystem attribution rules

    Returns:
        Type: float
        Unit: W
        Meaning: Design sensible load for the subsystem.

    Assumptions:
        - All zone profiles use the same time grid.
        - The subsystem serves the full provided zone load profiles unless attribution was applied upstream.

    Sign convention:
        - Heating or cooling subsystem load is a positive mode-specific magnitude.

    Unit convention:
        - All load profiles use W.

    Applicability:
        - Applies to design sensible heating or cooling subsystem loads where superposition across zones is required.

    Limitations:
        - Does not apply ISO 52000-1 attribution if a system covers only part of a zone.
        - Does not distinguish heating from cooling; the caller must provide the correct mode profile.

    Raises:
        ValueError: If the mapping is empty, profiles are empty, lengths differ, or any load is negative.

    Examples:
        >>> design_subsystem_load_w({'ZT1': [100.0, 200.0], 'ZT2': [200.0, 50.0]})
        300.0

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_design_subsystem_load_equations_14_and_16
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not zone_hourly_loads_w_by_zone:
        raise ValueError("zone_hourly_loads_w_by_zone must not be empty")
    profiles: list[list[float]] = []
    expected_length: int | None = None
    for zone_id, profile in zone_hourly_loads_w_by_zone.items():
        if not zone_id:
            raise ValueError("zone ids must be non-empty")
        values = _non_empty_non_negative_sequence(profile, f"zone_hourly_loads_w_by_zone[{zone_id}]")
        if expected_length is None:
            expected_length = len(values)
        elif len(values) != expected_length:
            raise ValueError("all zone hourly load profiles must have the same length")
        profiles.append(values)
    return max(sum(profile[index] for profile in profiles) for index in range(expected_length or 0))


def design_humidification_moisture_load_kg_s(hourly_moisture_loads_kg_s: Sequence[float]) -> float:
    """
    Summary:
        Calculate the design humidification moisture load as the maximum hourly moisture supply load.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.5.6
        Annex: None
        Equation/Table: Equation (17)
        Audit ID: ISO52016_EQ_17
        Normative status: normative

    Mathematical form:
        G_HU,ld,des,ztc,an = max_t(G_HU,ld,ztc,t).

    Parameters:
        hourly_moisture_loads_kg_s:
            Type: Sequence[float]
            Unit: kg/s
            Meaning: Hourly humidification moisture supply load profile for the design period.
            Valid range: non-empty sequence; each value >= 0 kg/s
            Source: future Clause 6.5.14 moisture calculation under design conditions

    Returns:
        Type: float
        Unit: kg/s
        Meaning: Design humidification moisture load for the thermal zone.

    Assumptions:
        - The input profile represents humidification moisture supply only.
        - Design climatic and use conditions were applied upstream.

    Sign convention:
        - Moisture supply is reported as a positive magnitude.

    Unit convention:
        - Moisture loads are kg/s.

    Applicability:
        - Applies to design humidification moisture-load extraction.

    Limitations:
        - Does not calculate humidity balance or supply-air state.

    Raises:
        ValueError: If the profile is empty or contains negative values.

    Examples:
        >>> design_humidification_moisture_load_kg_s([0.001, 0.002])
        0.002

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_design_moisture_and_latent_loads_equations_17_to_20
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return max(_non_empty_non_negative_sequence(hourly_moisture_loads_kg_s, "hourly_moisture_loads_kg_s"))


def design_dehumidification_moisture_load_kg_s(hourly_moisture_loads_kg_s: Sequence[float]) -> float:
    """
    Summary:
        Calculate the design dehumidification moisture load as the maximum hourly moisture removal load.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.5.6
        Annex: None
        Equation/Table: Equation (18)
        Audit ID: ISO52016_EQ_18
        Normative status: normative

    Mathematical form:
        G_DHU,ld,des,ztc,an = max_t(G_DHU,ld,ztc,t).

    Parameters:
        hourly_moisture_loads_kg_s:
            Type: Sequence[float]
            Unit: kg/s
            Meaning: Hourly dehumidification moisture removal load profile for the design period.
            Valid range: non-empty sequence; each value >= 0 kg/s
            Source: future Clause 6.5.14 moisture calculation under design conditions

    Returns:
        Type: float
        Unit: kg/s
        Meaning: Design dehumidification moisture load for the thermal zone.

    Assumptions:
        - The input profile represents dehumidification moisture removal only.
        - Design climatic and use conditions were applied upstream.

    Sign convention:
        - Moisture removal is reported as a positive magnitude.

    Unit convention:
        - Moisture loads are kg/s.

    Applicability:
        - Applies to design dehumidification moisture-load extraction.

    Limitations:
        - Does not calculate humidity balance or supply-air state.

    Raises:
        ValueError: If the profile is empty or contains negative values.

    Examples:
        >>> design_dehumidification_moisture_load_kg_s([0.001, 0.003])
        0.003

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_design_moisture_and_latent_loads_equations_17_to_20
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return max(_non_empty_non_negative_sequence(hourly_moisture_loads_kg_s, "hourly_moisture_loads_kg_s"))


def design_latent_humidification_load_w(hourly_latent_loads_w: Sequence[float]) -> float:
    """
    Summary:
        Calculate the design latent heat load for humidification as the maximum hourly latent humidification load.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.5.6
        Annex: None
        Equation/Table: Equation (19)
        Audit ID: ISO52016_EQ_19
        Normative status: normative

    Mathematical form:
        Phi_HU,ld,des,ztc,an = max_t(Phi_HU,ld,ztc,t).

    Parameters:
        hourly_latent_loads_w:
            Type: Sequence[float]
            Unit: W
            Meaning: Hourly latent humidification heat-load profile.
            Valid range: non-empty sequence; each value >= 0 W
            Source: future Clause 6.5.14 latent-load calculation under design conditions

    Returns:
        Type: float
        Unit: W
        Meaning: Design latent heat load for humidification.

    Assumptions:
        - The profile represents humidification latent heat load only.
        - Design climatic and use conditions were applied upstream.

    Sign convention:
        - Latent heat load is reported as a positive magnitude.

    Unit convention:
        - Heat loads are W.

    Applicability:
        - Applies to design humidification latent-load extraction.

    Limitations:
        - Does not convert from moisture flow to latent heat load.

    Raises:
        ValueError: If the profile is empty or contains negative values.

    Examples:
        >>> design_latent_humidification_load_w([100.0, 250.0])
        250.0

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_design_moisture_and_latent_loads_equations_17_to_20
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return max(_non_empty_non_negative_sequence(hourly_latent_loads_w, "hourly_latent_loads_w"))


def design_latent_dehumidification_load_w(hourly_latent_loads_w: Sequence[float]) -> float:
    """
    Summary:
        Calculate the design latent heat load for dehumidification as the maximum hourly latent dehumidification load.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.5.6
        Annex: None
        Equation/Table: Equation (20)
        Audit ID: ISO52016_EQ_20
        Normative status: normative

    Mathematical form:
        Phi_DHU,ld,des,ztc,an = max_t(Phi_DHU,ld,ztc,t).

    Parameters:
        hourly_latent_loads_w:
            Type: Sequence[float]
            Unit: W
            Meaning: Hourly latent dehumidification heat-load profile.
            Valid range: non-empty sequence; each value >= 0 W
            Source: future Clause 6.5.14 latent-load calculation under design conditions

    Returns:
        Type: float
        Unit: W
        Meaning: Design latent heat load for dehumidification.

    Assumptions:
        - The profile represents dehumidification latent heat load only.
        - Design climatic and use conditions were applied upstream.

    Sign convention:
        - Latent heat load is reported as a positive magnitude.

    Unit convention:
        - Heat loads are W.

    Applicability:
        - Applies to design dehumidification latent-load extraction.

    Limitations:
        - Does not convert from moisture flow to latent heat load.

    Raises:
        ValueError: If the profile is empty or contains negative values.

    Examples:
        >>> design_latent_dehumidification_load_w([100.0, 300.0])
        300.0

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_design_moisture_and_latent_loads_equations_17_to_20
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return max(_non_empty_non_negative_sequence(hourly_latent_loads_w, "hourly_latent_loads_w"))


def design_supply_air_moisture_content_delta_kg_kg(
    moisture_load_kg_s: float,
    air_density_kg_m3: float,
    mechanical_air_volume_flow_m3_s: float,
) -> float:
    """
    Summary:
        Calculate the design supply-air moisture-content increase or decrease relative to external air.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.4.5.6
        Annex: None
        Equation/Table: Equations (21) and (22)
        Audit ID: ISO52016_EQ_21 / ISO52016_EQ_22
        Normative status: normative

    Mathematical form:
        Delta_x_a,sup = G_ld / (rho_a * q_V,mech).

    Parameters:
        moisture_load_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Design humidification or dehumidification moisture load at the critical time interval.
            Valid range: >= 0 kg/s
            Source: design_humidification_moisture_load_kg_s or design_dehumidification_moisture_load_kg_s
        air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Air density used for the supply-air mass-flow conversion.
            Valid range: > 0 kg/m3
            Source: Table 20 or explicit altitude-adjusted input
        mechanical_air_volume_flow_m3_s:
            Type: float
            Unit: m3/s
            Meaning: Mechanical supply-air volume flow at the critical time interval.
            Valid range: > 0 m3/s
            Source: EPB M5-5/M5-6 route or explicit input

    Returns:
        Type: float
        Unit: kg/kg dry air
        Meaning: Required moisture-content increase for humidification or decrease for dehumidification.

    Assumptions:
        - The critical design time interval was selected upstream.
        - The same algebra applies to the humidification increase and dehumidification decrease magnitudes.

    Sign convention:
        - Returned delta is a non-negative magnitude.

    Unit convention:
        - kg/s divided by kg/m3 and m3/s gives kg/kg dry air.

    Applicability:
        - Applies to design supply-air humidity-condition sizing helpers in Clause 6.5.4.5.6.

    Limitations:
        - Does not calculate the actual required supply-air moisture content.
        - Does not select the critical design hour.

    Raises:
        ValueError: If moisture load is negative or either denominator input is not positive.

    Examples:
        >>> round(design_supply_air_moisture_content_delta_kg_kg(0.002, 1.2, 0.5), 6)
        0.003333

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_design_supply_air_moisture_delta_equations_21_and_22
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    load = _as_non_negative_float(moisture_load_kg_s, "moisture_load_kg_s")
    rho = _as_positive_float(air_density_kg_m3, "air_density_kg_m3")
    qv = _as_positive_float(mechanical_air_volume_flow_m3_s, "mechanical_air_volume_flow_m3_s")
    return load / (rho * qv)


def carry_forward_hourly_temperature_state_c(
    internal_air_temperature_c: float,
    element_node_temperatures_c: Mapping[str, float],
) -> dict[str, Any]:
    """
    Summary:
        Carry the calculated hourly air and element-node temperatures forward as previous-state values.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5.2
        Annex: None
        Equation/Table: Equation (23)
        Audit ID: ISO52016_EQ_23
        Normative status: normative

    Mathematical form:
        theta_int,a,(t+1)-1 = theta_int,a,t and theta_pl,el,(t+1)-1 = theta_pl,el,t.

    Parameters:
        internal_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Calculated internal air temperature for the current time interval.
            Valid range: numeric
            Source: future Clause 6.5.5.3 matrix solution
        element_node_temperatures_c:
            Type: Mapping[str, float]
            Unit: °C
            Meaning: Calculated construction-element node temperatures keyed by node identifier.
            Valid range: non-empty or empty mapping; each value numeric
            Source: future Clause 6.5.5.3 matrix solution

    Returns:
        Type: dict[str, Any]
        Unit: °C values
        Meaning: Previous-state values to be used at the next time interval.

    Assumptions:
        - The input temperatures are already the accepted current-interval temperatures.
        - Node identifiers are stable across time intervals.

    Sign convention:
        - Temperatures are Celsius values and may be below or above zero.

    Unit convention:
        - Temperatures are °C; no Kelvin conversion is performed.

    Applicability:
        - Applies to the hourly-method state carry-forward step after a free-floating or conditioned solution.

    Limitations:
        - Does not solve the current time interval.
        - Does not validate physical plausibility of node temperatures.

    Raises:
        ValueError: If node identifiers are empty or node temperatures are non-numeric.

    Examples:
        >>> carry_forward_hourly_temperature_state_c(20.0, {'wall_1_node_1': 18.0})['previous_internal_air_temperature_c']
        20.0

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_carry_forward_temperature_state_equation_23
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    air = _as_float(internal_air_temperature_c, "internal_air_temperature_c")
    nodes: dict[str, float] = {}
    for node_id, value in element_node_temperatures_c.items():
        if not node_id:
            raise ValueError("node identifiers must be non-empty")
        nodes[str(node_id)] = _as_float(value, f"element_node_temperatures_c[{node_id}]")
    return {
        "previous_internal_air_temperature_c": air,
        "previous_element_node_temperatures_c": nodes,
    }


def free_floating_within_setpoints_result(
    free_floating_operative_temperature_c: float,
    heating_setpoint_c: float,
    cooling_setpoint_c: float,
) -> dict[str, float | bool]:
    """
    Summary:
        Return the zero-load actual-temperature result when the free-floating operative temperature is within set-points.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5.2
        Annex: None
        Equation/Table: Equation (24)
        Audit ID: ISO52016_EQ_24
        Normative status: normative

    Mathematical form:
        If theta_set,H <= theta_op,0 <= theta_set,C, then Phi_HC,ld = 0 and theta_op,ac = theta_op,0.

    Parameters:
        free_floating_operative_temperature_c:
            Type: float
            Unit: °C
            Meaning: Operative temperature calculated with zero heating/cooling load.
            Valid range: numeric
            Source: future Clause 6.5.5.3 free-floating matrix solution
        heating_setpoint_c:
            Type: float
            Unit: °C
            Meaning: Heating operative-temperature set-point.
            Valid range: numeric and <= cooling_setpoint_c
            Source: EPB M1-6/input schedule
        cooling_setpoint_c:
            Type: float
            Unit: °C
            Meaning: Cooling operative-temperature set-point.
            Valid range: numeric and >= heating_setpoint_c
            Source: EPB M1-6/input schedule

    Returns:
        Type: dict[str, float | bool]
        Unit: W and °C
        Meaning: Whether Equation (24) applies, the zero heating/cooling load, and the actual operative temperature if applicable.

    Assumptions:
        - Heating and cooling set-points are ordered consistently.
        - The free-floating operative temperature was calculated upstream.

    Sign convention:
        - Heating/cooling load is zero when the operative temperature is inside the set-point band.

    Unit convention:
        - Load is W and temperatures are °C.

    Applicability:
        - Applies to the first branch of the Clause 6.5.5.2 hourly load-control procedure.

    Limitations:
        - Does not calculate upper/lower bounded loads when the free-floating temperature is outside the set-point band.

    Raises:
        ValueError: If cooling set-point is below heating set-point or inputs are non-numeric.

    Examples:
        >>> free_floating_within_setpoints_result(22.0, 20.0, 26.0)['equation_24_applies']
        True

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_free_floating_within_setpoints_equation_24
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    theta_0 = _as_float(free_floating_operative_temperature_c, "free_floating_operative_temperature_c")
    theta_h = _as_float(heating_setpoint_c, "heating_setpoint_c")
    theta_c = _as_float(cooling_setpoint_c, "cooling_setpoint_c")
    if theta_c < theta_h:
        raise ValueError("cooling_setpoint_c must be greater than or equal to heating_setpoint_c")
    applies = theta_h <= theta_0 <= theta_c
    return {
        "equation_24_applies": applies,
        "heating_or_cooling_load_w": 0.0 if applies else float("nan"),
        "actual_operative_temperature_c": theta_0 if applies else float("nan"),
    }


def get_hourly_method_scaffold_metadata() -> dict[str, Any]:
    """
    Summary:
        Load metadata for the Clause 6.5 hourly-method scaffold implementation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5
        Annex: None
        Equation/Table: metadata for Equations (9)–(24) and selected procedures
        Audit ID: ISO52016_DATA_6_5_HOURLY_METHOD_SCAFFOLD
        Normative status: implementation metadata

    Mathematical form:
        No calculation; load JSON metadata.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function has no parameters.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata
        Meaning: Traceability metadata for implemented Clause 6.5 scaffold rows and unresolved hourly solver scope.

    Assumptions:
        - The package data file is present in the data folder.

    Sign convention:
        - Not applicable.

    Unit convention:
        - Metadata preserves units as text.

    Applicability:
        - Applies to documentation, audit reports, and runner summaries.

    Limitations:
        - Metadata is not itself an implementation of the hourly thermal-balance solver.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is invalid JSON.

    Examples:
        >>> 'implemented_equations' in get_hourly_method_scaffold_metadata()
        True

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_get_hourly_method_scaffold_metadata
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))


def summarize_hourly_method_scaffold_6_5(input_data: Mapping[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run a compact Clause 6.5 hourly-method scaffold precheck from explicit input profiles.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.1, 6.5.4, and 6.5.5.2
        Annex: None
        Equation/Table: selected scaffold around Equations (9)–(24)
        Audit ID: ISO52016_PROC_6_5_HOURLY_METHOD_SCAFFOLD_SUMMARY
        Normative status: implementation scaffold

    Mathematical form:
        Apply node-count, monthly/annual aggregation, design maxima, moisture delta, and zero-load branch helpers where inputs are provided.

    Parameters:
        input_data:
            Type: Mapping[str, Any]
            Unit: mixed
            Meaning: Explicit profiles and scalar inputs for the hourly scaffold precheck.
            Valid range: keys documented in examples/minimal_case_example.json
            Source: user-facing JSON input

    Returns:
        Type: dict[str, Any]
        Unit: mixed
        Meaning: Precheck results for the implemented Clause 6.5 scaffold functions.

    Assumptions:
        - Input profiles are explicit; no hourly heat-balance solution is inferred.
        - Missing optional blocks are skipped.

    Sign convention:
        - Loads and needs are non-negative mode-specific magnitudes.

    Unit convention:
        - Loads use W, moisture flow uses kg/s, air flow uses m3/s, and energy uses kWh.

    Applicability:
        - Applies to package smoke tests and auditable prechecks before the full hourly solver is implemented.

    Limitations:
        - Does not assemble or solve the Clause 6.5.5 matrix equations.
        - Does not generate hourly weather, schedules, or dynamic-control states.

    Raises:
        ValueError: If provided profiles or scalar values violate function-level validation rules.

    Examples:
        >>> summarize_hourly_method_scaffold_6_5({'number_opaque_elements': 1, 'number_windows_and_doors': 1})['node_count']['total_element_nodes']
        7

    Tests:
        Unit tests:
            - tests/test_hourly_method.py::test_summarize_hourly_method_scaffold
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    result: dict[str, Any] = {
        "status": "clause_6_5_hourly_scaffold_precheck_completed_no_matrix_solver",
        "implemented_scope": "node counts, hourly-to-monthly aggregation, annual aggregation, design maxima, moisture delta, and zero-load set-point branch",
        "not_implemented_scope": "Clause 6.5.5 matrix solver, node equations, full hourly balance, hourly weather preprocessing, schedules, and dynamic controls",
    }
    if "number_opaque_elements" in input_data or "number_windows_and_doors" in input_data:
        result["node_count"] = hourly_node_count(
            input_data.get("number_opaque_elements", 0),
            input_data.get("number_windows_and_doors", 0),
        )
    time_interval_h = float(input_data.get("time_interval_h", 1.0))
    if "sensible_hourly_loads_w" in input_data:
        result["monthly_sensible_energy_need_kwh"] = hourly_sensible_energy_need_month_kwh(input_data["sensible_hourly_loads_w"], time_interval_h)
    if "latent_hourly_loads_w" in input_data:
        result["monthly_latent_energy_need_kwh"] = hourly_latent_energy_need_month_kwh(input_data["latent_hourly_loads_w"], time_interval_h)
    if "monthly_sensible_needs_kwh" in input_data:
        result["annual_sensible_energy_need_kwh"] = hourly_energy_need_annual_kwh(input_data["monthly_sensible_needs_kwh"])
    if "monthly_latent_needs_kwh" in input_data:
        result["annual_latent_energy_need_kwh"] = hourly_energy_need_annual_kwh(input_data["monthly_latent_needs_kwh"])
    if "hourly_heating_loads_w" in input_data:
        result["design_zone_heating_load_w"] = design_zone_heating_load_w(input_data["hourly_heating_loads_w"])
    if "hourly_cooling_loads_w" in input_data:
        result["design_zone_cooling_load_w"] = design_zone_cooling_load_w(input_data["hourly_cooling_loads_w"])
    if "subsystem_hourly_heating_loads_w_by_zone" in input_data:
        result["design_subsystem_heating_load_w"] = design_subsystem_load_w(input_data["subsystem_hourly_heating_loads_w_by_zone"])
    if "subsystem_hourly_cooling_loads_w_by_zone" in input_data:
        result["design_subsystem_cooling_load_w"] = design_subsystem_load_w(input_data["subsystem_hourly_cooling_loads_w_by_zone"])
    if "hourly_humidification_moisture_loads_kg_s" in input_data:
        result["design_humidification_moisture_load_kg_s"] = design_humidification_moisture_load_kg_s(input_data["hourly_humidification_moisture_loads_kg_s"])
    if "hourly_dehumidification_moisture_loads_kg_s" in input_data:
        result["design_dehumidification_moisture_load_kg_s"] = design_dehumidification_moisture_load_kg_s(input_data["hourly_dehumidification_moisture_loads_kg_s"])
    if "hourly_latent_humidification_loads_w" in input_data:
        result["design_latent_humidification_load_w"] = design_latent_humidification_load_w(input_data["hourly_latent_humidification_loads_w"])
    if "hourly_latent_dehumidification_loads_w" in input_data:
        result["design_latent_dehumidification_load_w"] = design_latent_dehumidification_load_w(input_data["hourly_latent_dehumidification_loads_w"])
    if {"design_moisture_load_kg_s", "air_density_kg_m3", "mechanical_air_volume_flow_m3_s"}.issubset(input_data):
        result["design_supply_air_moisture_content_delta_kg_kg"] = design_supply_air_moisture_content_delta_kg_kg(
            input_data["design_moisture_load_kg_s"],
            input_data["air_density_kg_m3"],
            input_data["mechanical_air_volume_flow_m3_s"],
        )
    if {"internal_air_temperature_c", "element_node_temperatures_c"}.issubset(input_data):
        result["carried_forward_state"] = carry_forward_hourly_temperature_state_c(
            input_data["internal_air_temperature_c"],
            input_data["element_node_temperatures_c"],
        )
    if {"free_floating_operative_temperature_c", "heating_setpoint_c", "cooling_setpoint_c"}.issubset(input_data):
        result["free_floating_setpoint_branch"] = free_floating_within_setpoints_result(
            input_data["free_floating_operative_temperature_c"],
            input_data["heating_setpoint_c"],
            input_data["cooling_setpoint_c"],
        )
    return result
