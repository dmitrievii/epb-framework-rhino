from __future__ import annotations

import pytest

from standard_core.hourly_solar_gains import (
    direct_solar_heat_gains_windows_69_w,
    get_hourly_solar_gain_choice_tables,
    get_table_b18_default_view_factors_to_sky,
    get_table_b19_default_sky_air_temperature_differences_k,
    load_hourly_solar_gains_metadata,
    overall_solar_heat_gains_with_unconditioned_zones_68_w,
    overall_solar_heat_gains_without_unconditioned_zones_67_w,
    sky_radiation_heat_flow_density_70_w_m2,
    summarize_hourly_solar_gains_6_5_13,
)


def test_metadata_loads() -> None:
    metadata = load_hourly_solar_gains_metadata()
    assert metadata["clause"] == "6.5.13"
    assert metadata["equations"]["67"]["status"] == "implemented"
    assert metadata["tables"]["table_b18"]["status"] == "implemented_as_data"


def test_equation_67_without_adjacent_unconditioned_zone() -> None:
    assert overall_solar_heat_gains_without_unconditioned_zones_67_w(125.0) == pytest.approx(125.0)


def test_equation_67_rejects_negative_gain() -> None:
    with pytest.raises(ValueError):
        overall_solar_heat_gains_without_unconditioned_zones_67_w(-1.0)


def test_equation_68_with_adjacent_unconditioned_zone() -> None:
    result = overall_solar_heat_gains_with_unconditioned_zones_68_w(
        100.0,
        [{"adjustment_factor_b": 0.4, "distribution_factor": 0.5, "direct_solar_heat_gains_w": 20.0}],
    )
    assert result == pytest.approx(106.0)


def test_equation_68_zero_distribution_boundary() -> None:
    result = overall_solar_heat_gains_with_unconditioned_zones_68_w(
        100.0,
        [{"adjustment_factor_b": 0.4, "distribution_factor": 0.0, "direct_solar_heat_gains_w": 20.0}],
    )
    assert result == pytest.approx(100.0)


def test_equation_68_rejects_invalid_factors() -> None:
    with pytest.raises(ValueError):
        overall_solar_heat_gains_with_unconditioned_zones_68_w(
            100.0,
            [{"adjustment_factor_b": 1.1, "distribution_factor": 0.5, "direct_solar_heat_gains_w": 20.0}],
        )
    with pytest.raises(ValueError):
        overall_solar_heat_gains_with_unconditioned_zones_68_w(
            100.0,
            [{"adjustment_factor_b": 0.4, "distribution_factor": -0.1, "direct_solar_heat_gains_w": 20.0}],
        )
    with pytest.raises(ValueError):
        overall_solar_heat_gains_with_unconditioned_zones_68_w(
            100.0,
            [{"adjustment_factor_b": 0.4, "distribution_factor": 0.5, "direct_solar_heat_gains_w": -20.0}],
        )


def test_equation_69_direct_window_solar_gains() -> None:
    result = direct_solar_heat_gains_windows_69_w(
        [
            {
                "g_value": 0.6,
                "diffuse_irradiance_w_m2": 100.0,
                "direct_irradiance_w_m2": 400.0,
                "obstacle_shading_factor": 0.5,
                "area_m2": 2.0,
                "frame_area_fraction": 0.25,
            },
            {
                "g_value": 0.5,
                "diffuse_irradiance_w_m2": 50.0,
                "direct_irradiance_w_m2": 100.0,
                "obstacle_shading_factor": 1.0,
                "area_m2": 1.0,
                "frame_area_fraction": 0.0,
            },
        ]
    )
    assert result == pytest.approx(345.0)


def test_equation_69_zero_area_boundary() -> None:
    result = direct_solar_heat_gains_windows_69_w(
        [
            {
                "g_value": 0.6,
                "diffuse_irradiance_w_m2": 100.0,
                "direct_irradiance_w_m2": 400.0,
                "obstacle_shading_factor": 0.5,
                "area_m2": 0.0,
                "frame_area_fraction": 0.25,
            }
        ]
    )
    assert result == pytest.approx(0.0)


