from __future__ import annotations

import pytest

from iso13790.ventilation import (
    AIR_HEAT_CAPACITY_BY_VOLUME_J_M3K,
    AirFlowElement,
    ISO13790VentilationValueError,
    TABLE_5_VENTILATION_PROCEDURE,
    calculate_monthly_or_seasonal_ventilation_bundle,
    eq_20_ventilation_heat_transfer_kwh_from_hours,
    eq_20_ventilation_heat_transfer_mj,
    eq_21_from_numeric_terms_w_k,
    eq_21_overall_ventilation_heat_transfer_coefficient_w_k,
    eq_22_time_average_airflow_m3_s,
    eq_23_bve_exterior_or_unconditioned,
    eq_24_bve_sunspace_from_transmission_factor,
    eq_25_ventilation_heat_recovery_efficiency_from_bve,
    eq_26_bve_from_supply_temperature,
    eq_27_bve_heat_recovery_unit,
    eq_28_hru_efficiency_from_supply_temperature,
    eq_29_combined_heat_recovery_efficiency,
    eq_30_bve_central_preheat_or_precool,
    eq_31_preheating_energy_need_mj,
    eq_32_precooling_energy_need_mj,
    eq_33_extra_airflow_free_cooling_m3_s,
    run_clause_9_self_checks,
)


def test_table_5_routes():
    assert TABLE_5_VENTILATION_PROCEDURE["seasonal_or_monthly"]["total_heat_transfer_by_ventilation"] == "9.2"
    assert TABLE_5_VENTILATION_PROCEDURE["simple_hourly"]["total_heat_transfer_by_ventilation"] == "not_applicable"


def test_eq_20_ventilation_heat_transfer():
    assert eq_20_ventilation_heat_transfer_mj(100.0, 20.0, 5.0, 2.592) == pytest.approx(3888.0)
    assert eq_20_ventilation_heat_transfer_kwh_from_hours(100.0, 20.0, 5.0, 720.0) == pytest.approx(1080.0)
    assert eq_20_ventilation_heat_transfer_mj(100.0, 20.0, 25.0, 2.592) == pytest.approx(-1296.0)


def test_eq_21_and_22_airflow_aggregation():
    assert eq_22_time_average_airflow_m3_s(0.2, 0.5) == pytest.approx(0.1)
    elements = (AirFlowElement(0.2, 0.5, 1.0), AirFlowElement(0.1, 1.0, 0.5))
    assert eq_21_overall_ventilation_heat_transfer_coefficient_w_k(elements) == pytest.approx(180.0)
    assert eq_21_from_numeric_terms_w_k([0.2, 0.1], [1.0, 0.5], [0.5, 1.0]) == pytest.approx(180.0)


def test_eq_23_to_30_temperature_adjustment_and_recovery():
    assert eq_23_bve_exterior_or_unconditioned() == 1.0
    assert eq_24_bve_sunspace_from_transmission_factor(0.7) == pytest.approx(0.7)
    assert eq_25_ventilation_heat_recovery_efficiency_from_bve(0.3) == pytest.approx(0.7)
    assert eq_26_bve_from_supply_temperature(20.0, 10.0, 0.0) == pytest.approx(0.5)
    assert eq_27_bve_heat_recovery_unit(0.8, 0.75) == pytest.approx(0.4)
    assert eq_28_hru_efficiency_from_supply_temperature(15.0, 0.0, 20.0) == pytest.approx(0.75)
    assert eq_29_combined_heat_recovery_efficiency(0.5, 0.4) == pytest.approx(0.7)
    assert eq_30_bve_central_preheat_or_precool(20.0, 15.0, 0.0) == pytest.approx(0.25)


def test_eq_31_and_32_preconditioning_energy():
    assert eq_31_preheating_energy_need_mj(0.2, 0.5, 10.0, 0.0, 2.592) == pytest.approx(3110.4)
    assert eq_32_precooling_energy_need_mj(0.2, 0.5, 30.0, 15.0, 2.592) == pytest.approx(4665.6)


def test_eq_33_extra_airflow_for_free_cooling():
    assert eq_33_extra_airflow_free_cooling_m3_s(0.8, 0.25, 0.4) == pytest.approx(0.08)


def test_ventilation_bundle():
    bundle = calculate_monthly_or_seasonal_ventilation_bundle(
        airflow_elements=(AirFlowElement(0.2, 0.5, 1.0), AirFlowElement(0.1, 1.0, 0.5)),
        theta_int_set_deg_c=20.0,
        theta_e_deg_c=5.0,
        duration_megaseconds=2.592,
    )
    assert bundle["H_ve_adj_w_k"] == pytest.approx(180.0)
    assert bundle["Q_ve_MJ"] == pytest.approx(6998.4)


def test_invalid_fraction_rejected():
    with pytest.raises(ISO13790VentilationValueError):
        eq_22_time_average_airflow_m3_s(0.2, 1.1)
    with pytest.raises(ISO13790VentilationValueError):
        eq_27_bve_heat_recovery_unit(-0.1, 0.5)


def test_zero_temperature_difference_rejected_for_b_ratio():
    with pytest.raises(ISO13790VentilationValueError):
        eq_26_bve_from_supply_temperature(20.0, 10.0, 20.0)
    with pytest.raises(ISO13790VentilationValueError):
        eq_28_hru_efficiency_from_supply_temperature(15.0, 20.0, 20.0)


def test_clause_9_self_checks_pass():
    result = run_clause_9_self_checks()
    assert result["all_checks_pass"]
    assert result["implemented_clause_9_equation_count"] == 14
    assert result["implemented_clause_9_table_count"] == 1
