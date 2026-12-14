"""Control-mode classification helpers for ISO 52016-3 reference scenarios."""

from __future__ import annotations

from pathlib import Path

from .annex_c import get_annex_c_radiation_threshold_klux
from .daylight import daylight_glare_probability, external_illuminance_from_irradiance, internal_desk_illuminance

def hc_mode_from_previous_day_needs(
    previous_day_heating_need_kwh: float,
    previous_day_cooling_need_kwh: float,
    previous_day_operative_temperature_c: float,
    operative_temperature_low_limit_heating_c: float = 20.0,
    operative_temperature_high_limit_cooling_c: float = 23.0,
) -> str:
    """
    Summary:
        Classify HC-MODE from previous-day heating/cooling need or previous-day operative temperature.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 25 and 6.8.7.1 / Table 33
        Annex: none
        Equation/Table: Table 25 and Table 33
        Audit ID: ISO52016-3-PROC-006
        Normative status: normative

    Mathematical form:
        HE if Q_H,nd,24 > Q_C,nd,24 or theta_int,op,24 < theta_limHE; CO if Q_C,nd,24 > Q_H,nd,24 or theta_int,op,24 > theta_limCO; otherwise NE.

    Parameters:
        previous_day_heating_need_kwh:
            Type: float
            Unit: kWh
            Meaning: Heating need of the thermal zone during the previous completed 24 h period.
            Valid range: Non-negative finite value.
            Source: ISO 52016-1 hourly calculation output or explicit external interface input
        previous_day_cooling_need_kwh:
            Type: float
            Unit: kWh
            Meaning: Cooling need of the thermal zone during the previous completed 24 h period.
            Valid range: Non-negative finite value.
            Source: ISO 52016-1 hourly calculation output or explicit external interface input
        previous_day_operative_temperature_c:
            Type: float
            Unit: °C
            Meaning: Representative or time-average indoor operative temperature during the previous completed 24 h period.
            Valid range: Finite value; practical control range follows the thermal-zone model inputs.
            Source: ISO 52016-1 hourly calculation output or explicit external interface input
        operative_temperature_low_limit_heating_c:
            Type: float
            Unit: °C
            Meaning: Low operative-temperature limit below which heating mode is selected.
            Valid range: Finite value lower than operative_temperature_high_limit_cooling_c.
            Source: Table 33 default or explicit input configuration
        operative_temperature_high_limit_cooling_c:
            Type: float
            Unit: °C
            Meaning: High operative-temperature limit above which cooling mode is selected.
            Valid range: Finite value higher than operative_temperature_low_limit_heating_c.
            Source: Table 33 default or explicit input configuration

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: HC-MODE identifier: HE, NE or CO.

    Assumptions:
        - The caller supplies values already aggregated over the previous completed 24 h period starting at 07:00.
        - Equality of heating and cooling needs is not a mode signal by itself.
        - Equality at a temperature limit is treated as neutral with respect to that limit.

    Sign convention:
        - Heating and cooling needs are non-negative magnitudes.
        - Higher operative temperature favours the cooling-mode signal.

    Unit convention:
        - Heating and cooling needs use the same energy unit.
        - Temperatures are supplied in degrees Celsius.

    Applicability:
        - Applicable to the default Table 25 AM1/MM1 HC-MODE identification when ISO 52016-1 outputs are already available.

    Limitations:
        - This function does not calculate previous-day heating/cooling need or operative temperature.
        - Contradictory heating and cooling signals are rejected instead of being silently prioritized.

    Raises:
        ValueError: If energy values are negative, limits are not ordered, or heating and cooling signals conflict.

    Examples:
        >>> hc_mode_from_previous_day_needs(5.0, 1.0, 21.0)
        'HE'
        >>> hc_mode_from_previous_day_needs(0.0, 0.0, 21.5)
        'NE'

    Tests:
        Unit tests:
            - tests/test_hc_occ_mode_derivation.py::test_hc_mode_from_previous_day_needs_load_and_temperature_signals
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    qh = float(previous_day_heating_need_kwh)
    qc = float(previous_day_cooling_need_kwh)
    theta = float(previous_day_operative_temperature_c)
    low = float(operative_temperature_low_limit_heating_c)
    high = float(operative_temperature_high_limit_cooling_c)
    if qh < 0 or qc < 0:
        raise ValueError("previous-day heating and cooling needs must be non-negative magnitudes")
    if low >= high:
        raise ValueError("operative temperature heating limit must be lower than cooling limit")
    heating_signal = qh > qc or theta < low
    cooling_signal = qc > qh or theta > high
    if heating_signal and cooling_signal:
        raise ValueError("conflicting HC-MODE signals from previous-day needs and operative temperature")
    if heating_signal:
        return "HE"
    if cooling_signal:
        return "CO"
    return "NE"


def hc_mode_from_previous_day_outdoor_temperature(
    previous_day_outdoor_air_temperature_c: float,
    outdoor_temperature_low_limit_heating_c: float = 12.0,
    outdoor_temperature_high_limit_cooling_c: float = 16.0,
) -> str:
    """
    Summary:
        Classify HC-MODE from previous-day mean outdoor air temperature.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 25 and 6.8.7.1 / Table 33
        Annex: none
        Equation/Table: Table 25 and Table 33
        Audit ID: ISO52016-3-PROC-007
        Normative status: normative

    Mathematical form:
        HE if theta_e,a,24 < theta_e,a,24,limHE; CO if theta_e,a,24 > theta_e,a,24,limCO; otherwise NE.

    Parameters:
        previous_day_outdoor_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Time-average outdoor air temperature during the previous completed 24 h period.
            Valid range: Finite temperature value.
            Source: climatic input aggregated over the previous completed 24 h period
        outdoor_temperature_low_limit_heating_c:
            Type: float
            Unit: °C
            Meaning: Outdoor-temperature limit below which heating mode is selected.
            Valid range: Finite value lower than outdoor_temperature_high_limit_cooling_c.
            Source: Table 33 non-default AM2 value or explicit input configuration
        outdoor_temperature_high_limit_cooling_c:
            Type: float
            Unit: °C
            Meaning: Outdoor-temperature limit above which cooling mode is selected.
            Valid range: Finite value higher than outdoor_temperature_low_limit_heating_c.
            Source: Table 33 non-default AM2 value or explicit input configuration

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: HC-MODE identifier: HE, NE or CO.

    Assumptions:
        - The caller supplies a value already aggregated over the previous completed 24 h period starting at 07:00.
        - Equality at either limit is treated as neutral with respect to that limit because Table 25 uses lower-than and higher-than wording.

    Sign convention:
        - Higher outdoor temperature favours the cooling-mode signal.

    Unit convention:
        - Temperatures are supplied in degrees Celsius.
        - No Kelvin conversion is performed.

    Applicability:
        - Applicable to the Table 25 AM2 outdoor-temperature alternative, which Table 33 marks as not the default choice.

    Limitations:
        - This helper does not calculate the 24 h mean from hourly weather data.
        - This helper does not replace the default Table 25 AM1/MM1 method.

    Raises:
        ValueError: If the low and high outdoor-temperature limits are not ordered increasingly.

    Examples:
        >>> hc_mode_from_previous_day_outdoor_temperature(8.0)
        'HE'
        >>> hc_mode_from_previous_day_outdoor_temperature(14.0)
        'NE'

    Tests:
        Unit tests:
            - tests/test_hc_occ_mode_derivation.py::test_hc_mode_from_previous_day_outdoor_temperature_boundaries
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    theta = float(previous_day_outdoor_air_temperature_c)
    low = float(outdoor_temperature_low_limit_heating_c)
    high = float(outdoor_temperature_high_limit_cooling_c)
    if low >= high:
        raise ValueError("outdoor temperature heating limit must be lower than cooling limit")
    if theta < low:
        return "HE"
    if theta > high:
        return "CO"
    return "NE"


