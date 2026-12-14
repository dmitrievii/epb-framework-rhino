"""Monthly calculation temperature and intermittency helpers for ISO 52016-1 Clause 6.6.11.

This module implements selected monthly-method calculation-temperature,
heating/cooling intermittency, long unoccupied-period, and output-temperature
helper equations from Clause 6.6.11. It does not implement the complete monthly
thermal-balance solver; upstream heat-transfer, heat-gain, heat-capacity, and
utilization-factor terms must be supplied explicitly.
"""

from __future__ import annotations

import math
from collections.abc import Mapping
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


def _as_positive_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number <= 0.0:
        raise ValueError(f"{name} must be greater than zero")
    return number


def _as_fraction(value: float, name: str) -> float:
    number = _as_float(value, name)
    if not 0.0 <= number <= 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def _required(mapping: Mapping[str, Any], key: str) -> Any:
    if key not in mapping:
        raise ValueError(f"missing required field: {key}")
    return mapping[key]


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
            Type: float, bool, mapping, or sequence depending on the function signature.
            Unit: unit-explicit parameter names are used, e.g. degC, h, kWh, W/K, or dimensionless.
            Meaning: Audited inputs required by the referenced ISO 52016-1 calculation-temperature or intermittency equation, table, or procedure.
            Valid range: Time fractions and reduction factors are 0..1; durations and time constants are positive where required; heat-transfer coefficients are non-negative or positive where used as denominators.
            Source: explicit user input, upstream Clause 6.6 monthly-method functions, EPB module M1-6/M1-13 inputs, or explicit Annex A/B data-sheet value.

    Returns:
        Type: float or dict[str, object]
        Unit: {returns}
        Meaning: Calculated Clause 6.6.11 calculation temperature, intermittency factor, unoccupied-period interpolation, output temperature, or table metadata.

    Assumptions:
        - Inputs refer to one thermally conditioned zone and one month unless the function explicitly represents a weekly relative-time fraction.
        - Upstream heat gains, heat-transfer coefficients, time constants, and energy needs are already calculated consistently for the monthly method.
        - Annex B defaults are used only when the caller explicitly requests them.

    Sign convention:
        - Heat-transfer coefficients are positive magnitudes.
        - Energy needs for heating and cooling are non-negative magnitudes.
        - Heat gains may be positive or negative only where upstream clauses permit sinks/cold sources.

    Unit convention:
        - Temperatures are degrees Celsius and temperature differences are K.
        - Durations and time constants are hours.
        - Monthly energy quantities are kWh.
        - Heat-transfer coefficients are W/K where the function name states W/K.
        - No implicit conversion from MJ, Wh, W, or minutes is performed except the explicit W*h to kWh factor documented where used.

    Applicability:
        - Applies to the ISO 52016-1 monthly calculation method for calculation temperature and intermittency handling.
        - Intended as an upstream dependency of Clause 6.6.4 monthly heating/cooling energy-need equations.

    Limitations:
        - {limitations}
        - Does not implement EPB module M1-6 occupancy/use-condition schedules or M1-13 climate preprocessing.
        - Does not apply national choices or Annex B defaults silently.

    Raises:
        ValueError: If numerical inputs are outside accepted ranges, denominators are zero/non-positive, or required mapping fields are missing.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - none_in_v0_15

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


_INTERMITTENCY_CHOICE_TABLES: dict[str, dict[str, object]] = {
    "ISO52016_TBL_A_36": {
        "audit_id": "ISO52016_TBL_A_36",
        "annex": "A",
        "table_number": "A.36",
        "title": "Choice between methods A and B for heating intermittency",
        "only_method_a": "yes_no_template",
        "only_method_b": "yes_no_template",
        "both_methods_allowed": "yes_no_template",
        "rule": "only_one_yes_per_application_column",
    },
    "ISO52016_TBL_A_37": {
        "audit_id": "ISO52016_TBL_A_37",
        "annex": "A",
        "table_number": "A.37",
        "title": "Choice between methods A and B for cooling intermittency and Method A correlation factor",
        "only_method_a": "yes_no_template",
        "only_method_b": "yes_no_template",
        "both_methods_allowed": "yes_no_template",
        "b_c_red_wknd": "value_between_0_and_1_to_be_supplied",
        "rule": "only_one_yes_per_application_column",
    },
    "ISO52016_TBL_B_36": {
        "audit_id": "ISO52016_TBL_B_36",
        "annex": "B",
        "table_number": "B.36",
        "title": "Informative default choice between methods A and B for heating intermittency",
        "only_method_a": True,
        "only_method_b": False,
        "both_methods_allowed": False,
    },
    "ISO52016_TBL_B_37": {
        "audit_id": "ISO52016_TBL_B_37",
        "annex": "B",
        "table_number": "B.37",
        "title": "Informative default choice between methods A and B for cooling intermittency and Method A correlation factor",
        "only_method_a": True,
        "only_method_b": False,
        "both_methods_allowed": False,
        "b_c_red_wknd": 0.3,
    },
}


def get_intermittency_choice_tables() -> dict[str, dict[str, object]]:
    return {key: dict(value) for key, value in _INTERMITTENCY_CHOICE_TABLES.items()}


