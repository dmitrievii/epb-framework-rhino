from __future__ import annotations

import math

from standard_core.monthly_wrapper import (
    run_monthly_integrated_precheck_6_6,
    summarize_monthly_wrapper_6_6_integrated_precheck,
)


def _case() -> dict:
    return {
        "zone_id": "ZT1",
        "month_label": "January",
        "control_parameters": {
            "a_h_0": 1.0,
            "tau_h_0_h": 15.0,
            "a_c_0": 1.0,
            "tau_c_0_h": 15.0,
            "heating_ground_heat_transfer_adjusted_w_k": 5.0,
            "cooling_ground_heat_transfer_adjusted_w_k": 5.0,
            "intermittent_cooling_reduction_factor": 1.0,
        },
        "monthly_transmission_heat_transfer": {
            "zone_id": "ZT1",
            "heating_transmission_heat_transfer_kwh": 100.0,
            "cooling_transmission_heat_transfer_kwh": 20.0,
            "heating_transmission_coefficient_excluding_ground_w_k": 10.0,
            "cooling_transmission_coefficient_excluding_ground_w_k": 10.0,
        },
        "monthly_ventilation_heat_transfer": {
            "zone_id": "ZT1",
            "heating_ventilation_heat_transfer_kwh": 20.0,
            "cooling_ventilation_heat_transfer_kwh": 10.0,
            "heating_ventilation_heat_transfer_coefficient_w_k": 5.0,
            "cooling_ventilation_heat_transfer_coefficient_w_k": 5.0,
        },
        "monthly_internal_heat_gains": {
            "zone_id": "ZT1",
            "overall_internal_heat_gains_heating_kwh": 10.0,
            "overall_internal_heat_gains_cooling_kwh": 40.0,
        },
        "monthly_solar_heat_gains": {
            "zone_id": "ZT1",
            "overall_solar_heat_gains_heating_kwh": 10.0,
            "overall_solar_heat_gains_cooling_kwh": 40.0,
        },
        "monthly_internal_effective_heat_capacity": {
            "zone_id": "ZT1",
            "internal_effective_heat_capacity_j_k": 3_600_000.0,
        },
    }


def test_monthly_integrated_precheck_chains_clause_6_6_helpers():
    result = run_monthly_integrated_precheck_6_6(_case())
    assert result["zone_id"] == "ZT1"
    assert result["heat_transfer"]["q_h_ht_kwh"] == 120.0
    assert result["heat_gains"]["q_h_gn_kwh"] == 20.0
    assert result["heat_transfer"]["q_c_ht_kwh"] == 30.0
    assert result["heat_gains"]["q_c_gn_kwh"] == 80.0
    assert result["energy_needs"]["monthly_heating_need_kwh"] > 0
    assert result["energy_needs"]["monthly_cooling_need_kwh"] > 0
    assert result["dynamic_parameters"]["tau_h_h"] == 50.0
    assert result["status"] == "clause_6_6_integrated_monthly_precheck_completed_no_full_standard_model"


def test_monthly_integrated_precheck_summary_alias():
    assert summarize_monthly_wrapper_6_6_integrated_precheck(_case())["audit_id"] == "ISO52016_PROC_66_MONTHLY_INTEGRATED_PRECHECK"


def test_monthly_integrated_precheck_rejects_zone_mismatch_and_invalid_reduction():
    bad = _case()
    bad["monthly_solar_heat_gains"] = dict(bad["monthly_solar_heat_gains"], zone_id="OTHER")
    try:
        run_monthly_integrated_precheck_6_6(bad)
    except ValueError as exc:
        assert "zone_id" in str(exc)
    else:
        raise AssertionError("Expected ValueError for zone mismatch")

    bad2 = _case()
    bad2["control_parameters"] = dict(bad2["control_parameters"], intermittent_cooling_reduction_factor=1.5)
    try:
        run_monthly_integrated_precheck_6_6(bad2)
    except ValueError as exc:
        assert "between 0 and 1" in str(exc)
    else:
        raise AssertionError("Expected ValueError for invalid reduction factor")