def occ_mode_from_schedule(
    occupied_awake: bool,
    occupied_sleeping: bool = False,
    fixed_absence: bool = False,
) -> str:
    """
    Summary:
        Map an explicit hourly occupancy schedule entry to an ISO 52016-3 OCC-MODE identifier.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 28 and 6.8.7.1 / Table 33
        Annex: none
        Equation/Table: Table 28 and Table 33
        Audit ID: ISO52016-3-PROC-010
        Normative status: normative

    Mathematical form:
        UNOCC if fixed absence or no occupied flag; OCC-SLP if sleeping; OCC-AW if occupied and awake.

    Parameters:
        occupied_awake:
            Type: bool
            Unit: dimensionless
            Meaning: Whether the space is occupied and occupants are awake/capable of activity for the current hour.
            Valid range: True or False.
            Source: ISO 52016-1 conditions-of-use occupancy schedule or explicit input configuration
        occupied_sleeping:
            Type: bool
            Unit: dimensionless
            Meaning: Whether the space is occupied but occupants are sleeping or not capable of activity for the current hour.
            Valid range: True or False.
            Source: ISO 52016-1 conditions-of-use occupancy schedule or explicit input configuration
        fixed_absence:
            Type: bool
            Unit: dimensionless
            Meaning: Whether a superposed fixed predetermined absence period applies for the current hour.
            Valid range: True or False.
            Source: Table 28 AM1 modelling interface / explicit input configuration

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: OCC-MODE identifier: OCC-AW, OCC-SLP or UNOCC.

    Assumptions:
        - The underlying schedule itself is supplied externally; this function only maps a single hourly schedule entry.
        - Fixed predetermined absence overrides occupied-awake and occupied-sleeping flags.
        - No stochastic absence generation is introduced.

    Sign convention:
        - Not applicable; occupancy modes are symbolic identifiers.

    Unit convention:
        - Boolean schedule flags are dimensionless.
        - The time basis is one hourly control interval.

    Applicability:
        - Applicable to Table 28 AM1/MM1-style schedule-based occupancy-mode input once the schedule has been defined by ISO 52016-1 conditions of use or an explicit case file.

    Limitations:
        - The function does not generate the ISO 52016-1 occupation pattern and does not implement quasi-random absence from Table 28 AM2.
        - A programmed occupancy schedule for AC2/AM3 is represented only by the same explicit hourly flags.

    Raises:
        ValueError: If occupied_awake and occupied_sleeping are both True without fixed_absence.

    Examples:
        >>> occ_mode_from_schedule(True, False, False)
        'OCC-AW'
        >>> occ_mode_from_schedule(False, True, False)
        'OCC-SLP'

    Tests:
        Unit tests:
            - tests/test_hc_occ_mode_derivation.py::test_occ_mode_from_schedule_mapping_and_conflict
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    awake = bool(occupied_awake)
    sleeping = bool(occupied_sleeping)
    absent = bool(fixed_absence)
    if absent:
        return "UNOCC"
    if awake and sleeping:
        raise ValueError("occupied_awake and occupied_sleeping cannot both be True unless fixed_absence is True")
    if sleeping:
        return "OCC-SLP"
    if awake:
        return "OCC-AW"
    return "UNOCC"


def tint_mode_from_operative_temperature(
    operative_temperature_c: float,
    limit_fine_to_high_c: float = 22.0,
    limit_high_to_very_high_c: float = 24.0,
) -> str:
    """
    Summary:
        Classify thermal-zone operative temperature into the Annex C TINT-MODE identifiers.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 26 and 6.8.7.1 / Table 33
        Annex: none
        Equation/Table: Table 26 and Table 33
        Audit ID: ISO52016-3-PROC-008
        Normative status: normative

    Mathematical form:
        TN if theta < theta_lim_TN; TH if theta_lim_TN <= theta < theta_lim_TH; otherwise TV.

    Parameters:
        operative_temperature_c:
            Type: float
            Unit: °C
            Meaning: Calculated or measured internal operative temperature of the thermal zone.
            Valid range: Finite temperature value; Table 16 practical interval is 0 °C to 50 °C.
            Source: ISO 52016-1 calculation or input/control sensor interface
        limit_fine_to_high_c:
            Type: float
            Unit: °C
            Meaning: Limit between fine/no-excess temperature and high temperature.
            Valid range: Finite value lower than limit_high_to_very_high_c.
            Source: Table 33 default or explicit input configuration
        limit_high_to_very_high_c:
            Type: float
            Unit: °C
            Meaning: Limit between high and very-high operative temperature.
            Valid range: Finite value greater than limit_fine_to_high_c.
            Source: Table 33 default or explicit input configuration

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: TINT-MODE identifier: TN, TH or TV.

    Assumptions:
        - Boundary equality is assigned to the higher severity mode.
        - The default limits are the Table 33 values for MM1/AM1.

    Sign convention:
        - Higher positive temperature means warmer indoor operative condition.

    Unit convention:
        - All temperatures are supplied in degrees Celsius.
        - No Kelvin conversion is performed.

    Applicability:
        - Applicable to ISO 52016-3 Table 26 / Table 33 reference-control scenario mode classification.

    Limitations:
        - This function does not calculate operative temperature; it only classifies an already available value.

    Raises:
        ValueError: If the two limits are not ordered increasingly.

    Examples:
        >>> tint_mode_from_operative_temperature(21.9)
        'TN'
        >>> tint_mode_from_operative_temperature(24.0)
        'TV'

    Tests:
        Unit tests:
            - tests/test_reference_control_state_logic.py::test_tint_mode_from_operative_temperature_boundaries
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if limit_fine_to_high_c >= limit_high_to_very_high_c:
        raise ValueError("limit_fine_to_high_c must be lower than limit_high_to_very_high_c")
    theta = float(operative_temperature_c)
    if theta < float(limit_fine_to_high_c):
        return "TN"
    if theta < float(limit_high_to_very_high_c):
        return "TH"
    return "TV"


