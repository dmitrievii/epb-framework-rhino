"""Hourly load-control helper functions for ISO 52016-1 Clause 6.5.5.

This module implements the auditable algebraic load-control layer around the
future hourly matrix solver. It does not solve the Clause 6.5.6 node-temperature
matrix; all free-floating and upper-trial operative temperatures are explicit
inputs from an upstream solver or validation fixture.
"""

from __future__ import annotations

import json
from pathlib import Path
from collections.abc import Mapping, Sequence
from typing import Any


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause655_hourly_load_control_start.json"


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


def _validate_setpoint_band(heating_setpoint_c: float, cooling_setpoint_c: float) -> tuple[float, float]:
    heating = _as_float(heating_setpoint_c, "heating_setpoint_c")
    cooling = _as_float(cooling_setpoint_c, "cooling_setpoint_c")
    if heating > cooling:
        raise ValueError("heating_setpoint_c must be less than or equal to cooling_setpoint_c")
    return heating, cooling


def _validate_available_powers(available_heating_power_w: float, available_cooling_power_w: float) -> tuple[float, float]:
    heating = _as_non_negative_float(available_heating_power_w, "available_heating_power_w")
    cooling = _as_float(available_cooling_power_w, "available_cooling_power_w")
    if cooling > 0.0:
        raise ValueError("available_cooling_power_w must be less than or equal to zero for combined-load sign convention")
    return heating, cooling


