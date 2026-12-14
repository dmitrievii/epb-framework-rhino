from __future__ import annotations

import pytest

from standard_core.unconditioned_zones import (
    adjustment_factor_unconditioned_zone,
    distribution_factors_adjacent_conditioned_zones,
    heat_transfer_to_external_with_default_ventilation_w_k,
    monthly_temperature_unconditioned_zone_c,
    monthly_temperature_unconditioned_zone_from_heat_transfer_c,
    total_heat_transfer_unconditioned_zone_w_k,
)


def test_total_heat_transfer_unconditioned_zone_normal_and_boundary():
    assert total_heat_transfer_unconditioned_zone_w_k({"ZT1": 80.0, "ZT2": 20.0}, 50.0) == pytest.approx(150.0)
    assert total_heat_transfer_unconditioned_zone_w_k({"ZT1": 0.0}, 0.0) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        total_heat_transfer_unconditioned_zone_w_k({}, 10.0)
    with pytest.raises(ValueError):
        total_heat_transfer_unconditioned_zone_w_k({"ZT1": -1.0}, 10.0)


def test_adjustment_factor_normal_boundary_and_sign():
    assert adjustment_factor_unconditioned_zone(50.0, 150.0) == pytest.approx(1.0 / 3.0)
    assert adjustment_factor_unconditioned_zone(0.0, 100.0) == pytest.approx(0.0)
    assert adjustment_factor_unconditioned_zone(100.0, 100.0) == pytest.approx(1.0)
    with pytest.raises(ValueError):
        adjustment_factor_unconditioned_zone(-1.0, 100.0)
    with pytest.raises(ValueError):
        adjustment_factor_unconditioned_zone(1.0, 0.0)
    with pytest.raises(ValueError):
        adjustment_factor_unconditioned_zone(101.0, 100.0)


def test_distribution_factors_multiple_and_single_zone():
    factors = distribution_factors_adjacent_conditioned_zones({"ZT1": 25.0, "ZT2": 75.0})
    assert factors == pytest.approx({"ZT1": 0.25, "ZT2": 0.75})
    assert sum(factors.values()) == pytest.approx(1.0)
    assert distribution_factors_adjacent_conditioned_zones({"ZT1": 10.0}) == {"ZT1": 1.0}
    with pytest.raises(ValueError):
        distribution_factors_adjacent_conditioned_zones({"ZT1": 0.0})
    with pytest.raises(ValueError):
        distribution_factors_adjacent_conditioned_zones({"ZT1": -1.0, "ZT2": 2.0})


def test_monthly_temperature_single_and_multiple_adjacent_zones():
    assert monthly_temperature_unconditioned_zone_c(0.0, {"ZT1": 20.0}, 0.5) == pytest.approx(10.0)
    assert monthly_temperature_unconditioned_zone_c(5.0, {"ZT1": 20.0}, 0.0) == pytest.approx(5.0)
    assert monthly_temperature_unconditioned_zone_c(5.0, {"ZT1": 20.0}, 1.0) == pytest.approx(20.0)
    multiple = monthly_temperature_unconditioned_zone_c(
        0.0,
        {"ZT1": 20.0, "ZT2": 10.0},
        0.5,
        {"ZT1": 0.25, "ZT2": 0.75},
    )
    assert multiple == pytest.approx(6.25)
    with pytest.raises(ValueError):
        monthly_temperature_unconditioned_zone_c(0.0, {"ZT1": 20.0, "ZT2": 10.0}, 0.5)
    with pytest.raises(ValueError):
        monthly_temperature_unconditioned_zone_c(0.0, {"ZT1": 20.0}, 1.1)
    with pytest.raises(ValueError):
        monthly_temperature_unconditioned_zone_c(0.0, {"ZT1": 20.0}, 0.5, {"ZT1": 0.9})


def test_external_heat_transfer_with_default_ventilation():
    assert heat_transfer_to_external_with_default_ventilation_w_k(100.0, 0.5) == pytest.approx(150.0)
    assert heat_transfer_to_external_with_default_ventilation_w_k(0.0, 0.5) == pytest.approx(0.0)
    assert heat_transfer_to_external_with_default_ventilation_w_k(100.0, 0.0) == pytest.approx(100.0)
    assert heat_transfer_to_external_with_default_ventilation_w_k(100.0, 1.0) == pytest.approx(200.0)
    with pytest.raises(ValueError):
        heat_transfer_to_external_with_default_ventilation_w_k(-1.0, 0.5)
    with pytest.raises(ValueError):
        heat_transfer_to_external_with_default_ventilation_w_k(100.0, 1.5)


def test_monthly_temperature_wrapper_from_heat_transfer():
    result = monthly_temperature_unconditioned_zone_from_heat_transfer_c(
        external_air_temperature_c=0.0,
        calculation_temperatures_adjacent_conditioned_zones_c={"ZT1": 20.0},
        heat_transfer_conditioned_to_unconditioned_w_k={"ZT1": 100.0},
        heat_transfer_unconditioned_to_external_w_k=100.0,
    )
    assert result["total_heat_transfer_unconditioned_zone_w_k"] == pytest.approx(200.0)
    assert result["adjustment_factor"] == pytest.approx(0.5)
    assert result["distribution_factors"] == {"ZT1": 1.0}
    assert result["temperature_unconditioned_zone_c"] == pytest.approx(10.0)
    with pytest.raises(ValueError):
        monthly_temperature_unconditioned_zone_from_heat_transfer_c(0.0, {"ZT1": 20.0}, {"ZT2": 100.0}, 100.0)
