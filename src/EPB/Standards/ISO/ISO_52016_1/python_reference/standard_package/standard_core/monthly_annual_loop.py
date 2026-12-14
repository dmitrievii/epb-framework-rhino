"""Annual monthly-loop precheck for ISO 52016-1 Clause 6.6.

This module turns the one-month Clause 6.6 integrated precheck wrapper into a
transparent twelve-month runner. It deliberately keeps weather, use conditions,
product data, national choices, and upstream EPB module outputs explicit in the
input case.
"""

from __future__ import annotations

from collections.abc import Mapping, Sequence
from typing import Any

from .monthly_energy import annual_cooling_need_kwh, annual_heating_need_kwh
from .monthly_wrapper import run_monthly_integrated_precheck_6_6


MONTH_LABELS = {
    1: "January",
    2: "February",
    3: "March",
    4: "April",
    5: "May",
    6: "June",
    7: "July",
    8: "August",
    9: "September",
    10: "October",
    11: "November",
    12: "December",
}


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be a mapping")
    return value


def _month_index(value: Any, name: str) -> int:
    if isinstance(value, bool) or not isinstance(value, int):
        raise ValueError(f"{name} must be an integer from 1 to 12")
    if not 1 <= value <= 12:
        raise ValueError(f"{name} must be between 1 and 12")
    return value