def select_required_operative_setpoint_c(
    free_floating_operative_temperature_c: float,
    heating_setpoint_c: float,
    cooling_setpoint_c: float,
) -> dict[str, Any]:
    """
    Summary:
        Select the hourly operative temperature set-point that applies after the free-floating check fails.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5.2
        Annex: None
        Equation/Table: Equation (25)
        Audit ID: ISO52016_EQ_25
        Normative status: normative

    Mathematical form:
        If theta_op,0 > theta_set,C use theta_op,set = theta_set,C; if theta_op,0 < theta_set,H use theta_op,set = theta_set,H.

    Parameters:
        free_floating_operative_temperature_c:
            Type: float
            Unit: °C
            Meaning: Operative temperature calculated with zero heating/cooling load.
            Valid range: numeric
            Source: upstream Clause 6.5.5.3 / 6.5.6 temperature solution
        heating_setpoint_c:
            Type: float
            Unit: °C
            Meaning: Hourly heating operative-temperature set-point.
            Valid range: numeric and <= cooling_setpoint_c
            Source: EPB M1-6 or explicit input
        cooling_setpoint_c:
            Type: float
            Unit: °C
            Meaning: Hourly cooling operative-temperature set-point.
            Valid range: numeric and >= heating_setpoint_c
            Source: EPB M1-6 or explicit input

    Returns:
        Type: dict[str, Any]
        Unit: °C and mode label
        Meaning: Selected mode, selected set-point, and whether Equation (25) applies.

    Assumptions:
        - The zero-load/free-floating branch from Equation (24) has already been checked.
        - The heating set-point is not greater than the cooling set-point.

    Sign convention:
        - Heating mode is selected below the lower set-point; cooling mode is selected above the upper set-point.

    Unit convention:
        - Temperatures are Celsius temperature differences and set-points.

    Applicability:
        - Applies only to the Clause 6.5.5.2 Step 2 load-control branch.

    Limitations:
        - Does not calculate the free-floating temperature.
        - Does not decide available-power sufficiency.

    Raises:
        ValueError: If the set-point band is invalid or any input is non-numeric.

    Examples:
        >>> select_required_operative_setpoint_c(28.0, 20.0, 26.0)["mode"]
        'cooling'

    Tests:
        Unit tests:
            - tests/test_hourly_load_control.py::test_select_required_operative_setpoint_equation_25
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    free = _as_float(free_floating_operative_temperature_c, "free_floating_operative_temperature_c")
    heating, cooling = _validate_setpoint_band(heating_setpoint_c, cooling_setpoint_c)
    if free > cooling:
        return {"equation_25_applies": True, "mode": "cooling", "operative_setpoint_c": cooling}
    if free < heating:
        return {"equation_25_applies": True, "mode": "heating", "operative_setpoint_c": heating}
    return {"equation_25_applies": False, "mode": "free_floating_within_setpoints", "operative_setpoint_c": free}


def upper_trial_load_w(
    mode: str,
    useful_floor_area_m2: float,
    available_power_w: float | None = None,
    fallback_specific_load_w_m2: float = 10.0,
) -> float:
    """
    Summary:
        Determine the upper trial heating or cooling load used for the second operative-temperature calculation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5.2
        Annex: None
        Equation/Table: Equation (26)
        Audit ID: ISO52016_EQ_26
        Normative status: normative

    Mathematical form:
        Phi_HC,upper = Phi_HC,avail if available; otherwise use an explicit mode-signed fallback specific load times area.

    Parameters:
        mode:
            Type: str
            Unit: dimensionless
            Meaning: Selected load-control mode, either heating or cooling.
            Valid range: heating | cooling
            Source: Equation (25) branch selection
        useful_floor_area_m2:
            Type: float
            Unit: m²
            Meaning: Useful floor area of the thermal zone.
            Valid range: >= 0 m²
            Source: Clause 6.4.3 / input model
        available_power_w:
            Type: float | None
            Unit: W
            Meaning: Available mode-signed heating/cooling power if explicitly known.
            Valid range: heating >= 0 W; cooling <= 0 W; None allowed
            Source: EPB M3-1/M4-1 or explicit input
        fallback_specific_load_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Explicit fallback specific trial load multiplied by useful floor area when available power is absent.
            Valid range: >= 0 W/m²
            Source: explicit input; ISO formula marker gives 10 times useful floor area

    Returns:
        Type: float
        Unit: W
        Meaning: Mode-signed upper trial load; positive for heating and negative for cooling.

    Assumptions:
        - Cooling is represented as a negative combined heating/cooling load.
        - The fallback specific load is explicit in the input and not silently selected from national choices.

    Sign convention:
        - Heating load is positive; cooling load is negative in the combined Phi_HC convention.

    Unit convention:
        - W/m² times m² gives W.

    Applicability:
        - Applies to Clause 6.5.5.2 Step 2 before calculating the upper-trial operative temperature.

    Limitations:
        - Does not calculate the upper-trial operative temperature.
        - The standard text expresses the fallback compactly; this function makes the W/m² interpretation explicit and auditable.

    Raises:
        ValueError: If mode, sign convention, area, or fallback value is invalid.

    Examples:
        >>> upper_trial_load_w('cooling', 50.0, fallback_specific_load_w_m2=10.0)
        -500.0

    Tests:
        Unit tests:
            - tests/test_hourly_load_control.py::test_upper_trial_load_equation_26
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    mode_normalized = str(mode).lower().strip()
    if mode_normalized not in {"heating", "cooling"}:
        raise ValueError("mode must be 'heating' or 'cooling'")
    area = _as_non_negative_float(useful_floor_area_m2, "useful_floor_area_m2")
    fallback = _as_non_negative_float(fallback_specific_load_w_m2, "fallback_specific_load_w_m2")
    if available_power_w is not None:
        available = _as_float(available_power_w, "available_power_w")
        if mode_normalized == "heating" and available < 0.0:
            raise ValueError("available_power_w for heating must be greater than or equal to zero")
        if mode_normalized == "cooling" and available > 0.0:
            raise ValueError("available_power_w for cooling must be less than or equal to zero")
        return available
    magnitude = fallback * area
    return magnitude if mode_normalized == "heating" else -magnitude


