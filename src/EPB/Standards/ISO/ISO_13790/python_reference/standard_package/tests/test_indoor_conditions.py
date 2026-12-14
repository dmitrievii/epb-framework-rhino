from __future__ import annotations

import pytest

from iso13790.indoor_conditions import (
    HourlySetpointPeriod,
    ISO13790IndoorConditionsValueError,
    IndoorSetpointChoice,
    TABLE_13_INDOOR_CONDITION_PROCEDURES,
    eq_67_heating_need_intermittent_mj,
    eq_68_reduction_factor_intermittent_heating,
    eq_69_cooling_need_intermittent_mj,
    eq_70_reduction_factor_intermittent_cooling,
    eq_71_heating_need_with_unoccupied_period_mj,
    eq_72_cooling_need_with_unoccupied_period_mj,
    quasi_continuous_mode_a_applies,
    quasi_continuous_mode_b_applies,
    run_clause_13_self_checks,
    time_average_setpoint_deg_c,
)


def test_table_13_routes():
    assert TABLE_13_INDOOR_CONDITION_PROCEDURES["monthly"]["intermittent"] == "13.2.2"
    assert TABLE_13_INDOOR_CONDITION_PROCEDURES["seasonal"]["unoccupied"] == "method_less_applicable"
    assert TABLE_13_INDOOR_CONDITION_PROCEDURES["simple_hourly"]["complicated"] == "13.2.3"


def test_time_average_setpoint_and_modes():
    periods = [HourlySetpointPeriod(12.0, 20.0), HourlySetpointPeriod(12.0, 16.0)]
    assert time_average_setpoint_deg_c(periods) == pytest.approx(18.0)
    assert quasi_continuous_mode_a_applies(setpoint_variation_k=2.5, time_constant_h=10.0, shortest_reduced_period_h=20.0)
    assert quasi_continuous_mode_a_applies(setpoint_variation_k=5.0, time_constant_h=3.0, shortest_reduced_period_h=20.0)
    assert quasi_continuous_mode_b_applies(time_constant_h=100.0, longest_reduced_period_h=24.0)


def test_eq_67_68_heating_intermittency():
    a = eq_68_reduction_factor_intermittent_heating(tau_h_0_h=15.0, tau_h=150.0, gamma_h=0.5, f_h_hr=0.42)
    assert a == pytest.approx(1.0 - 3.0 * (15.0 / 150.0) * 0.5 * (1.0 - 0.42))
    assert eq_67_heating_need_intermittent_mj(1000.0, a) == pytest.approx(a * 1000.0)


def test_eq_69_70_cooling_intermittency():
    a = eq_70_reduction_factor_intermittent_cooling(tau_c_0_h=30.0, tau_h=300.0, gamma_c=0.5, f_c_day=5.0 / 7.0)
    assert a == pytest.approx(1.0 - 3.0 * (30.0 / 300.0) * 0.5 * (1.0 - 5.0 / 7.0))
    assert eq_69_cooling_need_intermittent_mj(800.0, a) == pytest.approx(a * 800.0)


def test_intermittency_bounds():
    assert eq_68_reduction_factor_intermittent_heating(15.0, 10.0, 2.0, 0.42) == pytest.approx(0.42)
    assert eq_68_reduction_factor_intermittent_heating(15.0, 100.0, -1.0, 0.42) == pytest.approx(1.0)
    assert eq_70_reduction_factor_intermittent_cooling(30.0, 10.0, 2.0, 5.0 / 7.0) == pytest.approx(5.0 / 7.0)


def test_eq_71_72_unoccupied_periods():
    assert eq_71_heating_need_with_unoccupied_period_mj(900.0, 300.0, 10.0 / 30.0) == pytest.approx(700.0)
    assert eq_72_cooling_need_with_unoccupied_period_mj(600.0, 120.0, 0.25) == pytest.approx(480.0)


def test_setpoint_choice_and_invalid_inputs():
    assert IndoorSetpointChoice("heating", 20.0, "national_choice").value_deg_c() == pytest.approx(20.0)
    with pytest.raises(ISO13790IndoorConditionsValueError):
        eq_68_reduction_factor_intermittent_heating(15.0, 0.0, 0.5, 0.42)
    with pytest.raises(ISO13790IndoorConditionsValueError):
        eq_71_heating_need_with_unoccupied_period_mj(900.0, 300.0, 1.1)
    with pytest.raises(ISO13790IndoorConditionsValueError):
        time_average_setpoint_deg_c([])


def test_clause_13_self_checks_pass():
    result = run_clause_13_self_checks()
    assert result["all_checks_pass"]
    assert result["implemented_clause_13_equation_count"] == 6
    assert result["implemented_clause_13_table_count"] == 1
