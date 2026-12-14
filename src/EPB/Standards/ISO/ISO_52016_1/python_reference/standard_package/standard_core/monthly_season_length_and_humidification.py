"""Monthly season-length and latent humidity helpers for ISO 52016-1 Clauses 6.6.13 and 6.6.14.

This module implements the monthly-method season-length approximation procedures
from Clause 6.6.13 and the first monthly humidification/dehumidification helper
equations from Clause 6.6.14. It does not implement EPB module M5-5 mechanical
airflow calculations, M7-1 cooling-system dehumidification fractions, or climate
and use-condition preprocessing.
"""

from __future__ import annotations

import math
from collections.abc import Mapping, Sequence
from typing import Any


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


def _as_fraction(value: float, name: str) -> float:
    number = _as_float(value, name)
    if not 0.0 <= number <= 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def _monthly_vector(values: Sequence[float], name: str, *, non_negative: bool = True) -> list[float]:
    if isinstance(values, (str, bytes)) or not isinstance(values, Sequence):
        raise ValueError(f"{name} must be a sequence of 12 numeric values")
    if len(values) != 12:
        raise ValueError(f"{name} must contain exactly 12 monthly values")
    result = []
    for index, value in enumerate(values, start=1):
        number = _as_float(value, f"{name}[{index}]")
        if non_negative and number < 0.0:
            raise ValueError(f"{name}[{index}] must be greater than or equal to zero")
        result.append(number)
    return result


def _doc(summary: str, clause: str, equation: str, audit_id: str, math_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str, normative_status: str = "normative") -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: {clause}
        Annex: None
        Equation/Table: {equation}
        Audit ID: {audit_id}
        Normative status: {normative_status}

    Mathematical form:
        {math_form}

    Parameters:
        input_values:
            Type: float, sequence[float], mapping, or str depending on the function signature.
            Unit: unit-explicit parameter names are used, e.g. kWh, J/kg, kg/m³, m³/s, kg·h/kg, or dimensionless fractions.
            Meaning: Audited inputs required by ISO 52016-1 Clauses 6.6.13 and 6.6.14, or explicit Annex A/B data-sheet choices.
            Valid range: Monthly needs and physical magnitudes are non-negative; fractions and efficiencies are from 0 to 1; monthly vectors contain exactly 12 values.
            Source: explicit user input, upstream Clause 6.6 monthly-method functions, Table A/B data-sheet values, or external EPB module results.

    Returns:
        Type: float, int, list[float], or dict[str, object]
        Unit: {returns}
        Meaning: Season-length count, monthly or annual latent energy need, monthly humidification fraction, or Annex A/B metadata/default lookup.

    Assumptions:
        - Inputs refer to one thermally conditioned zone unless a function explicitly aggregates 12 monthly values.
        - Mechanical supply airflow and cooling-system dehumidification fractions are explicit upstream inputs.
        - Annex B defaults are returned only by explicit lookup functions or when explicitly selected in the caller input.

    Sign convention:
        - Heating, cooling, humidification, and dehumidification needs are positive demand magnitudes in kWh.
        - Monthly season membership is true only for values strictly higher than zero.
        - Heat recovery efficiency reduces the humidification need through the factor 1 minus eta.

    Unit convention:
        - Energy quantities are kWh.
        - Latent heat of vaporization is J/kg.
        - Air density is kg/m³.
        - Mechanical supply airflow is m³/s.
        - Accumulated moisture amount is kg·h/kg dry air.
        - Equation (159) is evaluated as Wh divided by 1000 to return kWh.

    Applicability:
        - Applies to ISO 52016-1 monthly-method helper calculations for operation season length and monthly latent humidification/dehumidification needs.
        - Intended for use after monthly heating/cooling needs and relevant EPB module inputs have been prepared.

    Limitations:
        - {limitations}
        - Does not implement EPB M5-5 mechanical airflow calculation, EPB M7-1 cooling-system dehumidification fractions, or EPB M1-6/M1-13 preprocessing.
        - Does not apply national choices or Annex B defaults silently.

    Raises:
        ValueError: If numerical inputs are outside accepted ranges, monthly vectors do not contain 12 values, or an explicit lookup key is unknown.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - none_in_v0_17

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


