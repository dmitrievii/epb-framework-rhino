from __future__ import annotations

import math
import pytest

from standard_core.hourly_thermal_transmission import (
    VERTICAL_EXTERNAL_SURFACE_RESISTANCE_M2K_W,
    VERTICAL_INTERNAL_SURFACE_RESISTANCE_M2K_W,
    combined_external_surface_coefficient_56_w_m2k,
    combined_internal_surface_coefficient_55_w_m2k,
    corrected_thermal_resistance_internal_unconditioned_zone_54_m2k_w,
    load_hourly_thermal_transmission_metadata,
    summarize_hourly_thermal_transmission_properties_6_5_8,
    thermal_bridge_heat_transfer_coefficient_57_w_k,
    transparent_element_thermal_resistance_53_m2k_w,
)


def test_metadata_loads():
    metadata = load_hourly_thermal_transmission_metadata()
    assert metadata["clause"] == "6.5.8"
    assert "ISO52016_EQ_53" in metadata["implemented_audit_ids"]
    assert metadata["constants"]["vertical_internal_surface_resistance_m2k_w"] == 0.13


def test_transparent_element_thermal_resistance_53():
    result = transparent_element_thermal_resistance_53_m2k_w(2.0)
    assert math.isclose(result, 1 / 2.0 - 0.13 - 0.04)
    assert VERTICAL_INTERNAL_SURFACE_RESISTANCE_M2K_W == 0.13
    assert VERTICAL_EXTERNAL_SURFACE_RESISTANCE_M2K_W == 0.04


def test_transparent_element_thermal_resistance_53_custom_surface_resistances():
    result = transparent_element_thermal_resistance_53_m2k_w(1.25, 0.10, 0.05)
    assert math.isclose(result, 0.65)


def test_transparent_element_thermal_resistance_53_rejects_invalid_inputs():
    with pytest.raises(ValueError):
        transparent_element_thermal_resistance_53_m2k_w(0.0)
    with pytest.raises(ValueError):
        transparent_element_thermal_resistance_53_m2k_w(10.0)
    with pytest.raises(ValueError):
        transparent_element_thermal_resistance_53_m2k_w(2.0, -0.1, 0.04)


def test_combined_surface_coefficients_55_56():
    assert combined_internal_surface_coefficient_55_w_m2k(2.5, 5.5) == 8.0
    assert combined_external_surface_coefficient_56_w_m2k(20.0, 5.0) == 25.0


def test_combined_surface_coefficients_reject_negative_and_zero_sum():
    with pytest.raises(ValueError):
        combined_internal_surface_coefficient_55_w_m2k(-1.0, 5.0)
    with pytest.raises(ValueError):
        combined_external_surface_coefficient_56_w_m2k(0.0, 0.0)


def test_corrected_resistance_54():
    result = corrected_thermal_resistance_internal_unconditioned_zone_54_m2k_w(
        thermal_resistance_m2k_w=2.0,
        adjustment_factor_b=0.25,
        internal_surface_heat_transfer_coefficient_w_m2k=8.0,
        external_surface_heat_transfer_coefficient_w_m2k=25.0,
    )
    expected = (2.0 + 0.25 * (1.0 / 8.0 + 1.0 / 25.0)) / (1.0 - 0.25)
    assert math.isclose(result, expected)


def test_corrected_resistance_54_zero_adjustment_returns_base_resistance():
    assert corrected_thermal_resistance_internal_unconditioned_zone_54_m2k_w(2.0, 0.0, 8.0, 25.0) == 2.0


def test_corrected_resistance_54_rejects_invalid_adjustment_or_coefficients():
    with pytest.raises(ValueError):
        corrected_thermal_resistance_internal_unconditioned_zone_54_m2k_w(2.0, 1.0, 8.0, 25.0)
    with pytest.raises(ValueError):
        corrected_thermal_resistance_internal_unconditioned_zone_54_m2k_w(2.0, -0.1, 8.0, 25.0)
    with pytest.raises(ValueError):
        corrected_thermal_resistance_internal_unconditioned_zone_54_m2k_w(2.0, 0.1, 0.0, 25.0)


def test_thermal_bridge_heat_transfer_coefficient_57():
    result = thermal_bridge_heat_transfer_coefficient_57_w_k([10.0, 5.0], [0.05, 0.1])
    assert math.isclose(result, 1.0)


def test_thermal_bridge_heat_transfer_coefficient_57_zero_boundary():
    assert thermal_bridge_heat_transfer_coefficient_57_w_k([], []) == 0.0
    assert thermal_bridge_heat_transfer_coefficient_57_w_k([0.0], [0.5]) == 0.0


def test_thermal_bridge_heat_transfer_coefficient_57_rejects_invalid_sequences():
    with pytest.raises(ValueError):
        thermal_bridge_heat_transfer_coefficient_57_w_k([1.0], [0.1, 0.2])
    with pytest.raises(ValueError):
        thermal_bridge_heat_transfer_coefficient_57_w_k([-1.0], [0.1])
    with pytest.raises(ValueError):
        thermal_bridge_heat_transfer_coefficient_57_w_k([1.0], [-0.1])


def test_summary_precheck():
    result = summarize_hourly_thermal_transmission_properties_6_5_8({
        "transparent_element": {"thermal_transmittance_w_m2k": 2.0},
        "internal_unconditioned_zone_correction": {
            "thermal_resistance_m2k_w": 2.0,
            "adjustment_factor_b": 0.25,
            "internal_convective_heat_transfer_coefficient_w_m2k": 2.5,
            "internal_radiative_heat_transfer_coefficient_w_m2k": 5.5,
            "external_convective_heat_transfer_coefficient_w_m2k": 20.0,
            "external_radiative_heat_transfer_coefficient_w_m2k": 5.0,
        },
        "thermal_bridges": {
            "lengths_m": [10.0, 5.0],
            "linear_thermal_transmittances_w_mk": [0.05, 0.1],
        },
    })
    assert result["status"] == "hourly_thermal_transmission_properties_precheck_completed_no_full_hourly_solver"
    assert math.isclose(result["transparent_element"]["thermal_resistance_m2k_w"], 0.33)
    assert result["internal_unconditioned_zone_correction"]["combined_internal_surface_coefficient_w_m2k"] == 8.0
    assert result["thermal_bridges"]["heat_transfer_coefficient_w_k"] == 1.0
    assert "opaque_building_elements" in result["opaque_and_ground_external_reference_status"]
