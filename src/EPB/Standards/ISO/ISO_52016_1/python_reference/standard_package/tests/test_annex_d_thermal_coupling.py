from __future__ import annotations

import pytest

from standard_core.annex_d_thermal_coupling import (
    actual_mean_temperature_iteration_status,
    initial_actual_mean_temperatures_from_setpoints_c,
    monthly_interzone_coupling_terms_kwh,
    monthly_interzone_transmission_heat_transfer_kwh,
    monthly_interzone_ventilation_heat_transfer_kwh,
    ventilation_heat_transfer_coefficient_w_k,
)


def test_ventilation_heat_transfer_coefficient_normal_boundary_and_sign():
    assert ventilation_heat_transfer_coefficient_w_k(1.204, 1006.0, 0.01) == pytest.approx(12.11224)
    assert ventilation_heat_transfer_coefficient_w_k(1.204, 1006.0, 0.0) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        ventilation_heat_transfer_coefficient_w_k(1.204, 1006.0, -0.01)
    with pytest.raises(ValueError):
        ventilation_heat_transfer_coefficient_w_k(0.0, 1006.0, 0.01)


def test_monthly_interzone_transmission_normal_boundary_and_sign():
    assert monthly_interzone_transmission_heat_transfer_kwh(30.0, 20.0, 18.0, 744.0) == pytest.approx(44.64)
    assert monthly_interzone_transmission_heat_transfer_kwh(0.0, 20.0, 18.0, 744.0) == pytest.approx(0.0)
    assert monthly_interzone_transmission_heat_transfer_kwh(30.0, 18.0, 20.0, 744.0) == pytest.approx(-44.64)
    with pytest.raises(ValueError):
        monthly_interzone_transmission_heat_transfer_kwh(-1.0, 20.0, 18.0, 744.0)
    with pytest.raises(ValueError):
        monthly_interzone_transmission_heat_transfer_kwh(1.0, 20.0, 18.0, 0.0)


def test_monthly_interzone_ventilation_normal_boundary_and_sign():
    h_ve = 1.204 * 1006.0 * 0.01
    assert monthly_interzone_ventilation_heat_transfer_kwh(h_ve, 20.0, 18.0, 744.0) == pytest.approx(18.02301312)
    assert monthly_interzone_ventilation_heat_transfer_kwh(0.0, 20.0, 18.0, 744.0) == pytest.approx(0.0)
    assert monthly_interzone_ventilation_heat_transfer_kwh(h_ve, 18.0, 20.0, 744.0) == pytest.approx(-18.02301312)
    with pytest.raises(ValueError):
        monthly_interzone_ventilation_heat_transfer_kwh(-0.1, 20.0, 18.0, 744.0)


def test_monthly_interzone_coupling_terms_bundle():
    result = monthly_interzone_coupling_terms_kwh(
        source_zone_id="Z1",
        adjacent_zone_id="Z2",
        transmission_heat_transfer_w_k=30.0,
        net_air_flow_z_to_y_m3_s=0.01,
        net_air_flow_y_to_z_m3_s=0.005,
        air_density_kg_m3=1.204,
        specific_heat_air_j_kgk=1006.0,
        source_zone_setpoint_temperature_c=20.0,
        adjacent_zone_actual_mean_temperature_c=18.0,
        duration_h=744.0,
    )
    assert result.source_zone_id == "Z1"
    assert result.adjacent_zone_id == "Z2"
    assert result.ventilation_heat_transfer_z_to_y_w_k == pytest.approx(12.11224)
    assert result.ventilation_heat_transfer_y_to_z_w_k == pytest.approx(6.05612)
    assert result.transmission_heat_transfer_kwh == pytest.approx(44.64)
    assert result.ventilation_heat_transfer_z_to_y_kwh == pytest.approx(18.02301312)
    assert result.ventilation_heat_transfer_y_to_z_kwh == pytest.approx(-9.01150656)
    with pytest.raises(ValueError):
        monthly_interzone_coupling_terms_kwh("Z1", "Z1", 30.0, 0.01, 0.0, 1.204, 1006.0, 20.0, 18.0, 744.0)


def test_initial_actual_mean_temperatures_from_setpoints():
    assert initial_actual_mean_temperatures_from_setpoints_c({"Z1": 20.0, "Z2": 18.5}) == {"Z1": 20.0, "Z2": 18.5}
    with pytest.raises(ValueError):
        initial_actual_mean_temperatures_from_setpoints_c({})
    with pytest.raises(ValueError):
        initial_actual_mean_temperatures_from_setpoints_c({"": 20.0})


def test_actual_mean_temperature_iteration_status_converged_and_not_converged():
    converged = actual_mean_temperature_iteration_status({"Z1": 20.0, "Z2": 18.0}, {"Z1": 20.1, "Z2": 18.2}, 0.3)
    assert converged["converged"] is True
    assert converged["maximum_absolute_difference_c"] == pytest.approx(0.2)
    assert converged["zones_requiring_iteration"] == []

    not_converged = actual_mean_temperature_iteration_status({"Z1": 20.0, "Z2": 18.0}, {"Z1": 20.4, "Z2": 18.2}, 0.3)
    assert not_converged["converged"] is False
    assert not_converged["zones_requiring_iteration"] == ["Z1"]

    with pytest.raises(ValueError):
        actual_mean_temperature_iteration_status({"Z1": 20.0}, {"Z2": 20.0}, 0.3)
    with pytest.raises(ValueError):
        actual_mean_temperature_iteration_status({"Z1": 20.0}, {"Z1": 20.0}, 0.0)