_MONTH_NAMES = [
    "january", "february", "march", "april", "may", "june",
    "july", "august", "september", "october", "november", "december",
]

_HUMIDIFICATION_TABLES: dict[str, dict[str, object]] = {
    "ISO52016_TBL_A_39": {
        "audit_id": "ISO52016_TBL_A_39",
        "annex": "A",
        "table_number": "A.39",
        "title": "The monthly fraction of energy need for humidification",
        "formula_choice": "yes_no_template",
        "explicit_monthly_fraction_range": "0_to_1_each_month_total_1",
    },
    "ISO52016_TBL_A_40": {
        "audit_id": "ISO52016_TBL_A_40",
        "annex": "A",
        "table_number": "A.40",
        "title": "Efficiency of latent heat recovery",
        "latent_heat_recovery_efficiency_range": "0_to_1_by_heat_recovery_type",
    },
    "ISO52016_TBL_A_41": {
        "audit_id": "ISO52016_TBL_A_41",
        "annex": "A",
        "table_number": "A.41",
        "title": "Annually accumulated amount of moisture to be supplied per kg dry air supply",
        "accumulated_moisture_range_kg_h_per_kg": "0_to_infinity_by_space_category",
    },
    "ISO52016_TBL_B_39": {
        "audit_id": "ISO52016_TBL_B_39",
        "annex": "B",
        "table_number": "B.39",
        "title": "Informative default monthly fraction of energy need for humidification",
        "formula": "f_HU_m = Q_H_nd_m / Q_H_nd_an",
        "requires": "monthly and annual heating needs from the monthly or hourly heating-need calculation route",
    },
    "ISO52016_TBL_B_40": {
        "audit_id": "ISO52016_TBL_B_40",
        "annex": "B",
        "table_number": "B.40",
        "title": "Informative default efficiency of latent heat recovery",
        "default_efficiencies": {
            "moisture_transport_from_exhaust_to_supply": 0.55,
            "other_provisions": 0.0,
        },
    },
    "ISO52016_TBL_B_41": {
        "audit_id": "ISO52016_TBL_B_41",
        "annex": "B",
        "table_number": "B.41",
        "title": "Informative default annually accumulated amount of moisture to be supplied per kg dry air supply",
        "unit": "kg h/kg dry air",
        "default_values_by_space_category": {
            "SPACECAT_RES_LIV": 0.17,
            "SPACECAT_RES_INDIV_OTHER": 0.17,
            "SPACECAT_RES_COLL": 0.17,
            "SPACECAT_TH_UNCOND_OTHER": 0.0,
            "SPACECAT_TH_UNCOND_SUN": 0.0,
            "SPACECAT_TH_UNCOND_CORR": 0.0,
            "SPACECAT_OFF": 4.2,
            "SPACECAT_EDUC": 4.2,
            "SPACECAT_HOSP_BED": 4.2,
            "SPACECAT_HOSP_OTHER": 4.2,
            "SPACECAT_HOTEL": 0.17,
            "SPACECAT_REST": 0.17,
            "SPACECAT_REST_KITCH": 0.0,
            "SPACECAT_MEET": 0.17,
            "SPACECAT_AUDIT": 0.17,
            "SPACECAT_THEAT": 0.17,
        },
    },
}

_SPACE_CATEGORY_ALIASES = {
    "SPACECAT _RES_COLL": "SPACECAT_RES_COLL",
    "SPACECAT_ EDUC": "SPACECAT_EDUC",
    "SPACECAT_TH.UNCOND_OTHER": "SPACECAT_TH_UNCOND_OTHER",
    "SPACECAT_TH.UNCOND_SUN": "SPACECAT_TH_UNCOND_SUN",
    "SPACECAT_TH.UNCOND_CORR": "SPACECAT_TH_UNCOND_CORR",
}


def get_humidification_choice_tables() -> dict[str, dict[str, object]]:
    return _json_like_deepcopy(_HUMIDIFICATION_TABLES)


