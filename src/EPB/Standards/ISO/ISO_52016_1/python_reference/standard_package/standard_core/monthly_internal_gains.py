"""Monthly internal heat-gain helpers for ISO 52016-1 Clause 6.6.7.

The functions in this module calculate the monthly internal-gain terms needed
by the Clause 6.6.4 monthly energy-need block. They implement Equations
(117) to (119) and one explicit helper for the monthly input aggregation
procedure described in Clause 6.6.7.2.
"""

from __future__ import annotations

from collections.abc import Mapping, Sequence
from typing import Any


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


def _as_unit_interval_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if not 0.0 <= number <= 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def _doc(summary: str, clause: str, equation: str, audit_id: str, math_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str) -> str:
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
        Normative status: normative

    Mathematical form:
        {math_form}

    Parameters:
        input_values:
            Type: float, sequence, or mapping depending on the function signature.
            Unit: unit-explicit parameter names are used, e.g. kWh, kWh/m2, m2, dimensionless.
            Meaning: Audited inputs required by the referenced ISO 52016-1 internal-gain equation or procedure.
            Valid range: Useful floor area and durations are non-negative or positive where physically required; gain values are numeric and may be negative for cold sources; factors are dimensionless and constrained to 0..1 where applicable.
            Source: explicit user input, upstream EPB module values, or future schedule aggregation routines.

    Returns:
        Type: float or dict[str, object]
        Unit: {returns}
        Meaning: Calculated Clause 6.6.7 monthly internal-gain value or structured precheck result.

    Assumptions:
        - Inputs are already aggregated for the same zone, month, and heating or cooling mode.
        - Specific internal gains supplied to Equation (119) are cumulative monthly values per square metre, not W/m2 instantaneous powers.
        - Adjacent thermally unconditioned-zone factors are supplied by the Clause 6.4.5 and Annex E.3 routes where applicable.

    Sign convention:
        - Positive internal gains add heat to the zone.
        - Cold sources that remove heat from the zone are represented by negative gain values.

    Unit convention:
        - Direct and overall internal heat gains are kWh per month.
        - Specific monthly gains are kWh/m2 per month.
        - No implicit conversion from W, Wh, MJ, or seconds is performed.

    Applicability:
        - Applies to the ISO 52016-1 monthly calculation method for one thermal zone and one month.
        - Applies to heating or cooling mode depending on the supplied monthly gain inputs.

    Limitations:
        - {limitations}
        - Does not calculate occupant, appliance, lighting, hot-water, HVAC, process, or goods gains from external EPB standards.
        - Does not apply national or regional default values silently.

    Raises:
        ValueError: If numerical inputs are outside the accepted range or required mapping fields are missing.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - none_in_v0_11

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def overall_internal_heat_gains_without_unconditioned_zones_kwh(
    direct_internal_heat_gains_conditioned_zone_kwh: float,
) -> float:
    q_dir = _as_float(direct_internal_heat_gains_conditioned_zone_kwh, "direct_internal_heat_gains_conditioned_zone_kwh")
    return q_dir


overall_internal_heat_gains_without_unconditioned_zones_kwh.__doc__ = _doc(
    "Return the overall monthly internal heat gains when no adjacent thermally unconditioned zones are present.",
    "6.6.7.1",
    "Equation (117)",
    "ISO52016_EQ_117",
    "Q_int_ztc_m = Q_int_dir_ztc_m.",
    "kWh",
    "tests/test_monthly_internal_gains.py::test_overall_internal_gains_equation_117_allows_positive_zero_and_negative",
    "Only the direct internal gains in the thermally conditioned zone are included.",
    "overall_internal_heat_gains_without_unconditioned_zones_kwh(10.0)",
    "10.0",
)