def rad_mode_with_hysteresis(
    illuminance_or_irradiance_value: float,
    low_limit_value: float,
    high_limit_value: float,
    previous_rad_mode: str | None = None,
) -> str:
    """
    Summary:
        Classify radiation or illuminance level into low/high RAD-MODE with a deadband.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 27
        Annex: none
        Equation/Table: Table 27
        Audit ID: ISO52016-3-PROC-009
        Normative status: normative

    Mathematical form:
        RL if value < low_limit; RH if value > high_limit; otherwise previous mode or NO_CHANGE.

    Parameters:
        illuminance_or_irradiance_value:
            Type: float
            Unit: lx or W/m2
            Meaning: Current external illuminance or solar irradiance on the adaptive element plane.
            Valid range: Non-negative finite value.
            Source: climate input, calculated illuminance, or sensor model
        low_limit_value:
            Type: float
            Unit: same as illuminance_or_irradiance_value
            Meaning: Lower threshold below which the radiation mode is low.
            Valid range: Non-negative finite value lower than high_limit_value.
            Source: Annex C Table C.1 or explicit control scenario
        high_limit_value:
            Type: float
            Unit: same as illuminance_or_irradiance_value
            Meaning: Higher threshold above which the radiation mode is high.
            Valid range: Non-negative finite value greater than low_limit_value.
            Source: Annex C Table C.1 or explicit control scenario
        previous_rad_mode:
            Type: str | None
            Unit: dimensionless
            Meaning: Previous RAD-MODE used when current value lies in the deadband.
            Valid range: RL, RH or None.
            Source: previous hourly state/control history

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: RAD-MODE identifier RL, RH, or NO_CHANGE if the value is between limits and no previous mode is supplied.

    Assumptions:
        - The interval between lower and higher thresholds is a no-state-change deadband.
        - Equality at a threshold is treated as no-state-change unless a previous mode is supplied.

    Sign convention:
        - Positive values are incident on the adaptive building envelope element.

    Unit convention:
        - The value and both limits shall use the same unit.
        - No conversion between lux and W/m2 is performed here.

    Applicability:
        - Applicable to the RAD-MODE part of ISO 52016-3 reference-control scenario logic.

    Limitations:
        - The function does not choose Annex C thresholds; use the Annex C lookup functions for that.

    Raises:
        ValueError: If thresholds are invalid, inputs are negative, or previous_rad_mode is invalid.

    Examples:
        >>> rad_mode_with_hysteresis(1000.0, 2000.0, 4000.0)
        'RL'
        >>> rad_mode_with_hysteresis(3000.0, 2000.0, 4000.0, 'RH')
        'RH'

    Tests:
        Unit tests:
            - tests/test_reference_control_state_logic.py::test_rad_mode_with_hysteresis_deadband_and_boundaries
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    value = float(illuminance_or_irradiance_value)
    low = float(low_limit_value)
    high = float(high_limit_value)
    if value < 0 or low < 0 or high < 0:
        raise ValueError("radiation/illuminance values and limits must be non-negative")
    if low >= high:
        raise ValueError("low_limit_value must be lower than high_limit_value")
    if previous_rad_mode is not None and previous_rad_mode not in {"RL", "RH"}:
        raise ValueError("previous_rad_mode must be 'RL', 'RH' or None")
    if value < low:
        return "RL"
    if value > high:
        return "RH"
    return previous_rad_mode if previous_rad_mode is not None else "NO_CHANGE"


def heat_flow_direction_simplified(
    indoor_operative_temperature_c: float,
    outdoor_air_temperature_c: float,
) -> str:
    """
    Summary:
        Classify the simplified heat-flow direction through the adaptive element.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 31
        Annex: none
        Equation/Table: Table 31
        Audit ID: ISO52016-3-PROC-011
        Normative status: normative

    Mathematical form:
        HFLOUT if theta_int_op > theta_e_a, otherwise HFLIN.

    Parameters:
        indoor_operative_temperature_c:
            Type: float
            Unit: °C
            Meaning: Indoor operative temperature.
            Valid range: Finite temperature value.
            Source: ISO 52016-1 calculation or sensor/control interface
        outdoor_air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Outdoor air temperature.
            Valid range: Finite temperature value.
            Source: climatic input data

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: HFLW-MODE identifier: HFLOUT for outward heat flow, HFLIN for inward heat flow.

    Assumptions:
        - The simplified Table 31 approach is used.
        - Solar and detailed thermo-optical effects are not considered in this simplified classifier.

    Sign convention:
        - Outward heat flow means heat flow from the thermal zone toward the outside.
        - Inward heat flow means heat flow from outside toward the thermal zone.

    Unit convention:
        - Temperatures are supplied in degrees Celsius.
        - Only a temperature comparison is performed.

    Applicability:
        - Applicable to Table 31 simplified HFLW-MODE classification and later Table 34 ventilated-cavity logic.

    Limitations:
        - Detailed heat-flow direction assessment is not worked out in this package version.

    Raises:
        TypeError: If either input cannot be converted to float.

    Examples:
        >>> heat_flow_direction_simplified(22.0, 10.0)
        'HFLOUT'

    Tests:
        Unit tests:
            - tests/test_reference_control_state_logic.py::test_heat_flow_direction_simplified
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return "HFLOUT" if float(indoor_operative_temperature_c) > float(outdoor_air_temperature_c) else "HFLIN"