def _json_like_deepcopy(value: Any) -> Any:
    if isinstance(value, dict):
        return {str(k): _json_like_deepcopy(v) for k, v in value.items()}
    if isinstance(value, list):
        return [_json_like_deepcopy(v) for v in value]
    return value


get_humidification_choice_tables.__doc__ = _doc(
    "Return Annex A/B metadata and informative default data for Clause 6.6.14 humidification.",
    "6.6.14, Annex A, and Annex B",
    "Tables A.39, A.40, A.41, B.39, B.40, and B.41",
    "ISO52016_TBL_A_39_TO_B_41",
    "Data lookup only; no latent energy equation is evaluated.",
    "dict with table metadata/default data",
    "tests/test_monthly_season_length_and_humidification.py::test_humidification_choice_tables_are_exposed",
    "The function exposes table metadata and informative defaults only; using any default remains an explicit caller choice.",
    "get_humidification_choice_tables()['ISO52016_TBL_B_40']['default_efficiencies']['other_provisions']",
    "0.0",
    "normative/informative table data",
)


def heating_season_length_months(monthly_heating_needs_kwh: Sequence[float]) -> int:
    values = _monthly_vector(monthly_heating_needs_kwh, "monthly_heating_needs_kwh")
    return sum(1 for value in values if value > 0.0)


heating_season_length_months.__doc__ = _doc(
    "Approximate the heating-season length as the count of months with positive heating need.",
    "6.6.13",
    "Season-length procedure",
    "ISO52016_PROC_6613_HEATING_SEASON_LENGTH",
    "N_H = count(Q_H;nd;m > 0) over 12 months.",
    "months",
    "tests/test_monthly_season_length_and_humidification.py::test_heating_and_cooling_season_lengths_clause_6613",
    "This is the fallback approximation for operation of season-length-dependent provisions, not a detailed system-operation schedule.",
    "heating_season_length_months([0, 10, 20, 0, 0, 0, 0, 0, 0, 5, 8, 9])",
    "5",
)


def cooling_season_length_months(monthly_cooling_needs_kwh: Sequence[float]) -> int:
    values = _monthly_vector(monthly_cooling_needs_kwh, "monthly_cooling_needs_kwh")
    return sum(1 for value in values if value > 0.0)


cooling_season_length_months.__doc__ = _doc(
    "Approximate the cooling-season length as the count of months with positive cooling need.",
    "6.6.13",
    "Season-length procedure",
    "ISO52016_PROC_6613_COOLING_SEASON_LENGTH",
    "N_C = count(Q_C;nd;m > 0) over 12 months.",
    "months",
    "tests/test_monthly_season_length_and_humidification.py::test_heating_and_cooling_season_lengths_clause_6613",
    "This is the fallback approximation for operation of season-length-dependent provisions, not a detailed system-operation schedule; heating and cooling seasons may overlap.",
    "cooling_season_length_months([0, 0, 0, 0, 4, 8, 10, 9, 3, 0, 0, 0])",
    "5",
)


def humidification_monthly_fractions_from_heating_needs(monthly_heating_needs_kwh: Sequence[float]) -> list[float]:
    values = _monthly_vector(monthly_heating_needs_kwh, "monthly_heating_needs_kwh")
    annual_heating_need_kwh = sum(values)
    if annual_heating_need_kwh <= 0.0:
        raise ValueError("annual heating need must be greater than zero to use Table B.39 fraction formula")
    return [value / annual_heating_need_kwh for value in values]


humidification_monthly_fractions_from_heating_needs.__doc__ = _doc(
    "Calculate the Table B.39 informative default monthly humidification fractions from monthly heating needs.",
    "6.6.14 and Annex B",
    "Table B.39 formula",
    "ISO52016_PROC_B39_HUMIDIFICATION_FRACTIONS_FROM_HEATING_NEEDS",
    "f_HU;m = Q_H;nd;m / Q_H;nd;an for each month m.",
    "dimensionless fractions",
    "tests/test_monthly_season_length_and_humidification.py::test_table_b39_humidification_fractions_from_heating_need",
    "The formula is undefined if annual heating need is zero; explicit fractions from an Annex A/B data sheet are then required.",
    "humidification_monthly_fractions_from_heating_needs([10.0] * 12)[0]",
    "0.08333333333333333",
    "informative default formula",
)


