import pytest

from standard_core.monthly_internal_gains import (
    direct_internal_heat_gains_kwh,
    overall_internal_heat_gains_without_unconditioned_zones_kwh,
    overall_internal_heat_gains_with_unconditioned_zones_kwh,
    scale_repeating_subperiod_gain_kwh_m2,
    summarize_monthly_internal_heat_gains_6_6_7,
)


def test_overall_internal_gains_equation_117_allows_positive_zero_and_negative():
    assert overall_internal_heat_gains_without_unconditioned_zones_kwh(10.0) == pytest.approx(10.0)
    assert overall_internal_heat_gains_without_unconditioned_zones_kwh(0.0) == pytest.approx(0.0)
    assert overall_internal_heat_gains_without_unconditioned_zones_kwh(-2.5) == pytest.approx(-2.5)
    with pytest.raises(ValueError):
        overall_internal_heat_gains_without_unconditioned_zones_kwh("not_numeric")


def test_overall_internal_gains_equation_118_unconditioned_terms():
    terms = [{
        "adjustment_factor_unconditioned_zone": 0.2,
        "distribution_factor": 0.5,
        "max_gain_reduction_factor": 0.8,
        "direct_internal_heat_gains_unconditioned_zone_kwh": 50.0,
    }]
    assert overall_internal_heat_gains_with_unconditioned_zones_kwh(100.0, terms) == pytest.approx(116.0)
    assert overall_internal_heat_gains_with_unconditioned_zones_kwh(100.0, []) == pytest.approx(100.0)
    cold_source_terms = [{
        "adjustment_factor_unconditioned_zone": 0.0,
        "distribution_factor": 1.0,
        "max_gain_reduction_factor": 1.0,
        "direct_internal_heat_gains_unconditioned_zone_kwh": -5.0,
    }]
    assert overall_internal_heat_gains_with_unconditioned_zones_kwh(100.0, cold_source_terms) == pytest.approx(95.0)
    with pytest.raises(ValueError):
        overall_internal_heat_gains_with_unconditioned_zones_kwh(100.0, [{"adjustment_factor_unconditioned_zone": 1.2, "distribution_factor": 1.0, "max_gain_reduction_factor": 1.0, "direct_internal_heat_gains_unconditioned_zone_kwh": 1.0}])
    with pytest.raises(ValueError):
        overall_internal_heat_gains_with_unconditioned_zones_kwh(100.0, [{"adjustment_factor_unconditioned_zone": 0.0}])


def test_direct_internal_heat_gains_equation_119_normal_zero_and_negative_source():
    assert direct_internal_heat_gains_kwh(1, 2, 3, 4, 5, 6, 10) == pytest.approx(210.0)
    assert direct_internal_heat_gains_kwh(1, 2, 3, 4, 5, 6, 0) == pytest.approx(0.0)
    assert direct_internal_heat_gains_kwh(1, 0, 0, 0, 0, -2, 10) == pytest.approx(-10.0)
    with pytest.raises(ValueError):
        direct_internal_heat_gains_kwh(1, 2, 3, 4, 5, 6, -1)


def test_scale_repeating_subperiod_gain_procedure():
    assert scale_repeating_subperiod_gain_kwh_m2(7.0, 7.0, 31.0) == pytest.approx(31.0)
    assert scale_repeating_subperiod_gain_kwh_m2(0.0, 1.0, 30.0) == pytest.approx(0.0)
    assert scale_repeating_subperiod_gain_kwh_m2(-7.0, 7.0, 31.0) == pytest.approx(-31.0)
    with pytest.raises(ValueError):
        scale_repeating_subperiod_gain_kwh_m2(1.0, 0.0, 30.0)
    with pytest.raises(ValueError):
        scale_repeating_subperiod_gain_kwh_m2(1.0, 7.0, 0.0)


def test_summarize_monthly_internal_heat_gains_6_6_7():
    data = {
        "zone_id": "ZT1",
        "useful_floor_area_m2": 50.0,
        "specific_gains_heating_kwh_m2": {
            "occupants": 0.3,
            "appliances": 0.4,
            "lighting": 0.2,
            "hot_water": 0.05,
            "hvac": 0.05,
            "processes": 0.0,
        },
        "specific_gains_cooling_kwh_m2": {
            "occupants": 0.3,
            "appliances": 0.4,
            "lighting": 0.2,
            "hot_water": 0.05,
            "hvac": 0.05,
            "processes": -0.1,
        },
        "adjacent_unconditioned_zone_gain_terms_heating": [{
            "adjustment_factor_unconditioned_zone": 0.5,
            "distribution_factor": 1.0,
            "max_gain_reduction_factor": 0.8,
            "direct_internal_heat_gains_unconditioned_zone_kwh": 10.0,
        }],
        "adjacent_unconditioned_zone_gain_terms_cooling": [],
        "subperiod_scaling_example": {
            "subperiod_cumulative_gain_kwh_m2": 7.0,
            "subperiod_duration_days": 7.0,
            "month_duration_days": 31.0,
        }
    }
    result = summarize_monthly_internal_heat_gains_6_6_7(data)
    assert result["direct_internal_heat_gains_heating_kwh"] == pytest.approx(50.0)
    assert result["overall_internal_heat_gains_heating_kwh"] == pytest.approx(54.0)
    assert result["direct_internal_heat_gains_cooling_kwh"] == pytest.approx(45.0)
    assert result["overall_internal_heat_gains_cooling_kwh"] == pytest.approx(45.0)
    assert result["scaled_specific_gain_kwh_m2"] == pytest.approx(31.0)
    assert result["status"].startswith("clause_6_6_7")
    with pytest.raises(ValueError):
        summarize_monthly_internal_heat_gains_6_6_7({"zone_id": "ZT1", "useful_floor_area_m2": 50.0})