get_intermittency_choice_tables.__doc__ = _doc(
    "Return Annex A/B intermittency method-choice metadata for Clause 6.6.11.",
    "6.6.11.3, 6.6.11.4, Annex A, and Annex B",
    "Tables A.36, A.37, B.36, and B.37",
    "ISO52016_TBL_A_36 / ISO52016_TBL_A_37 / ISO52016_TBL_B_36 / ISO52016_TBL_B_37",
    "Data lookup only; no thermal equation is evaluated.",
    "dict with method-choice flags and the Table B.37 b_c_red_wknd value",
    "tests/test_monthly_intermittency.py::test_intermittency_choice_tables_are_exposed",
    "The function exposes table metadata and informative defaults but does not select or apply them to a case unless the caller explicitly uses them.",
    "get_intermittency_choice_tables()['ISO52016_TBL_B_37']['b_c_red_wknd']",
    "0.3",
    "normative/informative table data",
)


def get_table_b36_default_heating_intermittency_method_choice() -> dict[str, bool]:
    data = _INTERMITTENCY_CHOICE_TABLES["ISO52016_TBL_B_36"]
    return {
        "only_method_a": bool(data["only_method_a"]),
        "only_method_b": bool(data["only_method_b"]),
        "both_methods_allowed": bool(data["both_methods_allowed"]),
    }


get_table_b36_default_heating_intermittency_method_choice.__doc__ = _doc(
    "Return Table B.36 informative default method choice for heating intermittency.",
    "6.6.11.3 and Annex B",
    "Table B.36",
    "ISO52016_TBL_B_36",
    "Data lookup only; the informative default selects Method A only.",
    "dict with boolean method-choice flags",
    "tests/test_monthly_intermittency.py::test_table_b36_and_b37_defaults",
    "The returned values are informative defaults and are not applied silently by calculation functions.",
    "get_table_b36_default_heating_intermittency_method_choice()['only_method_a']",
    "True",
    "informative",
)


def get_table_b37_default_cooling_intermittency_parameters() -> dict[str, float | bool]:
    data = _INTERMITTENCY_CHOICE_TABLES["ISO52016_TBL_B_37"]
    return {
        "only_method_a": bool(data["only_method_a"]),
        "only_method_b": bool(data["only_method_b"]),
        "both_methods_allowed": bool(data["both_methods_allowed"]),
        "b_c_red_wknd": float(data["b_c_red_wknd"]),
    }


get_table_b37_default_cooling_intermittency_parameters.__doc__ = _doc(
    "Return Table B.37 informative default method choice and Method A correlation factor for cooling intermittency.",
    "6.6.11.4 and Annex B",
    "Table B.37",
    "ISO52016_TBL_B_37",
    "Data lookup only; the informative default selects Method A and b_C,red,wknd = 0.3.",
    "dict with boolean method-choice flags and dimensionless b_c_red_wknd",
    "tests/test_monthly_intermittency.py::test_table_b36_and_b37_defaults",
    "The returned values are informative defaults and are not applied silently by calculation functions.",
    "get_table_b37_default_cooling_intermittency_parameters()['b_c_red_wknd']",
    "0.3",
    "informative",
)


def constant_heating_calculation_temperature_c(heating_setpoint_c: float) -> float:
    return _as_float(heating_setpoint_c, "heating_setpoint_c")


constant_heating_calculation_temperature_c.__doc__ = _doc(
    "Return the monthly heating calculation temperature for uninterrupted constant heating set-point operation.",
    "6.6.11.2",
    "Clause procedure, no numbered equation",
    "ISO52016_PROC_66112_HEATING_CONSTANT_SETPOINT",
    "theta_int_calc_H = theta_int_set_H.",
    "degC",
    "tests/test_monthly_intermittency.py::test_constant_setpoint_calculation_temperatures",
    "Only covers the constant set-point case; intermittent heating is handled by Equation (140).",
    "constant_heating_calculation_temperature_c(20.0)",
    "20.0",
)


def constant_cooling_calculation_temperature_c(cooling_setpoint_c: float) -> float:
    return _as_float(cooling_setpoint_c, "cooling_setpoint_c")


constant_cooling_calculation_temperature_c.__doc__ = _doc(
    "Return the monthly cooling calculation temperature for uninterrupted constant cooling set-point operation.",
    "6.6.11.2",
    "Clause procedure, no numbered equation",
    "ISO52016_PROC_66112_COOLING_CONSTANT_SETPOINT",
    "theta_int_calc_C = theta_int_set_C and a_C_red = 1 for uninterrupted constant set-point cooling.",
    "degC",
    "tests/test_monthly_intermittency.py::test_constant_setpoint_calculation_temperatures",
    "Only covers the constant set-point case; intermittent cooling reductions are handled by Equations (151)-(152).",
    "constant_cooling_calculation_temperature_c(26.0)",
    "26.0",
)


def intermittent_heating_calculation_temperature_c(a_h_red: float, heating_setpoint_c: float, external_air_temperature_c: float) -> float:
    a_red = _as_fraction(a_h_red, "a_h_red")
    theta_set = _as_float(heating_setpoint_c, "heating_setpoint_c")
    theta_e = _as_float(external_air_temperature_c, "external_air_temperature_c")
    return a_red * (theta_set - theta_e) + theta_e


