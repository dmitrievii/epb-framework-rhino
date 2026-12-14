from math import isclose

import pytest

from iso13790.dynamic_parameters import (
    TABLE_8_DYNAMIC_PARAMETER_PROCEDURE,
    TABLE_9_HEATING_REFERENCE_PARAMETERS,
    TABLE_10_COOLING_REFERENCE_PARAMETERS,
    TABLE_11_MAX_THICKNESS_M,
    TABLE_12_DEFAULT_DYNAMIC_PARAMETERS,
    calc_gain_utilization_factor_heating,
    calc_loss_utilization_factor_cooling,
    dynamic_parameters_5r1c_from_detailed_capacity,
    dynamic_parameters_5r1c_from_table12,
    eq_52_gain_utilization_factor_heating_positive_not_one,
    eq_53_gain_utilization_factor_heating_gamma_one,
    eq_54_gain_utilization_factor_heating_negative,
    eq_55_heat_balance_ratio_heating,
    eq_56_numerical_parameter_heating,
    eq_57_loss_utilization_factor_cooling_positive_not_one,
    eq_58_loss_utilization_factor_cooling_gamma_one,
    eq_59_loss_utilization_factor_cooling_negative,
    eq_60_heat_balance_ratio_cooling,
    eq_61_numerical_parameter_cooling,
    eq_62_building_time_constant_h,
    eq_63_h_tr_em,
    eq_64_h_tr_ms,
    eq_65_effective_mass_area_m2,
    eq_66_internal_heat_capacity_j_k,
    monthly_heating_utilization_from_table9,
    monthly_cooling_utilization_from_table10,
    table_12_default_dynamic_values,
)


def test_clause_12_tables_are_available():
    assert TABLE_8_DYNAMIC_PARAMETER_PROCEDURE["simple_hourly"]["dynamic_parameters"] == "12.2"
    assert TABLE_8_DYNAMIC_PARAMETER_PROCEDURE["detailed_simulation"]["dynamic_parameters"] == "Not applicable"
    assert TABLE_9_HEATING_REFERENCE_PARAMETERS["monthly"].a0 == 1.0
    assert TABLE_9_HEATING_REFERENCE_PARAMETERS["monthly"].tau0_h == 15.0
    assert TABLE_10_COOLING_REFERENCE_PARAMETERS["seasonal"].a0 == 0.8
    assert TABLE_10_COOLING_REFERENCE_PARAMETERS["seasonal"].tau0_h == 30.0
    assert TABLE_11_MAX_THICKNESS_M["gain_or_loss_utilization_factor_period_of_variations_1_day"] == 0.10
    assert TABLE_12_DEFAULT_DYNAMIC_PARAMETERS["very_heavy"].am_simple_hourly_m2_per_m2 == 3.5


def test_eq_52_to_56_heating_utilization_factor():
    gamma = eq_55_heat_balance_ratio_heating(q_h_gn=50.0, q_h_ht=100.0)
    assert gamma == 0.5
    a = eq_56_numerical_parameter_heating(a_h_0=1.0, tau_h=30.0, tau_h_0=15.0)
    assert a == 3.0
    expected = (1.0 - 0.5**3.0) / (1.0 - 0.5**4.0)
    assert isclose(eq_52_gain_utilization_factor_heating_positive_not_one(gamma, a), expected)
    assert isclose(calc_gain_utilization_factor_heating(gamma, a), expected)
    assert eq_53_gain_utilization_factor_heating_gamma_one(a) == a / (a + 1.0)
    assert eq_54_gain_utilization_factor_heating_negative(-2.0) == -0.5
    assert calc_gain_utilization_factor_heating(1.0, a) == a / (a + 1.0)
    assert calc_gain_utilization_factor_heating(0.0, a) == 1.0


