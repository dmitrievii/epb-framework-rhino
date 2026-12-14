from __future__ import annotations

import math
import pytest

from standard_core.hourly_adjacent_unconditioned_temperature import (
    direct_gains_unconditioned_zone_60_w,
    get_table_b16_default_temperature_limit_coefficient,
    hourly_temperature_unconditioned_zone_58_59_c,
    hourly_temperature_unconditioned_zone_cap_59_c,
    hourly_temperature_unconditioned_zone_limited_59_c,
    hourly_temperature_unconditioned_zone_unlimited_58_c,
    load_hourly_adjacent_unconditioned_temperature_metadata,
    summarize_hourly_adjacent_unconditioned_zone_temperature_6_5_9,
    weighted_previous_operative_temperature_c,
)


def test_metadata_loads():
    metadata = load_hourly_adjacent_unconditioned_temperature_metadata()
    assert metadata["clause"] == "6.5.9"
    assert "ISO52016_EQ_58" in metadata["implemented_audit_ids"]
    assert metadata["annex_b16_default"]["c_ztu_h_max"] == 1.0


def test_table_b16_default():
    assert get_table_b16_default_temperature_limit_coefficient() == 1.0


def test_direct_gains_unconditioned_zone_60():
    assert direct_gains_unconditioned_zone_60_w(100.0, 50.0) == 150.0
    assert direct_gains_unconditioned_zone_60_w(100.0, -20.0) == 80.0


def test_direct_gains_rejects_non_numeric():
    with pytest.raises(ValueError):
        direct_gains_unconditioned_zone_60_w("bad", 1.0)  # type: ignore[arg-type]


def test_weighted_previous_operative_temperature():
    assert weighted_previous_operative_temperature_c([20.0, 24.0], [0.25, 0.75]) == 23.0
    assert weighted_previous_operative_temperature_c([20.0, 24.0], [1.0, 3.0]) == 23.0


def test_weighted_previous_operative_temperature_rejects_invalid_sequences():
    with pytest.raises(ValueError):
        weighted_previous_operative_temperature_c([], [])
    with pytest.raises(ValueError):
        weighted_previous_operative_temperature_c([20.0], [0.5, 0.5])
    with pytest.raises(ValueError):
        weighted_previous_operative_temperature_c([20.0], [-1.0])
    with pytest.raises(ValueError):
        weighted_previous_operative_temperature_c([20.0], [0.0])


def test_hourly_temperature_unlimited_58():
    result = hourly_temperature_unconditioned_zone_unlimited_58_c(
        previous_operative_temperature_conditioned_zone_c=20.0,
        adjustment_factor_b_ztu=0.4,
        external_air_temperature_c=0.0,
        direct_gains_unconditioned_zone_w=100.0,
        total_heat_transfer_unconditioned_zone_w_k=50.0,
    )
    assert math.isclose(result, 14.0)


def test_hourly_temperature_unlimited_58_zero_gains_boundary():
    result = hourly_temperature_unconditioned_zone_unlimited_58_c(20.0, 0.4, 0.0, 0.0, 50.0)
    assert math.isclose(result, 12.0)


def test_hourly_temperature_unlimited_58_rejects_invalid_inputs():
    with pytest.raises(ValueError):
        hourly_temperature_unconditioned_zone_unlimited_58_c(20.0, -0.1, 0.0, 0.0, 50.0)
    with pytest.raises(ValueError):
        hourly_temperature_unconditioned_zone_unlimited_58_c(20.0, 1.1, 0.0, 0.0, 50.0)
    with pytest.raises(ValueError):
        hourly_temperature_unconditioned_zone_unlimited_58_c(20.0, 0.4, 0.0, 0.0, 0.0)


def test_hourly_temperature_cap_59():
    assert hourly_temperature_unconditioned_zone_cap_59_c(0.0, 20.0, 1.0) == 20.0
    assert hourly_temperature_unconditioned_zone_cap_59_c(0.0, 20.0, 0.5) == 10.0


def test_hourly_temperature_cap_59_rejects_negative_coefficient():
    with pytest.raises(ValueError):
        hourly_temperature_unconditioned_zone_cap_59_c(0.0, 20.0, -0.1)


def test_hourly_temperature_limited_59():
    assert hourly_temperature_unconditioned_zone_limited_59_c(25.0, 0.0, 20.0, 1.0) == 20.0
    assert hourly_temperature_unconditioned_zone_limited_59_c(15.0, 0.0, 20.0, 1.0) == 15.0


def test_hourly_temperature_wrapper_58_59():
    result = hourly_temperature_unconditioned_zone_58_59_c(
        previous_operative_temperature_conditioned_zone_c=20.0,
        adjustment_factor_b_ztu=0.4,
        external_air_temperature_c=0.0,
        internal_gains_unconditioned_zone_w=100.0,
        solar_gains_unconditioned_zone_w=50.0,
        total_heat_transfer_unconditioned_zone_w_k=50.0,
        temperature_limit_coefficient_c_ztu_h_max=1.0,
    )
    assert result["direct_gains_unconditioned_zone_w"] == 150.0
    assert math.isclose(result["preliminary_temperature_c"], 15.0)
    assert result["temperature_cap_c"] == 20.0
    assert math.isclose(result["limited_temperature_c"], 15.0)


def test_summary_precheck_single_zone():
    result = summarize_hourly_adjacent_unconditioned_zone_temperature_6_5_9({
        "previous_operative_temperature_conditioned_zone_c": 20.0,
        "adjustment_factor_b_ztu": 0.4,
        "external_air_temperature_c": 0.0,
        "internal_gains_unconditioned_zone_w": 100.0,
        "solar_gains_unconditioned_zone_w": 50.0,
        "total_heat_transfer_unconditioned_zone_w_k": 50.0,
        "temperature_limit_coefficient_c_ztu_h_max": 1.0,
    })
    assert result["status"] == "hourly_adjacent_unconditioned_zone_temperature_precheck_completed_no_full_hourly_solver"
    assert result["previous_operative_temperature_source"] == "single_adjacent_conditioned_zone_or_explicit_weighted_value"
    assert math.isclose(result["limited_temperature_c"], 15.0)


def test_summary_precheck_weighted_multiple_zones_and_table_b16_default():
    result = summarize_hourly_adjacent_unconditioned_zone_temperature_6_5_9({
        "previous_operative_temperatures_c": [20.0, 24.0],
        "distribution_factors": [0.25, 0.75],
        "adjustment_factor_b_ztu": 0.5,
        "external_air_temperature_c": 3.0,
        "internal_gains_unconditioned_zone_w": 0.0,
        "solar_gains_unconditioned_zone_w": 0.0,
        "total_heat_transfer_unconditioned_zone_w_k": 40.0,
        "use_table_b16_default": True,
    })
    assert result["previous_operative_temperature_source"] == "weighted_multiple_adjacent_conditioned_zones"
    assert result["previous_operative_temperature_used_c"] == 23.0
    assert result["table_b16_default_used"] is True
    assert math.isclose(result["limited_temperature_c"], 13.0)


def test_summary_precheck_requires_limit_coefficient_or_explicit_default_request():
    with pytest.raises(ValueError):
        summarize_hourly_adjacent_unconditioned_zone_temperature_6_5_9({
            "previous_operative_temperature_conditioned_zone_c": 20.0,
            "adjustment_factor_b_ztu": 0.4,
            "external_air_temperature_c": 0.0,
            "internal_gains_unconditioned_zone_w": 0.0,
            "solar_gains_unconditioned_zone_w": 0.0,
            "total_heat_transfer_unconditioned_zone_w_k": 50.0,
        })
