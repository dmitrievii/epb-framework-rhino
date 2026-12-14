import math
import pytest

from standard_core.conduction import conduction_flux_density_w_m2, transient_heat_conduction_residual_w_m3
from standard_core.convection import (
    surface_convective_flux_w_m2,
    unventilated_air_layer_flux_w_m2,
    ventilated_air_layer_to_zone_heat_flow_w,
    ventilated_layer_surface_heat_flows_w,
)
from standard_core.heat_gains import radiative_internal_gain_density_w_m2, radiative_load_density_w_m2
from standard_core.radiation import (
    air_layer_longwave_flux_w_m2,
    external_longwave_coefficient_w_m2k,
    external_longwave_flux_w_m2,
    internal_longwave_flux_w_m2,
    sky_longwave_correction_w_m2,
    solve_internal_radiosities_w_m2,
)
from standard_core.solar import (
    diffuse_solar_entering_zone_w,
    direct_solar_entering_zone_w,
    external_opaque_shortwave_flux_w_m2,
    internal_opaque_shortwave_flux_w_m2,
    solar_to_air_heat_flow_w,
    sunlit_factor,
    transparent_element_shortwave_flux_w_m2,
)
from standard_core.temperatures import mean_radiant_temperature_c, operative_temperature_c
from standard_core.thermal_bridges import thermal_bridge_heat_flow_w, thermal_bridge_heat_transfer_w_k
from standard_core.ventilation import latent_ventilation_heat_flow_w, sensible_ventilation_heat_flow_w


def test_operative_temperature_normal_boundary_and_validation():
    assert operative_temperature_c(0.5, 20.0, 22.0) == pytest.approx(21.0)
    assert operative_temperature_c(1.0, 20.0, 22.0) == pytest.approx(20.0)
    assert operative_temperature_c(0.0, 20.0, 22.0) == pytest.approx(22.0)
    with pytest.raises(ValueError):
        operative_temperature_c(1.1, 20.0, 22.0)


def test_mean_radiant_temperature_normal_boundary_and_validation():
    assert mean_radiant_temperature_c([20.0, 24.0], [3.0, 1.0]) == pytest.approx(21.0)
    assert mean_radiant_temperature_c([18.0, 30.0], [0.0, 2.0]) == pytest.approx(30.0)
    with pytest.raises(ValueError):
        mean_radiant_temperature_c([20.0], [0.0])


def test_radiative_density_functions():
    assert radiative_internal_gain_density_w_m2(100.0, 50.0) == pytest.approx(2.0)
    assert radiative_internal_gain_density_w_m2(0.0, 50.0) == pytest.approx(0.0)
    assert radiative_load_density_w_m2(-50.0, 25.0) == pytest.approx(-2.0)
    with pytest.raises(ValueError):
        radiative_load_density_w_m2(10.0, 0.0)


def test_conduction_flux_sign_and_boundary():
    assert conduction_flux_density_w_m2(0.04, -10.0) == pytest.approx(0.4)
    assert conduction_flux_density_w_m2(0.04, 0.0) == pytest.approx(0.0)
    assert conduction_flux_density_w_m2(0.04, 10.0) == pytest.approx(-0.4)
    with pytest.raises(ValueError):
        conduction_flux_density_w_m2(-0.1, 1.0)


def test_transient_conduction_residual():
    assert transient_heat_conduction_residual_w_m3(1.0, 2.0, 0.0, 0.0, 5.0, 10.0, 100.0, 0.007) == pytest.approx(0.0)
    assert transient_heat_conduction_residual_w_m3(1.0, 0.0, 0.0, 0.0, 0.0, 10.0, 100.0, 0.0) == pytest.approx(0.0)
    assert transient_heat_conduction_residual_w_m3(1.0, 1.0, 0.0, 0.0, 0.0, 10.0, 100.0, 0.0) > 0.0
    with pytest.raises(ValueError):
        transient_heat_conduction_residual_w_m3(1.0, 0, 0, 0, 0, 0, 100, 0)


def test_surface_convective_flux_sign_and_boundary():
    assert surface_convective_flux_w_m2(3.0, 22.0, 20.0) == pytest.approx(6.0)
    assert surface_convective_flux_w_m2(3.0, 20.0, 20.0) == pytest.approx(0.0)
    assert surface_convective_flux_w_m2(3.0, 18.0, 20.0) == pytest.approx(-6.0)
    with pytest.raises(ValueError):
        surface_convective_flux_w_m2(-1.0, 22.0, 20.0)


def test_unventilated_air_layer_flux():
    assert unventilated_air_layer_flux_w_m2(2.0, 3.0) == pytest.approx(6.0)
    assert unventilated_air_layer_flux_w_m2(2.0, 0.0) == pytest.approx(0.0)
    assert unventilated_air_layer_flux_w_m2(2.0, -3.0) == pytest.approx(-6.0)
    with pytest.raises(ValueError):
        unventilated_air_layer_flux_w_m2(-1.0, 3.0)


