from math import isclose
import pytest

from iso13790.annex_i import (
    ISO13790AnnexIValueError,
    eq_i1_heating_need_reduced,
    eq_i2_cooling_need_reduced,
    eq_i3_total_heat_transfer_mj,
    eq_i4_total_heat_gains,
    eq_i8_black_box_heat_transfer,
    eq_i9_black_box_heat_gains,
    eq_i10_gain_utilization_factor_heating_from_simulation,
    eq_i11_loss_utilization_factor_cooling_from_simulation,
    eq_i12_heat_balance_ratios,
    eq_i13_seasonal_gain_utilization_heating,
    eq_i14_seasonal_loss_utilization_cooling,
    eq_i15_heating_season_limit_temperature_deg_c,
    eq_i15_is_heating_season_day,
    eq_i16_cooling_season_limit_temperature_deg_c,
    eq_i16_is_cooling_season_day,
    eq_i18_accumulated_overtemperature_kh,
    eq_i19_relative_overtemperature,
    eq_i20_real_heat_transfer_from_dtr,
    eq_i21_extra_heat_transfer_from_overtemperature_mj,
    eq_i23_extra_heat_transfer_from_non_utilized_gains_mj,
    eq_i24_relative_overtemperature_from_eta,
    eq_i25_relative_overtemperature_from_needs,
    eq_i26_overtemperature_from_non_utilized_gains_kh,
    accumulate_delta_theta_k_ms,
    accumulate_positive_delta_theta_k_ms,
    eq_i27_utilization_factor_heating_need_from_accumulated_delta_mj,
    eq_i28_degree_day_heating_need_from_positive_delta_mj,
    run_annex_i_self_checks,
)


def test_reduced_balances_and_totals():
    assert eq_i1_heating_need_reduced(100, 0.75, 40) == 70
    assert eq_i2_cooling_need_reduced(120, 0.6, 50) == 90
    assert eq_i3_total_heat_transfer_mj(12, 8) == 20
    assert eq_i3_total_heat_transfer_mj(h_tr_adj_w_k=60, h_ve_adj_w_k=40, theta_int_set_deg_c=20, theta_e_deg_c=10, duration_megaseconds=2) == 2000
    assert eq_i4_total_heat_gains(25, 15) == 40


def test_black_box_derivation_and_utilization():
    assert eq_i8_black_box_heat_transfer(100, 50).q_h_ht_mj == 100
    gains = eq_i9_black_box_heat_gains(q_h_nd_2_mj=70, q_h_nd_3_mj=95, q_c_nd_2_mj=90, q_c_nd_3_mj=30)
    assert gains.q_h_gn_mj == 25
    assert gains.q_c_gn_mj == 60
    assert eq_i10_gain_utilization_factor_heating_from_simulation(100, 70, 40) == 0.75
    assert eq_i11_loss_utilization_factor_cooling_from_simulation(120, 90, 50) == 0.6
    ratios = eq_i12_heat_balance_ratios(40, 100, 120, 50)
    assert ratios.gamma_h == 0.4
    assert ratios.gamma_c == 2.4


def test_monthly_to_seasonal_conversion():
    assert isclose(eq_i13_seasonal_gain_utilization_heating([100, 80], [70, 50], [40, 30]), 60 / 70)
    assert isclose(eq_i14_seasonal_loss_utilization_cooling([120, 60], [90, 30], [50, 40]), 60 / 90)
    with pytest.raises(ISO13790AnnexIValueError):
        eq_i13_seasonal_gain_utilization_heating([100], [70, 50], [40])


def test_fixed_season_limit_conditions():
    heating_limit = eq_i15_heating_season_limit_temperature_deg_c(20, 0.8, 2.0, 60, 40)
    cooling_limit = eq_i16_cooling_season_limit_temperature_deg_c(26, 0.8, 2.0, 60, 40)
    assert heating_limit < 20
    assert cooling_limit > 26
    assert eq_i15_is_heating_season_day(theta_e_day_deg_c=10, theta_i_set_h_day_deg_c=20, eta_h_gn_1=0.8, q_gn_day_mj=2, h_tr_adj_w_k=60, h_ve_adj_w_k=40)
    assert eq_i16_is_cooling_season_day(theta_e_day_deg_c=30, theta_int_set_c_day_deg_c=26, eta_c_ls_1=0.8, q_gn_day_mj=2, h_tr_adj_w_k=60, h_ve_adj_w_k=40)


def test_overtemperature_relations():
    tao = eq_i18_accumulated_overtemperature_kh(22, 20, 2)
    assert isclose(tao, 1111.111111111111)
    dtr = eq_i19_relative_overtemperature(22, 10, 20)
    assert dtr == 1.2
    assert eq_i20_real_heat_transfer_from_dtr(2000, dtr) == 2400
    assert isclose(eq_i21_extra_heat_transfer_from_overtemperature_mj(60, 40, tao), 400)
    assert eq_i23_extra_heat_transfer_from_non_utilized_gains_mj(0.75, 40) == 10
    assert eq_i24_relative_overtemperature_from_eta(0.4, 0.75) == 1.1
    assert eq_i25_relative_overtemperature_from_needs(70, 40, 100) == 1.1
    assert isclose(eq_i26_overtemperature_from_non_utilized_gains_kh(0.75, 40, 60, 40), 10 / 0.36)


def test_degree_day_contrast_helpers():
    acc_all = accumulate_delta_theta_k_ms(20, [18, 22, 10], 0.0036)
    assert isclose(acc_all, (2 - 2 + 10) * 0.0036)
    assert isclose(eq_i27_utilization_factor_heating_need_from_accumulated_delta_mj(60, 40, acc_all, 0.75, 1), 100 * acc_all - 0.75)
    acc_pos = accumulate_positive_delta_theta_k_ms(18, [16, 20, 10], 0.0036)
    assert isclose(acc_pos, (2 + 0 + 8) * 0.0036)
    assert isclose(eq_i28_degree_day_heating_need_from_positive_delta_mj(60, 40, acc_pos), 100 * acc_pos)


def test_annex_i_self_checks():
    result = run_annex_i_self_checks()
    assert result["implemented_annex_i_equation_count"] == 28
    assert result["all_checks_pass"]