intermittent_heating_calculation_temperature_c.__doc__ = _doc(
    "Calculate monthly heating calculation temperature for intermittent heating.",
    "6.6.11.3",
    "Equation (140)",
    "ISO52016_EQ_140",
    "theta_int_calc_H = a_H_red * (theta_int_set_H - theta_e_a_m) + theta_e_a_m.",
    "degC",
    "tests/test_monthly_intermittency.py::test_equation_140_intermittent_heating_calculation_temperature",
    "Requires a_H_red from the Method A or explicit Method B route; it does not derive use schedules itself.",
    "intermittent_heating_calculation_temperature_c(0.8, 20.0, 5.0)",
    "17.0",
)


def combined_heating_reduction_factor(a_h_red_day: float, a_h_red_night: float, a_h_red_weekend: float) -> float:
    day = _as_fraction(a_h_red_day, "a_h_red_day")
    night = _as_fraction(a_h_red_night, "a_h_red_night")
    weekend = _as_fraction(a_h_red_weekend, "a_h_red_weekend")
    return 1.0 - (1.0 - day) * (1.0 - night) * (1.0 - weekend)


combined_heating_reduction_factor.__doc__ = _doc(
    "Combine day, night, and weekend heating reduction factors for Method A.",
    "6.6.11.3",
    "Equation (141)",
    "ISO52016_EQ_141",
    "a_H_red = 1 - (1 - a_day)*(1 - a_night)*(1 - a_wknd).",
    "dimensionless",
    "tests/test_monthly_intermittency.py::test_equations_141_to_143_heating_reduction_factors",
    "The three component factors must already be determined for applicable intermittency periods.",
    "round(combined_heating_reduction_factor(0.9, 0.8, 1.0), 3)",
    "1.0",
)


def heating_reduction_factor_for_period(relative_time_reduced: float, average_relative_temperature_difference: float) -> float:
    f_red = _as_fraction(relative_time_reduced, "relative_time_reduced")
    dtheta_mn = _as_fraction(average_relative_temperature_difference, "average_relative_temperature_difference")
    return 1.0 - f_red + f_red * dtheta_mn


heating_reduction_factor_for_period.__doc__ = _doc(
    "Calculate the Method A heating reduction factor for one reduced set-point period.",
    "6.6.11.3",
    "Equation (142)",
    "ISO52016_EQ_142",
    "a_H_red_y = 1 - f_H_red_y + f_H_red_y * dtheta_H_red_mn_y.",
    "dimensionless",
    "tests/test_monthly_intermittency.py::test_equations_141_to_143_heating_reduction_factors",
    "Only represents one of day, night, or weekend periods; use Equation (141) to combine multiple periods.",
    "heating_reduction_factor_for_period(0.25, 0.6)",
    "0.9",
)


def relative_time_with_reduced_heating(duration_reduced_h: float, repetitions_per_week: float) -> float:
    duration = _as_non_negative_float(duration_reduced_h, "duration_reduced_h")
    repetitions = _as_non_negative_float(repetitions_per_week, "repetitions_per_week")
    fraction = duration * repetitions / (24.0 * 7.0)
    if fraction > 1.0:
        raise ValueError("relative time with reduced heating must not exceed 1")
    return fraction


relative_time_with_reduced_heating.__doc__ = _doc(
    "Calculate the relative weekly time fraction with reduced heating set-point for one period type.",
    "6.6.11.3",
    "Equation (143)",
    "ISO52016_EQ_143",
    "f_H_red_y = Delta_t_H_red_y * n_rep_H_red_y / (24*7).",
    "dimensionless",
    "tests/test_monthly_intermittency.py::test_equations_141_to_143_heating_reduction_factors",
    "The function does not decide whether day, night, or weekend periods apply; it only evaluates the supplied period data.",
    "relative_time_with_reduced_heating(8.0, 7.0)",
    "0.3333333333333333",
)


def relative_setpoint_reduction_heating(normal_heating_setpoint_c: float, reduced_heating_setpoint_c: float, external_air_temperature_c: float) -> float:
    normal = _as_float(normal_heating_setpoint_c, "normal_heating_setpoint_c")
    reduced = _as_float(reduced_heating_setpoint_c, "reduced_heating_setpoint_c")
    external = _as_float(external_air_temperature_c, "external_air_temperature_c")
    if normal - external <= 0.0:
        return 1.0
    if reduced - external <= 0.0:
        return 0.0
    if reduced > normal:
        raise ValueError("reduced_heating_setpoint_c must not exceed normal_heating_setpoint_c")
    return (reduced - external) / (normal - external)


relative_setpoint_reduction_heating.__doc__ = _doc(
    "Calculate relative reduction in heating set-point temperature difference for one intermittency period.",
    "6.6.11.3",
    "Equation (144) with specified branch rules",
    "ISO52016_EQ_144",
    "dtheta_set_H_low_y = (theta_int_set_H_low_y - theta_e_a_m) / (theta_int_set_H - theta_e_a_m), with branch values 1 or 0 where specified.",
    "dimensionless",
    "tests/test_monthly_intermittency.py::test_equation_144_relative_setpoint_reduction_branches",
    "Requires explicit reduced set-point input from M1-6 or user data; switch-off cases are handled by the later reach-fraction function.",
    "relative_setpoint_reduction_heating(20.0, 16.0, 4.0)",
    "0.75",
)


