"""Raw-zone monthly input builder for ISO 52016-1 Clause 6.6 prechecks.

This module starts the bridge from user-facing raw monthly zone data to the
explicit upstream sub-result dictionaries required by the v0.18/v0.19 monthly
wrapper. It only orchestrates already implemented audited helpers and does not
invent EPB module outputs, national choices, product data, schedules, weather
preprocessing, or validation tolerances.
"""

from __future__ import annotations

from collections.abc import Mapping, Sequence
from typing import Any

from .monthly_annual_loop import MONTH_LABELS, run_monthly_annual_loop_6_6
from .monthly_heat_capacity import summarize_monthly_internal_effective_heat_capacity_6_6_9
from .monthly_internal_gains import summarize_monthly_internal_heat_gains_6_6_7
from .monthly_solar_heat_gains import summarize_monthly_solar_heat_gains_6_6_8
from .monthly_transmission import summarize_monthly_transmission_heat_transfer_6_6_5
from .monthly_ventilation import summarize_monthly_ventilation_heat_transfer_6_6_6
from .monthly_wrapper import run_monthly_integrated_precheck_6_6


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be a mapping")
    return value


def _as_sequence_of_mappings(value: Any, name: str) -> list[Mapping[str, Any]]:
    if not isinstance(value, Sequence) or isinstance(value, (str, bytes)):
        raise ValueError(f"{name} must be a sequence")
    result: list[Mapping[str, Any]] = []
    for index, item in enumerate(value):
        if not isinstance(item, Mapping):
            raise ValueError(f"{name}[{index}] must be a mapping")
        result.append(item)
    return result


def _as_positive_float(value: Any, name: str) -> float:
    try:
        number = float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc
    if number <= 0.0:
        raise ValueError(f"{name} must be greater than zero")
    return number


def _as_non_negative_float(value: Any, name: str) -> float:
    try:
        number = float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _month_index(value: Any, name: str) -> int:
    if isinstance(value, bool) or not isinstance(value, int):
        raise ValueError(f"{name} must be an integer from 1 to 12")
    if not 1 <= value <= 12:
        raise ValueError(f"{name} must be between 1 and 12")
    return value


def _copy_mapping(value: Mapping[str, Any] | None) -> dict[str, Any]:
    return dict(value or {})