def overall_internal_heat_gains_with_unconditioned_zones_kwh(
    direct_internal_heat_gains_conditioned_zone_kwh: float,
    adjacent_unconditioned_zone_gain_terms: Sequence[Mapping[str, Any]],
) -> float:
    q_total = _as_float(direct_internal_heat_gains_conditioned_zone_kwh, "direct_internal_heat_gains_conditioned_zone_kwh")
    for index, term in enumerate(adjacent_unconditioned_zone_gain_terms):
        if not isinstance(term, Mapping):
            raise ValueError(f"adjacent_unconditioned_zone_gain_terms[{index}] must be a mapping")
        required = [
            "adjustment_factor_unconditioned_zone",
            "distribution_factor",
            "max_gain_reduction_factor",
            "direct_internal_heat_gains_unconditioned_zone_kwh",
        ]
        for key in required:
            if key not in term:
                raise ValueError(f"adjacent_unconditioned_zone_gain_terms[{index}] missing {key}")
        b_ztu = _as_unit_interval_float(term["adjustment_factor_unconditioned_zone"], f"adjacent_unconditioned_zone_gain_terms[{index}].adjustment_factor_unconditioned_zone")
        distribution = _as_unit_interval_float(term["distribution_factor"], f"adjacent_unconditioned_zone_gain_terms[{index}].distribution_factor")
        f_gn_max = _as_unit_interval_float(term["max_gain_reduction_factor"], f"adjacent_unconditioned_zone_gain_terms[{index}].max_gain_reduction_factor")
        q_ztu = _as_float(term["direct_internal_heat_gains_unconditioned_zone_kwh"], f"adjacent_unconditioned_zone_gain_terms[{index}].direct_internal_heat_gains_unconditioned_zone_kwh")
        q_total += (1.0 - b_ztu) * distribution * f_gn_max * q_ztu
    return q_total


overall_internal_heat_gains_with_unconditioned_zones_kwh.__doc__ = _doc(
    "Calculate overall monthly internal heat gains including attributed gains from adjacent thermally unconditioned zones.",
    "6.6.7.1",
    "Equation (118)",
    "ISO52016_EQ_118",
    "Q_int_ztc_m = Q_int_dir_ztc_m + sum_k((1 - b_ztu_k_m) * F_ztc_ztu_k_m * f_gn_max_H_ztu_k_m * Q_int_dir_ztu_k_m).",
    "kWh",
    "tests/test_monthly_internal_gains.py::test_overall_internal_gains_equation_118_unconditioned_terms",
    "Requires upstream values for b_ztu, F_ztc_ztu, and f_gn_max_H; Annex E.3 itself is not implemented in this function.",
    "round(overall_internal_heat_gains_with_unconditioned_zones_kwh(100.0, [{'adjustment_factor_unconditioned_zone': 0.2, 'distribution_factor': 0.5, 'max_gain_reduction_factor': 0.8, 'direct_internal_heat_gains_unconditioned_zone_kwh': 50.0}]), 1)",
    "116.0",
)


def direct_internal_heat_gains_kwh(
    occupants_specific_gain_kwh_m2: float,
    appliances_specific_gain_kwh_m2: float,
    lighting_specific_gain_kwh_m2: float,
    hot_water_specific_gain_kwh_m2: float,
    hvac_specific_gain_kwh_m2: float,
    processes_specific_gain_kwh_m2: float,
    useful_floor_area_m2: float,
) -> float:
    components = [
        _as_float(occupants_specific_gain_kwh_m2, "occupants_specific_gain_kwh_m2"),
        _as_float(appliances_specific_gain_kwh_m2, "appliances_specific_gain_kwh_m2"),
        _as_float(lighting_specific_gain_kwh_m2, "lighting_specific_gain_kwh_m2"),
        _as_float(hot_water_specific_gain_kwh_m2, "hot_water_specific_gain_kwh_m2"),
        _as_float(hvac_specific_gain_kwh_m2, "hvac_specific_gain_kwh_m2"),
        _as_float(processes_specific_gain_kwh_m2, "processes_specific_gain_kwh_m2"),
    ]
    area = _as_non_negative_float(useful_floor_area_m2, "useful_floor_area_m2")
    return sum(components) * area


