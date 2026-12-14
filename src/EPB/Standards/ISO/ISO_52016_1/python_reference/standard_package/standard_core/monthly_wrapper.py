"""Integrated monthly precheck wrapper for ISO 52016-1 Clause 6.6.

The wrapper combines already implemented helper functions from Clauses 6.6.4 to
6.6.14 for one explicit monthly precheck case. It is intentionally not a full
national or legal ISO 52016-1 monthly calculation route, because external EPB
module inputs and national choices remain explicit caller responsibilities.
"""

from __future__ import annotations

from collections.abc import Mapping
from typing import Any

from .monthly_energy import (
    monthly_cooling_need_no_long_unoccupied_period_kwh,
    monthly_heating_need_no_long_unoccupied_period_kwh,
    total_heat_gains_cooling_kwh,
    total_heat_gains_heating_kwh,
    total_heat_transfer_cooling_kwh,
    total_heat_transfer_heating_kwh,
)
from .monthly_utilization_factors import (
    cooling_heat_balance_ratio,
    cooling_utilization_numerical_parameter,
    gain_utilization_factor_heating,
    heat_transfer_utilization_factor_cooling,
    heating_heat_balance_ratio,
    heating_utilization_numerical_parameter,
    zone_time_constant_cooling_h,
    zone_time_constant_heating_h,
)


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be a mapping")
    return value


def _as_float(value: Any, name: str) -> float:
    try:
        return float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} must be numeric") from exc


def _as_non_negative_float(value: Any, name: str) -> float:
    number = _as_float(value, name)
    if number < 0.0:
        raise ValueError(f"{name} must be greater than or equal to zero")
    return number


def _as_unit_interval_float(value: Any, name: str) -> float:
    number = _as_float(value, name)
    if not 0.0 <= number <= 1.0:
        raise ValueError(f"{name} must be between 0 and 1")
    return number


def _required_number(mapping: Mapping[str, Any], key: str, source: str, *, non_negative: bool = True) -> float:
    if key not in mapping:
        raise ValueError(f"{source} missing {key}")
    if non_negative:
        return _as_non_negative_float(mapping[key], f"{source}.{key}")
    return _as_float(mapping[key], f"{source}.{key}")


