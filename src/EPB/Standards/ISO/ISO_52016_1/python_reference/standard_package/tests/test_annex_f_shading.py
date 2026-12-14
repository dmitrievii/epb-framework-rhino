from __future__ import annotations

import pytest

from standard_core.annex_f_shading import (
    aggregate_direct_shading_reduction_factor,
    detailed_obstacle_shadow_height_hourly_m,
    detailed_obstacle_shadow_height_monthly_sector_m,
    detailed_overhang_shadow_height_hourly_m,
    detailed_overhang_shadow_height_monthly_sector_m,
    direct_shading_factor_from_view_field,
    get_annex_f_choice_and_default_tables,
    get_table_b26_default_skyline_segments,
    get_table_b46_default_overhang_correlation_coefficients,
    get_table_b47_default_side_fin_correlation_coefficients,
    get_table_b48_default_monthly_obstacle_parameters,
    hourly_obstacle_shading_reduction_factor_method1,
    is_surface_outside_solar_beam_view,
    monthly_obstacle_shading_reduction_factor_method1,
    monthly_simple_overhang_shadow_height_m,
    monthly_simple_side_fins_shadow_width_m,
    monthly_weighted_shadow_height_m,
    simple_left_fin_shadow_width_hourly_m,
    simple_overhang_shadow_height_hourly_m,
    simple_right_fin_shadow_width_hourly_m,
    summarize_annex_f_solar_shading_reduction_factors_start,
    table_f1_side_fin_shadow_width_split_m,
)


def test_hourly_obstacle_shading_reduction_factor_method1_equation_f1():
    assert hourly_obstacle_shading_reduction_factor_method1(0.5, 600.0, 200.0) == pytest.approx(0.625)
    assert hourly_obstacle_shading_reduction_factor_method1(0.5, 0.0, 200.0) == pytest.approx(1.0)
    assert hourly_obstacle_shading_reduction_factor_method1(0.5, 0.0, 0.0) == pytest.approx(1.0)
    with pytest.raises(ValueError):
        hourly_obstacle_shading_reduction_factor_method1(1.2, 600.0, 200.0)
    with pytest.raises(ValueError):
        hourly_obstacle_shading_reduction_factor_method1(0.5, -1.0, 200.0)


def test_monthly_obstacle_shading_reduction_factor_method1_equation_f2():
    assert monthly_obstacle_shading_reduction_factor_method1(0.5, 0.8) == pytest.approx(0.6)
    assert monthly_obstacle_shading_reduction_factor_method1(0.5, 0.0) == pytest.approx(1.0)
    assert monthly_obstacle_shading_reduction_factor_method1(0.5, 1.0) == pytest.approx(0.5)
    with pytest.raises(ValueError):
        monthly_obstacle_shading_reduction_factor_method1(-0.1, 0.8)
    with pytest.raises(ValueError):
        monthly_obstacle_shading_reduction_factor_method1(0.5, 1.1)


def test_surface_view_field_and_equation_f3_factor():
    assert is_surface_outside_solar_beam_view(0.0, 120.0, 90.0, 30.0) is True
    assert direct_shading_factor_from_view_field(0.0, 120.0, 90.0, 30.0) == pytest.approx(0.0)
    assert is_surface_outside_solar_beam_view(0.0, 30.0, 90.0, 30.0) is False
    assert direct_shading_factor_from_view_field(0.0, 30.0, 90.0, 30.0) == pytest.approx(1.0)


def test_simple_overhang_shadow_height_hourly_equation_f4():
    assert simple_overhang_shadow_height_hourly_m(1.0, 0.2, 45.0, 0.0, 0.0) == pytest.approx(0.8)
    assert simple_overhang_shadow_height_hourly_m(0.1, 1.0, 10.0, 0.0, 0.0) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        simple_overhang_shadow_height_hourly_m(-1.0, 0.2, 45.0, 0.0, 0.0)


def test_simple_side_fin_shadow_widths_hourly_equations_f5_f6():
    assert simple_right_fin_shadow_width_hourly_m(1.0, 0.1, -45.0, 0.0) == pytest.approx(0.9)
    assert simple_right_fin_shadow_width_hourly_m(1.0, 0.1, 45.0, 0.0) == pytest.approx(0.0)
    assert simple_left_fin_shadow_width_hourly_m(1.0, 0.1, 45.0, 0.0) == pytest.approx(0.9)
    assert simple_left_fin_shadow_width_hourly_m(1.0, 0.1, -45.0, 0.0) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        simple_left_fin_shadow_width_hourly_m(1.0, -0.1, 45.0, 0.0)