def _doc(summary: str, math_form: str, parameters_meaning: str, returns_meaning: str, limitations: str, example_call: str, example_result: str, tests: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 package-level monthly raw-input builder
        Annex: None
        Equation/Table: Wrapper around implemented Clauses 6.6.4 to 6.6.10 helper equations; not a new ISO equation
        Audit ID: ISO52016_PROC_66_MONTHLY_RAW_ZONE_INPUT_BUILDER
        Normative status: implementation wrapper, not a standard equation

    Mathematical form:
        {math_form}

    Parameters:
        input_data:
            Type: collections.abc.Mapping[str, Any]
            Unit: mixed explicit units
            Meaning: {parameters_meaning}
            Valid range: Required sub-mappings must contain unit-explicit fields accepted by the implemented Clause 6.6 helper modules.
            Source: user JSON input, schemas/minimal_case.schema.json, or audited caller-supplied raw monthly zone data

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit units
        Meaning: {returns_meaning}

    Assumptions:
        - All supplied values refer to one thermally conditioned zone unless an annual list explicitly provides one zone for all months.
        - EPB module M1-6 schedules, M1-13 climate preprocessing, ISO 13789 product/ground routes, Annex E, and Annex F results are supplied explicitly when used.
        - The builder only delegates to already implemented audited helper functions.

    Sign convention:
        - Heating need is positive heat supplied to the zone.
        - Cooling need is positive heat extracted from the zone.
        - Transmission heat-transfer terms keep the implemented Clause 6.6.5 sign convention.

    Unit convention:
        - Heat quantities are kWh.
        - Heat-transfer coefficients are W/K.
        - Heat capacity is J/K.
        - Areas are m2, durations are h, temperatures are °C.

    Applicability:
        - Applies to transparent prechecking of ISO 52016-1 monthly-helper inputs before a full standard model exists.
        - Applies only when the raw data already use the explicit fields required by the implemented helper functions.

    Limitations:
        - {limitations}
        - This is not a full ISO 52016-1 monthly calculation model and not legal certification.
        - No national choices or informative Annex B defaults are applied silently.

    Raises:
        ValueError: If required mappings, zone identifiers, month identifiers, or numerical values are missing or invalid.
        NotImplementedError: If an upstream helper rejects an external-reference method such as monthly ventilation Method B.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - none_in_v0_20

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def build_monthly_subresults_from_raw_zone_data(input_data: Mapping[str, Any]) -> dict[str, Any]:
    data = _as_mapping(input_data, "input_data")
    zone_id = str(data.get("zone_id") or "")
    if not zone_id:
        raise ValueError("input_data.zone_id must be a non-empty string")
    month_index = _month_index(data.get("month_index"), "input_data.month_index") if "month_index" in data else None
    month_label = str(data.get("month_label") or (MONTH_LABELS[month_index] if month_index else "")) or None
    useful_floor_area_m2 = _as_non_negative_float(data.get("useful_floor_area_m2"), "input_data.useful_floor_area_m2")
    duration_h = _as_positive_float(data.get("duration_h"), "input_data.duration_h")

    climate = _as_mapping(data.get("climate"), "input_data.climate")
    temperatures = _as_mapping(data.get("calculation_temperatures"), "input_data.calculation_temperatures")
    monthly_external_air_temperature_c = float(climate["monthly_external_air_temperature_c"])
    annual_external_air_temperature_c = float(climate["annual_external_air_temperature_c"])
    calculation_temperature_heating_c = float(temperatures["heating_c"])
    calculation_temperature_cooling_c = float(temperatures["cooling_c"])

    transmission_raw = _copy_mapping(_as_mapping(data.get("monthly_transmission_raw"), "input_data.monthly_transmission_raw"))
    transmission_case = {
        **transmission_raw,
        "zone_id": zone_id,
        "duration_h": duration_h,
        "calculation_temperature_heating_c": calculation_temperature_heating_c,
        "calculation_temperature_cooling_c": calculation_temperature_cooling_c,
        "monthly_external_air_temperature_c": monthly_external_air_temperature_c,
        "annual_external_air_temperature_c": annual_external_air_temperature_c,
    }
    transmission_result = summarize_monthly_transmission_heat_transfer_6_6_5(transmission_case)

    ventilation_raw = _copy_mapping(_as_mapping(data.get("monthly_ventilation_raw"), "input_data.monthly_ventilation_raw"))
    ventilation_case = {
        **ventilation_raw,
        "zone_id": zone_id,
        "duration_h": duration_h,
        "calculation_temperature_heating_c": calculation_temperature_heating_c,
        "calculation_temperature_cooling_c": calculation_temperature_cooling_c,
        "monthly_external_air_temperature_c": monthly_external_air_temperature_c,
    }
    ventilation_result = summarize_monthly_ventilation_heat_transfer_6_6_6(ventilation_case)

    internal_raw = _copy_mapping(_as_mapping(data.get("monthly_internal_gains_raw"), "input_data.monthly_internal_gains_raw"))
    internal_case = {**internal_raw, "zone_id": zone_id, "useful_floor_area_m2": useful_floor_area_m2}
    internal_result = summarize_monthly_internal_heat_gains_6_6_7(internal_case)

    solar_raw = _copy_mapping(_as_mapping(data.get("monthly_solar_gains_raw", {}), "input_data.monthly_solar_gains_raw"))
    solar_case = {**solar_raw, "zone_id": zone_id}
    solar_result = summarize_monthly_solar_heat_gains_6_6_8(solar_case)

    heat_capacity_raw = _copy_mapping(_as_mapping(data.get("monthly_heat_capacity_raw"), "input_data.monthly_heat_capacity_raw"))
    if heat_capacity_raw.get("method") == "simple" and "useful_floor_area_m2" not in heat_capacity_raw:
        heat_capacity_raw["useful_floor_area_m2"] = useful_floor_area_m2
    heat_capacity_case = {**heat_capacity_raw, "zone_id": zone_id}
    heat_capacity_result = summarize_monthly_internal_effective_heat_capacity_6_6_9(heat_capacity_case)

    control = _copy_mapping(_as_mapping(data.get("control_parameters"), "input_data.control_parameters"))
    integrated_case = {
        "zone_id": zone_id,
        "month_index": month_index,
        "month_label": month_label,
        "control_parameters": control,
        "monthly_transmission_heat_transfer": transmission_result,
        "monthly_ventilation_heat_transfer": ventilation_result,
        "monthly_internal_heat_gains": internal_result,
        "monthly_solar_heat_gains": solar_result,
        "monthly_internal_effective_heat_capacity": heat_capacity_result,
    }
    integrated_result = run_monthly_integrated_precheck_6_6(integrated_case)
    if month_index is not None:
        integrated_result["month_index"] = month_index
    if month_label is not None:
        integrated_result["month_label"] = month_label

    return {
        "status": "monthly_raw_zone_input_builder_completed_no_full_standard_model",
        "audit_id": "ISO52016_PROC_66_MONTHLY_RAW_ZONE_INPUT_BUILDER",
        "zone_id": zone_id,
        "month_index": month_index,
        "month_label": month_label,
        "subresults": {
            "monthly_transmission_heat_transfer": transmission_result,
            "monthly_ventilation_heat_transfer": ventilation_result,
            "monthly_internal_heat_gains": internal_result,
            "monthly_solar_heat_gains": solar_result,
            "monthly_internal_effective_heat_capacity": heat_capacity_result,
        },
        "monthly_integrated_case": integrated_case,
        "monthly_integrated_precheck": integrated_result,
        "limitations": [
            "Raw data are only normalized into existing Clause 6.6 helper inputs; no external EPB module result is inferred.",
            "Weather, schedules, U-values, ground coefficients, solar irradiation, shading factors, and heat capacity classes remain explicit upstream inputs.",
        ],
    }


build_monthly_subresults_from_raw_zone_data.__doc__ = _doc(
    "Build one-month Clause 6.6 helper sub-results from explicit raw thermal-zone data and run the integrated monthly precheck.",
    "Normalize raw zone data into Clause 6.6.5/6.6.6/6.6.7/6.6.8/6.6.9 subresults, then evaluate the Clause 6.6 integrated monthly wrapper.",
    "One monthly raw-zone mapping with zone_id, duration_h, useful_floor_area_m2, climate, calculation temperatures, raw transmission, ventilation, internal-gain, solar-gain, heat-capacity, and control-parameter blocks.",
    "Structured subresults plus the one-month integrated monthly precheck result.",
    "Only the supported raw blocks are normalized; this function does not calculate climate, schedules, ground coefficients, U-values, Annex E glazing properties, Annex F shading factors, or national choices.",
    "build_monthly_subresults_from_raw_zone_data({'zone_id': 'ZT1', 'month_index': 1, 'useful_floor_area_m2': 10, 'duration_h': 744, 'climate': {'monthly_external_air_temperature_c': 5, 'annual_external_air_temperature_c': 10}, 'calculation_temperatures': {'heating_c': 20, 'cooling_c': 26}, 'monthly_transmission_raw': {'ground_heat_transfer_coefficient_w_k': 5, 'elements': [{'element_id': 'wall', 'connection_type': 'outdoor', 'u_value_w_m2k': 1, 'area_m2': 10}], 'thermal_bridges': []}, 'monthly_ventilation_raw': {'method': 'method_a', 'heating_airflow_elements': [{'air_volume_flow_rate_m3_s': 0.01, 'supply_temperature_c': 5, 'dynamics_correction_factor': 1}], 'cooling_airflow_elements': [{'air_volume_flow_rate_m3_s': 0.01, 'supply_temperature_c': 26, 'dynamics_correction_factor': 1}]}, 'monthly_internal_gains_raw': {'specific_gains_heating_kwh_m2': {'occupants': 1, 'appliances': 0, 'lighting': 0, 'hot_water': 0, 'hvac': 0, 'processes': 0}, 'specific_gains_cooling_kwh_m2': {'occupants': 1, 'appliances': 0, 'lighting': 0, 'hot_water': 0, 'hvac': 0, 'processes': 0}}, 'monthly_solar_gains_raw': {'window_elements': [], 'opaque_elements': []}, 'monthly_heat_capacity_raw': {'method': 'simple', 'construction_class': 'medium'}, 'control_parameters': {'a_h_0': 1, 'tau_h_0_h': 15, 'a_c_0': 1, 'tau_c_0_h': 15, 'heating_ground_heat_transfer_adjusted_w_k': 5, 'cooling_ground_heat_transfer_adjusted_w_k': 5}})['status']",
    "'monthly_raw_zone_input_builder_completed_no_full_standard_model'",
    "tests/test_monthly_input_builder.py::test_monthly_raw_zone_input_builder_creates_subresults_and_integrated_precheck",
)


def build_annual_monthly_subresults_from_raw_zone_data(input_data: Mapping[str, Any]) -> dict[str, Any]:
    data = _as_mapping(input_data, "input_data")
    months = _as_sequence_of_mappings(data.get("months"), "input_data.months")
    if len(months) != 12:
        raise ValueError("input_data.months must contain exactly 12 monthly raw-zone mappings")

    monthly_builder_results = [build_monthly_subresults_from_raw_zone_data(month) for month in months]
    annual_loop_input_cases = [result["monthly_integrated_case"] for result in monthly_builder_results]
    annual_loop_result = run_monthly_annual_loop_6_6(annual_loop_input_cases)
    zone_ids = {str(result["zone_id"]) for result in monthly_builder_results}
    if len(zone_ids) != 1:
        raise ValueError("All monthly raw-zone mappings must use the same zone_id")

    return {
        "status": "annual_monthly_raw_zone_input_builder_completed_no_full_standard_model",
        "audit_id": "ISO52016_PROC_66_ANNUAL_RAW_ZONE_INPUT_BUILDER",
        "zone_id": next(iter(zone_ids)),
        "months_checked": len(monthly_builder_results),
        "monthly_builder_results": monthly_builder_results,
        "monthly_annual_precheck": annual_loop_result,
        "limitations": [
            "The annual builder delegates each month to the v0.20 monthly raw-zone builder and then to the v0.19 annual monthly-loop precheck.",
            "No dynamic monthly carry-over, coupled-zone iteration, climate preprocessing, schedule generation, or national-choice application is performed.",
        ],
    }


build_annual_monthly_subresults_from_raw_zone_data.__doc__ = _doc(
    "Build twelve monthly Clause 6.6 helper input sets from explicit raw zone data and run the annual monthly-loop precheck.",
    "For each supplied month, call build_monthly_subresults_from_raw_zone_data; then aggregate the generated monthly integrated cases with the v0.19 annual loop.",
    "Mapping with months: a sequence of exactly twelve monthly raw-zone mappings accepted by build_monthly_subresults_from_raw_zone_data.",
    "Structured monthly builder results and the annual monthly-loop precheck result.",
    "The twelve months are independent raw prechecks; no schedule generation, climate preprocessing, national choices, or coupled-zone iteration is inferred.",
    "build_annual_monthly_subresults_from_raw_zone_data({'months': []})",
    "Traceback (most recent call last):",
    "tests/test_monthly_input_builder.py::test_annual_raw_zone_input_builder_runs_twelve_months",
)


def summarize_monthly_raw_zone_input_builder(data: Mapping[str, Any]) -> dict[str, Any]:
    return build_monthly_subresults_from_raw_zone_data(data)


summarize_monthly_raw_zone_input_builder.__doc__ = _doc(
    "Summarize a one-month raw-zone input-builder case for run_case.py and user-facing JSON inputs.",
    "Delegate the supplied mapping to build_monthly_subresults_from_raw_zone_data and return the structured result.",
    "One monthly raw-zone mapping accepted by build_monthly_subresults_from_raw_zone_data.",
    "Structured one-month raw-zone input-builder result.",
    "This is a runner wrapper only; it does not add new calculations beyond the monthly raw-zone builder.",
    "summarize_monthly_raw_zone_input_builder",
    "<function summarize_monthly_raw_zone_input_builder",
    "tests/test_monthly_input_builder.py::test_monthly_raw_zone_input_builder_creates_subresults_and_integrated_precheck",
)


def summarize_annual_raw_zone_input_builder(data: Mapping[str, Any]) -> dict[str, Any]:
    return build_annual_monthly_subresults_from_raw_zone_data(data)


summarize_annual_raw_zone_input_builder.__doc__ = _doc(
    "Summarize a twelve-month raw-zone input-builder case for run_case.py and user-facing JSON inputs.",
    "Delegate the supplied mapping to build_annual_monthly_subresults_from_raw_zone_data and return the structured result.",
    "Mapping with months: a sequence of twelve monthly raw-zone mappings accepted by build_monthly_subresults_from_raw_zone_data.",
    "Structured annual raw-zone input-builder result including the v0.19 annual monthly-loop precheck.",
    "This is a runner wrapper only; it does not add new calculations beyond the annual raw-zone builder.",
    "summarize_annual_raw_zone_input_builder",
    "<function summarize_annual_raw_zone_input_builder",
    "tests/test_monthly_input_builder.py::test_annual_raw_zone_input_builder_runs_twelve_months",
)
