import pytest

from standard_core.balances import (
    air_layer_surface_balance_residual_w_m2,
    external_surface_balance_residual_w_m2,
    internal_surface_balance_residual_w_m2,
    sensible_air_balance_residual_w,
    solid_layer_interface_balance_residual_w_m2,
    zone_moisture_balance_residual_kg_s,
)
from standard_core.systems import solve_global_thermal_system_c


def test_sensible_air_balance_residual():
    derivative = 20.0 / (1000.0 * 1.2 * 10.0)
    assert sensible_air_balance_residual_w([10.0], [2.0], 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 1000.0, 1.2, 10.0, derivative) == pytest.approx(0.0)
    assert sensible_air_balance_residual_w([10.0], [0.0], 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 1000.0, 1.2, 10.0, 0.0) == pytest.approx(0.0)
    assert sensible_air_balance_residual_w([10.0], [2.0], 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 1000.0, 1.2, 10.0, 0.0) > 0.0
    with pytest.raises(ValueError):
        sensible_air_balance_residual_w([10.0], [2.0, 1.0], 0, 0, 0, 0, 0, 0, 1000, 1.2, 10, 0)


def test_surface_balance_residuals():
    assert internal_surface_balance_residual_w_m2(1.0, 2.0, -1.0, -2.0, 0.0, 0.0) == pytest.approx(0.0)
    assert solid_layer_interface_balance_residual_w_m2(3.0, -1.0, -2.0) == pytest.approx(0.0)
    assert air_layer_surface_balance_residual_w_m2(1.0, 2.0, -1.0, -2.0) == pytest.approx(0.0)
    assert external_surface_balance_residual_w_m2(1.0, 2.0, -1.0, -2.0) == pytest.approx(0.0)
    assert external_surface_balance_residual_w_m2(1.0, 2.0, 3.0, 4.0) > 0.0


def test_zone_moisture_balance_residual():
    assert zone_moisture_balance_residual_kg_s(1.2, 0.1, 0.010, 0.008, 0.0, 0.0, 0.0, 10.0, 0.00024/12.0) == pytest.approx(0.0)
    assert zone_moisture_balance_residual_kg_s(1.2, 0.0, 0.010, 0.008, 0.0, 0.0, 0.0, 10.0, 0.0) == pytest.approx(0.0)
    assert zone_moisture_balance_residual_kg_s(1.2, 0.1, 0.010, 0.008, 0.0, 0.0, 0.0, 10.0, 0.0) > 0.0
    with pytest.raises(ValueError):
        zone_moisture_balance_residual_kg_s(1.2, -0.1, 0.010, 0.008, 0, 0, 0, 10, 0)


def test_solve_global_thermal_system():
    assert solve_global_thermal_system_c([[2.0, 0.0], [0.0, 4.0]], [10.0, 12.0]) == pytest.approx([5.0, 3.0])
    assert solve_global_thermal_system_c([[1.0]], [0.0]) == pytest.approx([0.0])
    with pytest.raises(ValueError):
        solve_global_thermal_system_c([[0.0]], [1.0])
