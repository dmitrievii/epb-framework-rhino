from __future__ import annotations

from copy import deepcopy

from standard_core.monthly_annual_loop import run_monthly_annual_loop_6_6, summarize_monthly_annual_loop_6_6


def _month_case(month_index: int) -> dict:
    return {
        "month_index": month_index,
        "month_label": f"M{month_index}",
        "zone_id": "ZT1",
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
            "heating_transmission_heat_transfer_kwh": 100.0 + month_index,
            "cooling_transmission_heat_transfer_kwh": 20.0 + month_index,
            "heating_transmission_coefficient_excluding_ground_w_k": 30.0,
            "cooling_transmission_coefficient_excluding_ground_w_k": 30.0,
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
            "overall_solar_heat_gains_cooling_kwh": 50.0,
        },
        "monthly_internal_effective_heat_capacity": {
            "zone_id": "ZT1",
            "internal_effective_heat_capacity_j_k": 7_200_000.0,
        },
    }


def _annual_case() -> list[dict]:
    return [_month_case(i) for i in range(1, 13)]


def test_monthly_annual_loop_runs_twelve_months_and_aggregates():
    result = run_monthly_annual_loop_6_6(_annual_case())
    assert result["status"] == "clause_6_6_annual_monthly_loop_precheck_completed_no_full_standard_model"
    assert result["months_checked"] == 12
    assert [item["month_index"] for item in result["monthly_results"]] == list(range(1, 13))
    assert result["annual_energy_needs"]["annual_heating_need_kwh"] == sum(result["monthly_heating_needs_kwh"])
    assert result["annual_energy_needs"]["annual_cooling_need_kwh"] == sum(result["monthly_cooling_needs_kwh"])
    assert result["annual_energy_needs"]["annual_heating_need_kwh"] >= 0.0
    assert result["annual_energy_needs"]["annual_cooling_need_kwh"] >= 0.0


def test_monthly_annual_loop_rejects_incomplete_duplicate_and_zone_mismatch():
    try:
        run_monthly_annual_loop_6_6(_annual_case()[:11])
    except ValueError as exc:
        assert "exactly 12" in str(exc)
    else:
        raise AssertionError("Expected ValueError for incomplete annual case")

    duplicate = _annual_case()
    duplicate[-1] = deepcopy(duplicate[0])
    try:
        run_monthly_annual_loop_6_6(duplicate)
    except ValueError as exc:
        assert "Duplicate" in str(exc)
    else:
        raise AssertionError("Expected ValueError for duplicate month")

    mismatch = _annual_case()
    mismatch[-1] = deepcopy(mismatch[-1])
    mismatch[-1]["zone_id"] = "ZT2"
    try:
        run_monthly_annual_loop_6_6(mismatch)
    except ValueError as exc:
        assert "same zone_id" in str(exc)
    else:
        raise AssertionError("Expected ValueError for zone mismatch")


def test_monthly_annual_loop_summary_rejects_wrapper_zone_mismatch():
    data = {"zone_id": "OTHER", "months": _annual_case()}
    try:
        summarize_monthly_annual_loop_6_6(data)
    except ValueError as exc:
        assert "zone_id" in str(exc)
    else:
        raise AssertionError("Expected ValueError for wrapper zone mismatch")
