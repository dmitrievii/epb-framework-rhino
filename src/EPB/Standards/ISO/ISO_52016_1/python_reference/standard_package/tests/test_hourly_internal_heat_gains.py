from __future__ import annotations

import pytest

from standard_core.hourly_internal_heat_gains import (
    direct_internal_heat_gain_sources_66_w,
    load_hourly_internal_heat_gains_metadata,
    overall_internal_heat_gains_with_unconditioned_zones_65_w,
    overall_internal_heat_gains_without_unconditioned_zones_64_w,
    summarize_hourly_internal_heat_gains_6_5_12,
)


def test_metadata_loads() -> None:
    metadata = load_hourly_internal_heat_gains_metadata()
    assert metadata["clause"] == "6.5.12"
    assert [item["audit_id"] for item in metadata["implemented_items"]] == [
        "ISO52016_EQ_64",
        "ISO52016_EQ_65",
        "ISO52016_EQ_66",
    ]


def test_equation_66_direct_sources_normal_case() -> None:
    result = direct_internal_heat_gain_sources_66_w(
        2.0,
        1.0,
        3.0,
        0.5,
        0.7,
        -0.2,
        50.0,
    )
    assert result == pytest.approx(350.0)


def test_equation_66_zero_area_boundary() -> None:
    result = direct_internal_heat_gain_sources_66_w(2.0, 1.0, 3.0, 0.5, 0.7, -0.2, 0.0)
    assert result == 0.0


def test_equation_66_rejects_negative_area() -> None:
    with pytest.raises(ValueError):
        direct_internal_heat_gain_sources_66_w(2.0, 1.0, 3.0, 0.5, 0.7, -0.2, -1.0)


def test_equation_64_without_adjacent_unconditioned_zone() -> None:
    assert overall_internal_heat_gains_without_unconditioned_zones_64_w(125.0) == pytest.approx(125.0)


def test_negative_cold_source_sign_convention() -> None:
    direct = direct_internal_heat_gain_sources_66_w(0.0, 0.0, 0.0, 0.0, -1.0, 0.0, 20.0)
    assert direct == pytest.approx(-20.0)
    assert overall_internal_heat_gains_without_unconditioned_zones_64_w(direct) == pytest.approx(-20.0)


def test_equation_65_with_adjacent_unconditioned_zone() -> None:
    result = overall_internal_heat_gains_with_unconditioned_zones_65_w(
        100.0,
        [{"adjustment_factor_b": 0.4, "distribution_factor": 0.5, "direct_internal_heat_gains_w": 20.0}],
    )
    assert result == pytest.approx(106.0)


def test_equation_65_zero_distribution_boundary() -> None:
    result = overall_internal_heat_gains_with_unconditioned_zones_65_w(
        100.0,
        [{"adjustment_factor_b": 0.4, "distribution_factor": 0.0, "direct_internal_heat_gains_w": 20.0}],
    )
    assert result == pytest.approx(100.0)


def test_equation_65_rejects_invalid_factors() -> None:
    with pytest.raises(ValueError):
        overall_internal_heat_gains_with_unconditioned_zones_65_w(
            100.0,
            [{"adjustment_factor_b": 1.1, "distribution_factor": 0.5, "direct_internal_heat_gains_w": 20.0}],
        )
    with pytest.raises(ValueError):
        overall_internal_heat_gains_with_unconditioned_zones_65_w(
            100.0,
            [{"adjustment_factor_b": 0.4, "distribution_factor": -0.1, "direct_internal_heat_gains_w": 20.0}],
        )


def test_summarize_without_adjacent_zones() -> None:
    result = summarize_hourly_internal_heat_gains_6_5_12(
        {
            "specific_internal_heat_flow_occupants_w_m2": 2.0,
            "specific_internal_heat_flow_appliances_w_m2": 1.0,
            "specific_internal_heat_flow_lighting_w_m2": 3.0,
            "specific_internal_heat_flow_hot_water_systems_w_m2": 0.5,
            "specific_internal_heat_flow_hvac_w_m2": 0.7,
            "specific_internal_heat_flow_processes_w_m2": -0.2,
            "useful_floor_area_m2": 50.0,
        }
    )
    assert result["selected_overall_gain_equation"] == "64"
    assert result["direct_internal_heat_gains_w"] == pytest.approx(350.0)
    assert result["overall_internal_heat_gains_w"] == pytest.approx(350.0)


def test_summarize_with_adjacent_zones() -> None:
    result = summarize_hourly_internal_heat_gains_6_5_12(
        {
            "specific_internal_heat_flow_occupants_w_m2": 2.0,
            "specific_internal_heat_flow_appliances_w_m2": 1.0,
            "specific_internal_heat_flow_lighting_w_m2": 3.0,
            "specific_internal_heat_flow_hot_water_systems_w_m2": 0.5,
            "specific_internal_heat_flow_hvac_w_m2": 0.7,
            "specific_internal_heat_flow_processes_w_m2": -0.2,
            "useful_floor_area_m2": 50.0,
            "adjacent_unconditioned_zone_gains": [
                {"adjustment_factor_b": 0.4, "distribution_factor": 1.0, "direct_internal_heat_gains_w": 60.0}
            ],
        }
    )
    assert result["selected_overall_gain_equation"] == "65"
    assert result["direct_internal_heat_gains_w"] == pytest.approx(350.0)
    assert result["overall_internal_heat_gains_w"] == pytest.approx(386.0)


def test_summarize_requires_required_keys() -> None:
    with pytest.raises(ValueError):
        summarize_hourly_internal_heat_gains_6_5_12({"useful_floor_area_m2": 50.0})