def day_mode_from_solar_height(solar_height_deg: float) -> str:
    """
    Summary:
        Classify DAY-MODE from calculated solar height above or below the horizon.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 24
        Annex: none
        Equation/Table: Table 24
        Audit ID: ISO52016-3-TBL-024-SOLAR-HEIGHT
        Normative status: normative

    Mathematical form:
        DA if solar_height_deg > 0; otherwise NI.

    Parameters:
        solar_height_deg:
            Type: float
            Unit: degrees
            Meaning: Solar height angle for the current hourly control interval.
            Valid range: Finite angle value.
            Source: sun-path calculation external to this helper

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: DAY-MODE identifier, DA for daytime or NI for night time.

    Assumptions:
        - The caller supplies a solar height already calculated from location and time.
        - Equality at zero is assigned to night time to avoid treating horizon contact as daytime.

    Sign convention:
        - Positive solar height means the sun is above the horizon.

    Unit convention:
        - The input angle is in degrees.
        - The output is a symbolic mode identifier.

    Applicability:
        - Applicable to Table 24 MM1/AM2-style DAY-MODE identification when solar height is available.

    Limitations:
        - This function does not calculate the sun path, sunrise or sunset.

    Raises:
        TypeError: If solar_height_deg cannot be converted to float.

    Examples:
        >>> day_mode_from_solar_height(5.0)
        'DA'
        >>> day_mode_from_solar_height(0.0)
        'NI'

    Tests:
        Unit tests:
            - tests/test_day_rad_glare_daylight_mode_derivation.py::test_day_mode_methods
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return "DA" if float(solar_height_deg) > 0.0 else "NI"


def day_mode_from_sunrise_sunset(hour_of_day_h: float, sunrise_hour_h: float, sunset_hour_h: float) -> str:
    """
    Summary:
        Classify DAY-MODE from calculated daily sunrise and sunset hours.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 24
        Annex: none
        Equation/Table: Table 24
        Audit ID: ISO52016-3-TBL-024-SUNRISE-SUNSET
        Normative status: normative

    Mathematical form:
        DA if sunrise_hour_h <= hour_of_day_h < sunset_hour_h; otherwise NI.

    Parameters:
        hour_of_day_h:
            Type: float
            Unit: h
            Meaning: Hour of day for the current control interval start or representative timestamp.
            Valid range: 0 <= hour_of_day_h < 24.
            Source: case time series
        sunrise_hour_h:
            Type: float
            Unit: h
            Meaning: Calculated sunrise hour for the day.
            Valid range: 0 <= sunrise_hour_h < 24 and lower than sunset_hour_h.
            Source: sun-path calculation external to this helper
        sunset_hour_h:
            Type: float
            Unit: h
            Meaning: Calculated sunset hour for the day.
            Valid range: 0 < sunset_hour_h <= 24 and greater than sunrise_hour_h.
            Source: sun-path calculation external to this helper

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: DAY-MODE identifier, DA for daytime or NI for night time.

    Assumptions:
        - Sunrise and sunset hours are already calculated externally.
        - The interval is half-open: sunrise is included and sunset is excluded.

    Sign convention:
        - Larger hour values represent later time within the same day.

    Unit convention:
        - Hours are decimal hours in local standard/control time.
        - No timezone conversion is performed.

    Applicability:
        - Applicable to Table 24 MM1 method when daily sunrise and sunset times are available.

    Limitations:
        - Does not handle polar-day or polar-night edge cases explicitly; these require explicit fixed schedules or solar-height input.

    Raises:
        ValueError: If hours are outside valid ranges or sunrise is not before sunset.

    Examples:
        >>> day_mode_from_sunrise_sunset(12.0, 6.0, 18.0)
        'DA'
        >>> day_mode_from_sunrise_sunset(18.0, 6.0, 18.0)
        'NI'

    Tests:
        Unit tests:
            - tests/test_day_rad_glare_daylight_mode_derivation.py::test_day_mode_methods
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    hour = float(hour_of_day_h)
    sunrise = float(sunrise_hour_h)
    sunset = float(sunset_hour_h)
    if not 0.0 <= hour < 24.0:
        raise ValueError("hour_of_day_h must be in the interval [0, 24)")
    if not 0.0 <= sunrise < 24.0 or not 0.0 < sunset <= 24.0 or sunrise >= sunset:
        raise ValueError("sunrise_hour_h and sunset_hour_h must be ordered within one day")
    return "DA" if sunrise <= hour < sunset else "NI"