def unrestricted_load_to_setpoint_w(
    upper_trial_load_w_value: float,
    required_operative_setpoint_c: float,
    free_floating_operative_temperature_c: float,
    upper_trial_operative_temperature_c: float,
) -> float:
    """
    Summary:
        Calculate the unrestricted hourly heating/cooling load needed to reach the required operative set-point.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5.2
        Annex: None
        Equation/Table: Equation (27)
        Audit ID: ISO52016_EQ_27
        Normative status: normative

    Mathematical form:
        Phi_HC,ld,un = Phi_HC,upper * (theta_op,set - theta_op,0) / (theta_op,upper - theta_op,0).

    Parameters:
        upper_trial_load_w_value:
            Type: float
            Unit: W
            Meaning: Mode-signed upper trial heating/cooling load.
            Valid range: non-zero numeric with sign matching selected mode
            Source: Equation (26)
        required_operative_setpoint_c:
            Type: float
            Unit: °C
            Meaning: Required operative temperature set-point selected for heating or cooling.
            Valid range: numeric
            Source: Equation (25)
        free_floating_operative_temperature_c:
            Type: float
            Unit: °C
            Meaning: Operative temperature from the zero-load/free-floating calculation.
            Valid range: numeric
            Source: Clause 6.5.5 Step 1 / upstream solver
        upper_trial_operative_temperature_c:
            Type: float
            Unit: °C
            Meaning: Operative temperature calculated using the upper trial load.
            Valid range: numeric and not equal to free_floating_operative_temperature_c
            Source: future Clause 6.5.6 matrix solution or explicit validation input

    Returns:
        Type: float
        Unit: W
        Meaning: Mode-signed unrestricted load required to reach the selected set-point.

    Assumptions:
        - The response between the zero-load and upper-load calculations is treated by linear interpolation.
        - The upstream solver supplied both operative-temperature states.

    Sign convention:
        - Positive result denotes heating; negative result denotes cooling.

    Unit convention:
        - Temperature ratios are dimensionless and multiply W.

    Applicability:
        - Applies to Clause 6.5.5.2 Step 2 load interpolation.

    Limitations:
        - Does not verify that the selected set-point is physically bracketed by the two calculated temperatures.
        - Does not solve the thermal-balance matrix.

    Raises:
        ValueError: If the upper and free-floating operative temperatures are equal.

    Examples:
        >>> unrestricted_load_to_setpoint_w(-1500.0, 26.0, 28.0, 25.0)
        -1000.0

    Tests:
        Unit tests:
            - tests/test_hourly_load_control.py::test_unrestricted_load_equation_27
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    upper_load = _as_float(upper_trial_load_w_value, "upper_trial_load_w_value")
    setpoint = _as_float(required_operative_setpoint_c, "required_operative_setpoint_c")
    free = _as_float(free_floating_operative_temperature_c, "free_floating_operative_temperature_c")
    upper_temp = _as_float(upper_trial_operative_temperature_c, "upper_trial_operative_temperature_c")
    denominator = upper_temp - free
    if denominator == 0.0:
        raise ValueError("upper_trial_operative_temperature_c must differ from free_floating_operative_temperature_c")
    return upper_load * (setpoint - free) / denominator


def sufficient_power_load_control_result(
    unrestricted_load_w: float,
    available_heating_power_w: float,
    available_cooling_power_w: float,
    required_operative_setpoint_c: float,
) -> dict[str, Any]:
    """
    Summary:
        Apply the sufficient-power branch for the hourly combined heating/cooling load and actual operative temperature.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5.2
        Annex: None
        Equation/Table: Equations (28) and (29)
        Audit ID: ISO52016_EQ_28; ISO52016_EQ_29
        Normative status: normative

    Mathematical form:
        If Phi_C,avail <= Phi_HC,ld,un <= Phi_H,avail, then Phi_HC,ld = Phi_HC,ld,un and theta_op,ac = theta_op,set.

    Parameters:
        unrestricted_load_w:
            Type: float
            Unit: W
            Meaning: Mode-signed unrestricted heating/cooling load.
            Valid range: numeric
            Source: Equation (27)
        available_heating_power_w:
            Type: float
            Unit: W
            Meaning: Maximum available heating power.
            Valid range: >= 0 W
            Source: EPB M3-1 or explicit input
        available_cooling_power_w:
            Type: float
            Unit: W
            Meaning: Maximum available cooling power in combined-load sign convention.
            Valid range: <= 0 W
            Source: EPB M4-1 or explicit input
        required_operative_setpoint_c:
            Type: float
            Unit: °C
            Meaning: Selected operative temperature set-point.
            Valid range: numeric
            Source: Equation (25)

    Returns:
        Type: dict[str, Any]
        Unit: W and °C
        Meaning: Applicability flag and, if sufficient, the actual combined load and actual operative temperature.

    Assumptions:
        - Cooling available power is represented as a negative combined load.
        - Node-state carry-forward is handled by the existing Equation (23) helper.

    Sign convention:
        - Positive combined load is heating; negative combined load is cooling.

    Unit convention:
        - Loads are W and temperatures are °C.

    Applicability:
        - Applies to Clause 6.5.5.2 Step 3 after unrestricted load calculation.

    Limitations:
        - Does not store construction-node temperatures; use the carry-forward helper for state transfer.
        - Does not calculate unrestricted load.

    Raises:
        ValueError: If available-power signs are inconsistent with the combined-load convention.

    Examples:
        >>> sufficient_power_load_control_result(-1000.0, 2000.0, -1500.0, 26.0)["equation_28_applies"]
        True

    Tests:
        Unit tests:
            - tests/test_hourly_load_control.py::test_sufficient_power_result_equations_28_29
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    unrestricted = _as_float(unrestricted_load_w, "unrestricted_load_w")
    heating, cooling = _validate_available_powers(available_heating_power_w, available_cooling_power_w)
    setpoint = _as_float(required_operative_setpoint_c, "required_operative_setpoint_c")
    applies = cooling <= unrestricted <= heating
    if not applies:
        return {"equation_28_applies": False, "combined_heating_cooling_load_w": None, "actual_operative_temperature_c": None}
    return {"equation_28_applies": True, "combined_heating_cooling_load_w": unrestricted, "actual_operative_temperature_c": setpoint}