def validate_monthly_humidification_fractions(monthly_fractions_f_hu_m: Sequence[float], *, tolerance: float = 1e-9) -> list[float]:
    values = _monthly_vector(monthly_fractions_f_hu_m, "monthly_fractions_f_hu_m", non_negative=False)
    tolerance_value = _as_non_negative_float(tolerance, "tolerance")
    for index, value in enumerate(values, start=1):
        if not 0.0 <= value <= 1.0:
            raise ValueError(f"monthly_fractions_f_hu_m[{index}] must be between 0 and 1")
    if abs(sum(values) - 1.0) > tolerance_value:
        raise ValueError("monthly humidification fractions must sum to 1 within tolerance")
    return values


validate_monthly_humidification_fractions.__doc__ = _doc(
    "Validate explicit monthly humidification fractions from an Annex A/B data sheet or user input.",
    "6.6.14 and Annex A/B",
    "Table A.39/B.39 explicit fraction path",
    "ISO52016_PROC_6614_VALIDATE_HUMIDIFICATION_FRACTIONS",
    "0 <= f_HU;m <= 1 for all months and sum(f_HU;m) = 1 within explicit tolerance.",
    "dimensionless fractions",
    "tests/test_monthly_season_length_and_humidification.py::test_validate_monthly_humidification_fractions",
    "The function validates explicit fractions only; it does not decide which national/regional data sheet applies.",
    "round(sum(validate_monthly_humidification_fractions([1/12] * 12)), 6)",
    "1.0",
)


def get_table_b40_default_latent_heat_recovery_efficiency(heat_recovery_type: str) -> float:
    key = str(heat_recovery_type).strip().lower().replace(" ", "_").replace("-", "_")
    aliases = {
        "moisture_transport": "moisture_transport_from_exhaust_to_supply",
        "moisture_transport_provisions": "moisture_transport_from_exhaust_to_supply",
        "heat_recovery_wheel": "moisture_transport_from_exhaust_to_supply",
        "other": "other_provisions",
        "none": "other_provisions",
    }
    key = aliases.get(key, key)
    data = _HUMIDIFICATION_TABLES["ISO52016_TBL_B_40"]["default_efficiencies"]
    if key not in data:
        raise ValueError(f"Unknown Table B.40 heat recovery type: {heat_recovery_type}")
    return float(data[key])


get_table_b40_default_latent_heat_recovery_efficiency.__doc__ = _doc(
    "Return an explicitly requested Table B.40 informative default latent heat recovery efficiency.",
    "6.6.14 and Annex B",
    "Table B.40",
    "ISO52016_TBL_B_40",
    "Lookup eta_HU;rvd by heat recovery type.",
    "dimensionless efficiency",
    "tests/test_monthly_season_length_and_humidification.py::test_table_b40_default_latent_heat_recovery_lookup",
    "Only the informative defaults encoded from Table B.40 are returned; no other heat-recovery type is inferred.",
    "get_table_b40_default_latent_heat_recovery_efficiency('other_provisions')",
    "0.0",
    "informative table data",
)


def get_table_b41_default_accumulated_moisture_supply_kg_h_per_kg(space_category: str) -> float:
    raw_key = str(space_category).strip()
    key = _SPACE_CATEGORY_ALIASES.get(raw_key, raw_key).upper()
    key = _SPACE_CATEGORY_ALIASES.get(key, key)
    data = _HUMIDIFICATION_TABLES["ISO52016_TBL_B_41"]["default_values_by_space_category"]
    if key not in data:
        raise ValueError(f"Unknown Table B.41 space category: {space_category}")
    return float(data[key])


get_table_b41_default_accumulated_moisture_supply_kg_h_per_kg.__doc__ = _doc(
    "Return an explicitly requested Table B.41 informative default accumulated moisture amount by space category.",
    "6.6.14 and Annex B",
    "Table B.41",
    "ISO52016_TBL_B_41",
    "Lookup (Delta x times t)_a,sup by space category.",
    "kg·h/kg dry air",
    "tests/test_monthly_season_length_and_humidification.py::test_table_b41_default_accumulated_moisture_lookup",
    "Only encoded Table B.41 categories are accepted; the function does not map local building categories automatically.",
    "get_table_b41_default_accumulated_moisture_supply_kg_h_per_kg('SPACECAT_OFF')",
    "4.2",
    "informative table data",
)