def test_ventilated_air_layer_to_zone_heat_flow():
    assert ventilated_air_layer_to_zone_heat_flow_w(0.1, 1000.0, 25.0, 20.0) == pytest.approx(500.0)
    assert ventilated_air_layer_to_zone_heat_flow_w(0.0, 1000.0, 25.0, 20.0) == pytest.approx(0.0)
    assert ventilated_air_layer_to_zone_heat_flow_w(0.1, 1000.0, 15.0, 20.0) == pytest.approx(-500.0)
    with pytest.raises(ValueError):
        ventilated_air_layer_to_zone_heat_flow_w(0.1, 0.0, 25.0, 20.0)


def test_ventilated_layer_surface_heat_flows():
    assert ventilated_layer_surface_heat_flows_w(2.0, 10.0, 23.0, 19.0, 20.0) == pytest.approx((60.0, -20.0))
    assert ventilated_layer_surface_heat_flows_w(2.0, 0.0, 23.0, 19.0, 20.0) == pytest.approx((0.0, 0.0))
    with pytest.raises(ValueError):
        ventilated_layer_surface_heat_flows_w(2.0, -1.0, 23.0, 19.0, 20.0)


def test_thermal_bridge_coefficient_and_heat_flow():
    h_tb = thermal_bridge_heat_transfer_w_k([2.0, 3.0], [0.1, 0.2], [0.05])
    assert h_tb == pytest.approx(0.85)
    assert thermal_bridge_heat_transfer_w_k([], [], []) == pytest.approx(0.0)
    assert thermal_bridge_heat_flow_w(10.0, 21.0, 1.0) == pytest.approx(200.0)
    assert thermal_bridge_heat_flow_w(10.0, 1.0, 21.0) == pytest.approx(-200.0)
    with pytest.raises(ValueError):
        thermal_bridge_heat_transfer_w_k([1.0], [0.1, 0.2])


def test_sunlit_factor_and_shortwave_fluxes():
    assert sunlit_factor(2.0, 4.0) == pytest.approx(0.5)
    assert sunlit_factor(0.0, 4.0) == pytest.approx(0.0)
    assert external_opaque_shortwave_flux_w_m2(0.6, 0.5, 800.0, 100.0) == pytest.approx(300.0)
    assert transparent_element_shortwave_flux_w_m2(0.2, 0.5, 800.0, 100.0) == pytest.approx(100.0)
    with pytest.raises(ValueError):
        sunlit_factor(5.0, 4.0)


def test_zone_solar_heat_flows():
    assert direct_solar_entering_zone_w([800.0], [0.5], [2.0]) == pytest.approx(800.0)
    assert diffuse_solar_entering_zone_w([100.0], [0.6], [2.0]) == pytest.approx(120.0)
    assert solar_to_air_heat_flow_w(0.1, 0.2, 800.0, 200.0) == pytest.approx(80.0)
    assert internal_opaque_shortwave_flux_w_m2(0.25, 0.1, 0.2, 800.0, 200.0, 10.0) == pytest.approx(18.0)
    with pytest.raises(ValueError):
        direct_solar_entering_zone_w([800.0], [1.2], [2.0])


def test_external_longwave_coefficient_and_fluxes():
    assert external_longwave_coefficient_w_m2k(0.93, 283.0, 283.0) == pytest.approx(4.7806, rel=1e-3)
    assert sky_longwave_correction_w_m2(1.0, 0.93, 283.0, 273.0) == pytest.approx(44.4, rel=5e-2)
    assert external_longwave_flux_w_m2(5.0, 20.0, 10.0, 2.0) == pytest.approx(-52.0)
    with pytest.raises(ValueError):
        external_longwave_coefficient_w_m2k(1.2, 283.0, 283.0)


def test_internal_longwave_flux_and_radiosity_solver():
    radiosities = solve_internal_radiosities_w_m2([[0.0, 1.0], [1.0, 0.0]], [0.0, 0.0], [1.0, 1.0], [300.0, 300.0])
    expected = 5.670e-8 * 300.0 ** 4
    assert radiosities == pytest.approx([expected, expected])
    assert internal_longwave_flux_w_m2([0.0, 1.0], [400.0, 300.0], 400.0) == pytest.approx(-100.0)
    with pytest.raises(ValueError):
        solve_internal_radiosities_w_m2([[0.0]], [0.0, 0.0], [1.0], [300.0])


def test_air_layer_longwave_flux():
    assert air_layer_longwave_flux_w_m2(3.0, -2.0) == pytest.approx(-6.0)
    assert air_layer_longwave_flux_w_m2(3.0, 0.0) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        air_layer_longwave_flux_w_m2(-1.0, 2.0)


def test_ventilation_heat_flows():
    assert sensible_ventilation_heat_flow_w(1000.0, 1.2, 0.1, 15.0, 20.0) == pytest.approx(-600.0)
    assert sensible_ventilation_heat_flow_w(1000.0, 1.2, 0.0, 15.0, 20.0) == pytest.approx(0.0)
    assert latent_ventilation_heat_flow_w(2466000.0, 1.2, 0.1, 0.008, 0.010) == pytest.approx(-591.84)
    assert latent_ventilation_heat_flow_w(2466000.0, 1.2, 0.1, 0.010, 0.008) == pytest.approx(591.84)
    with pytest.raises(ValueError):
        sensible_ventilation_heat_flow_w(1000.0, 1.2, -0.1, 15.0, 20.0)
