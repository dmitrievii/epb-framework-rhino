from __future__ import annotations

import math
import pytest

from standard_core.hourly_method import (
    carry_forward_hourly_temperature_state_c,
    design_dehumidification_moisture_load_kg_s,
    design_humidification_moisture_load_kg_s,
    design_latent_dehumidification_load_w,
    design_latent_humidification_load_w,
    design_subsystem_load_w,
    design_supply_air_moisture_content_delta_kg_kg,
    design_zone_cooling_load_w,
    design_zone_heating_load_w,
    free_floating_within_setpoints_result,
    get_hourly_method_scaffold_metadata,
    hourly_energy_need_annual_kwh,
    hourly_latent_energy_need_month_kwh,
    hourly_node_count,
    hourly_sensible_energy_need_month_kwh,
    summarize_hourly_method_scaffold_6_5,
)


def test_hourly_node_count_procedure():
    result = hourly_node_count(2, 3)
    assert result["opaque_element_nodes"] == 10
    assert result["window_and_door_nodes"] == 6
    assert result["total_element_nodes"] == 16
    assert hourly_node_count(0, 0)["total_element_nodes"] == 0
    with pytest.raises(ValueError):
        hourly_node_count(-1, 0)


def test_hourly_sensible_energy_need_month_equation_9():
    assert hourly_sensible_energy_need_month_kwh([1000.0, 500.0]) == pytest.approx(1.5)
    assert hourly_sensible_energy_need_month_kwh([1000.0], time_interval_h=0.5) == pytest.approx(0.5)
    assert hourly_sensible_energy_need_month_kwh([0.0]) == 0.0
    with pytest.raises(ValueError):
        hourly_sensible_energy_need_month_kwh([-1.0])
    with pytest.raises(ValueError):
        hourly_sensible_energy_need_month_kwh([1.0], time_interval_h=0.0)


def test_hourly_latent_energy_need_month_equation_11():
    assert hourly_latent_energy_need_month_kwh([100.0, 200.0]) == pytest.approx(0.3)
    assert hourly_latent_energy_need_month_kwh([0.0]) == 0.0
    with pytest.raises(ValueError):
        hourly_latent_energy_need_month_kwh([])


def test_hourly_energy_need_annual_equations_10_and_12():
    assert hourly_energy_need_annual_kwh([1.0] * 12) == pytest.approx(12.0)
    assert hourly_energy_need_annual_kwh([0.0] * 12) == 0.0
    with pytest.raises(ValueError):
        hourly_energy_need_annual_kwh([1.0] * 11)
    with pytest.raises(ValueError):
        hourly_energy_need_annual_kwh([1.0] * 11 + [-1.0])


def test_design_zone_heating_and_cooling_loads_equations_13_and_15():
    assert design_zone_heating_load_w([0.0, 750.0, 500.0]) == pytest.approx(750.0)
    assert design_zone_cooling_load_w([0.0, 600.0, 900.0]) == pytest.approx(900.0)
    assert design_zone_heating_load_w([0.0]) == 0.0
    with pytest.raises(ValueError):
        design_zone_cooling_load_w([])
    with pytest.raises(ValueError):
        design_zone_heating_load_w([100.0, -1.0])


def test_design_subsystem_load_equations_14_and_16():
    assert design_subsystem_load_w({"ZT1": [100.0, 200.0], "ZT2": [200.0, 50.0]}) == pytest.approx(300.0)
    assert design_subsystem_load_w({"ZT1": [0.0, 0.0]}) == 0.0
    with pytest.raises(ValueError):
        design_subsystem_load_w({})
    with pytest.raises(ValueError):
        design_subsystem_load_w({"ZT1": [100.0], "ZT2": [100.0, 200.0]})
    with pytest.raises(ValueError):
        design_subsystem_load_w({"ZT1": [-100.0]})


def test_design_moisture_and_latent_loads_equations_17_to_20():
    assert design_humidification_moisture_load_kg_s([0.001, 0.002]) == pytest.approx(0.002)
    assert design_dehumidification_moisture_load_kg_s([0.001, 0.003]) == pytest.approx(0.003)
    assert design_latent_humidification_load_w([100.0, 250.0]) == pytest.approx(250.0)
    assert design_latent_dehumidification_load_w([100.0, 300.0]) == pytest.approx(300.0)
    assert design_humidification_moisture_load_kg_s([0.0]) == 0.0
    with pytest.raises(ValueError):
        design_latent_humidification_load_w([-1.0])


