from __future__ import annotations

import math
import pytest

from standard_core.monthly_intermittency import (
    average_relative_heating_reduction_if_setpoint_not_reached,
    average_relative_heating_reduction_if_setpoint_reached,
    combined_heating_reduction_factor,
    constant_cooling_calculation_temperature_c,
    constant_heating_calculation_temperature_c,
    cooling_heat_transfer_coefficient_from_monthly_heat_transfer_w_k,
    cooling_need_with_unoccupied_period_kwh,
    free_float_relative_temperature_reduction,
    get_intermittency_choice_tables,
    get_table_b36_default_heating_intermittency_method_choice,
    get_table_b37_default_cooling_intermittency_parameters,
    heating_need_with_unoccupied_period_kwh,
    heating_reduction_factor_for_period,
    intermittent_cooling_reduction_factor,
    intermittent_heating_calculation_temperature_c,
    monthly_mean_cooling_oper_temperature_c,
    relative_length_until_reduced_setpoint_reached,
    relative_setpoint_reduction_heating,
    relative_time_with_intermittent_cooling_weekend,
    relative_time_with_reduced_heating,
    summarize_monthly_calculation_temperature_and_intermittency_6_6_11,
    time_until_reduced_setpoint_reached_h,
    weighted_mean_temperature_for_heating_and_cooling_c,
)


def test_intermittency_choice_tables_are_exposed():
    tables = get_intermittency_choice_tables()
    assert tables["ISO52016_TBL_A_36"]["only_method_a"] == "yes_no_template"
    assert tables["ISO52016_TBL_B_36"]["only_method_a"] is True
    assert tables["ISO52016_TBL_B_37"]["b_c_red_wknd"] == 0.3


def test_table_b36_and_b37_defaults():
    assert get_table_b36_default_heating_intermittency_method_choice() == {
        "only_method_a": True,
        "only_method_b": False,
        "both_methods_allowed": False,
    }
    assert get_table_b37_default_cooling_intermittency_parameters()["b_c_red_wknd"] == 0.3


def test_constant_setpoint_calculation_temperatures():
    assert constant_heating_calculation_temperature_c(20.0) == 20.0
    assert constant_cooling_calculation_temperature_c(26.0) == 26.0


def test_equation_140_intermittent_heating_calculation_temperature():
    assert intermittent_heating_calculation_temperature_c(0.8, 20.0, 5.0) == 17.0
    with pytest.raises(ValueError):
        intermittent_heating_calculation_temperature_c(1.2, 20.0, 5.0)


def test_equations_141_to_143_heating_reduction_factors():
    assert heating_reduction_factor_for_period(0.25, 0.6) == 0.9
    assert math.isclose(relative_time_with_reduced_heating(8.0, 7.0), 1.0 / 3.0)
    assert math.isclose(combined_heating_reduction_factor(0.9, 0.8, 0.95), 0.999)
    with pytest.raises(ValueError):
        relative_time_with_reduced_heating(25.0, 8.0)


def test_equation_144_relative_setpoint_reduction_branches():
    assert relative_setpoint_reduction_heating(20.0, 16.0, 4.0) == 0.75
    assert relative_setpoint_reduction_heating(5.0, 3.0, 10.0) == 1.0
    assert relative_setpoint_reduction_heating(20.0, 4.0, 5.0) == 0.0
    with pytest.raises(ValueError):
        relative_setpoint_reduction_heating(20.0, 22.0, 5.0)


def test_equations_145_and_146_free_float_relative_reduction():
    assert free_float_relative_temperature_reduction(90.0, 100.0, 50.0, 20.0, 5.0, 744.0) == pytest.approx(0.053763440860215055)
    assert free_float_relative_temperature_reduction(90.0, 100.0, 50.0, 5.0, 10.0, 744.0) == 1.0
    assert free_float_relative_temperature_reduction(-10.0, 100.0, 50.0, 20.0, 5.0, 744.0) == 0.0


def test_equations_147_and_148_reach_fraction():
    delta = time_until_reduced_setpoint_reached_h(0.6, 0.2, 10.0)
    assert round(delta, 3) == 6.931
    assert math.isclose(relative_length_until_reduced_setpoint_reached(delta, 12.0), delta / 12.0)
    assert math.isinf(time_until_reduced_setpoint_reached_h(0.1, 0.2, 10.0))


