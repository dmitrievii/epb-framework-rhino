"""Hourly moisture-content and latent-heat-load helpers for ISO 52016-1 Clause 6.5.14."""

from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Any


STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
DEFAULT_AIR_DENSITY_KG_M3 = 1.204
DEFAULT_ATMOSPHERIC_PRESSURE_PA = 101_325.0
DEFAULT_LATENT_HEAT_OF_VAPORIZATION_J_KG = 2_466_000.0


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6514_hourly_moisture_content_and_latent_heat_load.json"


def _as_float(value: float, name: str) -> float:
    try:
        number = float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc
    if not math.isfinite(number):
        raise ValueError(f"{name} must be finite")
    return number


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


def _as_relative_humidity_percent(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0 or number > 100.0:
        raise ValueError(f"{name} must be between 0 and 100 percent")
    return number


def _as_moisture_content(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _air_flow_moisture_terms(air_flow_terms: list[dict[str, float]], target_moisture_content_kg_kg: float, mode: str, air_density_kg_m3: float) -> float:
    if not isinstance(air_flow_terms, list):
        raise ValueError("air_flow_terms must be a list of objects")
    total = 0.0
    for index, term in enumerate(air_flow_terms):
        if not isinstance(term, dict):
            raise ValueError(f"air_flow_terms[{index}] must be an object")
        q_v_m3_s = _as_non_negative_float(term.get("volume_flow_m3_s"), f"air_flow_terms[{index}].volume_flow_m3_s")
        x_sup_kg_kg = _as_moisture_content(term.get("supply_moisture_content_kg_kg"), f"air_flow_terms[{index}].supply_moisture_content_kg_kg")
        if mode == "humidification":
            total += air_density_kg_m3 * q_v_m3_s * (target_moisture_content_kg_kg - x_sup_kg_kg)
        elif mode == "dehumidification":
            total += air_density_kg_m3 * q_v_m3_s * (x_sup_kg_kg - target_moisture_content_kg_kg)
        elif mode == "weighted_supply":
            total += air_density_kg_m3 * q_v_m3_s * x_sup_kg_kg
        elif mode == "mass_flow":
            total += air_density_kg_m3 * q_v_m3_s
        else:  # pragma: no cover - private defensive branch
            raise ValueError(f"unsupported mode: {mode}")
    return total


def load_hourly_moisture_metadata() -> dict[str, Any]:
    """
    Summary:
        Load traceability metadata for Clause 6.5.14 hourly moisture-content and latent-load helpers.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14
        Annex: A and B
        Equation/Table: Equations (71) to (84); Tables A.20 and B.20
        Audit ID: ISO52016_CLAUSE_6514_METADATA
        Normative status: normative equations with Annex A/B choice metadata

    Mathematical form:
        Read-only metadata lookup; no moisture or latent-load calculation is performed.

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
        Meaning: Metadata describing implemented Clause 6.5.14 helper equations and input dependencies.

    Assumptions:
        - The package data file is distributed with the generated package.
        - Metadata are short traceability descriptions and do not reproduce copyrighted standard text.

    Sign convention:
        - Metadata only; no moisture-load sign convention is applied.

    Unit convention:
        - Units are stored as strings in the metadata file.

    Applicability:
        - Applies to audit/reporting uses of the v0.37 Clause 6.5.14 helper layer.

    Limitations:
        - Does not validate completeness against the full standard.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is not valid JSON.

    Examples:
        >>> load_hourly_moisture_metadata()["clause"]
        '6.5.14'

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_metadata_loads
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return json.loads(_data_path().read_text(encoding="utf-8"))


def get_moisture_absorption_desorption_choice_tables() -> dict[str, Any]:
    """
    Summary:
        Return normalized metadata for the Annex A/B choice of material moisture absorption and desorption treatment.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.1
        Annex: A and B
        Equation/Table: Tables A.20 and B.20
        Audit ID: ISO52016_TBL_A_20; ISO52016_TBL_B_20
        Normative status: national choice template and informative default choice

    Mathematical form:
        Table metadata only; the informative default has G_abs = 0 when absorption/desorption is not calculated.

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function takes no parameters.
            Valid range: not applicable
            Source: package data file

    Returns:
        Type: dict[str, Any]
        Unit: mixed metadata and kg/s default descriptor
        Meaning: Normalized Annex A/B metadata for the material moisture absorption/desorption choice.

    Assumptions:
        - Table contents are represented as short normalized metadata only.
        - No national choice is selected automatically by this lookup.

    Sign convention:
        - Positive G_abs means moisture absorption by materials; negative G_abs means desorption.

    Unit convention:
        - G_abs is expressed in kg/s when supplied to the calculation equations.

    Applicability:
        - Applies to Clause 6.5.14 moisture-balance helpers requiring G_abs input.

    Limitations:
        - Does not implement a dynamic moisture-buffering material model.

    Raises:
        FileNotFoundError: If the metadata file is missing.
        json.JSONDecodeError: If the metadata file is not valid JSON.

    Examples:
        >>> get_moisture_absorption_desorption_choice_tables()["informative_default"]["g_abs_kg_s"]
        0.0

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_table_a20_b20_metadata
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return load_hourly_moisture_metadata()["tables_a20_b20"]


def humidification_moisture_load_71_kg_s(
    air_flow_terms: list[dict[str, float]],
    minimum_moisture_content_setpoint_kg_kg: float,
    moisture_production_kg_s: float,
    moisture_absorption_kg_s: float,
    indoor_air_volume_m3: float,
    previous_internal_moisture_content_kg_kg: float,
    time_interval_s: float,
    air_density_kg_m3: float = DEFAULT_AIR_DENSITY_KG_M3,
) -> float:
    """
    Summary:
        Calculate the hourly humidification moisture supply load needed to maintain a minimum moisture set-point.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.1.1
        Annex: None
        Equation/Table: Equation (71)
        Audit ID: ISO52016_EQ_71
        Normative status: normative

    Mathematical form:
        G_HU = max(0, Σ[ρ_a q_V,k (x_set,min - x_sup,k)] - G_int + G_abs + ρ_a V_int/Δt (x_set,min - x_int,t-1)).

    Parameters:
        air_flow_terms:
            Type: list[dict[str, float]]
            Unit: m3/s and kg/kg dry air
            Meaning: Air-flow elements entering the zone, each with volume_flow_m3_s and supply_moisture_content_kg_kg.
            Valid range: volume flows >= 0, moisture contents >= 0
            Source: EPB module M5-5/M5-6 or explicit input
        minimum_moisture_content_setpoint_kg_kg:
            Type: float
            Unit: kg/kg dry air
            Meaning: Minimum moisture content set-point for humidification.
            Valid range: value greater than or equal to zero
            Source: Equation (75) or explicit input
        moisture_production_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Moisture production in the thermal zone.
            Valid range: value greater than or equal to zero
            Source: EPB module M1-6 or explicit input
        moisture_absorption_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Moisture absorption by materials; negative values represent desorption.
            Valid range: any finite value
            Source: Table A.20/B.20 choice or explicit input
        indoor_air_volume_m3:
            Type: float
            Unit: m3
            Meaning: Indoor air volume of the thermal zone.
            Valid range: value greater than or equal to zero
            Source: Clause 6.4.3 or input geometry
        previous_internal_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg dry air
            Meaning: Internal moisture content at the previous time interval.
            Valid range: value greater than or equal to zero
            Source: previous hourly state or initial condition
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Calculation time interval.
            Valid range: value greater than zero
            Source: hourly calculation setup
        air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Air density used for the moisture mass balance.
            Valid range: value greater than zero
            Source: Table 20 or altitude-adjusted explicit input

    Returns:
        Type: float
        Unit: kg/s
        Meaning: Non-negative humidification moisture supply load.

    Assumptions:
        - Mechanical supply air is untreated when this load is determined.
        - The previous internal moisture content is supplied explicitly.

    Sign convention:
        - Positive output is moisture supplied to the zone.
        - Positive G_abs removes moisture from the air and therefore increases the required humidification load.

    Unit convention:
        - Moisture loads are kg/s and moisture contents are kg/kg dry air.

    Applicability:
        - Applies to one thermally conditioned zone and one hourly interval in Clause 6.5.14.1.1.

    Limitations:
        - Does not calculate supply-air moisture content, air flows, material buffering, or control availability.

    Raises:
        ValueError: If input values or air-flow terms are invalid.

    Examples:
        >>> round(humidification_moisture_load_71_kg_s([{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.004}], 0.006, 0.00005, 0.0, 100.0, 0.005, 3600.0), 9)
        0.000224333

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_equation_71_humidification_load
            - tests/test_hourly_moisture.py::test_equation_71_clamps_negative_to_zero
            - tests/test_hourly_moisture.py::test_equation_71_rejects_negative_air_flow
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    x_min = _as_moisture_content(minimum_moisture_content_setpoint_kg_kg, "minimum_moisture_content_setpoint_kg_kg")
    g_int = _as_non_negative_float(moisture_production_kg_s, "moisture_production_kg_s")
    g_abs = _as_float(moisture_absorption_kg_s, "moisture_absorption_kg_s")
    volume = _as_non_negative_float(indoor_air_volume_m3, "indoor_air_volume_m3")
    x_prev = _as_moisture_content(previous_internal_moisture_content_kg_kg, "previous_internal_moisture_content_kg_kg")
    dt = _as_positive_float(time_interval_s, "time_interval_s")
    rho = _as_positive_float(air_density_kg_m3, "air_density_kg_m3")
    ventilation_term = _air_flow_moisture_terms(air_flow_terms, x_min, "humidification", rho)
    storage_term = rho * volume / dt * (x_min - x_prev)
    return max(0.0, ventilation_term - g_int + g_abs + storage_term)


def dehumidification_moisture_load_72_kg_s(
    air_flow_terms: list[dict[str, float]],
    maximum_moisture_content_setpoint_kg_kg: float,
    moisture_production_kg_s: float,
    moisture_absorption_kg_s: float,
    indoor_air_volume_m3: float,
    previous_internal_moisture_content_kg_kg: float,
    time_interval_s: float,
    air_density_kg_m3: float = DEFAULT_AIR_DENSITY_KG_M3,
) -> float:
    """
    Summary:
        Calculate the hourly dehumidification moisture removal load needed to maintain a maximum moisture set-point.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.1.1
        Annex: None
        Equation/Table: Equation (72)
        Audit ID: ISO52016_EQ_72
        Normative status: normative

    Mathematical form:
        G_DHU = max(0, Σ[ρ_a q_V,k (x_sup,k - x_set,max)] + G_int - G_abs - ρ_a V_int/Δt (x_set,max - x_int,t-1)).

    Parameters:
        air_flow_terms:
            Type: list[dict[str, float]]
            Unit: m3/s and kg/kg dry air
            Meaning: Air-flow elements entering the zone, each with volume_flow_m3_s and supply_moisture_content_kg_kg.
            Valid range: volume flows >= 0, moisture contents >= 0
            Source: EPB module M5-5/M5-6 or explicit input
        maximum_moisture_content_setpoint_kg_kg:
            Type: float
            Unit: kg/kg dry air
            Meaning: Maximum moisture content set-point for dehumidification.
            Valid range: value greater than or equal to zero
            Source: Equation (76) or explicit input
        moisture_production_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Moisture production in the thermal zone.
            Valid range: value greater than or equal to zero
            Source: EPB module M1-6 or explicit input
        moisture_absorption_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Moisture absorption by materials; negative values represent desorption.
            Valid range: any finite value
            Source: Table A.20/B.20 choice or explicit input
        indoor_air_volume_m3:
            Type: float
            Unit: m3
            Meaning: Indoor air volume of the thermal zone.
            Valid range: value greater than or equal to zero
            Source: Clause 6.4.3 or input geometry
        previous_internal_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg dry air
            Meaning: Internal moisture content at the previous time interval.
            Valid range: value greater than or equal to zero
            Source: previous hourly state or initial condition
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Calculation time interval.
            Valid range: value greater than zero
            Source: hourly calculation setup
        air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Air density used for the moisture mass balance.
            Valid range: value greater than zero
            Source: Table 20 or altitude-adjusted explicit input

    Returns:
        Type: float
        Unit: kg/s
        Meaning: Non-negative dehumidification moisture removal load.

    Assumptions:
        - Mechanical supply air is untreated when this load is determined.
        - The previous internal moisture content is supplied explicitly.

    Sign convention:
        - Positive output is moisture removed from the zone.
        - Positive G_abs removes moisture from the air and therefore reduces the required dehumidification load.

    Unit convention:
        - Moisture loads are kg/s and moisture contents are kg/kg dry air.

    Applicability:
        - Applies to one thermally conditioned zone and one hourly interval in Clause 6.5.14.1.1.

    Limitations:
        - Does not calculate supply-air moisture content, air flows, material buffering, or control availability.

    Raises:
        ValueError: If input values or air-flow terms are invalid.

    Examples:
        >>> round(dehumidification_moisture_load_72_kg_s([{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.012}], 0.010, 0.00005, 0.0, 100.0, 0.011, 3600.0), 9)
        0.000324333

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_equation_72_dehumidification_load
            - tests/test_hourly_moisture.py::test_equation_72_clamps_negative_to_zero
            - tests/test_hourly_moisture.py::test_equation_72_sign_of_absorption_and_desorption
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    x_max = _as_moisture_content(maximum_moisture_content_setpoint_kg_kg, "maximum_moisture_content_setpoint_kg_kg")
    g_int = _as_non_negative_float(moisture_production_kg_s, "moisture_production_kg_s")
    g_abs = _as_float(moisture_absorption_kg_s, "moisture_absorption_kg_s")
    volume = _as_non_negative_float(indoor_air_volume_m3, "indoor_air_volume_m3")
    x_prev = _as_moisture_content(previous_internal_moisture_content_kg_kg, "previous_internal_moisture_content_kg_kg")
    dt = _as_positive_float(time_interval_s, "time_interval_s")
    rho = _as_positive_float(air_density_kg_m3, "air_density_kg_m3")
    ventilation_term = _air_flow_moisture_terms(air_flow_terms, x_max, "dehumidification", rho)
    storage_term = -rho * volume / dt * (x_max - x_prev)
    return max(0.0, ventilation_term + g_int - g_abs + storage_term)


def latent_heat_load_humidification_73_w(
    humidification_moisture_load_kg_s: float,
    latent_heat_of_vaporization_j_kg: float = DEFAULT_LATENT_HEAT_OF_VAPORIZATION_J_KG,
) -> float:
    """
    Summary:
        Convert humidification moisture supply load into latent heat load.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.1.1
        Annex: None
        Equation/Table: Equation (73)
        Audit ID: ISO52016_EQ_73
        Normative status: normative

    Mathematical form:
        Φ_HU = h_we · G_HU.

    Parameters:
        humidification_moisture_load_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Humidification moisture supply load.
            Valid range: value greater than or equal to zero
            Source: Equation (71) or explicit input
        latent_heat_of_vaporization_j_kg:
            Type: float
            Unit: J/kg
            Meaning: Latent heat of vaporization of water.
            Valid range: value greater than zero
            Source: Table 20 or explicit input

    Returns:
        Type: float
        Unit: W
        Meaning: Latent heat load for humidification.

    Assumptions:
        - Latent heat of vaporization is supplied explicitly or taken from Table 20 default constant.

    Sign convention:
        - Positive output is latent load associated with humidification.

    Unit convention:
        - kg/s multiplied by J/kg gives W.

    Applicability:
        - Applies to Clause 6.5.14.1.1 hourly humidification latent-load conversion.

    Limitations:
        - Does not include sensible effects or system efficiency.

    Raises:
        ValueError: If inputs are invalid.

    Examples:
        >>> latent_heat_load_humidification_73_w(0.001, 2466000.0)
        2466.0

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_equations_73_74_latent_load_conversion
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return _as_non_negative_float(humidification_moisture_load_kg_s, "humidification_moisture_load_kg_s") * _as_positive_float(latent_heat_of_vaporization_j_kg, "latent_heat_of_vaporization_j_kg")


def latent_heat_load_dehumidification_74_w(
    dehumidification_moisture_load_kg_s: float,
    latent_heat_of_vaporization_j_kg: float = DEFAULT_LATENT_HEAT_OF_VAPORIZATION_J_KG,
) -> float:
    """
    Summary:
        Convert dehumidification moisture removal load into latent heat load.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.1.1
        Annex: None
        Equation/Table: Equation (74)
        Audit ID: ISO52016_EQ_74
        Normative status: normative

    Mathematical form:
        Φ_DHU = h_we · G_DHU.

    Parameters:
        dehumidification_moisture_load_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Dehumidification moisture removal load.
            Valid range: value greater than or equal to zero
            Source: Equation (72) or explicit input
        latent_heat_of_vaporization_j_kg:
            Type: float
            Unit: J/kg
            Meaning: Latent heat of vaporization of water.
            Valid range: value greater than zero
            Source: Table 20 or explicit input

    Returns:
        Type: float
        Unit: W
        Meaning: Latent heat load for dehumidification.

    Assumptions:
        - Latent heat of vaporization is supplied explicitly or taken from Table 20 default constant.

    Sign convention:
        - Positive output is latent load associated with dehumidification.

    Unit convention:
        - kg/s multiplied by J/kg gives W.

    Applicability:
        - Applies to Clause 6.5.14.1.1 hourly dehumidification latent-load conversion.

    Limitations:
        - Does not include sensible effects or system efficiency.

    Raises:
        ValueError: If inputs are invalid.

    Examples:
        >>> latent_heat_load_dehumidification_74_w(0.001, 2466000.0)
        2466.0

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_equations_73_74_latent_load_conversion
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return _as_non_negative_float(dehumidification_moisture_load_kg_s, "dehumidification_moisture_load_kg_s") * _as_positive_float(latent_heat_of_vaporization_j_kg, "latent_heat_of_vaporization_j_kg")


def minimum_moisture_content_setpoint_75_kg_kg(
    humidification_setpoint_relative_humidity_percent: float,
    saturation_pressure_pa: float,
    atmospheric_pressure_pa: float = DEFAULT_ATMOSPHERIC_PRESSURE_PA,
) -> float:
    """
    Summary:
        Calculate the minimum moisture content set-point from humidification relative humidity and saturation pressure.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.1.2
        Annex: None
        Equation/Table: Equation (75)
        Audit ID: ISO52016_EQ_75
        Normative status: normative

    Mathematical form:
        x_set,min = 0.622 · (φ_HU/100 · p_sat) / (p_atm - φ_HU/100 · p_sat).

    Parameters:
        humidification_setpoint_relative_humidity_percent:
            Type: float
            Unit: percent
            Meaning: Set-point relative humidity for humidification.
            Valid range: 0 to 100
            Source: EPB module M1-6 or explicit input
        saturation_pressure_pa:
            Type: float
            Unit: Pa
            Meaning: Saturation pressure of zone air.
            Valid range: value greater than or equal to zero and lower than atmospheric pressure after RH scaling
            Source: Equation (77) or explicit input
        atmospheric_pressure_pa:
            Type: float
            Unit: Pa
            Meaning: Atmospheric pressure.
            Valid range: value greater than zero
            Source: Table 20 or explicit input

    Returns:
        Type: float
        Unit: kg/kg dry air
        Meaning: Minimum moisture content set-point.

    Assumptions:
        - Relative humidity is given in percent, not a fraction.

    Sign convention:
        - Moisture content is non-negative.

    Unit convention:
        - Pressure is Pa; moisture content is kg/kg dry air.

    Applicability:
        - Applies to Clause 6.5.14.1.2 set-point conversion for humidification.

    Limitations:
        - Does not calculate relative humidity from measured moisture content.

    Raises:
        ValueError: If pressure or relative humidity inputs are invalid.

    Examples:
        >>> round(minimum_moisture_content_setpoint_75_kg_kg(50.0, 2332.596), 6)
        0.007245

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_equations_75_76_moisture_content_setpoints
            - tests/test_hourly_moisture.py::test_moisture_setpoint_rejects_invalid_relative_humidity
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    rh = _as_relative_humidity_percent(humidification_setpoint_relative_humidity_percent, "humidification_setpoint_relative_humidity_percent") / 100.0
    p_sat = _as_non_negative_float(saturation_pressure_pa, "saturation_pressure_pa")
    p_atm = _as_positive_float(atmospheric_pressure_pa, "atmospheric_pressure_pa")
    vapour_pressure = rh * p_sat
    if vapour_pressure >= p_atm:
        raise ValueError("relative-humidity-scaled saturation pressure must be lower than atmospheric pressure")
    return 0.622 * vapour_pressure / (p_atm - vapour_pressure)


def maximum_moisture_content_setpoint_76_kg_kg(
    dehumidification_setpoint_relative_humidity_percent: float,
    saturation_pressure_pa: float,
    atmospheric_pressure_pa: float = DEFAULT_ATMOSPHERIC_PRESSURE_PA,
) -> float:
    """
    Summary:
        Calculate the maximum moisture content set-point from dehumidification relative humidity and saturation pressure.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.1.2
        Annex: None
        Equation/Table: Equation (76)
        Audit ID: ISO52016_EQ_76
        Normative status: normative

    Mathematical form:
        x_set,max = 0.622 · (φ_DHU/100 · p_sat) / (p_atm - φ_DHU/100 · p_sat).

    Parameters:
        dehumidification_setpoint_relative_humidity_percent:
            Type: float
            Unit: percent
            Meaning: Set-point relative humidity for dehumidification.
            Valid range: 0 to 100
            Source: EPB module M1-6 or explicit input
        saturation_pressure_pa:
            Type: float
            Unit: Pa
            Meaning: Saturation pressure of zone air.
            Valid range: value greater than or equal to zero and lower than atmospheric pressure after RH scaling
            Source: Equation (77) or explicit input
        atmospheric_pressure_pa:
            Type: float
            Unit: Pa
            Meaning: Atmospheric pressure.
            Valid range: value greater than zero
            Source: Table 20 or explicit input

    Returns:
        Type: float
        Unit: kg/kg dry air
        Meaning: Maximum moisture content set-point.

    Assumptions:
        - Relative humidity is given in percent, not a fraction.

    Sign convention:
        - Moisture content is non-negative.

    Unit convention:
        - Pressure is Pa; moisture content is kg/kg dry air.

    Applicability:
        - Applies to Clause 6.5.14.1.2 set-point conversion for dehumidification.

    Limitations:
        - Does not calculate relative humidity from measured moisture content.

    Raises:
        ValueError: If pressure or relative humidity inputs are invalid.

    Examples:
        >>> round(maximum_moisture_content_setpoint_76_kg_kg(60.0, 2332.596), 6)
        0.008707

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_equations_75_76_moisture_content_setpoints
            - tests/test_hourly_moisture.py::test_moisture_setpoint_rejects_impossible_vapour_pressure
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    rh = _as_relative_humidity_percent(dehumidification_setpoint_relative_humidity_percent, "dehumidification_setpoint_relative_humidity_percent") / 100.0
    p_sat = _as_non_negative_float(saturation_pressure_pa, "saturation_pressure_pa")
    p_atm = _as_positive_float(atmospheric_pressure_pa, "atmospheric_pressure_pa")
    vapour_pressure = rh * p_sat
    if vapour_pressure >= p_atm:
        raise ValueError("relative-humidity-scaled saturation pressure must be lower than atmospheric pressure")
    return 0.622 * vapour_pressure / (p_atm - vapour_pressure)


def saturation_pressure_zone_air_77_pa(air_temperature_c: float) -> float:
    """
    Summary:
        Calculate saturation pressure of zone air from indoor air temperature.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.1.2
        Annex: None
        Equation/Table: Equation (77)
        Audit ID: ISO52016_EQ_77
        Normative status: normative

    Mathematical form:
        p_sat,int = 611.2 · exp(17.62 · θ_int,a / (243.12 + θ_int,a)).

    Parameters:
        air_temperature_c:
            Type: float
            Unit: °C
            Meaning: Internal air temperature of the zone at the hourly interval.
            Valid range: finite value greater than -243.12 °C
            Source: hourly zone-air temperature calculation or explicit input

    Returns:
        Type: float
        Unit: Pa
        Meaning: Saturation pressure of zone air.

    Assumptions:
        - The equation is used exactly as a helper for Clause 6.5.14 set-point conversion.

    Sign convention:
        - Pressure is positive.

    Unit convention:
        - Temperature is °C and pressure is Pa.

    Applicability:
        - Applies to Clause 6.5.14.1.2 for normal building indoor air temperature ranges.

    Limitations:
        - Does not provide a psychrometric model outside the formula scope.

    Raises:
        ValueError: If the denominator would be non-positive or temperature is non-finite.

    Examples:
        >>> round(saturation_pressure_zone_air_77_pa(20.0), 1)
        2332.6

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_equation_77_saturation_pressure_at_20c
            - tests/test_hourly_moisture.py::test_equation_77_rejects_singular_temperature
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    theta = _as_float(air_temperature_c, "air_temperature_c")
    if theta <= -243.12:
        raise ValueError("air_temperature_c must be greater than -243.12 °C")
    return 611.2 * math.exp((17.62 * theta) / (243.12 + theta))


def required_central_humidification_supply_moisture_content_78_kg_kg(
    external_air_moisture_content_kg_kg: float,
    humidification_moisture_load_kg_s: float,
    mechanical_supply_air_volume_flow_m3_s: float,
    air_density_kg_m3: float = DEFAULT_AIR_DENSITY_KG_M3,
) -> float:
    """
    Summary:
        Calculate required mechanical supply-air moisture content for central humidification.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.2
        Annex: None
        Equation/Table: Equation (78)
        Audit ID: ISO52016_EQ_78
        Normative status: normative

    Mathematical form:
        x_sup,HU,req = x_e + G_HU / (ρ_a q_V,mech).

    Parameters:
        external_air_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg dry air
            Meaning: Moisture content of external air.
            Valid range: value greater than or equal to zero
            Source: EPB module M1-13 or explicit input
        humidification_moisture_load_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Humidification moisture supply load.
            Valid range: value greater than or equal to zero
            Source: Equation (71) or explicit input
        mechanical_supply_air_volume_flow_m3_s:
            Type: float
            Unit: m3/s
            Meaning: Mechanical supply air volume flow entering the zone.
            Valid range: value greater than zero
            Source: EPB module M5-5 or explicit input
        air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Air density used for conversion from volume flow to mass flow.
            Valid range: value greater than zero
            Source: Table 20 or altitude-adjusted explicit input

    Returns:
        Type: float
        Unit: kg/kg dry air
        Meaning: Required supply-air moisture content for central humidification.

    Assumptions:
        - The required moisture content is passed to external system standards for feasibility assessment.

    Sign convention:
        - Positive humidification load increases required supply-air moisture content relative to external air.

    Unit convention:
        - Moisture content is kg/kg dry air; volume flow is m3/s.

    Applicability:
        - Applies when humidification load is to be covered by central mechanical supply air.

    Limitations:
        - Does not check whether the air-conditioning system can meet the required moisture content.

    Raises:
        ValueError: If the air flow, density, or moisture load inputs are invalid.

    Examples:
        >>> round(required_central_humidification_supply_moisture_content_78_kg_kg(0.005, 0.001204, 0.1), 6)
        0.015

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_equations_78_79_required_central_supply_moisture
            - tests/test_hourly_moisture.py::test_required_central_supply_rejects_zero_mechanical_flow
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    x_e = _as_moisture_content(external_air_moisture_content_kg_kg, "external_air_moisture_content_kg_kg")
    g_hu = _as_non_negative_float(humidification_moisture_load_kg_s, "humidification_moisture_load_kg_s")
    q_mech = _as_positive_float(mechanical_supply_air_volume_flow_m3_s, "mechanical_supply_air_volume_flow_m3_s")
    rho = _as_positive_float(air_density_kg_m3, "air_density_kg_m3")
    return x_e + g_hu / (rho * q_mech)


def required_central_dehumidification_supply_moisture_content_79_kg_kg(
    external_air_moisture_content_kg_kg: float,
    dehumidification_moisture_load_kg_s: float,
    mechanical_supply_air_volume_flow_m3_s: float,
    air_density_kg_m3: float = DEFAULT_AIR_DENSITY_KG_M3,
) -> float:
    """
    Summary:
        Calculate required mechanical supply-air moisture content for central dehumidification.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.2
        Annex: None
        Equation/Table: Equation (79)
        Audit ID: ISO52016_EQ_79
        Normative status: normative

    Mathematical form:
        x_sup,DHU,req = x_e - G_DHU / (ρ_a q_V,mech).

    Parameters:
        external_air_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg dry air
            Meaning: Moisture content of external air.
            Valid range: value greater than or equal to zero
            Source: EPB module M1-13 or explicit input
        dehumidification_moisture_load_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Dehumidification moisture removal load.
            Valid range: value greater than or equal to zero
            Source: Equation (72) or explicit input
        mechanical_supply_air_volume_flow_m3_s:
            Type: float
            Unit: m3/s
            Meaning: Mechanical supply air volume flow entering the zone.
            Valid range: value greater than zero
            Source: EPB module M5-5 or explicit input
        air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Air density used for conversion from volume flow to mass flow.
            Valid range: value greater than zero
            Source: Table 20 or altitude-adjusted explicit input

    Returns:
        Type: float
        Unit: kg/kg dry air
        Meaning: Required supply-air moisture content for central dehumidification.

    Assumptions:
        - The required moisture content is passed to external system standards for feasibility assessment.

    Sign convention:
        - Positive dehumidification load decreases required supply-air moisture content relative to external air.

    Unit convention:
        - Moisture content is kg/kg dry air; volume flow is m3/s.

    Applicability:
        - Applies when dehumidification load is to be covered by central mechanical supply air.

    Limitations:
        - Does not check whether the air-conditioning system can meet the required moisture content.
        - A negative result indicates that the requested removal exceeds the external-air moisture content at the supplied flow; it is not silently clipped.

    Raises:
        ValueError: If the air flow, density, or moisture load inputs are invalid.

    Examples:
        >>> round(required_central_dehumidification_supply_moisture_content_79_kg_kg(0.012, 0.001204, 0.1), 6)
        0.002

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_equations_78_79_required_central_supply_moisture
            - tests/test_hourly_moisture.py::test_equation_79_allows_negative_result_without_clipping
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    x_e = _as_moisture_content(external_air_moisture_content_kg_kg, "external_air_moisture_content_kg_kg")
    g_dhu = _as_non_negative_float(dehumidification_moisture_load_kg_s, "dehumidification_moisture_load_kg_s")
    q_mech = _as_positive_float(mechanical_supply_air_volume_flow_m3_s, "mechanical_supply_air_volume_flow_m3_s")
    rho = _as_positive_float(air_density_kg_m3, "air_density_kg_m3")
    return x_e - g_dhu / (rho * q_mech)


def system_specific_zone_moisture_content_80_kg_kg(
    air_flow_terms: list[dict[str, float]],
    moisture_production_kg_s: float,
    moisture_absorption_kg_s: float,
    indoor_air_volume_m3: float,
    previous_internal_moisture_content_kg_kg: float,
    time_interval_s: float,
    air_density_kg_m3: float = DEFAULT_AIR_DENSITY_KG_M3,
) -> float:
    """
    Summary:
        Calculate resulting zone moisture content when actual system-specific supply-air moisture content is known.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.2
        Annex: None
        Equation/Table: Equation (80)
        Audit ID: ISO52016_EQ_80
        Normative status: normative

    Mathematical form:
        x_int,t = (Σ[ρ_a q_V,k x_sup,k] + G_int - G_abs + ρ_a V_int/Δt · x_int,t-1) / (Σ[ρ_a q_V,k] + ρ_a V_int/Δt).

    Parameters:
        air_flow_terms:
            Type: list[dict[str, float]]
            Unit: m3/s and kg/kg dry air
            Meaning: Air-flow elements entering the zone; mechanical flow shall use actual system-specific supply moisture content where applicable.
            Valid range: volume flows >= 0, moisture contents >= 0
            Source: EPB modules M5-5/M5-6/M6-5/M7-5 or explicit input
        moisture_production_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Moisture production in the thermal zone.
            Valid range: value greater than or equal to zero
            Source: EPB module M1-6 or explicit input
        moisture_absorption_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Moisture absorption by materials; negative values represent desorption.
            Valid range: any finite value
            Source: Table A.20/B.20 choice or explicit input
        indoor_air_volume_m3:
            Type: float
            Unit: m3
            Meaning: Indoor air volume of the thermal zone.
            Valid range: value greater than or equal to zero
            Source: Clause 6.4.3 or input geometry
        previous_internal_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg dry air
            Meaning: Internal moisture content at the previous time interval.
            Valid range: value greater than or equal to zero
            Source: previous hourly state or initial condition
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Calculation time interval.
            Valid range: value greater than zero
            Source: hourly calculation setup
        air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Air density used for the moisture mass balance.
            Valid range: value greater than zero
            Source: Table 20 or altitude-adjusted explicit input

    Returns:
        Type: float
        Unit: kg/kg dry air
        Meaning: Resulting actual system-specific internal moisture content.

    Assumptions:
        - Actual supply-air moisture content from central systems is already embedded in air_flow_terms.

    Sign convention:
        - Positive G_abs removes moisture from the zone air; negative G_abs adds moisture to the zone air.

    Unit convention:
        - Moisture content is kg/kg dry air; moisture source terms are kg/s.

    Applicability:
        - Applies to Clause 6.5.14.2 central humidification/dehumidification post-system moisture balance.

    Limitations:
        - Does not determine whether the central system can meet a required supply-air moisture content.

    Raises:
        ValueError: If inputs are invalid or the equation denominator is zero.

    Examples:
        >>> round(system_specific_zone_moisture_content_80_kg_kg([{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.006}], 0.00005, 0.0, 100.0, 0.005, 3600.0), 6)
        0.005683

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_equation_80_system_specific_zone_moisture_content
            - tests/test_hourly_moisture.py::test_equation_80_rejects_zero_denominator
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    g_int = _as_non_negative_float(moisture_production_kg_s, "moisture_production_kg_s")
    g_abs = _as_float(moisture_absorption_kg_s, "moisture_absorption_kg_s")
    volume = _as_non_negative_float(indoor_air_volume_m3, "indoor_air_volume_m3")
    x_prev = _as_moisture_content(previous_internal_moisture_content_kg_kg, "previous_internal_moisture_content_kg_kg")
    dt = _as_positive_float(time_interval_s, "time_interval_s")
    rho = _as_positive_float(air_density_kg_m3, "air_density_kg_m3")
    weighted_supply = _air_flow_moisture_terms(air_flow_terms, 0.0, "weighted_supply", rho)
    entering_air_mass_flow = _air_flow_moisture_terms(air_flow_terms, 0.0, "mass_flow", rho)
    storage_coeff = rho * volume / dt
    denominator = entering_air_mass_flow + storage_coeff
    if denominator <= 0.0:
        raise ValueError("equation (80) denominator must be greater than zero")
    return (weighted_supply + g_int - g_abs + storage_coeff * x_prev) / denominator


def system_specific_moisture_loads_81_kg_s(
    actual_system_specific_supply_moisture_content_kg_kg: float,
    external_air_moisture_content_kg_kg: float,
    mechanical_supply_air_volume_flow_m3_s: float,
    air_density_kg_m3: float = DEFAULT_AIR_DENSITY_KG_M3,
) -> dict[str, float]:
    """
    Summary:
        Split the system-specific central supply-air moisture difference into humidification and dehumidification loads.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.2
        Annex: None
        Equation/Table: Equation (81)
        Audit ID: ISO52016_EQ_81
        Normative status: normative

    Mathematical form:
        G_HU/DHU,ss = ρ_a q_V,mech (x_sup,ss - x_e); G_HU,ss = max(0, G_HU/DHU,ss); G_DHU,ss = max(0, -G_HU/DHU,ss).

    Parameters:
        actual_system_specific_supply_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg dry air
            Meaning: Actual system-specific moisture content of mechanical supply air.
            Valid range: value greater than or equal to zero
            Source: EPB modules M6-5/M7-5 or explicit input
        external_air_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg dry air
            Meaning: Moisture content of external air.
            Valid range: value greater than or equal to zero
            Source: EPB module M1-13 or explicit input
        mechanical_supply_air_volume_flow_m3_s:
            Type: float
            Unit: m3/s
            Meaning: Mechanical supply air volume flow entering the zone.
            Valid range: value greater than or equal to zero
            Source: EPB module M5-5 or explicit input
        air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Air density used for conversion from volume flow to mass flow.
            Valid range: value greater than zero
            Source: Table 20 or altitude-adjusted explicit input

    Returns:
        Type: dict[str, float]
        Unit: kg/s
        Meaning: Net signed system-specific moisture load and non-negative humidification/dehumidification components.

    Assumptions:
        - Positive net load means humidification of the supply air relative to external air.

    Sign convention:
        - Positive net_system_specific_moisture_load_kg_s is humidification; negative net value is dehumidification.

    Unit convention:
        - Moisture loads are kg/s and moisture contents are kg/kg dry air.

    Applicability:
        - Applies to central system-specific supply-air moisture evaluation in Clause 6.5.14.2.

    Limitations:
        - Does not determine central-system feasibility or energy use.

    Raises:
        ValueError: If inputs are invalid.

    Examples:
        >>> system_specific_moisture_loads_81_kg_s(0.010, 0.006, 0.1)["humidification_moisture_load_kg_s"] > 0
        True

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_equation_81_system_specific_load_split
            - tests/test_hourly_moisture.py::test_equation_81_dehumidification_branch
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    x_sup_ss = _as_moisture_content(actual_system_specific_supply_moisture_content_kg_kg, "actual_system_specific_supply_moisture_content_kg_kg")
    x_e = _as_moisture_content(external_air_moisture_content_kg_kg, "external_air_moisture_content_kg_kg")
    q_mech = _as_non_negative_float(mechanical_supply_air_volume_flow_m3_s, "mechanical_supply_air_volume_flow_m3_s")
    rho = _as_positive_float(air_density_kg_m3, "air_density_kg_m3")
    net = rho * q_mech * (x_sup_ss - x_e)
    return {
        "net_system_specific_moisture_load_kg_s": net,
        "humidification_moisture_load_kg_s": max(0.0, net),
        "dehumidification_moisture_load_kg_s": max(0.0, -net),
    }


def system_specific_latent_heat_load_humidification_82_w(
    system_specific_humidification_moisture_load_kg_s: float,
    latent_heat_of_vaporization_j_kg: float = DEFAULT_LATENT_HEAT_OF_VAPORIZATION_J_KG,
) -> float:
    """
    Summary:
        Convert system-specific humidification moisture load into latent heat load.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.2
        Annex: None
        Equation/Table: Equation (82)
        Audit ID: ISO52016_EQ_82
        Normative status: normative

    Mathematical form:
        Φ_HU,ss = h_we · G_HU,ss.

    Parameters:
        system_specific_humidification_moisture_load_kg_s:
            Type: float
            Unit: kg/s
            Meaning: System-specific humidification moisture supply load.
            Valid range: value greater than or equal to zero
            Source: Equation (81) or explicit input
        latent_heat_of_vaporization_j_kg:
            Type: float
            Unit: J/kg
            Meaning: Latent heat of vaporization of water.
            Valid range: value greater than zero
            Source: Table 20 or explicit input

    Returns:
        Type: float
        Unit: W
        Meaning: System-specific latent heat load for humidification.

    Assumptions:
        - Latent heat of vaporization is supplied explicitly or taken from Table 20 default constant.

    Sign convention:
        - Positive output is latent load associated with system-specific humidification.

    Unit convention:
        - kg/s multiplied by J/kg gives W.

    Applicability:
        - Applies to Clause 6.5.14.2 system-specific humidification latent-load conversion.

    Limitations:
        - Does not include system efficiency or sensible effects.

    Raises:
        ValueError: If inputs are invalid.

    Examples:
        >>> system_specific_latent_heat_load_humidification_82_w(0.001, 2466000.0)
        2466.0

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_equations_82_83_system_specific_latent_loads
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return _as_non_negative_float(system_specific_humidification_moisture_load_kg_s, "system_specific_humidification_moisture_load_kg_s") * _as_positive_float(latent_heat_of_vaporization_j_kg, "latent_heat_of_vaporization_j_kg")


def system_specific_latent_heat_load_dehumidification_83_w(
    system_specific_dehumidification_moisture_load_kg_s: float,
    latent_heat_of_vaporization_j_kg: float = DEFAULT_LATENT_HEAT_OF_VAPORIZATION_J_KG,
) -> float:
    """
    Summary:
        Convert system-specific dehumidification moisture load into latent heat load.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.2
        Annex: None
        Equation/Table: Equation (83)
        Audit ID: ISO52016_EQ_83
        Normative status: normative

    Mathematical form:
        Φ_DHU,ss = h_we · G_DHU,ss.

    Parameters:
        system_specific_dehumidification_moisture_load_kg_s:
            Type: float
            Unit: kg/s
            Meaning: System-specific dehumidification moisture removal load.
            Valid range: value greater than or equal to zero
            Source: Equation (81) or explicit input
        latent_heat_of_vaporization_j_kg:
            Type: float
            Unit: J/kg
            Meaning: Latent heat of vaporization of water.
            Valid range: value greater than zero
            Source: Table 20 or explicit input

    Returns:
        Type: float
        Unit: W
        Meaning: System-specific latent heat load for dehumidification.

    Assumptions:
        - Latent heat of vaporization is supplied explicitly or taken from Table 20 default constant.

    Sign convention:
        - Positive output is latent load associated with system-specific dehumidification.

    Unit convention:
        - kg/s multiplied by J/kg gives W.

    Applicability:
        - Applies to Clause 6.5.14.2 system-specific dehumidification latent-load conversion.

    Limitations:
        - Does not include system efficiency or sensible effects.

    Raises:
        ValueError: If inputs are invalid.

    Examples:
        >>> system_specific_latent_heat_load_dehumidification_83_w(0.001, 2466000.0)
        2466.0

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_equations_82_83_system_specific_latent_loads
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return _as_non_negative_float(system_specific_dehumidification_moisture_load_kg_s, "system_specific_dehumidification_moisture_load_kg_s") * _as_positive_float(latent_heat_of_vaporization_j_kg, "latent_heat_of_vaporization_j_kg")



def local_or_no_humidification_zone_moisture_content_84_kg_kg(
    air_flow_terms: list[dict[str, float]],
    local_system_moisture_supply_or_removal_kg_s: float,
    moisture_production_kg_s: float,
    moisture_absorption_kg_s: float,
    indoor_air_volume_m3: float,
    previous_internal_moisture_content_kg_kg: float,
    time_interval_s: float,
    air_density_kg_m3: float = DEFAULT_AIR_DENSITY_KG_M3,
) -> float:
    """
    Summary:
        Calculate resulting zone moisture content for local or no humidification/dehumidification.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14.3
        Annex: None
        Equation/Table: Equation (84)
        Audit ID: ISO52016_EQ_84
        Normative status: normative

    Mathematical form:
        x_int,t = (Σ[ρ_a q_V,k x_sup,k] + G_HU/DHU,ss + G_int - G_abs + ρ_a V_int/Δt · x_int,t-1) / (Σ[ρ_a q_V,k] + ρ_a V_int/Δt).

    Parameters:
        air_flow_terms:
            Type: list[dict[str, float]]
            Unit: m3/s and kg/kg dry air
            Meaning: Air-flow elements entering the zone; for mechanical ventilation in this equation the supply moisture content shall be untreated external-air moisture content.
            Valid range: volume flows >= 0, moisture contents >= 0
            Source: EPB modules M5-5/M5-6/M1-13 or explicit input
        local_system_moisture_supply_or_removal_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Actual local humidification/dehumidification moisture source term; positive means local moisture supply, negative means local moisture removal, and zero means no local system.
            Valid range: any finite value
            Source: EPB modules M6-5/M7-5 or explicit input
        moisture_production_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Moisture production in the thermal zone.
            Valid range: value greater than or equal to zero
            Source: EPB module M1-6 or explicit input
        moisture_absorption_kg_s:
            Type: float
            Unit: kg/s
            Meaning: Moisture absorption by materials; negative values represent desorption.
            Valid range: any finite value
            Source: Table A.20/B.20 choice or explicit input
        indoor_air_volume_m3:
            Type: float
            Unit: m3
            Meaning: Indoor air volume of the thermal zone.
            Valid range: value greater than or equal to zero
            Source: Clause 6.4.3 or input geometry
        previous_internal_moisture_content_kg_kg:
            Type: float
            Unit: kg/kg dry air
            Meaning: Internal moisture content at the previous time interval.
            Valid range: value greater than or equal to zero
            Source: previous hourly state or initial condition
        time_interval_s:
            Type: float
            Unit: s
            Meaning: Calculation time interval.
            Valid range: value greater than zero
            Source: hourly calculation setup
        air_density_kg_m3:
            Type: float
            Unit: kg/m3
            Meaning: Air density used for the moisture mass balance.
            Valid range: value greater than zero
            Source: Table 20 or altitude-adjusted explicit input

    Returns:
        Type: float
        Unit: kg/kg dry air
        Meaning: Resulting internal zone-air moisture content for local or no humidification/dehumidification.

    Assumptions:
        - All supply air-flow moisture contents are explicitly supplied.
        - For the no-system branch, local_system_moisture_supply_or_removal_kg_s is explicitly set to zero.
        - No material moisture-buffering model is applied unless moisture_absorption_kg_s is explicitly supplied.

    Sign convention:
        - Positive local_system_moisture_supply_or_removal_kg_s increases zone moisture content.
        - Negative local_system_moisture_supply_or_removal_kg_s removes moisture from the zone.
        - Positive G_abs removes moisture from zone air; negative G_abs adds moisture to zone air.

    Unit convention:
        - Moisture content is kg/kg dry air; moisture source terms are kg/s; time interval is s.

    Applicability:
        - Applies to Clause 6.5.14.3 for a single thermally conditioned zone and one hourly interval with local or no (de-)humidification.

    Limitations:
        - Does not determine local system feasibility, local system energy use, or automatic control actions.
        - Does not assemble a full multi-hour moisture simulation loop.

    Raises:
        ValueError: If inputs are invalid or the equation denominator is zero.

    Examples:
        >>> round(local_or_no_humidification_zone_moisture_content_84_kg_kg([{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.005}], 0.00002, 0.00003, 0.0, 100.0, 0.006, 3600.0), 6)
        0.005805

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_equation_84_local_or_no_humidification_zone_moisture_content
            - tests/test_hourly_moisture.py::test_equation_84_no_system_zero_local_term
            - tests/test_hourly_moisture.py::test_equation_84_sign_convention_local_supply_and_removal
            - tests/test_hourly_moisture.py::test_equation_84_rejects_zero_denominator
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    g_local = _as_float(local_system_moisture_supply_or_removal_kg_s, "local_system_moisture_supply_or_removal_kg_s")
    g_int = _as_non_negative_float(moisture_production_kg_s, "moisture_production_kg_s")
    g_abs = _as_float(moisture_absorption_kg_s, "moisture_absorption_kg_s")
    volume = _as_non_negative_float(indoor_air_volume_m3, "indoor_air_volume_m3")
    x_prev = _as_moisture_content(previous_internal_moisture_content_kg_kg, "previous_internal_moisture_content_kg_kg")
    dt = _as_positive_float(time_interval_s, "time_interval_s")
    rho = _as_positive_float(air_density_kg_m3, "air_density_kg_m3")
    weighted_supply = _air_flow_moisture_terms(air_flow_terms, 0.0, "weighted_supply", rho)
    entering_air_mass_flow = _air_flow_moisture_terms(air_flow_terms, 0.0, "mass_flow", rho)
    storage_coeff = rho * volume / dt
    denominator = entering_air_mass_flow + storage_coeff
    if denominator <= 0.0:
        raise ValueError("equation (84) denominator must be greater than zero")
    return (weighted_supply + g_local + g_int - g_abs + storage_coeff * x_prev) / denominator


def summarize_hourly_moisture_content_and_latent_heat_load_6_5_14(inputs: dict[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run a compact Clause 6.5.14 hourly moisture-content and latent-heat-load precheck from explicit inputs.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.14
        Annex: A and B
        Equation/Table: Equations (71) to (84); Tables A.20 and B.20
        Audit ID: ISO52016_PROC_6514_PRECHECK
        Normative status: implementation procedure wrapper around normative equations

    Mathematical form:
        Sequential helper wrapper: p_sat -> x_set,min/max -> G_HU/G_DHU -> Φ_HU/Φ_DHU -> central supply requirements -> system-specific moisture state and loads -> optional local/no-system Equation (84) branch.

    Parameters:
        inputs:
            Type: dict[str, Any]
            Unit: mixed explicit SI and ISO units
            Meaning: Input block containing air temperature, RH set-points, air-flow terms, moisture production, G_abs, air volume, previous moisture state, optional central system data, and optional local/no-system Eq. (84) data.
            Valid range: validated by individual helper functions
            Source: user-facing JSON example or caller

    Returns:
        Type: dict[str, Any]
        Unit: mixed kg/kg dry air, kg/s, Pa, and W
        Meaning: Calculated Clause 6.5.14 helper outputs and traceability metadata.

    Assumptions:
        - All upstream EPB-module values are explicitly supplied in the input block.
        - Mechanical supply-air actual moisture content and local/no-system Eq. (84) source terms are only used when supplied.

    Sign convention:
        - Positive humidification means moisture supplied; positive dehumidification means moisture removed.
        - Positive G_abs means moisture absorption by materials.

    Unit convention:
        - Moisture contents are kg/kg dry air, pressure is Pa, heat-flow rates are W, and time interval is s.

    Applicability:
        - Applies to a single-zone, single-hour precheck of the implemented Clause 6.5.14 helper layer.

    Limitations:
        - Does not assemble the full hourly thermal or moisture solver.
        - Does not assemble the full hourly thermal or moisture solver.

    Raises:
        ValueError: If required input keys are missing or invalid.

    Examples:
        >>> result = summarize_hourly_moisture_content_and_latent_heat_load_6_5_14({"air_temperature_c": 20.0, "humidification_setpoint_relative_humidity_percent": 40.0, "dehumidification_setpoint_relative_humidity_percent": 60.0, "external_air_moisture_content_kg_kg": 0.005, "air_flow_terms": [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.005}], "moisture_production_kg_s": 0.00002, "moisture_absorption_kg_s": 0.0, "indoor_air_volume_m3": 100.0, "previous_internal_moisture_content_kg_kg": 0.006, "time_interval_s": 3600.0, "mechanical_supply_air_volume_flow_m3_s": 0.1})
        >>> "humidification_moisture_load_kg_s" in result
        True

    Tests:
        Unit tests:
            - tests/test_hourly_moisture.py::test_summary_precheck_outputs_core_keys
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not isinstance(inputs, dict):
        raise ValueError("inputs must be an object")
    required = [
        "air_temperature_c",
        "humidification_setpoint_relative_humidity_percent",
        "dehumidification_setpoint_relative_humidity_percent",
        "external_air_moisture_content_kg_kg",
        "air_flow_terms",
        "moisture_production_kg_s",
        "moisture_absorption_kg_s",
        "indoor_air_volume_m3",
        "previous_internal_moisture_content_kg_kg",
        "time_interval_s",
    ]
    missing = [key for key in required if key not in inputs]
    if missing:
        raise ValueError(f"hourly moisture precheck input missing required keys: {missing}")

    rho = _as_positive_float(inputs.get("air_density_kg_m3", DEFAULT_AIR_DENSITY_KG_M3), "air_density_kg_m3")
    h_we = _as_positive_float(inputs.get("latent_heat_of_vaporization_j_kg", DEFAULT_LATENT_HEAT_OF_VAPORIZATION_J_KG), "latent_heat_of_vaporization_j_kg")
    p_atm = _as_positive_float(inputs.get("atmospheric_pressure_pa", DEFAULT_ATMOSPHERIC_PRESSURE_PA), "atmospheric_pressure_pa")
    p_sat = saturation_pressure_zone_air_77_pa(inputs["air_temperature_c"])
    x_min = minimum_moisture_content_setpoint_75_kg_kg(inputs["humidification_setpoint_relative_humidity_percent"], p_sat, p_atm)
    x_max = maximum_moisture_content_setpoint_76_kg_kg(inputs["dehumidification_setpoint_relative_humidity_percent"], p_sat, p_atm)
    g_hu = humidification_moisture_load_71_kg_s(
        inputs["air_flow_terms"],
        x_min,
        inputs["moisture_production_kg_s"],
        inputs["moisture_absorption_kg_s"],
        inputs["indoor_air_volume_m3"],
        inputs["previous_internal_moisture_content_kg_kg"],
        inputs["time_interval_s"],
        rho,
    )
    g_dhu = dehumidification_moisture_load_72_kg_s(
        inputs["air_flow_terms"],
        x_max,
        inputs["moisture_production_kg_s"],
        inputs["moisture_absorption_kg_s"],
        inputs["indoor_air_volume_m3"],
        inputs["previous_internal_moisture_content_kg_kg"],
        inputs["time_interval_s"],
        rho,
    )
    result: dict[str, Any] = {
        "clause": "6.5.14",
        "saturation_pressure_pa": p_sat,
        "minimum_moisture_content_setpoint_kg_kg": x_min,
        "maximum_moisture_content_setpoint_kg_kg": x_max,
        "humidification_moisture_load_kg_s": g_hu,
        "dehumidification_moisture_load_kg_s": g_dhu,
        "humidification_latent_heat_load_w": latent_heat_load_humidification_73_w(g_hu, h_we),
        "dehumidification_latent_heat_load_w": latent_heat_load_dehumidification_74_w(g_dhu, h_we),
        "tables_a20_b20": get_moisture_absorption_desorption_choice_tables(),
    }
    q_mech = inputs.get("mechanical_supply_air_volume_flow_m3_s")
    if q_mech is not None:
        result["required_central_humidification_supply_moisture_content_kg_kg"] = required_central_humidification_supply_moisture_content_78_kg_kg(
            inputs["external_air_moisture_content_kg_kg"], g_hu, q_mech, rho
        )
        result["required_central_dehumidification_supply_moisture_content_kg_kg"] = required_central_dehumidification_supply_moisture_content_79_kg_kg(
            inputs["external_air_moisture_content_kg_kg"], g_dhu, q_mech, rho
        )
        if "actual_system_specific_supply_moisture_content_kg_kg" in inputs:
            system_air_flow_terms = inputs.get("system_specific_air_flow_terms")
            if system_air_flow_terms is None:
                system_air_flow_terms = list(inputs["air_flow_terms"])
                # Replace only the first matching mechanical flow in the compact precheck input.
                system_air_flow_terms = [dict(term) for term in system_air_flow_terms]
                if system_air_flow_terms:
                    system_air_flow_terms[0]["supply_moisture_content_kg_kg"] = inputs["actual_system_specific_supply_moisture_content_kg_kg"]
            result["system_specific_zone_moisture_content_kg_kg"] = system_specific_zone_moisture_content_80_kg_kg(
                system_air_flow_terms,
                inputs["moisture_production_kg_s"],
                inputs["moisture_absorption_kg_s"],
                inputs["indoor_air_volume_m3"],
                inputs["previous_internal_moisture_content_kg_kg"],
                inputs["time_interval_s"],
                rho,
            )
            split = system_specific_moisture_loads_81_kg_s(
                inputs["actual_system_specific_supply_moisture_content_kg_kg"],
                inputs["external_air_moisture_content_kg_kg"],
                q_mech,
                rho,
            )
            result["system_specific_moisture_loads"] = split
            result["system_specific_humidification_latent_heat_load_w"] = system_specific_latent_heat_load_humidification_82_w(
                split["humidification_moisture_load_kg_s"], h_we
            )
            result["system_specific_dehumidification_latent_heat_load_w"] = system_specific_latent_heat_load_dehumidification_83_w(
                split["dehumidification_moisture_load_kg_s"], h_we
            )
    if "local_system_moisture_supply_or_removal_kg_s" in inputs:
        result["local_or_no_humidification_zone_moisture_content_kg_kg"] = local_or_no_humidification_zone_moisture_content_84_kg_kg(
            inputs["air_flow_terms"],
            inputs["local_system_moisture_supply_or_removal_kg_s"],
            inputs["moisture_production_kg_s"],
            inputs["moisture_absorption_kg_s"],
            inputs["indoor_air_volume_m3"],
            inputs["previous_internal_moisture_content_kg_kg"],
            inputs["time_interval_s"],
            rho,
        )
    return result
