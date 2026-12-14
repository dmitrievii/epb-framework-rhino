from __future__ import annotations

import math

import pytest

from standard_core.annex_e_windows import (
    conservative_sunspace_monthly_solar_gains_kwh,
    corrected_g_value_non_scattering,
    corrected_g_value_scattering_or_blinds,
    gain_overestimation_reduction_factor_external_unconditioned_multiple,
    gain_overestimation_reduction_factor_external_unconditioned_single,
    gain_overestimation_reduction_factor_internal_unconditioned,
    get_annex_e_choice_and_default_tables,
    get_table_b42_default_frame_fraction,
    get_table_b43_default_g_value_parameters,
    hourly_solar_gain_unconditioned_zone_w,
    monthly_solar_gain_unconditioned_zone_kwh,
    solar_reduction_factor_external_partition,
    summarize_annex_e_windows_and_special_elements_start,
    window_frame_area_fraction,
    window_glazed_area_from_frame_fraction_m2,
)


def test_window_frame_area_fraction_equation_e1():
    assert window_frame_area_fraction(7.5, 10.0) == pytest.approx(0.25)
    assert window_frame_area_fraction(10.0, 10.0) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        window_frame_area_fraction(11.0, 10.0)
    with pytest.raises(ValueError):
        window_frame_area_fraction(1.0, 0.0)


def test_window_glazed_area_from_frame_fraction_equation_e2():
    assert window_glazed_area_from_frame_fraction_m2(0.25, 10.0) == pytest.approx(7.5)
    assert window_glazed_area_from_frame_fraction_m2(1.0, 10.0) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        window_glazed_area_from_frame_fraction_m2(1.2, 10.0)
    with pytest.raises(ValueError):
        window_glazed_area_from_frame_fraction_m2(0.2, -1.0)


def test_corrected_g_value_non_scattering_equation_e3():
    assert corrected_g_value_non_scattering(0.9, 0.75) == pytest.approx(0.675)
    assert corrected_g_value_non_scattering(0.0, 0.75) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        corrected_g_value_non_scattering(1.1, 0.75)


def test_corrected_g_value_scattering_or_blinds_equation_e4():
    assert corrected_g_value_scattering_or_blinds(0.75, 0.45, 0.30) == pytest.approx(0.4125)
    assert corrected_g_value_scattering_or_blinds(0.0, 0.45, 0.30) == pytest.approx(0.30)
    assert corrected_g_value_scattering_or_blinds(1.0, 0.45, 0.30) == pytest.approx(0.45)
    with pytest.raises(ValueError):
        corrected_g_value_scattering_or_blinds(-0.1, 0.45, 0.30)


def test_solar_reduction_factor_external_partition_equations_e5_e7():
    assert solar_reduction_factor_external_partition(0.6, 0.25) == pytest.approx(0.45)
    assert solar_reduction_factor_external_partition(0.6, 1.0) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        solar_reduction_factor_external_partition(0.6, 1.5)


def test_hourly_solar_gain_unconditioned_zone_equation_e6():
    surfaces = [
        {
            "solar_absorption_coefficient": 0.6,
            "area_m2": 20.0,
            "diffuse_solar_irradiance_w_m2": 100.0,
            "direct_solar_irradiance_w_m2": 200.0,
            "external_obstacle_shading_reduction_factor": 0.8,
        }
    ]
    assert hourly_solar_gain_unconditioned_zone_w(0.5, surfaces) == pytest.approx(1560.0)
    assert hourly_solar_gain_unconditioned_zone_w(0.0, surfaces) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        hourly_solar_gain_unconditioned_zone_w(0.5, [{"area_m2": 1.0}])


def test_monthly_solar_gain_unconditioned_zone_equation_e8():
    surfaces = [
        {"solar_absorption_coefficient": 0.6, "area_m2": 20.0, "solar_irradiation_kwh_m2": 100.0},
        {"solar_absorption_coefficient": 0.4, "area_m2": 10.0, "solar_irradiation_kwh_m2": 50.0},
    ]
    assert monthly_solar_gain_unconditioned_zone_kwh(0.5, 0.8, surfaces) == pytest.approx(560.0)
    assert monthly_solar_gain_unconditioned_zone_kwh(0.0, 0.8, surfaces) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        monthly_solar_gain_unconditioned_zone_kwh(0.5, 1.2, surfaces)


def test_gain_overestimation_reduction_factor_single_equation_e9():
    value = gain_overestimation_reduction_factor_external_unconditioned_single(
        adjustment_factor=0.5,
        heat_transfer_conditioned_to_unconditioned_w_k=10.0,
        heating_setpoint_temperature_c=20.0,
        external_air_temperature_c=0.0,
        duration_h=744.0,
        internal_gains_kwh=50.0,
        solar_gains_kwh=50.0,
    )
    assert value == pytest.approx(0.744)
    with pytest.raises(ValueError):
        gain_overestimation_reduction_factor_external_unconditioned_single(0.5, 10.0, 20.0, 0.0, 744.0, 0.0, 0.0)


