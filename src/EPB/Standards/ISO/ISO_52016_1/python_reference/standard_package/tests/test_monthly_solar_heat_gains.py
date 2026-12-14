from __future__ import annotations

import math

import pytest

from standard_core.monthly_solar_heat_gains import (
    direct_solar_heat_gains_kwh,
    get_monthly_solar_gain_choice_tables,
    get_table_b29_default_solar_absorption_coefficients,
    get_table_b30_default_sky_view_factors,
    get_table_b31_default_sky_temperature_differences_k,
    opaque_solar_heat_gain_kwh,
    overall_solar_heat_gains_with_unconditioned_zones_kwh,
    overall_solar_heat_gains_without_unconditioned_zones_kwh,
    sky_radiation_heat_flow_kwh,
    summarize_monthly_solar_heat_gains_6_6_8,
    window_solar_heat_gain_kwh,
)


def test_annex_a_b_solar_gain_choice_tables_are_exposed():
    tables = get_monthly_solar_gain_choice_tables()
    assert "table_a29_solar_absorption_template" in tables
    assert "table_b29_solar_absorption_defaults" in tables
    assert "table_a30_sky_view_factor_template" in tables
    assert "table_b30_sky_view_factor_defaults" in tables
    assert "table_a31_sky_temperature_difference_template" in tables
    assert "table_b31_sky_temperature_difference_defaults_k" in tables


def test_table_b29_defaults():
    data = get_table_b29_default_solar_absorption_coefficients()
    assert data["differentiation_in_solar_absorption_coefficient"] is False
    assert data["default_category"] == 2
    assert math.isclose(data["default_alpha_sol"], 0.6)


def test_table_b30_defaults():
    data = get_table_b30_default_sky_view_factors()
    assert data == {"unshaded_horizontal_roof": 1.0, "unshaded_vertical_wall": 0.5}


def test_table_b31_defaults():
    data = get_table_b31_default_sky_temperature_differences_k()
    assert data["sub_polar_areas"] == 9.0
    assert data["tropics"] == 13.0
    assert data["intermediate_zones"] == 11.0


def test_overall_solar_gains_equation_120_allows_positive_zero_and_negative():
    assert overall_solar_heat_gains_without_unconditioned_zones_kwh(12.0) == 12.0
    assert overall_solar_heat_gains_without_unconditioned_zones_kwh(0.0) == 0.0
    assert overall_solar_heat_gains_without_unconditioned_zones_kwh(-2.0) == -2.0


def test_overall_solar_gains_equation_121_unconditioned_terms():
    result = overall_solar_heat_gains_with_unconditioned_zones_kwh(
        100.0,
        [{
            "adjustment_factor_unconditioned_zone": 0.2,
            "distribution_factor": 0.5,
            "max_gain_reduction_factor": 0.8,
            "direct_solar_heat_gains_unconditioned_zone_kwh": 50.0,
        }],
    )
    assert math.isclose(result, 116.0)
    with pytest.raises(ValueError):
        overall_solar_heat_gains_with_unconditioned_zones_kwh(0.0, [{"adjustment_factor_unconditioned_zone": 1.2}])


def test_direct_solar_heat_gains_equation_122():
    assert direct_solar_heat_gains_kwh([10.0, 5.0], [2.0, -1.0]) == 16.0
    assert direct_solar_heat_gains_kwh([], []) == 0.0
    with pytest.raises(ValueError):
        direct_solar_heat_gains_kwh("not-a-list", [])  # type: ignore[arg-type]


def test_window_solar_heat_gain_equation_123_normal_zero_and_sign():
    assert math.isclose(window_solar_heat_gain_kwh(0.6, 10.0, 0.2, 0.75, 100.0, 5.0), 355.0)
    assert window_solar_heat_gain_kwh(0.0, 10.0, 0.2, 0.75, 100.0, 0.0) == 0.0
    assert window_solar_heat_gain_kwh(0.6, 10.0, 0.2, 0.75, 0.0, 5.0) == -5.0
    with pytest.raises(ValueError):
        window_solar_heat_gain_kwh(1.2, 10.0, 0.2, 0.75, 100.0, 0.0)