def insufficient_power_load_control_result(
    unrestricted_load_w: float,
    available_heating_power_w: float,
    available_cooling_power_w: float,
    upper_trial_operative_temperature_c: float,
) -> dict[str, Any]:
    """
    Summary:
        Apply the insufficient-power branch for hourly heating/cooling load control.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5.2
        Annex: None
        Equation/Table: Equations (30), (31), and (32)
        Audit ID: ISO52016_EQ_30; ISO52016_EQ_31; ISO52016_EQ_32
        Normative status: normative

    Mathematical form:
        If Phi_HC,ld,un > 0 use available heating power; if Phi_HC,ld,un < 0 use available cooling power and theta_op = theta_op,upper.

    Parameters:
        unrestricted_load_w:
            Type: float
            Unit: W
            Meaning: Mode-signed unrestricted heating/cooling load.
            Valid range: non-zero numeric
            Source: Equation (27)
        available_heating_power_w:
            Type: float
            Unit: W
            Meaning: Maximum available heating power.
            Valid range: >= 0 W
            Source: EPB M3-1 or explicit input
        available_cooling_power_w:
            Type: float
            Unit: W
            Meaning: Maximum available cooling power in combined-load sign convention.
            Valid range: <= 0 W
            Source: EPB M4-1 or explicit input
        upper_trial_operative_temperature_c:
            Type: float
            Unit: °C
            Meaning: Operative temperature calculated with the maximum available/upper load.
            Valid range: numeric
            Source: future Clause 6.5.6 matrix solution or explicit validation input

    Returns:
        Type: dict[str, Any]
        Unit: W and °C
        Meaning: Combined actual load, actual operative temperature, and active mode when available power is insufficient.

    Assumptions:
        - Step 3 already determined that unrestricted load is outside available-power bounds.
        - Cooling is carried internally as a negative combined load.

    Sign convention:
        - Positive combined load is heating; negative combined load is cooling.

    Unit convention:
        - Loads are W and temperatures are °C.

    Applicability:
        - Applies to Clause 6.5.5.2 Step 4 when the requested load exceeds available power.

    Limitations:
        - Does not calculate the upper-trial operative temperature.
        - Does not store node temperatures; use the carry-forward helper for state transfer.

    Raises:
        ValueError: If unrestricted_load_w is zero or available-power signs are invalid.

    Examples:
        >>> insufficient_power_load_control_result(-2000.0, 2000.0, -1500.0, 25.0)["combined_heating_cooling_load_w"]
        -1500.0

    Tests:
        Unit tests:
            - tests/test_hourly_load_control.py::test_insufficient_power_result_equations_30_31_32
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    unrestricted = _as_float(unrestricted_load_w, "unrestricted_load_w")
    if unrestricted == 0.0:
        raise ValueError("unrestricted_load_w must be non-zero for the insufficient-power branch")
    heating, cooling = _validate_available_powers(available_heating_power_w, available_cooling_power_w)
    upper_temp = _as_float(upper_trial_operative_temperature_c, "upper_trial_operative_temperature_c")
    if unrestricted > 0.0:
        return {"equation_30_applies": True, "mode": "heating", "combined_heating_cooling_load_w": heating, "actual_operative_temperature_c": upper_temp}
    return {"equation_30_applies": True, "mode": "cooling", "combined_heating_cooling_load_w": cooling, "actual_operative_temperature_c": upper_temp}


def split_combined_load_to_heating_cooling_w(combined_heating_cooling_load_w: float) -> dict[str, float]:
    """
    Summary:
        Split the combined hourly heating/cooling load into non-negative heating and cooling output magnitudes.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5.2
        Annex: None
        Equation/Table: Equations (33) and (34)
        Audit ID: ISO52016_EQ_33; ISO52016_EQ_34
        Normative status: normative

    Mathematical form:
        If Phi_HC > 0 then Phi_H = Phi_HC and Phi_C = 0; if Phi_HC < 0 then Phi_C = -Phi_HC and Phi_H = 0.

    Parameters:
        combined_heating_cooling_load_w:
            Type: float
            Unit: W
            Meaning: Combined hourly load from the Clause 6.5.5.2 control branch.
            Valid range: numeric
            Source: Equation (24), (28), or (30)

    Returns:
        Type: dict[str, float]
        Unit: W
        Meaning: Non-negative heating and cooling load magnitudes.

    Assumptions:
        - The combined load already follows the ISO sign convention.
        - Cooling output is reported as a positive magnitude.

    Sign convention:
        - Positive combined load means heating; negative combined load means cooling.

    Unit convention:
        - Loads are W.

    Applicability:
        - Applies to Clause 6.5.5.2 Step 5 output conversion.

    Limitations:
        - Does not calculate the combined load.

    Raises:
        ValueError: If the combined load is non-numeric.

    Examples:
        >>> split_combined_load_to_heating_cooling_w(-600.0)["cooling_load_w"]
        600.0

    Tests:
        Unit tests:
            - tests/test_hourly_load_control.py::test_split_combined_load_equations_33_34
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    combined = _as_float(combined_heating_cooling_load_w, "combined_heating_cooling_load_w")
    if combined > 0.0:
        return {"heating_load_w": combined, "cooling_load_w": 0.0}
    if combined < 0.0:
        return {"heating_load_w": 0.0, "cooling_load_w": -combined}
    return {"heating_load_w": 0.0, "cooling_load_w": 0.0}