def day_mode_from_fixed_hours(hour_of_day_h: float, daytime_start_hour_h: float, daytime_end_hour_h: float) -> str:
    """
    Summary:
        Classify DAY-MODE from fixed daytime and night-time hours.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 24
        Annex: none
        Equation/Table: Table 24
        Audit ID: ISO52016-3-TBL-024-FIXED-HOURS
        Normative status: normative

    Mathematical form:
        DA if daytime_start_hour_h <= hour_of_day_h < daytime_end_hour_h; otherwise NI.

    Parameters:
        hour_of_day_h:
            Type: float
            Unit: h
            Meaning: Hour of day for the current control interval.
            Valid range: 0 <= hour_of_day_h < 24.
            Source: case time series
        daytime_start_hour_h:
            Type: float
            Unit: h
            Meaning: Start of the fixed daytime period.
            Valid range: 0 <= daytime_start_hour_h < 24 and lower than daytime_end_hour_h.
            Source: explicit input configuration
        daytime_end_hour_h:
            Type: float
            Unit: h
            Meaning: End of the fixed daytime period.
            Valid range: 0 < daytime_end_hour_h <= 24 and greater than daytime_start_hour_h.
            Source: explicit input configuration

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: DAY-MODE identifier, DA or NI.

    Assumptions:
        - Fixed hours are intentionally selected instead of sun-path-based control.
        - The interval is half-open: the start hour is daytime and the end hour is night time.

    Sign convention:
        - Larger hour values represent later time within the same day.

    Unit convention:
        - Hours are decimal hours in the case time basis.
        - No daylight-saving or timezone conversion is performed.

    Applicability:
        - Applicable to Table 24 MM2/MM3/AM3 fixed-hour DAY-MODE identification.

    Limitations:
        - Does not support fixed daytime windows crossing midnight.

    Raises:
        ValueError: If hours are outside valid ranges or start is not before end.

    Examples:
        >>> day_mode_from_fixed_hours(9.0, 7.0, 19.0)
        'DA'
        >>> day_mode_from_fixed_hours(21.0, 7.0, 19.0)
        'NI'

    Tests:
        Unit tests:
            - tests/test_day_rad_glare_daylight_mode_derivation.py::test_day_mode_methods
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return day_mode_from_sunrise_sunset(hour_of_day_h, daytime_start_hour_h, daytime_end_hour_h)


def day_mode_from_irradiance_threshold(external_irradiance_w_m2: float, daylight_indicator_threshold_w_m2: float = 1.0) -> str:
    """
    Summary:
        Classify DAY-MODE from an arbitrary low solar-irradiance threshold.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 24
        Annex: none
        Equation/Table: Table 24
        Audit ID: ISO52016-3-TBL-024-IRRADIANCE
        Normative status: normative

    Mathematical form:
        DA if external_irradiance_w_m2 > daylight_indicator_threshold_w_m2; otherwise NI.

    Parameters:
        external_irradiance_w_m2:
            Type: float
            Unit: W/m²
            Meaning: External solar irradiance used as a daylight/darkness indicator.
            Valid range: Non-negative finite value.
            Source: climate input or sensor-model input
        daylight_indicator_threshold_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Arbitrary low threshold used to distinguish daylight from darkness.
            Valid range: Non-negative finite value.
            Source: explicit input configuration

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: DAY-MODE identifier, DA or NI.

    Assumptions:
        - The threshold is not a solar-control radiation threshold; it is only a daylight/darkness indicator.
        - Equality at the threshold is treated as night time.

    Sign convention:
        - Positive irradiance is incident solar radiation.

    Unit convention:
        - Irradiance is supplied in W/m².
        - No conversion to illuminance is performed.

    Applicability:
        - Applicable to the Table 24 MM1/AM1 irradiance-indicator option.

    Limitations:
        - The standard describes the indicator as arbitrary low; therefore no universal default can be considered validated.

    Raises:
        ValueError: If irradiance or threshold is negative.

    Examples:
        >>> day_mode_from_irradiance_threshold(5.0, 1.0)
        'DA'
        >>> day_mode_from_irradiance_threshold(0.0, 1.0)
        'NI'

    Tests:
        Unit tests:
            - tests/test_day_rad_glare_daylight_mode_derivation.py::test_day_mode_methods
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    irradiance = float(external_irradiance_w_m2)
    threshold = float(daylight_indicator_threshold_w_m2)
    if irradiance < 0 or threshold < 0:
        raise ValueError("irradiance and daylight indicator threshold must be non-negative")
    return "DA" if irradiance > threshold else "NI"


