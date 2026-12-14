import math

import pytest

from standard_core.performance import (
    energy_need_difference,
    relative_difference_percent,
    temperature_exceedance_difference,
    temperature_exceedance_kh,
    weighted_mean_daylight_transmittance,
    weighted_mean_property,
    weighted_mean_solar_transmittance,
    weighted_mean_thermal_transmittance,
)


def test_relative_difference_percent_normal_case():
    assert relative_difference_percent(90.0, 100.0) == -10.0
    assert relative_difference_percent(125.0, 100.0) == 25.0


def test_relative_difference_percent_rejects_zero_reference():
    with pytest.raises(ValueError):
        relative_difference_percent(0.0, 0.0)


def test_energy_need_difference_normal_case():
    result = energy_need_difference(80.0, 100.0)
    assert result == {
        "absolute_difference_kwh_m2a": -20.0,
        "relative_difference_percent": -20.0,
    }


def test_energy_need_difference_zero_boundary():
    result = energy_need_difference(0.0, 50.0)
    assert result["absolute_difference_kwh_m2a"] == -50.0
    assert result["relative_difference_percent"] == -100.0


def test_energy_need_difference_rejects_negative_and_zero_reference():
    with pytest.raises(ValueError):
        energy_need_difference(-1.0, 50.0)
    with pytest.raises(ValueError):
        energy_need_difference(1.0, 0.0)


def test_temperature_exceedance_kh_low_and_high_normal_cases():
    temperatures_c = [19.0, 20.0, 26.0, 27.0]
    occupied = [True, True, True, False]
    assert temperature_exceedance_kh(temperatures_c, occupied, 20.0, "below") == 1.0
    assert temperature_exceedance_kh(temperatures_c, occupied, 25.0, "above") == 1.0


def test_temperature_exceedance_kh_zero_boundary():
    assert temperature_exceedance_kh([20.0, 25.0], [True, True], 20.0, "below") == 0.0
    assert temperature_exceedance_kh([24.0, 25.0], [True, True], 25.0, "above") == 0.0
    assert temperature_exceedance_kh([10.0], [False], 20.0, "below") == 0.0


def test_temperature_exceedance_kh_rejects_invalid_inputs():
    with pytest.raises(ValueError):
        temperature_exceedance_kh([], [], 20.0, "below")
    with pytest.raises(ValueError):
        temperature_exceedance_kh([19.0], [True, False], 20.0, "below")
    with pytest.raises(ValueError):
        temperature_exceedance_kh([19.0], [True], 20.0, "invalid")
    with pytest.raises(ValueError):
        temperature_exceedance_kh([19.0], [True], 20.0, "below", time_step_h=0.0)


def test_temperature_exceedance_difference_normal_case():
    result = temperature_exceedance_difference(5.0, 10.0)
    assert result == {
        "absolute_difference_kh": -5.0,
        "relative_difference_percent": -50.0,
    }


def test_temperature_exceedance_difference_rejects_negative_and_zero_reference():
    with pytest.raises(ValueError):
        temperature_exceedance_difference(-1.0, 10.0)
    with pytest.raises(ValueError):
        temperature_exceedance_difference(0.0, 0.0)


def test_weighted_mean_property_normal_case():
    assert weighted_mean_property([1.0, 3.0], [1.0, 3.0]) == 2.5


def test_weighted_mean_property_zero_weight_boundary():
    assert weighted_mean_property([1.0, 3.0], [0.0, 3.0]) == 3.0


def test_weighted_mean_property_rejects_invalid_weights():
    with pytest.raises(ValueError):
        weighted_mean_property([1.0], [-1.0])
    with pytest.raises(ValueError):
        weighted_mean_property([1.0], [0.0])
    with pytest.raises(ValueError):
        weighted_mean_property([1.0, 2.0], [1.0])


def test_weighted_mean_thermal_transmittance_wrapper():
    assert weighted_mean_thermal_transmittance([1.0, 2.0], [10.0, 30.0]) == 1.75
    with pytest.raises(ValueError):
        weighted_mean_thermal_transmittance([-1.0], [1.0])


def test_weighted_mean_solar_transmittance_wrapper():
    assert math.isclose(weighted_mean_solar_transmittance([0.2, 0.6], [100.0, 300.0]), 0.5)
    with pytest.raises(ValueError):
        weighted_mean_solar_transmittance([1.2], [100.0])


def test_weighted_mean_daylight_transmittance_wrapper():
    assert math.isclose(weighted_mean_daylight_transmittance([0.3, 0.7], [1000.0, 3000.0]), 0.6)
    with pytest.raises(ValueError):
        weighted_mean_daylight_transmittance([-0.1], [1000.0])