def test_eq_57_to_61_cooling_utilization_factor():
    gamma = eq_60_heat_balance_ratio_cooling(q_c_gn=200.0, q_c_ht=100.0)
    assert gamma == 2.0
    a = eq_61_numerical_parameter_cooling(a_c_0=1.0, tau_c=30.0, tau_c_0=15.0)
    assert a == 3.0
    expected = (1.0 - 2.0 ** (-3.0)) / (1.0 - 2.0 ** (-4.0))
    assert isclose(eq_57_loss_utilization_factor_cooling_positive_not_one(gamma, a), expected)
    assert isclose(calc_loss_utilization_factor_cooling(gamma, a), expected)
    assert eq_58_loss_utilization_factor_cooling_gamma_one(a) == a / (a + 1.0)
    assert eq_59_loss_utilization_factor_cooling_negative() == 1.0
    assert calc_loss_utilization_factor_cooling(1.0, a) == a / (a + 1.0)
    assert calc_loss_utilization_factor_cooling(-0.5, a) == 1.0
    assert calc_loss_utilization_factor_cooling(0.0, a) == 1.0


def test_eq_62_building_time_constant_hours():
    # Cm = 3.6 MJ/K and Htotal = 100 W/K -> tau = 10 h.
    assert eq_62_building_time_constant_h(3_600_000.0, 60.0, 40.0) == 10.0


def test_eq_63_to_66_simple_hourly_dynamic_parameters():
    cm = eq_66_internal_heat_capacity_j_k([100_000.0, 200_000.0], [10.0, 5.0])
    assert cm == 2_000_000.0
    am = eq_65_effective_mass_area_m2(cm, [100_000.0, 200_000.0], [10.0, 5.0])
    assert isclose(am, 4_000_000_000_000.0 / 300_000_000_000.0)
    h_ms = eq_64_h_tr_ms(9.1, am)
    h_em = eq_63_h_tr_em(10.0, h_ms)
    assert h_ms > 0.0
    assert h_em > 10.0


def test_table_12_default_values_and_5r1c_bundle():
    values = table_12_default_dynamic_values("heavy", 100.0)
    assert values["cm_monthly_seasonal_j_k"] == 26_000_000.0
    assert values["am_simple_hourly_m2"] == 300.0
    assert values["cm_simple_hourly_j_k"] == 26_000_000.0
    bundle = dynamic_parameters_5r1c_from_table12(construction_class="heavy", area_f_m2=100.0, h_tr_op_w_k=100.0)
    assert bundle.cm_j_k == 26_000_000.0
    assert bundle.am_m2 == 300.0
    assert bundle.h_tr_ms_w_k == 2730.0
    assert bundle.h_tr_em_w_k > 100.0


def test_dynamic_parameters_5r1c_from_detailed_capacity():
    bundle = dynamic_parameters_5r1c_from_detailed_capacity(
        h_tr_op_w_k=10.0,
        kappa_j_j_m2k=[100_000.0, 200_000.0],
        area_j_m2=[10.0, 5.0],
    )
    assert bundle.cm_j_k == 2_000_000.0
    assert bundle.am_m2 > 0.0
    assert bundle.h_tr_ms_w_k > 0.0
    assert bundle.h_tr_em_w_k > 10.0


def test_monthly_convenience_paths():
    heating = monthly_heating_utilization_from_table9(
        q_h_gn=50.0,
        q_h_ht=100.0,
        cm_j_k=3_600_000.0,
        h_tr_adj_w_k=60.0,
        h_ve_adj_w_k=40.0,
    )
    assert heating["gamma_h"] == 0.5
    assert heating["tau_h"] == 10.0
    assert isclose(heating["a_h"], 1.0 + 10.0 / 15.0)
    assert 0.0 < heating["eta_h_gn"] <= 1.0

    cooling = monthly_cooling_utilization_from_table10(
        q_c_gn=200.0,
        q_c_ht=100.0,
        cm_j_k=3_600_000.0,
        h_tr_adj_w_k=60.0,
        h_ve_adj_w_k=40.0,
    )
    assert cooling["gamma_c"] == 2.0
    assert cooling["tau_c"] == 10.0
    assert isclose(cooling["a_c"], 1.0 + 10.0 / 15.0)
    assert 0.0 < cooling["eta_c_ls"] <= 1.0