def operative_temperature_c(internal_air_temperature_c: float, mean_radiant_temperature_c: float) -> float:
    """
    Summary:
        Calculate hourly operative temperature as the arithmetic mean of internal air and mean radiant temperatures.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5.3
        Annex: None
        Equation/Table: Equation (35)
        Audit ID: ISO52016_EQ_35
        Normative status: normative

    Mathematical form:
        theta_int,op = (theta_int,a + theta_int,r,mn) / 2.

    Parameters:
        internal_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Internal air temperature of the thermal zone.
            Valid range: numeric
            Source: future Clause 6.5.6 matrix solution or explicit validation input
        mean_radiant_temperature_c:
            Type: float
            Unit: °C
            Meaning: Mean radiant temperature of the thermal zone.
            Valid range: numeric
            Source: Equation (36)

    Returns:
        Type: float
        Unit: °C
        Meaning: Internal operative temperature.

    Assumptions:
        - Equal weighting between air temperature and mean radiant temperature is applied.

    Sign convention:
        - Higher temperatures are positive on the Celsius scale.

    Unit convention:
        - Temperatures are °C; the average is also °C.

    Applicability:
        - Applies to Clause 6.5.5.3 hourly operative temperature calculation.

    Limitations:
        - Does not calculate air or surface temperatures.

    Raises:
        ValueError: If either input is non-numeric.

    Examples:
        >>> operative_temperature_c(20.0, 22.0)
        21.0

    Tests:
        Unit tests:
            - tests/test_hourly_load_control.py::test_operative_temperature_equation_35
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    air = _as_float(internal_air_temperature_c, "internal_air_temperature_c")
    radiant = _as_float(mean_radiant_temperature_c, "mean_radiant_temperature_c")
    return (air + radiant) / 2.0


def mean_radiant_temperature_c(surface_temperatures_c: Sequence[float], element_areas_m2: Sequence[float]) -> float:
    """
    Summary:
        Calculate hourly mean radiant temperature as an area-weighted average of internal surface temperatures.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5.3
        Annex: None
        Equation/Table: Equation (36)
        Audit ID: ISO52016_EQ_36
        Normative status: normative

    Mathematical form:
        theta_int,r,mn = sum_i(A_i * theta_s,i) / sum_i(A_i).

    Parameters:
        surface_temperatures_c:
            Type: Sequence[float]
            Unit: °C
            Meaning: Internal surface temperatures of zone-facing element nodes.
            Valid range: non-empty numeric sequence with same length as element_areas_m2
            Source: future Clause 6.5.6 matrix solution or explicit validation input
        element_areas_m2:
            Type: Sequence[float]
            Unit: m²
            Meaning: Areas of the corresponding internal building-element surfaces.
            Valid range: non-empty sequence; each area >= 0 and total area > 0
            Source: Clause 6.5.8 / input model

    Returns:
        Type: float
        Unit: °C
        Meaning: Mean radiant temperature.

    Assumptions:
        - The supplied temperatures correspond to the internal surface nodes facing the zone.
        - Area weighting represents the mean radiant temperature approximation used in this clause.

    Sign convention:
        - Higher temperatures are positive on the Celsius scale.

    Unit convention:
        - Areas are m² and temperatures are °C; the area ratio is dimensionless.

    Applicability:
        - Applies to Clause 6.5.5.3 hourly mean radiant temperature calculation.

    Limitations:
        - Does not compute surface temperatures or view-factor-resolved radiant exchange.

    Raises:
        ValueError: If sequences are empty, have different lengths, contain negative areas, or total area is zero.

    Examples:
        >>> round(mean_radiant_temperature_c([20.0, 24.0], [1.0, 3.0]), 3)
        23.0

    Tests:
        Unit tests:
            - tests/test_hourly_load_control.py::test_mean_radiant_temperature_equation_36
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    temperatures = [_as_float(value, f"surface_temperatures_c[{index}]") for index, value in enumerate(surface_temperatures_c)]
    areas = [_as_non_negative_float(value, f"element_areas_m2[{index}]") for index, value in enumerate(element_areas_m2)]
    if not temperatures:
        raise ValueError("surface_temperatures_c must not be empty")
    if len(temperatures) != len(areas):
        raise ValueError("surface_temperatures_c and element_areas_m2 must have the same length")
    total_area = sum(areas)
    if total_area <= 0.0:
        raise ValueError("sum of element_areas_m2 must be greater than zero")
    return sum(area * temperature for area, temperature in zip(areas, temperatures, strict=True)) / total_area


