import math
import pytest

from iso13790.solar_gains import (
    ISO13790SolarGainsValueError,
    AdjacentUnconditionedSolarHeatSource,
    SolarBuildingElement,
    SolarHeatSource,
    approximate_external_radiative_heat_transfer_coefficient_w_m2k,
    distribute_unconditioned_solar_source_by_floor_area,
    eq_40_solar_heat_gains_monthly_or_seasonal_mj,
    eq_40_solar_heat_gains_monthly_or_seasonal_kwh_from_hours,
    eq_41_solar_heat_flow_simple_hourly_w,
    eq_42_solar_heat_flow_simple_hourly_from_average_w,
    eq_43_solar_heat_flow_element_w,
    eq_44_effective_collecting_area_glazed_m2,
    eq_45_effective_collecting_area_opaque_m2,
    eq_46_thermal_radiation_to_sky_w,
    eq_47_total_solar_transmittance_non_scattering,
    eq_48_total_solar_transmittance_weighted,
    eq_49_movable_shading_reduction_factor,
    eq_50_external_shading_reduction_factor,
    eq_51_external_radiative_heat_transfer_coefficient_w_m2k,
    run_clause_11_self_checks,
)


def test_eq_40_monthly_solar_gains():
    sources = [100.0, SolarHeatSource(50.0)]
    adjacent = [AdjacentUnconditionedSolarHeatSource(80.0, b_tr=0.25, distribution_factor=0.5)]
    assert eq_40_solar_heat_gains_monthly_or_seasonal_mj(sources, adjacent, 2.0) == pytest.approx((100 + 50 + 30) * 2.0)
    assert eq_40_solar_heat_gains_monthly_or_seasonal_kwh_from_hours(sources, adjacent, 10.0) == pytest.approx((100 + 50 + 30) * 10 / 1000)


def test_eq_41_and_42_hourly_solar_gain_sums():
    adjacent = [AdjacentUnconditionedSolarHeatSource(100.0, b_tr=0.2, distribution_factor=0.25)]
    assert eq_41_solar_heat_flow_simple_hourly_w([10.0, 20.0], adjacent) == pytest.approx(50.0)
    assert eq_42_solar_heat_flow_simple_hourly_from_average_w([10.0, 20.0], adjacent) == pytest.approx(50.0)


def test_eq_43_solar_heat_flow_element():
    assert eq_43_solar_heat_flow_element_w(0.8, 2.0, 500.0, 0.5, 100.0) == pytest.approx(750.0)


def test_eq_44_glazed_effective_collecting_area():
    assert eq_44_effective_collecting_area_glazed_m2(0.75, 0.60, 0.25, 10.0) == pytest.approx(3.375)


def test_eq_45_opaque_effective_collecting_area():
    assert eq_45_effective_collecting_area_opaque_m2(0.6, 0.04, 0.30, 100.0) == pytest.approx(0.72)


def test_eq_46_thermal_radiation_to_sky():
    assert eq_46_thermal_radiation_to_sky_w(0.04, 0.30, 100.0, 5.0, 11.0) == pytest.approx(66.0)


def test_eq_47_non_scattering_g_value():
    assert eq_47_total_solar_transmittance_non_scattering(0.90, 0.70) == pytest.approx(0.63)


def test_eq_48_weighted_g_value():
    assert eq_48_total_solar_transmittance_weighted(0.75, 0.045, 0.196) == pytest.approx(0.75 * 0.045 + 0.25 * 0.196)


def test_eq_49_movable_shading_factor():
    assert eq_49_movable_shading_reduction_factor(0.4, 0.6, 0.15) == pytest.approx(((1 - 0.4) * 0.6 + 0.4 * 0.15) / 0.6)


def test_eq_50_external_shading_factor():
    assert eq_50_external_shading_reduction_factor(120.0, 200.0) == pytest.approx(0.6)
    with pytest.raises(ISO13790SolarGainsValueError):
        eq_50_external_shading_reduction_factor(220.0, 200.0)


def test_eq_51_radiative_coefficient_and_approximation():
    result = eq_51_external_radiative_heat_transfer_coefficient_w_m2k(0.9, 10.0)
    assert result == pytest.approx(4 * 0.9 * 5.67e-8 * (283.0 ** 3))
    assert approximate_external_radiative_heat_transfer_coefficient_w_m2k(0.9) == pytest.approx(4.5)


def test_solar_building_element_and_floor_split():
    element = SolarBuildingElement(2.0, 500.0, shading_reduction_external=0.8, sky_form_factor=0.5, sky_radiation_heat_flow_w=100.0)
    assert element.heat_flow_w() == pytest.approx(750.0)
    assert distribute_unconditioned_solar_source_by_floor_area(90.0, [30.0, 60.0]) == (30.0, 60.0)


def test_negative_net_solar_source_allowed():
    assert SolarHeatSource(-10.0).value_w() == -10.0


def test_clause_11_self_checks_pass():
    report = run_clause_11_self_checks()
    assert report["all_checks_pass"] is True
    assert report["implemented_clause_11_equation_count"] == 12
    assert report["implemented_clause_11_table_count"] == 1