def test_equations_149_and_150_average_relative_reduction():
    assert round(average_relative_heating_reduction_if_setpoint_not_reached(0.2, 5.0, 10.0), 6) == 0.829551
    assert round(average_relative_heating_reduction_if_setpoint_reached(0.6, 0.2, 0.5, 8.0, 10.0), 6) == 0.9
    with pytest.raises(ValueError):
        average_relative_heating_reduction_if_setpoint_reached(0.6, 0.2, 1.2, 8.0, 10.0)


def test_equations_151_and_152_cooling_reduction_factor():
    f = relative_time_with_intermittent_cooling_weekend(48.0, 1.0)
    assert math.isclose(f, 48.0 / 168.0)
    assert round(intermittent_cooling_reduction_factor(f, 0.3), 6) == 0.8
    assert intermittent_cooling_reduction_factor(f, 0.3, weekend_reduction_or_switch_off_entire_weekend=False) == 1.0


def test_equations_153_and_154_unoccupied_period_interpolation():
    assert heating_need_with_unoccupied_period_kwh(100.0, 20.0, 0.25) == 80.0
    assert cooling_need_with_unoccupied_period_kwh(50.0, 10.0, 0.25) == 40.0
    with pytest.raises(ValueError):
        heating_need_with_unoccupied_period_kwh(100.0, 20.0, 1.2)


def test_equations_155_and_156_cooling_output_temperature():
    h = cooling_heat_transfer_coefficient_from_monthly_heat_transfer_w_k(93.0, 26.0, 5.0, 744.0)
    assert h == pytest.approx(5.9523809523809526)
    theta = monthly_mean_cooling_oper_temperature_c(5.0, 30.0, 50.0, 10.0, 800.0)
    assert theta == 15.0
    with pytest.raises(ValueError):
        cooling_heat_transfer_coefficient_from_monthly_heat_transfer_w_k(93.0, 4.0, 5.0, 744.0)


def test_weighted_mean_temperature_for_downstream_use():
    assert weighted_mean_temperature_for_heating_and_cooling_c(20.0, 100.0, 26.0, 50.0) == 22.0
    with pytest.raises(ValueError):
        weighted_mean_temperature_for_heating_and_cooling_c(20.0, 0.0, 26.0, 0.0)


def test_summarize_monthly_calculation_temperature_and_intermittency():
    result = summarize_monthly_calculation_temperature_and_intermittency_6_6_11({
        "zone_id": "ZT1",
        "normal_heating_setpoint_c": 20.0,
        "cooling_setpoint_c": 26.0,
        "external_air_temperature_c": 5.0,
        "duration_h": 744.0,
        "q_h_gn_kwh": 90.0,
        "h_h_tr_w_k": 100.0,
        "h_h_ve_w_k": 50.0,
        "tau_h_h": 20.0,
        "heating_reduction_periods": [
            {"period": "night", "duration_reduced_h": 8.0, "repetitions_per_week": 7.0, "reduced_heating_setpoint_c": 16.0}
        ],
        "use_table_b37_default": True,
        "cooling_weekend_reduction_duration_h": 48.0,
        "cooling_weekend_repetitions_per_week": 1.0,
        "q_h_nd_occupied_kwh": 100.0,
        "q_h_nd_unoccupied_kwh": 20.0,
        "fraction_heating_unoccupied": 0.25,
        "q_c_nd_occupied_kwh": 50.0,
        "q_c_nd_unoccupied_kwh": 10.0,
        "fraction_cooling_unoccupied": 0.25,
        "q_c_nd_kwh": 30.0,
        "q_c_gn_kwh": 50.0,
        "q_c_ht_kwh": 93.0,
    })
    assert result["zone_id"] == "ZT1"
    assert 0 <= result["a_h_red_ztc_m"] <= 1
    assert result["a_c_red_ztc_m"] == pytest.approx(0.8)
    assert result["q_h_nd_with_unoccupied_period_kwh"] == 80.0
    assert result["q_c_nd_with_unoccupied_period_kwh"] == 40.0
    assert "theta_int_op_c_ztc_m_c" in result
