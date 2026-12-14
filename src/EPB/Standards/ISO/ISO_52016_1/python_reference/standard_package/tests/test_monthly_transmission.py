import math

import pytest

from standard_core.monthly_transmission import (
    element_transmission_to_external_unconditioned_w_k,
    element_transmission_to_internal_unconditioned_w_k,
    element_transmission_to_outdoor_w_k,
    monthly_transmission_coefficient_excluding_ground_w_k,
    monthly_transmission_heat_transfer_cooling_kwh,
    monthly_transmission_heat_transfer_heating_kwh,
    summarize_monthly_transmission_heat_transfer_6_6_5,
    thermal_bridges_heat_transfer_coefficient_w_k,
)


def test_monthly_transmission_heating_equation_106_normal_boundary_and_sign():
    assert monthly_transmission_heat_transfer_heating_kwh(100.0, 20.0, 20.0, 5.0, 10.0, 744.0) == pytest.approx(1264.8)
    assert monthly_transmission_heat_transfer_heating_kwh(0.0, 0.0, 20.0, 5.0, 10.0, 744.0) == pytest.approx(0.0)
    assert monthly_transmission_heat_transfer_heating_kwh(100.0, 0.0, 18.0, 20.0, 10.0, 744.0) == pytest.approx(-148.8)
    with pytest.raises(ValueError):
        monthly_transmission_heat_transfer_heating_kwh(-1.0, 0.0, 20.0, 5.0, 10.0, 744.0)
    with pytest.raises(ValueError):
        monthly_transmission_heat_transfer_heating_kwh(1.0, 0.0, 20.0, 5.0, 10.0, 0.0)


def test_monthly_transmission_cooling_equation_107_normal_boundary_and_sign():
    assert monthly_transmission_heat_transfer_cooling_kwh(80.0, 10.0, 26.0, 30.0, 12.0, 744.0) == pytest.approx(-133.92)
    assert monthly_transmission_heat_transfer_cooling_kwh(0.0, 0.0, 26.0, 30.0, 12.0, 744.0) == pytest.approx(0.0)
    assert monthly_transmission_heat_transfer_cooling_kwh(80.0, 10.0, 26.0, 20.0, 12.0, 744.0) == pytest.approx(461.28)
    with pytest.raises(ValueError):
        monthly_transmission_heat_transfer_cooling_kwh(1.0, -0.1, 26.0, 30.0, 12.0, 744.0)


def test_transmission_coefficient_excluding_ground_equation_108():
    assert monthly_transmission_coefficient_excluding_ground_w_k([10.0, 20.0], 5.0) == pytest.approx(35.0)
    assert monthly_transmission_coefficient_excluding_ground_w_k([], 0.0) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        monthly_transmission_coefficient_excluding_ground_w_k([10.0, -1.0], 0.0)


def test_element_transmission_to_outdoor_equation_109():
    assert element_transmission_to_outdoor_w_k(0.2, 50.0) == pytest.approx(10.0)
    assert element_transmission_to_outdoor_w_k(0.0, 50.0) == pytest.approx(0.0)
    assert element_transmission_to_outdoor_w_k(0.2, 0.0) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        element_transmission_to_outdoor_w_k(-0.2, 50.0)


def test_element_transmission_to_external_unconditioned_equation_110():
    assert element_transmission_to_external_unconditioned_w_k(0.5, 0.4, 20.0) == pytest.approx(4.0)
    assert element_transmission_to_external_unconditioned_w_k(0.0, 0.4, 20.0) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        element_transmission_to_external_unconditioned_w_k(1.1, 0.4, 20.0)


def test_element_transmission_to_internal_unconditioned_equation_111():
    assert element_transmission_to_internal_unconditioned_w_k(0.25, 0.4, 20.0) == pytest.approx(6.0)
    assert element_transmission_to_internal_unconditioned_w_k(1.0, 0.4, 20.0) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        element_transmission_to_internal_unconditioned_w_k(-0.1, 0.4, 20.0)


def test_thermal_bridges_equation_112():
    bridges = [
        {"length_m": 10.0, "linear_thermal_transmittance_w_mk": 0.05},
        {"length_m": 5.0, "linear_thermal_transmittance_w_mk": 0.10},
    ]
    assert thermal_bridges_heat_transfer_coefficient_w_k(bridges) == pytest.approx(1.0)
    assert thermal_bridges_heat_transfer_coefficient_w_k([]) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        thermal_bridges_heat_transfer_coefficient_w_k([{"length_m": 1.0}])
    with pytest.raises(ValueError):
        thermal_bridges_heat_transfer_coefficient_w_k([{"length_m": -1.0, "linear_thermal_transmittance_w_mk": 0.1}])


def test_summarize_monthly_transmission_6_6_5_precheck():
    data = {
        "zone_id": "ZT1",
        "elements": [
            {"element_id": "wall_1", "connection_type": "outdoor", "u_value_w_m2k": 0.2, "area_m2": 50.0},
            {"element_id": "attic_wall", "connection_type": "external_unconditioned", "adjustment_factor_unconditioned_zone": 0.5, "u_value_w_m2k": 0.4, "area_m2": 20.0},
            {"element_id": "internal_buffer", "connection_type": "internal_unconditioned", "adjustment_factor_unconditioned_zone": 0.25, "u_value_w_m2k": 0.4, "area_m2": 20.0},
        ],
        "thermal_bridges": [{"length_m": 10.0, "linear_thermal_transmittance_w_mk": 0.05}],
        "ground_heat_transfer_coefficient_w_k": 5.0,
        "calculation_temperature_heating_c": 20.0,
        "calculation_temperature_cooling_c": 26.0,
        "monthly_external_air_temperature_c": 5.0,
        "annual_external_air_temperature_c": 10.0,
        "duration_h": 744.0,
    }
    result = summarize_monthly_transmission_heat_transfer_6_6_5(data)
    assert result["heating_transmission_coefficient_excluding_ground_w_k"] == pytest.approx(20.5)
    assert result["cooling_transmission_coefficient_excluding_ground_w_k"] == pytest.approx(20.5)
    assert result["thermal_bridge_heat_transfer_w_k"] == pytest.approx(0.5)
    expected_h = (20.5 * (20.0 - 5.0) + 5.0 * (20.0 - 10.0)) * 0.001 * 744.0
    expected_c = (20.5 * (26.0 - 5.0) + 5.0 * (26.0 - 10.0)) * 0.001 * 744.0
    assert result["heating_transmission_heat_transfer_kwh"] == pytest.approx(expected_h)
    assert result["cooling_transmission_heat_transfer_kwh"] == pytest.approx(expected_c)
    assert result["status"].startswith("clause_6_6_5")
