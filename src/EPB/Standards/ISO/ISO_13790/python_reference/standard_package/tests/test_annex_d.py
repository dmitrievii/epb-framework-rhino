import pytest

from iso13790.annex_d import (
    eq_d1_cooling_need_alternative_mj,
    eq_d2_gain_utilization_from_loss_utilization,
    loss_utilization_from_gain_utilization,
    calc_gain_utilization_factor_cooling_alternative,
    monthly_cooling_alternative_utilization_from_table10,
    cooling_need_alternative_from_inputs,
    run_annex_d_self_checks,
)
from iso13790.dynamic_parameters import ISO13790ValueError


def test_eq_d1_cooling_need_alternative():
    assert eq_d1_cooling_need_alternative_mj(200.0, 0.4) == 120.0
    assert eq_d1_cooling_need_alternative_mj(200.0, 1.2) == 0.0


def test_eq_d2_conversion_and_inverse():
    eta_gn = eq_d2_gain_utilization_from_loss_utilization(14.0 / 15.0, 2.0)
    assert eta_gn == pytest.approx(7.0 / 15.0)
    assert loss_utilization_from_gain_utilization(eta_gn, 2.0) == pytest.approx(14.0 / 15.0)


def test_annex_d_equals_loss_utilization_formulation_when_consistent():
    q_gn = 200.0
    q_ht = 100.0
    eta_ls = 14.0 / 15.0
    gamma = q_gn / q_ht
    eta_gn = eq_d2_gain_utilization_from_loss_utilization(eta_ls, gamma)
    q_alt = eq_d1_cooling_need_alternative_mj(q_gn, eta_gn)
    q_loss = q_gn - eta_ls * q_ht
    assert q_alt == pytest.approx(q_loss)


def test_annex_d4_gain_utilization_factor():
    # Analogue of heating Eq. (52): (1 - gamma^a) / (1 - gamma^(a+1))
    assert calc_gain_utilization_factor_cooling_alternative(2.0, 3.0) == pytest.approx(7.0 / 15.0)
    assert calc_gain_utilization_factor_cooling_alternative(1.0, 3.0) == pytest.approx(3.0 / 4.0)
    with pytest.raises(ISO13790ValueError):
        calc_gain_utilization_factor_cooling_alternative(-0.1, 3.0)


def test_monthly_cooling_alternative_path():
    util = monthly_cooling_alternative_utilization_from_table10(
        q_c_gn=200.0,
        q_c_ht=100.0,
        cm_j_k=3_600_000.0,
        h_tr_adj_w_k=60.0,
        h_ve_adj_w_k=40.0,
    )
    assert util["gamma_c"] == pytest.approx(2.0)
    assert util["tau_c"] == pytest.approx(10.0)
    assert util["a_c"] == pytest.approx(1.0 + 10.0 / 15.0)
    assert 0.0 < util["eta_c_gn"] < 1.0


def test_cooling_need_alternative_from_inputs_and_self_checks():
    result = cooling_need_alternative_from_inputs(
        q_c_gn=200.0,
        q_c_ht=100.0,
        cm_j_k=3_600_000.0,
        h_tr_adj_w_k=60.0,
        h_ve_adj_w_k=40.0,
    )
    assert 0.0 <= result["q_c_nd"] <= 200.0
    report = run_annex_d_self_checks()
    assert report["all_checks_pass"]
    assert report["implemented_annex_d_equation_count"] == 2
    assert report["implemented_annex_d_table_count"] == 0