def run_monthly_integrated_precheck_6_6(config: Mapping[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Run an integrated one-month precheck by chaining implemented ISO 52016-1 Clause 6.6 monthly helpers.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4 to 6.6.14 integration wrapper
        Annex: None
        Equation/Table: Package wrapper around implemented equations (95) to (161), selected subset used by supplied inputs
        Audit ID: ISO52016_PROC_66_MONTHLY_INTEGRATED_PRECHECK
        Normative status: implementation wrapper, not a standard equation

    Mathematical form:
        The wrapper computes Q_H/C,tr, Q_H/C,ve, Q_H/C,ht, Q_H/C,gn, tau_H/C, gamma_H/C, eta_H/C and then Q_H/C,nd for one month.

    Parameters:
        config:
            Type: collections.abc.Mapping[str, Any]
            Unit: mixed explicit units
            Meaning: Mapping containing precomputed Clause 6.6.5, 6.6.6, 6.6.7, 6.6.8 and 6.6.9 result dictionaries plus explicit utilization reference parameters.
            Valid range: Required sub-mappings are monthly_transmission_heat_transfer, monthly_ventilation_heat_transfer, monthly_internal_heat_gains, monthly_solar_heat_gains, monthly_internal_effective_heat_capacity, and control_parameters.
            Source: run_case.py or caller-supplied audited input

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit units
        Meaning: Integrated precheck result with monthly heat-transfer, gain, time-constant, utilization-factor, and heating/cooling-need terms.

    Assumptions:
        - All sub-results refer to the same thermal zone and same month.
        - The month has no long unoccupied period; long-unoccupied interpolation is deliberately outside this wrapper.
        - External EPB module results, product values, weather data, schedules, and national choices are supplied explicitly upstream.

    Sign convention:
        - Heating need is positive heat supplied to the zone.
        - Cooling need is positive heat extracted from the zone.
        - Transmission, ventilation, internal-gain, and solar-gain terms are consumed as non-negative monthly quantities.

    Unit convention:
        - Monthly heat quantities are kWh.
        - Heat-transfer coefficients are W/K.
        - Internal effective heat capacity is J/K.
        - Time constants are h.

    Applicability:
        - Applies only as a transparent integration precheck for already implemented monthly helper functions from Clauses 6.6.4 to 6.6.14.

    Limitations:
        - This is not a full ISO 52016-1 monthly model or compliance calculation.
        - It does not resolve EPB M1-6, M1-13, M2-5, M5-5, M7-1, Annex E, Annex F, or national choices.
        - It does not perform full-year iteration, coupled-zone solving, or long-unoccupied-period recalculation.

    Raises:
        ValueError: If required sub-results are missing, inconsistent, or contain invalid numeric values.

    Examples:
        >>> cfg = {'zone_id': 'ZT1', 'control_parameters': {'a_h_0': 1, 'tau_h_0_h': 15, 'a_c_0': 1, 'tau_c_0_h': 15, 'heating_ground_heat_transfer_adjusted_w_k': 5, 'cooling_ground_heat_transfer_adjusted_w_k': 5, 'intermittent_cooling_reduction_factor': 1}, 'monthly_transmission_heat_transfer': {'zone_id': 'ZT1', 'heating_transmission_heat_transfer_kwh': 10, 'cooling_transmission_heat_transfer_kwh': 8, 'heating_transmission_coefficient_excluding_ground_w_k': 2, 'cooling_transmission_coefficient_excluding_ground_w_k': 2}, 'monthly_ventilation_heat_transfer': {'zone_id': 'ZT1', 'heating_ventilation_heat_transfer_kwh': 5, 'cooling_ventilation_heat_transfer_kwh': 4, 'heating_ventilation_heat_transfer_coefficient_w_k': 1, 'cooling_ventilation_heat_transfer_coefficient_w_k': 1}, 'monthly_internal_heat_gains': {'zone_id': 'ZT1', 'overall_internal_heat_gains_heating_kwh': 3, 'overall_internal_heat_gains_cooling_kwh': 3}, 'monthly_solar_heat_gains': {'zone_id': 'ZT1', 'overall_solar_heat_gains_heating_kwh': 2, 'overall_solar_heat_gains_cooling_kwh': 2}, 'monthly_internal_effective_heat_capacity': {'zone_id': 'ZT1', 'internal_effective_heat_capacity_j_k': 1000000}}
        >>> run_monthly_integrated_precheck_6_6(cfg)['zone_id']
        'ZT1'

    Tests:
        Unit tests:
            - tests/test_monthly_wrapper.py::test_monthly_integrated_precheck_chains_clause_6_6_helpers
        Validation cases:
            - none_in_v0_18

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    data = _as_mapping(config, "config")
    zone_id = str(data.get("zone_id") or "")
    if not zone_id:
        raise ValueError("config.zone_id must be a non-empty string")

    transmission = _as_mapping(data.get("monthly_transmission_heat_transfer"), "monthly_transmission_heat_transfer")
    ventilation = _as_mapping(data.get("monthly_ventilation_heat_transfer"), "monthly_ventilation_heat_transfer")
    internal = _as_mapping(data.get("monthly_internal_heat_gains"), "monthly_internal_heat_gains")
    solar = _as_mapping(data.get("monthly_solar_heat_gains"), "monthly_solar_heat_gains")
    heat_capacity = _as_mapping(data.get("monthly_internal_effective_heat_capacity"), "monthly_internal_effective_heat_capacity")
    control = _as_mapping(data.get("control_parameters"), "control_parameters")

    for source_name, source in [
        ("monthly_transmission_heat_transfer", transmission),
        ("monthly_ventilation_heat_transfer", ventilation),
        ("monthly_internal_heat_gains", internal),
        ("monthly_solar_heat_gains", solar),
        ("monthly_internal_effective_heat_capacity", heat_capacity),
    ]:
        source_zone_id = source.get("zone_id")
        if source_zone_id is not None and source_zone_id != zone_id:
            raise ValueError(f"{source_name}.zone_id does not match config.zone_id")

    q_h_tr_kwh = _required_number(transmission, "heating_transmission_heat_transfer_kwh", "monthly_transmission_heat_transfer")
    q_c_tr_kwh = _required_number(transmission, "cooling_transmission_heat_transfer_kwh", "monthly_transmission_heat_transfer")
    h_h_tr_excl_w_k = _required_number(transmission, "heating_transmission_coefficient_excluding_ground_w_k", "monthly_transmission_heat_transfer")
    h_c_tr_excl_w_k = _required_number(transmission, "cooling_transmission_coefficient_excluding_ground_w_k", "monthly_transmission_heat_transfer")

    q_h_ve_kwh = _required_number(ventilation, "heating_ventilation_heat_transfer_kwh", "monthly_ventilation_heat_transfer")
    q_c_ve_kwh = _required_number(ventilation, "cooling_ventilation_heat_transfer_kwh", "monthly_ventilation_heat_transfer")
    h_h_ve_w_k = _required_number(ventilation, "heating_ventilation_heat_transfer_coefficient_w_k", "monthly_ventilation_heat_transfer")
    h_c_ve_w_k = _required_number(ventilation, "cooling_ventilation_heat_transfer_coefficient_w_k", "monthly_ventilation_heat_transfer")

    q_h_int_kwh = _required_number(internal, "overall_internal_heat_gains_heating_kwh", "monthly_internal_heat_gains")
    q_c_int_kwh = _required_number(internal, "overall_internal_heat_gains_cooling_kwh", "monthly_internal_heat_gains")
    q_h_sol_kwh = _required_number(solar, "overall_solar_heat_gains_heating_kwh", "monthly_solar_heat_gains")
    q_c_sol_kwh = _required_number(solar, "overall_solar_heat_gains_cooling_kwh", "monthly_solar_heat_gains")
    internal_effective_heat_capacity_j_k = _required_number(heat_capacity, "internal_effective_heat_capacity_j_k", "monthly_internal_effective_heat_capacity")

    h_h_ground_adj_w_k = _required_number(control, "heating_ground_heat_transfer_adjusted_w_k", "control_parameters")
    h_c_ground_adj_w_k = _required_number(control, "cooling_ground_heat_transfer_adjusted_w_k", "control_parameters")
    a_h_0 = _required_number(control, "a_h_0", "control_parameters")
    tau_h_0_h = _required_number(control, "tau_h_0_h", "control_parameters")
    a_c_0 = _required_number(control, "a_c_0", "control_parameters")
    tau_c_0_h = _required_number(control, "tau_c_0_h", "control_parameters")
    a_c_red = _as_unit_interval_float(control.get("intermittent_cooling_reduction_factor", 1.0), "control_parameters.intermittent_cooling_reduction_factor")

    q_h_ht_kwh = total_heat_transfer_heating_kwh(q_h_tr_kwh, q_h_ve_kwh)
    q_c_ht_kwh = total_heat_transfer_cooling_kwh(q_c_tr_kwh, q_c_ve_kwh)
    q_h_gn_kwh = total_heat_gains_heating_kwh(q_h_int_kwh, q_h_sol_kwh)
    q_c_gn_kwh = total_heat_gains_cooling_kwh(q_c_int_kwh, q_c_sol_kwh)

    tau_h_h = zone_time_constant_heating_h(
        internal_effective_heat_capacity_j_k,
        h_h_tr_excl_w_k,
        h_h_ground_adj_w_k,
        h_h_ve_w_k,
    )
    tau_c_h = zone_time_constant_cooling_h(
        internal_effective_heat_capacity_j_k,
        h_c_tr_excl_w_k,
        h_c_ground_adj_w_k,
        h_c_ve_w_k,
    )
    a_h = heating_utilization_numerical_parameter(a_h_0, tau_h_h, tau_h_0_h)
    a_c = cooling_utilization_numerical_parameter(a_c_0, tau_c_h, tau_c_0_h)
    gamma_h = heating_heat_balance_ratio(q_h_gn_kwh, q_h_ht_kwh)
    gamma_c = cooling_heat_balance_ratio(q_c_gn_kwh, q_c_ht_kwh)
    eta_h = gain_utilization_factor_heating(gamma_h, a_h, q_h_gn_kwh)
    eta_c = heat_transfer_utilization_factor_cooling(gamma_c, a_c)

    q_h_nd_kwh = monthly_heating_need_no_long_unoccupied_period_kwh(gamma_h, q_h_ht_kwh, eta_h, q_h_gn_kwh)
    q_c_nd_kwh = monthly_cooling_need_no_long_unoccupied_period_kwh(gamma_c, q_c_gn_kwh, eta_c, q_c_ht_kwh, a_c_red)

    return {
        "status": "clause_6_6_integrated_monthly_precheck_completed_no_full_standard_model",
        "zone_id": zone_id,
        "month_label": data.get("month_label"),
        "audit_id": "ISO52016_PROC_66_MONTHLY_INTEGRATED_PRECHECK",
        "input_consistency": "all_subresult_zone_ids_match_or_are_omitted",
        "heat_transfer": {
            "q_h_tr_kwh": q_h_tr_kwh,
            "q_h_ve_kwh": q_h_ve_kwh,
            "q_h_ht_kwh": q_h_ht_kwh,
            "q_c_tr_kwh": q_c_tr_kwh,
            "q_c_ve_kwh": q_c_ve_kwh,
            "q_c_ht_kwh": q_c_ht_kwh,
        },
        "heat_gains": {
            "q_h_int_kwh": q_h_int_kwh,
            "q_h_sol_kwh": q_h_sol_kwh,
            "q_h_gn_kwh": q_h_gn_kwh,
            "q_c_int_kwh": q_c_int_kwh,
            "q_c_sol_kwh": q_c_sol_kwh,
            "q_c_gn_kwh": q_c_gn_kwh,
        },
        "dynamic_parameters": {
            "internal_effective_heat_capacity_j_k": internal_effective_heat_capacity_j_k,
            "tau_h_h": tau_h_h,
            "tau_c_h": tau_c_h,
            "a_h": a_h,
            "a_c": a_c,
        },
        "utilization_factors": {
            "gamma_h": gamma_h,
            "gamma_c": gamma_c,
            "eta_h_gn": eta_h,
            "eta_c_ht": eta_c,
            "intermittent_cooling_reduction_factor": a_c_red,
        },
        "energy_needs": {
            "monthly_heating_need_kwh": q_h_nd_kwh,
            "monthly_cooling_need_kwh": q_c_nd_kwh,
        },
        "limitations": [
            "Single-month wrapper only; no full-year automatic calculation loop is performed.",
            "Long-unoccupied-period recalculation is not performed.",
            "External EPB module inputs and national choices are not inferred.",
        ],
    }


def summarize_monthly_wrapper_6_6_integrated_precheck(data: Mapping[str, Any]) -> dict[str, Any]:
    """
    Summary:
        Summarize the Clause 6.6 integrated monthly precheck using explicit upstream helper results.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6.4 to 6.6.14 integration wrapper
        Annex: None
        Equation/Table: Package wrapper around implemented monthly helper equations and procedures
        Audit ID: ISO52016_PROC_66_MONTHLY_INTEGRATED_PRECHECK_SUMMARY
        Normative status: implementation wrapper, not a standard equation

    Mathematical form:
        Delegates to run_monthly_integrated_precheck_6_6 and returns the resulting heat-transfer, heat-gain, utilization-factor and energy-need terms.

    Parameters:
        data:
            Type: collections.abc.Mapping[str, Any]
            Unit: mixed explicit units
            Meaning: Integrated monthly precheck configuration and sub-results.
            Valid range: Same structure as run_monthly_integrated_precheck_6_6.
            Source: run_case.py or caller-supplied audited input

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit units
        Meaning: Human-readable and machine-readable monthly integration precheck summary.

    Assumptions:
        - The caller has already run or supplied the required monthly helper blocks.
        - All sub-results refer to the same calculation month and zone.

    Sign convention:
        - Positive heating need means heat supplied.
        - Positive cooling need means heat extracted.

    Unit convention:
        - Uses kWh, W/K, J/K and h exactly as documented in the underlying helper functions.

    Applicability:
        - Applies to package-level integration testing and transparent pre-processing before a full monthly model is implemented.

    Limitations:
        - This summary function performs no additional standard equation beyond the audited helper functions.
        - It is not legal certification and not a full ISO 52016-1 implementation.

    Raises:
        ValueError: If the supplied configuration is incomplete or inconsistent.

    Examples:
        >>> isinstance(summarize_monthly_wrapper_6_6_integrated_precheck({'zone_id':'Z','control_parameters':{'a_h_0':1,'tau_h_0_h':15,'a_c_0':1,'tau_c_0_h':15,'heating_ground_heat_transfer_adjusted_w_k':1,'cooling_ground_heat_transfer_adjusted_w_k':1},'monthly_transmission_heat_transfer':{'zone_id':'Z','heating_transmission_heat_transfer_kwh':10,'cooling_transmission_heat_transfer_kwh':10,'heating_transmission_coefficient_excluding_ground_w_k':1,'cooling_transmission_coefficient_excluding_ground_w_k':1},'monthly_ventilation_heat_transfer':{'zone_id':'Z','heating_ventilation_heat_transfer_kwh':10,'cooling_ventilation_heat_transfer_kwh':10,'heating_ventilation_heat_transfer_coefficient_w_k':1,'cooling_ventilation_heat_transfer_coefficient_w_k':1},'monthly_internal_heat_gains':{'zone_id':'Z','overall_internal_heat_gains_heating_kwh':5,'overall_internal_heat_gains_cooling_kwh':5},'monthly_solar_heat_gains':{'zone_id':'Z','overall_solar_heat_gains_heating_kwh':5,'overall_solar_heat_gains_cooling_kwh':20},'monthly_internal_effective_heat_capacity':{'zone_id':'Z','internal_effective_heat_capacity_j_k':1000000}}), dict)
        True

    Tests:
        Unit tests:
            - tests/test_monthly_wrapper.py::test_monthly_integrated_precheck_summary_alias
        Validation cases:
            - none_in_v0_18

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return run_monthly_integrated_precheck_6_6(data)