def free_float_relative_temperature_reduction(q_h_gn_kwh: float, h_h_tr_w_k: float, h_h_ve_w_k: float, normal_heating_setpoint_c: float, external_air_temperature_c: float, duration_h: float) -> float:
    theta_set = _as_float(normal_heating_setpoint_c, "normal_heating_setpoint_c")
    theta_e = _as_float(external_air_temperature_c, "external_air_temperature_c")
    if theta_set - theta_e <= 0.0:
        return 1.0
    q_gn = _as_float(q_h_gn_kwh, "q_h_gn_kwh")
    h_tr = _as_non_negative_float(h_h_tr_w_k, "h_h_tr_w_k")
    h_ve = _as_non_negative_float(h_h_ve_w_k, "h_h_ve_w_k")
    duration = _as_positive_float(duration_h, "duration_h")
    denominator_kwh = (h_tr + h_ve) * (theta_set - theta_e) * duration * 0.001
    if denominator_kwh <= 0.0:
        raise ValueError("combined heat-transfer denominator must be positive")
    return min(1.0, max(0.0, q_gn / denominator_kwh))


free_float_relative_temperature_reduction.__doc__ = _doc(
    "Calculate the relative free-floating temperature-difference reduction for zero-heating conditions.",
    "6.6.11.3",
    "Equations (145)-(146)",
    "ISO52016_EQ_145 / ISO52016_EQ_146",
    "If theta_set_H - theta_e <= 0, dtheta_float = 1; otherwise dtheta_float = Q_H_gn / ((H_H_tr + H_H_ve)*(theta_set_H - theta_e)*Delta_t_m), clamped to 0..1 with explicit W*h-to-kWh conversion.",
    "dimensionless",
    "tests/test_monthly_intermittency.py::test_equations_145_and_146_free_float_relative_reduction",
    "The implementation uses an explicit 0.001 W*h-to-kWh conversion to keep the stated kWh and W/K units consistent.",
    "free_float_relative_temperature_reduction(90.0, 100.0, 50.0, 20.0, 5.0, 744.0)",
    "0.053763440860215055",
)


def time_until_reduced_setpoint_reached_h(dtheta_set_low: float, dtheta_float: float, tau_h: float) -> float:
    dset = _as_fraction(dtheta_set_low, "dtheta_set_low")
    dfloat = _as_fraction(dtheta_float, "dtheta_float")
    tau = _as_positive_float(tau_h, "tau_h")
    if dset - dfloat <= 0.0:
        return math.inf
    if dfloat >= 1.0:
        return 0.0
    ratio = (dset - dfloat) / (1.0 - dfloat)
    if not 0.0 < ratio <= 1.0:
        raise ValueError("Equation (148) logarithm argument must be in (0, 1]")
    return -tau * math.log(ratio)


time_until_reduced_setpoint_reached_h.__doc__ = _doc(
    "Calculate the time until the reduced heating set-point is reached.",
    "6.6.11.3",
    "Equation (148)",
    "ISO52016_EQ_148",
    "Delta_t_H_red_low = -tau_H * ln((dtheta_set_H_low - dtheta_float)/(1 - dtheta_float)).",
    "h",
    "tests/test_monthly_intermittency.py::test_equations_147_and_148_reach_fraction",
    "Returns infinity for the branch where the reduced set-point is not reached because dtheta_set_low <= dtheta_float; switch-off branch handling is performed by the reach-fraction wrapper.",
    "round(time_until_reduced_setpoint_reached_h(0.6, 0.2, 10.0), 3)",
    "6.931",
)


def relative_length_until_reduced_setpoint_reached(delta_t_reduced_low_h: float, duration_reduced_h: float) -> float:
    duration = _as_positive_float(duration_reduced_h, "duration_reduced_h")
    delta = _as_non_negative_float(delta_t_reduced_low_h, "delta_t_reduced_low_h")
    return delta / duration


relative_length_until_reduced_setpoint_reached.__doc__ = _doc(
    "Calculate the relative length of the period until the reduced heating set-point is reached.",
    "6.6.11.3",
    "Equation (147)",
    "ISO52016_EQ_147",
    "f_H_red_low = Delta_t_H_red_low / Delta_t_H_red.",
    "dimensionless",
    "tests/test_monthly_intermittency.py::test_equations_147_and_148_reach_fraction",
    "Branch rules for switch-off and cases where the set-point cannot be reached must be handled by the caller or the summary wrapper.",
    "relative_length_until_reduced_setpoint_reached(4.0, 8.0)",
    "0.5",
)


def average_relative_heating_reduction_if_setpoint_not_reached(dtheta_float: float, duration_reduced_h: float, tau_h: float) -> float:
    dfloat = _as_fraction(dtheta_float, "dtheta_float")
    duration = _as_positive_float(duration_reduced_h, "duration_reduced_h")
    tau = _as_positive_float(tau_h, "tau_h")
    ratio = duration / tau
    return dfloat + ((1.0 - dfloat) / ratio) * (1.0 - math.exp(-ratio))