def run_monthly_annual_loop_6_6(monthly_cases: Sequence[Mapping[str, Any]]) -> dict[str, Any]:
    """
    Summary:
        Run twelve explicit monthly Clause 6.6 integrated prechecks and aggregate annual heating and cooling needs.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 annual aggregation using implemented monthly helper blocks
        Annex: None
        Equation/Table: Package runner around Equation (95), Equation (99), and implemented Clause 6.6 monthly helper equations
        Audit ID: ISO52016_PROC_66_MONTHLY_ANNUAL_LOOP_PRECHECK
        Normative status: implementation wrapper, not a standard equation

    Mathematical form:
        For each month m, run the Clause 6.6 integrated precheck; then Q_H_nd_an = sum(Q_H_nd_m) and Q_C_nd_an = sum(Q_C_nd_m).

    Parameters:
        monthly_cases:
            Type: collections.abc.Sequence[collections.abc.Mapping[str, Any]]
            Unit: mixed explicit units
            Meaning: Twelve monthly configurations accepted by run_monthly_integrated_precheck_6_6, each with month_index 1..12.
            Valid range: Exactly 12 mappings, unique month_index values 1 through 12, one consistent zone_id.
            Source: schemas/minimal_case.schema.json or caller-supplied audited monthly case

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit units
        Meaning: Annual precheck result with sorted monthly results and annual heating/cooling needs in kWh.

    Assumptions:
        - Each monthly case already contains explicit upstream sub-results for the same thermal zone.
        - Months are independent; no dynamic carry-over between months is introduced by this wrapper.
        - Long-unoccupied-period corrections, if required, were already reflected in the monthly case inputs.

    Sign convention:
        - Annual heating need is positive heat supplied to the zone.
        - Annual cooling need is positive heat extracted from the zone.

    Unit convention:
        - Monthly and annual heating/cooling needs are kWh.
        - Internal monthly precheck terms keep their existing W/K, J/K, h, and kWh conventions.

    Applicability:
        - Applies to transparent annual prechecking of a 12-month ISO 52016-1 Clause 6.6 monthly-helper chain.

    Limitations:
        - This is not a full ISO 52016-1 monthly calculation model or compliance calculation.
        - It does not infer weather, schedules, national choices, ground coefficients, solar preprocessing, or EPB module outputs.
        - It does not perform coupled-zone iteration or hourly Clause 6.5 validation-case reproduction.

    Raises:
        ValueError: If the monthly case list is incomplete, has duplicate months, references inconsistent zones, or contains invalid monthly configurations.

    Examples:
        >>> base = {'month_index': 1, 'zone_id': 'ZT1', 'control_parameters': {'a_h_0': 1, 'tau_h_0_h': 15, 'a_c_0': 1, 'tau_c_0_h': 15, 'heating_ground_heat_transfer_adjusted_w_k': 5, 'cooling_ground_heat_transfer_adjusted_w_k': 5}, 'monthly_transmission_heat_transfer': {'zone_id': 'ZT1', 'heating_transmission_heat_transfer_kwh': 10, 'cooling_transmission_heat_transfer_kwh': 8, 'heating_transmission_coefficient_excluding_ground_w_k': 2, 'cooling_transmission_coefficient_excluding_ground_w_k': 2}, 'monthly_ventilation_heat_transfer': {'zone_id': 'ZT1', 'heating_ventilation_heat_transfer_kwh': 5, 'cooling_ventilation_heat_transfer_kwh': 4, 'heating_ventilation_heat_transfer_coefficient_w_k': 1, 'cooling_ventilation_heat_transfer_coefficient_w_k': 1}, 'monthly_internal_heat_gains': {'zone_id': 'ZT1', 'overall_internal_heat_gains_heating_kwh': 3, 'overall_internal_heat_gains_cooling_kwh': 3}, 'monthly_solar_heat_gains': {'zone_id': 'ZT1', 'overall_solar_heat_gains_heating_kwh': 2, 'overall_solar_heat_gains_cooling_kwh': 2}, 'monthly_internal_effective_heat_capacity': {'zone_id': 'ZT1', 'internal_effective_heat_capacity_j_k': 1000000}}
        >>> cases = [dict(base, month_index=i) for i in range(1, 13)]
        >>> run_monthly_annual_loop_6_6(cases)['months_checked']
        12

    Tests:
        Unit tests:
            - tests/test_monthly_annual_loop.py::test_monthly_annual_loop_runs_twelve_months_and_aggregates
        Validation cases:
            - none_in_v0_19

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    cases = list(monthly_cases)
    if len(cases) != 12:
        raise ValueError("monthly_cases must contain exactly 12 monthly mappings")

    seen_months: set[int] = set()
    zone_id: str | None = None
    normalized: list[tuple[int, Mapping[str, Any]]] = []
    for i, raw_case in enumerate(cases):
        case = _as_mapping(raw_case, f"monthly_cases[{i}]")
        month_index = _month_index(case.get("month_index"), f"monthly_cases[{i}].month_index")
        if month_index in seen_months:
            raise ValueError(f"Duplicate month_index found: {month_index}")
        seen_months.add(month_index)
        current_zone_id = str(case.get("zone_id") or "")
        if not current_zone_id:
            raise ValueError(f"monthly_cases[{i}].zone_id must be a non-empty string")
        if zone_id is None:
            zone_id = current_zone_id
        elif current_zone_id != zone_id:
            raise ValueError("All monthly cases must use the same zone_id in v0.19 annual precheck")
        normalized.append((month_index, case))

    if seen_months != set(range(1, 13)):
        missing = sorted(set(range(1, 13)) - seen_months)
        raise ValueError(f"monthly_cases must provide month_index 1..12; missing {missing}")

    monthly_results: list[dict[str, Any]] = []
    for month_index, case in sorted(normalized, key=lambda item: item[0]):
        enriched_case = dict(case)
        enriched_case.setdefault("month_label", MONTH_LABELS[month_index])
        result = run_monthly_integrated_precheck_6_6(enriched_case)
        result["month_index"] = month_index
        result["month_label"] = enriched_case.get("month_label", MONTH_LABELS[month_index])
        monthly_results.append(result)

    monthly_heating_needs_kwh = [float(item["energy_needs"]["monthly_heating_need_kwh"]) for item in monthly_results]
    monthly_cooling_needs_kwh = [float(item["energy_needs"]["monthly_cooling_need_kwh"]) for item in monthly_results]

    return {
        "status": "clause_6_6_annual_monthly_loop_precheck_completed_no_full_standard_model",
        "audit_id": "ISO52016_PROC_66_MONTHLY_ANNUAL_LOOP_PRECHECK",
        "zone_id": zone_id,
        "months_checked": len(monthly_results),
        "monthly_heating_needs_kwh": monthly_heating_needs_kwh,
        "monthly_cooling_needs_kwh": monthly_cooling_needs_kwh,
        "annual_energy_needs": {
            "annual_heating_need_kwh": annual_heating_need_kwh(monthly_heating_needs_kwh),
            "annual_cooling_need_kwh": annual_cooling_need_kwh(monthly_cooling_needs_kwh),
        },
        "monthly_results": monthly_results,
        "limitations": [
            "Annual loop uses explicitly supplied monthly sub-results; no external EPB module input is inferred.",
            "No coupled-zone annual iteration is performed in v0.19.",
            "No Clause 7.2 verification case is reproduced in v0.19.",
        ],
    }


def summarize_monthly_annual_loop_6_6(data: Mapping[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Summarize a twelve-month Clause 6.6 annual precheck case from a user-facing mapping.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 annual aggregation using implemented monthly helper blocks
        Annex: None
        Equation/Table: Package runner around Equation (95), Equation (99), and implemented Clause 6.6 monthly helper equations
        Audit ID: ISO52016_PROC_66_MONTHLY_ANNUAL_LOOP_PRECHECK_SUMMARY
        Normative status: implementation wrapper, not a standard equation

    Mathematical form:
        Extract the months list and delegate to run_monthly_annual_loop_6_6.

    Parameters:
        data:
            Type: collections.abc.Mapping[str, Any]
            Unit: mixed explicit units
            Meaning: Mapping with optional zone_id and required months list containing twelve monthly integrated-precheck configurations.
            Valid range: data['months'] is exactly 12 valid month mappings.
            Source: run_case.py or caller-supplied audited input

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit units
        Meaning: Annual precheck summary with monthly and annual heating/cooling need terms.

    Assumptions:
        - The months list is prepared from explicit monthly input data.
        - Any zone_id at the wrapper level is intended to match each monthly case zone_id.

    Sign convention:
        - Positive heating need means heat supplied.
        - Positive cooling need means heat extracted.

    Unit convention:
        - Annual and monthly energy needs are kWh.
        - Underlying monthly helpers retain their documented unit conventions.

    Applicability:
        - Applies to schema-backed annual monthly precheck cases in this package.

    Limitations:
        - This function performs no standard calculation beyond calling audited monthly helper wrappers and annual summations.
        - It is not legal certification and not a full ISO 52016-1 implementation.

    Raises:
        ValueError: If the mapping is incomplete, contains an invalid months list, or has inconsistent zone identifiers.

    Examples:
        >>> isinstance(summarize_monthly_annual_loop_6_6({'months': []}), dict)
        Traceback (most recent call last):
        ...
        ValueError: monthly_cases must contain exactly 12 monthly mappings

    Tests:
        Unit tests:
            - tests/test_monthly_annual_loop.py::test_monthly_annual_loop_summary_rejects_zone_mismatch
        Validation cases:
            - none_in_v0_19

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    mapping = _as_mapping(data, "data")
    months = mapping.get("months", [])
    if not isinstance(months, Sequence) or isinstance(months, (str, bytes)):
        raise ValueError("data.months must be a sequence of monthly mappings")
    result = run_monthly_annual_loop_6_6(months)  # type: ignore[arg-type]
    expected_zone_id = mapping.get("zone_id")
    if expected_zone_id is not None and expected_zone_id != result["zone_id"]:
        raise ValueError("monthly_annual_precheck.zone_id does not match monthly case zone_id")
    return result