def rad_mode_from_annex_c_illuminance(
    scenario_id: str,
    hc_mode: str,
    tint_mode: str,
    external_illuminance_lx: float,
    previous_rad_mode: str | None = None,
    project_root: str | Path | None = None,
) -> str:
    """
    Summary:
        Classify RAD-MODE using Annex C Table C.1 illuminance thresholds.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 27 and Annex C / Table C.1
        Annex: C
        Equation/Table: Table 27 and Table C.1
        Audit ID: ISO52016-3-TBL-027-ANNEX-C-LUX
        Normative status: normative

    Mathematical form:
        RL/RH = hysteresis_classify(EV_e_w, EV_limRL, EV_limRH) with thresholds from Table C.1; RX when the Table C.1 threshold pair is not applicable.

    Parameters:
        scenario_id:
            Type: str
            Unit: dimensionless
            Meaning: Annex C scenario identifier, for example ExVen-AUT-OFF.
            Valid range: Scenario IDs in Table C.1.
            Source: Annex C Table C.1 / input schema
        hc_mode:
            Type: str
            Unit: dimensionless
            Meaning: Heating/cooling mode identifier.
            Valid range: HE, NE or CO.
            Source: Table 22 / Table 25 / caller
        tint_mode:
            Type: str
            Unit: dimensionless
            Meaning: Operating-temperature mode identifier.
            Valid range: TN, TH or TV.
            Source: Table 22 / Table 26 / caller
        external_illuminance_lx:
            Type: float
            Unit: lx
            Meaning: External daylight illuminance on the adaptive building envelope element.
            Valid range: Non-negative finite value.
            Source: Table 23 sensor/model input or Formula (2)
        previous_rad_mode:
            Type: str | None
            Unit: dimensionless
            Meaning: Previous RAD-MODE used when the current illuminance is between low and high limits.
            Valid range: RL, RH or None.
            Source: previous hourly control history
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing data/annex_c_radiation_levels.csv.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: RAD-MODE identifier RL, RH, NO_CHANGE, or RX when Annex C treats radiation as not applicable for the current mode combination.

    Assumptions:
        - Table C.1 thresholds are expressed in klux and are converted explicitly to lx.
        - Table C.1 provides threshold pairs only for NE/CO combined with TH/TV.
        - HE and TN cases are returned as RX because Annex C state identifiers use radiation wildcard states there.

    Sign convention:
        - Positive illuminance is incident on the adaptive building envelope element.

    Unit convention:
        - Input illuminance is in lx.
        - Table C.1 threshold values are converted from klux to lx inside this function.

    Applicability:
        - Applicable to Annex C reference-control scenarios for active solar shading or chromogenic glazing.

    Limitations:
        - Does not calculate external illuminance from climate; use rad_mode_from_annex_c_irradiance when irradiance is the available input.
        - NO_CHANGE can still require a previous-state handling layer before Annex C state lookup.

    Raises:
        ValueError: If inputs are outside allowed modes or illuminance is negative.
        KeyError: If the Annex C scenario identifier is unknown.

    Examples:
        >>> rad_mode_from_annex_c_illuminance('ExVen-AUT-OFF', 'CO', 'TV', 16000.0)
        'RH'
        >>> rad_mode_from_annex_c_illuminance('ExVen-AUT-OFF', 'HE', 'TN', 16000.0)
        'RX'

    Tests:
        Unit tests:
            - tests/test_day_rad_glare_daylight_mode_derivation.py::test_rad_mode_from_annex_c_illuminance_and_irradiance
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    hc = hc_mode.strip().upper()
    tint = tint_mode.strip().upper()
    value_lx = float(external_illuminance_lx)
    if value_lx < 0:
        raise ValueError("external_illuminance_lx must be non-negative")
    if hc not in {"HE", "NE", "CO"}:
        raise ValueError("hc_mode must be HE, NE or CO")
    if tint not in {"TN", "TH", "TV"}:
        raise ValueError("tint_mode must be TN, TH or TV")
    if hc == "HE" or tint == "TN":
        return "RX"
    low_lx = 1000.0 * get_annex_c_radiation_threshold_klux(scenario_id, hc, tint, "RL", project_root)
    high_lx = 1000.0 * get_annex_c_radiation_threshold_klux(scenario_id, hc, tint, "RH", project_root)
    return rad_mode_with_hysteresis(value_lx, low_lx, high_lx, previous_rad_mode)


def rad_mode_from_annex_c_irradiance(
    scenario_id: str,
    hc_mode: str,
    tint_mode: str,
    solar_irradiance_w_m2: float,
    global_luminous_efficacy_lm_w: float = 115.0,
    previous_rad_mode: str | None = None,
    project_root: str | Path | None = None,
) -> str:
    """
    Summary:
        Classify RAD-MODE from solar irradiance by applying Formula (2) and Annex C Table C.1 thresholds.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 27 and Annex C / Table C.1
        Annex: C
        Equation/Table: Formula (2), Table 27 and Table C.1
        Audit ID: ISO52016-3-TBL-027-ANNEX-C-IRRADIANCE
        Normative status: normative

    Mathematical form:
        EV_e_w = KV * Isol_tot_w, then RAD-MODE = f(EV_e_w, Table C.1 low/high thresholds).

    Parameters:
        scenario_id:
            Type: str
            Unit: dimensionless
            Meaning: Annex C scenario identifier.
            Valid range: Scenario IDs in Table C.1.
            Source: Annex C Table C.1 / input schema
        hc_mode:
            Type: str
            Unit: dimensionless
            Meaning: Heating/cooling mode identifier.
            Valid range: HE, NE or CO.
            Source: Table 22 / Table 25 / caller
        tint_mode:
            Type: str
            Unit: dimensionless
            Meaning: Operating-temperature mode identifier.
            Valid range: TN, TH or TV.
            Source: Table 22 / Table 26 / caller
        solar_irradiance_w_m2:
            Type: float
            Unit: W/m²
            Meaning: Total solar irradiance on the adaptive envelope element plane.
            Valid range: Non-negative finite value.
            Source: climatic input / ISO 52010-1 transformation / sensor model
        global_luminous_efficacy_lm_w:
            Type: float
            Unit: lm/W
            Meaning: Global luminous efficacy used by Formula (2).
            Valid range: Positive finite value.
            Source: Table 27 default value or explicit input configuration
        previous_rad_mode:
            Type: str | None
            Unit: dimensionless
            Meaning: Previous RAD-MODE used in the low/high deadband.
            Valid range: RL, RH or None.
            Source: previous hourly control history
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing Annex C Table C.1 data.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: RAD-MODE identifier RL, RH, NO_CHANGE, or RX.

    Assumptions:
        - Formula (2) is applicable to convert irradiance to illuminance for this control decision.
        - The default KV = 115 lm/W is used only when not overridden by the input configuration.

    Sign convention:
        - Positive irradiance and illuminance are incident on the adaptive element.

    Unit convention:
        - Irradiance is supplied in W/m².
        - Illuminance is calculated in lx.

    Applicability:
        - Applicable to Table 27 AM1/MM1 RAD-MODE identification when irradiance rather than illuminance is supplied.

    Limitations:
        - Does not calculate irradiance on the tilted element plane from weather data.
        - NO_CHANGE still requires a previous-state handling layer before final state lookup.

    Raises:
        ValueError: If irradiance, luminous efficacy or mode inputs are invalid.
        KeyError: If the Annex C scenario identifier is unknown.

    Examples:
        >>> rad_mode_from_annex_c_irradiance('ExVen-AUT-OFF', 'CO', 'TV', 140.0)
        'RH'

    Tests:
        Unit tests:
            - tests/test_day_rad_glare_daylight_mode_derivation.py::test_rad_mode_from_annex_c_illuminance_and_irradiance
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    illuminance_lx = external_illuminance_from_irradiance(
        solar_irradiance_w_m2=solar_irradiance_w_m2,
        global_luminous_efficacy_lm_w=global_luminous_efficacy_lm_w,
    )
    return rad_mode_from_annex_c_illuminance(
        scenario_id=scenario_id,
        hc_mode=hc_mode,
        tint_mode=tint_mode,
        external_illuminance_lx=illuminance_lx,
        previous_rad_mode=previous_rad_mode,
        project_root=project_root,
    )