average_relative_heating_reduction_if_setpoint_not_reached.__doc__ = _doc(
    "Calculate average relative temperature-difference reduction when the reduced set-point is not reached within the reduction period.",
    "6.6.11.3",
    "Equation (149)",
    "ISO52016_EQ_149",
    "dtheta_H_red_mn = dtheta_float + ((1 - dtheta_float)/(Delta_t_H_red/tau_H))*(1 - exp(-(Delta_t_H_red/tau_H))).",
    "dimensionless",
    "tests/test_monthly_intermittency.py::test_equations_149_and_150_average_relative_reduction",
    "Use only for the branch f_H_red_low >= 1; the function does not test this condition itself.",
    "round(average_relative_heating_reduction_if_setpoint_not_reached(0.2, 5.0, 10.0), 6)",
    "0.829551",
)


def average_relative_heating_reduction_if_setpoint_reached(dtheta_set_low: float, dtheta_float: float, f_h_red_low: float, duration_reduced_h: float, tau_h: float) -> float:
    dset = _as_fraction(dtheta_set_low, "dtheta_set_low")
    dfloat = _as_fraction(dtheta_float, "dtheta_float")
    f_low = _as_fraction(f_h_red_low, "f_h_red_low")
    duration = _as_positive_float(duration_reduced_h, "duration_reduced_h")
    tau = _as_positive_float(tau_h, "tau_h")
    ratio = duration / tau
    return ((1.0 - dset) / ratio) + f_low * dfloat + (1.0 - f_low) * dset


average_relative_heating_reduction_if_setpoint_reached.__doc__ = _doc(
    "Calculate average relative temperature-difference reduction when the reduced set-point is reached within the reduction period.",
    "6.6.11.3",
    "Equation (150)",
    "ISO52016_EQ_150",
    "dtheta_H_red_mn = (1 - dtheta_set_H_low)/(Delta_t_H_red/tau_H) + f_H_red_low*dtheta_float + (1 - f_H_red_low)*dtheta_set_H_low.",
    "dimensionless",
    "tests/test_monthly_intermittency.py::test_equations_149_and_150_average_relative_reduction",
    "Use only for the branch f_H_red_low < 1; the function does not test this condition itself.",
    "round(average_relative_heating_reduction_if_setpoint_reached(0.6, 0.2, 0.5, 8.0, 10.0), 6)",
    "0.9",
)


def relative_time_with_intermittent_cooling_weekend(duration_weekend_reduction_h: float, repetitions_per_week: float) -> float:
    duration = _as_non_negative_float(duration_weekend_reduction_h, "duration_weekend_reduction_h")
    repetitions = _as_non_negative_float(repetitions_per_week, "repetitions_per_week")
    fraction = duration * repetitions / (24.0 * 7.0)
    if fraction > 1.0:
        raise ValueError("relative time with intermittent cooling must not exceed 1")
    return fraction


relative_time_with_intermittent_cooling_weekend.__doc__ = _doc(
    "Calculate the relative weekly time fraction with weekend cooling reduction or switch-off.",
    "6.6.11.4",
    "Equation (152)",
    "ISO52016_EQ_152",
    "f_C_red_wknd = Delta_t_C_red_wknd * n_rep_C_red_wknd / (24*7).",
    "dimensionless",
    "tests/test_monthly_intermittency.py::test_equations_151_and_152_cooling_reduction_factor",
    "Only Method A weekend reduction/switch-off is implemented; other cooling intermittency routes are external or empty defaults.",
    "relative_time_with_intermittent_cooling_weekend(48.0, 1.0)",
    "0.2857142857142857",
)


def intermittent_cooling_reduction_factor(f_c_red_wknd: float, b_c_red_wknd: float, weekend_reduction_or_switch_off_entire_weekend: bool = True) -> float:
    if not weekend_reduction_or_switch_off_entire_weekend:
        return 1.0
    f = _as_fraction(f_c_red_wknd, "f_c_red_wknd")
    b = _as_fraction(b_c_red_wknd, "b_c_red_wknd")
    return (1.0 - f) + b * f


intermittent_cooling_reduction_factor.__doc__ = _doc(
    "Calculate Method A intermittent cooling reduction factor for weekend reduction or switch-off.",
    "6.6.11.4",
    "Equation (151)",
    "ISO52016_EQ_151",
    "a_C_red = (1 - f_C_red_wknd) + b_C_red_wknd*f_C_red_wknd; if the full-weekend condition is not fulfilled, a_C_red = 1.",
    "dimensionless",
    "tests/test_monthly_intermittency.py::test_equations_151_and_152_cooling_reduction_factor",
    "Only the Method A weekend criterion is implemented; Method B is represented as metadata/external project data.",
    "round(intermittent_cooling_reduction_factor(48/168, 0.3), 6)",
    "0.8",
)


def heating_need_with_unoccupied_period_kwh(q_h_nd_occupied_kwh: float, q_h_nd_unoccupied_kwh: float, fraction_unoccupied: float) -> float:
    q_occ = _as_non_negative_float(q_h_nd_occupied_kwh, "q_h_nd_occupied_kwh")
    q_nocc = _as_non_negative_float(q_h_nd_unoccupied_kwh, "q_h_nd_unoccupied_kwh")
    f = _as_fraction(fraction_unoccupied, "fraction_unoccupied")
    return (1.0 - f) * q_occ + f * q_nocc