def monthly_humidification_need_kwh(
    monthly_fraction_humidification: float,
    latent_heat_vaporization_j_kg: float,
    latent_heat_recovery_efficiency: float,
    air_density_kg_m3: float,
    mechanical_supply_airflow_m3_s: float,
    accumulated_moisture_supply_kg_h_per_kg: float,
) -> float:
    fraction = _as_fraction(monthly_fraction_humidification, "monthly_fraction_humidification")
    latent_heat = _as_non_negative_float(latent_heat_vaporization_j_kg, "latent_heat_vaporization_j_kg")
    recovery_efficiency = _as_fraction(latent_heat_recovery_efficiency, "latent_heat_recovery_efficiency")
    density = _as_non_negative_float(air_density_kg_m3, "air_density_kg_m3")
    airflow = _as_non_negative_float(mechanical_supply_airflow_m3_s, "mechanical_supply_airflow_m3_s")
    moisture = _as_non_negative_float(accumulated_moisture_supply_kg_h_per_kg, "accumulated_moisture_supply_kg_h_per_kg")
    return fraction * latent_heat * (1.0 - recovery_efficiency) * density * airflow * moisture / 1000.0


monthly_humidification_need_kwh.__doc__ = _doc(
    "Calculate the monthly latent energy need for humidification.",
    "6.6.14.1",
    "Equation (159)",
    "ISO52016_EQ_159",
    "Q_HU;nd;m = f_HU;m · h_we · (1 - eta_HU;rvd) · rho_a · q_V;mech;m · (Delta x · t)_a;sup;an, with Wh-to-kWh conversion by /1000.",
    "kWh",
    "tests/test_monthly_season_length_and_humidification.py::test_monthly_humidification_need_equation_159",
    "Mechanical airflow and accumulated moisture input are explicit upstream values; the function does not calculate humidity set-points or supply-air conditions.",
    "round(monthly_humidification_need_kwh(0.25, 2466000.0, 0.55, 1.204, 0.1, 4.2), 3)",
    "140.288",
)


def monthly_dehumidification_need_kwh(
    cooling_need_kwh: float,
    fraction_sensible_cooling_need_for_dehumidification: float,
) -> float:
    cooling_need = _as_non_negative_float(cooling_need_kwh, "cooling_need_kwh")
    fraction = _as_non_negative_float(fraction_sensible_cooling_need_for_dehumidification, "fraction_sensible_cooling_need_for_dehumidification")
    return fraction * cooling_need


monthly_dehumidification_need_kwh.__doc__ = _doc(
    "Calculate the monthly latent energy need for dehumidification from sensible cooling need and an explicit system fraction.",
    "6.6.14.2",
    "Equation (160)",
    "ISO52016_EQ_160",
    "Q_DHU;nd;m = f_DHU;C;ss · Q_C;nd;m.",
    "kWh",
    "tests/test_monthly_season_length_and_humidification.py::test_monthly_dehumidification_need_equation_160",
    "The dehumidification fraction is supplied explicitly from the relevant system standard under EPB module M7-1; this package does not derive it.",
    "monthly_dehumidification_need_kwh(50.0, 0.2)",
    "10.0",
)


def annual_latent_energy_need_kwh(monthly_latent_needs_kwh: Sequence[float]) -> float:
    values = _monthly_vector(monthly_latent_needs_kwh, "monthly_latent_needs_kwh")
    return sum(values)


annual_latent_energy_need_kwh.__doc__ = _doc(
    "Calculate the annual latent energy need as the sum of monthly humidification or dehumidification needs.",
    "6.6.14.3",
    "Equation (161)",
    "ISO52016_EQ_161",
    "Q_HU/DHU;nd;an = sum_m Q_HU/DHU;nd;m.",
    "kWh",
    "tests/test_monthly_season_length_and_humidification.py::test_annual_latent_energy_need_equation_161",
    "The function aggregates one latent-energy service at a time; use it separately for humidification and dehumidification.",
    "annual_latent_energy_need_kwh([1.0] * 12)",
    "12.0",
)