direct_internal_heat_gains_kwh.__doc__ = _doc(
    "Calculate monthly direct internal heat gains in a thermal zone from specific monthly gain components and useful floor area.",
    "6.6.7.2",
    "Equation (119)",
    "ISO52016_EQ_119",
    "Q_int_dir_zt_m = (Q_spec_oc + Q_spec_A + Q_spec_L + Q_spec_WA + Q_spec_HVAC + Q_spec_proc) * A_use_zt.",
    "kWh",
    "tests/test_monthly_internal_gains.py::test_direct_internal_heat_gains_equation_119_normal_zero_and_negative_source",
    "The function expects already aggregated monthly specific gains in kWh/m2; it does not derive them from schedules or external EPB modules.",
    "direct_internal_heat_gains_kwh(1, 2, 3, 4, 5, 6, 10)",
    "210.0",
)


def scale_repeating_subperiod_gain_kwh_m2(
    subperiod_cumulative_specific_gain_kwh_m2: float,
    subperiod_duration_days: float,
    month_duration_days: float,
) -> float:
    q_subperiod = _as_float(subperiod_cumulative_specific_gain_kwh_m2, "subperiod_cumulative_specific_gain_kwh_m2")
    subperiod_days = _as_positive_float(subperiod_duration_days, "subperiod_duration_days")
    month_days = _as_positive_float(month_duration_days, "month_duration_days")
    return q_subperiod / subperiod_days * month_days


scale_repeating_subperiod_gain_kwh_m2.__doc__ = _doc(
    "Scale a cumulative specific internal gain from a repeating subperiod to the full month.",
    "6.6.7.2",
    "Aggregated monthly input data procedure",
    "ISO52016_PROC_667_AGGREGATED_MONTHLY_INPUT_DATA",
    "Q_spec_month = Q_spec_subperiod / duration_subperiod_days * duration_month_days.",
    "kWh/m2",
    "tests/test_monthly_internal_gains.py::test_scale_repeating_subperiod_gain_procedure",
    "This helper only performs the scaling step; it does not construct hourly gain profiles or infer repeating patterns.",
    "scale_repeating_subperiod_gain_kwh_m2(7.0, 7.0, 31.0)",
    "31.0",
)


def _specific_gain_from_mapping(mapping: Mapping[str, Any], key: str) -> float:
    if key not in mapping:
        raise ValueError(f"specific gain mapping missing {key}")
    return _as_float(mapping[key], key)


def _direct_from_specific_mapping(specific_gains_kwh_m2: Mapping[str, Any], useful_floor_area_m2: float) -> float:
    required = ["occupants", "appliances", "lighting", "hot_water", "hvac", "processes"]
    if not isinstance(specific_gains_kwh_m2, Mapping):
        raise ValueError("specific_gains_kwh_m2 must be a mapping")
    for key in required:
        if key not in specific_gains_kwh_m2:
            raise ValueError(f"specific_gains_kwh_m2 missing {key}")
    return direct_internal_heat_gains_kwh(
        occupants_specific_gain_kwh_m2=_specific_gain_from_mapping(specific_gains_kwh_m2, "occupants"),
        appliances_specific_gain_kwh_m2=_specific_gain_from_mapping(specific_gains_kwh_m2, "appliances"),
        lighting_specific_gain_kwh_m2=_specific_gain_from_mapping(specific_gains_kwh_m2, "lighting"),
        hot_water_specific_gain_kwh_m2=_specific_gain_from_mapping(specific_gains_kwh_m2, "hot_water"),
        hvac_specific_gain_kwh_m2=_specific_gain_from_mapping(specific_gains_kwh_m2, "hvac"),
        processes_specific_gain_kwh_m2=_specific_gain_from_mapping(specific_gains_kwh_m2, "processes"),
        useful_floor_area_m2=useful_floor_area_m2,
    )