def test_design_supply_air_moisture_delta_equations_21_and_22():
    assert design_supply_air_moisture_content_delta_kg_kg(0.002, 1.2, 0.5) == pytest.approx(0.0033333333333333335)
    assert design_supply_air_moisture_content_delta_kg_kg(0.0, 1.2, 0.5) == 0.0
    with pytest.raises(ValueError):
        design_supply_air_moisture_content_delta_kg_kg(-0.001, 1.2, 0.5)
    with pytest.raises(ValueError):
        design_supply_air_moisture_content_delta_kg_kg(0.001, 0.0, 0.5)
    with pytest.raises(ValueError):
        design_supply_air_moisture_content_delta_kg_kg(0.001, 1.2, 0.0)


def test_carry_forward_temperature_state_equation_23():
    result = carry_forward_hourly_temperature_state_c(20.0, {"wall_1_node_1": 18.0})
    assert result["previous_internal_air_temperature_c"] == pytest.approx(20.0)
    assert result["previous_element_node_temperatures_c"]["wall_1_node_1"] == pytest.approx(18.0)
    assert carry_forward_hourly_temperature_state_c(-5.0, {})["previous_internal_air_temperature_c"] == pytest.approx(-5.0)
    with pytest.raises(ValueError):
        carry_forward_hourly_temperature_state_c(20.0, {"": 18.0})


def test_free_floating_within_setpoints_equation_24():
    result = free_floating_within_setpoints_result(22.0, 20.0, 26.0)
    assert result["equation_24_applies"] is True
    assert result["heating_or_cooling_load_w"] == 0.0
    assert result["actual_operative_temperature_c"] == 22.0
    outside = free_floating_within_setpoints_result(28.0, 20.0, 26.0)
    assert outside["equation_24_applies"] is False
    assert math.isnan(outside["heating_or_cooling_load_w"])
    with pytest.raises(ValueError):
        free_floating_within_setpoints_result(22.0, 27.0, 26.0)


def test_get_hourly_method_scaffold_metadata():
    metadata = get_hourly_method_scaffold_metadata()
    assert "implemented_equations" in metadata
    assert "ISO52016_EQ_9" in metadata["implemented_equations"]
    assert metadata["limitations"]["full_hourly_matrix_solver"] == "not_implemented"


def test_summarize_hourly_method_scaffold():
    result = summarize_hourly_method_scaffold_6_5({
        "number_opaque_elements": 1,
        "number_windows_and_doors": 1,
        "sensible_hourly_loads_w": [1000.0, 500.0],
        "latent_hourly_loads_w": [100.0, 200.0],
        "monthly_sensible_needs_kwh": [1.0] * 12,
        "hourly_heating_loads_w": [0.0, 750.0, 500.0],
        "hourly_cooling_loads_w": [0.0, 600.0, 900.0],
        "subsystem_hourly_heating_loads_w_by_zone": {"ZT1": [100.0, 200.0], "ZT2": [200.0, 50.0]},
        "hourly_humidification_moisture_loads_kg_s": [0.001, 0.002],
        "hourly_latent_humidification_loads_w": [100.0, 250.0],
        "design_moisture_load_kg_s": 0.002,
        "air_density_kg_m3": 1.2,
        "mechanical_air_volume_flow_m3_s": 0.5,
        "internal_air_temperature_c": 20.0,
        "element_node_temperatures_c": {"wall_1_node_1": 18.0},
        "free_floating_operative_temperature_c": 22.0,
        "heating_setpoint_c": 20.0,
        "cooling_setpoint_c": 26.0,
    })
    assert result["node_count"]["total_element_nodes"] == 7
    assert result["monthly_sensible_energy_need_kwh"] == pytest.approx(1.5)
    assert result["monthly_latent_energy_need_kwh"] == pytest.approx(0.3)
    assert result["annual_sensible_energy_need_kwh"] == pytest.approx(12.0)
    assert result["design_zone_heating_load_w"] == pytest.approx(750.0)
    assert result["design_zone_cooling_load_w"] == pytest.approx(900.0)
    assert result["design_subsystem_heating_load_w"] == pytest.approx(300.0)
    assert result["design_humidification_moisture_load_kg_s"] == pytest.approx(0.002)
    assert result["design_latent_humidification_load_w"] == pytest.approx(250.0)
    assert result["design_supply_air_moisture_content_delta_kg_kg"] == pytest.approx(0.0033333333333333335)
    assert result["free_floating_setpoint_branch"]["equation_24_applies"] is True
