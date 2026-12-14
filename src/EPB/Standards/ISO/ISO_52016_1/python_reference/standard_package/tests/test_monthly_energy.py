from __future__ import annotations

import math

import pytest

from standard_core.monthly_energy import (
    annual_cooling_need_kwh,
    annual_heating_need_kwh,
    monthly_cooling_need_no_long_unoccupied_period_kwh,
    monthly_heating_need_no_long_unoccupied_period_kwh,
    summarize_monthly_energy_need_core_6_6_4,
    total_heat_gains_cooling_kwh,
    total_heat_gains_heating_kwh,
    total_heat_transfer_cooling_kwh,
    total_heat_transfer_heating_kwh,
)


def test_annual_heating_need_equation_95_normal_boundary_and_sign():
    assert annual_heating_need_kwh([10.0] * 12) == 120.0
    assert annual_heating_need_kwh([0.0] * 12) == 0.0
    with pytest.raises(ValueError):
        annual_heating_need_kwh([1.0] * 11)
    with pytest.raises(ValueError):
        annual_heating_need_kwh([1.0] * 11 + [-1.0])


def test_monthly_heating_need_equations_96_97_98_normal_boundary_and_sign():
    assert monthly_heating_need_no_long_unoccupied_period_kwh(1.0, 100.0, 0.5, 40.0) == 80.0
    assert monthly_heating_need_no_long_unoccupied_period_kwh(0.0, 100.0, 0.5, 40.0) == 0.0
    assert monthly_heating_need_no_long_unoccupied_period_kwh(2.1, 100.0, 0.5, 40.0) == 80.0
    assert monthly_heating_need_no_long_unoccupied_period_kwh(1.0, 0.0, 0.0, 0.0) == 0.0
    assert monthly_heating_need_no_long_unoccupied_period_kwh(-1.0, -1.0, 0.5, 40.0) == 0.0
    with pytest.raises(ValueError):
        monthly_heating_need_no_long_unoccupied_period_kwh(1.0, 100.0, 1.5, 40.0)


def test_annual_cooling_need_equation_99_normal_boundary_and_sign():
    assert annual_cooling_need_kwh([5.0] * 12) == 60.0
    assert annual_cooling_need_kwh([0.0] * 12) == 0.0
    with pytest.raises(ValueError):
        annual_cooling_need_kwh([1.0] * 13)
    with pytest.raises(ValueError):
        annual_cooling_need_kwh([1.0] * 11 + [-1.0])


def test_monthly_cooling_need_equations_100_101_normal_boundary_and_sign():
    assert monthly_cooling_need_no_long_unoccupied_period_kwh(1.0, 100.0, 0.5, 40.0, 0.8) == 64.0
    assert monthly_cooling_need_no_long_unoccupied_period_kwh(0.4, 100.0, 0.5, 40.0, 0.8) == 0.0
    assert monthly_cooling_need_no_long_unoccupied_period_kwh(0.0, 100.0, 0.5, 40.0, 0.8) == 0.0
    assert monthly_cooling_need_no_long_unoccupied_period_kwh(1.0, 0.0, 0.0, 0.0, 0.8) == 0.0
    with pytest.raises(ValueError):
        monthly_cooling_need_no_long_unoccupied_period_kwh(1.0, -100.0, 0.5, 40.0, 0.8)
    with pytest.raises(ValueError):
        monthly_cooling_need_no_long_unoccupied_period_kwh(1.0, 100.0, 0.5, 40.0, 1.2)


def test_total_heat_transfer_heating_equation_102_normal_boundary_and_sign():
    assert total_heat_transfer_heating_kwh(80.0, 20.0) == 100.0
    assert total_heat_transfer_heating_kwh(0.0, 0.0) == 0.0
    with pytest.raises(ValueError):
        total_heat_transfer_heating_kwh(-1.0, 0.0)


def test_total_heat_transfer_cooling_equation_103_normal_boundary_and_sign():
    assert total_heat_transfer_cooling_kwh(60.0, 10.0) == 70.0
    assert total_heat_transfer_cooling_kwh(0.0, 0.0) == 0.0
    with pytest.raises(ValueError):
        total_heat_transfer_cooling_kwh(0.0, -1.0)


def test_total_heat_gains_heating_equation_104_normal_boundary_and_sign():
    assert total_heat_gains_heating_kwh(30.0, 15.0) == 45.0
    assert total_heat_gains_heating_kwh(0.0, 0.0) == 0.0
    with pytest.raises(ValueError):
        total_heat_gains_heating_kwh(-0.1, 0.0)


def test_total_heat_gains_cooling_equation_105_normal_boundary_and_sign():
    assert total_heat_gains_cooling_kwh(40.0, 20.0) == 60.0
    assert total_heat_gains_cooling_kwh(0.0, 0.0) == 0.0
    with pytest.raises(ValueError):
        total_heat_gains_cooling_kwh(0.0, -0.1)


def test_summarize_monthly_energy_need_core_6_6_4():
    result = summarize_monthly_energy_need_core_6_6_4({
        "q_h_tr_kwh": 80.0,
        "q_h_ve_kwh": 20.0,
        "q_h_int_kwh": 15.0,
        "q_h_sol_kwh": 25.0,
        "gamma_h": 1.0,
        "eta_h_gn": 0.5,
        "q_c_tr_kwh": 40.0,
        "q_c_ve_kwh": 10.0,
        "q_c_int_kwh": 50.0,
        "q_c_sol_kwh": 30.0,
        "gamma_c": 1.0,
        "eta_c_ht": 0.5,
        "a_c_red": 0.8,
        "monthly_heating_needs_kwh": [10.0] * 12,
        "monthly_cooling_needs_kwh": [5.0] * 12,
    })
    assert result["total_heat_transfer_heating_kwh"] == 100.0
    assert result["total_heat_gains_heating_kwh"] == 40.0
    assert result["monthly_heating_need_kwh"] == 80.0
    assert result["total_heat_transfer_cooling_kwh"] == 50.0
    assert result["total_heat_gains_cooling_kwh"] == 80.0
    assert math.isclose(result["monthly_cooling_need_kwh"], 44.0)
    assert result["annual_heating_need_kwh"] == 120.0
    assert result["annual_cooling_need_kwh"] == 60.0