def test_equation_69_rejects_invalid_fraction() -> None:
    with pytest.raises(ValueError):
        direct_solar_heat_gains_windows_69_w(
            [
                {
                    "g_value": 1.2,
                    "diffuse_irradiance_w_m2": 100.0,
                    "direct_irradiance_w_m2": 400.0,
                    "obstacle_shading_factor": 0.5,
                    "area_m2": 2.0,
                    "frame_area_fraction": 0.25,
                }
            ]
        )
    with pytest.raises(ValueError):
        direct_solar_heat_gains_windows_69_w(
            [
                {
                    "g_value": 0.6,
                    "diffuse_irradiance_w_m2": -100.0,
                    "direct_irradiance_w_m2": 400.0,
                    "obstacle_shading_factor": 0.5,
                    "area_m2": 2.0,
                    "frame_area_fraction": 0.25,
                }
            ]
        )


def test_equation_70_sky_radiation_heat_flow_density() -> None:
    assert sky_radiation_heat_flow_density_70_w_m2(0.5, 5.0, 11.0) == pytest.approx(27.5)


def test_equation_70_zero_view_factor_boundary() -> None:
    assert sky_radiation_heat_flow_density_70_w_m2(0.0, 5.0, 11.0) == pytest.approx(0.0)


def test_equation_70_rejects_invalid_view_factor() -> None:
    with pytest.raises(ValueError):
        sky_radiation_heat_flow_density_70_w_m2(1.1, 5.0, 11.0)
    with pytest.raises(ValueError):
        sky_radiation_heat_flow_density_70_w_m2(0.5, -5.0, 11.0)


def test_get_hourly_solar_gain_choice_tables() -> None:
    tables = get_hourly_solar_gain_choice_tables()
    assert "table_a18" in tables
    assert "table_b19" in tables


def test_table_b18_defaults() -> None:
    defaults = get_table_b18_default_view_factors_to_sky()
    assert defaults["unshaded_horizontal_roof"] == pytest.approx(1.0)
    assert defaults["unshaded_vertical_wall"] == pytest.approx(0.5)


def test_table_b19_defaults() -> None:
    defaults = get_table_b19_default_sky_air_temperature_differences_k()
    assert defaults["sub_polar_areas"] == pytest.approx(9.0)
    assert defaults["tropics"] == pytest.approx(13.0)
    assert defaults["intermediate_zones"] == pytest.approx(11.0)


def test_summarize_without_adjacent_zones() -> None:
    result = summarize_hourly_solar_gains_6_5_13(
        {
            "windows": [
                {
                    "g_value": 0.6,
                    "diffuse_irradiance_w_m2": 100.0,
                    "direct_irradiance_w_m2": 400.0,
                    "obstacle_shading_factor": 0.5,
                    "area_m2": 2.0,
                    "frame_area_fraction": 0.25,
                }
            ]
        }
    )
    assert result["selected_overall_gain_equation"] == "67"
    assert result["direct_solar_heat_gains_conditioned_zone_w"] == pytest.approx(270.0)
    assert result["overall_solar_heat_gains_w"] == pytest.approx(270.0)


def test_summarize_with_adjacent_zones_and_sky_radiation() -> None:
    result = summarize_hourly_solar_gains_6_5_13(
        {
            "direct_solar_heat_gains_conditioned_zone_w": 100.0,
            "adjacent_unconditioned_zone_solar_gains": [
                {"adjustment_factor_b": 0.4, "distribution_factor": 1.0, "direct_solar_heat_gains_w": 60.0}
            ],
            "sky_radiation": {
                "view_factor_to_sky": 0.5,
                "external_radiative_surface_heat_transfer_coefficient_w_m2k": 5.0,
                "sky_air_temperature_difference_k": 11.0,
            },
        }
    )
    assert result["selected_overall_gain_equation"] == "68"
    assert result["overall_solar_heat_gains_w"] == pytest.approx(136.0)
    assert result["sky_radiation_heat_flow_density_w_m2"] == pytest.approx(27.5)


def test_summarize_requires_direct_gain_or_windows() -> None:
    with pytest.raises(ValueError):
        summarize_hourly_solar_gains_6_5_13({})