def test_gain_overestimation_reduction_factor_multiple_equation_e10():
    value = gain_overestimation_reduction_factor_external_unconditioned_multiple(
        adjustment_factor=0.5,
        adjacent_zone_terms=[
            {"heat_transfer_conditioned_to_unconditioned_w_k": 10.0, "heating_setpoint_temperature_c": 20.0},
            {"heat_transfer_conditioned_to_unconditioned_w_k": 5.0, "heating_setpoint_temperature_c": 15.0},
        ],
        external_air_temperature_c=0.0,
        duration_h=744.0,
        internal_gains_kwh=100.0,
        solar_gains_kwh=100.0,
    )
    assert value == pytest.approx(0.5115)
    with pytest.raises(ValueError):
        gain_overestimation_reduction_factor_external_unconditioned_multiple(0.5, [], 0.0, 744.0, 1.0, 1.0)


def test_internal_unconditioned_gain_reduction_factor_equation_e11():
    assert gain_overestimation_reduction_factor_internal_unconditioned() == pytest.approx(1.0)


def test_conservative_sunspace_approximation_procedure_e34():
    result = conservative_sunspace_monthly_solar_gains_kwh()
    assert result["heating_additional_solar_gain_kwh"] == pytest.approx(0.0)
    assert result["cooling_additional_solar_gain_kwh"] == pytest.approx(0.0)
    assert "conservative" in result["status"]


def test_annex_e_choice_table_metadata_and_defaults():
    tables = get_annex_e_choice_and_default_tables()
    assert tables["table_b42"]["fixed_frame_fraction"] == pytest.approx(0.25)
    assert get_table_b42_default_frame_fraction() == pytest.approx(0.25)
    b43 = get_table_b43_default_g_value_parameters()
    assert b43["correction_factor_fw"] == pytest.approx(0.90)
    assert b43["weighting_factor_ag"] == pytest.approx(0.75)
    assert b43["representative_altitude_angle_deg"] == pytest.approx(45.0)
    assert b43["normal_incidence_g_values"]["single_glazing"] == pytest.approx(0.85)
    assert b43["normal_incidence_g_values"]["triple_glazing_two_selective_low_e"] == pytest.approx(0.5)


def test_summarize_annex_e_windows_and_special_elements_start():
    data = {
        "window_area_method_a": {"glazed_area_m2": 7.5, "window_area_m2": 10.0},
        "window_area_method_b": {"use_table_b42_default_frame_fraction": True, "window_area_m2": 10.0},
        "g_value_non_scattering": {"use_table_b43_default_correction_factor": True, "normal_incidence_g_value": 0.75},
        "g_value_scattering_or_blinds": {"use_table_b43_default_weighting_factor": True, "altitude_g_value": 0.45, "diffuse_g_value": 0.30},
        "solar_reduction_factor_external_partition": {"effective_g_value": 0.6, "frame_area_fraction": 0.25},
        "hourly_unconditioned_zone_solar_gain": {
            "reduction_factor": 0.5,
            "opaque_surfaces": [{
                "solar_absorption_coefficient": 0.6,
                "area_m2": 20.0,
                "diffuse_solar_irradiance_w_m2": 100.0,
                "direct_solar_irradiance_w_m2": 200.0,
                "external_obstacle_shading_reduction_factor": 0.8,
            }],
        },
        "monthly_unconditioned_zone_solar_gain": {
            "reduction_factor": 0.5,
            "external_obstacle_shading_reduction_factor": 0.8,
            "opaque_surfaces": [{"solar_absorption_coefficient": 0.6, "area_m2": 20.0, "solar_irradiation_kwh_m2": 100.0}],
        },
        "gain_overestimation_single": {
            "adjustment_factor": 0.5,
            "heat_transfer_conditioned_to_unconditioned_w_k": 10.0,
            "heating_setpoint_temperature_c": 20.0,
            "external_air_temperature_c": 0.0,
            "duration_h": 744.0,
            "internal_gains_kwh": 50.0,
            "solar_gains_kwh": 50.0,
        },
        "include_internal_unconditioned_gain_reduction_factor": True,
        "include_conservative_sunspace_approximation": True,
    }
    summary = summarize_annex_e_windows_and_special_elements_start(data)
    assert summary["window_area_method_a"]["frame_area_fraction"] == pytest.approx(0.25)
    assert summary["window_area_method_b"]["glazed_area_m2"] == pytest.approx(7.5)
    assert summary["g_value_non_scattering"]["corrected_g_value"] == pytest.approx(0.675)
    assert summary["g_value_scattering_or_blinds"]["corrected_g_value"] == pytest.approx(0.4125)
    assert summary["solar_reduction_factor_external_partition"]["reduction_factor"] == pytest.approx(0.45)
    assert summary["hourly_unconditioned_zone_solar_gain"]["solar_gain_w"] == pytest.approx(1560.0)
    assert summary["monthly_unconditioned_zone_solar_gain"]["solar_gain_kwh"] == pytest.approx(480.0)
    assert summary["gain_overestimation_single"]["reduction_factor"] == pytest.approx(0.744)
    assert summary["gain_overestimation_internal_unconditioned"]["reduction_factor"] == pytest.approx(1.0)
    assert summary["conservative_sunspace_approximation"]["heating_additional_solar_gain_kwh"] == pytest.approx(0.0)