heating_need_with_unoccupied_period_kwh.__doc__ = _doc(
    "Interpolate monthly heating need between occupied and unoccupied-period calculations.",
    "6.6.11.5",
    "Equation (153)",
    "ISO52016_EQ_153",
    "Q_H_nd = (1 - f_H_nocc)*Q_H_nd_occ + f_H_nocc*Q_H_nd_nocc.",
    "kWh",
    "tests/test_monthly_intermittency.py::test_equations_153_and_154_unoccupied_period_interpolation",
    "Requires separate occupied and unoccupied monthly energy-need calculations from Clause 6.6.4; it does not calculate those needs internally.",
    "heating_need_with_unoccupied_period_kwh(100.0, 20.0, 0.25)",
    "80.0",
)


def cooling_need_with_unoccupied_period_kwh(q_c_nd_occupied_kwh: float, q_c_nd_unoccupied_kwh: float, fraction_unoccupied: float) -> float:
    q_occ = _as_non_negative_float(q_c_nd_occupied_kwh, "q_c_nd_occupied_kwh")
    q_nocc = _as_non_negative_float(q_c_nd_unoccupied_kwh, "q_c_nd_unoccupied_kwh")
    f = _as_fraction(fraction_unoccupied, "fraction_unoccupied")
    return (1.0 - f) * q_occ + f * q_nocc


cooling_need_with_unoccupied_period_kwh.__doc__ = _doc(
    "Interpolate monthly cooling need between occupied and unoccupied-period calculations.",
    "6.6.11.5",
    "Equation (154)",
    "ISO52016_EQ_154",
    "Q_C_nd = (1 - f_C_nocc)*Q_C_nd_occ + f_C_nocc*Q_C_nd_nocc.",
    "kWh",
    "tests/test_monthly_intermittency.py::test_equations_153_and_154_unoccupied_period_interpolation",
    "Requires separate occupied and unoccupied monthly energy-need calculations from Clause 6.6.4; it does not calculate those needs internally.",
    "cooling_need_with_unoccupied_period_kwh(50.0, 10.0, 0.25)",
    "40.0",
)


def cooling_heat_transfer_coefficient_from_monthly_heat_transfer_w_k(q_c_ht_kwh: float, cooling_calculation_temperature_c: float, external_air_temperature_c: float, duration_h: float) -> float:
    q_ht = _as_non_negative_float(q_c_ht_kwh, "q_c_ht_kwh")
    theta_calc = _as_float(cooling_calculation_temperature_c, "cooling_calculation_temperature_c")
    theta_e = _as_float(external_air_temperature_c, "external_air_temperature_c")
    duration = _as_positive_float(duration_h, "duration_h")
    delta = theta_calc - theta_e
    if delta <= 0.0:
        raise ValueError("cooling calculation temperature must exceed external air temperature for this coefficient calculation")
    return q_ht / (delta * duration * 0.001)


cooling_heat_transfer_coefficient_from_monthly_heat_transfer_w_k.__doc__ = _doc(
    "Calculate an auxiliary cooling heat-transfer coefficient from monthly cooling heat transfer and temperature difference.",
    "6.6.11.6",
    "Equation (156), unit-consistent W/K form",
    "ISO52016_EQ_156",
    "H_C_ht = Q_C_ht / ((theta_int_calc_C - theta_e_a_m)*Delta_t_m*0.001).",
    "W/K",
    "tests/test_monthly_intermittency.py::test_equations_155_and_156_cooling_output_temperature",
    "The printed equation is used with an explicit 0.001 W*h-to-kWh conversion and duration to keep the stated kWh and W/K units consistent for software use.",
    "cooling_heat_transfer_coefficient_from_monthly_heat_transfer_w_k(93.0, 26.0, 5.0, 744.0)",
    "5.9523809523809526",
)


def monthly_mean_cooling_oper_temperature_c(external_air_temperature_c: float, q_c_nd_kwh: float, q_c_gn_kwh: float, h_c_ht_w_k: float, duration_h: float) -> float:
    theta_e = _as_float(external_air_temperature_c, "external_air_temperature_c")
    q_nd = _as_non_negative_float(q_c_nd_kwh, "q_c_nd_kwh")
    q_gn = _as_float(q_c_gn_kwh, "q_c_gn_kwh")
    h_ht = _as_positive_float(h_c_ht_w_k, "h_c_ht_w_k")
    duration = _as_positive_float(duration_h, "duration_h")
    return theta_e + (q_nd + q_gn) / (h_ht * 0.001 * duration)


monthly_mean_cooling_oper_temperature_c.__doc__ = _doc(
    "Calculate monthly mean internal operative temperature for cooling mode as an output variable.",
    "6.6.11.6",
    "Equation (155)",
    "ISO52016_EQ_155",
    "theta_int_op_C = theta_e_a_m + (Q_C_nd + Q_C_gn)/(H_C_ht*0.001*Delta_t_m).",
    "degC",
    "tests/test_monthly_intermittency.py::test_equations_155_and_156_cooling_output_temperature",
    "Requires an auxiliary H_C_ht value and does not replace the full monthly cooling balance.",
    "monthly_mean_cooling_oper_temperature_c(5.0, 30.0, 50.0, 10.0, 800.0)",
    "15.0",
)