def test_detailed_obstacle_and_overhang_shadow_heights_hourly_equations_f10_f11():
    assert detailed_obstacle_shadow_height_hourly_m(10.0, 2.0, 5.0, 45.0) == pytest.approx(3.0)
    assert detailed_obstacle_shadow_height_hourly_m(3.0, 2.0, 5.0, 45.0) == pytest.approx(0.0)
    assert detailed_overhang_shadow_height_hourly_m(2.0, 2.0, 5.0, 1.0, 45.0) == pytest.approx(0.0)
    assert detailed_overhang_shadow_height_hourly_m(3.0, 2.0, 4.0, 2.0, 45.0) == pytest.approx(3.0)
    with pytest.raises(ValueError):
        detailed_obstacle_shadow_height_hourly_m(10.0, -2.0, 5.0, 45.0)


def test_monthly_weighted_and_sector_shadow_heights_equations_f12_to_f15():
    assert detailed_obstacle_shadow_height_monthly_sector_m(10.0, 2.0, 5.0, 45.0) == pytest.approx(3.0)
    assert detailed_overhang_shadow_height_monthly_sector_m(3.0, 2.0, 4.0, 2.0, 45.0) == pytest.approx(3.0)
    terms = [
        {"weight": 0.25, "shadow_height_m": 1.0},
        {"weight": 0.25, "shadow_height_m": 2.0},
        {"weight": 0.25, "shadow_height_m": 3.0},
        {"weight": 0.25, "shadow_height_m": 4.0},
    ]
    assert monthly_weighted_shadow_height_m(terms) == pytest.approx(2.5)
    with pytest.raises(ValueError):
        monthly_weighted_shadow_height_m([])


def test_aggregate_direct_shading_reduction_factor_equations_f16_to_f22():
    result = aggregate_direct_shading_reduction_factor(
        shaded_surface_height_m=2.0,
        shaded_surface_width_m=3.0,
        obstacle_shadow_heights_m=[0.5, 0.25],
        overhang_shadow_heights_m=[0.25],
        right_fin_shadow_widths_m=[0.5],
        left_fin_shadow_widths_m=[0.25],
    )
    assert result["aggregate_obstacle_shadow_height_m"] == pytest.approx(0.5)
    assert result["aggregate_overhang_shadow_height_m"] == pytest.approx(0.25)
    assert result["remaining_sunlit_height_m"] == pytest.approx(1.25)
    assert result["remaining_sunlit_width_m"] == pytest.approx(2.25)
    assert result["direct_shading_reduction_factor"] == pytest.approx(0.46875)
    assert aggregate_direct_shading_reduction_factor(2.0, 3.0, [10.0], [10.0], [10.0], [10.0])["direct_shading_reduction_factor"] == pytest.approx(0.0)
    with pytest.raises(ValueError):
        aggregate_direct_shading_reduction_factor(0.0, 3.0)


def test_annex_f_metadata_and_b48_lookup():
    tables = get_annex_f_choice_and_default_tables()
    assert tables["table_b25"]["default_method"] == "Method 1 - direct radiation"
    assert tables["table_b45"]["include_distant_objects_in_document"] is True
    assert get_table_b26_default_skyline_segments()["maximum_number_of_segments"] == 15
    south_summer = get_table_b48_default_monthly_obstacle_parameters("summer_june_september", "S")
    assert south_summer["direct_solar_fraction"] == pytest.approx(0.50)
    assert south_summer["weights"] == pytest.approx([0.30, 0.20, 0.21, 0.29])
    with pytest.raises(KeyError):
        get_table_b48_default_monthly_obstacle_parameters("summer_june_september", "BAD")


