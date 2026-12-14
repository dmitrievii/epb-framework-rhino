from __future__ import annotations

import pytest

from standard_core.hourly_load_control import (
    get_hourly_load_control_metadata,
    insufficient_power_load_control_result,
    mean_radiant_temperature_c,
    operative_temperature_c,
    select_required_operative_setpoint_c,
    split_combined_load_to_heating_cooling_w,
    sufficient_power_load_control_result,
    summarize_hourly_load_control_6_5_5_start,
    unrestricted_load_to_setpoint_w,
    upper_trial_load_w,
)


def test_select_required_operative_setpoint_equation_25():
    cooling = select_required_operative_setpoint_c(28.0, 20.0, 26.0)
    assert cooling == {"equation_25_applies": True, "mode": "cooling", "operative_setpoint_c": 26.0}
    heating = select_required_operative_setpoint_c(18.0, 20.0, 26.0)
    assert heating["mode"] == "heating"
    inside = select_required_operative_setpoint_c(22.0, 20.0, 26.0)
    assert inside["equation_25_applies"] is False
    with pytest.raises(ValueError):
        select_required_operative_setpoint_c(22.0, 27.0, 26.0)


def test_upper_trial_load_equation_26():
    assert upper_trial_load_w("heating", 50.0, available_power_w=1200.0) == pytest.approx(1200.0)
    assert upper_trial_load_w("cooling", 50.0, available_power_w=-1500.0) == pytest.approx(-1500.0)
    assert upper_trial_load_w("heating", 50.0, fallback_specific_load_w_m2=10.0) == pytest.approx(500.0)
    assert upper_trial_load_w("cooling", 50.0, fallback_specific_load_w_m2=10.0) == pytest.approx(-500.0)
    with pytest.raises(ValueError):
        upper_trial_load_w("cooling", 50.0, available_power_w=1500.0)


def test_unrestricted_load_equation_27():
    assert unrestricted_load_to_setpoint_w(-1500.0, 26.0, 28.0, 25.0) == pytest.approx(-1000.0)
    assert unrestricted_load_to_setpoint_w(2000.0, 20.0, 18.0, 22.0) == pytest.approx(1000.0)
    with pytest.raises(ValueError):
        unrestricted_load_to_setpoint_w(1000.0, 20.0, 18.0, 18.0)


def test_sufficient_power_result_equations_28_29():
    result = sufficient_power_load_control_result(-1000.0, 2000.0, -1500.0, 26.0)
    assert result["equation_28_applies"] is True
    assert result["combined_heating_cooling_load_w"] == pytest.approx(-1000.0)
    assert result["actual_operative_temperature_c"] == pytest.approx(26.0)
    outside = sufficient_power_load_control_result(-1800.0, 2000.0, -1500.0, 26.0)
    assert outside["equation_28_applies"] is False
    with pytest.raises(ValueError):
        sufficient_power_load_control_result(-1000.0, 2000.0, 1500.0, 26.0)


def test_insufficient_power_result_equations_30_31_32():
    cooling = insufficient_power_load_control_result(-2000.0, 2000.0, -1500.0, 25.0)
    assert cooling["mode"] == "cooling"
    assert cooling["combined_heating_cooling_load_w"] == pytest.approx(-1500.0)
    assert cooling["actual_operative_temperature_c"] == pytest.approx(25.0)
    heating = insufficient_power_load_control_result(3000.0, 2000.0, -1500.0, 19.0)
    assert heating["combined_heating_cooling_load_w"] == pytest.approx(2000.0)
    with pytest.raises(ValueError):
        insufficient_power_load_control_result(0.0, 2000.0, -1500.0, 20.0)


def test_split_combined_load_equations_33_34():
    assert split_combined_load_to_heating_cooling_w(700.0) == {"heating_load_w": 700.0, "cooling_load_w": 0.0}
    assert split_combined_load_to_heating_cooling_w(-600.0) == {"heating_load_w": 0.0, "cooling_load_w": 600.0}
    assert split_combined_load_to_heating_cooling_w(0.0) == {"heating_load_w": 0.0, "cooling_load_w": 0.0}


def test_operative_temperature_equation_35():
    assert operative_temperature_c(20.0, 22.0) == pytest.approx(21.0)


def test_mean_radiant_temperature_equation_36():
    assert mean_radiant_temperature_c([20.0, 24.0], [1.0, 3.0]) == pytest.approx(23.0)
    with pytest.raises(ValueError):
        mean_radiant_temperature_c([], [])
    with pytest.raises(ValueError):
        mean_radiant_temperature_c([20.0], [0.0])


def test_summarize_hourly_load_control_sufficient_cooling_branch():
    result = summarize_hourly_load_control_6_5_5_start({
        "free_floating_operative_temperature_c": 28.0,
        "heating_setpoint_c": 20.0,
        "cooling_setpoint_c": 26.0,
        "useful_floor_area_m2": 50.0,
        "available_heating_power_w": 2000.0,
        "available_cooling_power_w": -1500.0,
        "upper_trial_operative_temperature_c": 25.0,
        "internal_air_temperature_c": 21.0,
        "mean_radiant_temperature_c": 23.0,
        "surface_temperatures_c": [20.0, 24.0],
        "element_areas_m2": [1.0, 3.0],
    })
    assert result["branch"] == "sufficient_power"
    assert result["combined_heating_cooling_load_w"] == pytest.approx(-1000.0)
    assert result["load_split"]["cooling_load_w"] == pytest.approx(1000.0)
    assert result["operative_temperature_check_c"] == pytest.approx(22.0)
    assert result["mean_radiant_temperature_check_c"] == pytest.approx(23.0)


def test_summarize_hourly_load_control_insufficient_heating_branch():
    result = summarize_hourly_load_control_6_5_5_start({
        "free_floating_operative_temperature_c": 18.0,
        "heating_setpoint_c": 20.0,
        "cooling_setpoint_c": 26.0,
        "useful_floor_area_m2": 50.0,
        "available_heating_power_w": 800.0,
        "available_cooling_power_w": -1500.0,
        "upper_trial_operative_temperature_c": 19.0,
    })
    assert result["branch"] == "insufficient_power"
    assert result["load_split"]["heating_load_w"] == pytest.approx(800.0)
    assert result["actual_operative_temperature_c"] == pytest.approx(19.0)


def test_get_hourly_load_control_metadata():
    metadata = get_hourly_load_control_metadata()
    assert "ISO52016_EQ_25" in metadata["implemented_equations"]
    assert metadata["limitations"]["full_hourly_matrix_solver"] == "not_implemented"