def weighted_mean_temperature_for_heating_and_cooling_c(heating_temperature_c: float, heating_need_kwh: float, cooling_temperature_c: float, cooling_need_kwh: float) -> float:
    theta_h = _as_float(heating_temperature_c, "heating_temperature_c")
    theta_c = _as_float(cooling_temperature_c, "cooling_temperature_c")
    q_h = _as_non_negative_float(heating_need_kwh, "heating_need_kwh")
    q_c = _as_non_negative_float(cooling_need_kwh, "cooling_need_kwh")
    if q_h + q_c <= 0.0:
        raise ValueError("at least one of heating_need_kwh or cooling_need_kwh must be positive")
    return (theta_h * q_h + theta_c * q_c) / (q_h + q_c)


weighted_mean_temperature_for_heating_and_cooling_c.__doc__ = _doc(
    "Calculate a monthly need-weighted temperature where downstream standards cannot distinguish heating and cooling mode.",
    "6.6.11.6",
    "Clause procedure, no numbered equation",
    "ISO52016_PROC_66116_WEIGHTED_TEMPERATURE",
    "theta_weighted = (theta_H*Q_H_nd + theta_C*Q_C_nd)/(Q_H_nd + Q_C_nd).",
    "degC",
    "tests/test_monthly_intermittency.py::test_weighted_mean_temperature_for_downstream_use",
    "Implements the textual instruction after Equation (156); not used when downstream standards can distinguish heating and cooling mode.",
    "weighted_mean_temperature_for_heating_and_cooling_c(20.0, 100.0, 26.0, 50.0)",
    "22.0",
)