def monthly_humidification_needs_kwh(
    monthly_fractions_humidification: Sequence[float],
    latent_heat_vaporization_j_kg: float,
    latent_heat_recovery_efficiency: float,
    air_density_kg_m3: float,
    mechanical_supply_airflow_m3_s: float,
    accumulated_moisture_supply_kg_h_per_kg: float,
) -> list[float]:
    fractions = validate_monthly_humidification_fractions(monthly_fractions_humidification)
    return [
        monthly_humidification_need_kwh(
            fraction,
            latent_heat_vaporization_j_kg,
            latent_heat_recovery_efficiency,
            air_density_kg_m3,
            mechanical_supply_airflow_m3_s,
            accumulated_moisture_supply_kg_h_per_kg,
        )
        for fraction in fractions
    ]


monthly_humidification_needs_kwh.__doc__ = _doc(
    "Calculate 12 monthly latent humidification needs from 12 humidification fractions and shared physical/system inputs.",
    "6.6.14.1",
    "Equation (159) repeated over 12 months",
    "ISO52016_PROC_6614_MONTHLY_HUMIDIFICATION_SERIES",
    "Apply Equation (159) to each monthly fraction f_HU;m.",
    "list of kWh values",
    "tests/test_monthly_season_length_and_humidification.py::test_monthly_humidification_series_and_summary",
    "The series helper assumes the same mechanical airflow and accumulated moisture input for the full annual/default data-sheet basis represented by Equation (159).",
    "len(monthly_humidification_needs_kwh([1/12]*12, 2466000.0, 0.0, 1.2, 0.1, 0.17))",
    "12",
)


def monthly_dehumidification_needs_kwh(
    monthly_cooling_needs_kwh: Sequence[float],
    fraction_sensible_cooling_need_for_dehumidification: float,
) -> list[float]:
    values = _monthly_vector(monthly_cooling_needs_kwh, "monthly_cooling_needs_kwh")
    return [monthly_dehumidification_need_kwh(value, fraction_sensible_cooling_need_for_dehumidification) for value in values]


monthly_dehumidification_needs_kwh.__doc__ = _doc(
    "Calculate 12 monthly latent dehumidification needs from 12 sensible cooling needs and an explicit system fraction.",
    "6.6.14.2",
    "Equation (160) repeated over 12 months",
    "ISO52016_PROC_6614_MONTHLY_DEHUMIDIFICATION_SERIES",
    "Apply Equation (160) to each monthly cooling need Q_C;nd;m.",
    "list of kWh values",
    "tests/test_monthly_season_length_and_humidification.py::test_monthly_dehumidification_series_and_summary",
    "The dehumidification fraction is external to ISO 52016-1 Clause 6.6.14 and must be supplied explicitly.",
    "monthly_dehumidification_needs_kwh([10.0] * 12, 0.1)[0]",
    "1.0",
)


