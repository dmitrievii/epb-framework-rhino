"""Monthly overheating-indicator helpers for ISO 52016-1 Clause 6.6.12.

This module implements the monthly-method overheating indicator equations from
ISO 52016-1 Clause 6.6.12. It does not calculate upstream monthly overheating
boundary-condition values; heat gains, heat transfer, and heat-transfer
coefficients for the overheating calculation must be supplied explicitly or by
future upstream modules.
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


def _as_positive_float(value: float, name: str) -> float:
    number = _as_float(value, name)
    if number <= 0.0:
        raise ValueError(f"{name} must be greater than zero")
    return number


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
            Type: float, str, mapping, sequence, or None depending on the function signature.
            Unit: unit-explicit parameter names are used, e.g. kWh, W/K, K·h, or degrees Celsius.
            Meaning: Audited inputs required by the referenced ISO 52016-1 overheating-indicator equation, table, or boundary-condition procedure.
            Valid range: Energy and heat-transfer coefficient magnitudes are non-negative unless stated otherwise; denominator coefficients must be positive; method selections are explicit strings.
            Source: explicit user input, upstream Clause 6.6 monthly-method functions, EPB module inputs, or explicit Annex A/B data-sheet value.

    Returns:
        Type: float or dict[str, object]
        Unit: {returns}
        Meaning: Calculated Clause 6.6.12 overheating indicator, monthly accumulated overtemperature, default set-point helper, boundary-condition helper, or table metadata.

    Assumptions:
        - Inputs refer to one thermally conditioned zone and one month unless the function explicitly aggregates 12 monthly values.
        - Upstream quantities with the OH subscript have already been calculated using the selected overheating boundary-condition option.
        - Annex B defaults are used only when the caller explicitly requests or passes them.

    Sign convention:
        - Heat gains and heat transfer are supplied as positive monthly magnitudes in kWh.
        - Positive accumulated overtemperature indicates excess gains over heat transfer for the overheating calculation.
        - Heat-transfer coefficients are positive magnitudes in W/K.

    Unit convention:
        - Monthly energy quantities are kWh.
        - Heat-transfer coefficients are W/K.
        - Accumulated overtemperature is K·h.
        - Temperatures are degrees Celsius.
        - Equation (158) explicitly converts kWh to Wh by the factor 1000.

    Applicability:
        - Applies to the ISO 52016-1 monthly overheating-indicator method for a thermally conditioned zone in absence of mechanical cooling, or for an explicit overheating-risk precheck.
        - Intended as a downstream helper after monthly cooling-method boundary-condition terms have been prepared for the overheating case.

    Limitations:
        - {limitations}
        - Does not implement EPB module M1-6 use-condition schedules, M1-13 climate preprocessing, or hourly load-frequency methods.
        - Does not apply national choices or Annex B defaults silently.

    Raises:
        ValueError: If numerical inputs are outside accepted ranges, denominators are zero/non-positive, or method choices are inconsistent.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - none_in_v0_16

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


_OVERHEATING_CHOICE_TABLES: dict[str, dict[str, object]] = {
    "ISO52016_TBL_A_38": {
        "audit_id": "ISO52016_TBL_A_38",
        "annex": "A",
        "table_number": "A.38",
        "title": "Choice between methods A and B for overheating indicator",
        "method_a": "yes_no_template",
        "method_b": "yes_no_template",
        "method_b_details_or_reference": "free_text_if_method_b_applies",
        "rule": "only_one_yes_per_application_column",
    },
    "ISO52016_TBL_B_38": {
        "audit_id": "ISO52016_TBL_B_38",
        "annex": "B",
        "table_number": "B.38",
        "title": "Informative default choice between methods A and B for overheating indicator",
        "method_a": "yes_no_template",
        "method_b": "yes_no_template",
        "method_b_details_or_reference": "free_text_if_method_b_applies",
        "rule": "only_one_yes_per_application_column",
        "note": "The informative default table is empty/template-like for this choice; no numeric default is invented by the package.",
    },
}


def get_overheating_indicator_choice_tables() -> dict[str, dict[str, object]]:
    return {key: dict(value) for key, value in _OVERHEATING_CHOICE_TABLES.items()}


get_overheating_indicator_choice_tables.__doc__ = _doc(
    "Return Annex A/B overheating-indicator method-choice metadata for Clause 6.6.12.",
    "6.6.12, Annex A, and Annex B",
    "Tables A.38 and B.38",
    "ISO52016_TBL_A_38 / ISO52016_TBL_B_38",
    "Data lookup only; no thermal equation is evaluated.",
    "dict with method-choice metadata",
    "tests/test_monthly_overheating_indicator.py::test_overheating_choice_tables_are_exposed",
    "The function exposes table metadata only. Table B.38 does not provide a numeric default to apply.",
    "get_overheating_indicator_choice_tables()['ISO52016_TBL_A_38']['rule']",
    "'only_one_yes_per_application_column'",
    "normative/informative table data",
)


def validate_overheating_boundary_condition_selection(method: str, method_b_details_or_reference: str | None = None) -> dict[str, object]:
    method_normalized = str(method).strip().lower().replace(" ", "_")
    if method_normalized not in {"method_a", "method_b"}:
        raise ValueError("method must be 'method_a' or 'method_b'")
    if method_normalized == "method_b" and not method_b_details_or_reference:
        raise ValueError("method_b requires explicit details or reference")
    return {
        "method": method_normalized,
        "method_a_selected": method_normalized == "method_a",
        "method_b_selected": method_normalized == "method_b",
        "method_b_details_or_reference": method_b_details_or_reference if method_normalized == "method_b" else None,
        "status": "valid_explicit_overheating_boundary_condition_selection",
    }


validate_overheating_boundary_condition_selection.__doc__ = _doc(
    "Validate explicit selection between overheating boundary-condition Method A and Method B.",
    "6.6.12 and Annex A/B",
    "Tables A.38 and B.38 procedure",
    "ISO52016_PROC_6612_BOUNDARY_CONDITION_SELECTION",
    "Only one of Method A or Method B is selected; Method B requires explicit details or reference.",
    "dict with validated method flags",
    "tests/test_monthly_overheating_indicator.py::test_validate_overheating_boundary_condition_selection",
    "This function does not calculate any OH-subscript boundary-condition values; it only prevents implicit/default method selection.",
    "validate_overheating_boundary_condition_selection('method_a')['method_a_selected']",
    "True",
)


def overheating_default_cooling_setpoint_c(cooling_setpoint_c: float | None = None) -> float:
    if cooling_setpoint_c is None:
        return 26.0
    return _as_float(cooling_setpoint_c, "cooling_setpoint_c")


overheating_default_cooling_setpoint_c.__doc__ = _doc(
    "Return the cooling set-point used for the overheating calculation when no cooling set-point is given.",
    "6.6.12",
    "Boundary-condition set-point rule",
    "ISO52016_PROC_6612_DEFAULT_COOLING_SETPOINT",
    "If no cooling set-point is given, use 26 °C; otherwise use the explicit cooling set-point.",
    "degrees Celsius",
    "tests/test_monthly_overheating_indicator.py::test_default_cooling_setpoint_rule",
    "The helper only represents the set-point fallback rule and does not decide whether overheating assessment is required.",
    "overheating_default_cooling_setpoint_c(None)",
    "26.0",
)


def overheating_transmission_coefficient_option_a_w_k(cooling_transmission_heat_transfer_coefficient_w_k: float) -> float:
    return _as_non_negative_float(cooling_transmission_heat_transfer_coefficient_w_k, "cooling_transmission_heat_transfer_coefficient_w_k")


overheating_transmission_coefficient_option_a_w_k.__doc__ = _doc(
    "Apply boundary-condition Option A for the overheating transmission heat-transfer coefficient.",
    "6.6.12",
    "Boundary conditions Option A",
    "ISO52016_PROC_6612_OPTION_A_TRANSMISSION_COEFFICIENT",
    "H_OH,tr is set equal to H_C,tr from the cooling calculation.",
    "W/K",
    "tests/test_monthly_overheating_indicator.py::test_option_a_transmission_coefficient_matches_cooling_value",
    "Ventilation coefficient and gains for the overheating calculation still need separate explicit OH/cooling-derived inputs.",
    "overheating_transmission_coefficient_option_a_w_k(120.0)",
    "120.0",
)


def monthly_accumulated_overtemperature_kh(
    total_heat_gains_overheating_kwh: float,
    total_heat_transfer_overheating_kwh: float,
    transmission_heat_transfer_coefficient_overheating_w_k: float,
    ventilation_heat_transfer_coefficient_overheating_w_k: float,
) -> float:
    gains_kwh = _as_non_negative_float(total_heat_gains_overheating_kwh, "total_heat_gains_overheating_kwh")
    transfer_kwh = _as_non_negative_float(total_heat_transfer_overheating_kwh, "total_heat_transfer_overheating_kwh")
    h_tr_w_k = _as_non_negative_float(transmission_heat_transfer_coefficient_overheating_w_k, "transmission_heat_transfer_coefficient_overheating_w_k")
    h_ve_w_k = _as_non_negative_float(ventilation_heat_transfer_coefficient_overheating_w_k, "ventilation_heat_transfer_coefficient_overheating_w_k")
    denominator_w_k = h_tr_w_k + h_ve_w_k
    if denominator_w_k <= 0.0:
        raise ValueError("sum of overheating transmission and ventilation heat-transfer coefficients must be greater than zero")
    return 1000.0 * (gains_kwh - transfer_kwh) / denominator_w_k


monthly_accumulated_overtemperature_kh.__doc__ = _doc(
    "Calculate the monthly accumulated overtemperature for the monthly overheating indicator.",
    "6.6.12",
    "Equation (158)",
    "ISO52016_EQ_158",
    "T_OH,m = 1000 * (Q_OH,gn,m - Q_OH,ht,m) / (H_OH,tr,m + H_OH,ve,m).",
    "K·h",
    "tests/test_monthly_overheating_indicator.py::test_monthly_accumulated_overtemperature_equation_158",
    "The function implements the equation exactly as a monthly helper; it does not clip negative overtemperature unless a caller explicitly chooses to post-process results.",
    "monthly_accumulated_overtemperature_kh(500.0, 300.0, 80.0, 20.0)",
    "2000.0",
)


def annual_overheating_indicator_kh(monthly_accumulated_overtemperatures_kh: Sequence[float]) -> float:
    values = list(monthly_accumulated_overtemperatures_kh)
    if len(values) != 12:
        raise ValueError("monthly_accumulated_overtemperatures_kh must contain exactly 12 monthly values")
    return sum(_as_float(value, f"monthly_accumulated_overtemperatures_kh[{index}]") for index, value in enumerate(values))


annual_overheating_indicator_kh.__doc__ = _doc(
    "Calculate the annual overheating indicator from 12 monthly accumulated overtemperature values.",
    "6.6.12",
    "Equation (157)",
    "ISO52016_EQ_157",
    "I_OH,an = sum from m=1 to 12 of T_OH,m.",
    "K·h",
    "tests/test_monthly_overheating_indicator.py::test_annual_overheating_indicator_equation_157",
    "The function requires exactly 12 monthly values and does not infer missing months or clip negative monthly terms.",
    "annual_overheating_indicator_kh([1.0] * 12)",
    "12.0",
)


def summarize_monthly_overheating_indicator_6_6_12(case: Mapping[str, Any]) -> dict[str, object]:
    method_data = validate_overheating_boundary_condition_selection(
        str(case.get("boundary_condition_method", "method_a")),
        case.get("method_b_details_or_reference"),
    )
    cooling_setpoint_c = overheating_default_cooling_setpoint_c(case.get("cooling_setpoint_c"))
    h_oh_tr_w_k = case.get("transmission_heat_transfer_coefficient_overheating_w_k")
    if h_oh_tr_w_k is None:
        h_oh_tr_w_k = overheating_transmission_coefficient_option_a_w_k(case.get("cooling_transmission_heat_transfer_coefficient_w_k"))
    h_oh_ve_w_k = _as_non_negative_float(case.get("ventilation_heat_transfer_coefficient_overheating_w_k"), "ventilation_heat_transfer_coefficient_overheating_w_k")
    t_oh_kh = monthly_accumulated_overtemperature_kh(
        case.get("total_heat_gains_overheating_kwh"),
        case.get("total_heat_transfer_overheating_kwh"),
        h_oh_tr_w_k,
        h_oh_ve_w_k,
    )
    monthly_values = case.get("monthly_accumulated_overtemperatures_kh")
    annual_ioh_kh = None
    if monthly_values is not None:
        annual_ioh_kh = annual_overheating_indicator_kh(monthly_values)
    return {
        "zone_id": case.get("zone_id"),
        "cooling_setpoint_for_overheating_c": cooling_setpoint_c,
        "boundary_condition_selection": method_data,
        "transmission_heat_transfer_coefficient_overheating_w_k": float(h_oh_tr_w_k),
        "ventilation_heat_transfer_coefficient_overheating_w_k": h_oh_ve_w_k,
        "monthly_accumulated_overtemperature_kh": t_oh_kh,
        "annual_overheating_indicator_kh": annual_ioh_kh,
        "status": "clause_6_6_12_monthly_overheating_indicator_calculated_from_explicit_overheating_boundary_terms_full_monthly_model_not_implemented",
    }


summarize_monthly_overheating_indicator_6_6_12.__doc__ = _doc(
    "Summarize a Clause 6.6.12 monthly overheating-indicator precheck from explicit upstream terms.",
    "6.6.12",
    "Equations (157) and (158), plus boundary-condition rules",
    "ISO52016_SUMMARY_6612_OVERHEATING_INDICATOR",
    "Validate explicit boundary-condition selection; apply optional 26 °C fallback; evaluate T_OH,m and optionally I_OH,an.",
    "dict with K·h, W/K, degrees Celsius, and metadata fields",
    "tests/test_monthly_overheating_indicator.py::test_summarize_monthly_overheating_indicator",
    "The function is a runner-level helper and not a complete monthly overheating model; upstream OH-subscript terms remain explicit inputs.",
    "summarize_monthly_overheating_indicator_6_6_12({'boundary_condition_method':'method_a','cooling_setpoint_c':None,'cooling_transmission_heat_transfer_coefficient_w_k':80,'ventilation_heat_transfer_coefficient_overheating_w_k':20,'total_heat_gains_overheating_kwh':500,'total_heat_transfer_overheating_kwh':300})['monthly_accumulated_overtemperature_kh']",
    "2000.0",
)