def summarize_monthly_calculation_temperature_and_intermittency_6_6_11(config: Mapping[str, Any]) -> dict[str, object]:
    if not isinstance(config, Mapping):
        raise ValueError("config must be a mapping")
    zone_id = str(_required(config, "zone_id"))
    theta_h_set = _as_float(_required(config, "normal_heating_setpoint_c"), "normal_heating_setpoint_c")
    theta_c_set = _as_float(_required(config, "cooling_setpoint_c"), "cooling_setpoint_c")
    theta_e = _as_float(_required(config, "external_air_temperature_c"), "external_air_temperature_c")
    duration = _as_positive_float(_required(config, "duration_h"), "duration_h")

    q_h_gn = _as_float(_required(config, "q_h_gn_kwh"), "q_h_gn_kwh")
    h_h_tr = _as_non_negative_float(_required(config, "h_h_tr_w_k"), "h_h_tr_w_k")
    h_h_ve = _as_non_negative_float(_required(config, "h_h_ve_w_k"), "h_h_ve_w_k")
    tau_h = _as_positive_float(_required(config, "tau_h_h"), "tau_h_h")

    dtheta_float = free_float_relative_temperature_reduction(q_h_gn, h_h_tr, h_h_ve, theta_h_set, theta_e, duration)
    period_inputs = config.get("heating_reduction_periods", []) or []
    if not isinstance(period_inputs, list):
        raise ValueError("heating_reduction_periods must be a list when provided")
    period_results: dict[str, dict[str, float | bool]] = {}
    component_factors = {"day": 1.0, "night": 1.0, "weekend": 1.0}
    for item in period_inputs:
        if not isinstance(item, Mapping):
            raise ValueError("each heating_reduction_periods item must be a mapping")
        period = str(_required(item, "period"))
        if period not in {"day", "night", "weekend"}:
            raise ValueError("heating reduction period must be day, night, or weekend")
        duration_red = _as_positive_float(_required(item, "duration_reduced_h"), f"{period}.duration_reduced_h")
        repetitions = _as_non_negative_float(_required(item, "repetitions_per_week"), f"{period}.repetitions_per_week")
        reduced_setpoint = _as_float(_required(item, "reduced_heating_setpoint_c"), f"{period}.reduced_heating_setpoint_c")
        switched_off = bool(item.get("heating_switched_off", False))
        f_red = relative_time_with_reduced_heating(duration_red, repetitions)
        dtheta_set = relative_setpoint_reduction_heating(theta_h_set, reduced_setpoint, theta_e)
        if switched_off or (dtheta_set - dtheta_float) <= 0.0:
            f_low = 1.0
            delta_t_low_h = math.inf
        elif dtheta_float >= 1.0:
            f_low = 0.0
            delta_t_low_h = 0.0
        else:
            delta_t_low_h = time_until_reduced_setpoint_reached_h(dtheta_set, dtheta_float, tau_h)
            f_low = relative_length_until_reduced_setpoint_reached(delta_t_low_h, duration_red)
        if f_low >= 1.0:
            dtheta_mn = average_relative_heating_reduction_if_setpoint_not_reached(dtheta_float, duration_red, tau_h)
        else:
            dtheta_mn = average_relative_heating_reduction_if_setpoint_reached(dtheta_set, dtheta_float, f_low, duration_red, tau_h)
        dtheta_mn = min(1.0, max(0.0, dtheta_mn))
        a_period = heating_reduction_factor_for_period(f_red, dtheta_mn)
        component_factors[period] = a_period
        period_results[period] = {
            "relative_time_reduced": f_red,
            "relative_setpoint_reduction": dtheta_set,
            "relative_time_until_reduced_setpoint_reached": f_low,
            "average_relative_temperature_difference": dtheta_mn,
            "reduction_factor": a_period,
            "heating_switched_off": switched_off,
        }
    a_h_red = combined_heating_reduction_factor(component_factors["day"], component_factors["night"], component_factors["weekend"])
    theta_h_calc = intermittent_heating_calculation_temperature_c(a_h_red, theta_h_set, theta_e)

    if config.get("use_table_b37_default", False):
        b_c_red = float(get_table_b37_default_cooling_intermittency_parameters()["b_c_red_wknd"])
        cooling_source = "table_b37_informative_default_explicitly_selected"
    else:
        b_c_red = _as_fraction(config.get("b_c_red_wknd", 1.0), "b_c_red_wknd")
        cooling_source = "explicit_input_or_no_reduction"
    cooling_duration = _as_non_negative_float(config.get("cooling_weekend_reduction_duration_h", 0.0), "cooling_weekend_reduction_duration_h")
    cooling_reps = _as_non_negative_float(config.get("cooling_weekend_repetitions_per_week", 0.0), "cooling_weekend_repetitions_per_week")
    f_c_wknd = relative_time_with_intermittent_cooling_weekend(cooling_duration, cooling_reps)
    cooling_full_weekend = bool(config.get("cooling_weekend_reduction_or_switch_off_entire_weekend", cooling_duration >= 48.0 and cooling_reps >= 1.0))
    a_c_red = intermittent_cooling_reduction_factor(f_c_wknd, b_c_red, cooling_full_weekend)
    theta_c_calc = constant_cooling_calculation_temperature_c(theta_c_set)

    result: dict[str, object] = {
        "zone_id": zone_id,
        "heating_method_choice_source": "table_b36_method_a_default_available_no_silent_application",
        "cooling_parameter_source": cooling_source,
        "dtheta_float_ztc_m": dtheta_float,
        "heating_reduction_periods": period_results,
        "a_h_red_ztc_m": a_h_red,
        "theta_int_calc_h_ztc_m_c": theta_h_calc,
        "theta_int_op_h_ztc_m_c": theta_h_calc,
        "f_c_red_wknd_ztc": f_c_wknd,
        "b_c_red_wknd": b_c_red,
        "a_c_red_ztc_m": a_c_red,
        "theta_int_calc_c_ztc_m_c": theta_c_calc,
        "status": "clause_6_6_11_helper_calculated_from_explicit_upstream_terms_full_monthly_model_not_implemented",
    }

    if all(key in config for key in ["q_h_nd_occupied_kwh", "q_h_nd_unoccupied_kwh", "fraction_heating_unoccupied"]):
        result["q_h_nd_with_unoccupied_period_kwh"] = heating_need_with_unoccupied_period_kwh(
            config["q_h_nd_occupied_kwh"], config["q_h_nd_unoccupied_kwh"], config["fraction_heating_unoccupied"]
        )
    if all(key in config for key in ["q_c_nd_occupied_kwh", "q_c_nd_unoccupied_kwh", "fraction_cooling_unoccupied"]):
        result["q_c_nd_with_unoccupied_period_kwh"] = cooling_need_with_unoccupied_period_kwh(
            config["q_c_nd_occupied_kwh"], config["q_c_nd_unoccupied_kwh"], config["fraction_cooling_unoccupied"]
        )
    if all(key in config for key in ["q_c_nd_kwh", "q_c_gn_kwh", "q_c_ht_kwh"]):
        h_c_ht = cooling_heat_transfer_coefficient_from_monthly_heat_transfer_w_k(
            config["q_c_ht_kwh"], theta_c_calc, theta_e, duration
        )
        theta_c_op = monthly_mean_cooling_oper_temperature_c(
            theta_e, config["q_c_nd_kwh"], config["q_c_gn_kwh"], h_c_ht, duration
        )
        result["h_c_ht_ztc_m_w_k"] = h_c_ht
        result["theta_int_op_c_ztc_m_c"] = theta_c_op
    return result


summarize_monthly_calculation_temperature_and_intermittency_6_6_11.__doc__ = _doc(
    "Run a structured Clause 6.6.11 monthly calculation-temperature and intermittency precheck from explicit upstream inputs.",
    "6.6.11.1 to 6.6.11.6",
    "Equations (140)-(156) and related clause procedures",
    "ISO52016_CLAUSE_6611_SUMMARY",
    "Combines heating Method A helper equations, cooling Method A weekend reduction, optional unoccupied-period interpolation, and optional cooling output-temperature calculation.",
    "dict with degC, kWh, W/K, h, and dimensionless fields",
    "tests/test_monthly_intermittency.py::test_summarize_monthly_calculation_temperature_and_intermittency",
    "This summary is not a complete monthly solver and requires explicit upstream quantities from Clauses 6.6.4 through 6.6.10.",
    "summarize_monthly_calculation_temperature_and_intermittency_6_6_11({'zone_id':'ZT1','normal_heating_setpoint_c':20,'cooling_setpoint_c':26,'external_air_temperature_c':5,'duration_h':744,'q_h_gn_kwh':90,'h_h_tr_w_k':100,'h_h_ve_w_k':50,'tau_h_h':20})['zone_id']",
    "'ZT1'",
)