def summarize_monthly_internal_heat_gains_6_6_7(data: Mapping[str, Any]) -> dict[str, object]:
    if not isinstance(data, Mapping):
        raise ValueError("data must be a mapping")
    zone_id = str(data.get("zone_id", ""))
    if not zone_id:
        raise ValueError("zone_id must be provided")
    area = _as_non_negative_float(data.get("useful_floor_area_m2"), "useful_floor_area_m2")
    q_h_dir = _direct_from_specific_mapping(data.get("specific_gains_heating_kwh_m2", {}), area)
    q_c_dir = _direct_from_specific_mapping(data.get("specific_gains_cooling_kwh_m2", {}), area)
    adjacent_h = data.get("adjacent_unconditioned_zone_gain_terms_heating", []) or []
    adjacent_c = data.get("adjacent_unconditioned_zone_gain_terms_cooling", []) or []
    q_h = overall_internal_heat_gains_with_unconditioned_zones_kwh(q_h_dir, adjacent_h) if adjacent_h else overall_internal_heat_gains_without_unconditioned_zones_kwh(q_h_dir)
    q_c = overall_internal_heat_gains_with_unconditioned_zones_kwh(q_c_dir, adjacent_c) if adjacent_c else overall_internal_heat_gains_without_unconditioned_zones_kwh(q_c_dir)
    result: dict[str, object] = {
        "status": "clause_6_6_7_monthly_internal_heat_gains_precheck_completed",
        "zone_id": zone_id,
        "direct_internal_heat_gains_heating_kwh": q_h_dir,
        "direct_internal_heat_gains_cooling_kwh": q_c_dir,
        "overall_internal_heat_gains_heating_kwh": q_h,
        "overall_internal_heat_gains_cooling_kwh": q_c,
        "adjacent_unconditioned_terms_heating_count": len(adjacent_h),
        "adjacent_unconditioned_terms_cooling_count": len(adjacent_c),
    }
    scaling = data.get("subperiod_scaling_example")
    if isinstance(scaling, Mapping):
        result["scaled_specific_gain_kwh_m2"] = scale_repeating_subperiod_gain_kwh_m2(
            scaling["subperiod_cumulative_gain_kwh_m2"],
            scaling["subperiod_duration_days"],
            scaling["month_duration_days"],
        )
    return result


summarize_monthly_internal_heat_gains_6_6_7.__doc__ = _doc(
    "Run a structured precheck for Clause 6.6.7 monthly internal heat gains for heating and cooling mode.",
    "6.6.7",
    "Equations (117), (118), (119), and aggregated monthly input data procedure",
    "ISO52016_EQ_117 / ISO52016_EQ_118 / ISO52016_EQ_119 / ISO52016_PROC_667_AGGREGATED_MONTHLY_INPUT_DATA",
    "Calculate Q_int_dir for heating and cooling from Equation (119), then apply Equation (117) or (118) depending on adjacent unconditioned-zone gain terms.",
    "dict with kWh and kWh/m2 fields",
    "tests/test_monthly_internal_gains.py::test_summarize_monthly_internal_heat_gains_6_6_7",
    "This wrapper is a precheck, not a complete monthly-model orchestration; upstream external EPB module gain sources remain explicit inputs.",
    "summarize_monthly_internal_heat_gains_6_6_7({'zone_id': 'ZT1', 'useful_floor_area_m2': 10, 'specific_gains_heating_kwh_m2': {'occupants': 1, 'appliances': 0, 'lighting': 0, 'hot_water': 0, 'hvac': 0, 'processes': 0}, 'specific_gains_cooling_kwh_m2': {'occupants': 1, 'appliances': 0, 'lighting': 0, 'hot_water': 0, 'hvac': 0, 'processes': 0}})['overall_internal_heat_gains_heating_kwh']",
    "10.0",
)