def test_summarize_annex_f_solar_shading_reduction_factors_start():
    data = {
        "hourly_method1_factor": {
            "direct_shading_reduction_factor": 0.5,
            "direct_solar_irradiance_w_m2": 600.0,
            "diffuse_solar_irradiance_w_m2": 200.0,
        },
        "monthly_method1_factor": {"direct_shading_reduction_factor": 0.5, "direct_solar_fraction": 0.8},
        "view_field_check": {
            "surface_orientation_deg": 0.0,
            "solar_azimuth_deg": 30.0,
            "surface_tilt_deg": 90.0,
            "solar_altitude_deg": 30.0,
        },
        "simple_hourly_geometry": {
            "surface_orientation_deg": 0.0,
            "solar_azimuth_deg": -45.0,
            "solar_altitude_deg": 45.0,
            "overhang": {"overhang_depth_m": 1.0, "vertical_distance_to_overhang_m": 0.2},
            "right_fin": {"fin_depth_m": 1.0, "horizontal_distance_to_fin_m": 0.1},
            "left_fin": {"fin_depth_m": 1.0, "horizontal_distance_to_fin_m": 0.1},
        },
        "detailed_hourly_geometry": {
            "shaded_surface_height_m": 3.0,
            "shaded_surface_base_height_m": 2.0,
            "solar_altitude_deg": 45.0,
            "obstacle": {"obstacle_height_m": 10.0, "horizontal_distance_to_obstacle_m": 5.0},
            "overhang": {"overhang_lowest_height_m": 4.0, "horizontal_distance_to_overhang_m": 2.0},
        },
        "aggregate_direct_factor": {
            "shaded_surface_height_m": 2.0,
            "shaded_surface_width_m": 3.0,
            "obstacle_shadow_heights_m": [0.5],
            "overhang_shadow_heights_m": [0.25],
            "right_fin_shadow_widths_m": [0.5],
            "left_fin_shadow_widths_m": [0.25],
        },
        "table_b48_lookup": {"period": "summer_june_september", "orientation": "S"},
        "include_metadata": True,
    }
    summary = summarize_annex_f_solar_shading_reduction_factors_start(data)
    assert summary["hourly_method1_factor"]["shading_reduction_factor"] == pytest.approx(0.625)
    assert summary["monthly_method1_factor"]["shading_reduction_factor"] == pytest.approx(0.6)
    assert summary["view_field_check"]["direct_shading_factor"] == pytest.approx(1.0)
    assert summary["simple_hourly_geometry"]["overhang_shadow_height_m"] == pytest.approx(1.214213562373095)
    assert summary["simple_hourly_geometry"]["right_fin_shadow_width_m"] == pytest.approx(0.9)
    assert summary["simple_hourly_geometry"]["left_fin_shadow_width_m"] == pytest.approx(0.0)
    assert summary["detailed_hourly_geometry"]["obstacle_shadow_height_m"] == pytest.approx(3.0)
    assert summary["detailed_hourly_geometry"]["overhang_shadow_height_m"] == pytest.approx(3.0)
    assert summary["aggregate_direct_factor"]["direct_shading_reduction_factor"] == pytest.approx(0.46875)
    assert summary["table_b48_lookup"]["direct_solar_fraction"] == pytest.approx(0.50)
    assert summary["metadata"]["table_b26"]["maximum_number_of_segments"] == 15


def test_monthly_simple_overhang_shadow_height_equation_f7():
    coeffs = get_table_b46_default_overhang_correlation_coefficients("S")
    result = monthly_simple_overhang_shadow_height_m(
        shaded_surface_height_m=2.0,
        overhang_depth_m=1.0,
        vertical_distance_to_overhang_m=0.5,
        latitude_deg=48.0,
        solar_declination_deg=23.0,
        south_hemisphere_correction_factor=1,
        coefficient_a1=coeffs["A1"],
        coefficient_b1=coeffs["B1"],
        coefficient_a2=coeffs["A2"],
        coefficient_b2=coeffs["B2"],
    )
    assert result == pytest.approx(1.61425)
    assert monthly_simple_overhang_shadow_height_m(2.0, 0.0, 0.5, 48.0, 23.0, 1, **{
        "coefficient_a1": coeffs["A1"], "coefficient_b1": coeffs["B1"], "coefficient_a2": coeffs["A2"], "coefficient_b2": coeffs["B2"]
    }) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        monthly_simple_overhang_shadow_height_m(0.0, 1.0, 0.5, 48.0, 23.0, 1, -3.023, 0.045, 1.285, -0.006)


def test_monthly_simple_side_fins_shadow_width_equations_f8_f9():
    coeffs = get_table_b47_default_side_fin_correlation_coefficients("S")
    result = monthly_simple_side_fins_shadow_width_m(
        shaded_surface_width_m=2.0,
        side_fins_depth_m=1.0,
        side_fins_horizontal_distance_m=0.4,
        latitude_deg=48.0,
        solar_declination_deg=23.0,
        south_hemisphere_correction_factor=1,
        coefficient_a1=coeffs["A1"],
        coefficient_b1=coeffs["B1"],
        coefficient_a2=coeffs["A2"],
        coefficient_b2=coeffs["B2"],
    )
    assert result == pytest.approx(0.743)
    assert monthly_simple_side_fins_shadow_width_m(2.0, 0.0, 0.4, 48.0, 23.0, 1, -1.175, 0.012, 0.860, -0.008) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        monthly_simple_side_fins_shadow_width_m(2.0, 1.0, 0.4, 48.0, 23.0, 0, -1.175, 0.012, 0.860, -0.008)


def test_table_b46_b47_and_f1_lookups():
    assert get_table_b46_default_overhang_correlation_coefficients("S")["A1"] == pytest.approx(-3.023)
    assert get_table_b47_default_side_fin_correlation_coefficients("S")["A1"] == pytest.approx(-1.175)
    split = table_f1_side_fin_shadow_width_split_m(0.8, "SE")
    assert split["right_fin_shadow_width_m"] == pytest.approx(0.6)
    assert split["left_fin_shadow_width_m"] == pytest.approx(0.2)
    south_split = table_f1_side_fin_shadow_width_split_m(0.8, "NW", hemisphere="south")
    assert south_split["right_fin_shadow_width_m"] == pytest.approx(0.6)
    with pytest.raises(ValueError):
        table_f1_side_fin_shadow_width_split_m(0.8, "BAD")