def summarize_monthly_season_length_and_humidification_6_6_13_6_6_14(input_data: Mapping[str, Any]) -> dict[str, object]:
    monthly_heating = _monthly_vector(input_data["monthly_heating_needs_kwh"], "monthly_heating_needs_kwh")
    monthly_cooling = _monthly_vector(input_data["monthly_cooling_needs_kwh"], "monthly_cooling_needs_kwh")

    humidification_input = input_data.get("humidification", {})
    if not isinstance(humidification_input, Mapping):
        raise ValueError("humidification must be an object when provided")
    fraction_source = str(humidification_input.get("monthly_fraction_source", "table_b39_from_heating_needs"))
    if fraction_source == "table_b39_from_heating_needs":
        fractions = humidification_monthly_fractions_from_heating_needs(monthly_heating)
    elif fraction_source == "explicit":
        fractions = validate_monthly_humidification_fractions(humidification_input["monthly_fractions_f_hu_m"])
    else:
        raise ValueError("monthly_fraction_source must be 'table_b39_from_heating_needs' or 'explicit'")

    recovery_efficiency = humidification_input.get("latent_heat_recovery_efficiency")
    if recovery_efficiency is None and humidification_input.get("use_table_b40_default"):
        recovery_efficiency = get_table_b40_default_latent_heat_recovery_efficiency(
            humidification_input.get("heat_recovery_type", "other_provisions")
        )
    if recovery_efficiency is None:
        raise ValueError("humidification.latent_heat_recovery_efficiency is required unless use_table_b40_default is true")

    accumulated_moisture = humidification_input.get("accumulated_moisture_supply_kg_h_per_kg")
    if accumulated_moisture is None and humidification_input.get("use_table_b41_default"):
        accumulated_moisture = get_table_b41_default_accumulated_moisture_supply_kg_h_per_kg(
            humidification_input["space_category"]
        )
    if accumulated_moisture is None:
        raise ValueError("humidification.accumulated_moisture_supply_kg_h_per_kg is required unless use_table_b41_default is true")

    humidification_needs = monthly_humidification_needs_kwh(
        fractions,
        humidification_input["latent_heat_vaporization_j_kg"],
        recovery_efficiency,
        humidification_input["air_density_kg_m3"],
        humidification_input["mechanical_supply_airflow_m3_s"],
        accumulated_moisture,
    )

    dehumidification_input = input_data.get("dehumidification", {})
    if not isinstance(dehumidification_input, Mapping):
        raise ValueError("dehumidification must be an object when provided")
    dehumidification_fraction = dehumidification_input["fraction_sensible_cooling_need_for_dehumidification"]
    dehumidification_needs = monthly_dehumidification_needs_kwh(monthly_cooling, dehumidification_fraction)

    return {
        "zone_id": input_data.get("zone_id"),
        "heating_season_length_months": heating_season_length_months(monthly_heating),
        "cooling_season_length_months": cooling_season_length_months(monthly_cooling),
        "humidification_monthly_fraction_source": fraction_source,
        "monthly_humidification_fractions": fractions,
        "monthly_humidification_needs_kwh": humidification_needs,
        "annual_humidification_need_kwh": annual_latent_energy_need_kwh(humidification_needs),
        "monthly_dehumidification_needs_kwh": dehumidification_needs,
        "annual_dehumidification_need_kwh": annual_latent_energy_need_kwh(dehumidification_needs),
        "latent_heat_recovery_efficiency": recovery_efficiency,
        "accumulated_moisture_supply_kg_h_per_kg": accumulated_moisture,
        "status": "clause_6_6_13_6_6_14_monthly_season_length_and_latent_humidity_helpers_calculated_full_monthly_model_not_implemented",
    }


summarize_monthly_season_length_and_humidification_6_6_13_6_6_14.__doc__ = _doc(
    "Run a compact precheck for Clause 6.6.13 season length and Clause 6.6.14 monthly latent humidity helpers.",
    "6.6.13 and 6.6.14",
    "Procedures plus Equations (159), (160), and (161)",
    "ISO52016_PROC_6613_6614_SUMMARY",
    "Count positive heating/cooling months; derive or validate humidification fractions; apply Equations (159), (160), and (161).",
    "dict with month counts and kWh results",
    "tests/test_monthly_season_length_and_humidification.py::test_monthly_humidification_series_and_summary",
    "This wrapper is a precheck helper, not a complete monthly model; it uses explicit upstream heating/cooling needs, airflow, heat recovery, and moisture inputs.",
    "summarize_monthly_season_length_and_humidification_6_6_13_6_6_14({'monthly_heating_needs_kwh':[1.0]*12,'monthly_cooling_needs_kwh':[0.0]*12,'humidification':{'monthly_fraction_source':'table_b39_from_heating_needs','latent_heat_vaporization_j_kg':2466000.0,'latent_heat_recovery_efficiency':0.0,'air_density_kg_m3':1.2,'mechanical_supply_airflow_m3_s':0.1,'accumulated_moisture_supply_kg_h_per_kg':0.17},'dehumidification':{'fraction_sensible_cooling_need_for_dehumidification':0.0}})['heating_season_length_months']",
    "12",
)