def test_opaque_solar_heat_gain_equation_124_normal_zero_and_sign():
    assert math.isclose(opaque_solar_heat_gain_kwh(0.6, 0.04, 0.2, 50.0, 0.8, 100.0, 1.0), 18.2)
    assert opaque_solar_heat_gain_kwh(0.6, 0.04, 0.0, 50.0, 0.8, 100.0, 0.0) == 0.0
    assert opaque_solar_heat_gain_kwh(0.6, 0.04, 0.2, 50.0, 0.8, 0.0, 1.0) == -1.0
    with pytest.raises(ValueError):
        opaque_solar_heat_gain_kwh(-0.1, 0.04, 0.2, 50.0, 0.8, 100.0, 1.0)


def test_sky_radiation_heat_flow_equation_125_normal_zero_and_sign():
    result = sky_radiation_heat_flow_kwh(0.5, 0.04, 0.2, 50.0, 5.0, 11.0, 744.0)
    assert math.isclose(result, 8.184, rel_tol=1e-12)
    assert sky_radiation_heat_flow_kwh(0.5, 0.04, 0.2, 50.0, 5.0, 11.0, 0.0) == 0.0
    assert sky_radiation_heat_flow_kwh(0.5, 0.04, 0.2, 50.0, 5.0, -11.0, 744.0) < 0.0
    with pytest.raises(ValueError):
        sky_radiation_heat_flow_kwh(1.1, 0.04, 0.2, 50.0, 5.0, 11.0, 744.0)


def test_summarize_monthly_solar_heat_gains_6_6_8():
    result = summarize_monthly_solar_heat_gains_6_6_8({
        "zone_id": "ZT1",
        "window_elements": [{
            "effective_total_solar_energy_transmittance": 0.6,
            "window_area_m2": 10.0,
            "frame_area_fraction": 0.2,
            "external_obstacle_shading_reduction_factor": 0.75,
            "solar_irradiation_kwh_m2": 100.0,
            "sky_radiation_heat_flow_kwh": 5.0,
        }],
        "opaque_elements": [{
            "solar_absorption_coefficient": 0.6,
            "external_surface_heat_resistance_m2k_w": 0.04,
            "thermal_transmittance_w_m2k": 0.2,
            "projected_area_m2": 50.0,
            "external_obstacle_shading_reduction_factor": 0.8,
            "solar_irradiation_kwh_m2": 100.0,
            "sky_radiation_heat_flow_kwh": 1.0,
        }],
        "adjacent_unconditioned_zone_solar_gain_terms_heating": [{
            "adjustment_factor_unconditioned_zone": 0.5,
            "distribution_factor": 1.0,
            "max_gain_reduction_factor": 0.8,
            "direct_solar_heat_gains_unconditioned_zone_kwh": 20.0,
        }],
        "adjacent_unconditioned_zone_solar_gain_terms_cooling": [],
        "sky_radiation_example": {
            "sky_view_factor": 0.5,
            "external_surface_heat_resistance_m2k_w": 0.04,
            "thermal_transmittance_w_m2k": 0.2,
            "projected_area_m2": 50.0,
            "external_longwave_radiative_heat_transfer_coefficient_w_m2k": 5.0,
            "sky_air_temperature_difference_k": 11.0,
            "duration_h": 744.0,
        },
    })
    assert result["status"] == "clause_6_6_8_monthly_solar_heat_gains_precheck_completed"
    assert math.isclose(result["window_solar_heat_gains_kwh"][0], 355.0)
    assert math.isclose(result["opaque_solar_heat_gains_kwh"][0], 18.2)
    assert math.isclose(result["direct_solar_heat_gains_kwh"], 373.2)
    assert math.isclose(result["overall_solar_heat_gains_heating_kwh"], 381.2)
    assert math.isclose(result["overall_solar_heat_gains_cooling_kwh"], 373.2)
    assert math.isclose(result["sky_radiation_example_kwh"], 8.184)
