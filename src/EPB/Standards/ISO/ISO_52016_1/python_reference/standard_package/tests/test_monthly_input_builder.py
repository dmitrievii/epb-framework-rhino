from __future__ import annotations

import pytest

from standard_core.monthly_input_builder import (
    build_annual_monthly_subresults_from_raw_zone_data,
    build_monthly_subresults_from_raw_zone_data,
)


def _raw_month(month_index: int = 1) -> dict:
    return {
        "zone_id": "ZT1",
        "month_index": month_index,
        "useful_floor_area_m2": 50.0,
        "duration_h": 744.0 if month_index in {1, 3, 5, 7, 8, 10, 12} else 720.0,
        "climate": {
            "monthly_external_air_temperature_c": 5.0,
            "annual_external_air_temperature_c": 10.0,
        },
        "calculation_temperatures": {
            "heating_c": 20.0,
            "cooling_c": 26.0,
        },
        "monthly_transmission_raw": {
            "ground_heat_transfer_coefficient_w_k": 5.0,
            "elements": [
                {
                    "element_id": "wall_1",
                    "connection_type": "outdoor",
                    "u_value_w_m2k": 0.5,
                    "area_m2": 100.0,
                }
            ],
            "thermal_bridges": [
                {
                    "length_m": 10.0,
                    "linear_thermal_transmittance_w_mk": 0.05,
                }
            ],
        },
        "monthly_ventilation_raw": {
            "method": "method_a",
            "air_density_kg_m3": 1.204,
            "specific_heat_air_j_kgk": 1006.0,
            "heating_airflow_elements": [
                {
                    "airflow_rate_m3_s": 0.05,
                    "supply_temperature_c": 5.0,
                    "dynamics_correction_factor": 1.0,
                }
            ],
            "cooling_airflow_elements": [
                {
                    "airflow_rate_m3_s": 0.05,
                    "supply_temperature_c": 26.0,
                    "dynamics_correction_factor": 1.0,
                }
            ],
        },
        "monthly_internal_gains_raw": {
            "specific_gains_heating_kwh_m2": {
                "occupants": 1.0,
                "appliances": 1.0,
                "lighting": 0.5,
                "hot_water": 0.0,
                "hvac": 0.0,
                "processes": 0.0,
            },
            "specific_gains_cooling_kwh_m2": {
                "occupants": 1.0,
                "appliances": 1.0,
                "lighting": 0.5,
                "hot_water": 0.0,
                "hvac": 0.0,
                "processes": 0.0,
            },
        },
        "monthly_solar_gains_raw": {
            "window_elements": [
                {
                    "effective_total_solar_energy_transmittance": 0.55,
                    "window_area_m2": 10.0,
                    "frame_area_fraction": 0.2,
                    "external_obstacle_shading_reduction_factor": 0.9,
                    "solar_irradiation_kwh_m2": 40.0,
                    "sky_radiation_heat_flow_kwh": 0.0,
                }
            ],
            "opaque_elements": [],
        },
        "monthly_heat_capacity_raw": {
            "method": "simple",
            "construction_class": "medium",
        },
        "control_parameters": {
            "a_h_0": 1.0,
            "tau_h_0_h": 15.0,
            "a_c_0": 1.0,
            "tau_c_0_h": 15.0,
            "heating_ground_heat_transfer_adjusted_w_k": 5.0,
            "cooling_ground_heat_transfer_adjusted_w_k": 5.0,
            "intermittent_cooling_reduction_factor": 1.0,
        },
    }


def test_monthly_raw_zone_input_builder_creates_subresults_and_integrated_precheck():
    result = build_monthly_subresults_from_raw_zone_data(_raw_month(1))
    assert result["status"] == "monthly_raw_zone_input_builder_completed_no_full_standard_model"
    assert result["zone_id"] == "ZT1"
    assert result["month_index"] == 1
    sub = result["subresults"]
    assert sub["monthly_transmission_heat_transfer"]["heating_transmission_coefficient_excluding_ground_w_k"] > 0
    assert sub["monthly_ventilation_heat_transfer"]["heating_ventilation_heat_transfer_coefficient_w_k"] > 0
    assert sub["monthly_internal_heat_gains"]["overall_internal_heat_gains_heating_kwh"] == 125.0
    assert sub["monthly_internal_effective_heat_capacity"]["internal_effective_heat_capacity_j_k"] == 8_250_000.0
    assert result["monthly_integrated_precheck"]["energy_needs"]["monthly_heating_need_kwh"] >= 0


def test_monthly_raw_zone_input_builder_requires_explicit_raw_blocks():
    raw = _raw_month(1)
    raw.pop("monthly_transmission_raw")
    with pytest.raises(ValueError, match="monthly_transmission_raw"):
        build_monthly_subresults_from_raw_zone_data(raw)


def test_annual_raw_zone_input_builder_runs_twelve_months():
    months = [_raw_month(i) for i in range(1, 13)]
    result = build_annual_monthly_subresults_from_raw_zone_data({"months": months})
    assert result["status"] == "annual_monthly_raw_zone_input_builder_completed_no_full_standard_model"
    assert result["months_checked"] == 12
    assert result["monthly_annual_precheck"]["months_checked"] == 12
    assert len(result["monthly_annual_precheck"]["monthly_heating_needs_kwh"]) == 12
    assert result["monthly_annual_precheck"]["annual_energy_needs"]["annual_heating_need_kwh"] >= 0