def summarize_hourly_load_control_6_5_5_start(data: Mapping[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run a one-hour Clause 6.5.5.2 load-control precheck from explicit free-floating and upper-trial temperatures.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5.2 and 6.5.5.3
        Annex: None
        Equation/Table: Equations (25) to (36), selected helper wrapper
        Audit ID: ISO52016_PROC_6_5_5_LOAD_CONTROL_PRECHECK
        Normative status: implementation wrapper around normative equations

    Mathematical form:
        Apply Equation (25), Equation (26), Equation (27), Step 3/4 branch, Equations (33)-(34), and optionally Equations (35)-(36).

    Parameters:
        data:
            Type: Mapping[str, Any]
            Unit: mixed
            Meaning: Explicit one-hour load-control input dictionary.
            Valid range: contains required temperature, power, and area fields
            Source: user input/schema/future hourly solver fixture

    Returns:
        Type: dict[str, Any]
        Unit: mixed
        Meaning: Traceable hourly load-control branch result and optional operative-temperature checks.

    Assumptions:
        - Free-floating and upper-trial operative temperatures have already been calculated externally.
        - Available cooling power is supplied with negative sign in the combined-load convention.

    Sign convention:
        - Positive combined load is heating; negative combined load is cooling; separated cooling output is positive magnitude.

    Unit convention:
        - Loads are W; areas are m²; temperatures are °C.

    Applicability:
        - Applies to the v0.25 Clause 6.5.5 load-control precheck only.

    Limitations:
        - Does not solve the full hourly matrix of Clause 6.5.6.
        - Does not calculate free-floating or upper-trial operative temperatures.

    Raises:
        ValueError: If required input values are missing or inconsistent.

    Examples:
        >>> summarize_hourly_load_control_6_5_5_start({'free_floating_operative_temperature_c': 28, 'heating_setpoint_c': 20, 'cooling_setpoint_c': 26, 'useful_floor_area_m2': 50, 'available_heating_power_w': 2000, 'available_cooling_power_w': -1500, 'upper_trial_operative_temperature_c': 25})['load_split']['cooling_load_w']
        1000.0

    Tests:
        Unit tests:
            - tests/test_hourly_load_control.py::test_summarize_hourly_load_control_sufficient_cooling_branch
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    selection = select_required_operative_setpoint_c(
        data["free_floating_operative_temperature_c"],
        data["heating_setpoint_c"],
        data["cooling_setpoint_c"],
    )
    if not selection["equation_25_applies"]:
        combined_load = 0.0
        actual_temp = _as_float(data["free_floating_operative_temperature_c"], "free_floating_operative_temperature_c")
        branch = "free_floating_within_setpoints"
        upper_load = None
        unrestricted = 0.0
    else:
        mode = selection["mode"]
        available_power = data["available_heating_power_w"] if mode == "heating" else data["available_cooling_power_w"]
        upper_load = upper_trial_load_w(
            mode=mode,
            useful_floor_area_m2=data["useful_floor_area_m2"],
            available_power_w=available_power,
            fallback_specific_load_w_m2=data.get("fallback_specific_load_w_m2", 10.0),
        )
        unrestricted = unrestricted_load_to_setpoint_w(
            upper_load,
            selection["operative_setpoint_c"],
            data["free_floating_operative_temperature_c"],
            data["upper_trial_operative_temperature_c"],
        )
        sufficient = sufficient_power_load_control_result(
            unrestricted,
            data["available_heating_power_w"],
            data["available_cooling_power_w"],
            selection["operative_setpoint_c"],
        )
        if sufficient["equation_28_applies"]:
            branch = "sufficient_power"
            combined_load = sufficient["combined_heating_cooling_load_w"]
            actual_temp = sufficient["actual_operative_temperature_c"]
        else:
            insufficient = insufficient_power_load_control_result(
                unrestricted,
                data["available_heating_power_w"],
                data["available_cooling_power_w"],
                data["upper_trial_operative_temperature_c"],
            )
            branch = "insufficient_power"
            combined_load = insufficient["combined_heating_cooling_load_w"]
            actual_temp = insufficient["actual_operative_temperature_c"]
    result: dict[str, Any] = {
        "setpoint_selection": selection,
        "upper_trial_load_w": upper_load,
        "unrestricted_load_w": unrestricted,
        "branch": branch,
        "combined_heating_cooling_load_w": combined_load,
        "actual_operative_temperature_c": actual_temp,
        "load_split": split_combined_load_to_heating_cooling_w(combined_load),
    }
    if "internal_air_temperature_c" in data and "mean_radiant_temperature_c" in data:
        result["operative_temperature_check_c"] = operative_temperature_c(
            data["internal_air_temperature_c"],
            data["mean_radiant_temperature_c"],
        )
    if "surface_temperatures_c" in data and "element_areas_m2" in data:
        result["mean_radiant_temperature_check_c"] = mean_radiant_temperature_c(
            data["surface_temperatures_c"],
            data["element_areas_m2"],
        )
    return result


def get_hourly_load_control_metadata() -> dict[str, Any]:
    """
    Summary:
        Return package metadata for the implemented Clause 6.5.5 hourly load-control helper block.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5
        Annex: None
        Equation/Table: Equations (25)-(36), Tables A.10/B.10 metadata
        Audit ID: ISO52016_META_6_5_5_LOAD_CONTROL
        Normative status: implementation metadata

    Mathematical form:
        No calculation; this function loads JSON metadata.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: No user parameters are required.
            Valid range: not applicable
            Source: not applicable

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata
        Meaning: Traceability metadata, implemented audit IDs, and limitations.

    Assumptions:
        - The metadata JSON file is distributed with the package.

    Sign convention:
        - Not applicable except as documented in the returned metadata.

    Unit convention:
        - Not applicable except as documented in the returned metadata.

    Applicability:
        - Applies to package traceability and runner reporting.

    Limitations:
        - Does not perform any thermal calculation.

    Raises:
        FileNotFoundError: If the metadata JSON file is missing.

    Examples:
        >>> 'ISO52016_EQ_25' in get_hourly_load_control_metadata()['implemented_equations']
        True

    Tests:
        Unit tests:
            - tests/test_hourly_load_control.py::test_get_hourly_load_control_metadata
        Validation cases:
            - none

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))
