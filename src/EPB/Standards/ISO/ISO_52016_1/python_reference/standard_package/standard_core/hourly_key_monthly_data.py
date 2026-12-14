"""Hourly-output aggregation helpers for ISO 52016-1 Clause 6.5.15."""

from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Any, Sequence

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause6515_hourly_key_monthly_data_from_hourly_output.json"


def _as_float(value: float, name: str) -> float:
    try:
        number = float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc
    if not math.isfinite(number):
        raise ValueError(f"{name} must be finite")
    return number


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


def _as_float_series(values: Sequence[float], name: str) -> list[float]:
    if isinstance(values, (str, bytes)) or not isinstance(values, Sequence):
        raise ValueError(f"{name} must be a sequence of numeric values")
    if len(values) == 0:
        raise ValueError(f"{name} must not be empty")
    return [_as_float(value, f"{name}[{index}]") for index, value in enumerate(values)]


def _matching_series(first: Sequence[float], second: Sequence[float], first_name: str, second_name: str) -> tuple[list[float], list[float]]:
    first_values = _as_float_series(first, first_name)
    second_values = _as_float_series(second, second_name)
    if len(first_values) != len(second_values):
        raise ValueError(f"{first_name} and {second_name} must have the same length")
    return first_values, second_values


def _doc(summary: str, equation: str, audit_id: str, math_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.15
        Annex: None
        Equation/Table: {equation}
        Audit ID: {audit_id}
        Normative status: normative

    Mathematical form:
        {math_form}

    Parameters:
        input_values:
            Type: float, sequence[float], or mapping depending on the function signature.
            Unit: Unit-explicit names are used: kWh, W, K, h, or dimensionless.
            Meaning: Audited Clause 6.5.15 quantities for one thermally conditioned zone and one month/year.
            Valid range: Denominators are non-zero or positive where required; thresholds are non-negative; time interval is positive.
            Source: Explicit user input or upstream hourly/monthly helper outputs.

    Returns:
        Type: float, bool, or dict[str, object]
        Unit: {returns}
        Meaning: Clause 6.5.15 key monthly/annual diagnostic value or threshold condition result.

    Assumptions:
        - Hourly series represent one thermal zone and use consistent ordering and time interval.
        - Heat/cooling load sign convention follows Clause 6.5.15: heating positive, cooling negative.
        - Monthly heat-transfer and heat-gain quantities used by Equations (85) and (86) are already obtained consistently upstream.

    Sign convention:
        - Heating load is positive and cooling load is negative.
        - Heating undersizing uses unlimited minus limited heating/cooling load.
        - Cooling undersizing uses limited minus unlimited heating/cooling load.
        - Underheating is set-point temperature minus operative temperature.
        - Overheating is operative temperature minus cooling set-point temperature.

    Unit convention:
        - Monthly heat quantities are kWh.
        - Hourly loads are W; annual accumulated undersizing is returned in kWh using explicit time_interval_h.
        - Temperature differences are K; accumulated under/overtemperature is returned in K·h.
        - No implicit conversion from Wh, MJ, or non-hourly data is performed.

    Applicability:
        - Applies to ISO 52016-1 Clause 6.5.15 key monthly data from hourly output.
        - Intended for diagnostic/reporting helpers, not for full hourly matrix solving.

    Limitations:
        - {limitations}
        - Does not calculate the underlying hourly loads, temperatures, heat transfer, or heat gains.
        - Does not implement Clause 7.2 verification cases.

    Raises:
        ValueError: If inputs are non-numeric, non-finite, length-inconsistent, or outside accepted denominator/threshold/time ranges.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - not_reproducible_from_standard_alone

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def load_hourly_key_monthly_data_metadata() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_hourly_key_monthly_data_metadata.__doc__ = _doc(
    "Load traceability metadata for Clause 6.5.15 hourly-output key monthly data helpers.",
    "Equations (85) to (94)",
    "ISO52016_CLAUSE_6515_METADATA",
    "Read-only metadata lookup; no load or temperature aggregation is performed.",
    "dimensionless metadata",
    "tests/test_hourly_key_monthly_data.py::test_metadata_loads",
    "Metadata are short traceability descriptions and do not reproduce copyrighted standard text.",
    "load_hourly_key_monthly_data_metadata()['clause']",
    "'6.5.15'",
)


def get_clause6515_output_data_tables() -> dict[str, Any]:
    return load_hourly_key_monthly_data_metadata()["output_tables"]


get_clause6515_output_data_tables.__doc__ = _doc(
    "Return normalized metadata for Table 8 and Table 9 output-data rows connected to Clause 6.5.15.",
    "Tables 8 and 9",
    "ISO52016_TBL_8 / ISO52016_TBL_9",
    "Data lookup only; no thermal equation is evaluated.",
    "dict with table metadata and output identifiers",
    "tests/test_hourly_key_monthly_data.py::test_output_table_metadata",
    "Only short table metadata and output identifiers are stored; full copyrighted table text is not reproduced.",
    "get_clause6515_output_data_tables()['ISO52016_TBL_9']['table_number']",
    "'9'",
)


def monthly_gain_utilization_factor_from_hourly_85(q_h_ht_kwh: float, q_h_nd_kwh: float, q_h_gn_kwh: float) -> float:
    q_h_ht = _as_float(q_h_ht_kwh, "q_h_ht_kwh")
    q_h_nd = _as_float(q_h_nd_kwh, "q_h_nd_kwh")
    q_h_gn = _as_float(q_h_gn_kwh, "q_h_gn_kwh")
    if q_h_gn == 0.0:
        raise ValueError("q_h_gn_kwh denominator must not be zero")
    return (q_h_ht - q_h_nd) / q_h_gn


monthly_gain_utilization_factor_from_hourly_85.__doc__ = _doc(
    "Calculate the monthly heating gain utilization factor from hourly-output monthly totals.",
    "Equation (85)",
    "ISO52016_EQ_85",
    "eta_H_gn = (Q_H_ht - Q_H_nd) / Q_H_gn.",
    "dimensionless",
    "tests/test_hourly_key_monthly_data.py::test_equation_85_monthly_gain_utilization_factor",
    "The function does not calculate Q_H_ht, Q_H_nd, or Q_H_gn; these must be supplied by upstream procedures.",
    "monthly_gain_utilization_factor_from_hourly_85(100.0, 40.0, 80.0)",
    "0.75",
)


def monthly_loss_utilization_factor_from_hourly_86(q_c_ht_kwh: float, q_c_nd_kwh: float) -> float:
    q_c_ht = _as_float(q_c_ht_kwh, "q_c_ht_kwh")
    q_c_nd = _as_float(q_c_nd_kwh, "q_c_nd_kwh")
    if q_c_ht == 0.0:
        raise ValueError("q_c_ht_kwh denominator must not be zero")
    return (q_c_ht - q_c_nd) / q_c_ht


monthly_loss_utilization_factor_from_hourly_86.__doc__ = _doc(
    "Calculate the monthly cooling heat-loss/heat-transfer utilization factor from hourly-output monthly totals.",
    "Equation (86)",
    "ISO52016_EQ_86",
    "eta_C_ls = (Q_C_ht - Q_C_nd) / Q_C_ht, with cooling need entered as a positive quantity for this diagnostic equation.",
    "dimensionless",
    "tests/test_hourly_key_monthly_data.py::test_equation_86_monthly_loss_utilization_factor",
    "The function does not calculate Q_C_ht or Q_C_nd; these must be supplied by upstream procedures.",
    "monthly_loss_utilization_factor_from_hourly_86(120.0, 30.0)",
    "0.75",
)


def heating_undersizing_condition_88(unlimited_load_w: float, limited_load_w: float, threshold_w: float) -> bool:
    difference_w = _as_float(unlimited_load_w, "unlimited_load_w") - _as_float(limited_load_w, "limited_load_w")
    threshold = _as_non_negative_float(threshold_w, "threshold_w")
    return difference_w > threshold


heating_undersizing_condition_88.__doc__ = _doc(
    "Evaluate the Clause 6.5.15 heating-undersizing threshold condition for one time interval.",
    "Equation (88)",
    "ISO52016_EQ_88",
    "(Phi_HC_ld_nlim - Phi_HC_ld_lim) > Phi_UH_ld_thres.",
    "bool",
    "tests/test_hourly_key_monthly_data.py::test_equation_88_heating_undersizing_condition",
    "This condition helper evaluates one interval only; annual accumulation is handled by Equation (87).",
    "heating_undersizing_condition_88(5000.0, 4500.0, 100.0)",
    "True",
)


def annual_heating_undersizing_87_kwh(unlimited_loads_w: Sequence[float], limited_loads_w: Sequence[float], threshold_w: float, time_interval_h: float = 1.0) -> float:
    unlimited, limited = _matching_series(unlimited_loads_w, limited_loads_w, "unlimited_loads_w", "limited_loads_w")
    threshold = _as_non_negative_float(threshold_w, "threshold_w")
    dt_h = _as_positive_float(time_interval_h, "time_interval_h")
    total_wh = 0.0
    for nlim_w, lim_w in zip(unlimited, limited, strict=True):
        difference_w = nlim_w - lim_w
        if difference_w > threshold:
            total_wh += difference_w * dt_h
    return 0.001 * total_wh


annual_heating_undersizing_87_kwh.__doc__ = _doc(
    "Calculate annual heating-system undersizing amount from limited and unlimited hourly loads.",
    "Equation (87)",
    "ISO52016_EQ_87",
    "Q_UH_thres = 0.001 * sum(Phi_HC_ld_nlim - Phi_HC_ld_lim) over intervals satisfying Equation (88).",
    "kWh",
    "tests/test_hourly_key_monthly_data.py::test_equation_87_annual_heating_undersizing",
    "The function assumes the caller supplies compatible limited and unlimited hourly load series.",
    "annual_heating_undersizing_87_kwh([5000.0, 4000.0], [4500.0, 3900.0], 100.0)",
    "0.5",
)


def cooling_undersizing_condition_90(unlimited_load_w: float, limited_load_w: float, threshold_w: float) -> bool:
    difference_w = _as_float(limited_load_w, "limited_load_w") - _as_float(unlimited_load_w, "unlimited_load_w")
    threshold = _as_non_negative_float(threshold_w, "threshold_w")
    return difference_w > threshold


cooling_undersizing_condition_90.__doc__ = _doc(
    "Evaluate the Clause 6.5.15 cooling-undersizing threshold condition for one time interval.",
    "Equation (90)",
    "ISO52016_EQ_90",
    "(Phi_HC_ld_lim - Phi_HC_ld_nlim) > Phi_UC_ld_thres.",
    "bool",
    "tests/test_hourly_key_monthly_data.py::test_equation_90_cooling_undersizing_condition",
    "This condition helper evaluates one interval only; annual accumulation is handled by Equation (89).",
    "cooling_undersizing_condition_90(-6000.0, -5200.0, 100.0)",
    "True",
)


def annual_cooling_undersizing_89_kwh(unlimited_loads_w: Sequence[float], limited_loads_w: Sequence[float], threshold_w: float, time_interval_h: float = 1.0) -> float:
    unlimited, limited = _matching_series(unlimited_loads_w, limited_loads_w, "unlimited_loads_w", "limited_loads_w")
    threshold = _as_non_negative_float(threshold_w, "threshold_w")
    dt_h = _as_positive_float(time_interval_h, "time_interval_h")
    total_wh = 0.0
    for nlim_w, lim_w in zip(unlimited, limited, strict=True):
        difference_w = lim_w - nlim_w
        if difference_w > threshold:
            total_wh += difference_w * dt_h
    return 0.001 * total_wh


annual_cooling_undersizing_89_kwh.__doc__ = _doc(
    "Calculate annual cooling-system undersizing amount from limited and unlimited hourly loads.",
    "Equation (89)",
    "ISO52016_EQ_89",
    "Q_UC_thres = 0.001 * sum(Phi_HC_ld_lim - Phi_HC_ld_nlim) over intervals satisfying Equation (90).",
    "kWh",
    "tests/test_hourly_key_monthly_data.py::test_equation_89_annual_cooling_undersizing",
    "The function assumes the caller supplies compatible limited and unlimited hourly load series with cooling loads usually negative.",
    "annual_cooling_undersizing_89_kwh([-6000.0, -3000.0], [-5200.0, -2950.0], 100.0)",
    "0.8",
)


def underheating_condition_92(heating_setpoint_c: float, operative_temperature_c: float, threshold_k: float) -> bool:
    difference_k = _as_float(heating_setpoint_c, "heating_setpoint_c") - _as_float(operative_temperature_c, "operative_temperature_c")
    threshold = _as_non_negative_float(threshold_k, "threshold_k")
    return difference_k > threshold


underheating_condition_92.__doc__ = _doc(
    "Evaluate the Clause 6.5.15 underheating threshold condition for one time interval.",
    "Equation (92)",
    "ISO52016_EQ_92",
    "(theta_int_set_H - theta_int_op) > Delta_theta_UH_thres.",
    "bool",
    "tests/test_hourly_key_monthly_data.py::test_equation_92_underheating_condition",
    "This condition helper evaluates one interval only; annual accumulation is handled by Equation (91).",
    "underheating_condition_92(20.0, 18.5, 1.0)",
    "True",
)


def annual_accumulated_underheating_91_kh(heating_setpoints_c: Sequence[float], operative_temperatures_c: Sequence[float], threshold_k: float, time_interval_h: float = 1.0) -> float:
    setpoints, operative = _matching_series(heating_setpoints_c, operative_temperatures_c, "heating_setpoints_c", "operative_temperatures_c")
    threshold = _as_non_negative_float(threshold_k, "threshold_k")
    dt_h = _as_positive_float(time_interval_h, "time_interval_h")
    total_kh = 0.0
    for setpoint_c, op_c in zip(setpoints, operative, strict=True):
        difference_k = setpoint_c - op_c
        if difference_k > threshold:
            total_kh += difference_k * dt_h
    return total_kh


annual_accumulated_underheating_91_kh.__doc__ = _doc(
    "Calculate annual accumulated undertemperature/underheating from hourly set-points and operative temperatures.",
    "Equation (91)",
    "ISO52016_EQ_91",
    "T_UH_thres = sum(theta_int_set_H - theta_int_op) over intervals satisfying Equation (92).",
    "K·h",
    "tests/test_hourly_key_monthly_data.py::test_equation_91_annual_accumulated_underheating",
    "The function does not insert the special -999 °C no-set-point placeholder; such policy must be explicit in the input series.",
    "annual_accumulated_underheating_91_kh([20.0, 20.0], [18.5, 19.5], 1.0)",
    "1.5",
)


def overheating_condition_94(operative_temperature_c: float, cooling_setpoint_c: float, threshold_k: float) -> bool:
    difference_k = _as_float(operative_temperature_c, "operative_temperature_c") - _as_float(cooling_setpoint_c, "cooling_setpoint_c")
    threshold = _as_non_negative_float(threshold_k, "threshold_k")
    return difference_k > threshold


overheating_condition_94.__doc__ = _doc(
    "Evaluate the Clause 6.5.15 overheating threshold condition for one time interval.",
    "Equation (94)",
    "ISO52016_EQ_94",
    "(theta_int_op - theta_int_set_C) > Delta_theta_OH_thres.",
    "bool",
    "tests/test_hourly_key_monthly_data.py::test_equation_94_overheating_condition",
    "This condition helper evaluates one interval only; annual accumulation is handled by Equation (93).",
    "overheating_condition_94(28.0, 26.0, 1.0)",
    "True",
)


def annual_accumulated_overheating_93_kh(operative_temperatures_c: Sequence[float], cooling_setpoints_c: Sequence[float], threshold_k: float, time_interval_h: float = 1.0) -> float:
    operative, setpoints = _matching_series(operative_temperatures_c, cooling_setpoints_c, "operative_temperatures_c", "cooling_setpoints_c")
    threshold = _as_non_negative_float(threshold_k, "threshold_k")
    dt_h = _as_positive_float(time_interval_h, "time_interval_h")
    total_kh = 0.0
    for op_c, setpoint_c in zip(operative, setpoints, strict=True):
        difference_k = op_c - setpoint_c
        if difference_k > threshold:
            total_kh += difference_k * dt_h
    return total_kh


annual_accumulated_overheating_93_kh.__doc__ = _doc(
    "Calculate annual accumulated overtemperature/overheating from hourly operative temperatures and cooling set-points.",
    "Equation (93)",
    "ISO52016_EQ_93",
    "T_OH_thres = sum(theta_int_op - theta_int_set_C) over intervals satisfying Equation (94).",
    "K·h",
    "tests/test_hourly_key_monthly_data.py::test_equation_93_annual_accumulated_overheating",
    "The function does not insert the special +999 °C no-set-point placeholder; such policy must be explicit in the input series.",
    "annual_accumulated_overheating_93_kh([28.0, 26.5], [26.0, 26.0], 1.0)",
    "2.0",
)


def summarize_hourly_key_monthly_data_from_hourly_output_6_5_15(input_data: dict[str, Any]) -> dict[str, Any]:
    if not isinstance(input_data, dict):
        raise ValueError("input_data must be an object")
    result: dict[str, Any] = {"clause": "6.5.15", "implemented_equations": ["85", "86", "87", "88", "89", "90", "91", "92", "93", "94"], "not_a_full_hourly_solver": True}
    if "monthly_utilization" in input_data:
        block = input_data["monthly_utilization"]
        if not isinstance(block, dict):
            raise ValueError("monthly_utilization must be an object")
        result["monthly_utilization"] = {
            "eta_h_gn": monthly_gain_utilization_factor_from_hourly_85(block["q_h_ht_kwh"], block["q_h_nd_kwh"], block["q_h_gn_kwh"]),
            "eta_c_ls": monthly_loss_utilization_factor_from_hourly_86(block["q_c_ht_kwh"], block["q_c_nd_kwh"]),
        }
    if "heating_undersizing" in input_data:
        block = input_data["heating_undersizing"]
        if not isinstance(block, dict):
            raise ValueError("heating_undersizing must be an object")
        result["heating_undersizing_kwh"] = annual_heating_undersizing_87_kwh(block["unlimited_loads_w"], block["limited_loads_w"], block.get("threshold_w", 0.0), block.get("time_interval_h", 1.0))
    if "cooling_undersizing" in input_data:
        block = input_data["cooling_undersizing"]
        if not isinstance(block, dict):
            raise ValueError("cooling_undersizing must be an object")
        result["cooling_undersizing_kwh"] = annual_cooling_undersizing_89_kwh(block["unlimited_loads_w"], block["limited_loads_w"], block.get("threshold_w", 0.0), block.get("time_interval_h", 1.0))
    if "underheating" in input_data:
        block = input_data["underheating"]
        if not isinstance(block, dict):
            raise ValueError("underheating must be an object")
        result["underheating_kh"] = annual_accumulated_underheating_91_kh(block["heating_setpoints_c"], block["operative_temperatures_c"], block.get("threshold_k", 0.0), block.get("time_interval_h", 1.0))
    if "overheating" in input_data:
        block = input_data["overheating"]
        if not isinstance(block, dict):
            raise ValueError("overheating must be an object")
        result["overheating_kh"] = annual_accumulated_overheating_93_kh(block["operative_temperatures_c"], block["cooling_setpoints_c"], block.get("threshold_k", 0.0), block.get("time_interval_h", 1.0))
    if len(result) == 3:
        raise ValueError("input_data must include at least one Clause 6.5.15 calculation block")
    return result


summarize_hourly_key_monthly_data_from_hourly_output_6_5_15.__doc__ = _doc(
    "Run selected Clause 6.5.15 key monthly/annual diagnostic helper calculations from explicit input blocks.",
    "Equations (85) to (94)",
    "ISO52016_CLAUSE_6515_SUMMARY",
    "Dispatch wrapper for monthly utilization, heating/cooling undersizing, underheating, and overheating helper equations.",
    "dict with dimensionless utilization factors, kWh undersizing values, and K·h temperature-exceedance values",
    "tests/test_hourly_key_monthly_data.py::test_summarize_hourly_key_monthly_data",
    "This wrapper does not assemble or run the full hourly thermal simulation that produces the hourly input series.",
    "summarize_hourly_key_monthly_data_from_hourly_output_6_5_15({'monthly_utilization': {'q_h_ht_kwh': 100, 'q_h_nd_kwh': 40, 'q_h_gn_kwh': 80, 'q_c_ht_kwh': 120, 'q_c_nd_kwh': 30}})['monthly_utilization']['eta_h_gn']",
    "0.75",
)