def glare_mode_from_external_illuminance(
    external_illuminance_lx: float,
    glare_probability_limit: float = 0.45,
) -> str:
    """
    Summary:
        Classify GLARE-MODE from external illuminance using Formula (3).

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 29 and 6.8.7.1 / Table 33
        Annex: none
        Equation/Table: Formula (3), Table 29 and Table 33
        Audit ID: ISO52016-3-TBL-029-GLARE-MODE
        Normative status: normative

    Mathematical form:
        GY if P_dglare(EV_e_w) > P_dglare_limGY; otherwise GN.

    Parameters:
        external_illuminance_lx:
            Type: float
            Unit: lx
            Meaning: External daylight illuminance on the adaptive building envelope element.
            Valid range: Non-negative finite value.
            Source: Table 23 sensor/model input or Formula (2)
        glare_probability_limit:
            Type: float
            Unit: dimensionless
            Meaning: Daylight glare probability threshold above which glare protection is needed.
            Valid range: Non-negative finite value.
            Source: Table 33 default or explicit input configuration

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: GLARE-MODE identifier GY if protection is needed, otherwise GN.

    Assumptions:
        - Formula (3) is applied as printed in the source document.
        - Equality at the limit is not treated as exceedance because Table 29 uses exceeds.

    Sign convention:
        - Positive illuminance is incident on the adaptive element.

    Unit convention:
        - Illuminance is supplied in lx.
        - Probability and limit are dimensionless.

    Applicability:
        - Applicable to Table 29 AC1/AM1 and MM1 glare occurrence identification.

    Limitations:
        - The package retains the documented v0.2 inconsistency note between printed Formula (3) and the Table 33 note.
        - Geometric glare methods AC2/AM2 and camera methods AC3/AM3 are not worked out in this document version.

    Raises:
        ValueError: If the glare limit is negative or illuminance is invalid through Formula (3).

    Examples:
        >>> glare_mode_from_external_illuminance(0.0)
        'GN'
        >>> glare_mode_from_external_illuminance(100000.0)
        'GY'

    Tests:
        Unit tests:
            - tests/test_day_rad_glare_daylight_mode_derivation.py::test_glare_mode_from_external_illuminance
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    limit = float(glare_probability_limit)
    if limit < 0:
        raise ValueError("glare_probability_limit must be non-negative")
    return "GY" if daylight_glare_probability(external_illuminance_lx) > limit else "GN"


def daylight_mode_from_internal_desk_illuminance(
    external_illuminance_lx: float,
    daylight_transmittance_tau_v: float,
    height_above_1m_m: float,
    a_dayl_1_m: float,
    b_dayl_lx: float,
    low_daylight_limit_lx: float = 300.0,
) -> str:
    """
    Summary:
        Classify DAYL-MODE from the Formula (4) internal desk illuminance estimate.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 6.8.4 / Table 30 and 6.8.7.1 / Table 33
        Annex: none
        Equation/Table: Formula (4), Table 30 and Table 33
        Audit ID: ISO52016-3-TBL-030-DAYLIGHT-MODE
        Normative status: normative

    Mathematical form:
        LL if EV_int_desk < EV_int_desk_limLL; otherwise LN.

    Parameters:
        external_illuminance_lx:
            Type: float
            Unit: lx
            Meaning: External daylight illuminance on the adaptive building envelope element.
            Valid range: Non-negative finite value.
            Source: Table 23 sensor/model input or Formula (2)
        daylight_transmittance_tau_v:
            Type: float
            Unit: dimensionless
            Meaning: Daylight transmittance of the transparent part of the adaptive envelope element.
            Valid range: 0 to 1.
            Source: Table 7 / Table 8 / state properties
        height_above_1m_m:
            Type: float
            Unit: m
            Meaning: Height of transparent area above 1 m from the floor.
            Valid range: Greater than or equal to 0.
            Source: geometry input
        a_dayl_1_m:
            Type: float
            Unit: 1/m
            Meaning: Coefficient in Formula (4).
            Valid range: Greater than or equal to 0.
            Source: explicit control-scenario input; Table 33 marks this coefficient as to be determined
        b_dayl_lx:
            Type: float
            Unit: lx
            Meaning: Additive coefficient in Formula (4).
            Valid range: Greater than or equal to 0.
            Source: explicit control-scenario input; Table 33 marks this coefficient as to be determined
        low_daylight_limit_lx:
            Type: float
            Unit: lx
            Meaning: Desk-illuminance limit below which daylight is considered low.
            Valid range: Non-negative finite value.
            Source: Table 33 default or explicit input configuration

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: Annex C compatible DAYL-MODE identifier, LL for low daylight or LN for non-low daylight.

    Assumptions:
        - Formula (4) is used only for the control decision, not as a full daylighting simulation.
        - Equality at the low-daylight limit is treated as not low because Table 30 uses falls below.
        - Annex C state identifiers use LN/LL terminology; this function returns those identifiers.

    Sign convention:
        - Positive illuminance is incident or estimated daylight.

    Unit convention:
        - Illuminance values are in lx.
        - Height is in m and a_dayl is in 1/m.

    Applicability:
        - Applicable to Table 30 AC1/AM1 and MM1 low-daylight identification when coefficients are supplied.

    Limitations:
        - Coefficients a_dayl_1_m and b_dayl_lx are not defaulted because Table 33 marks them as to be determined.
        - The function does not calculate view-out quality or detailed daylight distribution.

    Raises:
        ValueError: If the low-daylight limit is negative or Formula (4) inputs are invalid.

    Examples:
        >>> daylight_mode_from_internal_desk_illuminance(1000.0, 0.1, 1.0, 1.0, 0.0)
        'LL'
        >>> daylight_mode_from_internal_desk_illuminance(10000.0, 0.5, 1.0, 1.0, 0.0)
        'LN'

    Tests:
        Unit tests:
            - tests/test_day_rad_glare_daylight_mode_derivation.py::test_daylight_mode_from_formula_4
        Validation cases:
            - external_reference_required_iso_tr_52016_4

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    limit = float(low_daylight_limit_lx)
    if limit < 0:
        raise ValueError("low_daylight_limit_lx must be non-negative")
    desk_lx = internal_desk_illuminance(
        external_illuminance_lx=external_illuminance_lx,
        daylight_transmittance_tau_v=daylight_transmittance_tau_v,
        height_above_1m_m=height_above_1m_m,
        a_dayl_1_m=a_dayl_1_m,
        b_dayl_lx=b_dayl_lx,
    )
    return "LL" if desk_lx < limit else "LN"
